using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace WorldCreation
{
    // Independent scenery budget. No file names, scripts, shaders, URLs or compressed payloads.
    internal sealed class LandscapeStream
    {
        public const int MaxFrame=1600000;
        public sealed class Frame
        {
            public int Kind;
            public string Name, Parent;
            public float[] Pose, Vertices;
            public byte[] Pixels;
        }
        readonly string token;
        readonly int revision;
        readonly Dictionary<string,int> depths=new();
        readonly HashSet<string> edits=new();
        bool sky, failed;
        public int Sequence { get; private set; }
        public int Vertices { get; private set; }
        public bool Complete { get; private set; }
        public bool Editing { get; private set; }
        public LandscapeStream(string token,int revision,IEnumerable<string> existing=null)
        {
            this.token=token; this.revision=revision;
            if (existing!=null) foreach(string id in existing) depths.Add(id,0);
        }
        static void Require(bool ok,string error)
        {
            if (!ok) throw new FormatException(error);
        }
        static byte[] Bytes(BinaryReader r,int n)
        {
            var bytes=r.ReadBytes(n);
            Require(bytes.Length==n,"Short frame");
            return bytes;
        }
        static string Id(BinaryReader r,bool optional=false)
        {
            string id=Encoding.ASCII.GetString(Bytes(r,32)).TrimEnd('\0');
            Require(optional || id.Length>0,"Missing landmark");
            foreach(char c in id) Require(c=='_' || c>='a' && c<='z' || c>='0' && c<='9',"Invalid landmark ID");
            return id;
        }
        static float Number(BinaryReader r,float low,float high)
        {
            float v=r.ReadSingle();
            Require(v>=low && v<=high,"Non-finite or out of range");
            return v;
        }
        static float[] Position(BinaryReader r) => new[]{Number(r,-128,128),Number(r,-32,80),Number(r,-128,128)};
        public Frame Read(BinaryReader r,bool single,int expectedRevision)
        {
            Require(!failed && !Complete && Sequence<300,"Closed or over frame limit");
            failed=true;
            Require(expectedRevision==revision && Encoding.ASCII.GetString(Bytes(r,4))=="LWS1" &&
                Id(r)==token && r.ReadInt32()==revision && r.ReadInt32()==Sequence,"Stale or unordered landscape frame");
            var f=new Frame {Kind=r.ReadByte()};
            if(f.Kind==4) throw new FormatException("Producer cancelled");
            if(Sequence==0)
            {
                Editing=f.Kind>=5 && f.Kind<=7;
                Require(Editing || f.Kind==0,"Start with atlas or edit");
                if(!Editing) depths.Clear();
            }
            switch(f.Kind)
            {
                case 0:
                    Require(Sequence==0,"Repeated atlas");
                    f.Pixels=Bytes(r,512*512*3);
                    break;
                case 7:
                    Require(Editing,"Mixed replacement");
                    f.Name=Id(r);
                    Require(depths.ContainsKey(f.Name) && edits.Add("mesh/"+f.Name),"Unknown or repeated replacement");
                    goto case 1;
                case 1:
                    if(f.Kind==1)
                    {
                        Require(!Editing && depths.Count<256,"Landmark limit or mixed edit");
                        f.Name=Id(r);
                        f.Parent=Id(r,true);
                        int depth=0;
                        if(f.Parent!="")
                        {
                            Require(depths.TryGetValue(f.Parent,out depth) && depth<4,"Unknown or too deep parent");
                            ++depth;
                        }
                        Require(!depths.ContainsKey(f.Name),"Duplicate landmark");
                        depths.Add(f.Name,depth);
                        f.Pose=Position(r);
                    }
                    int n=r.ReadInt32();
                    Require(n>=3 && n<=24000 && n%3==0 && Vertices+n<=150000,"Landscape triangle budget");
                    f.Vertices=new float[5*n];
                    for(int i=0;i<5*n;i+=5)
                    {
                        var v=f.Vertices;
                        for(int k=0;k<3;k++) v[i+k]=Number(r,-128,128);
                        v[i+3]=Number(r,0,1); v[i+4]=Number(r,0,1);
                        if(i%15==10)
                        {
                            double Area(int a,int b) => (v[i-5+a]-v[i-10+a])*(v[i+b]-v[i-10+b])-
                                (v[i-5+b]-v[i-10+b])*(v[i+a]-v[i-10+a]);
                            Require(Math.Abs(Area(0,1))+Math.Abs(Area(1,2))+Math.Abs(Area(2,0))>1e-9,"Collapsed scenery triangle");
                        }
                    }
                    Vertices+=n;
                    break;
                case 2:
                    Require(!Editing && !sky,"Repeated or misplaced backdrop");
                    sky=true;
                    f.Pixels=Bytes(r,1024*512*3);
                    break;
                case 3:
                    Require(Editing ? edits.Count>0 : Vertices>0 && sky,"Incomplete landscape");
                    Complete=true;
                    break;
                case 6:
                    Require(Editing,"Mixed tint");
                    f.Name=Id(r);
                    Require(depths.ContainsKey(f.Name) && edits.Add("tint/"+f.Name),"Unknown or repeated tint");
                    f.Pixels=Bytes(r,3);
                    break;
                case 5:
                    Require(Editing,"Mixed edit");
                    f.Name=Id(r);
                    Require(depths.ContainsKey(f.Name) && edits.Add(f.Name),"Unknown or repeated landmark");
                    var p=Position(r);
                    f.Pose=new[]{p[0],p[1],p[2],Number(r,-360,360),Number(r,.25f,3)};
                    break;
                default: throw new FormatException("Unknown landscape operation");
            }
            Require(!single && !Complete || r.BaseStream.Position==r.BaseStream.Length,"Trailing landscape data");
            failed=false; Sequence++;
            return f;
        }
    }
}
