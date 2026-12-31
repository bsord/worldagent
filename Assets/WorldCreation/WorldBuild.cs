#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Linq;
using System.Text;
using System.Collections.Generic;
using Map = System.Collections.Generic.Dictionary<string,object>;
using Row = System.Collections.Generic.List<object>;

namespace WorldCreation
{
    // A scoped solid assembly. The producer supplies design data only.
    internal sealed class WorldBuild
    {
        internal const string Instructions =
            "You are a 3D artist rebuilding one authorized landmark. Design a completely new detailed low-poly structure. "+
            "Output ASCII compact JSONL only. One object per line, no prose or markdown. "+
            "Start with {\"replace\":\"house\",\"name\":\"Your distinctive new name\"} using an original descriptive name. "+
            "Then 4-40 individually named solid parts (aim 18-32). Start with the main masses. "+
            PartSchema +
            "All vertices including radii within X -2400..2400 Y -250..5400 Z -1650..2450. Ground Y=0. Center the footprint near X=0 Z=450. "+
            "Ground the main volume. Make a strong changed silhouette from the front (+Z). Add distinct depth, contrasting details, avoid coplanar overlaps. "+
            "All parts nonzero thickness (at least 10mm); make a grounded part reach Y>=500. No scripts, paths, commentary or extra fields. Finish with a separate {\"commit\":true} line. If unsupported output only {\"unsupported\":true}.";
        internal const string PartSchema =
            "Each line has id (unique lowercase snake_case, 2-28 characters, start with letter), name (unique descriptive English label 4-48 ASCII letters digits spaces hyphen), "+
            "surface (brick, stone, metal, wood, sand, grass or plain), tint (six hex RGB digits, no #, FFFFFF natural), "+
            "optionally look:[metalPercent,roughPercent,emissionPercent] integers 0-100, use physically plausible roughness and zero emission except actual emitters, "+
            "Optional lamp:[rangeMm,lumens] adds actual warm or tinted point light centered on this part. Use on small emitters with nonzero look emission, 100..20000 mm and 1..5000 lumens. Only two strongest local contributors active. "+
            "Optional relief:0..100 approximates fine surface normals from texture brightness, zero for flat printed photos, 35 wood, 70 masonry. "+
            "and EXACTLY ONE geometry field as follows. Use integer local millimetres, X positive left in the starting view, Y up, Z positive toward viewer. "+
            "box:[xmin,ymin,zmin,xmax,ymax,zmax] opposite corners. "+
            "radial:[centerX,baseY,centerZ,bottomRadius,topRadius,height,sides] for vertical tapered solids, 4-96 sides, topRadius 0 for point. Prefer 48-64 for smooth circles, 4-9 for deliberate facets, 10-16 on wide radii may be refined to 32. "+
            "For smooth rounded geometry prefer compact locally tessellated parts. roundBox:[xmin,ymin,zmin,xmax,ymax,zmax,cornerRadius,steps] all edges rounded, radius <= half shortest dimension, steps 1-8 (4 typical). "+
            "ellipsoid:[cx,cy,cz,rx,ry,rz,segments] positive radii, 12-64 segments (32 typical). "+
            "revolve:[cx,cz,segments,[[y,radius],...]] smooth surface of revolution, 12-96 segments, 2-32 rings strictly increasing y, positive radii except optional zero at either end, flat caps. "+
            "shell:[cx,cz,segments,[[y,outerRadius,innerRadius],...]] for genuine openings, vessels, rings and tubes. 12-96 segments, 2-32 rising y rows, outer>inner>0, segments times rows <=1000. Both ends open with flat annular rims, add a separate bottom disk for a vessel. Costs 4*segments*rows triangles. "+
            "Aim for 4000 triangles per assembly, maximum 8000 per general world assembly and 4000 per part. Estimate roundBox 12*(2*steps+1)^2, ellipsoid segments*(segments-2), revolve 2*segments*rings. " +
            "Use lower counts for small or repeated details. Detailed revolved parts may be tessellated more economically in large assemblies. "+
            "extrude:[zmin,zmax,[[x,y],...]] simple XY outline (concave allowed), 3-12 corners in order, no repeated endpoint. "+
            "mesh:{\"v\":[[x,y,z],...],\"f\":[[a,b,c],...]} arbitrary closed connected indexed triangles, zero based, max 64 vertices 120 faces. ";

