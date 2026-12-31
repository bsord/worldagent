#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        sealed class Region
        {
            public MeshRenderer renderer;
            public Mesh mesh;
            public int index;
            public int[] lamp;
            public int relief;
            public int[] corners;
            public string description;
            public CurvedParts.Wrap mapping;
        }
        sealed class Change
        {
            public Region region;
            public WorldFinish command;
            public Material previous, preview;
            public Vector2[] uv;
        }
        Dictionary<string,Region> regions=new(),draftRegions=new();
        readonly List<Change> changes=new();
        IEnumerator<WorldFinish> records;
        int baseRevision;
        double submitted,settle,noticeUntil;
        bool confirmed;
        string notice;
        public string FinishNotice => Reviewing ? Status : agentEditing ? $"{Status}    /    {Time.realtimeSinceStartupAsDouble-submitted:F1}s    /    Esc cancels" :
            Time.realtimeSinceStartupAsDouble<noticeUntil ? notice : "";

        // LWS1 has unique display corners. Partition only the authored atlas,
        // retaining the original UVs and face order within each material.
        void RegisterRegions(GameObject go,Mesh mesh,float[] v)
        {
            var groups=new Dictionary<string,List<int>>();
            var rest=new List<int>();
            for(int i=0;i<mesh.vertexCount;i+=3)
            {
                string Key(int j)=>WorldFinish.Region(go.name,v[5*j+3],v[5*j+4]);
                string name=Key(i);
                var list=rest;
                if(name!=null && Key(i+1)==name && Key(i+2)==name)
                {
                    if(!groups.TryGetValue(name,out list)) groups.Add(name,list=new List<int>());
                }
                list.Add(i);list.Add(i+1);list.Add(i+2);
            }
            if(groups.Count==0) return;
            var renderer=go.GetComponent<MeshRenderer>();
            mesh.subMeshCount=groups.Count+1;
            mesh.SetTriangles(rest,0,false);
            int index=0;
            foreach(var g in groups)
            {
                mesh.SetTriangles(g.Value,++index,false);
                draftRegions.Add(g.Key,new Region {renderer=renderer,mesh=mesh,index=index,corners=g.Value.ToArray(),
                    description=WorldFinish.Original(g.Key)});
            }
            renderer.sharedMaterials=Enumerable.Repeat(draft.lit,groups.Count+1).ToArray();
        }

        void ForgetRegions(string id)
        {
            foreach(string key in regions.Keys.Where(k=>k.StartsWith(id+".",StringComparison.Ordinal)).ToArray())
            {
                var region=regions[key];
                var previous=region.renderer.sharedMaterials[region.index];
                if(current.finishes.Remove(previous)) Destroy(previous);
                regions.Remove(key);
            }
            current.items[id].GetComponent<MeshRenderer>().sharedMaterials=new[]{current.lit};
        }

        internal bool StartFinish(string prompt,IResponseLines provider)
        {
            if(Busy || current==null) return false;
            var catalog=regions.Where(p=>Tint(p.Value.renderer.transform)=="atlas")
                .ToDictionary(p=>p.Key,p=>p.Value.description);
            if(current.names.TryGetValue("house",out var label) && current.components.TryGetValue("house",out var parts))
                foreach(var pair in parts)
                    if(catalog.ContainsKey(pair.Key)) catalog[pair.Key]=label+" / "+pair.Value+" / "+catalog[pair.Key];
            string input;
            try { input=WorldFinish.Input(prompt,catalog); }
            catch(FormatException e) { notice=e.Message; noticeUntil=Time.realtimeSinceStartupAsDouble+5; return false; }
            records=WorldFinish.Read(input,catalog,provider).GetEnumerator();
            baseRevision=Revision;
            submitted=Time.realtimeSinceStartupAsDouble;
            confirmed=false;
            agentEditing=true;
            Status="Waiting for agent";
            Debug.Log($"[World edit] {QuestOpenAI.Model} / cap {WorldFinish.Cap} / revision {Revision} / {catalog.Count} regions");
            return true;
        }

        void TickFinish()
        {
            double now=Time.realtimeSinceStartupAsDouble;
            try
            {
                if(Revision!=baseRevision) throw new FormatException("Stale world revision");
                if(now-submitted>QuestOpenAI.Timeout+5) throw new FormatException("Agent timeout");
                if(!confirmed)
                {
                    if(records.MoveNext())
                    {
                        if(records.Current!=null) Preview(records.Current);
                        return;
                    }
                    confirmed=true;
                    settle=now+.85;
                    Status="Confirmed / highlighting "+string.Join(", ",changes.Select(c=>c.command.Target));
                }
                double remaining=settle-now;
                if(remaining<=0) { EndFinish(true,"Applied"); return; }
                foreach(var c in changes)
                    c.preview.SetColor("_EmissionColor",new Color(.23f,.23f,.23f)+
                        new Color(.07f,.52f,.65f)*(float)remaining);
            }
            catch(Exception e)
            {
                EndFinish(false,e is FormatException ? e.Message : e.GetType().Name);
            }
        }

        void Preview(WorldFinish command)
        {
            var r=regions[command.Target];
            var materials=r.renderer.sharedMaterials;
            var uv=r.mesh.uv;
            var c=new Change {region=r,command=command,previous=materials[r.index],uv=(Vector2[])uv.Clone(),
                              preview=new Material(current.lit)};
            changes.Add(c);
            var points=r.mesh.vertices;
            var xyz=new float[points.Length*3];
            for(int i=0;i<xyz.Length;i++) xyz[i]=points[i/3][i%3];
            var projected=SurfacePalette.Project(xyz,r.corners,1000f/command.Tile);
            r.mapping?.Apply(projected,xyz,r.corners,1000f/command.Tile);
            for(int i=0;i<r.corners.Length;i++) uv[r.corners[i]]=new Vector2(projected[2*i],projected[2*i+1]);
            if(command.Fit)
            {
                var area=new Bounds(points[r.corners[0]],Vector3.zero);
                foreach(int k in r.corners)area.Encapsulate(points[k]);
                int x=area.size.x>=area.size.z?0:2;
                int y=area.size.y>=Mathf.Min(area.size.x,area.size.z)?1:2-x;
                foreach(int k in r.corners)
                    uv[k]=new Vector2(1-Mathf.InverseLerp(area.min[x],area.max[x],points[k][x]),
                        Mathf.InverseLerp(area.min[y],area.max[y],points[k][y]));
            }
            var tile=current.textures.Get(command.Surface);
            ColorUtility.TryParseHtmlString("#"+command.Tint,out var tint);
            c.preview.SetTexture("_BaseMap",tile);
            c.preview.SetTexture("_EmissionMap",tile);
            c.preview.SetColor("_BaseColor",tint);
            Physical(c.preview,command.Surface,tint,command.Look);
            c.preview.SetFloat("_Cull",c.previous.GetFloat("_Cull"));
            InvalidateDisplay(r.renderer);
            materials[r.index]=c.preview;
            r.mesh.uv=uv;
            r.renderer.sharedMaterials=materials;
            Status="Preview / "+command.Target+" / "+command.Surface;
            Debug.Log($"[World edit] preview {command.Target} / {command.Description} / {r.corners.Length/3} triangles");
        }

        void EndFinish(bool commit,string message)
        {
            agentEditing=false;
            records?.Dispose();
            records=null;
            if(commit) message+=" "+string.Join(", ",changes.Select(c=>c.command.Target+" "+c.command.Surface));
            FinishMaterials(commit);
            if(commit) { Revision++;RefreshLighting(); }
            else message="Rolled back / "+message;
            notice=Status=$"{message} / world {Revision}";
            noticeUntil=Time.realtimeSinceStartupAsDouble+9;
            Debug.Log("[World edit] "+notice);
        }

        void FinishMaterials(bool commit)
        {
            var refreshed=new HashSet<Mesh>();
            for(int i=changes.Count-1;i>=0;i--)
            {
                var c=changes[i];
                var r=c.region;
                if(commit)
                {
                    ColorUtility.TryParseHtmlString("#"+c.command.Tint,out var tint);
                    Physical(c.preview,c.command.Surface,tint,c.command.Look);
                    if(c.command.SetLamp)r.lamp=c.command.Lamp;
                    r.relief=Strength(c.command.Surface,c.command.Relief);
                    if(refreshed.Add(r.mesh))r.mesh.RecalculateTangents();
                    Relief(c.preview,r.relief);
                    if(current.finishes.Remove(c.previous)) Destroy(c.previous);
                    current.finishes.Add(c.preview);
                    r.description=c.command.Description;
                }
                else
                {
                    if(r.mesh) r.mesh.uv=c.uv;
                    if(r.renderer)
                    {
                        var slots=r.renderer.sharedMaterials;
                        slots[r.index]=c.previous;
                        r.renderer.sharedMaterials=slots;
                        InvalidateDisplay(r.renderer);
                    }
                    Destroy(c.preview);
                }
            }
            changes.Clear();
        }
    }
}
#endif
