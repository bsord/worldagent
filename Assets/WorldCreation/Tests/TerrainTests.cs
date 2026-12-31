using System;
using System.Collections.Generic;
using NUnit.Framework;

namespace WorldCreation.Tests
{
    public class TerrainTests
    {
        static SceneRequest Request() => new SceneRequest { requestId="terrain", revision=3 };
        static MeshAssembly Stream() => new MeshAssembly(new WorldPlan {Revision=3}, "terrain");

        [Test]
        public void SamplesOnlyRequestedSectionsAndStopsOnCancel()
        {
            int calls = 0;
            var terrain = new TerrainSource("bank", "9ABA77", new float[]{0,0,1,0,0,0,1,1,1},
                10,4,1,.5,-.4,(x,z) => { calls++; return .1*x+.2*z; });
            var stream = Stream();
            using (var source = terrain.Open(Request()))
            {
                Assert.AreEqual(0,calls);
                Assert.IsTrue(source.MoveNext());
                Assert.AreEqual(10,calls);
                var first = stream.Accept(source.Current);
                Assert.AreEqual(20,first.Points.Length/3);
                Assert.AreEqual(-.1f,first.Points[1],.0001f);
                Assert.IsTrue(source.MoveNext());
                Assert.AreEqual(15,calls);
                var second = stream.Accept(source.Current);
                Assert.AreEqual(30,second.Points.Length/3);
                // The alternating diagonal can start at either end of a previous edge.
                Assert.That(second.Faces[first.Faces.Length], Is.InRange(10,19));
                stream.Cancel();
                Assert.Throws<FormatException>(() => stream.Accept(source.Current));
            }
            Assert.AreEqual(15,calls);
            Assert.IsFalse(stream.Complete);
        }

        [Test]
        public void MountainGrowsIntoClosedUpwardFacingTerrain()
        {
            var request = Request();
            var stream = Stream();
            using var source = TerrainDemo.Create(7).Open(request);
            WorldPlan.Part part = null;
            int summitAt = 0;
            float highest = float.MinValue;
            while (source.MoveNext())
            {
                var c = source.Current;
                Assert.AreEqual("ridge_7",c.id);
                Assert.AreEqual(3,c.revision);
                Assert.AreEqual(stream.Sequence,c.sequence);
                Assert.AreEqual(c.sequence == 0 ? 36 : 18,c.points.Length/3);
                Assert.AreEqual(c.sequence == 25,c.final);
                part = stream.Accept(c);
                Assert.AreEqual(18*(stream.Sequence+1), part.Points.Length/3);
                for (int i=0;i<c.points.Length;i+=3)
                {
                    Assert.Greater(part.Pose[2]+c.points[i+2],1.8f);
                    if (c.points[i+1] > highest)
                    {
                        highest = c.points[i+1];
                        summitAt = stream.Sequence;
                    }
                }
                Assert.AreEqual(-1.4f + 2.8f*stream.Sequence/26,part.Points[part.Points.Length-3],.0001f);
            }
            Assert.IsTrue(stream.Complete);
            Assert.AreEqual(26,stream.Sequence);
            Assert.AreEqual(486,part.Points.Length/3);
            Assert.AreEqual(968,part.Faces.Length/3);
            Assert.Greater(highest,.8f);
            Assert.That(summitAt,Is.InRange(14,18));
            var edges = new HashSet<(int,int)>();
            for (int i=0;i<part.Faces.Length;i+=3)
            {
                int a=part.Faces[i], b=part.Faces[i+1], c=part.Faces[i+2];
                edges.Add((a,b)); edges.Add((b,c)); edges.Add((c,a));
                if ((a%2)==(b%2) && (b%2)==(c%2))
                {
                    var p = part.Points;
                    float ny = (p[b*3+2]-p[a*3+2])*(p[c*3]-p[a*3]) -
                               (p[b*3]-p[a*3])*(p[c*3+2]-p[a*3+2]);
                    Assert.Greater(a%2 == 0 ? ny : -ny,0);
                }
            }
            foreach (var edge in edges) Assert.IsTrue(edges.Contains((edge.Item2,edge.Item1)));
        }

        [Test]
        public void RejectsBadGridsAndInvalidLateHeights()
        {
            var pose = new float[]{0,0,1,0,0,0,1,1,1};
            TerrainSource Make(int strips,int steps) => new TerrainSource("test","AABBCC",pose,
                strips,steps,1,1,-.3,(x,z) => x>0 ? double.NaN : .05);
            Assert.Throws<ArgumentOutOfRangeException>(()=>Make(129,2));
            Assert.Throws<ArgumentOutOfRangeException>(()=>Make(1,64));
            Assert.Throws<ArgumentOutOfRangeException>(()=>Make(100,30));
            using var source = Make(2,5).Open(Request());
            var stream = Stream();
            Assert.IsTrue(source.MoveNext());
            stream.Accept(source.Current);
            Assert.Throws<FormatException>(()=>source.MoveNext());
            Assert.IsFalse(stream.Complete);
        }
    }
}
