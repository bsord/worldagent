#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    // The user's library: things saved from the world for reuse in later sessions.
    // One file per thing holds its entities (meshes, finishes, generated textures, part names)
    // and attachments. The agent chooses the key, name and tags when saving.
    public sealed partial class LakeOverlook
    {
        sealed class Saved
        {
            public string Key,Name,About,File;
            public string[] Tags;
            public Vector3 Size;
            public int Entities,Triangles;
        }
        const int ShelfMagic=0x314C5751;
        readonly Dictionary<string,Saved> shelf=new();
        readonly Dictionary<string,Texture2D[]> shelfTextures=new();
        readonly List<WorldActions.Step> pendingSaves=new();
        readonly List<string> pendingForgets=new(),placed=new();
        bool shelfLoaded;
        static string ShelfFolder=>Path.Combine(Application.persistentDataPath,"Library");

        void LoadShelf()
        {
            if(shelfLoaded) return;
            shelfLoaded=true;
            if(!Directory.Exists(ShelfFolder)) return;
            foreach(string file in Directory.GetFiles(ShelfFolder,"*.thing"))
                try
                {
                    using var r=new BinaryReader(File.OpenRead(file));
                    var item=Header(r);
                    item.File=file;
                    shelf[item.Key]=item;
                }
                catch(Exception e) { Debug.LogWarning("[Library] unreadable "+Path.GetFileName(file)+" / "+e.GetType().Name); }
        }

        static Saved Header(BinaryReader r)
        {
            if(r.ReadInt32()!=ShelfMagic || r.ReadInt32()!=1) throw new FormatException("Library file version");
            var item=new Saved {Key=r.ReadString(),Name=r.ReadString(),About=r.ReadString()};
            item.Tags=new string[r.ReadInt32()];
            for(int i=0;i<item.Tags.Length;i++) item.Tags[i]=r.ReadString();
            item.Size=new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
            item.Entities=r.ReadInt32();
            item.Triangles=r.ReadInt32();
            return item;
        }

        string ShelfInfo()
        {
            LoadShelf();
            if(shelf.Count==0) return "Library: empty.\n";
            var text=new System.Text.StringBuilder("Library (saved reusable things: key / name / tags / sizeXYZmm / entities / about):\n");
            foreach(var item in shelf.Values.OrderBy(i=>i.Key).Take(80))
                text.AppendLine($"{item.Key} / {item.Name} / {string.Join(",",item.Tags)} / {XYZ(item.Size)} / {item.Entities} / {item.About}");
            return text.ToString();
        }

        // Entity and all child entities, parents first.
        static void Family(Transform t,Dictionary<Transform,string> ids,List<Transform> into)
        {
            if(into.Contains(t)) return;
            into.Add(t);
            foreach(Transform child in t) if(ids.ContainsKey(child)) Family(child,ids,into);
        }

        string PreviewShelf(WorldActions.Step s)
        {
            LoadShelf();
            var op=s.Shelf;
            if(s.Op=="save")
            {
                foreach(string id in new[]{s.Id}.Concat(op.With))
                    if(!current.items.ContainsKey(id) && !pendingBuilds.ContainsKey(id)) throw new FormatException("Unknown entity ID");
                pendingSaves.Add(s);
                return "save "+s.Id+" as "+op.Key+" / "+op.Name+" ["+string.Join(",",op.Tags)+"]";
            }
            if(s.Op=="forget")
            {
                if(!shelf.ContainsKey(op.Key)) throw new FormatException("No such library key");
                pendingForgets.Add(op.Key);
                return "forget "+op.Key;
            }
            if(!shelf.TryGetValue(op.Key,out var item)) throw new FormatException("No such library key");
            Place(item,s);
            return "place "+op.Key+" as "+s.Id;
        }

        void FinishShelf(bool commit)
        {
            if(commit)
            {
                foreach(var s in pendingSaves)
                    try { Save(s); }
                    catch(Exception e) { Debug.LogWarning("[Library] save failed "+s.Shelf.Key+" / "+e.Message); }
                foreach(string key in pendingForgets)
                    if(shelf.TryGetValue(key,out var item))
                    {
                        try { File.Delete(item.File); } catch(IOException) {}
                        shelf.Remove(key);
                        shelfTextures.Remove(key);
                        Debug.Log("[Library] forgot "+key);
                    }
            }
            else
                for(int i=placed.Count-1;i>=0;i--) RemoveEntity(placed[i]);
            pendingSaves.Clear();pendingForgets.Clear();placed.Clear();
        }

        void RemoveEntity(string id)
        {
            if(!current.items.TryGetValue(id,out var item)) return;
            var renderer=item.GetComponent<MeshRenderer>();
            var mesh=item.GetComponent<MeshFilter>().sharedMesh;
            var slots=renderer.sharedMaterials;
            InvalidateDisplay(renderer);
            ForgetRegions(id);
            foreach(var slot in slots) if(slot && slot!=current.lit && current.finishes.Remove(slot)) Destroy(slot);
            current.names.Remove(id);
            current.components.Remove(id);
            current.items.Remove(id);
            current.meshes.Remove(mesh);
            closedSlots.Remove(mesh);
            Destroy(mesh);
            item.gameObject.SetActive(false);
            Destroy(item.gameObject);
        }

        static byte[] Png(Texture source)
        {
            int w=Mathf.Min(source.width,1024),h=Mathf.Min(source.height,1024);
            var target=RenderTexture.GetTemporary(w,h,0,RenderTextureFormat.ARGB32,RenderTextureReadWrite.sRGB);
            var before=RenderTexture.active;
            Graphics.Blit(source,target);
            RenderTexture.active=target;
            var copy=new Texture2D(w,h,TextureFormat.RGBA32,false);
            copy.ReadPixels(new Rect(0,0,w,h),0,0);
            copy.Apply();
            RenderTexture.active=before;
            RenderTexture.ReleaseTemporary(target);
            byte[] png=copy.EncodeToPNG();
            Destroy(copy);
            return png;
        }

        static void Put(BinaryWriter w,Vector3 v) { w.Write(v.x);w.Write(v.y);w.Write(v.z); }
        static void Put(BinaryWriter w,Quaternion q) { w.Write(q.x);w.Write(q.y);w.Write(q.z);w.Write(q.w); }
        static void Put(BinaryWriter w,Color c) { w.Write(c.r);w.Write(c.g);w.Write(c.b);w.Write(c.a); }
        static Vector3 V3(BinaryReader r)=>new Vector3(r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
        static Color Rgba(BinaryReader r)=>new Color(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());

        void Save(WorldActions.Step s)
        {
            var op=s.Shelf;
            var ids=current.items.ToDictionary(p=>p.Value,p=>p.Key);
            var family=new List<Transform>();
            foreach(string id in new[]{s.Id}.Concat(op.With))
                if(current.items.TryGetValue(id,out var member)) Family(member,ids,family);
            if(family.Count==0 || !current.items.TryGetValue(s.Id,out var root) || family[0]!=root) throw new FormatException("Entity is gone");
            var bounds=root.GetComponent<MeshRenderer>().bounds;
            foreach(var t in family) bounds.Encapsulate(t.GetComponent<MeshRenderer>().bounds);
            var textures=new List<Texture>();
            int triangles=0;
            Directory.CreateDirectory(ShelfFolder);
            string file=Path.Combine(ShelfFolder,op.Key+".thing");
            using var body=new MemoryStream();
            using(var w=new BinaryWriter(body,System.Text.Encoding.UTF8,true))
            {
                w.Write(family.Count);
                foreach(var t in family)
                {
                    string id=ids[t];
                    var renderer=t.GetComponent<MeshRenderer>();
                    var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                    int parent=t==root?-1:family.IndexOf(t.parent);
                    w.Write(t==root?"":id);
                    w.Write(current.names.TryGetValue(id,out var name)?name:"");
                    w.Write(parent);
                    if(t==root) { Put(w,Vector3.zero);Put(w,t.rotation);Put(w,t.localScale); }
                    else if(parent>=0) { Put(w,t.localPosition);Put(w,t.localRotation);Put(w,t.localScale); }
                    else
                    {
                        // A separate entity saved along with the main one: pose relative to the main entity.
                        Put(w,root.InverseTransformPoint(t.position));
                        Put(w,Quaternion.Inverse(root.rotation)*t.rotation);
                        var a=t.lossyScale; var b=root.lossyScale;
                        Put(w,new Vector3(a.x/b.x,a.y/b.y,a.z/b.z));
                    }
                    var paint=new MaterialPropertyBlock();
                    renderer.GetPropertyBlock(paint);
                    w.Write(!paint.isEmpty);
                    if(!paint.isEmpty) Put(w,paint.GetColor("_BaseColor"));
                    var points=mesh.vertices; var normals=mesh.normals; var uv=mesh.uv;
                    w.Write(points.Length);
                    for(int i=0;i<points.Length;i++)
                    {
                        Put(w,points[i]);
                        Put(w,i<normals.Length?normals[i]:Vector3.up);
                        w.Write(i<uv.Length?uv[i].x:0f);w.Write(i<uv.Length?uv[i].y:0f);
                    }
                    closedSlots.TryGetValue(mesh,out var closed);
                    var slots=renderer.sharedMaterials;
                    w.Write(mesh.subMeshCount);
                    for(int k=0;k<mesh.subMeshCount;k++)
                    {
                        var corners=mesh.GetTriangles(k);
                        triangles+=corners.Length/3;
                        w.Write(corners.Length);
                        foreach(int c in corners) w.Write(c);
                        w.Write(closed!=null && closed.Contains(k));
                        var slot=k<slots.Length?slots[k]:current.lit;
                        bool own=slot && slot!=current.lit;
                        w.Write(own);
                        if(!own) continue;
                        var tile=slot.GetTexture("_BaseMap");
                        string local=tile && tile.name.StartsWith("Local ",StringComparison.Ordinal)?tile.name.Substring(6):"";
                        w.Write(local);
                        if(local=="")
                        {
                            if(tile && !textures.Contains(tile)) textures.Add(tile);
                            w.Write(tile?textures.IndexOf(tile):-1);
                        }
                        Put(w,slot.GetColor("_BaseColor"));
                        Put(w,slot.GetColor("_EmissionColor"));
                        w.Write(slot.GetFloat("_Metallic"));w.Write(slot.GetFloat("_Smoothness"));w.Write(slot.GetFloat("_Cull"));
                    }
                    var parts=regions.Where(p=>p.Value.renderer==renderer).ToList();
                    current.components.TryGetValue(id,out var labels);
                    w.Write(parts.Count);
                    foreach(var part in parts)
                    {
                        w.Write(part.Key.Substring(id.Length+1));
                        w.Write(labels!=null && labels.TryGetValue(part.Key,out var label)?label:"");
                        w.Write(part.Value.index);
                        w.Write(part.Value.description??"");
                        w.Write(part.Value.relief);
                        w.Write(part.Value.lamp?.Length??0);
                        if(part.Value.lamp!=null) foreach(int v in part.Value.lamp) w.Write(v);
                    }
                    var attached=lifeSpecs.Values.Where(l=>l.Owner==id).ToList();
                    w.Write(attached.Count);
                    foreach(var spec in attached) spec.Pack(w);
                }
            }
            using(var w=new BinaryWriter(File.Create(file)))
            {
                w.Write(ShelfMagic);w.Write(1);
                w.Write(op.Key);w.Write(op.Name);w.Write(op.About);
                w.Write(op.Tags.Length);
                foreach(string tag in op.Tags) w.Write(tag);
                Put(w,bounds.size);
                w.Write(family.Count);w.Write(triangles);
                w.Write(textures.Count);
                foreach(var texture in textures) { byte[] png=Png(texture); w.Write(png.Length);w.Write(png); }
                w.Write(body.ToArray());
            }
            shelf[op.Key]=new Saved {Key=op.Key,Name=op.Name,About=op.About,Tags=op.Tags,Size=bounds.size,Entities=family.Count,Triangles=triangles,File=file};
            shelfTextures.Remove(op.Key);
            Debug.Log($"[Library] saved {op.Key} / {op.Name} / {string.Join(",",op.Tags)} / {family.Count} entities / {triangles} triangles / {textures.Count} textures / {new FileInfo(file).Length/1024} KB");
        }

        void Place(Saved item,WorldActions.Step s)
        {
            using var r=new BinaryReader(File.OpenRead(item.File));
            Header(r);
            int textureCount=r.ReadInt32();
            bool cached=shelfTextures.TryGetValue(item.Key,out var textures) && textures.Length==textureCount && textures.All(t=>t);
            if(!cached) textures=new Texture2D[textureCount];
            for(int i=0;i<textureCount;i++)
            {
                byte[] png=r.ReadBytes(r.ReadInt32());
                if(cached) continue;
                var texture=new Texture2D(2,2,TextureFormat.RGBA32,true) {name="Library "+item.Key+" "+i,wrapMode=TextureWrapMode.Repeat,filterMode=FilterMode.Trilinear,anisoLevel=4};
                texture.LoadImage(png,true);
                textures[i]=texture;
            }
            shelfTextures[item.Key]=textures;
            int count=r.ReadInt32();
            // Placed entities register at once, so they already count in items.
            if(current.items.Count+created+count>256) throw new FormatException("World entity budget");
            var made=new List<Transform>();
            var owners=new List<(string,LifeSpec)>();
            int first=placed.Count,budget=cornerBudget;
            try
            {
                for(int e=0;e<count;e++)
                {
                    string local=r.ReadString(),name=r.ReadString();
                    int parent=r.ReadInt32();
                    Vector3 position=V3(r);
                    var rotation=new Quaternion(r.ReadSingle(),r.ReadSingle(),r.ReadSingle(),r.ReadSingle());
                    Vector3 scale=V3(r);
                    string id=s.Id;
                    if(e>0)
                    {
                        id=s.Id+"_"+local;
                        if(id.Length>28) id=s.Id.Substring(0,Mathf.Min(s.Id.Length,22))+"_c"+e;
                        for(int n=2;current.items.ContainsKey(id) || pendingBuilds.ContainsKey(id);n++) id=id.Substring(0,Mathf.Min(id.Length,25))+"_"+n;
                    }
                    var go=new GameObject(id);
                    var t=go.transform;
                    made.Add(t);
                    if(e==0)
                    {
                        t.SetParent(current.root.transform,false);
                        t.position=Delta(s.Values);
                        t.rotation=Quaternion.Euler(0,s.Shelf.Turn,0)*rotation;
                        t.localScale=scale*(s.Shelf.Scale*.01f);
                    }
                    else if(parent>=0)
                    {
                        t.SetParent(made[parent],false);
                        t.localPosition=position;t.localRotation=rotation;t.localScale=scale;
                    }
                    else
                    {
                        t.SetParent(current.root.transform,false);
                        t.position=made[0].TransformPoint(position);
                        t.rotation=made[0].rotation*rotation;
                        t.localScale=Vector3.Scale(scale,made[0].localScale);
                    }
                    var filter=go.AddComponent<MeshFilter>();
                    var renderer=go.AddComponent<MeshRenderer>();
                    if(r.ReadBoolean())
                    {
                        var paint=new MaterialPropertyBlock();
                        paint.SetColor("_BaseColor",Rgba(r));
                        renderer.SetPropertyBlock(paint);
                    }
                    int total=r.ReadInt32();
                    if((cornerBudget-=total)<0) throw new FormatException("World vertex budget");
                    var points=new Vector3[total]; var normals=new Vector3[total]; var uv=new Vector2[total];
                    for(int i=0;i<total;i++) { points[i]=V3(r);normals[i]=V3(r);uv[i]=new Vector2(r.ReadSingle(),r.ReadSingle()); }
                    var mesh=new Mesh {name=id};
                    if(total>65535) mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
                    mesh.vertices=points;mesh.normals=normals;mesh.uv=uv;
                    int subs=r.ReadInt32();
                    mesh.subMeshCount=subs;
                    var slots=new Material[subs];
                    var solids=new HashSet<int>();
                    for(int k=0;k<subs;k++)
                    {
                        var corners=new int[r.ReadInt32()];
                        for(int i=0;i<corners.Length;i++) corners[i]=r.ReadInt32();
                        mesh.SetTriangles(corners,k,false);
                        if(r.ReadBoolean()) solids.Add(k);
                        if(!r.ReadBoolean()) { slots[k]=current.lit; continue; }
                        string surface=r.ReadString();
                        Texture tile=surface!=""?current.textures.Get(surface):null;
                        if(surface=="") { int index=r.ReadInt32(); if(index>=0) tile=textures[index]; }
                        var material=new Material(current.lit);
                        if(tile) { material.SetTexture("_BaseMap",tile);material.SetTexture("_EmissionMap",tile); }
                        material.SetColor("_BaseColor",Rgba(r));
                        material.SetColor("_EmissionColor",Rgba(r));
                        material.SetFloat("_Metallic",r.ReadSingle());
                        material.SetFloat("_Smoothness",r.ReadSingle());
                        material.SetFloat("_Cull",r.ReadSingle());
                        slots[k]=material;
                        current.finishes.Add(material);
                    }
                    mesh.RecalculateBounds();
                    mesh.RecalculateTangents();
                    filter.sharedMesh=mesh;
                    renderer.sharedMaterials=slots;
                    current.meshes.Add(mesh);
                    if(solids.Count>0) closedSlots[mesh]=solids;
                    current.items.Add(id,t);
                    placed.Add(id);
                    current.names[id]=e==0 && s.Name!=null?s.Name:name!=""?name:item.Name;
                    var labels=new Dictionary<string,string>();
                    int parts=r.ReadInt32();
                    for(int p=0;p<parts;p++)
                    {
                        string key=id+"."+r.ReadString();
                        labels[key]=r.ReadString();
                        var region=new Region {renderer=renderer,mesh=mesh,index=r.ReadInt32(),description=r.ReadString(),relief=r.ReadInt32()};
                        int lamp=r.ReadInt32();
                        if(lamp>0) { region.lamp=new int[lamp]; for(int i=0;i<lamp;i++) region.lamp[i]=r.ReadInt32(); }
                        region.corners=mesh.GetTriangles(region.index);
                        if(slots[region.index]!=current.lit) Relief(slots[region.index],region.relief);
                        regions[key]=region;
                    }
                    if(parts>0) current.components[id]=labels;
                    int attachments=r.ReadInt32();
                    for(int a=0;a<attachments;a++) owners.Add((id,LifeSpec.Unpack(r)));
                }
            }
            catch
            {
                cornerBudget=budget;
                foreach(var t in made) if(t && !current.items.ContainsValue(t)) Destroy(t.gameObject);
                for(int i=placed.Count-1;i>=first;i--) { RemoveEntity(placed[i]); placed.RemoveAt(i); }
                throw;
            }
            foreach(var (owner,spec) in owners)
                try { spec.Owner=owner; PreviewLife(spec); }
                catch(FormatException e) { Debug.Log("[Library] attachment skipped / "+e.Message); }
        }
    }
}
#endif
