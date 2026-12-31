using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace WorldCreation
{
    // No Unity or provider dependencies. All edits are prepared on a copy before publication.
    public sealed class WorldPlan
    {
        public sealed class Part
        {
            public string Id, Color, Surface = "plain";
            public float[] Pose; // xyz, Euler degrees, xyz scale
            public float[] Points;
            public int[] Faces;
            internal Part Copy() => (Part)MemberwiseClone();
        }

        public readonly Dictionary<string, Part> Parts = new();
        public string Focus = "";
        public int Revision;

        internal void CommitStreamPart(Part part)
        {
            Parts.Add(part.Id, part);
            Focus = part.Id;
            Revision++;
        }

        static void Check(bool valid, string reason)
        {
            if (!valid) throw new FormatException(reason);
        }

        static float Number(string value)
        {
            Check(float.TryParse(value, NumberStyles.Float, CultureInfo.InvariantCulture, out float n)
                  && Math.Abs(n) <= 3600, "Bad number");
            return n;
        }

        internal static string Tint(string value)
        {
            Check(value.Length == 6 && value.All(Uri.IsHexDigit), "Expected RGB hex");
            return value;
        }

        internal static void CheckPose(Part part)
        {
            var p = part.Pose;
            Check(Math.Abs(p[0]) <= 3 && Math.Abs(p[1]) <= 2 && Math.Abs(p[2]) <= 3, "Outside workspace");
            for (int i = 6; i < 9; i++) Check(p[i] >= .05f && p[i] <= 6, "Scale limit");
            double radius2 = 0;
            for (int i = 0; i < part.Points.Length; i += 3)
            {
                double r = 0;
                for (int j = 0; j < 3; j++)
                {
                    float a = part.Points[i+j] * p[6+j];
                    r += a*a;
                }
                radius2 = Math.Max(radius2, r);
            }
            Check(radius2 <= 4, "Model radius exceeds 2 m");
        }

        internal static void Face(List<float> points, List<int> faces, int a, int b, int c)
        {
            int count = points.Count / 3;
            Check(a >= 0 && b >= 0 && c >= 0 && a < count && b < count && c < count, "Face index");
            float x = points[b*3]-points[a*3], y = points[b*3+1]-points[a*3+1], z = points[b*3+2]-points[a*3+2];
            float u = points[c*3]-points[a*3], v = points[c*3+1]-points[a*3+1], w = points[c*3+2]-points[a*3+2];
            Check(Math.Abs(y*w-z*v)+Math.Abs(z*u-x*w)+Math.Abs(x*v-y*u) > 1e-8, "Degenerate face");
            faces.Add(a); faces.Add(b); faces.Add(c);
        }

        public WorldPlan Prepare(string input, string requestId)
        {
            Check(!string.IsNullOrEmpty(input) && input.Length <= 262144 && !string.IsNullOrEmpty(requestId), "Plan size");
            var lines = input.Trim().Split('\n');
            Check(lines.Length >= 3 && lines.Length <= 12500 &&
                lines[0].Trim() == $"world {requestId} {Revision}" && lines[lines.Length-1].Trim() == "commit", "Incomplete or stale plan");
            var next = new WorldPlan { Revision = Revision+1, Focus = Focus };
            foreach (var pair in Parts) next.Parts.Add(pair.Key, pair.Value.Copy());

            int edits = 0;
            for (int line = 1; line < lines.Length-1; line++)
            {
                var args = Tokens(lines[line]);
                Check(++edits <= 32 && args.Length >= 2, "Bad operation or edit budget");
                string op = args[0], id = args[1];
                Check(id.Length <= 32 && id.All(ch => "abcdefghijklmnopqrstuvwxyz0123456789_-".Contains(ch)), "Bad ID");
                bool existing = next.Parts.TryGetValue(id, out var part);
                if (op == "mesh" || op == "replace" || op == "append")
                {
                    Check(op == "mesh" ? !existing : existing, "ID conflict");
                    if (op == "mesh")
                    {
                        Check(args.Length == 12 && next.Parts.Count < 24, "Mesh header or part limit");
                        part = new Part { Id=id, Color=Tint(args[2]), Pose=args.Skip(3).Select(Number).ToArray() };
                        next.Parts.Add(id, part);
                    }
                    else Check(args.Length == 2, "Geometry header");
                    ReadGeometry(lines, ref line, part, op == "append");
                }
                else
                {
                    Check(existing, "Unknown part");
                    switch (op)
                    {
                        case "pose" when args.Length == 11:
                            part.Pose = args.Skip(2).Select(Number).ToArray();
                            break;
                        case "shift" when args.Length == 5:
                        case "scale" when args.Length == 3:
                            part.Pose = (float[])part.Pose.Clone();
                            for (int j = 0; j < 3; j++)
                                if (op == "shift") part.Pose[j] += Number(args[j+2]);
                                else part.Pose[j+6] *= Number(args[2]);
                            break;
                        case "surface" when args.Length == 3: part.Surface = SurfacePalette.Validate(args[2]); break;
                        case "paint" when args.Length == 3: part.Color = Tint(args[2]); break;
                        case "focus" when args.Length == 2: break;
                        case "remove" when args.Length == 2:
                            next.Parts.Remove(id);
                            if (next.Focus == id) next.Focus = "";
                            continue;
                        default: throw new FormatException("Unknown operation or arguments");
                    }
                }
                CheckPose(part);
                next.Focus = id;
                Check(next.Parts.Values.Sum(p => p.Faces.Length) <= 48000 &&
                      next.Parts.Values.Sum(p => p.Points.Length) <= 36000, "Scene budget exceeded");
            }
            return next;
        }

        static string[] Tokens(string line)
        {
            Check(line.Length <= 256, "Line too long");
            return line.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
        }

        static void ReadGeometry(string[] lines, ref int line, Part part, bool append)
        {
            var points = new List<float>();
            var faces = new List<int>();
            int previous = -1, sides = 0;
            while (++line < lines.Length-1)
            {
                var row = Tokens(lines[line]);
                if (row.Length == 1 && row[0] == "end") break;
                // Optional cross-sections compress long vertex lists for a text model.
                if (row.Length == 8 && row[0] == "ring")
                {
                    Check(int.TryParse(row[1], NumberStyles.None, CultureInfo.InvariantCulture, out int n)
                        && n >= 3 && n <= 48 && (previous < 0 || n == sides), "Ring sides");
                    int start = points.Count/3;
                    Check(start+n <= 4096, "Vertex limit");
                    float x=Number(row[2]), y=Number(row[3]), z=Number(row[4]);
                    float rx=Number(row[5]), rz=Number(row[6]), twist=Number(row[7]);
                    Check(rx > 0 && rz > 0, "Ring radius");
                    for (int i=0; i<n; i++)
                    {
                        double a = Math.PI*(2.0*i/n + twist/180.0);
                        points.Add(x + rx*(float)Math.Cos(a));
                        points.Add(y);
                        points.Add(z + rz*(float)Math.Sin(a));
                    }
                    if (previous >= 0)
                        for (int i=0; i<n; i++)
                        {
                            int j = (i+1)%n;
                            Face(points, faces, previous+i, start+i, start+j);
                            Face(points, faces, previous+i, start+j, previous+j);
                        }
                    previous = start;
                    sides = n;
                    continue;
                }
                Check(row.Length == 4, "Expected vertex or triangle");
                if (row[0] == "v")
                {
                    for (int k=1; k<=3; k++) points.Add(Number(row[k]));
                }
                else if (row[0] == "f")
                {
                    int Index(string s)
                    {
                        Check(int.TryParse(s, NumberStyles.None, CultureInfo.InvariantCulture, out int index), "Bad index");
                        return index;
                    }
                    Face(points, faces, Index(row[1]), Index(row[2]), Index(row[3]));
                }
                else throw new FormatException("Unknown geometry");
            }
            Check(line < lines.Length-1 && faces.Count > 0, "Missing end or empty mesh");
            int offset = append ? part.Points.Length/3 : 0;
            Check(points.Count/3 + offset <= 4096 && faces.Count + (append ? part.Faces.Length : 0) <= 24576, "Mesh budget exceeded");
            part.Points = append ? part.Points.Concat(points).ToArray() : points.ToArray();
            part.Faces = append ? part.Faces.Concat(faces.Select(i => i+offset)).ToArray() : faces.ToArray();
        }
    }
}
