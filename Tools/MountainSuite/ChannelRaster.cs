// Software overhead coverage test, independent of Unity or any provider.
using System;
using System.IO;
using WorldCreation;

static class ChannelRaster
{
    public static void CheckCut(WorldBuild castle,float[] wet,float[] dry,string output)
    {
        const int w=512;
        var pixels=new int[w*w];
        var z=new float[w*w];
        var wetMask=new bool[w*w];
        void Draw(float[] v,int stride,int a,int b,int c,int color)
        {
            float X(int i)=>256-v[stride*i]*55;
            float Y(int i)=>256+v[stride*i+2]*55;
            float H(int i)=>v[stride*i+1];
            float ax=X(a),ay=Y(a),bx=X(b)-ax,by=Y(b)-ay,cx=X(c)-ax,cy=Y(c)-ay;
            float det=bx*cy-by*cx;
            if(det<=1e-6f)return;
            for(int y=Math.Max(0,(int)Math.Min(ay,Math.Min(Y(b),Y(c))));y<=Math.Min(511,Math.Max(ay,Math.Max(Y(b),Y(c))));y++)
            for(int x=Math.Max(0,(int)Math.Min(ax,Math.Min(X(b),X(c))));x<=Math.Min(511,Math.Max(ax,Math.Max(X(b),X(c))));x++)
            {
                float s=((x-ax)*cy-(y-ay)*cx)/det,t=((y-ay)*bx-(x-ax)*by)/det;
                if(s<0||t<0||s+t>1)continue;
                int k=y*w+x;
                float h=(1-s-t)*H(a)+s*H(b)+t*H(c);
                if(h<z[k]) continue;
                pixels[k]=color;z[k]=h;
            }
        }
        void Terrain(float[] v)
        {
            for(int i=0;i<pixels.Length;i++){z[i]=-1;pixels[i]=0x21546a;}
            for(int i=0;i<v.Length/5;i+=3)
            {
                int slot=(int)(8*v[i*5+3])+8*(int)(8*v[i*5+4]);
                Draw(v,5,i,i+1,i+2,slot==7?0x95aa67:slot==4||slot==3?0x42cddd:0x465561);
            }
        }
        Terrain(wet);
        int count=0;
        for(int i=0;i<z.Length;i++) if(Math.Abs(z[i]-.965)<.0001 && pixels[i]==0x42cddd) {wetMask[i]=true;count++;}
        Terrain(dry);
        int cutPixels=0;
        for(int i=0;i<z.Length;i++) if(wetMask[i] && Math.Abs(z[i]-.68)<.0001) cutPixels++;
        if(count<9000 || cutPixels<count*.99) throw new Exception("Expected recessed bed under water");
        Console.WriteLine($"Channel / {count} water samples / {cutPixels} confirmed over recessed bed");
        if(output==null)return;
        Terrain(wet);
        foreach(var p in castle.Parts)
        {
            var pts=(float[])p.Points.Clone();
            for(int i=1;i<pts.Length;i+=3) pts[i]+=1;
            for(int i=0;i<p.Faces.Length;i+=3)
                Draw(pts,3,p.Faces[i],p.Faces[i+1],p.Faces[i+2],p.Surface=="brick"?0xba5e39:Convert.ToInt32(p.Tint,16));
        }
        using var writer=new BinaryWriter(File.Open(output,FileMode.CreateNew));
        writer.Write((ushort)0x4d42);writer.Write(54+3*w*w);writer.Write(0);writer.Write(54);
        writer.Write(40);writer.Write(w);writer.Write(-w);writer.Write((ushort)1);writer.Write((ushort)24);
        for(int i=0;i<6;i++)writer.Write(0);
        foreach(int rgb in pixels){writer.Write((byte)rgb);writer.Write((byte)(rgb>>8));writer.Write((byte)(rgb>>16));}
    }
}
