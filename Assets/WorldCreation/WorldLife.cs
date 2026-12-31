#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Collections.Generic;
using System.Linq;
using Map=System.Collections.Generic.Dictionary<string,object>;
using Row=System.Collections.Generic.List<object>;

namespace WorldCreation
{
    // Validated description of one living attachment: looping motion, a particle emitter,
    // a point light or a synthesized sound. Owner + kind + slot identify it across requests.
    internal sealed class ShelfOp
    {
        public string Key,Name="",About="";
        public string[] Tags=new string[0],With=new string[0];
        public int Turn,Scale=100;
    }

    internal sealed class LifeSpec
    {
        internal sealed class Move { public string Kind; public int Axis; public int[] V; }
        internal sealed class Layer { public string Kind; public int Low,High,Level,Attack,Decay,PerMinute,Jitter; }
        public string Kind,Owner,Slot="motion";
        public bool Remove;
        public int[] At={0,0,0};
        public List<Move> Moves;
        public int Rate,Spread=20,Gravity,Area=100;
        public int[] Life={1500,3000},Speed={200,500},Dir={0,1000,0},Size={100,400},Alpha={70,0};
        public string[] Colors={"FFFFFF","FFFFFF"};
        public bool Glow;
        public string Rgb="FFFFFF";
        public int Range=20000,Lumens,Flicker;
        public int Volume,Seconds=4;
        public int[] Every;
        public List<Layer> Layers;
        public string Key=>Owner+"/"+Kind+"/"+Slot;

        // Binary form used by the library. Owner is supplied again when a saved thing is placed.
        static void Put(System.IO.BinaryWriter w,int[] v) { w.Write(v?.Length??-1); if(v!=null) foreach(int x in v) w.Write(x); }
        static int[] Ints(System.IO.BinaryReader r) { int n=r.ReadInt32(); if(n<0) return null; var v=new int[n]; for(int i=0;i<n;i++) v[i]=r.ReadInt32(); return v; }
        internal void Pack(System.IO.BinaryWriter w)
        {
            w.Write(Kind);w.Write(Slot);Put(w,At);
            w.Write(Moves?.Count??-1);
            if(Moves!=null) foreach(var m in Moves) { w.Write(m.Kind);w.Write(m.Axis);Put(w,m.V); }
            w.Write(Rate);w.Write(Spread);w.Write(Gravity);w.Write(Area);
            Put(w,Life);Put(w,Speed);Put(w,Dir);Put(w,Size);Put(w,Alpha);
            w.Write(Colors[0]);w.Write(Colors[1]);w.Write(Glow);w.Write(Rgb);
            w.Write(Range);w.Write(Lumens);w.Write(Flicker);w.Write(Volume);w.Write(Seconds);Put(w,Every);
            w.Write(Layers?.Count??-1);
            if(Layers!=null) foreach(var l in Layers) { w.Write(l.Kind);w.Write(l.Low);w.Write(l.High);w.Write(l.Level);w.Write(l.Attack);w.Write(l.Decay);w.Write(l.PerMinute);w.Write(l.Jitter); }
        }
        internal static LifeSpec Unpack(System.IO.BinaryReader r)
        {
            var s=new LifeSpec {Kind=r.ReadString(),Slot=r.ReadString(),At=Ints(r)};
            int moves=r.ReadInt32();
            if(moves>=0) { s.Moves=new List<Move>(); for(int i=0;i<moves;i++) s.Moves.Add(new Move {Kind=r.ReadString(),Axis=r.ReadInt32(),V=Ints(r)}); }
            s.Rate=r.ReadInt32();s.Spread=r.ReadInt32();s.Gravity=r.ReadInt32();s.Area=r.ReadInt32();
            s.Life=Ints(r);s.Speed=Ints(r);s.Dir=Ints(r);s.Size=Ints(r);s.Alpha=Ints(r);
            s.Colors=new[]{r.ReadString(),r.ReadString()};s.Glow=r.ReadBoolean();s.Rgb=r.ReadString();
            s.Range=r.ReadInt32();s.Lumens=r.ReadInt32();s.Flicker=r.ReadInt32();s.Volume=r.ReadInt32();s.Seconds=r.ReadInt32();s.Every=Ints(r);
            int layers=r.ReadInt32();
            if(layers>=0) { s.Layers=new List<Layer>(); for(int i=0;i<layers;i++) s.Layers.Add(new Layer {Kind=r.ReadString(),Low=r.ReadInt32(),High=r.ReadInt32(),Level=r.ReadInt32(),Attack=r.ReadInt32(),Decay=r.ReadInt32(),PerMinute=r.ReadInt32(),Jitter=r.ReadInt32()}); }
            return s;
        }
        public string Brief=>Kind switch {
            "animate"=>string.Join("+",Moves.Select(m=>m.Kind)),
            "emit"=>Rate+" per second"+(Glow?" glowing":""),
            "glow"=>Lumens+" lumens"+(Flicker>0?" flickering":""),
            "walk"=>"walkable",
            _=>(Every==null?"looping ":"occasional ")+Seconds+"s volume "+Volume
        };

