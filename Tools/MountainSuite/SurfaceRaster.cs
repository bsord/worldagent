// Offline UV regression. Orthographic CPU reference only, no Unity lighting or GPU.
using System;
using System.IO;
using WorldCreation;

static class SurfaceRaster
{
    const int W=768,H=384;
    static int Sample(int[] tile,double u,double v)
    {
        int Texel(double value) => (int)((value-Math.Floor(value))*SurfacePalette.Size)%SurfacePalette.Size;
        return tile[Texel(v)*SurfacePalette.Size+Texel(u)];
    }

    public static void Verify(WorldPlan.Part part,string output)
    {
        var pixels=new int[W*H];
        var depth=new double[W*H];
        for(int i=0;i<depth.Length;i++) {depth[i]=double.MaxValue; pixels[i]=0x15273a;}
        var p=part.Points;
        var f=part.Faces;
        var uv=SurfacePalette.Project(p,f);
        int column=0;
        foreach (string name in new[]{"stone","wood","grass","sand","brick","metal"})
        {
            var texture=SurfacePalette.Tile(name);
            for(int y=0;y<128;y++)
            for(int x=0;x<128;x++) pixels[(y+256)*W+column*128+x]=texture[(127-y)*128+x];
            column++;
        }
        var tile=SurfacePalette.Tile(part.Surface);
        for(int view=0;view<2;view++)
        {
            double angle=view==0 ? -.43 : 2.13;
            double X(int i)=> Math.Cos(angle)*p[3*f[i]]+Math.Sin(angle)*p[3*f[i]+2];
            double Z(int i)=>-Math.Sin(angle)*p[3*f[i]]+Math.Cos(angle)*p[3*f[i]+2];
            double Y(int i)=> .92*p[3*f[i]+1]+.392*Z(i);
            double D(int i)=> .92*Z(i)-.392*p[3*f[i]+1];
            for(int i=0;i<f.Length;i+=3)
            {
                double ax=X(i),ay=Y(i),bx=X(i+1)-ax,by=Y(i+1)-ay,cx=X(i+2)-ax,cy=Y(i+2)-ay;
                double area=bx*cy-by*cx;
                if(area>=-1e-10) continue;
                double bz=D(i+1)-D(i),cz=D(i+2)-D(i);
                double nx=by*cz-bz*cy,ny=bz*cx-bx*cz;
                double light=.57+.65*Math.Max(0,(-.5*nx+.7*ny-.5*area)/Math.Sqrt(nx*nx+ny*ny+area*area));
                for(int y=0;y<256;y++)
                for(int x=0;x<384;x++)
                {
                    double dx=(x-192)/354.0-ax,dy=(166-y)/354.0-ay;
                    double b=(dx*cy-dy*cx)/area,c=(dy*bx-dx*by)/area,a=1-b-c;
                    if(a<0 || b<0 || c<0) continue;
                    int k=y*W+view*384+x;
                    double d=D(i)+bz*b+cz*c;
                    if(d>=depth[k]) continue;
                    depth[k]=d;
                    double Coord(int j)=>a*uv[j]+b*uv[j+2]+c*uv[j+4];
                    int color=Sample(tile,Coord(i*2),Coord(i*2+1));
                    int Ch(int shift)=>Math.Min(255,(int)(((color>>shift)&255)*light));
                    pixels[k]=Ch(16)<<16 | Ch(8)<<8 | Ch(0);
                }
            }
            int coverage=0,contrast=0;
            for(int y=0;y<256;y++)
            for(int x=1;x<384;x++)
            {
                int k=y*W+view*384+x;
                if(depth[k]==double.MaxValue) continue;
                coverage++;
                if(depth[k-1]!=double.MaxValue && Math.Abs((pixels[k]&255)-(pixels[k-1]&255))>5) contrast++;
            }
            Console.WriteLine($"CPU view {view} / {coverage} covered / {contrast} with contrast");
            if(coverage<8000 || contrast<1500) throw new Exception("Missing textured coverage");
        }
        if(output==null) return;
        using var writer=new BinaryWriter(File.Open(output,FileMode.CreateNew));
        writer.Write((ushort)0x4d42); writer.Write(54+3*W*H); writer.Write(0); writer.Write(54);
        writer.Write(40); writer.Write(W); writer.Write(-H); writer.Write((ushort)1); writer.Write((ushort)24);
        for(int i=0;i<6;i++) writer.Write(0);
        foreach(int rgb in pixels)
        {
            writer.Write((byte)rgb); writer.Write((byte)(rgb>>8)); writer.Write((byte)(rgb>>16));
        }
    }
}
