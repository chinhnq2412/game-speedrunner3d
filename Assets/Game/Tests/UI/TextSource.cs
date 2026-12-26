using System.Collections.Generic;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.RegularExpressions;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// Reads Data/Text/text.json without the engine, so the text rules can run outside the Editor. The engine test of GameUi
    /// checks that JsonUtility reads the same entries.
    /// </summary>
    internal static class TextSource
    {
        private const string Value = "\"((?:[^\"\\\\]|\\\\.)*)\"";

        private static readonly Regex Entry = new Regex(
            "\\{\\s*\"id\"\\s*:\\s*" + Value + "\\s*,\\s*\"en\"\\s*:\\s*" + Value + "\\s*,\\s*\"vi\"\\s*:\\s*" + Value + "\\s*\\}");

        /// <summary>The whole file.</summary>
        public static string Json()
        {
            return File.ReadAllText(FilePath());
        }

        /// <summary>All entries in the order of the file.</summary>
        public static List<TextEntry> Entries()
        {
            var entries = new List<TextEntry>();
            foreach (Match match in Entry.Matches(Json()))
            {
                entries.Add(new TextEntry
                {
                    id = Unescape(match.Groups[1].Value),
                    en = Unescape(match.Groups[2].Value),
                    vi = Unescape(match.Groups[3].Value)
                });
            }

            return entries;
        }

        /// <summary>The table in one language.</summary>
        public static TextTable Table(string language)
        {
            return new TextTable(Entries()) { Language = language };
        }

        private static string Unescape(string value)
        {
            return value.Replace("\\\"", "\"").Replace("\\n", "\n").Replace("\\\\", "\\");
        }

        private static string FilePath([CallerFilePath] string here = "")
        {
            string beside = Path.Combine(Path.GetDirectoryName(here) ?? string.Empty, "..", "..", "Data", "Text", "text.json");
            return File.Exists(beside) ? beside : Path.Combine("Assets", "Game", "Data", "Text", "text.json");
        }
    }
}
