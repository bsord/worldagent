using System;
using System.IO;
using System.Collections.Generic;
using WorldCreation;

static class LandscapeProbe
{
    static void Main(string[] args)
    {
        var ids=new Dictionary<string,float[]>();
        int uploads=0;
        using(var r=new BinaryReader(File.OpenRead(args[0])))
        {
            var stream=new LandscapeStream(new string('0',32),0);
            while(!stream.Complete)
            {
                var f=stream.Read(r,false,0);
                if(f.Kind==0 || f.Kind==2)
                {
                    int width=f.Kind==0 ? 512 : 1024;
                    var t=LandscapeTexture.Upload(width,f.Pixels);
                    if(!t.applied || t.destroyed || t.levelZero!=f.Pixels) throw new Exception("Texture upload");
                    foreach(int delta in new[]{-1,1})
                    {
                        try { LandscapeTexture.Upload(width,new byte[f.Pixels.Length+delta]); throw new Exception("Invalid size accepted"); }
                        catch(FormatException) {}
                    }
                    UnityEngine.Texture2D.failApply=true;
                    try { LandscapeTexture.Upload(width,f.Pixels); throw new Exception("Expected failure"); }
                    catch(InvalidOperationException) { if(!UnityEngine.Texture2D.last.destroyed) throw; }
                    finally { UnityEngine.Texture2D.failApply=false; }
                    uploads++;
                }
                if(f.Kind!=1) continue;
                var p=f.Pose;
                if(f.Parent!="") for(int i=0;i<3;i++) p[i]+=ids[f.Parent][i];
                ids.Add(f.Name,p);
                var v=f.Vertices;
                for(int i=0;i<v.Length;i+=5)
                    if(v[i+1]+p[1]>.14f && Math.Abs(v[i]+p[0])<5 && Math.Abs(v[i+2]+p[2])<5)
                        throw new Exception("Workspace intrusion "+f.Name);
            }
            if(ids.Count!=229 || !ids.ContainsKey("lighthouse") || !ids.ContainsKey("house") || !ids.ContainsKey("sailboat"))
                throw new Exception("Missing landmarks");
            if(uploads!=2) throw new Exception("Missing texture");
            Console.WriteLine($"sample {stream.Sequence} frames / {stream.Vertices/3} triangles / {ids.Count} items / both mock mip uploads passed");
        }
        LandscapeStream active=null;
        string line;
        while((line=Console.ReadLine())!=null)
        {
            if(line=="start") { active=new LandscapeStream(new string('a',32),8,ids.Keys); continue; }
            try
            {
                using var r=new BinaryReader(File.OpenRead(line));
                var f=active.Read(r,true,8);
                Console.WriteLine($"{active.Sequence} {f.Kind} {f.Name} {(active.Complete?"commit":"preview")}");
            }
            catch(Exception e) when(e is FormatException || e is IOException) { Console.WriteLine("rejected "+e.Message); }
        }
    }
}
