using System;
using System.Collections.Generic;

namespace WorldCreation
{
    // A generic sampled surface. Only the first pull evaluates two rows. Later
    // pulls evaluate one row and connect it to the last row by global indices.
    public sealed class SurfaceSource : IMeshSource
    {
        public delegate (double x, double y, double z) Sample(double u, double v);
        readonly Sample sample;
        readonly int rows, columns;
        readonly bool wrap;
        readonly string id, color;
        readonly float[] pose;

        public SurfaceSource(string id, string color, float[] pose, int rows, int columns, bool wrap, Sample sample)
        {
            if (columns < 3 || columns > 128 || rows < 1 || rows > MeshAssembly.MaxChunks ||
                (rows+1)*columns > 4096) throw new ArgumentOutOfRangeException();
            this.id = id;
            this.color = color;
            this.pose = pose;
            this.rows = rows;
            this.columns = columns;
            this.wrap = wrap;
            this.sample = sample;
        }

        public IEnumerator<MeshChunk> Open(SceneRequest request)
        {
            int spans = wrap ? columns : columns-1;
            for (int row=0; row<rows; row++)
            {
                var vertices = new float[columns * (row == 0 ? 6 : 3)];
                int index = 0;
                for (int r = row == 0 ? 0 : row+1; r <= row+1; r++)
                    for (int col=0; col<columns; col++)
                    {
                        var p = sample((double)col/spans, (double)r/rows);
                        vertices[index++] = (float)p.x;
                        vertices[index++] = (float)p.y;
                        vertices[index++] = (float)p.z;
                    }
                var faces = new int[spans*6];
                for (int j=0; j<spans; j++)
                {
                    int a = row*columns+j, b = row*columns+(j+1)%columns;
                    int k = j*6;
                    faces[k] = a; faces[k+1] = b; faces[k+2] = a+columns;
                    faces[k+3] = b; faces[k+4] = b+columns; faces[k+5] = a+columns;
                }
                yield return new MeshChunk {
                    requestId=request.requestId, revision=request.revision, sequence=row, id=id,
                    color=row == 0 ? color : null, pose=row == 0 ? pose : null,
                    points=vertices, faces=faces, final=row == rows-1
                };
            }
        }
    }

    // Offline demonstrations only. No matching against prompts.
    public static class StreamDemos
    {
        public static IMeshSource Create(bool wrapped, int serial)
        {
            var pose = new[] {wrapped ? -.32f : .32f, 0, 1.25f, 0, 0, 0, 1, 1, 1};
            if (wrapped)
                return new SurfaceSource("coil_"+serial, "FF9947", pose, 80, 12, true, (u,v) =>
                {
                    double a = 2*Math.PI*u, b = 5*Math.PI*v;
                    double radius = .165+.042*Math.Cos(a);
                    return (radius*Math.Cos(b), .52*(v-.5)+.042*Math.Sin(a), radius*Math.Sin(b));
                });
            return new SurfaceSource("sheet_"+serial, "48CFCD", pose, 48, 25, false, (u,v) =>
            {
                double x = (u-.5)*.54, y = (v-.5)*.44;
                double ripple = .055*Math.Sin(14*u+6*v)*Math.Cos(7*v) + .08*Math.Cos(5*u);
                return (-x, y+.04*Math.Sin(8*u+4*v), ripple);
            });
        }
    }
}
