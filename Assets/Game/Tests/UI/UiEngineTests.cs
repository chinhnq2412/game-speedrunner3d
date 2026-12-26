using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SpeedRunner.Tests.UI
{
    /// <summary>What only the real engine can answer: how JsonUtility reads the texts, and whether a frame allocates.</summary>
    public sealed class UiEngineTests
    {
        /// <summary>JsonUtility reads the same texts as the plain reader of the text rules.</summary>
        [Test]
        public void JsonUtilityReadsEveryText()
        {
            List<TextEntry> plain = TextSource.Entries();
            TextTable table = UiModule.ReadTexts(TextSource.Json());
            Assert.That(table.Count, Is.EqualTo(plain.Count));
            foreach (TextEntry entry in plain)
            {
                table.Language = "en";
                Assert.That(table.Get(entry.id), Is.EqualTo(entry.en), entry.id);
                table.Language = "vi";
                Assert.That(table.Get(entry.id), Is.EqualTo(entry.vi), entry.id);
            }
        }

        /// <summary>A frame in which nothing changed allocates nothing (IGameUi.Show).</summary>
        [Test]
        public void AnUnchangedFrameAllocatesNothing()
        {
            GameUi ui = GameUi.Create(null, TextSource.Table("en"));
            try
            {
                var model = new HudModel
                {
                    Phase = RunPhase.Hall, Level = 12, KmH = 37, Medals = 26, NextZone = 2, NeedKmH = 47, NextPrize = 12, Sparks = 31,
                    SparksNeeded = 52, Multiplier = 1.1f, RingAllowed = true
                };
                var crew = new List<CrewView>();
                for (int i = 0; i < 60; i++)
                {
                    ui.Show(model);
                    ui.ShowCrew(crew);
                }

                Assert.That(() =>
                {
                    ui.Show(model);
                    ui.ShowCrew(crew);
                }, Is.Not.AllocatingGCMemory());
            }
            finally
            {
                Object.DestroyImmediate(ui.gameObject);
            }
        }
    }
}
