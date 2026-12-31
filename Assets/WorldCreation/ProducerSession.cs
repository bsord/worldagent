using System;
using System.Globalization;
using System.Linq;
using System.Text;

namespace WorldCreation
{
    // Only F8 creates an offer. One explicit fetch per listener, even across reconnects.
    public sealed class DraftOffer
    {
        readonly int revision;
        string encoded;
        public DraftOffer(string text, int revision)
        {
            if (string.IsNullOrWhiteSpace(text) || text.Length > 600 || text.Any(char.IsControl) ||
                Encoding.UTF8.GetByteCount(text) > 1600) throw new FormatException("Invalid draft");
            this.revision = revision;
            encoded = Convert.ToBase64String(Encoding.UTF8.GetBytes(text));
        }
        internal string Take(int current)
        {
            if (encoded == null || current != revision) throw new FormatException("No current draft");
            string result = encoded;
            encoded = null;
            return result;
        }
    }

    public interface IProducerStage
    {
        SceneRequest Snapshot();
        SceneRequest BeginStream(string prompt, bool flatShading = false);
        void Push(MeshChunk chunk);
        void Cancel();
    }

    // Single connection, lockstep request/reply. No command may name a file or run code.
    public sealed class ProducerSession
    {
        readonly IProducerStage stage;
        string token, id, color, surface;
        float[] pose;
        int revision, sequence, vertices, triangles;
        double started, lastPatch;
        public bool Active => token != null;
        public string Status { get; private set; } = "Connected";

        readonly DraftOffer offer;
        public ProducerSession(IProducerStage stage, DraftOffer offer = null)
        {
            this.stage = stage;
            this.offer = offer;
        }

        public void Disconnect()
        {
            if (Active) stage.Cancel();
            token = null;
        }

        public bool Expired(double now) => Active && (now-started >= 60 || now-lastPatch >= 10);

        static void Check(bool valid, string message)
        {
            if (!valid) throw new FormatException(message);
        }

        static int Count(string text)
        {
            if (text.Length > 10 || !int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int value))
                throw new FormatException("Invalid integer");
            return value;
        }

