using NUnit.Framework;

namespace WorldCreation.Tests
{
    public class CommandTests
    {
        [Test]
        public void AcceptsOnlySupportedPhrases()
        {
            Assert.AreEqual(Command.Cube, WorldCommands.Parse("  CREATE   a Cube! "));
            Assert.AreEqual(Command.Sphere, WorldCommands.Parse("Spawn sphere."));
            Assert.AreEqual(Command.Tree, WorldCommands.Parse("make a tree"));
            Assert.AreEqual(Command.Delete, WorldCommands.Parse("delete"));
            Assert.AreEqual(Command.DeleteLast, WorldCommands.Parse("delete last"));
            foreach (var name in new[] { "cube", "sphere", "tree" })
                Assert.AreEqual(name, WorldCommands.Parse(name).ToString().ToLowerInvariant());
        }

        [Test]
        public void SceneryCommandsAreBounded()
        {
            Assert.AreEqual(Command.Mountains, WorldCommands.Parse(" SHOW  Mountains!"));
            Assert.AreEqual(Command.Ocean, WorldCommands.Parse("ocean"));
            Assert.AreEqual(Command.ResetScenery, WorldCommands.Parse("Reset scenery."));
            foreach (var input in new[] { "show", "show ocean and mountains", "reset", "show furniture", "delete ocean", "create mountains" })
                Assert.AreEqual(Command.Invalid, WorldCommands.Parse(input));
        }

        [Test]
        public void VoiceFinalsMapToCommandsInOrderAndStayInTheirSession()
        {
            var session = new VoiceInbox();
            session.ReceiveFinal("delete");
            session.ReceiveFinal("show");
            session.ReceiveFinal(null);
            session.ReceiveFinal("make a tree and delete");
            Assert.IsFalse(session.TryRead(out _));
            foreach (string phrase in VoiceInbox.Keywords) session.ReceiveFinal(phrase.ToUpperInvariant());
            foreach (var expected in new[] { Command.Cube, Command.Sphere, Command.Tree,
                Command.Mountains, Command.Ocean, Command.ResetScenery })
            {
                Assert.IsTrue(session.TryRead(out var final));
                Assert.AreEqual(expected, WorldCommands.Parse(final));
            }
            Assert.IsFalse(session.TryRead(out _));
            var next = new VoiceInbox();
            session.ReceiveFinal("show ocean");
            Assert.IsFalse(next.TryRead(out _));
        }

        [Test]
        public void RejectsIncompleteAmbiguousAndUnsupportedRequests()
        {
            foreach (var input in new[] { null, "", " ", "...", "create", "make a", "car", "treehouse",
                "cube sphere", "do not delete", "delete all", "delete last tree", "red cube",
                "make a tree and delete", new string(' ', 101) + "cube" })
                Assert.AreEqual(Command.Invalid, WorldCommands.Parse(input), input);
        }
    }
}
