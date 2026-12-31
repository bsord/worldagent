#if UNITY_EDITOR_WIN || QUEST_PROBE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace WorldCreation.Tests
{
    // Only the HTTP line source is substituted. No credential or transport fallback.
    internal sealed class MountainFixture : IResponseLines
    {
        public const string Prompt = "Create a low-poly mountain with a broad rocky base and an off-center summit. " +
            "Use a stone surface. About 600 mm wide and 400 mm tall. Use 3 to 5 batches, under 40 vertices and 65 triangles.";
        readonly Func<double> now;
        internal enum Scenario { Clean, ReversedBand, ProviderError, ThirdFace, Captured }
        // Geometry only, recovered from four numeric batch diagnostics. No provider metadata.
        internal static readonly string[] Captured = {
            "{\"seq\":0,\"v\":[[-300,0,-180],[-150,20,-220],[0,0,-200],[160,15,-210],[300,0,-170],[-280,0,0],[-120,35,10],[40,25,-20],[210,30,5],[290,0,20]],\"f\":[[0,1,5],[1,6,5],[1,2,6],[2,7,6],[2,3,7],[3,8,7],[3,4,8],[4,9,8]],\"last\":false}\n",
            "{\"seq\":1,\"v\":[[-260,120,-160],[-110,180,-120],[30,220,-140],[160,170,-110],[250,130,-130]],\"f\":[[5,6,10],[6,11,10],[6,7,11],[7,12,11],[7,8,12],[8,13,12],[8,9,13],[9,14,13]],\"last\":false}\n",
            "{\"seq\":2,\"v\":[[-180,240,-110],[-40,330,-60],[80,390,-80],[170,310,-50],[220,240,-80]],\"f\":[[10,11,15],[11,16,15],[11,12,16],[12,17,16],[12,13,17],[13,18,17],[13,14,18],[14,19,18]],\"last\":false}\n",
            "{\"seq\":3,\"v\":[[-120,400,-70],[20,430,-20],[120,400,-40]],\"f\":[[15,16,20],[16,21,20],[16,17,21],[17,22,21],[17,18,22],[18,19,22]],\"last\":true}\n",
        };
        readonly Scenario scenario;
        public int Calls, Batches, Reports;
        public string Submitted;

        public MountainFixture(Func<double> clock, Scenario scenario)
        {
            now = clock;
            this.scenario = scenario;
        }

        public void Report(Dictionary<string,object> response) { Reports++; }

        // Eight sample points per level. Compute each new level only after the
        // preceding preview has been accepted. The final fan shares one apex.
        string Batch(int level)
        {
            // The historical capture predates the intent field. Replay its exact
            // coordinates and faces as a requested solid, not a sheet.
            if (scenario==Scenario.Captured) return level==0 ?
                Captured[level].Insert(1,"\"solid\":true,") : Captured[level];
            bool last = level == 3;
            var points = new List<string>();
            var faces = new List<string>();
            string Triple(int x, int y, int z) =>
                string.Format(CultureInfo.InvariantCulture,"[{0},{1},{2}]",x,y,z);
            void Ring(int index)
            {
                for (int i=0; i<8; i++)
                {
                    double angle = i*Math.PI/4 + index*.08;
                    int radius = 303 - 76*index + (i*29 + index*17)%41;
                    points.Add(Triple((int)(Math.Cos(angle)*radius) + index*13,
                        -185+index*94+(index==0 ? 0 : (i*31+index*11)%47),
                        (int)(Math.Sin(angle)*radius)));
                }
            }
            if (level==0) Ring(0);
            if (last) points.Add(Triple(63,236,13));
            else Ring(level+1);
            for (int i=0; i<8; i++)
            {
                int a=8*level+i, b=8*level+(i+1)%8;
                if (level==1 && scenario==Scenario.ReversedBand)
                {
                    faces.Add(Triple(a,b,a+8));
                    faces.Add(Triple(b,b+8,a+8));
                }
                else
                {
                    faces.Add(Triple(a,last ? 32 : a+8,b));
                    if (!last) faces.Add(Triple(b,a+8,b+8));
                }
            }
            // Two triangles in the first band already touch 1-8.
            if (level==1 && scenario==Scenario.ThirdFace) faces.Add(Triple(1,8,16));
            return "{"+(level==0?"\"solid\":false,":"")+"\"seq\":"+level+",\"v\":["+string.Join(",",points)+"],\"f\":["+
                string.Join(",",faces)+"],\"last\":"+(last?"true":"false")+"}\n";
        }
        static string Quote(string text) => "\"" + text.Replace("\\","\\\\").Replace("\"","\\\"").Replace("\n","\\n")+"\"";

        public IEnumerable<string> Post(string prompt)
        {
            Calls++;
            Submitted = prompt;
            int sequence=0;
            string Event(string type,string fields) => "data: {\"type\":\""+type+
                "\",\"sequence_number\":"+(sequence++)+","+fields+"}";
            const string item = "\"item_id\":\"mountain\",\"content_index\":0,";
            var full = new StringBuilder();
            for (int i=0;i<4;i++)
            {
                double next = now()+.72;
                while (now()<next) yield return null;
                if (scenario==Scenario.ProviderError && i==2)
                {
                    yield return Event("error","\"code\":\"invalid_request_error\",\"message\":\"Synthetic rejection\"");
                    yield return "";
                    yield break;
                }
                string line = Batch(i);
                Batches++;
                full.Append(line);
                for (int j=0; j<line.Length; j+=43)
                {
                    yield return Event("response.output_text.delta",item+"\"delta\":"+
                        Quote(line.Substring(j,Math.Min(43,line.Length-j))));
                    yield return "";
                }
            }
            string text = Quote(full.ToString());
            yield return Event("response.output_text.done",item+"\"text\":"+text);
            yield return "";
            yield return Event("response.completed","\"response\":{\"status\":\"completed\",\"output\":["+
                "{\"id\":\"mountain\",\"type\":\"message\",\"status\":\"completed\",\"role\":\"assistant\","+
                "\"content\":[{\"type\":\"output_text\",\"text\":"+text+"}]}]}");
            yield return "";
        }
    }
}
#endif
