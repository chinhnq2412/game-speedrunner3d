using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T11: the texts are complete in both languages and never pretend that a co-player is a person.</summary>
    public sealed class TextRulesTests
    {
        /// <summary>Words that suggest real people (AI_CO_PLAYERS.md section 2).</summary>
        private static readonly string[] ForbiddenEnglish =
        {
            "player", "players", "online", "live", "lobby", "match", "matchmaking", "rank", "ranked", "versus", "vs", "friend",
            "friends", "user", "users", "multiplayer", "leaderboard"
        };

        private static readonly string[] ForbiddenVietnamese =
        {
            "người chơi", "trực tuyến", "online", "phòng chờ", "ghép trận", "xếp hạng", "đối đầu", "bạn bè", "kết bạn", "người dùng",
            "nhiều người chơi"
        };

        private List<TextEntry> _entries;

        /// <summary>Reads the file.</summary>
        [SetUp]
        public void ReadFile()
        {
            _entries = TextSource.Entries();
        }

        /// <summary>The plain reader of these tests finds every entry, so nothing escapes the rules below.</summary>
        [Test]
        public void ReaderFindsEveryEntry()
        {
            Assert.That(_entries.Count, Is.GreaterThan(80));
            Assert.That(_entries.Count, Is.EqualTo(Regex.Matches(TextSource.Json(), "\"id\"").Count));
        }

        /// <summary>Every id that the interface asks for exists, and every text in the file is asked for.</summary>
        [Test]
        public void FileAndCodeKnowTheSameIds()
        {
            List<string> used = UsedIds();
            List<string> known = _entries.Select(entry => entry.id).ToList();
            Assert.That(known, Is.Unique);
            Assert.That(used.Except(known), Is.Empty, "ids without a text");
            Assert.That(known.Except(used), Is.Empty, "texts that nothing uses");
        }

        /// <summary>No text is empty, has loose spaces or decomposed letters.</summary>
        [Test]
        public void BothLanguagesAreComplete()
        {
            foreach (TextEntry entry in _entries)
            {
                foreach (string text in new[] { entry.en, entry.vi })
                {
                    Assert.That(text, Is.Not.Empty, entry.id);
                    Assert.That(text, Is.EqualTo(text.Trim()), entry.id);
                    Assert.That(text.IsNormalized(NormalizationForm.FormC), Is.True, entry.id);
                }
            }
        }

        /// <summary>Both languages take the same values.</summary>
        [Test]
        public void PlaceholdersAreTheSameInBothLanguages()
        {
            foreach (TextEntry entry in _entries)
            {
                Assert.That(Placeholders(entry.vi), Is.EqualTo(Placeholders(entry.en)), entry.id);
            }
        }

        /// <summary>No text uses a word that suggests real people.</summary>
        [Test]
        public void NoForbiddenWord()
        {
            foreach (TextEntry entry in _entries)
            {
                AssertClean(entry.id, entry.en, ForbiddenEnglish);
                AssertClean(entry.id, entry.vi, ForbiddenVietnamese);
            }
        }

        /// <summary>No text that the player can read says "AI" (owner, 2026-12-24). Only the tags that never show still do.</summary>
        [Test]
        public void NoTextSaysAi()
        {
            foreach (TextEntry entry in _entries.Where(item => item.id != TextIds.AiChip && item.id != TextIds.AiLine))
            {
                Assert.That(entry.en, Does.Not.Match("\\bAI\\b"), entry.id);
                Assert.That(entry.vi, Does.Not.Match("\\bAI\\b"), entry.id);
            }
        }

        /// <summary>The panel after a knock-out names no price: no number, no Medals, no placeholder.</summary>
        [Test]
        public void FailPanelNamesNoPrice()
        {
            var ids = new List<string> { TextIds.KeepSparks, TextIds.TryAgain, TextIds.TrainMore };
            ids.AddRange(TextIds.FailTitle);
            ids.AddRange(TextIds.FailTip);
            ids.AddRange(TextIds.FallTip);
            foreach (string id in ids)
            {
                TextEntry entry = _entries.Single(item => item.id == id);
                foreach (string text in new[] { entry.en, entry.vi })
                {
                    Assert.That(text, Does.Not.Match("[0-9{]|(?i)medal|(?i)huy chương"), id);
                }
            }
        }

        /// <summary>A proper name is the same in both languages.</summary>
        [Test]
        public void CrewNamesStayTheSame()
        {
            foreach (string id in TextIds.CrewName)
            {
                TextEntry entry = _entries.Single(item => item.id == id);
                Assert.That(entry.vi, Is.EqualTo(entry.en));
            }
        }

        /// <summary>A change of the language reaches the texts and is reported once.</summary>
        [Test]
        public void LanguageSwitchChangesTexts()
        {
            TextTable table = TextSource.Table("en");
            int changes = 0;
            table.Changed += () => changes++;
            string english = table.Get(TextIds.Resume);
            table.Language = "vi";
            table.Language = "vi";
            Assert.That(changes, Is.EqualTo(1));
            Assert.That(table.Get(TextIds.Resume), Is.Not.EqualTo(english));
        }

        /// <summary>A missing id shows itself instead of an empty label.</summary>
        [Test]
        public void MissingIdIsVisible()
        {
            Assert.That(TextSource.Table("en").Get("no.such.id"), Does.Contain("no.such.id"));
        }

        /// <summary>Whole numbers have the groups of the language.</summary>
        [TestCase(0L, "0", "0")]
        [TestCase(999L, "999", "999")]
        [TestCase(1234L, "1,234", "1.234")]
        [TestCase(-1234567L, "-1,234,567", "-1.234.567")]
        public void WholeNumbers(long value, string english, string vietnamese)
        {
            Assert.That(NumberText.Whole(value, false), Is.EqualTo(english));
            Assert.That(NumberText.Whole(value, true), Is.EqualTo(vietnamese));
        }

        /// <summary>Large amounts are short and never promise more than there is.</summary>
        [TestCase(0.0, "0", "0")]
        [TestCase(9999.0, "9,999", "9.999")]
        [TestCase(10000.0, "10K", "10K")]
        [TestCase(12500.0, "12.5K", "12,5K")]
        [TestCase(12599.0, "12.5K", "12,5K")]
        [TestCase(20000.0, "20K", "20K")]
        public void CompactAmounts(double value, string english, string vietnamese)
        {
            Assert.That(NumberText.Compact(value, false), Is.EqualTo(english));
            Assert.That(NumberText.Compact(value, true), Is.EqualTo(vietnamese));
        }

        /// <summary>A time has minutes and seconds in both languages, never an hour, and what is left of a second does not count.</summary>
        [TestCase(0.0, "0:00")]
        [TestCase(7.9, "0:07")]
        [TestCase(59.99, "0:59")]
        [TestCase(725.0, "12:05")]
        [TestCase(12067.0, "201:07")]
        [TestCase(-3.0, "0:00")]
        public void Clocks(double seconds, string text)
        {
            Assert.That(NumberText.Clock(seconds), Is.EqualTo(text));
        }

        /// <summary>The number of a step has one decimal below 10 and none from 10 on. GDD.md section 8.</summary>
        [TestCase(1.0, "+1.0", "+1,0")]
        [TestCase(1.43, "+1.4", "+1,4")]
        [TestCase(2.2, "+2.2", "+2,2")]
        [TestCase(9.94, "+9.9", "+9,9")]
        [TestCase(9.96, "+10", "+10")]
        [TestCase(9.97, "+10", "+10")]
        [TestCase(13.05, "+13", "+13")]
        [TestCase(37.6, "+38", "+38")]
        [TestCase(189.0, "+189", "+189")]
        public void StepNumbers(double value, string english, string vietnamese)
        {
            Assert.That(NumberText.Plus(value, false), Is.EqualTo(english));
            Assert.That(NumberText.Plus(value, true), Is.EqualTo(vietnamese));
        }

        private static void AssertClean(string id, string text, string[] words)
        {
            foreach (string word in words)
            {
                Assert.That(Regex.IsMatch(text, "(?<!\\w)" + Regex.Escape(word) + "(?!\\w)", RegexOptions.IgnoreCase), Is.False,
                    id + " uses \"" + word + "\"");
            }
        }

        private static string Placeholders(string text)
        {
            return string.Join(" ", Regex.Matches(text, "\\{[0-9]+\\}").Cast<Match>().Select(match => match.Value).OrderBy(value => value));
        }

        private static List<string> UsedIds()
        {
            var ids = new List<string>();
            foreach (FieldInfo field in typeof(TextIds).GetFields(BindingFlags.Public | BindingFlags.Static))
            {
                object value = field.GetValue(null);
                if (value is string single)
                {
                    ids.Add(single);
                }
                else if (value is string[] several)
                {
                    ids.AddRange(several);
                }
            }

            return ids;
        }
    }
}
