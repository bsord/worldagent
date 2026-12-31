using System;
using System.Collections.Generic;

namespace WorldCreation
{
    // A solid height field extruded down to a common floor. Heights are sampled
    // in local metres. Each pull adds one strip along X and reuses its left rim.
    public sealed class TerrainSource : IMeshSource
    {
        readonly string id, color, surface;
        readonly float[] pose;
        readonly int strips, steps;
        readonly double width, depth, floor;
        readonly Func<double,double,double> sample;

        public TerrainSource(string id, string color, float[] pose, int strips, int steps,
            double width, double depth, double floor, Func<double,double,double> sample, string surface="plain")
        {
            // Two rows in the first chunk, two vertices per depth sample (top and bottom).
            if (strips < 1 || strips > MeshAssembly.MaxChunks || steps < 1 ||
                steps > MeshAssembly.MaxVertices/4-1 ||
                (strips+1)*2*(steps+1) > 4096 || strips*4*(steps+1)+4*steps > 8192)
                throw new ArgumentOutOfRangeException(nameof(strips), "Terrain exceeds stream limits");
            if (!(width > 0 && width <= 4 && depth > 0 && depth <= 4 && Math.Abs(floor) <= 2))
                throw new ArgumentOutOfRangeException(nameof(width));
            if (pose == null || pose.Length != 9) throw new ArgumentException("Expected nine pose values");
            this.id = id;
            this.color = color;
            this.surface = SurfacePalette.Validate(surface);
            this.pose = (float[])pose.Clone();
            this.strips = strips;
            this.steps = steps;
            this.width = width;
            this.depth = depth;
            this.floor = floor;
            this.sample = sample ?? throw new ArgumentNullException(nameof(sample));
        }

        public IEnumerator<MeshChunk> Open(SceneRequest request)
        {
            int rim = 2*(steps+1);
            for (int strip=0; strip<strips; strip++)
            {
                var points = new float[(strip == 0 ? 2 : 1)*rim*3];
                int index = 0;
                for (int i=strip == 0 ? 0 : strip+1; i<=strip+1; i++)
                {
                    double x = width*((double)i/strips-.5);
                    for (int j=0; j<=steps; j++)
                    {
                        double z = depth*((double)j/steps-.5);
                        double y = sample(x,z);
                        if (!(y > floor+.0001 && y <= 2)) throw new FormatException("Invalid terrain height");
                        points[index++] = (float)x;
                        points[index++] = (float)y;
                        points[index++] = (float)z;
                        points[index++] = (float)x;
                        points[index++] = (float)floor;
                        points[index++] = (float)z;
                    }
                }

                var faces = new List<int>();
                // a,b,c,d go around the perimeter. Alternate diagonals on the slopes.
                void Quad(int a, int b, int c, int d)
                {
                    faces.Add(a); faces.Add(b); faces.Add(c);
                    faces.Add(a); faces.Add(c); faces.Add(d);
                }
                int left = strip*rim, right = left+rim;
                for (int j=0; j<steps; j++)
                {
                    int a = left+2*j, b = right+2*j;
                    if ((strip+j)%2 == 0) Quad(a,a+2,b+2,b);
                    else Quad(a+2,b+2,b,a);
                    Quad(a+1,b+1,b+3,a+3);
                    if (strip == 0) Quad(a,a+1,a+3,a+2);
                    if (strip == strips-1) Quad(b,b+2,b+3,b+1);
                }
                Quad(left+1,left,right,right+1);
                Quad(right-2,right-1,right+rim-1,right+rim-2);
                yield return new MeshChunk {
                    requestId=request.requestId, revision=request.revision, id=id, sequence=strip,
                    surface=strip == 0 ? surface : null,
                    pose=strip == 0 ? (float[])pose.Clone() : null, color=strip == 0 ? color : null,
                    points=points, faces=faces.ToArray(), final=strip == strips-1
                };
            }
        }
    }

    // Local example only. No transcript or provider dispatch depends on this profile.
    public static class TerrainDemo
    {
        public static TerrainSource Create(int serial) => new TerrainSource(
            "ridge_"+serial, "DDE8FF", new float[]{0,0,2.46f, 0,0,0, 1,1,1},
            26, 8, 2.80, 1.24, -.52, Elevation, "stone");

        static double Elevation(double x, double z)
        {
            // Broken crest with a smaller shoulder, angled spurs and a taller off-center summit.
            double Peak(double cx, double cz, double height, double slope, double lean)
            {
                double dx = x-cx + lean*(z-cz);
                return height - slope*Math.Sqrt(dx*dx + 2.3*(z-cz)*(z-cz));
            }
            double ridge = Math.Max(Peak(.215,0,.94,1.48,.37), Peak(-.65,.155,.57,1.26,-.42));
            ridge = Math.Max(ridge, Peak(.754,-.155,.45,1.36,-.48));
            ridge = Math.Max(ridge, Peak(-.22,-.155,.36,1.18,.48));
            double rock = .069*Math.Sin(27*x+6*z)*Math.Cos(9*z-3*x) + .045*Math.Sin(12*x-15*z);
            double edge = Math.Min(1, Math.Min((1.4-Math.Abs(x))/.27,(.62-Math.Abs(z))/.24));
            return -.39 + Math.Max(0,edge)*Math.Max(.025, ridge+.39+rock);
        }
    }
}
