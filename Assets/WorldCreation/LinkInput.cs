using System;

namespace WorldCreation
{
    // Names are a guard against accidentally selecting the desktop default.
    // They cannot verify the physical audio route. Require user confirmation too.
    public static class LinkInput
    {
        public static string Candidate(string[] devices)
        {
            string match = null;
            foreach (var name in devices ?? Array.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(name)) continue;
                string lower = name.ToLowerInvariant();
                if (!(lower.Contains("oculus") || lower.Contains("quest")) ||
                    !(lower.Contains("microphone") || lower.Contains("headset mic")) ||
                    lower.Contains("speaker") || lower.Contains("loopback")) continue;
                if (match != null) return null;
                match = name;
            }
            return match;
        }
    }
}
