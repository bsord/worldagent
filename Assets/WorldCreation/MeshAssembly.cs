using System;
using System.Collections.Generic;
using System.Linq;

namespace WorldCreation
{
    // One new part per transaction. Only chunk zero supplies color and pose.
    [Serializable]
    public sealed class MeshChunk
    {
        public string requestId, id, color, surface;
        public int revision, sequence;
        public float[] pose, points;
        public int[] faces;
        public bool final;
        // Computed locally by the generated-mesh adapter only. Never a wire field.
        [NonSerialized] internal int[] previewTranslationMm;
        [NonSerialized] internal bool generated, solid;
    }

    // A pull never blocks for I/O. Yield null while waiting and dispose to cancel.
    public interface IMeshSource
    {
        IEnumerator<MeshChunk> Open(SceneRequest request);
    }

    // Immutable prefixes on the wire. Indices address all vertices accepted so far,
    // including vertices in the current chunk. A failed transaction cannot resume.
    public sealed class MeshAssembly
    {
        public const int MaxChunks = 128, MaxVertices = 256, MaxTriangles = 512;
        readonly string requestId;
        readonly int revision;
        readonly WorldPlan scene;
        readonly bool landscape,tessellated;
        internal MeshAssembly(WorldPlan scene,string requestId,bool landscape,bool tessellated=false):this(scene,requestId)
        { this.landscape=landscape; this.tessellated=tessellated; }
        readonly List<float> points = new();
        readonly List<int> faces = new();
        readonly HashSet<int> edges = new();
        readonly HashSet<long> triangles = new();
        string id, color, surface;
        float[] pose;
        public int Sequence { get; private set; }
        public bool Complete { get; private set; }
        public bool Cancelled { get; private set; }

        public MeshAssembly(WorldPlan scene, string requestId)
        {
            this.scene = scene;
            revision = scene.Revision;
            this.requestId = requestId;
            Require(!string.IsNullOrEmpty(requestId) && requestId.Length <= 64, "Missing stream token");
        }

        public void Cancel() => Cancelled = true;

        static void Require(bool valid, string reason)
        {
            if (!valid) throw new FormatException(reason);
        }