        internal sealed class Part
        {
            public string Id,Name,Surface,Tint;
            public bool Open;
            public CurvedParts.Wrap Mapping;
            public float[] Points,CornerNormals;
            public int[] Faces,Look,Lamp;
            public int Relief=-1;
        }
        internal string Name {get; private set;}
        internal readonly List<Part> Parts=new();
        internal int Corners {get; private set;}
        bool grounded, closed;
        internal bool Closed=>closed;
        readonly bool general;
        internal WorldBuild() {}
        internal WorldBuild(string name) { general=true; Name=name; names.Add(name); }
        readonly HashSet<string> ids=new(),names=new(StringComparer.OrdinalIgnoreCase);

        static void Check(bool ok,string message)
        {
            if(!ok) throw new FormatException(message);
        }
        static object Get(Map m,string key)=>m.TryGetValue(key,out var v) ? v : null;
        static string Text(Map m,string key)=>Get(m,key) as string ?? throw new FormatException("Missing "+key);
        internal static string Label(Map m)
        {
            string s=Text(m,"name");
            Check(s.Length>=4 && s.Length<=48 && s==s.Trim() && s.Count(char.IsLetter)>=3 &&
                s.All(c=>c<128 && (char.IsLetterOrDigit(c)||c==' '||c=='-')),"Invalid descriptive name");
            string words=new string(s.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            Check(words!="part" && words!="object" && words!="entity" && words!="mesh" &&
                words!="untitled" && words!="yourdistinctivenewname","Use a meaningful name");
            return s;
        }
        int N(object o)=>o is int n && (general || (n>=-6000 && n<=6000)) ? n :
            throw new FormatException(general ? "Expected signed 32-bit integer millimeters or index" : "Expected bounded integer");
        static Row List(object o,int min,int max)=>o is Row a && a.Count>=min && a.Count<=max ? a : throw new FormatException("Invalid geometry array");
        internal static int ReadRelief(object spec)=>spec is int r && r>=0 && r<=100?r:throw new FormatException("Relief range");
        internal static int[] ReadLamp(object spec)
        {
            var pair=List(spec,2,2);
            return pair[0] is int range && range>=100 && range<=20000 &&
                pair[1] is int lumens && lumens>=1 && lumens<=5000 ? new[]{range,lumens}:throw new FormatException("Lamp range");
        }
        internal static int[] ReadLook(object spec)=>List(spec,3,3).Select(x=>x is int i && i>=0 && i<=100 ? i : throw new FormatException("Material range")).ToArray();
        int[] Numbers(object o,int n)=>List(o,n,n).Select(N).ToArray();
        internal static string Input(string prompt,string existing)
        {
            if(string.IsNullOrWhiteSpace(prompt)||prompt.Length>600||prompt.Any(char.IsControl)||Encoding.UTF8.GetByteCount(prompt)>1600)
                throw new FormatException("Type a request (1-600 characters)");
            return "Only replace ID house on island boathouse. Existing: "+existing+". Preserve its anchor and all other landmarks. Request: "+prompt;
        }
        internal IEnumerable<Part> Read(string input,IResponseLines source)
        {
            foreach(var line in QuestMesh.Records(source,input))
            {
                if(line==null) { yield return null; continue; }
                var part=Accept(line);
                if(part!=null) yield return part;
            }
            Check(closed,"Missing build commit");
        }
        internal Part Accept(string line)
        {
            Check(!closed,"Unexpected data after commit");
            Map m=MeshJson.Parse(line);
            if(Get(m,"unsupported") is true) throw new FormatException("Agent declined rebuild");
            if(Name==null)
            {
                Check(Text(m,"replace")=="house","Unauthorized replacement target");
                Name=Label(m);
                Check(m.Count==2,"Build header schema");
                names.Add(Name);
                return null;
            }
            if(m.Count==1 && Get(m,"commit") is true)
            {
                Check(general ? Parts.Count>0 : Parts.Count>=4 && grounded,"Need four parts and a grounded mass");
                closed=true;
                return null;
            }
            Check(m.Count==(m.ContainsKey("look")?6:5)+(m.ContainsKey("lamp")?1:0)+(m.ContainsKey("relief")?1:0) && Parts.Count<40,"Part schema or limit");
            var part=new Part {Id=Text(m,"id"),Name=Label(m),Surface=SurfacePalette.Validate(Text(m,"surface")),Tint=WorldPlan.Tint(Text(m,"tint"))};
            if(m.ContainsKey("lamp"))part.Lamp=ReadLamp(m["lamp"]);
            if(m.ContainsKey("relief"))part.Relief=ReadRelief(m["relief"]);
            if(m.ContainsKey("look"))part.Look=ReadLook(m["look"]);
            Check(part.Id.Length>=2 && part.Id.Length<=28 && part.Id.All(c=>"abcdefghijklmnopqrstuvwxyz0123456789_".Contains(c))
                && char.IsLetter(part.Id[0]) && !ids.Contains(part.Id) && !names.Contains(part.Name),"Invalid or duplicate part identity");

            var p=new List<float>();
            var f=new List<int>();
            void Point(double x,double y,double z)
            {
                if(!general) Check(x>=-2400.001 && x<=2400.001 && y>=-250.001 && y<=5400.001 && z>=-1650.001 && z<=2450.001,"Outside site bounds");
                p.Add((float)(x/1000));p.Add((float)(y/1000));p.Add((float)(z/1000));
            }
            void Tri(int a,int b,int c) {f.Add(a);f.Add(b);f.Add(c);}
            void Join(int count,bool tip=false)
            {
                for(int i=1;i<count-1;i++)
                {
                    Tri(0,i+1,i);
                    if(!tip) Tri(count,count+i,count+i+1);
                }
                for(int i=0;i<count;i++)
                {
                    int j=(i+1)%count;
                    Tri(i,j,tip?count:count+j);
                    if(!tip) Tri(i,count+j,count+i);
                }
            }
            void Extrude(int lo,int hi,int[][] xy)
            {
                Check((long)hi-lo>=(general?1:10),"Extrusion depth");
                // Exact signs over all signed int millimetres. Never replace a
                // concavity with its convex hull, which would fill a doorway.
                static decimal Turn(int[] a,int[] b,int[] c)=>
                    ((decimal)b[0]-a[0])*((decimal)c[1]-a[1])-((decimal)b[1]-a[1])*((decimal)c[0]-a[0]);
                static bool Between(int[] a,int[] b,int[] c)=>
                    b[0]>=Math.Min(a[0],c[0]) && b[0]<=Math.Max(a[0],c[0]) &&
                    b[1]>=Math.Min(a[1],c[1]) && b[1]<=Math.Max(a[1],c[1]);
                var ring=new List<int[]>();
                foreach(var q in xy)
                    if(ring.Count==0 || !ring.Last().SequenceEqual(q)) ring.Add(q);
                if(ring.Count>1 && ring.Last().SequenceEqual(ring[0]))ring.RemoveAt(ring.Count-1);
                for(int i=0;ring.Count>=3 && i<ring.Count;)
                {
                    var a=ring[(i+ring.Count-1)%ring.Count];var b=ring[i];var c=ring[(i+1)%ring.Count];
                    if(Turn(a,b,c)!=0){i++;continue;}
                    Check(Between(a,b,c),"Overlapping outline edges");
                    ring.RemoveAt(i);
                    i=0;
                }
                int count=ring.Count;
                Check(count>=3 && count<=12,"Extrusion needs 3-12 distinct corners");
                decimal area=0;
                for(int i=0;i<count;i++)
                {
                    var a=ring[i];var b=ring[(i+1)%count];
                    area+=(decimal)a[0]*b[1]-(decimal)b[0]*a[1];
                    for(int j=i+2;j<count;j++)
                    {
                        if(i==0 && j==count-1) continue;
                        var c=ring[j];var d=ring[(j+1)%count];
                        int s=Math.Sign(Turn(a,b,c)),t=Math.Sign(Turn(a,b,d));
                        int u=Math.Sign(Turn(c,d,a)),v=Math.Sign(Turn(c,d,b));
                        Check(!(s*t<0 && u*v<0 || s==0 && Between(a,c,b) || t==0 && Between(a,d,b) ||
                            u==0 && Between(c,a,d) || v==0 && Between(c,b,d)),"Self-intersecting outline");
                    }
                }
                Check(area!=0,"Empty extrusion");
                if(area<0)ring.Reverse();
                foreach(int z in new[]{lo,hi}) foreach(var q in ring) Point(q[0],q[1],z);
                var remaining=Enumerable.Range(0,count).ToList();
                while(remaining.Count>2)
                {
                    bool cut=false;
                    for(int i=0;i<remaining.Count;i++)
                    {
                        int a=remaining[i],b=remaining[(i+1)%remaining.Count],c=remaining[(i+2)%remaining.Count];
                        if(Turn(ring[a],ring[b],ring[c])<=0)continue;
                        if(remaining.Any(j=>j!=a && j!=b && j!=c && Turn(ring[a],ring[b],ring[j])>=0 &&
                            Turn(ring[b],ring[c],ring[j])>=0 && Turn(ring[c],ring[a],ring[j])>=0)) continue;
                        Tri(a,c,b);Tri(count+a,count+b,count+c);
                        remaining.Remove(b);
                        cut=true;
                        break;
                    }
                    Check(cut,"Cannot triangulate outline");
                }
                for(int i=0;i<count;i++)
                {
                    int j=(i+1)%count;
                    Tri(i,j,count+j);
                    Tri(i,count+j,count+i);
                }
            }
            CurvedParts curve=null;
            CurvedParts Curves()=>curve=new CurvedParts(Point,Tri);
            if(m.TryGetValue("roundBox",out var rounded)) Curves().RoundedBox(Numbers(rounded,8));
            else if(m.TryGetValue("ellipsoid",out var oval)) Curves().Ellipsoid(Numbers(oval,7));
            else if(m.TryGetValue("shell",out var hollow))
            {
                var spec=List(hollow,4,4);
                Curves().Shell(N(spec[0]),N(spec[1]),N(spec[2]),List(spec[3],2,32).Select(r=>Numbers(r,3)).ToArray());
            }
            else if(m.TryGetValue("revolve",out var revolution))
            {
                var spec=List(revolution,4,4);
                var rings=List(spec[3],2,32).Select(pair=>Numbers(pair,2)).ToArray();
                int sides=N(spec[2]);
                Check(sides>=12 && sides<=96,"Revolve segments 12-96");
                // In dense assemblies spend tessellation on the widest profiles first.
                if(general && Corners>1500 && rings.Length>=5)
                {
                    double radius=rings.Max(row=>(double)row[1]);
                    int useful=(int)Math.Ceiling(Math.PI*Math.Sqrt(Math.Max(0,radius)/12));
                    sides=Math.Min(sides,Math.Max(16,useful));
                }
                Curves().Revolve(N(spec[0]),N(spec[1]),sides,rings.Select(v=>(double)v[0]).ToArray(),rings.Select(v=>(double)v[1]).ToArray());
            }
            else if(m.TryGetValue("box",out object box))
            {
                var b=Numbers(box,6);
                Check((long)b[3]-b[0]>=(general?1:10) && (long)b[4]-b[1]>=(general?1:10),"Box dimensions");
                Extrude(b[2],b[5],new[]{new[]{b[0],b[1]},new[]{b[3],b[1]},new[]{b[3],b[4]},new[]{b[0],b[4]}});
            }
            else if(m.TryGetValue("radial",out object radial))
            {
                var r=Numbers(radial,7);
                int n=r[6];
                Check(n>=4 && n<=96 && r[3]>=(general?1:10) && r[4]>=0 && r[5]>=(general?1:10),"Radial dimensions");
                if(general && n>=10 && n<=16 && r[3]>=100)n=32;
                if(n>16)
                    Curves().Revolve(r[0],r[2],n,new[]{(double)r[1],(double)r[1]+r[5]},new[]{(double)r[3],(double)r[4]});
                else
                {
                for(int k=0;k<2;k++)
                {
                    int radius=r[3+k];
                    for(int j=0;j<(radius==0?1:n);j++)
                    {
                        double angle=2*Math.PI*j/n;
                        Point(r[0]+radius*Math.Cos(angle),(double)r[1]+k*(double)r[5],r[2]+radius*Math.Sin(angle));
                    }
                }
                Join(n,r[4]==0);
                }
            }
            else if(m.TryGetValue("extrude",out object extrusion))
            {
                var e=List(extrusion,3,3);
                Extrude(N(e[0]),N(e[1]),List(e[2],3,13).Select(v=>Numbers(v,2)).ToArray());
            }
            else if((Get(m,"mesh") ?? (general ? Get(m,"surfaceMesh") : null)) is Map mesh && mesh.Count==2)
            {
                part.Open=m.ContainsKey("surfaceMesh");
                foreach(var v in List(Get(mesh,"v"),part.Open?3:4,64))
                {
                    var q=Numbers(v,3);Point(q[0],q[1],q[2]);
                }
                foreach(var face in List(Get(mesh,"f"),part.Open?1:4,120)) f.AddRange(Numbers(face,3));
            }
            else throw new FormatException("Unknown geometry tool");

            Check(f.All(i=>i>=0 && i<p.Count/3),"Part index range");
            var indices=f.ToArray();
            // Built-in tessellators emit consistent oriented indices. Like wire
            // meshes they must pass edge, link, connectedness and volume checks.
            if(curve==null)new GeneratedWinding().Orient(indices,0,_=>{});
            // Require a closed shell before invoking the existing solid validator.
            var edges=new HashSet<int>();
            for(int j=0;j<indices.Length;j++)
            {
                int a=indices[j],b=indices[j%3==2?j-2:j+1];
                if(!edges.Remove(b*4096+a)) edges.Add(a*4096+b);
            }
            Check(part.Open || edges.Count==0,"Open part - use surfaceMesh for a sheet");
            // Landscape geometry is validated in its own units, never as a grabbable prop.
            float scale=general ? 1 : .2f;
            var valid=new MeshAssembly(new WorldPlan(),"build",general,curve!=null).Accept(new MeshChunk {
                requestId="build",id=part.Id,color=part.Tint,surface=part.Surface,generated=true,solid=!part.Open,final=true,
                points=p.ToArray(),faces=indices,pose=new float[]{0,0,0,0,0,0,scale,scale,scale}
            });
            part.Points=valid.Points;part.Faces=valid.Faces;
            part.CornerNormals=curve?.CornerNormals(valid.Faces);
            part.Mapping=curve?.Mapping;
            Check(!Parts.Any(other=>other.Points.SequenceEqual(part.Points) && other.Faces.SequenceEqual(part.Faces)),
                "Repeated identical geometry");
            Check(Corners+indices.Length<=(general?24000:12000),"Rebuild display budget");
            ids.Add(part.Id);
            names.Add(part.Name);
            Corners+=indices.Length;
            var heights=p.Where((_,i)=>i%3==1);
            grounded|=heights.Min()<=.05f && heights.Max()>=.5f;
            Parts.Add(part);
            return part;
        }
    }
}
#endif
