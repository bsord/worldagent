using System;
using System.Collections.Generic;
using System.Linq;
using Key=System.ValueTuple<float,float,float>;

namespace WorldCreation
{
    // A disposable display copy. Keep per-corner UV seams but match cut edges
    // by their positions. Interpolate in canonical order on both adjoining faces.
    internal static class WorldClip
    {
        internal readonly struct V
        {
            internal readonly Key P;
            internal readonly float U,W;
            internal V(float x,float y,float z,float u=0,float w=0)
            { P=(x,y,z);U=u;W=w; }
            internal float Axis(int i)=>i==0?P.Item1:i==1?P.Item2:P.Item3;
        }

        static V Hit(V a,V b,int axis,float plane)
        {
            if(a.Axis(axis)>b.Axis(axis)) return Hit(b,a,axis,plane);
            if(a.Axis(axis)==plane) return a;
            if(b.Axis(axis)==plane) return b;
            double t=((double)plane-a.Axis(axis))/((double)b.Axis(axis)-a.Axis(axis));
            float Mix(float x,float y)=>(float)(x*(1-t)+y*t);
            float At(int k)=>k==axis?plane:Mix(a.Axis(k),b.Axis(k));
            return new V(At(0),At(1),At(2),Mix(a.U,b.U),Mix(a.W,b.W));
        }

        static double Cross(Key a,Key b,Key c,int axis)
        {
            double X(Key v)=>axis==0?v.Item2:v.Item1;
            double Y(Key v)=>axis==2?v.Item2:v.Item3;
            return (X(b)-X(a))*(Y(c)-Y(a))-(Y(b)-Y(a))*(X(c)-X(a));
        }

        internal static List<V> Cut(List<V> input,float[] half,bool solid)
        {
            if(input.Count%3!=0 || half.Length!=3 || half.Any(v=>!(v>0) || float.IsInfinity(v)))
                throw new FormatException("Invalid world box or face count");
            for(int axis=0;axis<3;axis++)
            for(int sign=-1;sign<=1;sign+=2)
            {
                float plane=sign*half[axis];
                bool Inside(V p)=>p.Axis(axis)*sign<=half[axis];
                if(input.All(Inside)) continue;
                if(!input.Any(p=>Inside(p) && p.Axis(axis)!=plane) && solid) return new List<V>();
                var output=new List<V>();
                var poly=new V[4];
                for(int i=0;i<input.Count;i+=3)
                {
                    int count=0;
                    var last=input[i+2];
                    for(int j=0;j<3;j++)
                    {
                        var p=input[i+j];
                        if(Inside(p)!=Inside(last) && last.Axis(axis)!=plane && p.Axis(axis)!=plane)
                            poly[count++]=Hit(last,p,axis,plane);
                        if(Inside(p)) poly[count++]=p;
                        last=p;
                    }
                    for(int j=2;j<count;j++)
                    {
                        var a=poly[0];var b=poly[j-1];var c=poly[j];
                        if(Cross(a.P,b.P,c.P,0)==0 && Cross(a.P,b.P,c.P,1)==0 && Cross(a.P,b.P,c.P,2)==0) continue;
                        output.Add(a);output.Add(b);output.Add(c);
                    }
                }
                if(solid && output.Count>0) Close(output,axis,plane);
                input=output;
            }
            return input;
        }

