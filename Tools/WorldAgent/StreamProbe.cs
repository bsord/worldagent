// Headless diagnostic. Links the same sources as Unity, without loading an editor.
// CPU silhouette coverage is a visibility proxy, not a Unity or headset timing.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Text;
using WorldCreation;

static class StreamProbe
{
    const int W=640, H=360;
    static double Edge(double ax,double ay,double bx,double by,double x,double y)
        => (bx-ax)*(y-ay)-(by-ay)*(x-ax);

    // Draw only new triangles to a persistent coverage buffer with a 60 degree vertical FOV.
    static void Draw(WorldPlan.Part p,int offset,bool[] pixels,ref int coverage)
    {
        (double x,double y) Project(int i)
        {
            double f = 311.769145/(p.Points[i*3+2]+p.Pose[2]);
            return (W*.5 + f*(p.Points[i*3]+p.Pose[0]), H*.5 - f*(p.Points[i*3+1]+p.Pose[1]));
        }
        for (int i=offset;i<p.Faces.Length;i+=3)
        {
            var a=Project(p.Faces[i]); var b=Project(p.Faces[i+1]); var c=Project(p.Faces[i+2]);
            if (Edge(a.x,a.y,b.x,b.y,c.x,c.y)<=0) continue;
            int x0=Math.Max(0,(int)Math.Min(a.x,Math.Min(b.x,c.x)));
            int y0=Math.Max(0,(int)Math.Min(a.y,Math.Min(b.y,c.y)));
            int x1=Math.Min(W-1,(int)Math.Max(a.x,Math.Max(b.x,c.x)));
            int y1=Math.Min(H-1,(int)Math.Max(a.y,Math.Max(b.y,c.y)));
            for(int y=y0;y<=y1;y++)
                for(int x=x0;x<=x1;x++)
                    if(!pixels[y*W+x] && Edge(a.x,a.y,b.x,b.y,x+.5,y+.5)>=0 &&
                        Edge(b.x,b.y,c.x,c.y,x+.5,y+.5)>=0 && Edge(c.x,c.y,a.x,a.y,x+.5,y+.5)>=0)
                    {
                        pixels[y*W+x]=true;
                        coverage++;
                    }
        }
    }

    static (double first,double done,int pixels) Measure(Func<IMeshSource> create)
    {
        var clock=Stopwatch.StartNew();
        var assembly=new MeshAssembly(new WorldPlan(),"probe");
        var pixels=new bool[W*H];
        var request=new SceneRequest {requestId="probe"};
        using var source=create().Open(request);
        int offset=0, coverage=0;
        double first=-1;
        while(source.MoveNext())
        {
            var part=assembly.Accept(source.Current);
            Draw(part,offset,pixels,ref coverage);
            if(coverage>0 && first<0) first=clock.Elapsed.TotalMilliseconds;
            offset=part.Faces.Length;
        }
        if(first<0 || !assembly.Complete) throw new Exception("No finished visible surface");
        return (first,clock.Elapsed.TotalMilliseconds,coverage);
    }

    static void Main(string[] args)
    {
        if(args.Length>0 && args[0]=="--blender")
        {
            var reader=new DataContractJsonSerializer(typeof(MeshChunk));
            var model=new MeshAssembly(new WorldPlan(),"probe");
            string line;
            while((line=Console.ReadLine())!=null)
            {
                if(!line.StartsWith("PATCH ")) continue;
                using var data=new MemoryStream(Encoding.UTF8.GetBytes(line.Substring(6)));
                var part=model.Accept((MeshChunk)reader.ReadObject(data));
                if(model.Sequence==1 || model.Complete)
                    Console.WriteLine($"Blender chunk {model.Sequence}: {part.Points.Length/3} verts {part.Faces.Length/3} triangles");
            }
            if(!model.Complete || model.Sequence!=24) throw new Exception("Incomplete Blender output");
            return;
        }
        void Benchmark(string label, Func<IMeshSource> create)
        {
            Measure(create);
            var runs=Enumerable.Range(0,31).Select(_=>Measure(create)).ToArray();
            var first=runs.Select(r=>r.first).OrderBy(t=>t).ToArray();
            var done=runs.Select(r=>r.done).OrderBy(t=>t).ToArray();
            Console.WriteLine($"{label} median first {first[15]:F3} ms, done {done[15]:F3} ms, pixels {runs[0].pixels} (31 warm runs)");
        }
        Benchmark("Coil",()=>StreamDemos.Create(true,1));
        Benchmark("Sheet",()=>StreamDemos.Create(false,1));
        Benchmark("Mountain",()=>TerrainDemo.Create(1));
    }
}
