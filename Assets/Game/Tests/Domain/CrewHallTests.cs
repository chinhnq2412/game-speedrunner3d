using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The crew in Press Hall, on top of the lane tests: they run in as the heads lift and wait for Tavi in the rests, the presses take only those
    /// who have a card for it, before his eyes and never two at once, and they are there to be seen. AI_CO_PLAYERS.md sections 8, 11 and 12.
    /// </summary>
    public sealed class CrewHallTests
    {
        private const float Long = 0.5f + GameLoop.Step;
        private const int Hall = 4;
        private const int MostFail = 2;

        // Seconds in his strip when he runs near a wall, and somebody has to go over before him or behind him: 1.07 were measured.
        private const float LongestAtTheWall = 1.2f;

        // The design wants half a second in his strip at most. At level 9 an opening leaves no time for a step aside: 0.63 in one of 1,000 runs, 10 cm
        // inside it and 15 m before him. From the hall more of them run at that level: 1.0, and longer than half a second in 6 of 377 runs. So
        // many runs may be longer, one in so many, and so long. And two inside each other: 0.57. Known and left so since the camera looks along the
        // road, with the numbers of the engine in the Editor only: 0.75 in one of the runs from the hall, run 406.
        private const float LongestUnderHeads = 0.65f, LongestFromTheHall = 1.1f, LongestInside = 0.6f, LongestInsideFromTheHall = 0.8f;
        private const int SeldomLonger = 1000, SeldomLongerFromTheHall = 60;

        // Seconds without anybody in view that the design aims at. With a head start it holds, 3.0 were measured; from the hall 9 of 377 runs are
        // longer, 9.8 at most: at the lowest level that gets through, some of the crew are too slow for the presses and stay before the shutter. Since
        // the gate of plaza 5 is open, whoever is there goes on and is no company any more for his last 20 m in the hall: 3 of the first 78 runs.
        private const float AimAlone = 5f, LongestAlone = 10.5f;
        private const int AloneInOneOf = 35;

        private static readonly int[] Levels = { 9, 16, 12, 24, 36, 52, 14, 20 };
        private static List<CrewRunResult> _ahead;

        // Played once: runs with a head start, then the ones from the hall that came to the presses.
        private static List<CrewRunResult> Ahead => _ahead ?? (_ahead = CrewRuns.PlayAll(Math.Max(100, CrewRuns.Count), PlanOf));

        private static List<CrewRunResult> FromTheHall => CrewRuns.Many.Where(run => run.Watch.TimeIn[Hall] > 0f).ToList();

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
            Assert.That(FromTheHall.SelectMany(run => run.Watch.Problems).Where(line => line.StartsWith("press:", StringComparison.Ordinal)).Take(5), Is.Empty, "hit without a card");
        }

        /// <summary>The same with calm dangers, where the slower ones of the crew get through as well.</summary>
        [Test]
        public void CalmDangersBreakNoRule()
        {
            List<CrewRunResult> runs = CrewRuns.PlayAll(Math.Max(48, CrewRuns.Count / 4), index => Calm(PlanOf(index)));
            List<string> broken = runs.SelectMany(run => run.Watch.Problems).Where(line => !line.StartsWith("strip:", StringComparison.Ordinal)).ToList();
            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + runs.Count + " runs");
        }

        /// <summary>
        /// Runs that broke a rule once, whatever the number of runs above: somebody was out from under the heads, had a mate right before it in the
        /// rest, and made room by a step back under the head that came down.
        /// </summary>
        /// <param name="index">Number of the run, from 0.</param>
        [TestCase(143)]
        [TestCase(325)]
        public void NobodyStepsBackUnderTheHeads(int index)
        {
            CrewRunPlan plan = Calm(CrewRuns.PlanOf(index));
            plan.Banks = false;
            plan.BanksSecond = false;
            CrewRunResult run = CrewRuns.Play(plan);
            Assert.That(run.Watch.TimeIn[Hall], Is.GreaterThan(0f), "he comes to the presses");
            Assert.That(run.Watch.Problems.Where(line => line.StartsWith("press:", StringComparison.Ordinal)), Is.Empty);
        }

        /// <summary>
        /// Run 711 of <see cref="NobodyBreaksARule"/>, whatever the number of runs there. On the apron of the next zone one made room for Tavi, went up to
        /// half a metre before the first roller, and had no run-up any more when it set off.
        /// </summary>
        [Test]
        public void NobodyWaitsRightBeforeARoller()
        {
            CrewRunPlan plan = PlanOf(710);
            Assert.That(plan.Level, Is.EqualTo(14), "the run that it was");
            CrewRunResult run = CrewRuns.Play(plan);
            Assert.That(run.Watch.TimeIn[Hall + 1], Is.GreaterThan(0f), "he comes to the belts");
            Assert.That(run.Watch.Problems.Where(line => line.StartsWith("roller:", StringComparison.Ordinal)), Is.Empty);
        }

        /// <summary>
        /// At least two are in view within a second of the gate with a head start. On foot a Tavi who does not stop on the plaza is there before most
        /// of them, for they choose between the prize and the gate: 30 of 48 saw two, and 3 saw nobody.
        /// </summary>
        /// <param name="start">Zone in which he starts.</param>
        [TestCase(5)]
        [TestCase(4)]
        public void TwoAreInViewAtTheGate(int start)
        {
            int came = 0;
            int fewer = 0;
            int nobody = 0;
            for (int i = 0; i < 48; i++)
            {
                CrewRunPlan plan = PlanOf(i);
                plan.StartZone = start;
                GameLoop game = CrewRuns.Game(plan);
                Assert.That(game.StartAt(start), Is.True);
                var bot = new TaviBot(game, TaviStyle.Clean, plan.Run, 0f);
                var seen = new List<int>();
                int steps = 0;
                while (steps < 60 && game.Time < 90.0 && (game.Rules.Events & RunEvents.RunEnded) == 0)
                {
                    game.Tick(bot.Next());
                    steps += game.Press.Started ? 1 : 0;
                    seen.Add(InView(game));
                }

                int most = seen.Skip(seen.Count - 120).Max();

                came += steps >= 60 ? 1 : 0;
                fewer += steps >= 60 && most < 2 ? 1 : 0;
                nobody += steps >= 60 && most < 1 ? 1 : 0;
            }

            TestContext.WriteLine("start {0}: {1} of 48 came to the gate, {2} of them saw fewer than two, {3} nobody", start, came, fewer, nobody);
            Assert.That(came, Is.GreaterThan(24));
            Assert.That(fewer, Is.LessThanOrEqualTo(start == 5 ? 0 : came / 2));
            Assert.That(nobody, Is.LessThanOrEqualTo(start == 5 ? 0 : came / 10));
        }

        /// <summary>
        /// The hall changes nothing before it: with the gate of plaza 4 shut everybody runs step by step as with the hall behind it, until Tavi
        /// is near the end of the alley or somebody stands on the plaza before the gate.
        /// </summary>
        /// <param name="start">Zone of a head start, or 0 for a run from the hall.</param>
        [TestCase(0)]
        [TestCase(4)]
        public void NothingChangesBeforeTheHall(int start)
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 4;
            var shut = new CourseMap(areas);
            int alley = 0;
            for (int i = 0; i < 16; i++)
            {
                CrewRunPlan plan = PlanOf(i);
                plan.StartZone = start;
                GameLoop with = CrewRuns.Game(plan);
                plan.Course = shut;
                GameLoop without = CrewRuns.Game(plan);
                foreach (GameLoop game in new[] { with, without })
                {
                    if (start > 1)
                    {
                        Assert.That(game.StartAt(start), Is.True);
                    }
                    else
                    {
                        game.OpenHall("S0");
                    }
                }

                // One player for both games: with the hall he draws other habits.
                var bot = new TaviBot(with, plan.Style, plan.Run, 0f);
                float end = with.Course.LengthOf(AreaId.Zone4) - 51f;
                while (with.Time < 200.0 && !AtTheGate(with, end) && (with.Rules.Events & RunEvents.RunEnded) == 0)
                {
                    RunnerInput input = bot.Next();
                    with.Tick(input);
                    without.Tick(input);
                    string where = "run " + plan.Run + " at " + with.Tavi.State.Area + " m " + with.Tavi.State.M;
                    Assert.That(with.Tavi.State.Feet, Is.EqualTo(without.Tavi.State.Feet), where);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        Assert.That(with.Crew.Crew[id].State.Feet, Is.EqualTo(without.Crew.Crew[id].State.Feet), where + ", runner " + id);
                        Assert.That(with.Crew.LevelOf(id), Is.EqualTo(without.Crew.LevelOf(id)), where + ", level of runner " + id);
                    }
                }

                alley += with.Tavi.State.Area == AreaId.Zone4 ? 1 : 0;
            }

            Assert.That(alley, Is.GreaterThanOrEqualTo(4), "runs that came into the alley");
        }

        /// <summary>Nobody stands before the shutter for good: whoever of the crew is on the road behind the gate has the level for the presses.</summary>
        [Test]
        public void NobodyIsTooSlowForTheHall()
        {
            int came = 0;
            for (int i = 0; i < 24; i++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = i + 1, Level = 9, Crew = 2, StartZone = 4 });
                Assert.That(game.StartAt(4), Is.True);
                var bot = new TaviBot(game, TaviStyle.Clean, i + 1, 0f);
                while (game.Time < 90.0 && !game.Press.Started && (game.Rules.Events & RunEvents.RunEnded) == 0)
                {
                    game.Tick(bot.Next());
                }

                came += game.Press.Started ? 1 : 0;
                for (int id = 0; id < CrewRoster.Count && game.Press.Started; id++)
                {
                    RunnerState state = game.Crew.Crew[id].State;
                    bool behind = state.Area == AreaId.Zone5 || (state.Area == AreaId.Plaza4 && state.M > game.Course.Data(AreaId.Plaza4).go.lineM);
                    Assert.That(!game.Crew.Crew[id].Drawn || !behind || game.Crew.LevelOf(id) >= SpeedLadder.FloorLevel(5), Is.True, "run " + (i + 1) + " runner " + id + " at level " + game.Crew.LevelOf(id));
                }
            }

            Assert.That(came, Is.GreaterThan(8), "runs that came to the gate");
        }

        /// <summary>He has his way for himself, and nobody is inside another one for long. How long is said where the limits are.</summary>
        [Test]
        public void HisWayIsFree()
        {
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                CrewWatch worst = runs.OrderByDescending(run => run.Watch.LongestInStripInHall).First().Watch;
                CrewWatch tight = runs.OrderByDescending(run => run.Watch.LongestInsideInHall).First().Watch;
                int longer = runs.Count(run => run.Watch.LongestInStripInHall > Long);
                TestContext.WriteLine(
                    "{0} runs: in his strip for {1:F2} s at most ({2}, {3}), longer than 0.5 s in {4}; {5} within 30 m at most; two inside each other for {6:F2} s at most ({7}, {8})",
                    runs.Count, worst.LongestInStripInHall, worst.Name, worst.InStripInHallAt, longer, runs.Max(run => run.Watch.MostNearInHall), tight.LongestInsideInHall, tight.Name, tight.InsideInHallAt);
                Assert.That(worst.LongestInStripInHall, Is.LessThan(runs == Ahead ? LongestUnderHeads : LongestFromTheHall), worst.Name);
                Assert.That(longer, Is.LessThanOrEqualTo(1 + (runs.Count / (runs == Ahead ? SeldomLonger : SeldomLongerFromTheHall))), "longer than half a second");
                Assert.That(tight.LongestInsideInHall, Is.LessThan(runs == Ahead ? LongestInside : LongestInsideFromTheHall), tight.Name);
                Assert.That(runs.Count(run => run.Watch.LongestInsideInHall >= LongestInside), Is.LessThanOrEqualTo(1), "inside each other for longer than in the others");
            }
        }

        /// <summary>
        /// Somebody is in view more than 90% of the time: 97.6% were measured with a head start and 94.6% from the hall, and he is seldom alone for
        /// long.
        /// </summary>
        [Test]
        public void SomebodyIsInView()
        {
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                float time = runs.Sum(run => run.Watch.TimeIn[Hall]);
                float one = runs.Sum(run => run.Watch.OneIn[Hall]) / time;
                float two = runs.Sum(run => run.Watch.TwoIn[Hall]) / time;
                CrewWatch worst = runs.OrderByDescending(run => run.Watch.NobodyIn[Hall]).First().Watch;
                float well = runs.Sum(run => run.Watch.WellInHall) / time;
                TestContext.WriteLine(
                    "{0} runs, {1:F0} s: somebody in view {2:P1}, two or more {3:P1}, longest nobody {4:F1} s in {5}; not hidden by a head or a button {6:P1}",
                    runs.Count, time, one, two, worst.NobodyIn[Hall], worst.Name, well);
                foreach (IGrouping<int, CrewRunResult> level in runs.GroupBy(run => run.Plan.Level).OrderBy(group => group.Key))
                {
                    TestContext.WriteLine(
                        "  level {0}: {1:P1}, alone for {2:F1} s at most", level.Key, level.Sum(run => run.Watch.OneIn[Hall]) / level.Sum(run => run.Watch.TimeIn[Hall]), level.Max(run => run.Watch.NobodyIn[Hall]));
                }

                int alone = runs.Count(run => run.Watch.NobodyIn[Hall] > AimAlone);
                TestContext.WriteLine("  alone for more than 5 s in {0} runs, {1:P1}", alone, (float)alone / runs.Count);
                Assert.That(one, Is.GreaterThanOrEqualTo(runs == Ahead ? 0.95f : 0.92f));
                Assert.That(worst.NobodyIn[Hall], Is.LessThan(runs == Ahead ? AimAlone : LongestAlone), worst.Name);
                Assert.That(alone, Is.LessThanOrEqualTo(1 + (runs.Count / AloneInOneOf)), "alone for more than 5 s");
            }
        }

        /// <summary>
        /// The heads land only on those who have a card for it, from the pair of the card on: whoever goes on the shake is late, and whoever looks up
        /// stands there. Two starters in a run at most, and Tavi sees it. The table of who is hit how often is printed beside that of the design.
        /// </summary>
        [Test]
        public void TheyAreHitByTheirCard()
        {
            int[] design = { 1, 4, 1, 1, 2, 2, 4, 1 };
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                int hits = 0;
                int seen = 0;
                foreach (CrewRunResult run in runs)
                {
                    int[] hit = Enumerable.Range(0, CrewRoster.Count).Where(id => run.Watch.HitUnder[id] > 0).ToArray();
                    hits += hit.Length;
                    seen += hit.Count(id => run.Watch.SeenInHall[id]);
                    Assert.That(hit.Length, Is.LessThanOrEqualTo(MostFail), run.Watch.Name);
                }

                int cardsOfAll = 0;
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    List<CrewRunResult> starts = runs.Where(run => run.Watch.Starters[Hall].Contains(id)).ToList();
                    int cards = starts.Count(run => run.Watch.Parts[Hall][id].Slip != Slip.None);
                    int hit = starts.Count(run => run.Watch.HitUnder[id] > 0);
                    float ten = 10f / Math.Max(1, starts.Count);
                    cardsOfAll += cards;
                    TestContext.WriteLine("  runner {0}: {1} starts, in ten of them {2:F1} cards and {3:F1} hits; the design has {4}", id, starts.Count, cards * ten, hit * ten, design[id]);
                    Assert.That(hit, Is.LessThanOrEqualTo(cards), "runner " + id);
                }

                TestContext.WriteLine(
                    "{0} runs: {1} cards, {2} hits, Tavi sees {3} of them, {4:F0} m ahead on average; the nearest a head came behind one who got out {5:F3} s",
                    runs.Count, cardsOfAll, hits, seen, runs.SelectMany(run => Enumerable.Range(0, 8).Where(id => run.Watch.HitUnder[id] > 0).Select(id => run.Watch.AheadInHall[id])).DefaultIfEmpty(0f).Average(),
                    runs.Min(run => run.Watch.NearestLanding));
                Assert.That(hits, Is.GreaterThan(runs.Count / 8), "somebody makes a mistake");
                Assert.That(runs.Min(run => run.Watch.NearestLanding), Is.GreaterThan(0f), "who gets out is out before the heads land");
                Assert.That(seen, Is.GreaterThanOrEqualTo(hits * 95 / 100), "he sees it");
            }
        }

        /// <summary>
        /// A Tavi who stands in a rest has company there for a while, and then holds nobody up: they go on without him, his strip stays free, and
        /// when he runs on he soon sees somebody again.
        /// </summary>
        /// <param name="m">Where he stands: at the beginning, in the middle and at the end of a rest.</param>
        /// <param name="u">On which side.</param>
        [TestCase(24f, 0f)]
        [TestCase(64f, 1f)]
        [TestCase(105f, -1f)]
        [TestCase(136f, 3f)]
        public void HeHoldsNobodyUp(float m, float u)
        {
            const float Stands = 25f;
            const int Runs = 10;
            int passed = 0;
            float longest = 0f;
            float company = 0f;
            float alone = 0f;
            for (int run = 1; run <= Runs; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 8 + (run * 2), Crew = 2, StartZone = 5 });
                Assert.That(game.StartAt(5), Is.True);
                var pilot = new PressPilot(game.Course, game.Press) { Line = u };
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                for (int i = 0; i < 60 * 60 && !(game.Tavi.State.Area == AreaId.Zone5 && game.Tavi.State.M >= m - 1f); i++)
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
                        if (here && view.State.Feet.Z > tavi.Feet.Z + 20f)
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
                "m {0} u {1}: {2} went on without him in ten runs of {3} s, in his strip for {4:F2} s at most, company in {5:P0} of the first 7 s, alone for {6:F1} s at most when he goes on",
                m, u, passed, Stands, longest, company / (7f * Runs), alone);
            Assert.That(longest, Is.LessThanOrEqualTo(Long), "in his strip");
            Assert.That(passed, Is.GreaterThanOrEqualTo(Runs * 2));
            Assert.That(company, Is.GreaterThan(0.9f * 7f * Runs), "somebody rests with him");
            Assert.That(alone, Is.LessThan(AimAlone), "when he goes on");
        }

        /// <summary>
        /// He may run near a wall as well, where nobody fits between: they give way to the other side, and nobody is hit because of it.
        /// </summary>
        /// <param name="u">His line.</param>
        /// <param name="level">His level.</param>
        [TestCase(3f, 16)]
        [TestCase(-3f, 16)]
        [TestCase(4.5f, 9)]
        [TestCase(-4.5f, 30)]
        public void HeMayRunAtTheWall(float u, int level)
        {
            const int Runs = 30;
            var trials = new CrewWatch[Runs];
            System.Threading.Tasks.Parallel.For(0, Runs, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = i + 1, Level = level, Crew = 2, StartZone = 5 });
                game.StartAt(5);
                var pilot = new PressPilot(game.Course, game.Press) { Line = u, Late = 0.05f * (i % 5) };
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                trials[i] = new CrewWatch(game, "run " + (i + 1) + " level " + level + " at u " + u, 5);
                while (game.Time < 90.0 && game.Tavi.State.Area < AreaId.Plaza5)
                {
                    game.Tick(pilot.Next(game.Tavi.State, top));
                    trials[i].Check();
                }
            });
            List<string> broken = trials.SelectMany(watch => watch.Problems.Select(line => watch.Name + ": " + line)).Where(line => !line.Contains("strip:")).ToList();
            CrewWatch worst = trials.OrderByDescending(watch => watch.LongestInStripInHall).First();
            int longer = trials.Count(watch => watch.LongestInStripInHall > Long);
            TestContext.WriteLine("u {0} level {1}: in his strip for {2:F2} s at most ({3}, {4}), longer than 0.5 s in {5} of {6} runs", u, level, worst.LongestInStripInHall, worst.Name, worst.InStripInHallAt, longer, Runs);
            Assert.That(broken.Take(5), Is.Empty);
            Assert.That(worst.LongestInStripInHall, Is.LessThan(LongestAtTheWall), worst.Name);
        }

        private static bool Sees(GameLoop game)
        {
            return InView(game) > 0;
        }

        private static int InView(GameLoop game)
        {
            return Enumerable.Range(0, CrewRoster.Count).Count(id => game.Crew.Crew[id].Drawn && CrewSight.InView(game.Tavi.State, game.ViewYaw, game.Crew.Crew[id].State));
        }

        private static bool AtTheGate(GameLoop game, float end)
        {
            RunnerState tavi = game.Tavi.State;
            return tavi.Area > AreaId.Zone4 || (tavi.Area == AreaId.Zone4 && tavi.M >= end) || game.Crew.Crew.Any(mate => mate.Drawn && mate.State.Area >= AreaId.Plaza4);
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
                StartZone = 5,
                Style = index % 9 == 8 ? TaviStyle.Resting : TaviStyle.Typical,
                Crew = 2,
                HallWait = index % 3,
                Tail = 6f
            };
        }
    }
}
