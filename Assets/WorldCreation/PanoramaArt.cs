#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Linq;
using System.Collections.Generic;
using Row=System.Collections.Generic.List<object>;
namespace WorldCreation
{
    // Data-only 2:1 painting. U wraps, V is bottom-up like the existing LWS panorama.
    internal sealed class PanoramaArt
    {
        readonly int[] colors;
        readonly List<(int rgb,int opacity,int[] xy)> layers=new();
        public readonly byte[] Pixels=new byte[1024*512*3];
        static int Color(object x)=>Convert.ToInt32(WorldPlan.Tint(x as string??""),16);
        public PanoramaArt(object data)
        {
            if(!(data is Row r) || r.Count<3 || r.Count>51)throw new FormatException("Sky needs three colors and up to 48 layers");
            colors=r.Take(3).Select(Color).ToArray();
            foreach(var item in r.Skip(3))
            {
                if(!(item is Row shape)||shape.Count<6||shape.Count>66||shape.Count%2!=0 ||
                   !(shape[1] is int opacity)||opacity<1||opacity>100)throw new FormatException("Sky layer schema");
                var xy=shape.Skip(2).Select(v=>v is int n && n>=-1024 && n<=2048?n:throw new FormatException("Sky coordinate")).ToArray();
                if(xy.Length==4 && (xy[2]<=0 || xy[3]<=0 || xy[2]>512 || xy[3]>512)) throw new FormatException("Sky ellipse radius");
                if(xy.Length>=6 && xy.Where((_,i)=>i%2==0).Max()-xy.Where((_,i)=>i%2==0).Min()>1024)throw new FormatException("Sky span");
                layers.Add((Color(shape[0]),opacity,xy));
            }
        }
        void Blend(int x,int y,int rgb,int alpha)
        {
            int slot=3*(y*1024+(x&1023));
            for(int k=0;k<3;k++){
                int src=(rgb>>(16-k*8))&255;
                Pixels[slot+k]=(byte)((src*alpha+Pixels[slot+k]*(100-alpha)+50)/100);
            }
        }
        public IEnumerable<int> Paint()
        {
            int[] cuts=new int[32];
            for(int y=0;y<512;y++)
            {
                int band=y/256;
                for(int k=0;k<3;k++)
                {
                    int shift=16-k*8;
                    var a=(colors[band]>>shift)&255;var b=(colors[band+1]>>shift)&255;
                    byte value=(byte)(a+(b-a)*(y%256)/255);
                    for(int i=y*3072+k;i<(y+1)*3072;i+=3)Pixels[i]=value;
                }
                foreach(var layer in layers)
                {
                    int[] p=layer.xy;
                    if(p.Length==4)
                    {
                        double dy=(y-p[1])/(double)p[3];
                        if(Math.Abs(dy)>1)continue;
                        int radius=(int)(p[2]*Math.Sqrt(1-dy*dy));
                        for(int dx=-radius;dx<=radius && dx<512;dx++) Blend(p[0]+dx,y,layer.rgb,layer.opacity);
                        continue;
                    }
                    int n=0;
                    for(int i=0;i<p.Length;i+=2)
                    {
                        int j=(i+2)%p.Length;
                        if((p[i+1]>y)==(p[j+1]>y))continue;
                        cuts[n++]=p[i]+(p[j]-p[i])*(y-p[i+1])/(p[j+1]-p[i+1]);
                    }
                    Array.Sort(cuts,0,n);
                    for(int i=0;i<n;i+=2)
                        for(int x=cuts[i];x<cuts[i+1];x++)Blend(x,y,layer.rgb,layer.opacity);
                }
                if(y%4==3)yield return y;
            }
        }
    }
}
#endif