        internal const string Schema=
            "Life attachments make entities move, emit, glow and sound. Each attaches to an existing ID, an ID created earlier in this response, or (emit, glow, sound only) \"@world\". at is LOCAL mm from the owner anchor and follows the owner (world mm for @world). Same owner and slot replaces. slot is 2-16 lowercase letters, digits or underscores. Deleting an owner removes its attachments. Listed under Attachments in the snapshot. Position attachments from the region at and size values, for example a chimney top is its at plus half its size in Y. "+
            "{\"animate\":\"ID\",\"moves\":[[\"bob\",amplitudeMm,periodMs],[\"sway\",degrees,periodMs],[\"spin\",\"y\",degPerSec],[\"swing\",dx,dy,dz,periodMs],[\"orbit\",centerX,centerZ,periodMs,riseMm],[\"path\",periodMs,dx,dy,dz,dx,dy,dz]]} continuous looping motion of a whole entity and its child entities. Combine 1-3 moves, [] stops it. bob vertical, sway rocks like a floating boat or a branch, spin axis x|y|z, swing oscillates along a vector, orbit circles a WORLD point at the entity's current distance while turning with travel (negative period reverses), path glides from the rest position through 2-10 offsets and back while turning with travel. Periods 200..600000 ms. "+
            "{\"emit\":\"ID\",\"slot\":\"smoke\",\"at\":[x,y,z],\"rate\":12,\"life\":[2000,4000],\"speed\":[200,500],\"dir\":[0,1000,0],\"spread\":15,\"size\":[150,900],\"colors\":[\"777777\",\"DDDDDD\"],\"alpha\":[60,0],\"gravity\":-3,\"area\":400,\"glow\":false} particle emitter. rate 1..200 per second, life ms range, speed mm/s range, dir vector, spread cone half-angle 0..90, size start,end mm, colors start,end, alpha start,end percent, gravity percent of g -100..100 (negative rises), area emission disc diameter mm, glow true for additive fire, sparks, embers, fireflies. Use for smoke, steam, flames, mist, spray, rain, snow, dust, leaves, bubbles. {\"emit\":\"ID\",\"slot\":\"smoke\",\"rate\":0} removes. "+
            "{\"glow\":\"ID\",\"slot\":\"flame\",\"at\":[x,y,z],\"rgb\":\"FFB060\",\"range\":4000,\"lumens\":800,\"flicker\":40} point light, flicker 0..100 for candles, fires, torches. lumens 0 removes. "+
            "{\"sound\":\"ID\",\"slot\":\"crackle\",\"at\":[x,y,z],\"volume\":60,\"range\":12000,\"seconds\":6,\"layers\":[[\"noise\",lowHz,highHz,level,attackMs,decayMs,perMinute,jitter],[\"tone\",startHz,endHz,level,attackMs,decayMs,perMinute,jitter]]} synthesizes a looping positional sound audible within range mm. Owner @world is heard everywhere. volume 1..100, {\"sound\":\"ID\",\"slot\":\"crackle\",\"volume\":0} removes. seconds 1..12 loop length, 1-6 layers mixed. Layer kinds: noise (band between two frequencies), tone (sine), buzz (sawtooth), hollow (triangle). Pitched kinds glide from start to end Hz, 20..10000. level 1..100. perMinute 0 is continuous, attack and decay then form a slow swell cycle (surf 2500,3500, steady 0,0). perMinute above 0 gives that many separate events per minute, each shaped by attack and decay (crackle 1,40 at 600, chirp 20,120 at 90, bell 5,2500 at 6). jitter 0..100 randomizes timing, pitch and loudness. Optional \"every\":[minMs,maxMs] plays the clip once at random intervals instead of looping, for calls, bells, horns. Layer several bands and events for believable surf, wind, rain, fire, birds, insects, bells, engines, hums and creaks. "+
            "{\"walk\":\"ID\",\"on\":true} makes the upward surfaces of an entity walkable: the user can teleport onto it and stand there. Use for paths, bridges, piers, decks, floors, stairs, beaches, plazas, flat rooftops and terrain the user should explore, and whenever asked where they can walk or go. on false removes. Up to 24. "+
            "LIBRARY: the user's saved reusable things are listed under Library in the snapshot and persist between sessions. "+
            "{\"save\":\"ID\",\"as\":\"key\",\"name\":\"Descriptive Name\",\"tags\":[\"tag\"],\"about\":\"one sentence\",\"with\":[\"otherID\"]} saves an entity with all its child entities, finishes and attachments, when the user asks to save, keep, store or remember something for later. YOU choose key (unique 2-28 lowercase snake_case, reuse a key only to overwrite on request), a clear specific name, and 3-8 lowercase search tags covering kind, style, material, color and use. with is optional, for separate entities that belong to the same thing. "+
            "{\"place\":\"key\",\"id\":\"new_unique_id\",\"at\":[x,y,z],\"turn\":degrees,\"scale\":percent} adds a copy of a saved thing with its anchor at world mm; turn and scale are optional (scale 10..1000, default 100). Match what the user asks for against library names and tags, and place the saved thing instead of rebuilding it. Child entities get IDs derived from the new id. "+
            "{\"forget\":\"key\"} removes a saved thing, only when asked. Answer questions about the library from the snapshot. "+
            "When you create or rebuild something that naturally moves, glows, smokes, splashes or makes noise, add fitting animate, emit, glow and sound attachments in the same response. When asked to bring the scene to life, attach them to existing entities. ";

