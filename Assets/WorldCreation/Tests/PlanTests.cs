using System;
using System.IO;
using NUnit.Framework;

namespace WorldCreation.Tests
{
    public class PlanTests
    {
        const string Header = "mesh sail 54d0ef 0 0 1.2 0 0 0 1 1 1\n";
        const string Triangle = "v 0 0 0\nv .4 0 0\nv 0 .3 0\nf 0 1 2\nend";
        static WorldPlan Edit(WorldPlan state, string ops) =>
            state.Prepare($"world abc {state.Revision}\n{ops}\ncommit", "abc");

        [Test]
        public void RealBlenderExportsProduceDifferentTopology()
        {
            var a = Edit(new WorldPlan(), File.ReadAllText("Assets/WorldCreation/Resources/Sculpture.txt").Trim());
            Assert.AreEqual(416, a.Parts["fluted"].Faces.Length/3);
            var b = Edit(a, File.ReadAllText("Tools/WorldAgent/links.txt").Trim());
            Assert.AreEqual(3, b.Parts.Count);
            Assert.AreEqual(130, b.Parts["link_r"].Faces.Length/3);
            Assert.AreEqual("link_r", b.Focus);
            var c = Edit(b, "shift link_r 0 0 .3\nscale link_r 1.25\npaint link_l 1177AA\nfocus link_r");
            Assert.AreEqual(1.53f, c.Parts["link_r"].Pose[2], .0001f);
            Assert.AreEqual(1.25f, c.Parts["link_r"].Pose[7]);
            Assert.AreEqual(1f, b.Parts["link_r"].Pose[7]);
            Assert.AreSame(a.Parts["fluted"].Points,c.Parts["fluted"].Points);
            Assert.AreEqual("1177AA",c.Parts["link_l"].Color);
        }

        [Test]
        public void AddReplaceAppendAndRemoveAreGeneral()
        {
            var a = Edit(new WorldPlan(), Header + Triangle);
            var b = Edit(a, "append sail\nv 0 0 0\nv 0 .3 0\nv 0 .1 .1\nf 0 1 2\nend");
            Assert.AreEqual(3,b.Parts["sail"].Faces[3]);
            var c = Edit(b, "replace sail\nring 7 0 -.1 0 .2 .1 0\nring 7 .04 .2 0 .1 .18 35\nend");
            Assert.AreEqual(14,c.Parts["sail"].Faces.Length/3);
            var d = Edit(c, "pose sail -.1 .05 1 45 0 90 .9 .8 .7\nscale sail .5");
            Assert.AreEqual(.35f,d.Parts["sail"].Pose[8],.0001f);
            Assert.AreEqual("",Edit(d,"remove sail").Focus);
        }

        [Test]
        public void RejectsStaleMalformedAndExcessivePlansAtomically()
        {
            var a = Edit(new WorldPlan(),Header+Triangle);
            foreach (var invalid in new[] {
                Header+Triangle, "paint sail fff", "shift sail NaN 0 0", "scale sail -1",
                "shift sail 1 0 0\nremove floor", "shift sail 0 0 9", "scale sail 6",
                "append sail\nv 1 1 1\nf 0 1 2\nend", "replace sail\n"+Triangle.Replace("0 1 2","0 0 2"),
                "replace sail\nring 1000 0 0 0 1 1 1\nend","run script", "remove ../camera",
                string.Join("\n", System.Linq.Enumerable.Repeat("focus sail",33)) })
                Assert.Throws<FormatException>(() => Edit(a,invalid),invalid);
            Assert.Throws<FormatException>(() => a.Prepare("world abc 0\nremove sail\ncommit","abc"));
            Assert.Throws<FormatException>(() => a.Prepare("world other 1\nremove sail\ncommit","abc"));
            Assert.Throws<FormatException>(() => a.Prepare("world abc 1\nremove sail","abc"));
            Assert.Throws<FormatException>(() => a.Prepare(new string('x',262145),"abc"));
            Assert.AreEqual(0,a.Parts["sail"].Pose[0]);
            Assert.AreEqual(1,a.Revision);
        }

        [Test]
        public void PcmIsMonoAndDurationLimitedWithoutMic()
        {
            var bytes = VoiceWav.Encode(new float[] {1,-1,.5f,.5f},16000,2);
            Assert.AreEqual(48,bytes.Length);
            Assert.AreEqual(1,BitConverter.ToInt16(bytes,22));
            Assert.AreEqual(0,BitConverter.ToInt16(bytes,44));
            Assert.AreEqual(16383,BitConverter.ToInt16(bytes,46));
            Assert.Throws<FormatException>(() => VoiceWav.Encode(new float[96001],8000,1));
        }
    }
}
