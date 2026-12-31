using System;

namespace WorldCreation
{
    public enum Command { Invalid, Cube, Sphere, Tree, Delete, DeleteLast, Mountains, Ocean, ResetScenery }

    public static class WorldCommands
    {
        public static Command Parse(string transcript)
        {
            if (string.IsNullOrWhiteSpace(transcript) || transcript.Length > 100)
                return Command.Invalid;

            string[] words = transcript.Trim().TrimEnd('.', '!', '?').ToLowerInvariant()
                .Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return Command.Invalid;
            switch (string.Join(" ", words))
            {
                case "mountains":
                case "show mountains": return Command.Mountains;
                case "ocean":
                case "show ocean": return Command.Ocean;
                case "reset scenery": return Command.ResetScenery;
            }
            if (words[0] == "delete")
            {
                if (words.Length == 1) return Command.Delete;
                return words.Length == 2 && words[1] == "last" ? Command.DeleteLast : Command.Invalid;
            }

            int i = 0;
            if (words[0] == "create" || words[0] == "make" || words[0] == "spawn")
            {
                i++;
                if (i < words.Length && words[i] == "a") i++;
            }
            if (i != words.Length - 1) return Command.Invalid;
            return words[i] switch
            {
                "cube" => Command.Cube,
                "sphere" => Command.Sphere,
                "tree" => Command.Tree,
                _ => Command.Invalid
            };
        }
    }
}