        static void Check(bool ok,string message) { if(!ok) throw new FormatException(message); }
        // Any JSON number is accepted and clamped into range: a slightly out-of-range value should not lose the step.
        static int N(object v,int low,int high,string what)
        {
            double n=v switch {int i=>i,long l=>l,double d=>d,float f=>f,decimal m=>(double)m,
                MeshJson.Number text when double.TryParse(text.Text,System.Globalization.NumberStyles.Float,System.Globalization.CultureInfo.InvariantCulture,out double parsed)=>parsed,
                _=>double.NaN};
            if(double.IsNaN(n) || double.IsInfinity(n)) throw new FormatException("Invalid "+what);
            return (int)Math.Round(Math.Max(low,Math.Min(high,n)));
        }
        static int[] Ints(Map m,string key,int count,int low,int high)
        {
            Check(m.TryGetValue(key,out var v) && v is Row r && r.Count==count,"Expected "+count+" values for "+key);
            return ((Row)m[key]).Select(o=>N(o,low,high,key)).ToArray();
        }
        static int Period(object v)
        {
            int p=N(v,-600000,600000,"period");
            return Math.Abs(p)>=100?p:p<0?-100:100;
        }

        internal static LifeSpec Read(string op,Map m)
        {
            var s=new LifeSpec {Kind=op};
            Check(m[op] is string owner && owner.Length>=1 && owner.Length<=28,"Attachment owner");
            s.Owner=(string)m[op];
            string[] allowed=op switch {
                "animate"=>new[]{"animate","moves"},
                "emit"=>new[]{"emit","slot","at","rate","life","speed","dir","spread","size","colors","alpha","gravity","area","glow"},
                "glow"=>new[]{"glow","slot","at","rgb","range","lumens","flicker"},
                "walk"=>new[]{"walk","on"},
                _=>new[]{"sound","slot","at","volume","range","seconds","layers","every"}
            };
            Check(m.Keys.All(allowed.Contains),"Unknown "+op+" field");
            if(op=="walk")
            {
                Check(m.TryGetValue("on",out var on) && on is bool,"walk needs on true or false");
                s.Slot="ground";
                s.Remove=!(bool)m["on"];
                return s;
            }
            if(op!="animate")
            {
                Check(m.TryGetValue("slot",out var slot) && slot is string label && label.Length>=2 && label.Length<=16 &&
                    label.All(c=>c>='a'&&c<='z'||c>='0'&&c<='9'||c=='_'),"Attachment slot");
                s.Slot=(string)m["slot"];
                if(m.ContainsKey("at")) s.At=Ints(m,"at",3,int.MinValue,int.MaxValue);
            }
            switch(op)
            {
                case "animate":
                    Check(m.TryGetValue("moves",out var list) && list is Row rows && rows.Count<=3,"Expected 0-3 moves");
                    s.Moves=new List<Move>();
                    foreach(var item in (Row)m["moves"])
                    {
                        Check(item is Row a && a.Count>=3 && a[0] is string,"Move record");
                        var r=(Row)item;
                        var move=new Move {Kind=(string)r[0]};
                        switch(move.Kind)
                        {
                            case "bob":
                                Check(r.Count==3,"bob schema");
                                move.V=new[]{N(r[1],1,100000,"amplitude"),Period(r[2])};break;
                            case "sway":
                                Check(r.Count==3,"sway schema");
                                move.V=new[]{N(r[1],1,180,"sway degrees"),Period(r[2])};break;
                            case "spin":
                                Check(r.Count==3 && r[1] is string axis && axis.Length==1 && "xyz".Contains(axis),"spin schema");
                                move.Axis="xyz".IndexOf((string)r[1],StringComparison.Ordinal);
                                move.V=new[]{N(r[2],-3600,3600,"spin rate")};
                                Check(move.V[0]!=0,"spin rate");break;
                            case "swing":
                                Check(r.Count==5,"swing schema");
                                move.V=new[]{N(r[1],-1000000,1000000,"swing"),N(r[2],-1000000,1000000,"swing"),N(r[3],-1000000,1000000,"swing"),Period(r[4])};
                                Check(move.V.Take(3).Any(v=>v!=0),"swing vector");break;
                            case "orbit":
                                Check(r.Count==5,"orbit schema");
                                move.V=new[]{N(r[1],int.MinValue,int.MaxValue,"orbit center"),N(r[2],int.MinValue,int.MaxValue,"orbit center"),Period(r[3]),N(r[4],0,100000,"orbit rise")};break;
                            case "path":
                                Check(r.Count>=8 && r.Count<=32 && (r.Count-2)%3==0,"path needs 2-10 XYZ offsets");
                                move.V=new[]{Period(r[1])}.Concat(r.Skip(2).Select(o=>N(o,-1000000,1000000,"path offset"))).ToArray();
                                Check(move.V[0]>0,"path period");break;
                            default: throw new FormatException("Unknown move "+move.Kind);
                        }
                        s.Moves.Add(move);
                    }
                    s.Remove=s.Moves.Count==0;
                    break;
                case "emit":
                    s.Rate=N(m.TryGetValue("rate",out var rate)?rate:null,0,200,"rate");
                    s.Remove=s.Rate==0;
                    if(s.Remove) break;
                    if(m.ContainsKey("life")) s.Life=Ints(m,"life",2,100,60000);
                    if(m.ContainsKey("speed")) s.Speed=Ints(m,"speed",2,0,50000);
                    if(m.ContainsKey("dir")) s.Dir=Ints(m,"dir",3,-1000000,1000000);
                    if(m.ContainsKey("size")) s.Size=Ints(m,"size",2,1,20000);
                    if(m.ContainsKey("alpha")) s.Alpha=Ints(m,"alpha",2,0,100);
                    if(m.ContainsKey("spread")) s.Spread=N(m["spread"],0,90,"spread");
                    if(m.ContainsKey("gravity")) s.Gravity=N(m["gravity"],-100,100,"gravity");
                    if(m.ContainsKey("area")) s.Area=N(m["area"],0,200000,"area");
                    if(m.TryGetValue("glow",out var additive)) { Check(additive is bool,"glow flag"); s.Glow=(bool)additive; }
                    if(m.TryGetValue("colors",out var colors))
                    {
                        Check(colors is Row c && c.Count==2 && c.All(x=>x is string),"Expected two colors");
                        s.Colors=((Row)colors).Select(x=>WorldPlan.Tint((string)x)).ToArray();
                    }
                    if(s.Life[0]>s.Life[1]) Array.Reverse(s.Life);
                    if(s.Speed[0]>s.Speed[1]) Array.Reverse(s.Speed);
                    if(s.Dir.All(v=>v==0)) s.Dir=new[]{0,1000,0};
                    break;
                case "glow":
                    s.Lumens=N(m.TryGetValue("lumens",out var lumens)?lumens:null,0,100000,"lumens");
                    s.Remove=s.Lumens==0;
                    if(s.Remove) break;
                    if(m.TryGetValue("rgb",out var rgb)) { Check(rgb is string,"rgb"); s.Rgb=WorldPlan.Tint((string)rgb); }
                    s.Range=m.ContainsKey("range")?N(m["range"],100,100000,"range"):4000;
                    if(m.ContainsKey("flicker")) s.Flicker=N(m["flicker"],0,100,"flicker");
                    break;
                default:
                    s.Volume=N(m.TryGetValue("volume",out var volume)?volume:null,0,100,"volume");
                    s.Remove=s.Volume==0;
                    if(s.Remove) break;
                    if(m.ContainsKey("range")) s.Range=N(m["range"],500,500000,"range");
                    if(m.ContainsKey("seconds")) s.Seconds=N(m["seconds"],1,12,"seconds");
                    if(m.ContainsKey("every"))
                    {
                        s.Every=Ints(m,"every",2,200,600000);
                        Check(s.Every[0]<=s.Every[1],"every range");
                    }
                    Check(m.TryGetValue("layers",out var layers) && layers is Row l && l.Count>=1 && l.Count<=6,"Expected 1-6 sound layers");
                    s.Layers=new List<Layer>();
                    foreach(var item in (Row)m["layers"])
                    {
                        Check(item is Row a && a.Count==8 && a[0] is string k && (k=="noise"||k=="tone"||k=="buzz"||k=="hollow"),"Sound layer");
                        var r=(Row)item;
                        var layer=new Layer {Kind=(string)r[0],Low=N(r[1],20,10000,"frequency"),High=N(r[2],20,10000,"frequency"),
                            Level=N(r[3],1,100,"level"),Attack=N(r[4],0,20000,"attack"),Decay=N(r[5],0,20000,"decay"),
                            PerMinute=N(r[6],0,3000,"perMinute"),Jitter=N(r[7],0,100,"jitter")};
                        if(layer.Kind=="noise")
                        {
                            if(layer.Low>layer.High) (layer.Low,layer.High)=(layer.High,layer.Low);
                            Check(layer.High>layer.Low,"Noise band");
                        }
                        Check(layer.PerMinute==0 || layer.Attack+layer.Decay>=5,"Event length");
                        s.Layers.Add(layer);
                    }
                    break;
            }
            return s;
        }
    }

