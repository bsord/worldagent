#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace WorldCreation
{
    // Pointing: the user marks entities, parts or spots (cursor on desktop, controller ray on Quest).
    // The marks are highlighted and sent with the next request so "this", "that" and "here" resolve.
    public sealed partial class LakeOverlook
    {
        internal sealed class Pointed
        {
            public string Id,Part,Label;
            public bool Whole;
            public List<string> Members;
            public Vector3 At;
        }
        internal const int PointLimit=6;
        internal readonly List<Pointed> Pointing=new();
        Material pickLook;
        Mesh pickDot;

        internal string PointingLabel=>string.Join(", ",Pointing.Select(p=>p.Label));

        // Marks what the ray touches, or unmarks it when it was already marked. Returns the label, or null for a miss.
        // whole marks the complete thing: the top entity of the touched one together with every child entity.
        internal string Point(Ray ray,float reach=600,bool whole=false)
        {
            if(current==null || Busy) return null;
            Reach(ray,out float best,out string id,out int slot,out MeshRenderer hit,reach);
            // Small or distant things such as birds are nearly impossible to touch exactly:
            // a near miss within about two degrees marks them when nothing closer is in the way.
            float nearest=2f;
            string close=null;
            foreach(var pair in current.items)
            {
                var t=pair.Value;
                var renderer=t?t.GetComponent<MeshRenderer>():null;
                if(!renderer || !renderer.enabled) continue;
                var box=renderer.bounds;
                Vector3 to=box.center-ray.origin;
                float away=to.magnitude;
                if(away<.01f || away>=best || box.extents.magnitude>away*.06f) continue;
                float angle=Vector3.Angle(ray.direction,to)-Mathf.Atan2(box.extents.magnitude,away)*Mathf.Rad2Deg;
                if(angle>=nearest) continue;
                nearest=angle;close=pair.Key;
            }
            if(close!=null)
            {
                id=close;slot=-1;hit=null;
                var box=current.items[close].GetComponent<MeshRenderer>().bounds;
                best=Vector3.Dot(box.center-ray.origin,ray.direction);
            }
            if(id==null) return null;
            if(whole)
            {
                var ids=current.items.ToDictionary(p=>p.Value,p=>p.Key);
                var top=current.items[id];
                while(top.parent && ids.ContainsKey(top.parent)) top=top.parent;
                var family=new List<Transform>();
                Family(top,ids,family);
                string topId=ids[top];
                var members=family.Select(t=>ids[t]).ToList();
                bool had=Pointing.Any(p=>p.Whole && p.Id==topId);
                Pointing.RemoveAll(p=>members.Contains(p.Id));
                string title=current.names.TryGetValue(topId,out var known)?known:topId.Replace('_',' ');
                if(had) return title;
                if(Pointing.Count==PointLimit) Pointing.RemoveAt(0);
                Pointing.Add(new Pointed {Id=topId,Whole=true,Members=members,Label="all of "+title,At=ray.GetPoint(best)});
                return title;
            }
            string part=regions.Where(r=>r.Value.renderer==hit && r.Value.index==slot).Select(r=>r.Key).FirstOrDefault();
            var same=Pointing.FindIndex(p=>p.Id==id && p.Part==part);
            if(same>=0)
            {
                string removed=Pointing[same].Label;
                Pointing.RemoveAt(same);
                return removed;
            }
            string label=current.names.TryGetValue(id,out var name)?name:id;
            if(part!=null && current.components.TryGetValue(id,out var parts) && parts.TryGetValue(part,out var partName) && partName!="")
                label=partName;
            if(Pointing.Count==PointLimit) Pointing.RemoveAt(0);
            Pointing.Add(new Pointed {Id=id,Part=part,Label=label,At=ray.GetPoint(best)});
            return label;
        }

        // Nearest surface the ray touches among all entities.
        bool Reach(Ray ray,out float best,out string id,out int slot,out MeshRenderer hit,float reach=600)
        {
            best=reach;id=null;slot=0;hit=null;
            if(current==null) return false;
            foreach(var pair in current.items)
            {
                var t=pair.Value;
                if(!t) continue;
                var renderer=t.GetComponent<MeshRenderer>();
                var filter=t.GetComponent<MeshFilter>();
                if(!renderer || !renderer.enabled || !filter || !filter.sharedMesh) continue;
                if(!renderer.bounds.IntersectRay(ray,out float near) || near>=best) continue;
                var mesh=filter.sharedMesh;
                if(!mesh.isReadable) continue;
                var local=new Ray(t.InverseTransformPoint(ray.origin),t.InverseTransformDirection(ray.direction));
                if(!pickCache.TryGetValue(mesh,out var shape))
                    pickCache[mesh]=shape=(mesh.vertices,Enumerable.Range(0,mesh.subMeshCount).Select(mesh.GetTriangles).ToArray());
                var points=shape.Item1;
                for(int s=0;s<shape.Item2.Length;s++)
                {
                    var corners=shape.Item2[s];
                    for(int i=0;i+2<corners.Length;i+=3)
                    {
                        if(!Touch(local,points[corners[i]],points[corners[i+1]],points[corners[i+2]],out float d)) continue;
                        float distance=Vector3.Distance(ray.origin,t.TransformPoint(local.GetPoint(d)));
                        if(distance>=best) continue;
                        best=distance;id=pair.Key;slot=s;hit=renderer;
                    }
                }
            }
            return id!=null;
        }

        static bool Touch(Ray ray,Vector3 a,Vector3 b,Vector3 c,out float distance)
        {
            distance=0;
            Vector3 ab=b-a,ac=c-a,p=Vector3.Cross(ray.direction,ac);
            float det=Vector3.Dot(ab,p);
            if(det>-1e-9f && det<1e-9f) return false;
            float inv=1/det;
            Vector3 s=ray.origin-a;
            float u=Vector3.Dot(s,p)*inv;
            if(u<0 || u>1) return false;
            Vector3 q=Vector3.Cross(s,ab);
            float v=Vector3.Dot(ray.direction,q)*inv;
            if(v<0 || u+v>1) return false;
            distance=Vector3.Dot(ac,q)*inv;
            return distance>1e-5f;
        }

        // Mesh data for ray tests, dropped whenever an edit starts because edits change meshes.
        readonly Dictionary<Mesh,(Vector3[],int[][])> pickCache=new();
        internal void ClearPointing() { Pointing.Clear(); pickCache.Clear(); }

        string PointingInfo()
        {
            Pointing.RemoveAll(p=>!current.items.ContainsKey(p.Id));
            if(Pointing.Count==0) return "";
            var text=new StringBuilder("The user is POINTING at these right now, in order. Words like this, that, it, these, here and there in the request mean them. touched is the exact world mm spot, use it for here/there placement:\n");
            foreach(var p in Pointing)
                text.AppendLine($"{p.Id}{(p.Part==null?"":" part "+p.Part)}{(p.Whole?" WHOLE THING"+(p.Members.Count>1?" including its child entities "+string.Join(",",p.Members.Skip(1)):""):"")} / {p.Label} / touched {XYZ(p.At)}");
            return text.ToString();
        }

        void DrawPointing()
        {
            if(Pointing.Count==0 || current==null) return;
            if(!pickLook)
            {
                pickLook=new Material(Resources.Load<Shader>("WorldPick"));
                pickDot=Resources.GetBuiltinResource<Mesh>("Sphere.fbx");
            }
            float pulse=.3f+.14f*Mathf.Sin(Time.unscaledTime*5);
            pickLook.color=new Color(.3f,1f,.85f,Busy?.12f:pulse);
            foreach(var p in Pointing.Where(p=>p.Whole))
                foreach(string member in p.Members)
                    if(current.items.TryGetValue(member,out var piece) && piece && piece.GetComponent<MeshRenderer>().enabled)
                    {
                        var shape=piece.GetComponent<MeshFilter>().sharedMesh;
                        for(int s=0;s<shape.subMeshCount;s++) Graphics.DrawMesh(shape,piece.localToWorldMatrix,pickLook,0,null,s);
                    }
            foreach(var p in Pointing)
            {
                if(!current.items.TryGetValue(p.Id,out var t) || !t) continue;
                if(p.Whole)
                {
                    float dot=Mathf.Clamp(Vector3.Distance(p.At,Camera.main?Camera.main.transform.position:p.At)*.012f,.03f,1.5f);
                    Graphics.DrawMesh(pickDot,Matrix4x4.TRS(p.At,Quaternion.identity,Vector3.one*dot),pickLook,0);
                    continue;
                }
                var mesh=t.GetComponent<MeshFilter>().sharedMesh;
                int only=p.Part!=null && regions.TryGetValue(p.Part,out var region) ? region.index : -1;
                // Very large surfaces such as terrain or water are marked by the touched spot alone.
                bool vast=only<0 && t.GetComponent<MeshRenderer>().bounds.size.magnitude>40;
                if(!vast)
                    for(int s=0;s<mesh.subMeshCount;s++)
                        if(only<0 || s==only) Graphics.DrawMesh(mesh,t.localToWorldMatrix,pickLook,0,null,s);
                float size=Mathf.Clamp(Vector3.Distance(p.At,Camera.main?Camera.main.transform.position:p.At)*.012f,.03f,1.5f);
                Graphics.DrawMesh(pickDot,Matrix4x4.TRS(p.At,Quaternion.identity,Vector3.one*size),pickLook,0);
            }
        }
    }
}
#endif