        static void Close(List<V> faces,int axis,float plane)
        {
            var boundary=new HashSet<(Key,Key)>();
            for(int i=0;i<faces.Count;i+=3)
            for(int j=0;j<3;j++)
            {
                V a=faces[i+j],b=faces[i+(j+1)%3];
                if(a.Axis(axis)!=plane || b.Axis(axis)!=plane) continue;
                if(!boundary.Remove((a.P,b.P)) && !boundary.Add((b.P,a.P)))
                    throw new FormatException("Repeated cut edge");
            }
            var next=new Dictionary<Key,Key>();
            foreach(var edge in boundary)
            {
                if(next.ContainsKey(edge.Item1)) throw new FormatException("Branched cut contour");
                next.Add(edge.Item1,edge.Item2);
            }
            var rings=new List<Ring>();
            while(next.Count>0)
            {
                var loop=new List<Key>();
                Key start=next.Keys.First(),current=start;
                do
                {
                    loop.Add(current);
                    if(!next.TryGetValue(current,out var dst)) throw new FormatException("Broken cut contour");
                    next.Remove(current);
                    current=dst;
                } while(!current.Equals(start));
                double area=0;
                for(int j=2;j<loop.Count;j++) area+=Cross(start,loop[j-1],loop[j],axis);
                if(area==0) throw new FormatException("Zero-area cut contour");
                rings.Add(new Ring {Points=loop,Area=area});
            }

            // A hole belongs to its smallest enclosing contour. Nested islands
            // start new regions, as do disconnected sections of the same solid.
            double X(Key p)=>axis==0?p.Item2:p.Item1;
            double Y(Key p)=>axis==2?p.Item2:p.Item3;
            bool Contains(List<Key> path,double x,double y)
            {
                bool inside=false;
                Key a=path[path.Count-1];
                foreach(var b in path)
                {
                    if((Y(a)>y)!=(Y(b)>y) && x<X(a)+(y-Y(a))*(X(b)-X(a))/(Y(b)-Y(a)))
                        inside=!inside;
                    a=b;
                }
                return inside;
            }
            rings.Sort((a,b)=>Math.Abs(b.Area).CompareTo(Math.Abs(a.Area)));
            for(int i=0;i<rings.Count;i++)
            {
                var r=rings[i];
                var p=r.Points[0];
                for(int j=i-1;j>=0;j--)
                {
                    if(!Contains(rings[j].Points,X(p),Y(p))) continue;
                    r.Parent=rings[j];
                    r.Depth=r.Parent.Depth+1;
                    break;
                }
                if(Math.Sign(r.Area)!=(r.Depth%2==0?1:-1)*Math.Sign(rings[0].Area))
                    throw new FormatException("Cut nesting disagrees with winding");
            }

            bool Blocked(Key a,Key b,List<Key> path)
            {
                Key c=path[path.Count-1];
                foreach(var d in path)
                {
                    double u=Cross(a,b,c,axis),v=Cross(a,b,d,axis);
                    // Even touching another vertex would introduce a T-junction.
                    if(u==0 && !c.Equals(a) && !c.Equals(b) &&
                        X(c)>=Math.Min(X(a),X(b)) && X(c)<=Math.Max(X(a),X(b)) &&
                        Y(c)>=Math.Min(Y(a),Y(b)) && Y(c)<=Math.Max(Y(a),Y(b))) return true;
                    if(Math.Sign(u)*Math.Sign(v)<0 &&
                        Math.Sign(Cross(c,d,a,axis))*Math.Sign(Cross(c,d,b,axis))<=0) return true;
                    c=d;
                }
                return false;
            }

            foreach(var outer in rings.Where(r=>r.Depth%2==0))
            {
                int direction=Math.Sign(outer.Area);
                var loop=new List<Key>(outer.Points);
                var holes=rings.Where(r=>r.Parent==outer).OrderBy(r=>r.Points.Min(X)).ToList();
                foreach(var hole in holes)
                {
                    // Splice a visible, zero-width bridge in both directions.
                    // The two copies become opposite sides of an internal edge.
                    var path=hole.Points;
                    Key h=path.OrderBy(X).ThenBy(Y).First();
                    int k=path.IndexOf(h),best=-1;
                    double distance=double.PositiveInfinity;
                    for(int i=0;i<loop.Count;i++)
                    {
                        Key p=loop[i];
                        double dx=X(p)-X(h),dy=Y(p)-Y(h),dist=dx*dx+dy*dy;
                        if(dist>=distance) continue;
                        var prev=loop[(i+loop.Count-1)%loop.Count];var after=loop[(i+1)%loop.Count];
                        bool left=direction*Cross(prev,p,h,axis)>0, right=direction*Cross(p,after,h,axis)>0;
                        if(direction*Cross(prev,p,after,axis)>=0 ? !(left && right) : !(left || right)) continue;
                        double x=X(h)+dx*.5,y=Y(h)+dy*.5;
                        if(!Contains(outer.Points,x,y) || holes.Any(r=>Contains(r.Points,x,y))) continue;
                        if(Blocked(h,p,loop) || holes.Any(r=>Blocked(h,p,r.Points))) continue;
                        best=i;distance=dist;
                    }
                    if(best<0) throw new FormatException("No visible cap bridge");
                    var bridge=new List<Key>();
                    for(int j=0;j<=path.Count;j++) bridge.Add(path[(j+k)%path.Count]);
                    bridge.Add(loop[best]);
                    loop.InsertRange(best+1,bridge);
                }
                V Cap(Key p)=>new V(p.Item1,p.Item2,p.Item3,(float)X(p),(float)Y(p));
                // Ear clipping keeps collinear boundary subdivisions intact.
                while(loop.Count>=3)
                {
                    int before=loop.Count;
                    int i=0;
                    for(;i<loop.Count;i++)
                    {
                        var a=loop[(i+loop.Count-1)%loop.Count]; var b=loop[i]; var c=loop[(i+1)%loop.Count];
                        if(direction*Cross(a,b,c,axis)<=0) continue;
                        if(loop.Any(p=>!p.Equals(a)&&!p.Equals(b)&&!p.Equals(c)&&
                            direction*Cross(a,b,p,axis)>=0 && direction*Cross(b,c,p,axis)>=0 &&
                            direction*Cross(c,a,p,axis)>=0)) continue;
                        faces.Add(Cap(a));faces.Add(Cap(b));faces.Add(Cap(c));
                        loop.RemoveAt(i);
                        break;
                    }
                    if(loop.Count==before) throw new FormatException("Cannot triangulate cap");
                }
            }
            VerifyClosed(faces);
        }

        sealed class Ring
        {
            internal List<Key> Points;
            internal double Area;
            internal Ring Parent;
            internal int Depth;
        }

        // Verify the welded display geometry, including both sides of every
        // bridge. A vertex shared only by two separate fans is not manifold.
        static void VerifyClosed(List<V> faces)
        {
            var links=new Dictionary<Key,Dictionary<Key,Key>>();
            for(int i=0;i<faces.Count;i+=3)
            for(int j=0;j<3;j++)
            {
                var a=faces[i+j].P;
                var b=faces[i+(j+1)%3].P;
                var c=faces[i+(j+2)%3].P;
                if(!links.TryGetValue(a,out var fan)) links.Add(a,fan=new Dictionary<Key,Key>());
                if(fan.ContainsKey(b)) throw new FormatException("Repeated oriented edge after cut");
                fan.Add(b,c);
            }
            foreach(var fan in links.Values)
            {
                var start=fan.Keys.First();
                var at=start;
                int visited=0;
                do
                {
                    if(++visited>fan.Count || !fan.TryGetValue(at,out at))
                        throw new FormatException("Unpaired edge after cut");
                } while(!at.Equals(start));
                if(visited!=fan.Count) throw new FormatException("Pinched vertex after cut");
            }
        }
    }
}