    // Deterministic offline synthesis. Every clip loops seamlessly: events wrap, steady noise is crossfaded,
    // steady tones use whole cycles.
    internal static class WorldSynth
    {
        internal const int Rate=22050;
        struct Biquad
        {
            double b0,b1,b2,a1,a2,z1,z2;
            internal static Biquad Make(int type,double f,double q)
            {
                f=Math.Max(20,Math.Min(Rate*.45,f));
                double w=2*Math.PI*f/Rate,cs=Math.Cos(w),al=Math.Sin(w)/(2*q),a0=1+al;
                var r=new Biquad();
                if(type==0) { r.b0=(1-cs)/2; r.b1=1-cs; r.b2=r.b0; }
                else if(type==1) { r.b0=(1+cs)/2; r.b1=-(1+cs); r.b2=r.b0; }
                else { r.b0=al; r.b1=0; r.b2=-al; }
                r.b0/=a0; r.b1/=a0; r.b2/=a0; r.a1=-2*cs/a0; r.a2=(1-al)/a0;
                return r;
            }
            internal double Run(double x)
            {
                double y=b0*x+z1;
                z1=b1*x-a1*y+z2;
                z2=b2*x-a2*y;
                return y;
            }
        }
        static double Wave(string kind,double phase)
        {
            if(kind=="tone") return Math.Sin(phase);
            double saw=2*(phase/(2*Math.PI)-Math.Floor(phase/(2*Math.PI)))-1;
            return kind=="buzz" ? saw*.7 : 2*Math.Abs(saw)-1;
        }
        static double Smooth(double x)=>x*x*(3-2*x);

