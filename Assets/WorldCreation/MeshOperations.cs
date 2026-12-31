using System;
using System.Linq;
using System.Collections.Generic;

namespace WorldCreation
{
    // Clip triangle soup against nested support polygons in local XZ.
    internal static class MeshOperations
    {
        readonly struct V
        {
            public readonly float x,y,z,u,v;
            public V(float x,float y,float z,float u=0,float v=0)
            { this.x=x; this.y=y; this.z=z; this.u=u; this.v=v; }
            public V At(float level,int slot) => new V(x,level,z,(slot%8+.5f)/8,(slot/8+.5f)/8);
            public V To(V b,float t) => new V(x+(b.x-x)*t,y+(b.y-y)*t,z+(b.z-z)*t,u+(b.u-u)*t,v+(b.v-v)*t);
        }
        const int Sides=16;
        static float Side(V a,V b,V p)=>(b.x-a.x)*(p.z-a.z)-(b.z-a.z)*(p.x-a.x);
        static bool Contains(V[] ring,V p)
        {
            for(int i=0;i<Sides;i++) if(Side(ring[i],ring[(i+1)%Sides],p)<-.00001f) return false;
            return true;
        }
        static V[] Ring(List<V> basePoints,float margin)
        {
            var n=new V[Sides];
            var support=new float[Sides];
            var ring=new V[Sides];
            for(int i=0;i<Sides;i++)
            {
                double a=2*Math.PI*i/Sides;
                n[i]=new V((float)Math.Cos(a),0,(float)Math.Sin(a));
                support[i]=basePoints.Max(p=>p.x*n[i].x+p.z*n[i].z)+margin;
            }
            for(int i=0;i<Sides;i++)
            {
                int j=(i+1)%Sides;
                float det=n[i].x*n[j].z-n[i].z*n[j].x;
                ring[i]=new V((support[i]*n[j].z-support[j]*n[i].z)/det,0,
                    (support[j]*n[i].x-support[i]*n[j].x)/det);
            }
            return ring;
        }

        internal static float[] Brush(float[] xyz,int[] v)
        {
            var result=(float[])xyz.Clone();
            bool changed=false;
            for(int i=0;i<xyz.Length;i+=3)
            {
                float x=xyz[i]*1000-v[0],y=xyz[i+1]*1000-v[1],z=xyz[i+2]*1000-v[2];
                float weight=1-(float)Math.Sqrt(x*x+y*y+z*z)/v[6];
                if(weight<=0) continue;
                changed=true;
                for(int k=0;k<3;k++) result[i+k]+=weight*v[k+3]*.001f;
            }
            if(!changed) throw new FormatException("Brush missed vertices");
            // Display meshes have three unique consecutive corners per triangle.
            float[] Normal(float[] p,int i)
            {
                float x=p[i+3]-p[i],y=p[i+4]-p[i+1],z=p[i+5]-p[i+2];
                float u=p[i+6]-p[i],w=p[i+7]-p[i+1],r=p[i+8]-p[i+2];
                return new[]{y*r-z*w,z*u-x*r,x*w-y*u};
            }
            for(int i=0;i<xyz.Length;i+=9)
            {
                var a=Normal(xyz,i); var b=Normal(result,i);
                if(!(a[0]*b[0]+a[1]*b[1]+a[2]*b[2]>0)) throw new FormatException("Brush collapsed or inverted face");
            }
            return result;
        }

