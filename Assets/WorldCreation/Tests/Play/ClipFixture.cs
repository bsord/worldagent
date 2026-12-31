#if UNITY_EDITOR_WIN || QUEST_PROBE
using System.Collections.Generic;
using System.Linq;

namespace WorldCreation.Tests
{
    // Connected voxel footprints extruded into indexed closed shells. The
    // decoder sees the same mesh rows as it would in a streamed response.
    internal static class ClipFixture
    {
        internal static string Make(string id,int axis=2)
        {
            bool saddle=id=="saddle", split=id=="fork";
            string[] grid=id=="tunnels"?new[]{"#####","#.#.#","#####"}:
                saddle?new[]{"##","##"}:new[]{"###","#..","###"};
            int w=grid[0].Length,h=grid.Length;
            var vertices=new Dictionary<(int,int,int),int>();
            var faces=new List<string>();
            bool Full(int x,int y)=>x>=0 && x<w && y>=0 && y<h && grid[y][x]=='#';
            int Point(int x,int y,int z)
            {
                int u=(2*x-w)*1000,v=(2*y-h)*1000,t=z*3000;
                if(saddle && z>0) t=y==1 ? (x==1?1000:2000) : 500;
                if(split) (u,v,t)=(v,t,u);
                var key=axis==2?(u,v,t):axis==0?(t,u,v):(v,t,u);
                if(!vertices.TryGetValue(key,out var index)) vertices.Add(key,index=vertices.Count);
                return index;
            }
            void Quad(int a,int b,int c,int d)
            {
                faces.Add($"[{a},{b},{c}]");
                faces.Add($"[{a},{c},{d}]");
            }
            for(int x=0;x<w;x++)
            for(int y=0;y<h;y++)
            {
                if(!Full(x,y)) continue;
                int a=Point(x,y,-1),b=Point(x+1,y,-1),c=Point(x+1,y+1,-1),d=Point(x,y+1,-1);
                int e=Point(x,y,1),f=Point(x+1,y,1),g=Point(x+1,y+1,1),k=Point(x,y+1,1);
                Quad(a,d,c,b); Quad(e,f,g,k);
                if(!Full(x,y-1)) Quad(a,b,f,e);
                if(!Full(x+1,y)) Quad(b,c,g,f);
                if(!Full(x,y+1)) Quad(c,d,k,g);
                if(!Full(x-1,y)) Quad(d,a,e,k);
            }
            var points=vertices.OrderBy(p=>p.Value).Select(p=>$"[{p.Key.Item1},{p.Key.Item2},{p.Key.Item3}]");
            return "{\"id\":\""+id+"\",\"name\":\"Test "+id+"\",\"surface\":\"stone\",\"tint\":\"C1BBAA\",\"mesh\":{\"v\":["+
                string.Join(",",points)+"],\"f\":["+string.Join(",",faces)+"]}}";
        }
    }
}
#endif
