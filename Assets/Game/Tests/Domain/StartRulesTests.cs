using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Where a run may begin and what it costs, in the real game and in a play test.</summary>
    public sealed class StartRulesTests
    {
        /// <summary>The real game keeps its rules: a zone opens behind the last one that was cleared, and it has its fee.</summary>
        [Test]
        public void TheRealGameKeepsItsRules()
        {
            for (int cleared = 0; cleared <= Road.ZoneCount; cleared++)
            {
                var data = new ProgressData { level = 52, medals = 1000 };
                for (int i = 0; i < cleared; i++)
                {
                    data.zones[i].cleared = true;
                }

                for (int zone = 1; zone <= Road.ZoneCount; zone++)
                {
                    Assert.That(StartRules.MayStartAt(data, zone, false), Is.EqualTo(zone <= cleared + 1), "zone " + zone + " after " + cleared);
                }

                Assert.That(StartRules.MayStartAt(data, 0, false), Is.False);
            }

            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                Assert.That(StartRules.Fee(zone, false), Is.EqualTo(GearTable.HeadStartFee(zone)), "zone " + zone);
                Assert.That(StartRules.Fee(zone, false) > 0, Is.EqualTo(zone > 1), "zone " + zone);
            }
        }

        /// <summary>In a play test a new game may begin at each of the nine zones without a Medal, and a run that is lost gives none back.</summary>
        [Test]
        public void InAPlayTestEveryZoneIsOpenAndFree()
        {
            var data = new ProgressData();
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                Assert.That(ProgressRules.MayStartAt(data, zone), Is.EqualTo(zone == 1), "zone " + zone + " in the real game");
                Assert.That(StartRules.MayStartAt(data, zone, true), Is.True, "zone " + zone);
                Assert.That(ProgressRules.StartRun(data, StartRules.Fee(zone, true)), Is.True, "a run at zone " + zone);
                Assert.That(new[] { data.medals, data.openRunFee, data.runNumber }, Is.EqualTo(new[] { 0, 0, zone }), "zone " + zone);
                Assert.That(ProgressRules.StartRun(data, StartRules.Fee(zone, true)), Is.False, "one run at a time");
                Assert.That(ProgressRules.CloseLostRun(data), Is.True);
                Assert.That(data.medals, Is.Zero, "nothing was paid, so nothing comes back");
            }

            Assert.That(StartRules.MayStartAt(data, 0, true), Is.False);
            Assert.That(StartRules.MayStartAt(data, Road.ZoneCount + 1, true), Is.False);
        }

        /// <summary>The level that a start in a play test gives is the first one with which the zone is ready.</summary>
        [Test]
        public void EveryZoneIsReadyAtItsLevel()
        {
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                int level = SpeedLadder.RecommendedLevel(zone);
                Assert.That(level, Is.InRange(1, SpeedLadder.MaxLevel), "zone " + zone);
                Assert.That(SpeedLadder.Hint(level, zone), Is.Zero, "zone " + zone);
                Assert.That(SpeedLadder.Hint(level - 1, zone), Is.Not.Zero, "zone " + zone + " a level below");
            }
        }
    }
}
