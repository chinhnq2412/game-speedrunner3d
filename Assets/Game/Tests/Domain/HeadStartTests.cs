using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The title screen, the head start of the map with its fee, its prize and its company, and the trails of the shop.</summary>
    public sealed class HeadStartTests
    {
        private const float Tick = Rig.Step;

        /// <summary>Behind the title screen nothing happens, and it forgets the run before.</summary>
        [Test]
        public void HomeRests()
        {
            var rules = new RunRules(Rig.Course);
            rules.StartAt(3);
            rules.OpenHome();
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Home));
            Assert.That(rules.ClearedZone, Is.EqualTo(0));
            Assert.That(rules.BackStopZ, Is.EqualTo(float.NegativeInfinity));
            rules.Tick(At(AreaId.Zone1, 3f, 0f), HitCause.Boot, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.None));
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Home));
            Assert.That(rules.GiveUp(), Is.False);
        }

        /// <summary>A head start begins inside its zone, behind the Go gate, on the side of the gate, and cannot go back to the Bank key.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="area">Its area.</param>
        [TestCase(2, AreaId.Zone2)]
        [TestCase(3, AreaId.Zone3)]
        [TestCase(4, AreaId.Zone4)]
        public void BeginsBehindTheGate(int zone, AreaId area)
        {
            var rules = new RunRules(Rig.Course);
            RunnerMotion tavi = Rig.Runner(20, rules.StartAt(zone));
            Assert.That(tavi.State.Area, Is.EqualTo(area));
            Assert.That(tavi.State.M, Is.EqualTo(RunRules.HeadStartM).Within(1e-3f));
            Assert.That(tavi.State.U, Is.EqualTo(Rig.Course.Data(area - 1).go.u).Within(1e-3f));
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Zone));
            Assert.That(rules.NextZone, Is.EqualTo(zone));
            Assert.That(rules.Prize, Is.EqualTo(0), "the prize of the zone before is not his in this run");
            tavi.BackStopZ = rules.BackStopZ;
            int entered = 0;
            for (int i = 0; i < 60; i++)
            {
                tavi.Tick(Rig.Push(180f), Tick);
                rules.Tick(tavi.State, HitCause.None, Tick);
                entered += (rules.Events & RunEvents.ZoneEntered) != 0 ? 1 : 0;
                Assert.That(rules.Events & ~RunEvents.ZoneEntered, Is.EqualTo(RunEvents.None));
                Assert.That(tavi.State.Area, Is.EqualTo(area), "the plaza stays out of reach");
            }

            Assert.That(entered, Is.EqualTo(1));
            Assert.That(rules.ZoneTime, Is.EqualTo(1f).Within(0.05f));
        }

        /// <summary>The first prize of a run with a head start is the one of the zone it began in. A knock-out before pays nothing.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="area">Its area.</param>
        /// <param name="prize">Its prize.</param>
        [TestCase(2, AreaId.Zone2, 3)]
        [TestCase(3, AreaId.Zone3, 8)]
        [TestCase(4, AreaId.Zone4, 16)]
        [TestCase(5, AreaId.Zone5, 30)]
        [TestCase(6, AreaId.Zone6, 55)]
        [TestCase(7, AreaId.Zone7, 90)]
        [TestCase(8, AreaId.Zone8, 140)]
        public void PaysOnlyWhatWasCleared(int zone, AreaId area, int prize)
        {
            var hits = new[] { HitCause.Boot, HitCause.Tyre, HitCause.Fall, HitCause.Press, HitCause.Roller, HitCause.Fall, HitCause.Swing };
            var rules = new RunRules(Rig.Course);
            rules.StartAt(zone);
            rules.Tick(At(area, 1f, 0f), HitCause.None, Tick);
            rules.Tick(At(area, 2f, 0f), hits[zone - 2], Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.RunEnded | RunEvents.KnockedOut));
            Assert.That(rules.Payout, Is.EqualTo(0));

            rules.StartAt(zone);
            rules.Tick(At(area, 1f, 0f), HitCause.None, Tick);
            Assert.That(rules.GiveUp(), Is.True);
            Assert.That(rules.Payout, Is.EqualTo(0));

            rules.StartAt(zone);
            rules.Tick(At(area, 1f, 0f), HitCause.None, Tick);
            rules.Tick(At(area + 1, 0.1f, 0f), HitCause.None, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.ArchCrossed));
            Assert.That(rules.Prize, Is.EqualTo(prize));
            int paid = 0;
            for (int i = 0; i < 60; i++)
            {
                rules.Tick(At(area + 1, 7f, 4.5f), HitCause.None, Tick);
                paid += (rules.Events & RunEvents.RunEnded) != 0 ? rules.Payout : 0;
            }

            Assert.That(paid, Is.EqualTo(prize));
            Assert.That(rules.ZoneTimes[0], Is.EqualTo(0f), "no time for a zone he did not run");
        }

        /// <summary>The run after it begins at Gate 1 again, and there the first prize is the one of zone 1.</summary>
        [Test]
        public void TheNextRunKnowsNothingOfIt()
        {
            var rules = new RunRules(Rig.Course);
            rules.StartAt(3);
            rules.OpenHall();
            rules.Tick(At(AreaId.Zone1, 1f, 0f), HitCause.None, Tick);
            rules.Tick(At(AreaId.Plaza1, 1f, 0f), HitCause.None, Tick);
            Assert.That(rules.ClearedZone, Is.EqualTo(1));
            Assert.That(rules.Prize, Is.EqualTo(1));
        }

        /// <summary>Zone 1 is the hall's, and behind zone 9 the road ends.</summary>
        /// <param name="zone">The zone.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(10)]
        public void OtherZonesHaveNoHeadStart(int zone)
        {
            Assert.That(() => new RunRules(Rig.Course).StartAt(zone), Throws.TypeOf<ArgumentOutOfRangeException>());
            var game = new GameLoop(new ProgressData { medals = 100 });
            Assert.That(() => game.Crew.BeginRunAt(zone, 1, game.Tavi.State), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        /// <summary>A zone opens once the one before it was cleared, and the fee is taken once.</summary>
        [Test]
        public void OpensOnFootAndCostsItsFee()
        {
            var data = new ProgressData { medals = 3 };
            Assert.That(ProgressRules.MayStartAt(data, 1), Is.True);
            Assert.That(ProgressRules.MayStartAt(data, 2), Is.False);
            data.zones[0].cleared = true;
            Assert.That(ProgressRules.MayStartAt(data, 2), Is.True);
            Assert.That(ProgressRules.MayStartAt(data, 3), Is.False);
            data.zones[1].cleared = true;
            data.zones[2].cleared = true;
            Assert.That(ProgressRules.MayStartAt(data, 3), Is.True);
            Assert.That(ProgressRules.MayStartAt(data, 0), Is.False);
            Assert.That(ProgressRules.MayStartAt(data, 9), Is.False);

            var game = new GameLoop(data);
            Assert.That(game.StartAt(3), Is.True);
            Assert.That(data.medals, Is.EqualTo(1));
            Assert.That(data.openRunFee, Is.EqualTo(2));
            Assert.That(game.StartAt(2), Is.False, "a run is open");
            Assert.That(ProgressRules.EndRun(data, 0, 2), Is.True);
            Assert.That(data.medals, Is.EqualTo(1), "a knock-out does not bring the fee back");
            Assert.That(game.StartAt(3), Is.False, "too few Medals");
            Assert.That(data.medals, Is.EqualTo(1));
            Assert.That(data.runNumber, Is.EqualTo(1), "a refused start is no run");
            Assert.That(ProgressRules.StartRun(data, -1), Is.False);
        }

        /// <summary>Trails are bought in order, worn at once, and an older one can be put on again, or none.</summary>
        [Test]
        public void TrailsAreBoughtInOrder()
        {
            var data = new ProgressData { medals = 80, sneakers = 3 };
            Assert.That(ProgressRules.TryBuyTrail(data, 0), Is.False);
            Assert.That(ProgressRules.TryBuyTrail(data, 2), Is.False);
            Assert.That(ProgressRules.WearTrail(data, 1), Is.False, "not owned yet");
            Assert.That(ProgressRules.TryBuyTrail(data, 1), Is.True);
            Assert.That(ProgressRules.TryBuyTrail(data, 1), Is.False);
            Assert.That(ProgressRules.TryBuyTrail(data, 2), Is.True);
            Assert.That(data.medals, Is.EqualTo(80 - 12 - 60));
            Assert.That(data.trailWorn, Is.EqualTo(2));
            Assert.That(ProgressRules.SparksPerStep(data, 1), Is.EqualTo(3.0 * 1.2).Within(1e-6));
            Assert.That(ProgressRules.TryBuyTrail(data, 3), Is.False, "too few Medals");
            Assert.That(ProgressRules.WearTrail(data, 1), Is.True);
            Assert.That(data.trails, Is.EqualTo(2), "nothing owned is lost");
            Assert.That(ProgressRules.WearTrail(data, 0), Is.True);
            Assert.That(ProgressRules.SparksPerStep(data, 1), Is.EqualTo(3.0));
            Assert.That(ProgressRules.WearTrail(data, -1), Is.False);
            Assert.That(ProgressRules.WearTrail(data, 3), Is.False);
            var rich = new ProgressData { medals = 1000000 };
            for (int trail = 1; trail <= GearTable.TrailCount; trail++)
            {
                Assert.That(ProgressRules.TryBuyTrail(rich, trail), Is.True);
            }

            Assert.That(ProgressRules.TryBuyTrail(rich, GearTable.TrailCount + 1), Is.False);
        }

        /// <summary>
        /// Two warm up in front of Tavi, five start, and nobody runs off while he looks round. As soon as he runs, they run too. With "A
        /// few" one is in front and all three start, as they do in these zones after a run from the hall; with "Off" there is nobody.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="crew">The setting.</param>
        /// <param name="ahead">Co-players in front of him.</param>
        /// <param name="starters">Starters of the zone.</param>
        [TestCase(2, 2, 2, 5)]
        [TestCase(3, 2, 2, 5)]
        [TestCase(2, 1, 1, 3)]
        [TestCase(3, 1, 1, 3)]
        [TestCase(2, 0, 0, 0)]
        [TestCase(3, 0, 0, 0)]
        [TestCase(4, 2, 2, 5)]
        [TestCase(4, 1, 1, 3)]
        [TestCase(4, 0, 0, 0)]
        public void CompanyWaitsForTavi(int zone, int crew, int ahead, int starters)
        {
            for (int run = 1; run <= 24; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = run % 12, StartZone = zone, Crew = crew });
                Assert.That(game.StartAt(zone), Is.True);
                Assert.That(Placed(game, CrewPlace.Apron), Is.EqualTo(ahead), "run " + run);
                Assert.That(Placed(game, CrewPlace.Away), Is.EqualTo(CrewRoster.Count - ahead), "run " + run);
                Assert.That(game.Crew.Starters.Count, Is.EqualTo(starters), "run " + run);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    // Behind the gate of the alley there are 4 m to the first column: one stands beside him there and not before him.
                    float along = game.Crew.Crew[id].State.Feet.Z - game.Tavi.State.Feet.Z;
                    float aside = Math.Abs(game.Crew.Crew[id].State.Feet.X - game.Tavi.State.Feet.X);
                    bool free = along > 1.2f || (zone == 4 && along > 0f && aside > CrewSight.NarrowStripHalf);
                    Assert.That(game.Crew.PlaceOf(id) != CrewPlace.Apron || free, Is.True, "run " + run + ": in front of him, not on his key");
                }

                Wait(game, 2f, default);
                Assert.That(Placed(game, CrewPlace.Road), Is.EqualTo(0), "run " + run);
                Wait(game, 3f, Rig.Push());
                Assert.That(Placed(game, CrewPlace.Road), Is.GreaterThanOrEqualTo(ahead), "run " + run);
            }
        }

        /// <summary>The same run number gives the same company with the same paths, whatever was played before.</summary>
        /// <param name="zone">The zone.</param>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void SameNumberSameRun(int zone)
        {
            string first = Story(zone, 14, Before.Nothing);
            Assert.That(Story(zone, 14, Before.Hall), Is.EqualTo(first), "after a visit to the hall");
            Assert.That(Story(zone, 14, Before.Alley), Is.EqualTo(first), "after a run that ended in the alley");
            Assert.That(Story(zone, 15, Before.Nothing), Is.Not.EqualTo(first));
        }

        /// <summary>
        /// Whole runs with a head start keep every rule of the crew: nobody appears or vanishes in the picture, nobody is too fast, and nobody
        /// comes in ahead of Tavi after he was passed. The way in front of him is free but for a moment now and then.
        /// </summary>
        /// <remarks>
        /// The limits of the clear way are wider than those of whole runs from the hall, because here the company starts right around him.
        /// Measured over 2,000 runs of each zone, in 100 runs: longer than 0.5 s in his way 12 up to fence B and 7 behind it, for 1.8 s at
        /// most. On the hill 9 stood in it, for 2.3 s at most: the two longest were Uppa in its slip, 13 m ahead, while Tavi himself stood
        /// still at the read line. 4 climbed in front of him for more than 3 s, for 5.4 s at most.
        /// </remarks>
        /// <param name="zone">The zone.</param>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void CompanyPlaysFair(int zone)
        {
            const float Long = 0.5f + GameLoop.Step;
            List<CrewRunResult> runs = CrewRuns.PlayAll(Math.Max(60, CrewRuns.Count / 5), index => PlanOf(zone, index + 1));
            PlayFair(zone, runs);

            int before = runs.Count(run => run.Watch.LongestInStripToB > Long);
            int behind = runs.Count(run => run.Watch.LongestInStripPastB > Long);
            int stood = runs.Count(run => run.Watch.LongestStandInStripOnHill > Long);
            int slow = runs.Count(run => run.Watch.LongestInStripOnHill > 3f);
            float yard = runs.Max(run => Math.Max(run.Watch.LongestInStripToB, run.Watch.LongestInStripPastB));
            float stand = runs.Max(run => run.Watch.LongestStandInStripOnHill);
            float climb = runs.Max(run => run.Watch.LongestInStripOnHill);
            TestContext.WriteLine("zone {0}, {1} runs, in Tavi's way: {2} up to fence B, {3} behind it, {4:F2} s at most; hill: {5} stood, {6:F2} s at most, {7} climbed for more than 3 s, {8:F2} s at most", zone, runs.Count, before, behind, yard, stood, stand, slow, climb);
            Assert.That(before, Is.LessThanOrEqualTo(2 + (runs.Count * 18 / 100)), "up to fence B");
            Assert.That(behind, Is.LessThanOrEqualTo(2 + (runs.Count * 10 / 100)), "boxes C and D and the plaza");
            Assert.That(yard, Is.LessThan(2.5f));
            Assert.That(stood, Is.LessThanOrEqualTo(2 + (runs.Count * 14 / 100)), "stood in his way on the hill");
            Assert.That(stand, Is.LessThan(3f));
            Assert.That(slow, Is.LessThanOrEqualTo(2 + (runs.Count * 8 / 100)), "more than 3 s in his way on the hill");
            Assert.That(climb, Is.LessThan(7.5f));
        }

        /// <summary>
        /// Runs that broke a rule once, whatever the number of runs above: a co-player came in again ahead of Tavi in zone 2, and in zone 3 the
        /// tyres took one that he did not see.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="number">Number of the run.</param>
        [TestCase(2, 52)]
        [TestCase(3, 72)]
        [TestCase(3, 106)]
        [TestCase(3, 149)]
        public void CompanyPlaysFairInTheRun(int zone, int number)
        {
            PlayFair(zone, new List<CrewRunResult> { CrewRuns.Play(PlanOf(zone, number)) });
        }

        // The run of one number, counted from 1.
        private static CrewRunPlan PlanOf(int zone, int number)
        {
            int index = number - 1;
            return new CrewRunPlan
            {
                Run = number,
                Level = Math.Max(zone < 5 ? 0 : SpeedLadder.FloorLevel(zone), CrewRuns.Levels[index % CrewRuns.Levels.Length] + (index % 3 == 2 ? 14 : 0)),
                StartZone = zone,
                Style = TaviStyle.Typical,
                Crew = index % 5 == 4 ? 1 : 2,
                HallWait = index % 3,
                BanksSecond = zone == 2 && index % 2 == 0,
                Tail = 6f
            };
        }

        // What holds in every single run. The clear way is counted over many.
        private static void PlayFair(int zone, List<CrewRunResult> runs)
        {
            var problems = new List<string>();
            foreach (CrewRunResult run in runs)
            {
                Assert.That(run.Ended, Is.True, run.Watch.Name);
                Assert.That(run.Watch.Starters[zone - 1].Count, Is.EqualTo(run.Plan.Crew == 1 ? 3 : 5), run.Watch.Name);
                Assert.That(run.Watch.MostDrawn, Is.LessThanOrEqualTo(run.Plan.Crew == 1 ? 3 : 7), run.Watch.Name);
                Assert.That(run.RanWith.Length, Is.GreaterThanOrEqualTo(1), run.Watch.Name);
                problems.AddRange(run.Watch.Problems.FindAll(line => !line.StartsWith("strip:", StringComparison.Ordinal)).ConvertAll(line => run.Watch.Name + ": " + line));
            }

            Assert.That(problems, Is.Empty, string.Join("\n", problems.GetRange(0, Math.Min(12, problems.Count))));
        }

        // What was played before the run that is told.
        private enum Before
        {
            Nothing,
            Hall,
            Alley
        }

        private static string Story(int zone, int run, Before before)
        {
            GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 9, StartZone = before == Before.Alley ? 4 : zone, Crew = 2 });
            if (before != Before.Nothing)
            {
                int number = game.Progress.runNumber;
                if (before == Before.Hall)
                {
                    // A visit to the hall with a walk through it.
                    game.OpenHall("S2");
                    Wait(game, 7f, Rig.Push(20f));
                }
                else
                {
                    PlayIntoTheAlley(game, run);
                }

                game.Progress.runNumber = number;
                game.Progress.level = 9;
                game.Progress.sparks = 0.0;
                game.Progress.openRun = false;
            }

            Assert.That(game.StartAt(zone), Is.True);
            var story = new System.Text.StringBuilder();
            for (int i = 0; i < 600; i++)
            {
                game.Tick(i < 60 ? default : Rig.Push());
                for (int id = 0; id < CrewRoster.Count && i % 20 == 0; id++)
                {
                    if (game.Crew.PlaceOf(id) != CrewPlace.Away)
                    {
                        story.Append(id).Append(' ').Append(Rig.Bits(game.Crew.Crew[id].State)).Append('\n');
                    }
                }
            }

            return story.ToString();
        }

        // A run of another number that is given up between two columns, with the crew all round him: some of them have been told to keep away, one
        // to run beside him. It has a number of steps that is no whole number of thoughts, and he pays the next head start as well.
        private static void PlayIntoTheAlley(GameLoop game, int run)
        {
            const int Steps = 803;
            game.Progress.runNumber = run + 40;
            Assert.That(game.StartAt(4), Is.True);
            var bot = new TaviBot(game, TaviStyle.Typical, run);
            for (int i = 0; i < Steps; i++)
            {
                game.Tick(bot.Next());
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Zone4));
            Assert.That(game.Tavi.State.M, Is.GreaterThan(60f), "he is well inside");
            game.Progress.medals = GearTable.HeadStartFee(4);
            game.Crew.BeginAnew(true);
        }

        private static void Wait(GameLoop game, float seconds, RunnerInput input)
        {
            for (int i = 0; i < seconds * 60f; i++)
            {
                game.Tick(input);
            }
        }

        private static int Placed(GameLoop game, CrewPlace place)
        {
            int count = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                count += game.Crew.PlaceOf(id) == place ? 1 : 0;
            }

            return count;
        }

        private static RunnerState At(AreaId area, float m, float u)
        {
            return new RunnerState { Feet = Rig.Course.ToWorld(area, m, u), Grounded = true, Area = area, M = m, U = u };
        }
    }
}
