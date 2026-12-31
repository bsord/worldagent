using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using WorldCreation;

// Offline check of the life-attachment protocol and the sound synthesizer. No Unity, network or key.
static class LifeProbe
{
    static int passed, failed;
    static void Expect(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAIL " + what); } }
    static List<WorldActions.Step> Run(string[] ids, params string[] lines)
    {
        var skipped = new List<string>();
        var actions = new WorldActions(ids, new Dictionary<string, string>()) { OnSkipped = (o, r) => skipped.Add(r) };
        var steps = actions.Read(lines).Where(s => s != null).ToList();
        foreach (var s in skipped) steps.Add(new WorldActions.Step { Op = "skipped", Name = s });
        return steps;
    }
    static void Wav(string path, float[] data)
    {
        using var w = new BinaryWriter(File.Create(path));
        int bytes = data.Length * 2;
        w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + bytes);
        w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)1);
        w.Write(WorldSynth.Rate); w.Write(WorldSynth.Rate * 2); w.Write((short)2); w.Write((short)16);
        w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(bytes);
        foreach (float f in data) w.Write((short)Math.Round(Math.Max(-1, Math.Min(1, f)) * 32767));
    }
    static int Main(string[] args)
    {
        string outDir = args.Length > 0 ? args[0] : null;
        var ids = new[] { "gulls", "sailboat", "house" };
        var good = Run(ids,
            "{\"animate\":\"gulls\",\"moves\":[[\"orbit\",0,-20000,45000,1500],[\"bob\",300,4000]]}",
            "{\"animate\":\"sailboat\",\"moves\":[[\"bob\",60,3200],[\"sway\",3,4100]]}",
            "{\"emit\":\"house\",\"slot\":\"smoke\",\"at\":[900,4200,0],\"rate\":10,\"life\":[3000,5000],\"speed\":[250,450],\"dir\":[100,1000,0],\"spread\":8,\"size\":[250,1400],\"colors\":[\"6B6B6B\",\"C8C8C8\"],\"alpha\":[55,0],\"gravity\":-2,\"area\":300,\"glow\":false}",
            "{\"create\":\"candle\",\"name\":\"Brass candle\",\"at\":[0,1000,-2000]}",
            "{\"id\":\"wax\",\"name\":\"Wax column\",\"surface\":\"plain\",\"tint\":\"F4EBD0\",\"box\":[-30,0,-30,30,200,30]}",
            "{\"end\":true}",
            "{\"glow\":\"candle\",\"slot\":\"flame\",\"at\":[0,230,0],\"rgb\":\"FFB060\",\"range\":3500,\"lumens\":500,\"flicker\":45}",
            "{\"sound\":\"@world\",\"slot\":\"surf\",\"volume\":45,\"seconds\":10,\"layers\":[[\"noise\",120,900,70,2800,3600,0,0],[\"noise\",1500,6000,35,2600,3800,0,0]]}",
            "{\"sound\":\"gulls\",\"slot\":\"calls\",\"at\":[0,0,0],\"volume\":70,\"range\":60000,\"seconds\":5,\"every\":[4000,14000],\"layers\":[[\"hollow\",1900,1300,80,30,260,70,60],[\"tone\",2600,1700,40,20,200,70,60]]}",
            "{\"commit\":true}");
        var kinds = string.Join(",", good.Select(s => s.Op));
        Expect(kinds.StartsWith("animate,animate,emit,create,"), "sequence " + kinds);
        Expect(good.Count(s => s.Life != null) == 6 && !good.Any(s => s.Op == "skipped"), "six attachments, none skipped: " + kinds + " / " + string.Join(" | ", good.Where(s => s.Op == "skipped").Select(s => s.Name)));
        Expect(good.Any(s => s.Op == "glow" && s.Id == "candle" && s.Life.Flicker == 45), "glow on an entity created in the same response");
        Expect(good.First(s => s.Op == "animate").Life.Moves[0].Kind == "orbit", "orbit parsed");

        string[] bad = {
            "{\"animate\":\"@world\",\"moves\":[[\"bob\",50,2000]]}",
            "{\"animate\":\"nobody\",\"moves\":[[\"bob\",50,2000]]}",
            "{\"animate\":\"gulls\",\"moves\":[[\"teleport\",1,2000]]}",
            "{\"emit\":\"house\",\"slot\":\"S\",\"rate\":5}",
            "{\"emit\":\"house\",\"slot\":\"smoke\",\"rate\":5,\"script\":\"x\"}",
            "{\"glow\":\"house\",\"slot\":\"lamp\",\"lumens\":500,\"rgb\":\"red\"}",
            "{\"sound\":\"house\",\"slot\":\"hum\",\"volume\":50,\"layers\":[]}",
            "{\"sound\":\"house\",\"slot\":\"hum\",\"volume\":50,\"layers\":[[\"mp3\",100,200,50,0,0,0,0]]}",
        };
        foreach (string line in bad)
        {
            var result = Run(ids, line, "{\"move\":\"house\",\"by\":[0,0,100]}", "{\"commit\":true}");
            Expect(result.Count == 2 && result[0].Op == "move" && result[1].Op == "skipped", "rejects yet continues: " + line);
        }
        var clamped = Run(ids, "{\"animate\":\"gulls\",\"moves\":[[\"bob\",50,20],[\"sway\",2.6,900]]}", "{\"emit\":\"house\",\"slot\":\"smoke\",\"rate\":900,\"speed\":[500,-20]}", "{\"commit\":true}");
        Expect(clamped.Count == 2 && clamped[0].Life.Moves[0].V[1] == 100 && clamped[0].Life.Moves[1].V[0] == 3 && clamped[1].Life.Rate == 200 && clamped[1].Life.Speed[0] == 0, "out-of-range numbers are clamped, not rejected: " + string.Join(",", clamped.Select(c => c.Op + " " + c.Name)));
        var walk = Run(ids, "{\"walk\":\"house\",\"on\":true}", "{\"walk\":\"gulls\",\"on\":false}", "{\"walk\":\"@world\",\"on\":true}", "{\"commit\":true}");
        Expect(walk.Count(s => s.Op == "walk") == 2 && !walk[0].Life.Remove && walk[1].Life.Remove && walk.Any(s => s.Op == "skipped"), "walkable on, off, and not for @world");
        var twice = Run(ids, "{\"emit\":\"house\",\"slot\":\"smoke\",\"rate\":5}", "{\"emit\":\"house\",\"slot\":\"smoke\",\"rate\":9}", "{\"commit\":true}");
        Expect(twice.Count(s => s.Op == "emit") == 1 && twice.Any(s => s.Op == "skipped"), "same slot twice in one response");
        var removal = Run(ids, "{\"emit\":\"house\",\"slot\":\"smoke\",\"rate\":0}", "{\"animate\":\"gulls\",\"moves\":[]}", "{\"sound\":\"@world\",\"slot\":\"surf\",\"volume\":0}", "{\"glow\":\"house\",\"slot\":\"lamp\",\"lumens\":0}", "{\"commit\":true}");
        Expect(removal.Count == 4 && removal.All(s => s.Life != null && s.Life.Remove), "removal forms");
        var gone = Run(ids, "{\"delete\":\"house\"}", "{\"emit\":\"house\",\"slot\":\"smoke\",\"rate\":5}", "{\"commit\":true}");
        Expect(gone.Count(s => s.Op == "emit") == 0, "no attachment on a deleted owner");

        foreach (var step in good.Where(s => s.Op == "sound"))
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            var data = WorldSynth.Render(step.Life);
            clock.Stop();
            double peak = data.Max(v => Math.Abs(v)), rms = Math.Sqrt(data.Sum(v => (double)v * v) / data.Length);
            double seam = Math.Abs(data[0] - data[data.Length - 1]);
            var again = WorldSynth.Render(step.Life);
            Console.WriteLine($"{step.Life.Key}: {data.Length} samples {clock.ElapsedMilliseconds} ms peak {peak:F2} rms {rms:F3} seam {seam:F3}");
            Expect(data.Length == step.Life.Seconds * WorldSynth.Rate && peak > .8 && peak <= .851 && rms > .01, "level " + step.Life.Key);
            Expect(!data.Any(v => float.IsNaN(v) || float.IsInfinity(v)), "finite " + step.Life.Key);
            Expect(seam < .2, "loop seam " + step.Life.Key);
            Expect(data.SequenceEqual(again), "deterministic " + step.Life.Key);
            if (outDir != null) Wav(Path.Combine(outDir, step.Life.Slot + ".wav"), data);
        }
        Console.WriteLine($"{passed} passed, {failed} failed");
        return failed == 0 ? 0 : 1;
    }
}
