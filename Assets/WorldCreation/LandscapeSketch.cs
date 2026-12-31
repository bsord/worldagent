#if UNITY_EDITOR_WIN || ((UNITY_ANDROID || UNITY_STANDALONE_WIN) && !UNITY_EDITOR)
using System.Collections.Generic;
using System.Linq;
using System.Text;
using UnityEngine;

namespace WorldCreation
{
    // Sketching: the user paints rough strokes onto the world (cursor drag on desktop, controller ray on Quest).
    // The strokes go to the agent with the next request as world-space polylines to be turned into real geometry.
    public sealed partial class LakeOverlook
    {
        internal static readonly (string Name,Color32 Ink)[] Inks={
            ("white",new Color32(245,245,240,255)),("red",new Color32(226,62,48,255)),("orange",new Color32(240,150,40,255)),
            ("yellow",new Color32(245,215,60,255)),("green",new Color32(70,170,80,255)),("blue",new Color32(60,130,225,255)),
            ("brown",new Color32(130,88,52,255)),("gray",new Color32(125,130,135,255)),("black",new Color32(30,30,34,255))};
        sealed class Stroke
        {
            public int Ink;
            public readonly List<Vector3> Points=new();
            public LineRenderer Line;
            public float Width;
        }
        internal const int StrokeLimit=24;
        readonly List<Stroke> strokes=new();
        Stroke drawing;
        Transform sketchRoot;
        Material strokeLook;
        float strokeDepth;
        bool sketchSent;
        internal int SketchInk;
        internal int SketchCount=>strokes.Count;
        internal bool Sketching=>drawing!=null;

        // Where a paint ray lands: the touched surface, otherwise the same distance as the previous point so a
        // stroke can leave a surface and continue through the air, otherwise the ground plane.
        Vector3 Land(Ray ray,bool first)
        {
            if(Reach(ray,out float distance,out _,out _,out _)) strokeDepth=distance;
            else if(first)
            {
                strokeDepth=ray.direction.y<-.02f ? Mathf.Min(-ray.origin.y/ray.direction.y,120) : 12;
            }
            return ray.GetPoint(strokeDepth);
        }

        internal void SketchTo(Ray ray)
        {
            if(current==null || Busy) return;
            if(drawing==null)
            {
                if(sketchSent) ClearSketch();
                if(strokes.Count==StrokeLimit) { Destroy(strokes[0].Line.gameObject); strokes.RemoveAt(0); }
                if(!sketchRoot)
                {
                    sketchRoot=new GameObject("User sketch").transform;
                    sketchRoot.SetParent(transform,false);
                    strokeLook=new Material(Resources.Load<Shader>("WorldStroke"));
                }
                var point=Land(ray,true);
                var line=new GameObject("Stroke").AddComponent<LineRenderer>();
                line.transform.SetParent(sketchRoot,false);
                line.sharedMaterial=strokeLook;
                line.useWorldSpace=true;
                line.numCapVertices=4;
                line.numCornerVertices=3;
                line.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                line.startColor=line.endColor=Inks[SketchInk].Ink;
                drawing=new Stroke {Ink=SketchInk,Line=line,Width=Mathf.Clamp(strokeDepth*.012f,.015f,.6f)};
                line.startWidth=line.endWidth=drawing.Width;
                drawing.Points.Add(point);
                strokes.Add(drawing);
            }
            else
            {
                var point=Land(ray,false);
                if(Vector3.Distance(point,drawing.Points[drawing.Points.Count-1])<drawing.Width*.6f || drawing.Points.Count>=600) return;
                drawing.Points.Add(point);
            }
            drawing.Line.positionCount=drawing.Points.Count;
            drawing.Line.SetPositions(drawing.Points.ToArray());
        }

        internal void EndStroke()
        {
            if(drawing==null) return;
            if(drawing.Points.Count<2)
            {
                // A tap leaves a dot.
                drawing.Points.Add(drawing.Points[0]+Vector3.up*drawing.Width*.5f);
                drawing.Line.positionCount=2;
                drawing.Line.SetPositions(drawing.Points.ToArray());
            }
            drawing=null;
        }

        internal void UndoStroke()
        {
            if(strokes.Count==0) return;
            drawing=null;
            Destroy(strokes[strokes.Count-1].Line.gameObject);
            strokes.RemoveAt(strokes.Count-1);
        }

        internal void ClearSketch()
        {
            foreach(var s in strokes) if(s.Line) Destroy(s.Line.gameObject);
            strokes.Clear();
            drawing=null;
            sketchSent=false;
        }

        // Ramer-Douglas-Peucker so a long wobbly stroke costs the agent a few dozen numbers.
        static List<Vector3> Simplify(List<Vector3> points,float tolerance)
        {
            if(points.Count<3) return points;
            var keep=new bool[points.Count];
            keep[0]=keep[points.Count-1]=true;
            var spans=new Stack<(int,int)>();
            spans.Push((0,points.Count-1));
            while(spans.Count>0)
            {
                var (a,b)=spans.Pop();
                float worst=0;
                int at=-1;
                Vector3 along=points[b]-points[a];
                for(int i=a+1;i<b;i++)
                {
                    Vector3 to=points[i]-points[a];
                    float d=along.sqrMagnitude<1e-8f?to.magnitude:Vector3.Cross(along.normalized,to).magnitude;
                    if(d>worst) { worst=d;at=i; }
                }
                if(at<0 || worst<tolerance) continue;
                keep[at]=true;
                spans.Push((a,at));
                spans.Push((at,b));
            }
            return points.Where((p,i)=>keep[i]).ToList();
        }

        string SketchInfo()
        {
            EndStroke();
            if(strokes.Count==0) return "";
            var all=strokes.SelectMany(s=>s.Points).ToList();
            var box=new Bounds(all[0],Vector3.zero);
            foreach(var p in all) box.Encapsulate(p);
            var text=new StringBuilder("The user SKETCHED a rough drawing in the world for this request. Each stroke is a painted line: color then world mm points x,y,z. "+
                "Read all strokes together as one hand drawing of what they want, the way a person would read a quick marker sketch: closed loops are outlines or footprints, "+
                "lines on the ground are paths, walls, shores or edges, upright shapes are silhouettes seen from the user's side, colors hint at material or meaning. "+
                "Build real, detailed, properly proportioned geometry in that place, at that size and with that overall shape. Never reproduce the wobbly line itself. "+
                $"Sketch bounds min {XYZ(box.min)} max {XYZ(box.max)}.\n");
            foreach(var s in strokes)
            {
                float tolerance=Mathf.Max(.02f,box.size.magnitude*.012f);
                var points=Simplify(s.Points,tolerance);
                while(points.Count>40) points=Simplify(points,tolerance*=1.5f);
                text.AppendLine(Inks[s.Ink].Name+" "+string.Join(" ",points.Select(XYZ)));
            }
            sketchSent=true;
            foreach(var s in strokes)
            {
                var faded=Inks[s.Ink].Ink;
                faded.a=110;
                s.Line.startColor=s.Line.endColor=faded;
            }
            return text.ToString();
        }
    }
}
#endif
