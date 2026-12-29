using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The crew in Belt Town, on top of the lane tests: they hop over the rollers and follow the lamps before Tavi or beside him, no belt carries one
    /// of them into his strip, the rollers take only those who have a card for it, and they are there to be seen. AI_CO_PLAYERS.md sections 8, 11
    /// and 12.
    /// </summary>
    public sealed class CrewTownTests
    {
        private const float Long = 0.5f + GameLoop.Step;
        private const int Town = 5;
        private const int MostFail = 2;

        // Seconds in his strip when he keeps one lane whatever the lamps say. Measured on 28 December 2026: 0.88 s, when he sets off straight into the
        // lane of the one before him.
        private const float LongestAtTheWall = 0.95f;

        // Seconds in his strip anywhere else: the design wants half a second. Longer than that is when both go over to the same new belt, or when he
        // comes over behind one that is right behind a roller and cannot give way. In 1000 runs it was longer in 49, and 1.88 s at most, at the very side
        // of the strip; 1.18 s in 250 runs with calm dangers. Of those 1000 from the hall 58 came here: 1.35 s in one of them, 11 m before him at the
        // far end of the strip, and 0.6 s in the next ones.
        private const float LongestOnBelts = 2f, LongestInCalm = 1.25f, LongestFromTheHall = 1.4f;

        // So seldom is it longer, and twice what such a number scatters by: 13 of the first 200 runs had it.
        private const int LongerInOneOf = 25, LongerFromTheHallInOneOf = 20;

        // Two inside each other: 0.65 s in the same runs.
        private const float LongestInside = 0.75f;

        // Seconds without anybody in view that the design aims at, and those of the one run in 1000 that had more: 5.9 s behind the last rest.
        private const float AimAlone = 5f, LongestAlone = 6f;
        private const int AloneInOneOf = 1000;

        // From the hall he comes here at the level of the floor and runs without a mistake. Nobody of the crew is faster then, and whoever is behind
        // him stays there. Behind the last rest there is no hatch, so the end of the town is empty more often than the design wants. Of 171 such runs
        // he was alone for more than 5 s in 15, for 11.0 s at most, and somebody was in view for 84.1% of the time; 6 of the first 58 are among them.
        private const float LongestAloneFromTheHall = 11.5f, InViewFromTheHall = 0.8f;
        private const int AloneFromTheHallInOneOf = 9;

        // So many of the runs have a hit at least. From the hall it was 13 in those 171: seldom is anybody far enough before him.
        private const int HitInOneOf = 8, HitFromTheHallInOneOf = 20;

        private static readonly int[] Levels = { 12, 22, 17, 28, 40, 52, 14, 19 };
        private static List<CrewRunResult> _ahead;

        // Played once: runs with a head start, then the ones from the hall that came to the belts.
        private static List<CrewRunResult> Ahead => _ahead ?? (_ahead = CrewRuns.PlayAll(Math.Max(100, CrewRuns.Count), PlanOf));

        private static List<CrewRunResult> FromTheHall => CrewRuns.Many.Where(run => run.Watch.TimeIn[Town] > 0f).ToList();

        /// <summary>
        /// Every rule of the other zones holds here as well: nobody is hit without a card, appears or goes in the picture, or makes its mistake
        /// before Tavi's eyes while another one does. The time in his strip is counted in the next test.
        /// </summary>
        [Test]
        public void NobodyBreaksARule()
        {
            List<string> broken = Ahead.SelectMany(run => run.Watch.Problems).Where(line => !line.StartsWith("strip:", StringComparison.Ordinal)).ToList();
            foreach (IGrouping<string, string> rule in broken.GroupBy(line => line.Substring(0, line.IndexOf(':'))))
            {
                TestContext.WriteLine("  {0}: {1}, first {2}", rule.Key, rule.Count(), rule.First());
            }

            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + Ahead.Count + " runs");
            Assert.That(FromTheHall.SelectMany(run => run.Watch.Problems).Where(line => line.StartsWith("roller:", StringComparison.Ordinal)).Take(5), Is.Empty, "hit without a card");
        }

        /// <summary>
        /// Three runs that broke a rule behind the belts, before the bolsters were there: with calm dangers one went onto the deck behind him as two
        /// before him set off, and four were near him; one was drawn right before the camera; and one came out of a hut in the pose of its last mistake.
        /// </summary>
        /// <param name="run">The number of the run.</param>
        /// <param name="calm">Whether the dangers are calm.</param>
        [TestCase(117, true)]
        [TestCase(846, false)]
        [TestCase(965, false)]
        public void TheRunsThatBrokeARuleAreClean(int run, bool calm)
        {
            CrewRunPlan plan = PlanOf(run - 1);
            CrewWatch watch = CrewRuns.Play(calm ? Calm(plan) : plan).Watch;
            Assert.That(watch.Problems.Where(line => !line.StartsWith("strip:", StringComparison.Ordinal)), Is.Empty);
        }

        /// <summary>The same with calm dangers, where the belts are slower and change later.</summary>
        [Test]
        public void CalmDangersBreakNoRule()
        {
            List<CrewRunResult> runs = CrewRuns.PlayAll(Math.Max(48, CrewRuns.Count / 4), index => Calm(PlanOf(index)));
            List<string> broken = runs.SelectMany(run => run.Watch.Problems).Where(line => !line.StartsWith("strip:", StringComparison.Ordinal)).ToList();
            CrewWatch worst = runs.OrderByDescending(run => run.Watch.LongestInStripInTown).First().Watch;
            TestContext.WriteLine(
                "{0} runs: in his strip for {1:F2} s at most ({2}, {3}), somebody in view {4:P1}", runs.Count, worst.LongestInStripInTown, worst.Name, worst.InStripInTownAt,
                runs.Sum(run => run.Watch.OneIn[Town]) / runs.Sum(run => run.Watch.TimeIn[Town]));
            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + runs.Count + " runs");
            Assert.That(worst.LongestInStripInTown, Is.LessThan(LongestInCalm), worst.Name);
        }

        /// <summary>
        /// Nobody is in Tavi's strip for more than half a second but in few runs, on no belt: where it helps they are far enough before him or behind
        /// him, and where it runs back they are beside him. Nobody is inside another one for long.
        /// </summary>
        [Test]
        public void HisWayIsFree()
        {
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                CrewWatch worst = runs.OrderByDescending(run => run.Watch.LongestInStripInTown).First().Watch;
                CrewWatch tight = runs.OrderByDescending(run => run.Watch.LongestInsideInTown).First().Watch;
                int longer = runs.Count(run => run.Watch.LongestInStripInTown > Long);
                TestContext.WriteLine(
                    "{0} runs: in his strip for {1:F2} s at most ({2}, {3}), longer than 0.5 s in {4}; {5} within 30 m at most; two inside each other for {6:F2} s at most ({7}, {8})",
                    runs.Count, worst.LongestInStripInTown, worst.Name, worst.InStripInTownAt, longer, runs.Max(run => run.Watch.MostNearInTown), tight.LongestInsideInTown, tight.Name, tight.InsideInTownAt);
                foreach (CrewRunResult run in runs.OrderByDescending(one => one.Watch.LongestInStripInTown).Skip(1).Take(4))
                {
                    TestContext.WriteLine("  then {0:F2} s in {1}, {2}", run.Watch.LongestInStripInTown, run.Watch.Name, run.Watch.InStripInTownAt);
                }

                Assert.That(worst.LongestInStripInTown, Is.LessThan(runs == Ahead ? LongestOnBelts : LongestFromTheHall), worst.Name);
                double share = runs.Count / (double)LongerInOneOf;
                Assert.That(longer, Is.LessThanOrEqualTo(runs == Ahead ? share + (2.0 * Math.Sqrt(share)) : 1 + (runs.Count / LongerFromTheHallInOneOf)), "longer than half a second");
                Assert.That(tight.LongestInsideInTown, Is.LessThan(LongestInside), tight.Name);
            }
        }

        /// <summary>
        /// Somebody is in view more than 90% of the time, and Tavi is seldom alone for long. In the few runs that come all the way from the hall it is
        /// less.
        /// </summary>
        [Test]
        public void SomebodyIsInView()
        {
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                float time = runs.Sum(run => run.Watch.TimeIn[Town]);
                float one = runs.Sum(run => run.Watch.OneIn[Town]) / time;
                float two = runs.Sum(run => run.Watch.TwoIn[Town]) / time;
                CrewWatch worst = runs.OrderByDescending(run => run.Watch.NobodyIn[Town]).First().Watch;
                float well = runs.Sum(run => run.Watch.WellInTown) / time;
                TestContext.WriteLine(
                    "{0} runs, {1:F0} s: somebody in view {2:P1}, two or more {3:P1}, longest nobody {4:F1} s in {5}; not hidden by a button {6:P1}",
                    runs.Count, time, one, two, worst.NobodyIn[Town], worst.Name, well);
                foreach (IGrouping<int, CrewRunResult> level in runs.GroupBy(run => run.Plan.Level).OrderBy(group => group.Key))
                {
                    TestContext.WriteLine(
                        "  level {0}: {1:P1}, alone for {2:F1} s at most", level.Key, level.Sum(run => run.Watch.OneIn[Town]) / level.Sum(run => run.Watch.TimeIn[Town]), level.Max(run => run.Watch.NobodyIn[Town]));
                }

                int alone = runs.Count(run => run.Watch.NobodyIn[Town] > AimAlone);
                TestContext.WriteLine("  alone for more than 5 s in {0} runs, {1:P1}", alone, (float)alone / runs.Count);
                Assert.That(one, Is.GreaterThanOrEqualTo(runs == Ahead ? 0.9f : InViewFromTheHall));
                Assert.That(worst.NobodyIn[Town], Is.LessThan(runs == Ahead ? LongestAlone : LongestAloneFromTheHall), worst.Name);
                Assert.That(alone, Is.LessThanOrEqualTo(runs == Ahead ? runs.Count / AloneInOneOf : 1 + (runs.Count / AloneFromTheHallInOneOf)), "alone for more than 5 s");
            }
        }

        /// <summary>
        /// The rollers take only those who have a card for it, from the block on the card on: they jump too late. Two starters in a run at most, and
        /// Tavi sees it. The table of who is hit how often is printed beside that of the design.
        /// </summary>
        [Test]
        public void TheyAreHitByTheirCard()
        {
            int[] design = { 1, 4, 1, 2, 2, 2, 2, 1 };
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                int hits = 0;
                int seen = 0;
                foreach (CrewRunResult run in runs)
                {
                    int[] hit = Enumerable.Range(0, CrewRoster.Count).Where(id => run.Watch.HitAt[id] > 0).ToArray();
                    hits += hit.Length;
                    seen += hit.Count(id => run.Watch.SeenInTown[id]);
                    Assert.That(hit.Length, Is.LessThanOrEqualTo(MostFail), run.Watch.Name);
                }

                int cardsOfAll = 0;
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    List<CrewRunResult> starts = runs.Where(run => run.Watch.Starters[Town].Contains(id)).ToList();
                    int cards = starts.Count(run => run.Watch.Parts[Town][id].Slip != Slip.None);
                    int hit = starts.Count(run => run.Watch.HitAt[id] > 0);
                    float ten = 10f / Math.Max(1, starts.Count);
                    cardsOfAll += cards;
                    TestContext.WriteLine("  runner {0}: {1} starts, in ten of them {2:F1} cards and {3:F1} hits; the design has {4}", id, starts.Count, cards * ten, hit * ten, design[id]);
                    Assert.That(hit, Is.LessThanOrEqualTo(cards), "runner " + id);
                }

                TestContext.WriteLine(
                    "{0} runs: {1} cards, {2} hits, Tavi sees {3} of them, {4:F0} m ahead on average", runs.Count, cardsOfAll, hits, seen,
                    runs.SelectMany(run => Enumerable.Range(0, 8).Where(id => run.Watch.HitAt[id] > 0).Select(id => run.Watch.AheadInTown[id])).DefaultIfEmpty(0f).Average());
                Assert.That(hits, Is.GreaterThan(runs.Count / (runs == Ahead ? HitInOneOf : HitFromTheHallInOneOf)), "somebody makes a mistake");
                Assert.That(seen, Is.GreaterThanOrEqualTo(hits * 95 / 100), "he sees it");
            }
        }

        /// <summary>
        /// They read the lamps: most of the time the belt under them helps. Altie tries another one first now and then, so its share is smaller.
        /// </summary>
        [Test]
        public void TheyTakeTheBeltThatHelps()
        {
            var shares = new float[CrewRoster.Count];
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                float helped = Ahead.Sum(run => run.Watch.Helped[id]);
                shares[id] = helped / Math.Max(0.01f, helped + Ahead.Sum(run => run.Watch.Hindered[id]));
                TestContext.WriteLine("  runner {0}: on the belt that helps for {1:P0} of its time on belts", id, shares[id]);
            }

            const int Altie = 5;
            float others = shares.Where((_, id) => id != Altie).Average();
            Assert.That(others, Is.GreaterThan(0.5f));
            Assert.That(shares[Altie], Is.LessThan(others));
        }

        /// <summary>
        /// A Tavi who stands in a rest or before the first roller has company there for a while, and then holds nobody up: they go on without him, his
        /// strip stays free, and when he runs on he soon sees somebody again.
        /// </summary>
        /// <param name="m">Where he stands.</param>
        /// <param name="line">How far beside the middle of the lane that the lamps show.</param>
        [TestCase(2f, 0f)]
        [TestCase(58f, 1f)]
        [TestCase(116f, -1f)]
        [TestCase(172f, 0.5f)]
        public void HeHoldsNobodyUp(float m, float line)
        {
            const float Stands = 25f;
            const int Runs = 10;
            int passed = 0;
            float longest = 0f;
            float company = 0f;
            float alone = 0f;
            for (int run = 1; run <= Runs; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 12 + (run * 2), Crew = 2, StartZone = 6 });
                Assert.That(game.StartAt(6), Is.True);
                var pilot = new BeltPilot(game.Course, game.Belts) { Line = line };
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                for (int i = 0; i < 60 * 60 && game.Tavi.State.M < m; i++)
                {
                    game.Tick(pilot.Next(game.Tavi.State, top));
                }

                double from = game.Time;
                var past = new HashSet<int>();
                var inStrip = new float[CrewRoster.Count];
                while (game.Time < from + Stands)
                {
                    game.Tick(default);
                    Assert.That(game.Tavi.State.Mode, Is.EqualTo(RunnerMode.Run), "he stands in a safe place");
                    RunnerState tavi = game.Tavi.State;
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        CrewView view = game.Crew.Crew[id];
                        bool here = view.Drawn && view.State.Mode == RunnerMode.Run;
                        inStrip[id] = here && CrewSight.InStrip(tavi, view.State, game.Course) ? inStrip[id] + GameLoop.Step : 0f;
                        longest = Math.Max(longest, inStrip[id]);
                        if (here && view.State.Feet.Z > tavi.Feet.Z + 25f)
                        {
                            past.Add(id);
                        }
                    }

                    company += game.Time < from + 7.0 && Sees(game) ? GameLoop.Step : 0f;
                }

                passed += past.Count;
                double goes = game.Time;
                while (!Sees(game) && game.Time < goes + 20.0 && game.Tavi.State.Mode == RunnerMode.Run)
                {
                    game.Tick(pilot.Next(game.Tavi.State, top));
                }

                alone = Math.Max(alone, (float)(game.Time - goes));
            }

            TestContext.WriteLine(
                "m {0} line {1}: {2} went on without him in ten runs of {3} s, in his strip for {4:F2} s at most, company in {5:P0} of the first 7 s, alone for {6:F1} s at most when he goes on",
                m, line, passed, Stands, longest, company / (7f * Runs), alone);
            Assert.That(longest, Is.LessThanOrEqualTo(Long), "in his strip");
            Assert.That(passed, Is.GreaterThanOrEqualTo(Runs * 2));
            Assert.That(company, Is.GreaterThan(0.9f * 7f * Runs), "somebody rests with him");
            Assert.That(alone, Is.LessThan(AimAlone), "when he goes on");
        }

        /// <summary>He may stay on one belt near a wall as well, whatever the lamps say: they give way, and nobody is hit because of it.</summary>
        /// <param name="lane">The lane that he keeps.</param>
        /// <param name="line">His line beside its middle.</param>
        /// <param name="level">His level.</param>
        [TestCase(1, 0.8f, 16)]
        [TestCase(3, -0.8f, 16)]
        [TestCase(1, 0f, 30)]
        [TestCase(3, 0f, 12)]
        [TestCase(2, 1f, 22)]
        public void HeMayKeepHisBelt(int lane, float line, int level)
        {
            const int Runs = 30;
            var trials = new CrewWatch[Runs];
            System.Threading.Tasks.Parallel.For(0, Runs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = i + 1, Level = level, Crew = 2, StartZone = 6 });
                game.StartAt(6);
                var pilot = new BeltPilot(game.Course, game.Belts) { Keeps = lane, Line = line };
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                trials[i] = new CrewWatch(game, "run " + (i + 1) + " level " + level + " in lane " + lane, 6);
                while (game.Time < 120.0 && game.Tavi.State.Area < AreaId.Plaza6)
                {
                    game.Tick(pilot.Next(game.Tavi.State, top));
                    trials[i].Check();
                }
            });
            List<string> broken = trials.SelectMany(watch => watch.Problems.Select(text => watch.Name + ": " + text)).Where(text => !text.Contains("strip:")).ToList();
            CrewWatch worst = trials.OrderByDescending(watch => watch.LongestInStripInTown).First();
            int longer = trials.Count(watch => watch.LongestInStripInTown > Long);
            TestContext.WriteLine("lane {0} level {1}: in his strip for {2:F2} s at most ({3}, {4}), longer than 0.5 s in {5} of {6} runs", lane, level, worst.LongestInStripInTown, worst.Name, worst.InStripInTownAt, longer, Runs);
            Assert.That(broken.Take(5), Is.Empty);
            Assert.That(worst.LongestInStripInTown, Is.LessThan(LongestAtTheWall), worst.Name);
        }

        /// <summary>
        /// He rests for a while in each rest, each time for another time. Whoever keeps its place before him lets the belts carry it back meanwhile, and
        /// stops before the roller: only the cards are hit.
        /// </summary>
        /// <param name="level">His level.</param>
        [TestCase(12)]
        [TestCase(22)]
        [TestCase(45)]
        public void WhileHeRestsOnlyTheCardsAreHit(int level)
        {
            float[] rests = { 58f, 115f, 172f };
            var trials = new CrewWatch[Math.Max(40, CrewRuns.Count / 5)];
            System.Threading.Tasks.Parallel.For(0, trials.Length, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = i + 1, Level = level, Crew = 2, StartZone = 6 });
                game.StartAt(6);
                var pilot = new BeltPilot(game.Course, game.Belts) { Line = ((i % 9) - 4) * 0.3f };
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                trials[i] = new CrewWatch(game, "run " + (i + 1) + " level " + level + " with rests", 6);
                float wait = 0f;
                int next = 0;
                while (game.Time < 100.0 && game.Tavi.State.Area < AreaId.Plaza6)
                {
                    RunnerState tavi = game.Tavi.State;
                    if (next < rests.Length && tavi.Area == AreaId.Zone6 && tavi.M > rests[next])
                    {
                        wait = 1f + (((i * 13) + (next * 5)) % 17);
                        next++;
                    }

                    wait -= GameLoop.Step;
                    game.Tick(wait > 0f ? default(RunnerInput) : pilot.Next(tavi, top));
                    trials[i].Check();
                }
            });
            List<string> broken = trials.SelectMany(watch => watch.Problems.Select(text => watch.Name + ": " + text)).Where(text => text.Contains("roller:")).ToList();
            int hits = trials.Sum(watch => watch.HitAt.Count(block => block > 0));
            TestContext.WriteLine("level {0}: {1} hits in {2} runs, {3} without a card", level, hits, trials.Length, broken.Count);
            Assert.That(broken.Take(5), Is.Empty);
        }

        private static bool Sees(GameLoop game)
        {
            return Enumerable.Range(0, CrewRoster.Count).Any(id => game.Crew.Crew[id].Drawn && CrewSight.InView(game.Tavi.State, game.ViewYaw, game.Crew.Crew[id].State));
        }

        private static CrewRunPlan Calm(CrewRunPlan plan)
        {
            plan.CalmDangers = true;
            return plan;
        }

        private static CrewRunPlan PlanOf(int index)
        {
            return new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                StartZone = 6,
                Style = index % 9 == 8 ? TaviStyle.Resting : TaviStyle.Typical,
                Crew = 2,
                HallWait = index % 3,
                Tail = 6f
            };
        }
    }
}