        public WorldPlan.Part Accept(MeshChunk c)
        {
            Require(!Cancelled && !Complete, "Stream closed");
            try
            {
                Require(c != null && c.requestId == requestId && c.revision == revision &&
                    scene.Revision == revision, "Stale stream");
                Require(c.sequence == Sequence && Sequence < MaxChunks &&
                    (c.final || Sequence < MaxChunks-1), "Unexpected chunk sequence");
                if (Sequence == 0)
                {
                    Require(!string.IsNullOrEmpty(c.id) && c.id.Length <= 32 &&
                        c.id.All(ch => "abcdefghijklmnopqrstuvwxyz0123456789_-".Contains(ch)) &&
                        !scene.Parts.ContainsKey(c.id) && scene.Parts.Count < 24, "Bad or occupied part ID");
                    Require(c.pose != null && c.pose.Length == 9 && c.pose.All(n => Math.Abs(n) <= 3600)
                        && c.color != null, "Invalid stream metadata");
                    id = c.id;
                    color = WorldPlan.Tint(c.color);
                    surface = SurfacePalette.Validate(c.surface ?? "plain");
                    pose = (float[])c.pose.Clone();
                }
                else Require(c.id == id && c.pose == null && c.color == null && c.surface == null, "Part metadata changed");

                Require(c.points != null && c.points.Length % 3 == 0 && c.points.Length <= (tessellated?2002:MaxVertices)*3 &&
                    c.faces != null && c.faces.Length >= 3 && c.faces.Length % 3 == 0 &&
                    c.faces.Length <= (tessellated?4000:MaxTriangles)*3, "Bad chunk dimensions");
                int nv = (points.Count+c.points.Length)/3, nt = (faces.Count+c.faces.Length)/3;
                Require(nv <= 4096 && nt <= 8192 && nv + scene.Parts.Values.Sum(p => p.Points.Length/3) <= 12000 &&
                    nt + scene.Parts.Values.Sum(p => p.Faces.Length/3) <= 16000, "Stream geometry limit");
                Require(c.points.All(n => landscape ? !float.IsNaN(n) && !float.IsInfinity(n) : Math.Abs(n) <= 3600), "Invalid coordinates");
                if (c.previewTranslationMm != null)
                {
                    var delta = c.previewTranslationMm;
                    Require(delta.Length == 3 && delta.All(n=>n>=-100 && n<=100), "Invalid preview translation");
                    // A single rigid shift of the unpublished prefix. Reconstruct
                    // integer millimetres to avoid rounding drift over many batches.
                    for (int i=0;i<points.Count;i++)
                    {
                        int mm = (int)Math.Round(points[i]*1000) + delta[i%3];
                        Require(mm>=-400 && mm<=400, "Translated preview outside bounds");
                        points[i] = mm/1000f;
                    }
                }
                points.AddRange(c.points);
                for (int i=0; i<c.faces.Length; i+=3)
                {
                    int a = c.faces[i], b = c.faces[i+1], d = c.faces[i+2];
                    try { WorldPlan.Face(points, faces, a, b, d); }
                    catch (FormatException e)
                    {
                        throw new FormatException($"{e.Message} / seq {Sequence} triangle {i/3} [{a},{b},{d}]");
                    }
                    // With <=4096 vertices, each index fits exactly in twelve bits.
                    void AddEdge(int x,int y)
                    {
                        if (edges.Add((x<<12)|y)) return;
                        string issue = edges.Contains((y<<12)|x) ? "Non-manifold edge" : "Inconsistent winding";
                        throw new FormatException($"{issue} {x}-{y} / seq {Sequence} triangle {i/3} [{a},{b},{d}]");
                    }
                    AddEdge(a,b); AddEdge(b,d); AddEdge(d,a);
                    int min = Math.Min(a,Math.Min(b,d)), max = Math.Max(a,Math.Max(b,d));
                    long key = ((long)min<<24) | ((long)(a+b+d-min-max)<<12) | (uint)max;
                    Require(triangles.Add(key), "Duplicate face");
                }
                var result = new WorldPlan.Part { Id=id, Color=color, Surface=surface, Pose=(float[])pose.Clone(),
                    Points=points.ToArray(), Faces=faces.ToArray() };
                if(!landscape) WorldPlan.CheckPose(result);
                if (c.final) CheckFans(nv);
#if UNITY_EDITOR_WIN || (!UNITY_EDITOR && (UNITY_ANDROID || UNITY_STANDALONE_WIN)) || QUEST_PROBE
                if (c.final && c.generated && c.solid)
                    result = GeneratedSolid.Finish(result, scene, requestId,landscape,tessellated);
#endif
                Sequence++;
                Complete = c.final;
                return result;
            }
            catch
            {
                Cancel();
                throw;
            }
        }

        // Each vertex link must be a single open chain or a single cycle.
        // Intermediate patches can still be joined by a subsequent chunk.
        void CheckFans(int count)
        {
            var links = new Dictionary<int,int>[count];
            for (int i=0; i<faces.Count; i+=3)
                for (int j=0; j<3; j++)
                {
                    var link = links[faces[i+j]] ??= new Dictionary<int,int>();
                    link.Add(faces[i+(j+1)%3], faces[i+(j+2)%3]);
                }
            for (int vertex=0;vertex<links.Length;vertex++)
            {
                var link = links[vertex];
                if (link == null) throw new FormatException($"Unreferenced vertex {vertex} / seq {Sequence}");
                var incoming = new HashSet<int>(link.Values);
                int start = link.Keys.First();
                foreach (int k in link.Keys)
                    if (!incoming.Contains(k)) { start = k; break; }
                int current = start, visited = 0;
                while (link.TryGetValue(current, out int next))
                {
                    visited++;
                    if (next == start) break;
                    current = next;
                }
                if (visited != link.Count)
                    throw new FormatException($"Disconnected vertex fan at {vertex} / seq {Sequence} visited {visited} of {link.Count}");
            }
        }
    }
}
