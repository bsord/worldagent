#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        const string Site="house";
        sealed class Rebuild
        {
            public string Target=Site;
            public WorldBuild Design=new();
            public IEnumerator<WorldBuild.Part> Stream;
            public MeshRenderer Renderer;
            public MeshFilter Filter;
            public Mesh Original,Preview;
            public Material[] OriginalSlots;
            public MaterialPropertyBlock OriginalPaint=new();
            public List<Material> Slots=new();
            public List<Vector3> Positions=new(),Normals=new();
            public List<Vector2> UV=new();
            public List<int[]> Faces=new();
            public int Remaining;
        }
        Rebuild rebuilding;
        bool localReplay;

        internal bool StartRebuild(string prompt,IResponseLines source,string[] replay=null)
        {
            if(Busy || current==null) return false;
            if(!current.items.TryGetValue(Site,out var site) || site.parent.name!="boathouse" ||
                !regions.Keys.Any(k=>k.StartsWith(Site+".",StringComparison.Ordinal)))
            {
                notice="Replay Lantern Sound to enable the house site";
                noticeUntil=Time.realtimeSinceStartupAsDouble+6;
                return false;
            }
            string existing=current.names.TryGetValue(Site,out var name) ? name : "Lakeside cottage";
            existing+=" / "+string.Join(", ",regions.Where(k=>k.Key.StartsWith(Site+".",StringComparison.Ordinal))
                .Select(k=>k.Key+" "+(current.components.TryGetValue(Site,out var parts)?parts[k.Key]+" ":"")+k.Value.description));
            string input;
            try { input=WorldBuild.Input(prompt,existing); }
            catch(FormatException e) { notice=e.Message; noticeUntil=Time.realtimeSinceStartupAsDouble+5; return false; }

            var b=new Rebuild {Renderer=site.GetComponent<MeshRenderer>(),Filter=site.GetComponent<MeshFilter>()};
            b.Original=b.Filter.sharedMesh;
            b.OriginalSlots=b.Renderer.sharedMaterials;
            b.Renderer.GetPropertyBlock(b.OriginalPaint);
            b.Remaining=150000-current.meshes.Sum(m=>m.vertexCount)+b.Original.vertexCount;
            localReplay=replay!=null;
            b.Stream=(localReplay ? ReplayParts(b.Design,replay) : b.Design.Read(input,source)).GetEnumerator();
            rebuilding=b;
            baseRevision=Revision;
            submitted=Time.realtimeSinceStartupAsDouble;
            confirmed=false;
            agentEditing=true;
            if(localReplay) { Status="Local castle replay"; return true; }
            Status="Waiting for design / "+Site;
            Debug.Log($"[World build] {QuestOpenAI.Model} / {QuestOpenAI.Cap} tokens / {Site} / world {Revision}");
            return true;
        }

        void TickRebuild()
        {
            var b=rebuilding;
            try
            {
                if(Revision!=baseRevision || b.Filter.sharedMesh!=(b.Preview ? b.Preview : b.Original))
                    throw new FormatException("Stale build");
                double now=Time.realtimeSinceStartupAsDouble;
                if(now-submitted>QuestOpenAI.Timeout+10) throw new FormatException("Rebuild timeout");
                if(!confirmed)
                {
                    if(b.Stream.MoveNext())
                    {
                        if(b.Stream.Current!=null) ShowPart(b,b.Stream.Current);
                        return;
                    }
                    b.Stream.Dispose();
                    b.Stream=null;
                    confirmed=true;
                    settle=now+1.2;
                    Status=$"Validated / {b.Design.Parts.Count} solids / committing";
                    return;
                }
                if(now>=settle) CommitRebuild(b);
            }
            catch(Exception e)
            {
                RollbackRebuild($"after {b.Faces.Count} parts / "+(e is FormatException ? e.Message : e.GetType().Name));
            }
        }

        static void Physical(Material mat,string surface,Color tint,int[] look)
        {
            mat.SetFloat("_Metallic",look!=null?look[0]*.01f:surface=="metal"?.85f:0f);
            mat.SetFloat("_Smoothness",look!=null?1-look[1]*.01f:surface=="metal"?.64f:surface=="wood"?.32f:.18f);
            mat.SetColor("_EmissionColor",tint*(look!=null?look[2]*.01f:0f));
        }
        void ShowPart(Rebuild b,WorldBuild.Part part)
        {
            if(b.Design.Corners>b.Remaining) throw new FormatException("Scene vertex limit");
            if(!b.Preview) b.Preview=new Mesh {name=b.Target};
            var tile=current.textures.Get(part.Surface);
            var material=new Material(current.lit);
            if(part.Open) material.SetFloat("_Cull",0);
            else
            {
                if(!closedSlots.TryGetValue(b.Preview,out var solids))
                    closedSlots.Add(b.Preview,solids=new HashSet<int>());
                solids.Add(b.Slots.Count);
            }
            b.Slots.Add(material);
            ColorUtility.TryParseHtmlString("#"+part.Tint,out Color tint);
            material.SetTexture("_BaseMap",tile);
            material.SetTexture("_EmissionMap",tile);
            material.SetColor("_BaseColor",tint);
            Physical(material,part.Surface,tint,part.Look);
            var uv=SurfacePalette.Project(part.Points,part.Faces,part.Surface=="brick" ? .52f : 1.1f);
            part.Mapping?.Apply(uv,part.Points,part.Faces,part.Surface=="brick"?.52f:1.1f);
            var triangles=new int[part.Faces.Length];
            for(int i=0;i<triangles.Length;i++)
            {
                int j=part.Faces[i]*3;
                triangles[i]=b.Positions.Count;
                b.Positions.Add(new Vector3(part.Points[j],part.Points[j+1],part.Points[j+2]));
                if(part.CornerNormals!=null)
                {
                    var normals=part.CornerNormals;
                    b.Normals.Add(new Vector3(normals[3*i],normals[3*i+1],normals[3*i+2]));
                }
                else if(i%3==2)
                {
                    int last=b.Positions.Count-1;
                    Vector3 n=Vector3.Cross(b.Positions[last-1]-b.Positions[last-2],b.Positions[last]-b.Positions[last-2]);
                    n/=n.magnitude;
                    b.Normals.Add(n); b.Normals.Add(n); b.Normals.Add(n);
                }
                b.UV.Add(new Vector2(uv[2*i],uv[2*i+1]));
            }
            b.Faces.Add(triangles);
            b.Preview.Clear(false);
            b.Preview.SetVertices(b.Positions);
            b.Preview.SetUVs(0,b.UV);
            b.Preview.subMeshCount=b.Faces.Count;
            for(int i=0;i<b.Faces.Count;i++) b.Preview.SetTriangles(b.Faces[i],i,false);
            b.Preview.RecalculateBounds();
            b.Preview.SetNormals(b.Normals);
            b.Filter.sharedMesh=b.Preview;
            b.Renderer.sharedMaterials=b.Slots.ToArray();
            b.Renderer.SetPropertyBlock(null);
            Status=$"Forming / {b.Faces.Count} solids / {part.Name}";
            Debug.Log($"[World build] preview {b.Target}.{part.Id} / {part.Surface} / {b.Positions.Count/3} triangles / {(Time.realtimeSinceStartupAsDouble-submitted)*1000:F0} ms");
        }

        void CommitRebuild(Rebuild b)
        {
            PublishBuild(b);
            Revision++;
            RefreshLighting();
            rebuilding=null;
            agentEditing=false;
            notice=Status=$"{b.Design.Name} / {b.Design.Parts.Count} parts / world {Revision}";
            noticeUntil=Time.realtimeSinceStartupAsDouble+10;
            Debug.Log($"[World build] committed {Site} / {Status}");
        }

        void PublishBuild(Rebuild b)
        {
            b.Preview.RecalculateTangents();
            var next=new Dictionary<string,Region>(regions);
            foreach(var key in regions.Keys.Where(k=>k.StartsWith(b.Target+".",StringComparison.Ordinal))) next.Remove(key);
            var names=new Dictionary<string,string>();
            for(int i=0;i<b.Design.Parts.Count;i++)
            {
                var part=b.Design.Parts[i];
                int power=Strength(part.Surface,part.Relief);
                Relief(b.Slots[i],power);
                string key=b.Target+"."+part.Id;
                names.Add(key,part.Name);
                next.Add(key,new Region {renderer=b.Renderer,mesh=b.Preview,index=i,corners=b.Faces[i],mapping=part.Mapping,lamp=part.Lamp,relief=power,
                    description=part.Surface+" "+part.Tint+(part.Look==null?"":" look "+string.Join(",",part.Look))});
            }
            current.components[b.Target]=names;
            current.names[b.Target]=b.Design.Name;
            current.meshes.Add(b.Preview);
            current.finishes.AddRange(b.Slots);
            regions=next;
            if(b.Original) { current.meshes.Remove(b.Original); Destroy(b.Original); }
            foreach(var slot in b.OriginalSlots)
                if(current.finishes.Remove(slot)) Destroy(slot);

        }

        void RollbackRebuild(string reason)
        {
            var b=rebuilding;
            rebuilding=null;
            agentEditing=false;
            RestoreBuild(b);
            notice=Status=$"Rolled back / {reason} / world {Revision}";
            noticeUntil=Time.realtimeSinceStartupAsDouble+10;
            Debug.Log($"[World build] {Status}");
        }

        void RestoreBuild(Rebuild b)
        {
            if(b.Filter) b.Filter.sharedMesh=b.Original;
            if(b.Renderer)
            {
                b.Renderer.sharedMaterials=b.OriginalSlots;
                b.Renderer.SetPropertyBlock(b.OriginalPaint);
            }
            if(b.Preview) Destroy(b.Preview);
            foreach(var slot in b.Slots) Destroy(slot);
            b.Stream?.Dispose();
        }

        static IEnumerable<WorldBuild.Part> ReplayParts(WorldBuild design,string[] lines)
        {
            foreach(string line in lines)
            {
                var part=design.Accept(line);
                if(part==null) continue;
                yield return part;
                double next=Time.realtimeSinceStartupAsDouble+.08;
                while(Time.realtimeSinceStartupAsDouble<next) yield return null;
            }
            if(!design.Closed) throw new FormatException("Incomplete local design");
        }

        public void ReplayCastle()
        {
            if(Busy) return;
            try
            {
                var path=System.IO.Path.Combine(Root,"WorldExchange","landscape","rosebrick.jsonl");
                using var f=System.IO.File.OpenRead(path);
                if(f.Length>24576) throw new FormatException();
                using var reader=new System.IO.StreamReader(f);
                var lines=reader.ReadToEnd().TrimEnd('\r','\n').Replace("\r","").Split('\n');
                if(lines.Length!=42) throw new FormatException();
                StartRebuild("Local replay",null,lines);
            }
            catch(Exception e) when(e is System.IO.IOException || e is UnauthorizedAccessException || e is FormatException)
            { notice="Castle replay file missing or invalid"; noticeUntil=Time.realtimeSinceStartupAsDouble+6; }
        }
    }
}
#endif
