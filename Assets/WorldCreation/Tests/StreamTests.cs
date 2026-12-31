using System;
using NUnit.Framework;

namespace WorldCreation.Tests
{
    public class StreamTests
    {
        static MeshChunk First() => new MeshChunk {
            requestId = "tx", id = "item", color = "EEDA46", pose = new float[]{0,0,1,0,0,0,1,1,1},
            points = new float[]{0,0,0, 0,1,0, 1,0,0}, faces = new[]{0,1,2}
        };

        static MeshChunk Next() => new MeshChunk {
            requestId = "tx", id = "item", sequence = 1, final = true,
            points = new float[]{1,1,0}, faces = new[]{2,1,3}
        };

        [Test]
        public void SamplesOnlyRowsRequested()
        {
            int calls = 0;
            var source = new SurfaceSource("patch","42C0EE",First().pose,5,4,false,
                (u,v) => { calls++; return (u,v,.2*u*v); });
            using var chunks = source.Open(new SceneRequest { requestId="tx" });
            Assert.AreEqual(0,calls);
            var stream = new MeshAssembly(new WorldPlan(),"tx");
            Assert.IsTrue(chunks.MoveNext());
            var prefix = stream.Accept(chunks.Current);
            Assert.AreEqual(8,calls);
            Assert.IsTrue(chunks.MoveNext());
            Assert.AreEqual(12,calls);
            var patch = stream.Accept(chunks.Current);
            Assert.AreEqual(12,patch.Points.Length/3);
            Assert.AreEqual(8,prefix.Points.Length/3);
            Assert.AreEqual(4,patch.Faces[18]);
            stream.Cancel();
            Assert.Throws<FormatException>(() => stream.Accept(chunks.Current));
            Assert.AreEqual(12,calls);
        }

        [Test]
        public void BuildsTwoSurfacesWithSharedIndices()
        {
            foreach (bool wrapped in new[]{true,false})
            {
                var model = new MeshAssembly(new WorldPlan(),"tx");
                using var gen = StreamDemos.Create(wrapped,5).Open(new SceneRequest {requestId="tx"});
                WorldPlan.Part part = null;
                while (gen.MoveNext())
                {
                    var old = part;
                    part = model.Accept(gen.Current);
                    if (old != null)
                    {
                        Assert.Less(old.Points.Length, part.Points.Length);
                        Assert.Less(part.Faces[old.Faces.Length], old.Points.Length/3);
                    }
                }
                Assert.IsTrue(model.Complete);
                Assert.AreEqual(wrapped ? 80 : 48, model.Sequence);
                Assert.AreEqual(wrapped ? 972 : 1225, part.Points.Length/3);
                Assert.AreEqual(wrapped ? 1920 : 2304, part.Faces.Length/3);
                Assert.Throws<FormatException>(() => model.Accept(Next()));
            }
        }

        [Test]
        public void InvalidContinuationAbortsWithoutPublishing()
        {
            foreach (var corrupt in new Action<MeshChunk>[] {
                c => c.sequence=0, c => c.sequence=2, c => c.requestId="late", c => c.revision=1,
                c => c.id="other", c => c.color="FFFFFF", c => c.points[0]=float.NaN,
                c => c.points[0]=float.PositiveInfinity, c => c.points[0]=3,
                c => c.faces[0]=4, c => c.faces[0]=-1, c => c.faces[0]=1,
                c => c.faces=new[]{1,2,3}, c => c.faces=new[]{2,1,0},
                c => c.points=new float[3*257], c => c.faces=new int[3*513],
                c => c.points=new float[1], c => c.faces=Array.Empty<int>(),
                c => c.points=new float[]{1,1,0, 0,0,1},
                c => {c.points=new float[]{1,1,0, 0,0,1}; c.faces=new[]{0,3,4};}
            })
            {
                var state = new WorldPlan();
                var stream = new MeshAssembly(state,"tx");
                stream.Accept(First());
                var bad = Next();
                corrupt(bad);
                Assert.Throws<FormatException>(() => stream.Accept(bad));
                Assert.AreEqual(1,stream.Sequence);
                Assert.IsTrue(stream.Cancelled);
                Assert.Throws<FormatException>(() => stream.Accept(Next()));
                Assert.AreEqual(0,state.Parts.Count);
                Assert.AreEqual(0,state.Revision);
            }
        }

        [Test]
        public void IndependentCopiesAndSceneGuards()
        {
            var state = new WorldPlan();
            var stream = new MeshAssembly(state,"tx");
            var first = First();
            var prefix = stream.Accept(first);
            first.points[0]=50;
            prefix.Faces[0]=99;
            var result = stream.Accept(Next());
            Assert.AreEqual(0,result.Points[0]);
            Assert.AreEqual(0,result.Faces[0]);
            var stale = new MeshAssembly(state,"tx");
            stale.Accept(First());
            state.Revision++;
            Assert.Throws<FormatException>(() => stale.Accept(Next()));
            state.Revision=0;
            state.Parts.Add("other",new WorldPlan.Part {Points=new float[12000*3], Faces=Array.Empty<int>()});
            Assert.Throws<FormatException>(() => new MeshAssembly(state,"tx").Accept(First()));
            state.Parts.Clear();
            state.Parts.Add("item",result);
            Assert.Throws<FormatException>(() => new MeshAssembly(state,"tx").Accept(First()));
        }

        [Test]
        public void CumulativeLimitsStopBeforePublication()
        {
            var request = new SceneRequest { requestId="tx" };
            var stream = new MeshAssembly(new WorldPlan(),"tx");
            using var generator = new SurfaceSource("grid","AACCFF", First().pose,
                128, 3, false, (u,v) => (u,v,0)).Open(request);
            for (int i=0; i<127; i++)
            {
                Assert.IsTrue(generator.MoveNext());
                stream.Accept(generator.Current);
            }
            Assert.IsTrue(generator.MoveNext());
            generator.Current.final = false;
            Assert.Throws<FormatException>(() => stream.Accept(generator.Current));
            Assert.IsTrue(stream.Cancelled);

            var scene = new WorldPlan();
            scene.Parts.Add("old",new WorldPlan.Part { Points=Array.Empty<float>(), Faces=new int[15999*3] });
            var limited = new MeshAssembly(scene,"tx");
            limited.Accept(First());
            Assert.Throws<FormatException>(() => limited.Accept(Next()));
            Assert.AreEqual(1,scene.Parts.Count);
            var malformed = First();
            malformed.pose[3] = float.NaN;
            Assert.Throws<FormatException>(() => new MeshAssembly(new WorldPlan(),"tx").Accept(malformed));
        }

        [Test]
        public void LinkDeviceNamesFailClosed()
        {
            const string mic="Headset Microphone (Oculus Virtual Audio Device)";
            Assert.AreEqual(mic, LinkInput.Candidate(new[]{"Microphone Array",mic}));
            Assert.IsNull(LinkInput.Candidate(new[]{"Built-in microphone","Quest speakers"}));
            Assert.IsNull(LinkInput.Candidate(new[]{mic,"Headset Microphone (Quest)"}));
            Assert.IsNull(LinkInput.Candidate(null));
        }
    }
}
