using System;
using System.Collections.Concurrent;

namespace WorldCreation
{
    // Each listening session owns a fresh inbox. Late callbacks cannot reach a later session.
    public sealed class VoiceInbox
    {
        public static string[] Keywords => new[]
        {
            "create a cube", "create a sphere", "make a tree",
            "show mountains", "show ocean", "reset scenery"
        };

        readonly ConcurrentQueue<string> finals = new();
        readonly string[] phrases = Keywords;

        public void ReceiveFinal(string text)
        {
            foreach (var phrase in phrases)
            {
                if (!string.Equals(phrase, text, StringComparison.OrdinalIgnoreCase)) continue;
                finals.Enqueue(phrase);
                return;
            }
        }

        public bool TryRead(out string phrase) => finals.TryDequeue(out phrase);
    }
}
