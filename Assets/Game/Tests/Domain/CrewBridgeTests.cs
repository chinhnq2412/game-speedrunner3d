using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The crew on Fade Bridge, on top of the lane tests: they run before Tavi in file and one at his heels, the fall takes nobody whom he sees, only
    /// the cards go over the edge, and on the island some sit down and others run on. AI_CO_PLAYERS.md sections 4, 8, 11 and 12.
    /// </summary>
    public sealed class CrewBridgeTests
    {
        private const float Long = 0.5f + GameLoop.Step;
        private const int MostFail = 2;
        private const int MostNear = 3;

        // Known and left so, in one of 1,000 runs from zone 7 on: two stop together in a rest of zone 8, and are inside each other for 0.42 s until one has
        // made room. Before those of zone 8 went on to the hill of zone 9 this run was like the others.
        private const int TogetherInRest = 900;
        private const float TogetherFor = 0.45f;

        // Seconds without anybody in view that the design aims at.
        private const float AimAlone = 5f;

        // The same in one run in which he comes back to the gate and both before him have stepped aside.
        private const float AloneOnTheIsland = 7.5f;

        // The same with the setting for a few: 7.8 s in 250 runs, at the first levels.
        private const float AloneWithFew = 8.5f;

        // The levels of the zone, from its floor to the highest one, and those below it, at which he falls on the first stretch.
        private static readonly int[] Levels = { 26, 27, 28, 29, 30, 32, 34, 36, 40, 45, 48, 52, 56, 60 };
        private static readonly int[] TooLow = { 14, 16, 18, 20, 22, 23, 24, 25 };
        private static List<CrewRunResult> _over;
        private static List<CrewRunResult> _gate;

        // Played once: runs that come through Belt Town and over the plaza, and runs with a head start at the gate of the bridge.
        private static List<CrewRunResult> Over => _over ?? (_over = CrewRuns.PlayAll(Math.Max(112, CrewRuns.Count), index => PlanOf(index, 6)));

        private static List<CrewRunResult> Gate => _gate ?? (_gate = CrewRuns.PlayAll(Math.Max(112, CrewRuns.Count), index => PlanOf(index, 7)));

        /// <summary>
        /// Every rule of the other zones holds here as well: nobody falls without a card or loses the ground before his eyes, appears or goes in the
        /// picture, makes its mistake while another one does, or is in his strip for more than half a second. In very few runs one behind him, whom he
        /// does not see, loses the ground.
        /// </summary>
        /// <param name="start">The zone of the head start.</param>
        /// <param name="calm">With calm dangers, where the fall is slower.</param>
        [TestCase(6, false)]
        [TestCase(7, false)]
        [TestCase(6, true)]
        [TestCase(7, true)]
        public void NobodyBreaksARule(int start, bool calm)
        {
            List<CrewRunResult> runs = !calm ? RunsFrom(start) : CrewRuns.PlayAll(Math.Max(56, CrewRuns.Count / 4), index =>
            {
                CrewRunPlan plan = PlanOf(index, start);
                plan.CalmDangers = true;
                return plan;
            });
            List<string> broken = Broken(runs);
            int taken = runs.Sum(run => run.Watch.TakenByFade);
            TestContext.WriteLine("{0} runs: the fall took the ground from {1}, {2} of them in his sight; {3}", runs.Count, taken, runs.Sum(run => run.Watch.TakenInSight), Strip(runs));
            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + runs.Count + " runs");
            Assert.That(taken, Is.LessThanOrEqualTo(1 + (runs.Count / 200)), "lost the ground behind him");
            CheckStrip(runs.Select(run => run.Watch));
        }

        /// <summary>
        /// Below the floor level he falls on the first stretch, and nobody of the crew loses the ground as long as he runs, seen or not. Afterwards one
        /// may who came with him from Belt Town at his own low level.
        /// </summary>
        [Test]
        public void BelowTheFloorHeFallsAlone()
        {
            List<CrewRunResult> runs = CrewRuns.PlayAll(Math.Max(56, CrewRuns.Count / 4), index =>
            {
                CrewRunPlan plan = PlanOf(index, 6);
                plan.Level = TooLow[index % TooLow.Length];
                return plan;
            });
            int later = runs.Sum(run => run.Watch.TakenAfter);
            TestContext.WriteLine("{0} runs, {1} got over; after his fall {2} lost the ground; {3}", runs.Count, runs.Count(run => run.ClearedZone >= 7), later, Strip(runs));
            Assert.That(Broken(runs).Take(5), Is.Empty);
            Assert.That(runs.Sum(run => run.Watch.TakenByFade), Is.Zero, "nobody loses the ground while he runs");
            CheckStrip(runs.Select(run => run.Watch));
            Assert.That(runs.Count(run => run.Watch.OnStretches > 0f), Is.GreaterThan(runs.Count / 2));
        }

        /// <summary>
        /// Nobody is in Tavi's strip for more than half a second, from the gate before the bridge to the arch behind it. At most three are near him, and
        /// nobody is inside another one for long.
        /// </summary>
        /// <param name="start">The zone of the head start.</param>
        /// <param name="inside">The longest time of two inside each other that was measured, and a little more: 0.33 s in 1000 runs, on the plaza behind. From
        /// zone 7 on it is less than 0.2 s in 1000 runs, but for one that has a limit of its own.</param>
        [TestCase(6, 0.35f)]
        [TestCase(7, 0.35f)]
        public void HisWayIsFree(int start, float inside)
        {
            List<CrewRunResult> runs = RunsFrom(start);
            CrewWatch known = start == 7 ? runs.ElementAtOrDefault(TogetherInRest - 1)?.Watch : null;
            CrewWatch tight = runs.Select(run => run.Watch).Where(watch => watch != known).OrderByDescending(watch => watch.LongestInsideOnBridge).First();
            TestContext.WriteLine("{0} runs: {1}", runs.Count, Strip(runs));
            CheckStrip(runs.Select(run => run.Watch));
            Assert.That(runs.Max(run => run.Watch.MostNearOnBridge), Is.LessThanOrEqualTo(MostNear));
            Assert.That(tight.LongestInsideOnBridge, Is.LessThan(inside), tight.Name + ", " + tight.InsideOnBridgeAt);
            Assert.That(known?.LongestInsideOnBridge ?? 0f, Is.LessThan(TogetherFor), "in run " + TogetherInRest);
        }

        /// <summary>Somebody is in view nearly all the time on both stretches, at every level, and he is never alone for more than five seconds.</summary>
        /// <param name="start">The zone of the head start.</param>
        /// <param name="one">The least share of the time with somebody in view.</param>
        /// <param name="two">The least share with two.</param>
        [TestCase(6, 0.98f, 0.67f)]
        [TestCase(7, 0.99f, 0.85f)]
        public void SomebodyIsInView(int start, float one, float two)
        {
            List<CrewRunResult> runs = RunsFrom(start);
            foreach (IGrouping<int, CrewRunResult> level in runs.GroupBy(run => run.Plan.Level).OrderBy(group => group.Key))
            {
                TestContext.WriteLine(
                    "  level {0}: {1:P1}, two {2:P1}, alone for {3:F1} s at most, one at his heels {4:P0}", level.Key, View(level, 1), View(level, 2), level.Max(run => run.Watch.NobodyIn[6]),
                    level.Sum(run => run.Watch.AtHisHeels) / level.Sum(run => run.Watch.OnStretches));
                Assert.That(View(level, 1), Is.GreaterThan(0.9f), "level " + level.Key);
            }

            CrewWatch worst = runs.OrderByDescending(run => run.Watch.NobodyIn[6]).First().Watch;
            TestContext.WriteLine("{0} runs: somebody in view {1:P1}, two or more {2:P1}, longest nobody {3:F1} s in {4}", runs.Count, View(runs, 1), View(runs, 2), worst.NobodyIn[6], worst.Name);
            Assert.That(View(runs, 1), Is.GreaterThan(one));
            Assert.That(View(runs, 2), Is.GreaterThan(two));
            Assert.That(worst.NobodyIn[6], Is.LessThan(AimAlone), worst.Name);
        }

        /// <summary>From the level on at which one can stay ahead of the fall behind him, one runs at his heels; up to there and at the highest levels nobody.</summary>
        [Test]
        public void OneRunsAtHisHeels()
        {
            foreach (IGrouping<int, CrewRunResult> level in Gate.GroupBy(run => run.Plan.Level).OrderBy(group => group.Key))
            {
                float share = level.Sum(run => run.Watch.AtHisHeels) / level.Sum(run => run.Watch.OnStretches);
                TestContext.WriteLine("  level {0}: {1:P0}", level.Key, share);
                Assert.That(share, level.Key < 33 || level.Key > 52 ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Zero : Is.GreaterThan(0.25f), "level " + level.Key);
            }
        }

        /// <summary>
        /// Only the cards go over the edge, two in a run at most, somebody in every fifth run at least, and he sees it. Who falls how often is not checked:
        /// it is printed beside the table of the design. It is less, because nobody falls who would leave him alone, and with a head start the first
        /// places go to those with a card.
        /// </summary>
        /// <param name="start">The zone of the head start.</param>
        [TestCase(6)]
        [TestCase(7)]
        public void TheyFallByTheirCard(int start)
        {
            int[] design = { 1, 4, 1, 2, 2, 3, 2, 1 };
            List<CrewRunResult> runs = RunsFrom(start);
            int falls = 0;
            int seen = 0;
            foreach (CrewRunResult run in runs)
            {
                int[] fell = Enumerable.Range(0, CrewRoster.Count).Where(id => run.Watch.FellAtM[id] > 0f).ToArray();
                falls += fell.Length;
                seen += fell.Count(id => run.Watch.SeenOnBridge[id]);
                Assert.That(fell.Length, Is.LessThanOrEqualTo(MostFail), run.Watch.Name);
            }

            for (int id = 0; id < CrewRoster.Count; id++)
            {
                List<CrewRunResult> starts = runs.Where(run => run.Watch.Starters[6].Contains(id)).ToList();
                TestContext.WriteLine(
                    "  runner {0}: {1} starts, falls in {2:F1} of ten; the design has {3}", id, starts.Count,
                    starts.Count(run => run.Watch.FellAtM[id] > 0f) * 10f / Math.Max(1, starts.Count), design[id]);
            }

            TestContext.WriteLine("{0} runs: {1} falls, he sees {2} of them", runs.Count, falls, seen);
            Assert.That(falls, Is.GreaterThan(runs.Count / 5), "somebody makes a mistake");
            Assert.That(seen, Is.GreaterThanOrEqualTo(falls * 95 / 100), "he sees it");
        }

        /// <summary>The first ones sit down at the side of the island while he comes over it, and somebody else runs the second stretch before him.</summary>
        [Test]
        public void OnTheIslandSomeSitAndOthersRunOn()
        {
            int sat = Gate.Count(run => run.Watch.Seated > 1f);
            TestContext.WriteLine("{0} runs: somebody sat in {1}, for {2:F1} s on average", Gate.Count, sat, Gate.Average(run => run.Watch.Seated));
            Assert.That(sat, Is.GreaterThan(Gate.Count * 9 / 10));
            Assert.That(Gate.Sum(run => run.Watch.OnStretch[1, 1]) / Gate.Sum(run => run.Watch.OnStretch[1, 0]), Is.GreaterThan(0.98f), "on the second stretch");
        }

        /// <summary>
        /// The order at the arch behind the bridge is the log of the crossings. The run ends at the plaza whose gate the data shut: whoever gets there
        /// takes the prize, as he does, and nobody goes on.
        /// </summary>
        /// <param name="start">The zone of the head start.</param>
        [TestCase(6)]
        [TestCase(7)]
        public void TheRunEndsAtTheShutGate(int start)
        {
            List<CrewRunResult> runs = ShutFrom(start);
            List<CrewRunResult> over = runs.Where(run => run.ClearedZone >= 7).ToList();
            List<CrewRunResult> atEnd = over.Where(run => run.ClearedZone == Rig.ShutRoad.LastZone).ToList();
            foreach (CrewRunResult run in over)
            {
                Assert.That(run.ArchOrder7, Does.Contain(ArchRace.Tavi), run.Watch.Name);
                Assert.That(run.ArchOrder7, Is.EqualTo(run.SeenOrder7.Take(run.ArchOrder7.Length).ToArray()), run.Watch.Name);
            }

            foreach (CrewRunResult run in atEnd)
            {
                Assert.That(run.BehindLast, Is.False, run.Watch.Name);
                Assert.That(run.GoAtEnd, Is.Zero, run.Watch.Name + ": nobody goes to a shut gate");
                Assert.That(run.IdleAtEnd, Is.Zero, run.Watch.Name + ": everybody takes the prize");
                Assert.That(run.WasBanked, Is.True, run.Watch.Name);
            }

            int company = atEnd.Count(run => run.BankedAtEnd > 0);
            TestContext.WriteLine(
                "{0} of {1} runs clear the zone, Tavi is first at its arch in {2}; {3} come to the shut gate, somebody takes the prize beside him in {4}", over.Count,
                runs.Count, over.Count(run => run.First7 == ArchRace.Tavi), atEnd.Count, company);
            Assert.That(over.Count, Is.GreaterThan(runs.Count * 9 / 10));
            Assert.That(atEnd.Count, Is.GreaterThan(over.Count * 9 / 10));
            Assert.That(company, Is.GreaterThan(atEnd.Count * 9 / 10));
        }

        /// <summary>
        /// With the setting for a few he still has company for nine tenths of the time, and as free a way. He can be alone for longer than with everybody:
        /// nobody is left who could come in on the second stretch.
        /// </summary>
        [Test]
        public void AFewAreEnoughForCompany()
        {
            List<CrewRunResult> runs = CrewRuns.PlayAll(Math.Max(56, CrewRuns.Count / 4), index =>
            {
                CrewRunPlan plan = PlanOf(index, 6);
                plan.Crew = 1;
                return plan;
            });
            CrewWatch worst = runs.OrderByDescending(run => run.Watch.NobodyIn[6]).First().Watch;
            TestContext.WriteLine("{0} runs: somebody in view {1:P1}, longest nobody {2:F1} s in {3}; {4}", runs.Count, View(runs, 1), worst.NobodyIn[6], worst.Name, Strip(runs));
            Assert.That(Broken(runs).Take(5), Is.Empty);
            Assert.That(View(runs, 1), Is.GreaterThan(0.9f));
            Assert.That(worst.NobodyIn[6], Is.LessThan(AloneWithFew), worst.Name);
            CheckStrip(runs.Select(run => run.Watch));
        }

        /// <summary>
        /// Nobody of the crew wakes a stretch or makes a key fall: while Tavi stands on solid ground, those before him wait on the bridge or run over it,
        /// and all keys stay.
        /// </summary>
        /// <param name="area">Where he stands.</param>
        /// <param name="m">Along it.</param>
        [TestCase(AreaId.Plaza6, 22.5f)]
        [TestCase(AreaId.Zone7, 139f)]
        public void OnlyTaviMakesItFall(AreaId area, float m)
        {
            const float Stands = 25f;
            int section = area == AreaId.Zone7 ? 1 : 0;
            float onIt = 0f;
            float company = 0f;
            float alone = 0f;
            float longest = 0f;
            for (int run = 1; run <= Levels.Length; run++)
            {
                GameLoop game = Before(area, m, run, out CourseMap road);
                var inStrip = new float[CrewRoster.Count];
                double from = game.Time;
                while (game.Time < from + Stands)
                {
                    game.Tick(default);
                    Assert.That(game.Fade.IsAwake(section), Is.False, "run " + run);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        CrewView view = game.Crew.Crew[id];
                        bool on = game.Crew.PlaceOf(id) != CrewPlace.Away && view.State.Grounded && view.State.Area == AreaId.Zone7 && game.Fade.SectionAt(view.State.M) == section;
                        onIt += on ? GameLoop.Step : 0f;
                        Assert.That(on && game.Fade.IsGone(view.State.M, view.State.U), Is.False, "run " + run + ": the key of " + id);
                        inStrip[id] = view.Drawn && CrewSight.InStrip(game.Tavi.State, view.State, road) ? inStrip[id] + GameLoop.Step : 0f;
                        longest = Math.Max(longest, inStrip[id]);
                    }

                    company += Sees(game) ? GameLoop.Step : 0f;
                }

                double goes = game.Time;
                while (!Sees(game) && game.Time < goes + 20.0 && game.Tavi.State.Mode == RunnerMode.Run)
                {
                    game.Tick(LongRunTests.AlongTheLine(road, game.Tavi.State));
                }

                alone = Math.Max(alone, (float)(game.Time - goes));
            }

            TestContext.WriteLine(
                "{0} m {1}: {2:F0} s on the stretch before him in {3} runs, company for {4:P0} of the time, in his strip for {5:F2} s at most, alone for {6:F1} s at most when he goes on",
                area, m, onIt, Levels.Length, company / (Stands * Levels.Length), longest, alone);
            Assert.That(onIt, Is.GreaterThan(Levels.Length * 5f), "somebody is on it");
            Assert.That(company, Is.GreaterThan(0.9f * Stands * Levels.Length), "they wait with him");
            Assert.That(alone, Is.LessThan(AimAlone), "when he goes on");
        }

        /// <summary>
        /// With the safety bar he falls off the bridge once and comes back to the gate. Those before him line up again as after a head start: he has
        /// company on both stretches the second time as well, and no rule is broken. Some runs are always played. In 216 and 189 somebody who had come
        /// over the first stretch with him was still on the island: it sat down in the place of another, and he rested there without anybody in view for
        /// 8 s. In 52 and 586 two waited behind the next gate already, so nobody came out of the hut in time, and he was alone for 6.4 s and 5.8 s.
        /// Known and left so in one of these runs since the camera looks along the road: in run 65 from zone 6 on both before him have stepped aside on
        /// the island, and he sees nobody for 7.0 s.
        /// </summary>
        /// <param name="start">The zone of the head start.</param>
        /// <param name="rare">The numbers of those runs.</param>
        [TestCase(6, new[] { 216, 52, 586 })]
        [TestCase(7, new[] { 189 })]
        public void WhenHeComesBackTheyLineUpAgain(int start, int[] rare)
        {
            int usual = Math.Max(56, CrewRuns.Count / 4);
            var results = new CrewWatch[usual + rare.Length];
            var time = new float[results.Length];
            var one = new float[results.Length];
            var nobody = new float[results.Length];
            Parallel.For(0, results.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
            {
                int index = i < usual ? i : rare[i - usual] - 1;
                CrewRunPlan plan = PlanOf(index, start);
                plan.SafetyBar = true;
                GameLoop game = CrewRuns.Game(plan);
                game.StartAt(start);
                TaviBot bot = Bot(game, plan);
                results[i] = new CrewWatch(game, "run " + plan.Run + " level " + plan.Level + " zone " + start, start);
                float falls = index % 2 == 0 ? 5f + (index * 37 % 120) : 155f + (index * 31 % 115);
                float alone = 0f;
                bool back = false;
                while (game.Time < 200.0 && game.Rules.Phase != RunPhase.Result)
                {
                    RunnerState tavi = game.Tavi.State;
                    bool leaves = !back && tavi.Area == AreaId.Zone7 && tavi.M > falls;
                    game.Tick(leaves ? new RunnerInput { MoveX = 1f, MoveZ = 0.2f } : bot.Next());
                    results[i].Check();
                    if ((game.Rules.Events & RunEvents.FreeReturn) != 0)
                    {
                        back = true;
                        bot = Bot(game, plan);
                    }

                    if (back && game.Tavi.State.Area == AreaId.Zone7)
                    {
                        bool sees = Sees(game);
                        alone = sees ? 0f : alone + GameLoop.Step;
                        nobody[i] = Math.Max(nobody[i], alone);
                        time[i] += GameLoop.Step;
                        one[i] += sees ? GameLoop.Step : 0f;
                    }
                }

                Assert.That(back && game.Rules.ClearedZone >= 7, Is.True, results[i].Name + " comes back once and gets over");
            });
            CrewWatch worst = results.OrderByDescending(watch => watch.LongestInStripOnBridge).First();
            TestContext.WriteLine(
                "{0} runs: after the return somebody in view {1:P1}, longest nobody {2:F1} s; in his strip for {3:F2} s at most ({4}, {5})", results.Length, one.Sum() / time.Sum(), nobody.Max(),
                worst.LongestInStripOnBridge, worst.Name, worst.InStripOnBridgeAt);
            List<string> broken = results.SelectMany(watch => watch.Problems).Where(Counts).ToList();
            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + results.Length + " runs");
            Assert.That(one.Sum() / time.Sum(), Is.GreaterThan(0.98f));
            Assert.That(nobody.Count(longest => longest >= AimAlone), Is.LessThanOrEqualTo(start == 6 ? 1 : 0), "runs in which he is alone for long");
            Assert.That(nobody.Max(), Is.LessThan(start == 6 ? AloneOnTheIsland : AimAlone));
            CheckStrip(results);
        }

        /// <summary>
        /// When he takes the prize behind the bridge somebody is there to cheer, also when only one has come over with him: that one waits before the
        /// gate until he is past the Bank key. Before it did, he was alone there in 15 of 300 of these runs. The player is the one of the game: he comes
        /// from the hall and stops nowhere.
        /// </summary>
        [Test]
        public void SomebodyCheersForHisPrize()
        {
            const int ComeIn = 180, Watched = 240;
            var names = new string[Math.Max(40, CrewRuns.Count / 8)];
            Parallel.For(0, names.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, i =>
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = i + 1, Level = 29, Crew = 2, FirstVisits = true });
                game.OpenHall("S0");
                var pilot = new RunPilot(game.Course, game.Dangers, () => game.Tavi.Level) { Yard = YardPlan.StopAndPass, Banks = true, BanksFrom = AreaId.Plaza7 };
                pilot.Begin();
                while (game.Time < 200.0 && game.Rules.Phase != RunPhase.Result && game.Rules.Phase != RunPhase.KnockOut)
                {
                    game.Tick(pilot.Next(game.Tavi.State, game.Danger, GameLoop.Step));
                }

                Assert.That(game.Rules.WasBanked && game.Tavi.State.Area == AreaId.Plaza7, Is.True, "run " + (i + 1) + " ends with the prize");
                int seen = 0;
                for (int step = 0; step < ComeIn + Watched; step++)
                {
                    game.Tick(default);
                    seen += step >= ComeIn && Sees(game) ? 1 : 0;
                }

                names[i] = seen < Watched * 0.9f ? "run " + (i + 1) : null;
            });
            Assert.That(names.Where(name => name != null), Is.Empty, "nobody beside him");
        }

        /// <summary>
        /// The same run later in the same game is the same, step for step: nothing of the last one is left, as one who sits on the island. It is the
        /// next but one, because the sides of the plazas change with every run.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(28)]
        [TestCase(45)]
        public void TheSameRunAgainIsTheSame(int level)
        {
            for (int run = 1; run <= 6; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = level, Crew = 2, StartZone = 7 });
                List<string> first = Play(game, run, level);
                Play(game, run, level);
                List<string> again = Play(game, run, level);
                int differs = Enumerable.Range(0, Math.Min(first.Count, again.Count)).FirstOrDefault(i => first[i] != again[i]);
                Assert.That(again, Is.EqualTo(first), "run " + run + " from step " + differs + " on");
                Assert.That(first.Count, Is.GreaterThan(600));
            }
        }

        // Every co-player who is on the way in every step, until he is nearly over the second stretch: where it is, and whether it sits. Its other states
        // are left out: until its first thought it still has that of its last run.
        private static List<string> Play(GameLoop game, int run, int level)
        {
            game.Progress.runNumber = run - 1;
            game.Progress.openRun = false;
            game.Progress.medals = GearTable.HeadStartFee(7);
            Assert.That(game.StartAt(7), Is.True);
            var steps = new List<string>();
            while (game.Time < 60.0 && !(game.Tavi.State.Area == AreaId.Zone7 && game.Tavi.State.M > 270f))
            {
                game.Tick(LongRunTests.AlongTheLine(game.Course, game.Tavi.State));
                steps.Add(string.Join(" | ", game.Crew.Crew.Select(crew => game.Crew.PlaceOf(crew.Id) == CrewPlace.Away ? "away" : (game.Crew.StateOf(crew.Id) == CrewState.Sit) + " " + crew.Drawn + " " + Rig.Bits(crew.State))));
            }

            return steps;
        }

        // Tavi at a place on solid ground, at the first levels of the list and later ones.
        private static GameLoop Before(AreaId area, float m, int run, out CourseMap road)
        {
            GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = Levels[run - 1], Crew = 2, StartZone = 7 });
            Assert.That(game.StartAt(7), Is.True);
            road = game.Course;
            for (int i = 0; i < 60 * 30 && (game.Tavi.State.Area < area || game.Tavi.State.M < m); i++)
            {
                game.Tick(LongRunTests.AlongTheLine(road, game.Tavi.State));
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(area), "run " + run);
            return game;
        }

        private static TaviBot Bot(GameLoop game, in CrewRunPlan plan)
        {
            return new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = CrewRuns.LastPrize(game.Course), LooksRound = plan.HallWait };
        }

        private static bool Sees(GameLoop game)
        {
            return Enumerable.Range(0, CrewRoster.Count).Any(id => game.Crew.Crew[id].Drawn && CrewSight.InView(game.Tavi.State, game.ViewYaw, game.Crew.Crew[id].State));
        }

        private static List<CrewRunResult> RunsFrom(int start)
        {
            return start == 6 ? Over : Gate;
        }

        // The same runs on the road that ends at the shut gate of plaza 8.
        private static List<CrewRunResult> ShutFrom(int start)
        {
            CourseMap road = Rig.ShutRoad;
            return CrewRuns.PlayAll(Math.Max(112, CrewRuns.Count), index =>
            {
                CrewRunPlan plan = PlanOf(index, start);
                plan.Course = road;
                return plan;
            });
        }

        private static List<string> Broken(IEnumerable<CrewRunResult> runs)
        {
            return runs.SelectMany(run => run.Watch.Problems).Where(Counts).ToList();
        }

        // The strip is checked by its time: a line comes after half a second already, and also from the zone before.
        private static bool Counts(string line)
        {
            return !line.StartsWith("strip:", StringComparison.Ordinal);
        }

        // Nobody in his strip for more than half a second.
        private static void CheckStrip(IEnumerable<CrewWatch> watches)
        {
            CrewWatch worst = watches.OrderByDescending(watch => watch.LongestInStripOnBridge).First();
            Assert.That(worst.LongestInStripOnBridge, Is.LessThan(Long), worst.Name + ", " + worst.InStripOnBridgeAt);
        }

        // The share of his time on the stretches with so many in view.
        private static float View(IEnumerable<CrewRunResult> runs, int count)
        {
            return runs.Sum(run => run.Watch.OnStretch[0, count] + run.Watch.OnStretch[1, count]) / runs.Sum(run => run.Watch.OnStretch[0, 0] + run.Watch.OnStretch[1, 0]);
        }

        private static string Strip(List<CrewRunResult> runs)
        {
            CrewWatch worst = runs.OrderByDescending(run => run.Watch.LongestInStripOnBridge).First().Watch;
            CrewWatch tight = runs.OrderByDescending(run => run.Watch.LongestInsideOnBridge).First().Watch;
            return string.Format(
                "in his strip for {0:F2} s at most ({1}, {2}), longer than 0.5 s in {3}; {4} within 30 m at most; two inside each other for {5:F2} s at most ({6}, {7})",
                worst.LongestInStripOnBridge, worst.Name, worst.InStripOnBridgeAt, runs.Count(run => run.Watch.LongestInStripOnBridge > Long), runs.Max(run => run.Watch.MostNearOnBridge),
                tight.LongestInsideOnBridge, tight.Name, tight.InsideOnBridgeAt);
        }

        private static CrewRunPlan PlanOf(int index, int start)
        {
            return new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                StartZone = start,
                Style = index % 9 == 8 ? TaviStyle.Resting : TaviStyle.Typical,
                Crew = 2,
                HallWait = index % 3,
                Tail = CrewRuns.ChoosesWithin + 2f
            };
        }
    }
}
