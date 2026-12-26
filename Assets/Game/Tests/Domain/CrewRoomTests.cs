using System;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Room between the co-players and company for Tavi: AI_CO_PLAYERS.md sections 7, 8 and 15 (A3). They have places of their own, stand
    /// apart, and somebody is in the picture in the yard as well.
    /// </summary>
    public sealed class CrewRoomTests
    {
        private const int Sessions = 12;
        private const float Rule = 0.5f;

        /// <summary>
        /// Nobody stands inside another: over all seeded runs two bodies share a place for less than a third of a second a run, which is
        /// two who cross. In a few runs of a thousand two jump over a gap to the same line and part when they have landed: under 2 s.
        /// </summary>
        [Test]
        public void NobodyIsInsideAnother()
        {
            float inside = CrewRuns.Many.Sum(run => run.Watch.Inside) / CrewRuns.Count;
            CrewWatch worst = CrewRuns.Many.OrderByDescending(run => run.Watch.LongestInside).First().Watch;
            Assert.That(inside, Is.LessThan(0.33f), "seconds a run");
            Assert.That(worst.LongestInside, Is.LessThan(2f), worst.Name + ": " + worst.InsideAt);
            Assert.That(CrewRuns.Many.Count(run => run.Watch.LongestInside > 1f), Is.LessThanOrEqualTo(2 + CrewRuns.Count / 100), "runs with more than a second");
        }

        /// <summary>
        /// Who stands keeps 2.5 m along or 1.5 m sideways from the others. On an island of 6 to 8 m there is no such room for three while
        /// Tavi passes in the middle, so a few seconds of a run are left; without places of their own it was 36. Boxes C and D and the
        /// second plaza have a limit of their own, because a run is longer now: 2.7 s were measured.
        /// </summary>
        [Test]
        public void TheyStandApart()
        {
            float behind = CrewRuns.Many.Sum(run => run.Watch.CrowdedPastB) / CrewRuns.Count;
            float before = CrewRuns.Many.Sum(run => run.Watch.Crowded) / CrewRuns.Count - behind;
            TestContext.WriteLine("two stand too near for {0:F1} s a run up to fence B and for {1:F1} s behind it", before, behind);
            Assert.That(before, Is.LessThan(7f), "seconds a run up to fence B, added up over all pairs");
            Assert.That(behind, Is.LessThan(4f), "seconds a run behind fence B, added up over all pairs");
        }

        /// <summary>
        /// Far above the level of the zone: room for each other, and Tavi's way. He crosses an island in half a second there, and the
        /// runners who start beside him are as quick as he is, so more runs have somebody in it for more than 0.5 s, but not for long.
        /// Measured up to fence B: 29, 12, 33, 30 and 56 runs, and behind it 7, 12, 20, 12 and 15. The limits are a few runs more.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="most">Runs of a hundred with somebody in Tavi's way for more than 0.5 s up to fence B, at most.</param>
        /// <param name="mostBehind">The same for boxes C and D and the second plaza.</param>
        [TestCase(12, 38, 12)]
        [TestCase(17, 17, 15)]
        [TestCase(24, 37, 25)]
        [TestCase(34, 34, 15)]
        [TestCase(52, 57, 16)]
        public void FastRunnersKeepOutOfTheWay(int level, int most, int mostBehind)
        {
            const int runs = 100;
            int inWay = 0;
            int behind = 0;
            float inside = 0f;
            foreach (CrewRunResult run in CrewRuns.PlayAll(runs, i => new CrewRunPlan { Run = i + 1, Level = level, Spawn = "S" + (i % 3), Style = TaviStyle.Typical, Crew = 2, HallWait = 3f, Tail = 5f }))
            {
                CrewWatch watch = run.Watch;
                inWay += watch.LongestInStripToB > Rule + GameLoop.Step ? 1 : 0;
                behind += watch.LongestInStripPastB > Rule + GameLoop.Step ? 1 : 0;
                inside += watch.Inside;
                Assert.That(watch.LongestInStrip, Is.LessThan(2f), watch.Name);
            }

            TestContext.WriteLine("level {0}: somebody in Tavi's way for more than 0.5 s in {1} of {2} runs up to fence B and in {3} behind it, {4:F2} s a run inside one another", level, inWay, runs, behind, inside / runs);
            Assert.That(inWay, Is.LessThanOrEqualTo(most), "up to fence B");
            Assert.That(behind, Is.LessThanOrEqualTo(mostBehind), "behind fence B");
            Assert.That(inside / runs, Is.LessThan(0.5f), "seconds a run inside one another");
        }

        /// <summary>
        /// Tavi dodges to the edge of the yard, and somebody is between him and the edge: there is room beside his way, but only 0.4 m.
        /// In these runs somebody stopped just inside it and stood there for 2.0 to 3.8 s, until Klonk came.
        /// </summary>
        /// <param name="run">Number of the run.</param>
        [TestCase(277)]
        [TestCase(327)]
        [TestCase(379)]
        [TestCase(58)]
        [TestCase(238)]
        public void NobodyStopsBetweenTaviAndTheEdgeOfTheYard(int run)
        {
            CrewWatch watch = CrewRuns.Play(new CrewRunPlan { Run = run, Level = 12, Spawn = "S" + ((run - 1) % 3), Style = TaviStyle.Typical, Crew = 2, HallWait = 3f, Tail = 5f }).Watch;
            Assert.That(watch.LongestInStripPastB, Is.LessThan(1.5f), watch.Name);
        }

        /// <summary>
        /// A3 in every area, the yard included, at the level of the zone: somebody is in the picture for 90% of the time, and Tavi is
        /// never alone for 5 s. The first session is the one of the play mode test, and nobody is in his way there for more than 0.5 s.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(0)]
        [TestCase(1)]
        public void SomebodyIsInThePictureInTheYard(int level)
        {
            YardTrial[] sessions = Enumerable.Range(0, Sessions).AsParallel().AsOrdered().Select(first => YardTrial.Play(level, first)).ToArray();
            foreach (AreaId area in new[] { AreaId.Hall, AreaId.Zone1, AreaId.Plaza1, AreaId.Zone2, AreaId.Plaza2 })
            {
                float share = Measure(sessions, level, area, out float alone);
                Assert.That(share, Is.GreaterThanOrEqualTo(0.9f), area.ToString());
                Assert.That(alone, Is.LessThan(5f), area + ": alone");
                Assert.That(sessions[0].ShareOf(area), Is.GreaterThanOrEqualTo(0.9f), area + " in the session of a new game");
            }

            Assert.That(sessions.All(session => session.Ended == YardTrial.Runs), Is.True, "every run ends with the prize of the second plaza");
            Assert.That(sessions.Min(session => session.ShareOf(AreaId.Zone2)), Is.GreaterThanOrEqualTo(0.8f), "the emptiest session");
            Assert.That(sessions[0].LongestInWay, Is.LessThanOrEqualTo(Rule + GameLoop.Step), "in Tavi's way");
        }

        /// <summary>
        /// Sneakers and Medals make Tavi quicker than those who started beside him, and he outruns them on the islands. He is not alone
        /// all the same, there and later: others of the crew are ahead of him.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(3)]
        [TestCase(6)]
        [TestCase(8)]
        [TestCase(11)]
        [TestCase(12)]
        [TestCase(17)]
        public void AQuickTaviIsNotAlone(int level)
        {
            YardTrial[] sessions = Enumerable.Range(0, Sessions).AsParallel().AsOrdered().Select(first => YardTrial.Play(level, first)).ToArray();
            foreach (AreaId area in new[] { AreaId.Hall, AreaId.Zone1, AreaId.Plaza1, AreaId.Zone2, AreaId.Plaza2 })
            {
                float share = Measure(sessions, level, area, out float alone);

                // On the second plaza a Tavi of level 17 is ahead of everybody who waits for the rings in the yard: 81.5% was measured
                // there, and never more than 1.3 s alone.
                float least = area == AreaId.Plaza2 && level > 12 ? 0.8f : 0.9f;
                Assert.That(share, Is.GreaterThanOrEqualTo(least), area.ToString());
                Assert.That(alone, Is.LessThan(5f), area + ": alone");
            }
        }

        // The share of the time in an area with somebody in the picture. It goes to the output as well, with that of two or more.
        private static float Measure(YardTrial[] sessions, int level, AreaId area, out float alone)
        {
            float time = sessions.Sum(session => session.Time[(int)area]);
            float share = sessions.Sum(session => session.Seen[(int)area]) / time;
            float two = sessions.Sum(session => session.SeenTwo[(int)area]) / time;
            alone = sessions.Max(session => session.LongestAlone[(int)area]);
            TestContext.WriteLine("level {0}, {1}: somebody in the picture {2:P1} of the time, two or more {3:P1}, longest alone {4:F1} s", level, area, share, two, alone);
            return share;
        }

        /// <summary>
        /// Tavi banks: somebody stands beside the key a few seconds later, looks at him, and they cheer in turn, one at a time. So it is
        /// on the second plaza, where everybody has taken the prize or takes it now. A Tavi who runs through the yard without a stop is
        /// ahead of all who wait 6 s for a ring, so he is watched for longer there; one whom a boot hits does not count.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="plaza">The plaza on which he banks.</param>
        [TestCase(0, AreaId.Plaza1)]
        [TestCase(1, AreaId.Plaza1)]
        [TestCase(4, AreaId.Plaza1)]
        [TestCase(10, AreaId.Plaza1)]
        [TestCase(0, AreaId.Plaza2)]
        [TestCase(1, AreaId.Plaza2)]
        [TestCase(4, AreaId.Plaza2)]
        [TestCase(10, AreaId.Plaza2)]
        public void ABankedTaviIsCheered(int level, AreaId plaza)
        {
            float watched = plaza == AreaId.Plaza1 ? 5f : 8f;
            int cheers = 0;
            int beside = 0;
            int banked = 0;
            for (int run = 1; banked < Sessions; run++)
            {
                Assert.That(run, Is.LessThanOrEqualTo(Sessions * 4), "runs until he has banked often enough");
                var game = new GameLoop(new ProgressData { runNumber = run, crew = 2, level = level });
                game.OpenHall("S0");
                var bot = new TaviBot(game, plaza == AreaId.Plaza1 ? TaviStyle.Clean : TaviStyle.Typical, plaza == AreaId.Plaza1 ? 7 : run) { Banks = plaza == AreaId.Plaza1 };
                while (game.Rules.Phase != RunPhase.Result && game.Time < 150.0)
                {
                    game.Progress.level = level;
                    game.Tick(bot.Next());
                }

                if (plaza == AreaId.Plaza2 && game.Rules.Cause == HitCause.Boot)
                {
                    continue;
                }

                Assert.That(game.Rules.WasBanked, Is.True, "run " + run);
                Assert.That(game.Tavi.State.Area, Is.EqualTo(plaza), "run " + run);
                banked++;
                int last = CrewEmote.None;
                int here = 0;
                for (double until = game.Time + watched; game.Time < until;)
                {
                    game.Tick(default);
                    Assert.That(game.Crew.Crew.Count(mate => mate.Emote != CrewEmote.None), Is.LessThanOrEqualTo(1), "emotes at a time");
                    int now = game.Crew.Crew.Any(mate => mate.Emote == CrewEmote.Cheer) ? CrewEmote.Cheer : CrewEmote.None;
                    here += now != last && now == CrewEmote.Cheer ? 1 : 0;
                    last = now;
                }

                V3 key = game.Tavi.State.Feet;
                int near = game.Crew.Crew.Count(mate => mate.Drawn && mate.State.Area == plaza
                    && Math.Abs(mate.State.Feet.X - key.X) < 5f && Math.Abs(mate.State.Feet.Z - key.Z) < 5f);
                TestContext.WriteLine("level {0}, {1}, run {2}: {3} cheers, {4} beside the key", level, plaza, run, here, near);
                cheers += here > 1 ? 1 : 0;
                beside += near > 0 ? 1 : 0;
            }

            TestContext.WriteLine("level {0}, {1}: somebody beside the key in {2} of {3} runs, more than one cheer in {4}", level, plaza, beside, Sessions, cheers);
            Assert.That(beside, Is.EqualTo(Sessions), "runs with somebody beside the key");
            Assert.That(cheers, Is.EqualTo(Sessions), "runs with more than one cheer");
        }

        /// <summary>Section 8 for a Tavi who stays in box A: Klonk comes after him, and nobody is within 5 m of that ring at its landing.</summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(4)]
        [TestCase(12)]
        public void NobodyIsNearARingInBoxA(int level)
        {
            for (int run = 1; run <= Sessions; run++)
            {
                var game = new GameLoop(new ProgressData { runNumber = run, crew = 2, level = level });
                game.OpenHall("S0");
                var bot = new TaviBot(game, TaviStyle.Clean, 7 + run);
                var watch = new CrewWatch(game, "level " + level + " run " + run);
                bool stays = false;
                while (game.Rules.Phase != RunPhase.Result && game.Time < 90.0)
                {
                    stays |= game.Tavi.State.Area == AreaId.Zone2 && game.Tavi.State.M > 12f + (run % 4 * 2f);
                    game.Progress.level = level;
                    game.Tick(stays ? default : bot.Next());
                    watch.Check();
                }

                Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Boot), "run " + run);
                Assert.That(watch.LandedNearest, Is.InRange(Rig.Course.Data(AreaId.Zone2).crew.keepFromRing, 60f), "run " + run);
            }
        }

        /// <summary>Section 8: nobody is within 5 m of the first ring when the boot lands, although it only practises there.</summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        [TestCase(17)]
        public void NobodyIsNearTheFirstRing(int level)
        {
            float keep = Rig.Course.Data(AreaId.Zone2).crew.keepFromRing;
            for (int first = 0; first < Sessions; first++)
            {
                Assert.That(YardTrial.Play(level, first).NearestToPractice, Is.GreaterThanOrEqualTo(keep), "session " + first);
            }
        }
    }
}