        internal static float[] Profile(float[] ground,float[] source,float top,float[] protectedXZ,
            int[] args,out int actualWidth)
        {
            int widthMm=args[2];
            if(widthMm<1 || ground.Length>120000 ||
                ground.Length%15!=0 || source.Length%3!=0) throw new FormatException("Profile dimensions");
            var foot=new List<V>();
            for(int i=0;i<source.Length;i+=3)
                if(Math.Abs(source[i+1]-top)<.15f) foot.Add(new V(source[i],top,source[i+2]));
            if(foot.Count<3) throw new FormatException("No source vertices near plane");
            V Point(int i)=>new V(ground[i],ground[i+1],ground[i+2],ground[i+3],ground[i+4]);
            var plane=new List<V>();
            for(int i=0;i<ground.Length;i+=15)
            {
                var a=Point(i); var b=Point(i+5); var c=Point(i+10);
                if(Math.Abs(a.y-top)<.003f && Math.Abs(b.y-top)<.003f && Math.Abs(c.y-top)<.003f && Side(a,b,c)<0)
                    plane.AddRange(new[]{a,b,c});
            }
            int budget=4000000;
            bool Supported(V p)
            {
                if((budget-=plane.Count/3)<0) throw new FormatException("Profile complexity limit");
                for(int i=0;i<plane.Count;i+=3)
                    if(Side(plane[i],plane[i+1],p)<=0 && Side(plane[i+1],plane[i+2],p)<=0 && Side(plane[i+2],plane[i],p)<=0) return true;
                return false;
            }
            var inner=Ring(foot,args[1]*.001f);
            V[] outer;
            for(actualWidth=widthMm;;actualWidth-=Math.Max(1,actualWidth/40))
            {
                if(actualWidth<1) throw new FormatException("Profile does not fit plane");
                outer=Ring(foot,args[1]*.001f+actualWidth*.001f);
                bool fits=true;
                for(int i=0;i<Sides && fits;i++)
                for(int k=0;k<5 && fits;k++) fits=Supported(outer[i].To(outer[(i+1)%Sides],k*.2f));
                for(int i=0;i<protectedXZ.Length;i+=2)
                {
                    var p=new V(protectedXZ[i],0,protectedXZ[i+1]);
                    if(Contains(outer,p) && !Contains(inner,p)) fits=false;
                }
                if(fits) break;
            }

            var result=new List<float>();
            void Emit(V p)
            {
                if(result.Count>=120000) throw new FormatException("Profile vertex budget");
                result.Add(p.x);result.Add(p.y);result.Add(p.z);result.Add(p.u);result.Add(p.v);
            }
            void Tri(V a,V b,V c)
            {
                float x=b.x-a.x,y=b.y-a.y,z=b.z-a.z,r=c.x-a.x,s=c.y-a.y,t=c.z-a.z;
                if(Math.Abs(y*t-z*s)+Math.Abs(z*r-x*t)+Math.Abs(x*s-y*r)<1e-8f) return;
                Emit(a);Emit(b);Emit(c);
            }
            void Fan(List<V> poly) { for(int i=2;i<poly.Count;i++) Tri(poly[0],poly[i-1],poly[i]); }
            List<V> Clip(List<V> poly,V[] ring,bool keepOutside)
            {
                for(int i=0;i<Sides && poly.Count>=3;i++)
                {
                    var inside=new List<V>(); var outside=new List<V>();
                    V a=ring[i],b=ring[(i+1)%Sides],last=poly[poly.Count-1];
                    float d=Side(a,b,last);
                    foreach(var p in poly)
                    {
                        float e=Side(a,b,p);
                        if((d<0)!=(e<0))
                        {
                            var hit=last.To(p,d/(d-e));
                            inside.Add(hit);outside.Add(hit);
                        }
                        (e<0 ? outside : inside).Add(p);
                        last=p;d=e;
                    }
                    if(keepOutside) Fan(outside);
                    poly=inside;
                }
                return poly;
            }
            for(int i=0;i<ground.Length;i+=15)
            {
                var poly=new List<V>{Point(i),Point(i+5),Point(i+10)};
                if(poly.All(p=>Contains(inner,p))) { Fan(poly); continue; }
                var clipped=Clip(poly,outer,true);
                if(clipped.Count>=3) Fan(Clip(clipped,inner,false));
            }
            float floor=top+args[3]*.001f;
            for(int i=0;i<Sides;i++)
            {
                int j=(i+1)%Sides;
                void Quad(V a,V b,V c,V d) { Tri(a,b,c); Tri(a,c,d); }
                void Strip(float y,int slot)=>Quad(inner[i].At(y,slot),inner[j].At(y,slot),outer[j].At(y,slot),outer[i].At(y,slot));
                Strip(floor,args[4]);
                if(args[6]>=0) Strip(top+args[7]*.001f,args[6]);
                Quad(inner[i].At(top,args[5]),inner[j].At(top,args[5]),inner[j].At(floor,args[5]),inner[i].At(floor,args[5]));
                Quad(outer[j].At(top,args[5]),outer[i].At(top,args[5]),outer[i].At(floor,args[5]),outer[j].At(floor,args[5]));
            }
            return result.ToArray();
        }
    }
}
