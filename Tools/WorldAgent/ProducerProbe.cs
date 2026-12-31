// Test-only host. Uses production sockets, session, mesh validator and scene data.
// No Unity objects, rendering, XR or inference are involved.
using System;
using System.Diagnostics;
using System.Threading;
using WorldCreation;

sealed class ProducerProbe : IProducerStage
{
    readonly WorldPlan state = new WorldPlan();
    MeshAssembly stream;
    WorldPlan.Part preview;
    public SceneRequest Snapshot() => SceneRequest.Describe(state);
    public SceneRequest BeginStream(string prompt, bool flatShading = false)
    {
        if (stream != null || preview != null) throw new Exception("Leaked preview");
        var request = Snapshot();
        request.requestId = Guid.NewGuid().ToString("N");
        stream = new MeshAssembly(state,request.requestId);
        return request;
    }
    public void Push(MeshChunk chunk)
    {
        preview = stream.Accept(chunk);
        if (!stream.Complete) return;
        state.CommitStreamPart(preview);
        preview = null;
        stream = null;
    }
    public void Cancel()
    {
        stream?.Cancel();
        stream = null;
        preview = null;
    }

    static volatile bool stop;
    static void Main(string[] args)
    {
        var target = new ProducerProbe();
        var clock = Stopwatch.StartNew();
        if (args.Length == 1 && args[0] == "--stdio")
        {
            // Trusted test driver only. No socket or Unity editor involved.
            var session = new ProducerSession(target);
            // Test-only app action. No production command can publish a draft.
            if (session.Handle("QW1 DRAFT",0).Contains("\"ok\":true")) throw new Exception("Default sharing");
            var offer = new DraftOffer("Synthetic ridge",0);
            if (!new ProducerSession(target,offer).Handle("QW1 DRAFT",0)
                    .Contains(Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Synthetic ridge"))) ||
                new ProducerSession(target,offer).Handle("QW1 DRAFT",0).Contains("\"ok\":true"))
                throw new Exception("Draft isolation");
            string line;
            while ((line = Console.ReadLine()) != null)
            {
                if (line == "TEST_OFFER")
                {
                    session = new ProducerSession(target, new DraftOffer("Synthetic ridge", target.Snapshot().revision));
                    continue;
                }
                Console.WriteLine(session.Handle(line, clock.Elapsed.TotalSeconds));
                Console.Out.Flush();
            }
            session.Disconnect();
            if (target.preview != null || target.stream != null) throw new Exception("Leaked preview");
            return;
        }
        using (var server = new LocalMeshServer(target,0))
        {
            Console.WriteLine("PORT " + server.Port);
            Console.Out.Flush();
            new Thread(() => { Console.ReadLine(); stop=true; }) { IsBackground=true }.Start();
            while (!stop && clock.Elapsed.TotalSeconds < 45)
            {
                server.Tick(clock.Elapsed.TotalSeconds);
                Thread.Sleep(1);
            }
        }
        if (target.preview != null || target.stream != null) throw new Exception("Host cleanup failed");
    }
}
