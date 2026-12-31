#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldCreation
{
    // Only runs for explicitly solid output, after the original topology passes
    // MeshAssembly. A single embedded height field can be swept into a shell.
    internal static class GeneratedSolid
    {
        readonly struct V
        {
            internal readonly double x,y,z;
            internal V(double x,double y,double z) { this.x=x; this.y=y; this.z=z; }
            public static V operator +(V a,V b)=>new V(a.x+b.x,a.y+b.y,a.z+b.z);
            public static V operator -(V a,V b)=>new V(a.x-b.x,a.y-b.y,a.z-b.z);
            public static V operator *(V a,double s)=>new V(a.x*s,a.y*s,a.z*s);
            internal V Cross(V b)=>new V(y*b.z-z*b.y,z*b.x-x*b.z,x*b.y-y*b.x);
            internal double Dot(V b)=>x*b.x+y*b.y+z*b.z;
            internal double Length=>Math.Sqrt(Dot(this));
        }

        static void Check(bool ok,string reason)
        {
            if (!ok) throw new FormatException("Solid / "+reason);
        }

        internal static WorldPlan.Part Finish(WorldPlan.Part part,WorldPlan scene,string token,bool landscape=false,bool tessellated=false)
        {
            var p=part.Points;
            var f=part.Faces;
            int n=p.Length/3;
            Check(n>=3 && n<=(tessellated?2002:192) && f.Length<=(tessellated?4000:384)*3,"invalid solid budget");
            V Point(int i)=>new V(p[3*i],p[3*i+1],p[3*i+2]);
            var adj=new List<int>[n];
            var edges=new HashSet<int>();
            V area=new V();
            double volume=0;
            for (int i=0;i<f.Length;i+=3)
            {
                V a=Point(f[i]), b=Point(f[i+1]), c=Point(f[i+2]);
                V normal=(b-a).Cross(c-a);
                area+=normal;
                volume+=(landscape ? a-Point(0) : a).Dot(normal)/6;
                for (int k=0;k<3;k++)
                {
                    int u=f[i+k],v=f[i+(k+1)%3];
                    (adj[u] ??= new List<int>()).Add(v);
                    (adj[v] ??= new List<int>()).Add(u);
                    if (!edges.Remove(v*4096+u)) edges.Add(u*4096+v);
                }
            }
            var reached=new HashSet<int>{0};
            var queue=new Queue<int>();
            queue.Enqueue(0);
            while(queue.Count>0)
                foreach(int v in adj[queue.Dequeue()]) if (reached.Add(v)) queue.Enqueue(v);
            Check(reached.Count==n,"disconnected components");
            if (edges.Count==0)
            {
                Check(Math.Abs(volume)>(landscape?0:1e-8),"zero enclosed volume");
                if (volume>0) return part;
                f=(int[])f.Clone();
                for(int i=0;i<f.Length;i+=3) (f[i+1],f[i+2])=(f[i+2],f[i+1]);
            }
            else
            {
                Check(!tessellated,"open curved part");
                // Euler characteristic 1 on a connected, oriented manifold with
                // boundary implies a disk. Reject holes, tubes, folds and crossings.
                Check(2*n-f.Length/3-edges.Count==2,"open surface is not a disk");
                Check(2*n<=192 && 2*(f.Length/3+edges.Count)<=384,"closure over budget");
                Check(area.Length>1e-7,"ambiguous sweep direction");
                V axis=area*(1/area.Length);
                double Side(int a,int b,int c)=>(Point(b)-Point(a)).Cross(Point(c)-Point(a)).Dot(axis);
                for(int i=0;i<f.Length;i+=3)
                {
                    V a=Point(f[i]),b=Point(f[i+1]),c=Point(f[i+2]);
                    V normal=(b-a).Cross(c-a);
                    Check(normal.Dot(axis)>normal.Length*.05,"folded or grazing projection");
                }
                bool Separate(double a,double b)=>(a>1e-10 && b>1e-10)||(a< -1e-10 && b< -1e-10);
                bool Beyond(int a,int b,int c,int d)
                {
                    // Disjoint collinear segments are common along straight
                    // sampled boundaries. Test intervals in the projection.
                    V ab=Point(b)-Point(a);
                    V along=ab-axis*ab.Dot(axis);
                    double end=along.Dot(along);
                    double u=along.Dot(Point(c)-Point(a)), v=along.Dot(Point(d)-Point(a));
                    return Math.Max(u,v)<-1e-10 || Math.Min(u,v)>end+1e-10;
                }
                foreach(int e in edges)
                foreach(int h in edges)
                {
                    if(e>=h) continue;
                    int a=e/4096,b=e%4096,c=h/4096,d=h%4096;
                    if(a==c || a==d || b==c || b==d) continue;
                    Check(Separate(Side(a,b,c),Side(a,b,d)) || Separate(Side(c,d,a),Side(c,d,b)) ||
                        Beyond(a,b,c,d) || Beyond(c,d,a,b),
                        "ambiguous projected boundary");
                }
                var min=new double[]{1,1,1};
                var max=new double[]{-1,-1,-1};
                for(int i=0;i<p.Length;i++)
                {
                    min[i%3]=Math.Min(min[i%3],p[i]);
                    max[i%3]=Math.Max(max[i%3],p[i]);
                }
                var dir=new[]{axis.x,axis.y,axis.z};
                double span=0,room=1;
                for(int j=0;j<3;j++)
                {
                    double width=max[j]-min[j];
                    span=Math.Max(span,width);
                    if(Math.Abs(dir[j])>1e-7) room=Math.Min(room,(.8-width)/Math.Abs(dir[j]));
                }
                double depth=Math.Min(.22*span,room);
                Check(depth>=.005,"no space for thickness");
                var points=new float[2*p.Length];
                for(int j=0;j<3;j++)
                {
                    double delta=-dir[j]*depth;
                    double shift=Math.Max(0,-.4-min[j]-Math.Min(0,delta))
                                -Math.Max(0,max[j]+Math.Max(0,delta)-.4);
                    Check(Math.Abs(shift)<=.1,"closure would move too far");
                    for(int i=j;i<p.Length;i+=3)
                    {
                        points[i]=(float)(p[i]+shift);
                        points[i+p.Length]=(float)(p[i]+shift+delta);
                    }
                }
                Check(points.All(x=>Math.Abs(x)<=.4f),"outside workspace");
                var faces=new List<int>(f);
                for(int i=0;i<f.Length;i+=3)
                    faces.AddRange(new[]{f[i]+n,f[i+2]+n,f[i+1]+n});
                foreach(int e in edges.OrderBy(e=>e))
                {
                    int a=e/4096,b=e%4096;
                    faces.AddRange(new[]{b,a,a+n,b,a+n,b+n});
                }
                p=points;
                f=faces.ToArray();
            }
            // A fresh verifier enforces the same scene, pose, topology and
            // triangle checks before publication. It never commits on its own.
            var verified=new MeshAssembly(scene,token,landscape,tessellated).Accept(new MeshChunk {
                requestId=token,revision=scene.Revision,final=true,id=part.Id,
                color=part.Color,surface=part.Surface,pose=part.Pose,points=p,faces=f
            });
            // Validate closure and orientation after float conversion as well.
            edges.Clear();
            volume=0;
            for (int i=0;i<f.Length;i+=3)
            {
                V a=Point(f[i]), b=Point(f[i+1]), c=Point(f[i+2]);
                volume+=(landscape ? a-Point(0) : a).Dot((b-a).Cross(c-a))/6;
                for (int k=0;k<3;k++)
                {
                    int u=f[i+k],v=f[i+(k+1)%3];
                    if (!edges.Remove(v*4096+u)) edges.Add(u*4096+v);
                }
            }
            Check(edges.Count==0 && volume>(landscape?0:1e-8),"closure verification failed");
            return verified;
        }
    }
}
#endif