        static float[] Numbers(string[] args, int start, int length)
        {
            var result = new float[length];
            for (int i = 0; i < length; i++)
            {
                string s = args[start+i];
                Check(s.Length <= 32 && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture,
                    out result[i]) && Math.Abs(result[i]) <= 3600, "Invalid number");
            }
            return result;
        }

        public string Handle(string line, double now)
        {
            try
            {
                Check(!Expired(now), "Stream timeout");
                Check(line != null && line.Length <= 65535, "Invalid frame");
                string[] a = line.Split(new[]{' '}, StringSplitOptions.RemoveEmptyEntries);
                Check(a.Length >= 2 && a[0] == "QW1", "Bad protocol");
                var scene = stage.Snapshot();
                Check(!Active || scene.revision == revision, "Scene changed");
                switch (a[1])
                {
                    case "DRAFT":
                        Check(!Active && a.Length == 2 && offer != null, "Draft sharing off");
                        string draft = offer.Take(scene.revision);
                        Status = "Draft collected / review in terminal";
                        return "{\"ok\":true,\"preview\":null,\"revision\":" + scene.revision +
                            ",\"draft\":\"" + draft + "\"}";
                    case "STATE":
                        Check(a.Length == 2, "Bad state query");
                        return Reply(true, "state", scene);
                    case "BEGIN":
                        Check(!Active && (a.Length == 14 || a.Length == 15), "Bad begin");
                        revision = Count(a[2]);
                        Check(scene.revision == revision, "Stale revision");
                        id = a[3];
                        Check(id.Length <= 32 && id.All(ch => "abcdefghijklmnopqrstuvwxyz0123456789_-".Contains(ch)),
                            "Bad part ID");
                        Check(scene.objects.Length < 24 && !scene.objects.Any(o => o.id == id), "Occupied ID or full scene");
                        color = WorldPlan.Tint(a[4]);
                        pose = Numbers(a,5,9);
                        surface = SurfacePalette.Validate(a.Length == 15 ? a[14] : "plain");
                        WorldPlan.CheckPose(new WorldPlan.Part {Pose=pose, Points=Array.Empty<float>()});
                        var request = stage.BeginStream("Local geometry");
                        token = request.requestId;
                        Check(request.revision == revision, "Stale revision");
                        started = lastPatch = now;
                        sequence = vertices = triangles = 0;
                        Status = "Receiving " + id;
                        return Reply(true, "ready", request);
                    case "PATCH":
                    case "COMMIT":
                    case "CANCEL":
                        Check(Active && a.Length >= 6 && a[2] == token && Count(a[3]) == revision &&
                              a[4] == id && Count(a[5]) == sequence, "Wrong stream, revision, ID or sequence");
                        if (a[1] == "CANCEL")
                        {
                            Check(a.Length == 6, "Bad cancel");
                            Disconnect();
                            Status = "Preview cancelled";
                            return Reply(true, "cancelled", scene);
                        }
                        Check(a.Length >= 8, "Missing batch");
                        int nv = Count(a[6]), nt = Count(a[7]);
                        Check(nv <= MeshAssembly.MaxVertices && nt > 0 && nt <= MeshAssembly.MaxTriangles &&
                            a.Length == 8+3*(nv+nt), "Invalid batch sizes");
                        var points = Numbers(a,8,3*nv);
                        int[] faces = new int[3*nt];
                        for (int i=0; i<faces.Length; i++) faces[i]=Count(a[8+3*nv+i]);
                        bool commit = a[1] == "COMMIT";
                        stage.Push(new MeshChunk {
                            requestId=token, revision=revision, id=id, sequence=sequence,
                            surface=sequence==0 ? surface : null, pose=sequence==0 ? pose : null, color=sequence==0 ? color : null,
                            points=points, faces=faces, final=commit
                        });
                        lastPatch = now;
                        sequence++;
                        vertices += nv;
                        triangles += nt;
                        if (commit) token = null;
                        Status = commit ? "Committed " + id : $"Patch {sequence} / {vertices} vertices";
                        return Reply(true,commit ? "committed" : "accepted",stage.Snapshot());
                    default: throw new FormatException("Unknown command");
                }
            }
            catch (FormatException e)
            {
                Disconnect();
                Status = e.Message;
                return Reply(false, e.Message, stage.Snapshot());
            }
        }

        // Ordinary replies never contain the separately opted-in draft.
        static string Safe(string s) => new string((s ?? "").Take(100)
            .Select(c => c >= ' ' && c <= '~' && c != '"' && c != '\\' ? c : '_').ToArray());

        string Reply(bool ok, string message, SceneRequest state)
        {
            var b = new StringBuilder();
            b.Append("{\"ok\":").Append(ok ? "true" : "false")
                .Append(",\"message\":\"").Append(Safe(message)).Append("\",\"revision\":").Append(state.revision)
                .Append(",\"focus\":\"").Append(Safe(state.focus)).Append("\",\"preview\":");
            if (!Active) b.Append("null");
            else b.Append("{\"requestId\":\"").Append(Safe(token)).Append("\",\"id\":\"").Append(id)
                .Append("\",\"next\":").Append(sequence).Append(",\"vertices\":").Append(vertices)
                .Append(",\"triangles\":").Append(triangles).Append('}');
            b.Append(",\"objects\":[");
            bool comma=false;
            foreach (var item in state.objects)
            {
                if (comma) b.Append(',');
                comma=true;
                b.Append("{\"id\":\"").Append(Safe(item.id)).Append("\",\"color\":\"").Append(Safe(item.color))
                    .Append("\",\"surface\":\"").Append(Safe(item.surface))
                    .Append("\",\"vertices\":").Append(item.vertices).Append(",\"triangles\":").Append(item.triangles)
                    .Append(",\"pose\":[");
                for (int i=0; i<item.pose.Length; i++)
                {
                    if (i>0) b.Append(',');
                    b.Append(item.pose[i].ToString("R", CultureInfo.InvariantCulture));
                }
                b.Append("]}");
            }
            return b.Append("]}").ToString();
        }
    }
}
