using System;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;

namespace WorldCreation
{
    public sealed partial class LakeOverlook
    {
        // The serialized project default lives in Resources/LanternBounds.json.
        // Adjust this live on Lake overlook without modifying the editable meshes.
        public Vector3 WorldHalfSize=new Vector3(256,256,256);
        [Serializable] sealed class BoxConfig { public Vector3 halfSize; }
        readonly Dictionary<Mesh,HashSet<int>> closedSlots=new();
        sealed class Display
        {
            internal Mesh original,cut;
            internal Matrix4x4 matrix;
            internal Vector3 size;
            internal int count;
            internal bool prior;
            internal string issue;
            internal Material[] materials;
        }
        readonly Dictionary<MeshRenderer,Display> clipped=new();
        readonly List<MeshFilter> visible=new();
        readonly List<MeshRenderer> release=new();
        MaterialPropertyBlock displayPaint;
        internal string BoxNotice {get;private set;}
        internal Mesh DisplayMesh(MeshRenderer r)=>clipped.TryGetValue(r,out var entry)?entry.cut:r.GetComponent<MeshFilter>().sharedMesh;

        void LoadBox()
        {
            var data=Resources.Load<TextAsset>("LanternBounds");
            if(data) WorldHalfSize=JsonUtility.FromJson<BoxConfig>(data.text).halfSize;
        }

        void ReleaseDisplay(MeshRenderer r)
        {
            var d=clipped[r];
            if(r) r.forceRenderingOff=d.prior;
            if(d.cut) Destroy(d.cut);
            clipped.Remove(r);
        }

        void ClearDisplay()
        {
            foreach(var r in clipped.Keys.ToArray()) ReleaseDisplay(r);
        }

        void LateUpdate()
        {
#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
            TickLife();
            DrawPointing();
#endif
            BoxNotice="";
            var h=WorldHalfSize;
            if(!(h.x>0 && h.y>0 && h.z>0) || float.IsInfinity(h.x+h.y+h.z))
            {
                BoxNotice="Invalid world half size - enter positive metres";
                ClearDisplay();
                return;
            }
            var box=new Bounds(Vector3.zero,h*2);
            foreach(var r in clipped.Keys)
                if(!r || !r.gameObject.activeInHierarchy) release.Add(r);
            foreach(var r in release) ReleaseDisplay(r);
            release.Clear();
            if(closedSlots.Count>0)
                foreach(var m in closedSlots.Keys.Where(m=>!m).ToArray()) closedSlots.Remove(m);
            GetComponentsInChildren(false,visible);
            foreach(var filter in visible)
            {
                var mesh=filter.sharedMesh;
                if(!mesh || !filter.TryGetComponent<MeshRenderer>(out var r)) continue;
                var bounds=r.bounds;
                if(box.Contains(bounds.min) && box.Contains(bounds.max))
                {
                    if(clipped.ContainsKey(r)) ReleaseDisplay(r);
                    continue;
                }
                if(!clipped.TryGetValue(r,out var d))
                {
                    clipped.Add(r,d=new Display {prior=r.forceRenderingOff});
                    r.forceRenderingOff=true;
                }
                var matrix=filter.transform.localToWorldMatrix;
                if(d.original!=mesh || !matrix.Equals(d.matrix) || !h.Equals(d.size) || d.count!=mesh.vertexCount)
                {
                    if(d.cut) Destroy(d.cut);
                    d.original=mesh;d.matrix=matrix;d.size=h;d.count=mesh.vertexCount;
                    d.materials=r.sharedMaterials;
                    d.cut=null;d.issue=null;
                    try
                    {
                        if(box.Intersects(bounds)) d.cut=BuildDisplay(mesh,matrix,h,out d.issue);
                        if(d.issue!=null) d.issue=r.name+" / "+d.issue+" / source retained";
                        else if(!d.cut) d.issue=r.name+" outside world box - source retained";
                    }
                    catch(FormatException ex) { d.issue=r.name+" / "+ex.Message+" / source retained"; }
                    if(d.issue!=null) Debug.LogWarning("[World box] "+d.issue);
                }
                if(d.issue!=null) BoxNotice=d.issue;
                if(!d.cut) continue;
                if(!r.enabled || d.prior) continue;
                displayPaint ??= new MaterialPropertyBlock();
                r.GetPropertyBlock(displayPaint);
                for(int i=0;i<d.cut.subMeshCount;i++)
                    if(d.cut.GetIndexCount(i)>0) Graphics.DrawMesh(d.cut,Matrix4x4.identity,d.materials[i],r.gameObject.layer,null,i,displayPaint);
            }
        }

        internal void InvalidateDisplay(MeshRenderer r)
        {
            if(clipped.ContainsKey(r)) ReleaseDisplay(r);
        }

        Mesh BuildDisplay(Mesh mesh,Matrix4x4 matrix,Vector3 h,out string issue)
        {
            issue=null;
            var points=mesh.vertices;
            var uv=mesh.uv;
            var dest=new List<Vector3>();
            var tex=new List<Vector2>();
            var slots=new List<int[]>();
            closedSlots.TryGetValue(mesh,out var solids);
            for(int slot=0;slot<mesh.subMeshCount;slot++)
            {
                var v=new List<WorldClip.V>();
                foreach(int j in mesh.GetTriangles(slot))
                {
                    var p=matrix.MultiplyPoint3x4(points[j]);
                    v.Add(new WorldClip.V(p.x,p.y,p.z,uv[j].x,uv[j].y));
                }
                List<WorldClip.V> cut;
                try { cut=WorldClip.Cut(v,new[]{h.x,h.y,h.z},solids!=null && solids.Contains(slot)); }
                catch(FormatException e)
                {
                    // Keep material indices stable and let subsequent slots draw.
                    issue=(issue==null?"":issue+"; ")+"part "+(slot+1)+" / "+e.Message;
                    slots.Add(Array.Empty<int>());
                    continue;
                }
                slots.Add(Enumerable.Range(dest.Count,cut.Count).ToArray());
                foreach(var item in cut)
                {
                    dest.Add(new Vector3(item.P.Item1,item.P.Item2,item.P.Item3));
                    tex.Add(new Vector2(item.U,item.W));
                }
            }
            if(dest.Count==0) return null;
            var result=new Mesh {name="World box display",indexFormat=UnityEngine.Rendering.IndexFormat.UInt32};
            result.SetVertices(dest);
            result.SetUVs(0,tex);
            result.subMeshCount=slots.Count;
            for(int i=0;i<slots.Count;i++) result.SetTriangles(slots[i],i,false);
            result.RecalculateBounds();
            result.RecalculateNormals();
            result.RecalculateTangents();
            return result;
        }
    }
}
