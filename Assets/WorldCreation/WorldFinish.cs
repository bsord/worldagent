#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace WorldCreation
{
    // Read-only authoring metadata for the bundled atlas, never inferred from the prompt.
    internal sealed class WorldFinish
    {
        internal const int Cap=1536;
        internal const string Instructions =
            "You direct a Unity world editor. Input is a catalog of editable regions with current finishes and a user request. "+
            "Only tool: set_surface on one named region per record. Choose the actual target and materials from the request. "+
            "Return ONLY 1-4 compact ASCII JSON objects separated by newlines, no Markdown or other output. "+
            "Exact fields: target (one catalog key as given), surface (one of brick, wood, stone, grass, sand, metal), "+
            "tileMm (integer width of repeating square tile in millimeters, 500 to 3200), tint (six RGB hex digits, no #, "+
            "multiplicative, FFFFFF for natural color). A brick tile has 4 bricks across and 8 courses; prefer 1600-2400 mm for distant visibility. "+
            "Change only requested regions. A building material change affects exterior walls including gables. Preserve trim and roof unless specified. "+
            "No repeated targets. If ambiguous, unsupported or unrelated, return only {\"unsupported\":true}. No code, URLs, paths, tools beyond this schema.";

        internal readonly string Target,Surface,Tint;
        internal readonly int Tile;
        internal int[] Look,Lamp;
        internal int Relief=-1;
        internal bool SetLamp;
        internal bool Fit;
        internal string Description => $"{Surface} {Tile}mm {Tint}"+(Look==null?"":" look "+string.Join(",",Look));
        internal WorldFinish(string target,string surface,string tint,int tile)
        { Target=target; Surface=surface; Tint=tint; Tile=tile; }

        internal static string Original(string key) => key switch {
            "house.walls" => "timber walls and gables",
            "house.roof" => "slate",
            "house.chimney" => "stone",
            "lighthouse.red_bands_and_cap" => "red",
            "lighthouse.white_bands" => "white",
            "sailboat.hull" => "red wood",
            "sailboat.sails" => "canvas",
            _ => "wood"
        };
        internal static string Region(string id,float u,float v)
        {
            int slot=(int)(v*8)*8+(int)(u*8);
            return (id,slot) switch {
                ("house",14 or 15) => "house.walls",
                ("house",32) => "house.roof",
                ("house",12) => "house.door",
                ("house",9) => "house.chimney",
                ("landing",14 or 15) => "landing.boards",
                ("lighthouse",19) => "lighthouse.red_bands_and_cap",
                ("lighthouse",36) => "lighthouse.white_bands",
                ("sailboat",19) => "sailboat.hull",
                ("sailboat",36 or 22) => "sailboat.sails",
                _ => null
            };
        }
        internal static string Input(string prompt,Dictionary<string,string> catalog)
        {
            if(string.IsNullOrWhiteSpace(prompt) || prompt.Length>600 || prompt.Any(char.IsControl) ||
               Encoding.UTF8.GetByteCount(prompt)>1600) throw new FormatException("Type a request (1-600 characters)");
            if(catalog.Count==0) throw new FormatException("Replay Lantern Sound first");
            return "Editable regions:\n"+string.Join("\n",catalog.OrderBy(p=>p.Key).Select(p=>p.Key+" = "+p.Value))+
                "\nUser request:\n"+prompt;
        }
        internal static IEnumerable<WorldFinish> Read(string input,Dictionary<string,string> catalog,IResponseLines provider)
        {
            var seen=new HashSet<string>();
            foreach(string line in QuestMesh.Records(provider,input,2048))
            {
                if(line==null) { yield return null; continue; }
                if(line.Length>384 || seen.Count>=4) throw new FormatException("Surface operation budget");
                var m=MeshJson.Parse(line);
                if(m.Count==1 && m.TryGetValue("unsupported",out var why) && why is true)
                    throw new FormatException("Agent cannot resolve that edit");
                if(m.Count!=4 || !m.TryGetValue("target",out var name) || !(name is string target) ||
                   !catalog.ContainsKey(target) || !seen.Add(target)) throw new FormatException("Unknown or duplicate surface target");
                if(!m.TryGetValue("surface",out var finish) || !(finish is string surface) || surface=="plain" ||
                   !m.TryGetValue("tileMm",out var size) || !(size is int tile) || tile<500 || tile>3200 ||
                   !m.TryGetValue("tint",out var color) || !(color is string tint))
                    throw new FormatException("Invalid finish, scale or tint");
                yield return new WorldFinish(target,SurfacePalette.Validate(surface),WorldPlan.Tint(tint),tile);
            }
            if(seen.Count==0) throw new FormatException("No surface operation");
        }
    }
}
#endif
