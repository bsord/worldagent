// Pure C# exercise of the exact staged fixture and production decoder/validator.
using System;
using System.Linq;
using System.Collections.Generic;
using Scenario = WorldCreation.Tests.MountainFixture.Scenario;
using WorldCreation;
using WorldCreation.Tests;

class MountainProbe
{
    static void Check(bool ok) { if (!ok) throw new Exception("Mountain probe failed"); }

    static void BoxChecks()
    {
        string Outline(string pts)=>"{\"id\":\"wing\",\"name\":\"Broad wing\",\"surface\":\"stone\",\"tint\":\"FFFFFF\",\"extrude\":[0,1000,["+pts+"]]}";
        string elbow="[0,0],[3000,0],[3000,1000],[1000,1000],[1000,3000],[0,3000]";
        foreach(string path in new[]{elbow, "[0,3000],[1000,3000],[1000,1000],[3000,1000],[3000,0],[0,0]",
            "[0,0],[1500,0],[1500,0],"+elbow.Substring(6)+",[0,0]"})
        {
            var unit=new WorldBuild("Bent wall").Accept(Outline(path));
            Check(unit.Points.Length==36 && unit.Faces.Length==60);
            double capArea=0;
            for(int i=0;i<unit.Faces.Length;i+=3){
                int a=3*unit.Faces[i],b=3*unit.Faces[i+1],c=3*unit.Faces[i+2];
                var v=unit.Points;
                if(v[a+2]==1 && v[b+2]==1 && v[c+2]==1)
                    capArea+=Math.Abs((v[b]-v[a])*(v[c+1]-v[a+1])-(v[c]-v[a])*(v[b+1]-v[a+1]))*.5;
            }
            Check(Math.Abs(capArea-5)<.00001);
        }
        string crossing="[0,0],[1000,1000],[0,1000],[1000,0]";
        foreach(string path in new[]{crossing,"[0,0],[2000,0],[1000,0],[0,1000]","[0,0],[0,0],[0,0]"})
        {
            try{new WorldBuild("Invalid wall").Accept(Outline(path));Check(false);}catch(FormatException){}
        }
        int failures=0;
        var reader=new WorldActions(new[]{"boat"},new Dictionary<string,string>()){
            PreserveValidParts=true,OnSkipped=(id,why)=>{Check(id==null);failures++;}
        };
        string boxPart="{\"id\":\"base\",\"name\":\"Stone plinth\",\"surface\":\"stone\",\"tint\":\"FFFFFF\",\"box\":[0,0,0,100,200,300]}";
        var steps=reader.Read(new[]{"{\"create\":\"gate\",\"name\":\"Archway\",\"at\":[0,0,0]}",boxPart,Outline(crossing),Outline(elbow),
            "{\"end\":true}","{\"move\":\"boat\",\"by\":[0,0,500]}","{\"commit\":true}"}).ToList();
        Check(failures==1 && steps.Count==4 && steps[0].Design.Parts.Count==2 && steps[3].Op=="move");
        Console.WriteLine("Validated concave outlines both ways, cleanup, invalid intersections, partial retention and continuation");
        string Profile(string shape)=>"{\"id\":\"test\",\"name\":\"Curve test\",\"surface\":\"plain\",\"tint\":\"FFFFFF\","+shape+"}";
        foreach(var spec in new[]{"\"shell\":[0,0,64,[[0,350,260],[35,450,310],[400,490,410],[430,470,440]]]","\"radial\":[0,0,0,500,500,1200,96]","\"ellipsoid\":[0,0,0,500,500,500,64]",
             "\"roundBox\":[-500,-500,-500,500,500,500,125,8]","\"revolve\":[0,0,64,[[0,300],[100,420],[600,500],[850,200],[1100,250]]]"})
        {
            var watch=System.Diagnostics.Stopwatch.StartNew();
            var part=new WorldBuild("Detailed surface").Accept(Profile(spec));
            watch.Stop();
            var uv=SurfacePalette.Project(part.Points,part.Faces);
            Check(uv.All(q=>!float.IsNaN(q)));
            var norm=part.CornerNormals;
            Check(norm.Length==part.Faces.Length*3);
            double maxGap=0;
            for(int k=0;k<part.Faces.Length;k++){
                double nx=norm[3*k],ny=norm[3*k+1],nz=norm[3*k+2];
                Check(Math.Abs(nx*nx+ny*ny+nz*nz-1)<.00001);
                if(spec.Contains("ellipsoid")){
                    int index=3*part.Faces[k];
                    Check(nx*part.Points[index]+ny*part.Points[index+1]+nz*part.Points[index+2]>.49999);
                }
                if(spec.Contains("radial") && Math.Abs(ny)<.1){
                    int a=3*part.Faces[k],b=3*part.Faces[k%3==2?k-2:k+1];
                    double x=(part.Points[a]+part.Points[b])/2,z=(part.Points[a+2]+part.Points[b+2])/2;
                    maxGap=Math.Max(maxGap,500-1000*Math.Sqrt(x*x+z*z));
                }
            }
            if(spec.Contains("shell"))
            {
                Check(part.Faces.Length==3072 && part.Points.Length==1536);
                Check(norm[0]>.2 && norm[1152*3]<0);
                Check(norm[2304*3+1]==1 && norm[2688*3+1]==-1);
                Check(Enumerable.Range(0,512).All(i=>Math.Sqrt(Math.Pow(part.Points[i*3],2)+Math.Pow(part.Points[i*3+2],2))>.259));
            }
            if(spec.Contains("radial"))Check(maxGap>.26 && maxGap<.28);
            Console.WriteLine($"Validated {spec.Split(':')[0]} {part.Points.Length/3} vertices {part.Faces.Length/3} triangles / {watch.Elapsed.TotalMilliseconds:F2} ms / cylinder sag {maxGap:F3} mm");
        }
        foreach(var invalid in new[]{"\"shell\":[0,0,48,[[0,300,300],[100,250,240]]]","\"shell\":[0,0,48,[[0,300,20],[-50,300,25]]]","\"shell\":[0,0,48,[[0,300,0],[60,300,25]]]","\"roundBox\":[0,0,0,100,100,100,51,4]","\"ellipsoid\":[0,0,0,500,500,500,128]","\"revolve\":[0,0,32,[[0,40],[0,90]]]"})
        {try{new WorldBuild("Invalid shape").Accept(Profile(invalid));Check(false);}catch(FormatException){}}
        var paint=new PanoramaArt(MeshJson.Parse("{\"sky\":[\"000000\",\"BBBBBB\",\"999999\",[\"FF0000\",100,0,256,20,20],[\"00FF00\",100,150,300,200,350,250,300]]}")["sky"]);
        Check(paint.Paint().Count()==128);
        Check(paint.Pixels[256*3072]==255 && paint.Pixels[256*3072+1023*3]==255 && paint.Pixels[310*3072+200*3+1]==255);
        var d=new WorldBuild("Landscape scale");
        var solid=d.Accept("{\"id\":\"mass\",\"name\":\"Vertical massif\",\"surface\":\"stone\",\"tint\":\"998877\",\"box\":[-600000,-920000,-430000,700000,810000,490000]}");
        var floor=d.Accept("{\"id\":\"lunar\",\"name\":\"Lunar plain\",\"surface\":\"sand\",\"tint\":\"AAAAAA\",\"surfaceMesh\":{\"v\":[[-620000,-15000,-490000],[580000,25000,-540000],[470000,-22000,520000],[-490000,34000,460000],[0,-17000,0]],\"f\":[[0,4,1],[1,4,2],[2,4,3],[3,4,0]]}}");
        List<WorldClip.V> Soup(WorldBuild.Part part)=>part.Faces.Select(i=>new WorldClip.V(part.Points[3*i],part.Points[3*i+1],part.Points[3*i+2],part.Points[3*i],part.Points[3*i+2])).ToList();
        var half=new[]{256f,256f,256f};
        int sections=0;
        foreach(string shape in new[]{"tunnels","fork","concave"})
        for(int axis=0;axis<3;axis++)
        {
            var part=new WorldBuild("Complex solid").Accept(ClipFixture.Make(shape,axis));
            var raw=Soup(part);
            var original=raw.ToArray();
            var limits=new[]{10f,10f,10f};
            limits[axis]=.5f;
            var section=WorldClip.Cut(raw,limits,true);
            double area=shape=="tunnels"?52:shape=="fork"?24:28;
            var pairs=new Dictionary<((float,float,float),(float,float,float)),int>();
            var cap=new double[2];
            double vol=0;
            for(int i=0;i<section.Count;i+=3)
            {
                for(int j=0;j<3;j++)
                {
                    var u=section[i+j].P;var v=section[i+(j+1)%3].P;
                    Check(!u.Equals(v) && !pairs.ContainsKey((u,v)));
                    pairs.Add((u,v),1);
                }
                var a=section[i];var b=section[i+1];var c=section[i+2];
                int x=(axis+1)%3,y=(axis+2)%3;
                double cross=((double)b.Axis(x)-a.Axis(x))*(c.Axis(y)-a.Axis(y))-
                    ((double)b.Axis(y)-a.Axis(y))*(c.Axis(x)-a.Axis(x));
                vol+=cross*(a.Axis(axis)+b.Axis(axis)+c.Axis(axis))/6;
                if(a.Axis(axis)!=b.Axis(axis) || a.Axis(axis)!=c.Axis(axis)) continue;
                Check(cross*a.Axis(axis)>0);
                cap[a.Axis(axis)>0?1:0]+=Math.Abs(cross)/2;
                // Sample the interiors of the two holes, fork gap or notch.
                foreach(double sample in shape=="tunnels"?new double[]{-2,2}:new double[]{shape=="fork"?0:2})
                {
                    double Side(WorldClip.V u,WorldClip.V v)=>(v.Axis(x)-u.Axis(x))*(-u.Axis(y))-
                        (v.Axis(y)-u.Axis(y))*(sample-u.Axis(x));
                    Check(Side(a,b)*cross<0 || Side(b,c)*cross<0 || Side(c,a)*cross<0);
                }
            }
            Check(pairs.Keys.All(e=>pairs.ContainsKey((e.Item2,e.Item1))));
            Check(cap.All(v=>Math.Abs(v-area)<.0001) && Math.Abs(vol-area)<.0001);
            Check(raw.SequenceEqual(original) && WorldClip.Cut(raw,new[]{10f,10f,10f},true).SequenceEqual(original));
            sections+=2;
        }
        var branched=Soup(new WorldBuild("Saddle test").Accept(ClipFixture.Make("saddle")));
        try { WorldClip.Cut(branched,new[]{10f,10f,1f},true); Check(false); }
        catch(FormatException e) { Check(e.Message.Contains("Branched")); }
        Check(WorldClip.Cut(branched,new[]{10f,10f,1.1f},true).Count>0);
        Check(WorldClip.Cut(branched,new[]{10f,10f,4f},true).SequenceEqual(branched));
        Console.WriteLine($"World box / {sections} hole, fork and concave caps checked / exact saddle failure and recovery");
        var source=Soup(solid);
        var box=WorldClip.Cut(source,half,true);
        Check(box.Count>0 && source.Any(v=>v.Axis(1)==810) && source.Any(v=>v.Axis(1)==-920));
        for(int axis=0;axis<3;axis++)
        {
            Check(box.All(v=>Math.Abs(v.Axis(axis))<=256));
            foreach(int sign in new[]{-1,1})
                Check(box.Count(v=>v.Axis(axis)==256*sign)>=3);
        }
        var edges=new HashSet<((float,float,float),(float,float,float))>();
        double volume=0;
        for(int i=0;i<box.Count;i+=3)
        {
            var a=box[i].P; var b=box[i+1].P; var c=box[i+2].P;
            volume+=(a.Item1*(b.Item2*c.Item3-b.Item3*c.Item2)+a.Item2*(b.Item3*c.Item1-b.Item1*c.Item3)+a.Item3*(b.Item1*c.Item2-b.Item2*c.Item1))/6.0;
            for(int j=0;j<3;j++)
            {
                var u=box[i+j].P; var v=box[i+(j+1)%3].P;
                Check(!u.Equals(v));
                if(!edges.Remove((v,u))) Check(edges.Add((u,v)));
            }
        }
        Check(edges.Count==0 && Math.Abs(volume-512d*512*512)<100);
        var sheet=Soup(floor);
        var clipped=WorldClip.Cut(sheet,half,false);
        Check(floor.Open && clipped.Count>=12 && clipped.All(v=>Math.Abs(v.Axis(0))<=256 && Math.Abs(v.Axis(2))<=256));
        Check(clipped.Any(v=>v.Axis(0)==256 && Math.Abs(v.Axis(2))<256 && v.Axis(1)>-17 && v.Axis(1)<25));
        Check(clipped.All(v=>v.U==v.Axis(0) && v.W==v.Axis(2)));
        Check(WorldClip.Cut(sheet,new[]{750f,750f,750f},false).SequenceEqual(sheet));
        Check(WorldClip.Cut(source,new[]{1000f,1000f,1000f},true).SequenceEqual(source));
        Console.WriteLine($"World box / six planes / {box.Count/3} capped solid triangles / {clipped.Count/3} open terrain triangles / volume {volume} / sources restored");
    }