        internal static float[] Render(LifeSpec s)
        {
            int n=s.Seconds*Rate;
            double seconds=s.Seconds;
            var mix=new double[n];
            int seed=17;
            foreach(char c in s.Key) seed=unchecked(seed*31+c);
            var random=new Random(seed);
            foreach(var layer in s.Layers)
            {
                var part=new double[n];
                bool noise=layer.Kind=="noise";
                if(layer.PerMinute==0)
                {
                    if(noise)
                    {
                        int fade=Rate/4,warm=2048;
                        var hp=Biquad.Make(1,layer.Low,.707); var hp2=hp;
                        var lp=Biquad.Make(0,layer.High,.707); var lp2=lp;
                        var raw=new double[n+fade];
                        for(int i=-warm;i<raw.Length;i++)
                        {
                            double y=lp2.Run(lp.Run(hp2.Run(hp.Run(random.NextDouble()*2-1))));
                            if(i>=0) raw[i]=y;
                        }
                        for(int i=0;i<n;i++)
                            part[i]=i<fade ? raw[i]*i/fade+raw[n+i]*(1-(double)i/fade) : raw[i];
                    }
                    else
                    {
                        double center=Math.Max(1,Math.Round((layer.Low+layer.High)*.5*seconds))/seconds;
                        double wobble=Math.Max(1,Math.Round(seconds*.5))/seconds;
                        double depth=(layer.High-layer.Low)*.5/wobble;
                        for(int i=0;i<n;i++)
                        {
                            double t=(double)i/Rate;
                            part[i]=Wave(layer.Kind,2*Math.PI*center*t+depth*Math.Sin(2*Math.PI*wobble*t));
                        }
                    }
                    int cycle=layer.Attack+layer.Decay;
                    if(cycle>0)
                    {
                        double length=seconds/Math.Max(1,Math.Round(seconds*1000/cycle));
                        double rise=(double)layer.Attack/cycle;
                        double shift=random.NextDouble();
                        for(int i=0;i<n;i++)
                        {
                            double p=((double)i/Rate/length+shift)%1;
                            double e=rise>0 && p<rise ? Smooth(p/rise) : rise>=1 ? 1 : 1-Smooth((p-rise)/(1-rise));
                            part[i]*=.12+.88*e;
                        }
                    }
                    double sum=0;
                    foreach(double v in part) sum+=v*v;
                    double rms=Math.Sqrt(sum/n);
                    double gain=rms>1e-9 ? layer.Level*.01*.3/rms : 0;
                    for(int i=0;i<n;i++) mix[i]+=part[i]*gain;
                    continue;
                }
                int count=Math.Max(1,(int)Math.Round(layer.PerMinute*seconds/60));
                int length2=Math.Min(n,Math.Max(8,(layer.Attack+layer.Decay)*Rate/1000));
                int attack=Math.Min(length2-1,layer.Attack*Rate/1000);
                double jitter=layer.Jitter*.01;
                for(int e=0;e<count;e++)
                {
                    double at=(e+(random.NextDouble()-.5)*jitter*1.6)/count;
                    int start=(int)(((at%1)+1)%1*n);
                    double pitch=1+(random.NextDouble()-.5)*jitter*.3;
                    double loud=1-random.NextDouble()*jitter*.6;
                    double low=layer.Low*pitch,high=layer.High*pitch,phase=0;
                    var band=noise ? Biquad.Make(2,Math.Sqrt(low*high),Math.Max(.3,Math.Min(12,Math.Sqrt(low*high)/Math.Max(1,high-low)))) : default;
                    for(int i=0;i<length2;i++)
                    {
                        double x=(double)i/length2;
                        double env=i<attack ? (double)i/attack : Math.Exp(-5*(double)(i-attack)/(length2-attack));
                        double v;
                        if(noise) v=band.Run(random.NextDouble()*2-1);
                        else
                        {
                            phase+=2*Math.PI*low*Math.Pow(high/low,x)/Rate;
                            v=Wave(layer.Kind,phase);
                        }
                        part[(start+i)%n]+=v*env*loud;
                    }
                }
                double peak=0;
                foreach(double v in part) peak=Math.Max(peak,Math.Abs(v));
                double scale=peak>1e-9 ? layer.Level*.01/peak : 0;
                for(int i=0;i<n;i++) mix[i]+=part[i]*scale;
            }
            double top=0;
            foreach(double v in mix) top=Math.Max(top,Math.Abs(v));
            var result=new float[n];
            if(top<1e-9) return result;
            for(int i=0;i<n;i++) result[i]=(float)(mix[i]*.85/top);
            return result;
        }
    }
}
#endif
