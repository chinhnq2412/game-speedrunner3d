using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>What the credits say and where their lines stand, rolling and page by page. Needs no engine.</summary>
    public sealed class CreditsTests
    {
        /// <summary>The title comes first, then the makers if there are any, then the font with its licence.</summary>
        [Test]
        public void TheLinesHaveTheirOrder()
        {
            string[] around = { TextIds.TitleFirst, TextIds.TitleSecond, TextIds.CreditsFont, TextIds.CreditsLicence, TextIds.CreditsThanks };
            Assert.That(CreditLines.All(new string[0]).Select(line => line.Id), Is.EqualTo(around), "no heading without a name");

            List<CreditLine> named = CreditLines.All(new[] { "one", "two" });
            Assert.That(named.Select(line => line.Id ?? line.Name), Is.EqualTo(new[]
            {
                TextIds.TitleFirst, TextIds.TitleSecond, TextIds.FinishCredits, "one", "two", TextIds.CreditsFont, TextIds.CreditsLicence,
                TextIds.CreditsThanks
            }));
        }

        /// <summary>Every line that the game shows now has a text or a name, in a size that can be read.</summary>
        [Test]
        public void EveryLineSaysSomething()
        {
            foreach (string language in TextTable.Languages)
            {
                TextTable table = TextSource.Table(language);
                foreach (CreditLine line in CreditLines.All())
                {
                    string text = line.Name ?? table.Get(line.Id);
                    Assert.That(text, Is.Not.Empty.And.Not.EqualTo(line.Id), language);
                    Assert.That(line.Size, Is.GreaterThanOrEqualTo(UiTokens.Label), text);
                }
            }
        }

        /// <summary>A column that rolls has all lines below each other and is exactly as high as they are.</summary>
        [Test]
        public void ARollIsOneColumn()
        {
            var pages = new CreditPages();
            pages.Add(50f, 100f, 0f);
            pages.Add(20f, 40f, 0f);
            pages.Add(10f, 40f, 0f);
            Assert.That(pages.Count, Is.EqualTo(1));
            Assert.That(pages.Height, Is.EqualTo(210f), "without the room above the first line");
            Assert.That(new[] { pages.TopOf(0), pages.TopOf(1), pages.TopOf(2) }, Is.EqualTo(new[] { 0f, 120f, 170f }));
        }

        /// <summary>Pages take what has room, each in its middle, and no line gets lost or leaves its page.</summary>
        [Test]
        public void PagesHoldAllLines()
        {
            const float Room = 300f, Line = 80f, Before = 20f;
            var pages = new CreditPages();
            for (int i = 0; i < 7; i++)
            {
                pages.Add(Before, Line, Room);
            }

            Assert.That(pages.Count, Is.EqualTo(3));
            Assert.That(pages.Height, Is.EqualTo(Room));
            Assert.That(Enumerable.Range(0, 7).Select(pages.PageOf), Is.EqualTo(new[] { 0, 0, 0, 1, 1, 1, 2 }));
            Assert.That(pages.TopOf(0), Is.EqualTo(10f), "a full page: 280 of 300");
            Assert.That(pages.TopOf(6), Is.EqualTo(110f), "a single line stands in the middle");
            for (int i = 0; i < 7; i++)
            {
                Assert.That(pages.TopOf(i), Is.GreaterThanOrEqualTo(0f), "line " + i);
                Assert.That(pages.TopOf(i) + Line, Is.LessThanOrEqualTo(Room), "line " + i);
                if (i > 0 && pages.PageOf(i) == pages.PageOf(i - 1))
                {
                    Assert.That(pages.TopOf(i), Is.EqualTo(pages.TopOf(i - 1) + Line + Before), "line " + i);
                }
            }

            pages.Clear();
            pages.Add(Before, Line, Room);
            Assert.That(pages.Count, Is.EqualTo(1), "it can be filled again");
        }
    }
}