    static void Main(string[] args)
    {
        BoxChecks();
        Check(SurfacePalette.Infer("wooden bowl")=="wood" && SurfacePalette.Infer("grasshopper")=="plain");
        foreach(var name in SurfacePalette.Names.Split(new[]{", "},StringSplitOptions.None))
        {
            var clock=System.Diagnostics.Stopwatch.StartNew();
            var tile=SurfacePalette.Tile(name);
            clock.Stop();
            Check(tile.Length==128*128 && tile.SequenceEqual(SurfacePalette.Tile(name)));
            Check(name=="plain" || tile.Distinct().Count()>30);
            Console.WriteLine($"{name} CPU tile {clock.Elapsed.TotalMilliseconds:F2} ms");
        }
        using(var reader=new System.IO.BinaryReader(System.IO.File.OpenRead("Tools/Cove/Lantern.lws")))
        {
            var world=new LandscapeStream(new string('0',32),0);
            var regions=new Dictionary<string,int>();
            while(!world.Complete)
            {
                var f=world.Read(reader,false,0);
                if(f.Kind!=1) continue;
                var v=f.Vertices;
                var xyz=new float[v.Length/5*3];
                for(int j=0;j<xyz.Length;j++) xyz[j]=v[5*(j/3)+j%3];
                for(int i=0;i<v.Length/5;i+=3)
                {
                    string Name(int j)=>WorldFinish.Region(f.Name,v[5*j+3],v[5*j+4]);
                    string k=Name(i);
                    if(k==null) continue;
                    Check(Name(i+1)==k && Name(i+2)==k);
                    var uv=SurfacePalette.Project(xyz,new[]{i,i+1,i+2},1000f/1800);
                    Check(Math.Abs((uv[2]-uv[0])*(uv[5]-uv[1])-(uv[4]-uv[0])*(uv[3]-uv[1]))>0);
                    regions.TryGetValue(k,out int count);
                    regions[k]=count+1;
                }
            }
            Check(regions.Count==9 && regions["house.walls"]==14 && regions["house.roof"]==24);
            Console.WriteLine("Lantern atlas / 9 editable regions / 14 wall and gable triangles / verified metric UV areas");
        }
        var saved="WorldExchange/landscape/rosebrick.jsonl";
        if(System.IO.File.Exists(saved))
        {
            var d=new WorldBuild();
            var lines=System.IO.File.ReadAllLines(saved);
            foreach(var line in lines) d.Accept(line);
            Check(lines.Length==42 && d.Parts.Count==40 && d.Name=="Rosebrick Castle of the Gilded Lake");
            using var reader=new System.IO.BinaryReader(System.IO.File.OpenRead("Tools/Cove/Lantern.lws"));
            var stream=new LandscapeStream(new string('0',32),0);
            float[] island=null;
            var roots=new List<float>();
            while(!stream.Complete)
            {
                var f=stream.Read(reader,false,0);
                if(f.Name=="boathouse") island=f.Vertices;
                if(f.Parent=="boathouse" && f.Name!="house") roots.AddRange(new[]{f.Pose[0],f.Pose[2]});
            }
            var points=d.Parts.SelectMany(p=>p.Points).Select((v,i)=>i%3==1?v+1:v).ToArray();
            var brush=new[]{0f,0,0,1,0,0,0,0,1};
            var bent=MeshOperations.Brush(brush,new[]{0,0,0,0,200,0,500});
            Check(bent[1]>.19f && bent[4]==0 && brush[1]==0);
            try { MeshOperations.Brush(brush,new[]{5000,0,0,0,200,0,500});Check(false); } catch(FormatException) {}
            var cut=MeshOperations.Profile(island,points,1,roots.ToArray(),new[]{1000,45,450,-320,8,9,3,-35},out int width);
            var dry=MeshOperations.Profile(island,points,1,roots.ToArray(),new[]{1000,45,450,-320,8,9,-1,0},out int dryWidth);
            Check(width==dryWidth && cut.Length==dry.Length+16*30);
            Check(cut.All(v=>!float.IsNaN(v) && !float.IsInfinity(v)));
            try { MeshOperations.Profile(island,points,1,roots.ToArray(),new[]{1000,45,0,-320,8,9,3,-35},out _);Check(false); }
            catch(FormatException) {}
            ChannelRaster.CheckCut(d,cut,dry,args.Length>0 ? args[0]+".channel.bmp" : null);
            Console.WriteLine($"Channel width {width} mm / {cut.Length/15} triangles");
            Console.WriteLine($"Validated local replay / {d.Parts.Count} named parts / {d.Corners/3} triangles");
        }
        var scene = new WorldPlan();
        int[] reference=null;
        foreach (Scenario test in Enum.GetValues(typeof(Scenario)))
        {
            Console.WriteLine(test);
            bool third=test==Scenario.ThirdFace;
            bool captured=test==Scenario.Captured;
            bool fail=third || test==Scenario.ProviderError;
            double now=0;
            var fixture=new MountainFixture(()=>now,test);
            var request=SceneRequest.Describe(scene);
            request.requestId=Guid.NewGuid().ToString("N");
            request.prompt=MountainFixture.Prompt;
            var assembly=new MeshAssembly(scene,request.requestId);
            var source=new QuestMesh(request.prompt,fixture);
            using var iterator=source.Open(request);
            int seen=0;
            bool rejected=false;
            try
            {
                while (iterator.MoveNext())
                {
                    now+=.02;
                    Check(now<10);
                    var patch=iterator.Current;
                    if (patch==null) continue;
                    Check(fixture.Batches==++seen);
                    var part=assembly.Accept(patch);
                    Check(part.Surface=="stone");
                    var uv=SurfacePalette.Project(part.Points,part.Faces);
                    for (int i=0;i<uv.Length;i+=6)
                        Check(Math.Abs((uv[i+2]-uv[i])*(uv[i+5]-uv[i+1])-(uv[i+4]-uv[i])*(uv[i+3]-uv[i+1]))>0);
                    if (assembly.Complete)
                    {
                        var plan=new WorldPlan();
                        plan.CommitStreamPart(part);
                        var header=$"world test 1\nsurface {part.Id} ";
                        var edited=plan.Prepare(header+"metal\ncommit","test");
                        Check(SceneRequest.Describe(edited).objects.Single().surface=="metal");
                        try { plan.Prepare(header+"../bad\ncommit","test"); Check(false); }
                        catch (FormatException) { Check(plan.Revision==1 && part.Surface=="stone"); }
                    }
                    Console.WriteLine($"Batch {seen} / {part.Points.Length/3} vertices / {part.Faces.Length/3} triangles");
                    if (assembly.Complete)
                    {
                        Check(!fail && seen==4);
                        if (captured)
                        {
                            int[] Values(string field) => MountainFixture.Captured
                                .SelectMany(s=>(List<object>)MeshJson.Parse(s)[field])
                                .SelectMany(t=>(List<object>)t).Cast<int>().ToArray();
                            SurfaceRaster.Verify(part,args.FirstOrDefault());
                            var original=Values("v");
                            Check(original.Length==69 && part.Points.Length==138 && part.Faces.Length==264);
                            for (int i=0;i<69;i++)
                                Check(Math.Abs((part.Points[i]-part.Points[i%3])*1000-(original[i]-original[i%3]))<.0001);
                            Check(part.Faces.Take(90).SequenceEqual(Values("f")));
                            Check(part.Points.All(v=>Math.Abs(v)<=.4f));
                            var edges=new HashSet<int>();
                            var normals=new double[3];
                            double volume=0;
                            var points=part.Points;
                            for(int i=0;i<part.Faces.Length;i+=3)
                            {
                                int a=part.Faces[i], b=part.Faces[i+1], c=part.Faces[i+2];
                                Check(edges.Add(256*a+b) && edges.Add(256*b+c) && edges.Add(256*c+a));
                                for(int k=0;k<3;k++)
                                {
                                    int u=(k+1)%3,v=(k+2)%3;
                                    double n=(points[3*b+u]-points[3*a+u])*(points[3*c+v]-points[3*a+v])-
                                        (points[3*b+v]-points[3*a+v])*(points[3*c+u]-points[3*a+u]);
                                    volume+=points[3*a+k]*n/6;
                                    normals[k]+=Math.Max(n,0)/2;
                                }
                            }
                            Check(edges.All(e=>edges.Contains(e%256*256+e/256)));
                            Check(volume>0 && normals.All(n=>n>.01));
                            Console.WriteLine($"Closed volume {volume:F5} m3 / projected face areas {string.Join(", ",normals)}");
                        }
                        else if (reference==null)
                        {
                            Check(part.Points.Length==99 && part.Faces.Length==168);
                            reference=part.Faces;
                        }
                        else Check(reference.SequenceEqual(part.Faces));
                        scene.CommitStreamPart(part);
                        break;
                    }
                }
            }
            catch (FormatException e) when (fail && e.Message.StartsWith(third ? "Non-manifold edge 1-8" : "Request rejected"))
            {
                Console.WriteLine(e.Message);
                if (third) Check(e.Message.Contains("[1,8,16]") && e.Message.Contains("[0,8,1]") && e.Message.Contains("[1,8,9]"));
                rejected=true;
                assembly.Cancel();
            }
            Check(source.Reoriented==(test==Scenario.ReversedBand ? 16 : 0));
            Check(rejected==fail && seen==(third?1:fail?2:4) && fixture.Calls==1 && fixture.Reports==(third?0:1));
            Check(scene.Parts.Count==(test==Scenario.Clean?1:captured?3:2) && scene.Revision==scene.Parts.Count);
            foreach (var part in scene.Parts.Values.Where(p=>p.Points.Length==99)) Check(part.Faces.SequenceEqual(reference));
        }
        Console.WriteLine("Mock commit and rejection passed. No Unity runtime or live provider.");
    }
}
