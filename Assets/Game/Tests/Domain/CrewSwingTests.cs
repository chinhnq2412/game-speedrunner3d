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
    /// The crew on the road under the bolsters, on top of the lane tests: they go with an opening that is long enough for them, stand in the rests
    /// beside Tavi's line, the bolsters sweep off only those who have a card for it, and they are there to be seen. AI_CO_PLAYERS.md sections 8, 11
    /// and 12.
    /// </summary>
    public sealed class CrewSwingTests
    {
        private const float Long = 0.5f + GameLoop.Step;
        private const int Yard = 7;
        private const int MostFail = 2;
        private const int MostNear = 3;

        // Seconds in his strip: the design wants half a second. Now and then he comes over to the half of one who is under the bolsters with him, and
        // it cannot leave the deck for him: 0.65 s was the longest in 1,000 runs, 0.67 s with calm dangers, and it was longer than half a second in 6
        // of them. One run of 1,000 is out of the row, number 104 with 0.85 s; no other may be.
        private const float LongestInStrip = 0.7f, LongestOnce = 0.9f;
        private const int LongerInOneOf = 150, OnceIn = 1000;

        // Who runs up to the place at his side in the moment in which he stops there needs a little longer: 0.57 s.
        private const float LongestAsHeStops = 0.6f;

        // Two inside each other, as two who stop behind a group make room there: 0.55 s in the longest of 1,000 runs.
        private const float LongestInside = 0.6f;

        // Seconds without anybody in view: the design aims at five. One run of 1,000 is three steps longer, number 327 with 5.05 s.
        private const float AimAlone = 5.1f;

        // The share of the time with somebody in view: the design aims at 90%. The worst level, 52, had 96.8% in 1,000 runs with the gate behind shut,
        // and has 96.0% with the road open.
        private const float LeastView = 0.94f;

        private static readonly int[] Levels = { 36, 29, 44, 32, 60, 40, 30, 52 };
        private static List<CrewRunResult> _ahead;

        // Played once: runs with a head start.
        private static List<CrewRunResult> Ahead => _ahead ?? (_ahead = CrewRuns.PlayAll(Math.Max(100, CrewRuns.Count), PlanOf));

        /// <summary>
        /// Every rule of the other zones holds here as well: nobody is swept off without a card or stands under the bolsters, appears or goes in the
        /// picture, or makes its mistake before Tavi's eyes while another one does. The time in his strip is counted in the next test.
        /// </summary>
        [Test]
        public void NobodyBreaksARule()
        {
            List<string> broken = Broken(Ahead.Select(run => run.Watch));
            foreach (IGrouping<string, string> rule in broken.GroupBy(line => line.Substring(0, line.IndexOf(':'))))
            {
                TestContext.WriteLine("  {0}: {1}, first {2}", rule.Key, rule.Count(), rule.First());
            }

            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + Ahead.Count + " runs");
        }

        /// <summary>The same with calm dangers, where the bolsters are slower and the way is open for longer.</summary>
        [Test]
        public void CalmDangersBreakNoRule()
        {
            List<CrewRunResult> runs = CrewRuns.PlayAll(Math.Max(48, CrewRuns.Count / 4), index => Calm(PlanOf(index)));
            List<string> broken = Broken(runs.Select(run => run.Watch));
            CrewWatch worst = runs.OrderByDescending(run => run.Watch.LongestInStripInYard).First().Watch;
            float view = runs.Sum(run => run.Watch.OneIn[Yard]) / runs.Sum(run => run.Watch.TimeIn[Yard]);
            TestContext.WriteLine(
                "{0} runs: in his strip for {1:F2} s at most ({2}, {3}), somebody in view {4:P1}, alone for {5:F1} s at most", runs.Count, worst.LongestInStripInYard, worst.Name,
                worst.InStripInYardAt, view, runs.Max(run => run.Watch.NobodyIn[Yard]));
            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + runs.Count + " runs");
            Assert.That(worst.LongestInStripInYard, Is.LessThan(LongestInStrip), worst.Name);
            Assert.That(view, Is.GreaterThanOrEqualTo(LeastView));
        }

        /// <summary>
        /// Nobody is in Tavi's strip for more than half a second but in few runs, at most three are on the narrow road near him, and nobody is inside
        /// another one for long.
        /// </summary>
        [Test]
        public void HisWayIsFree()
        {
            CrewWatch worst = Ahead.OrderByDescending(run => run.Watch.LongestInStripInYard).First().Watch;
            CrewWatch tight = Ahead.OrderByDescending(run => run.Watch.LongestInsideInYard).First().Watch;
            int longer = Ahead.Count(run => run.Watch.LongestInStripInYard > Long);
            int near = Ahead.Max(run => run.Watch.MostNearInYard);
            TestContext.WriteLine(
                "{0} runs: in his strip for {1:F2} s at most ({2}, {3}), longer than 0.5 s in {4}; {5} within 30 m at most; {6} drawn at most; two inside each other for {7:F2} s at most ({8}, {9})",
                Ahead.Count, worst.LongestInStripInYard, worst.Name, worst.InStripInYardAt, longer, near, Ahead.Max(run => run.Watch.MostDrawn), tight.LongestInsideInYard, tight.Name, tight.InsideInYardAt);
            foreach (CrewRunResult run in Ahead.OrderByDescending(one => one.Watch.LongestInStripInYard).Skip(1).Take(4))
            {
                TestContext.WriteLine("  then {0:F2} s in {1}, {2}", run.Watch.LongestInStripInYard, run.Watch.Name, run.Watch.InStripInYardAt);
            }

            double share = Ahead.Count / (double)LongerInOneOf;
            int once = (Ahead.Count + OnceIn - 1) / OnceIn;
            Assert.That(worst.LongestInStripInYard, Is.LessThan(LongestOnce), worst.Name);
            Assert.That(Ahead.Count(run => run.Watch.LongestInStripInYard >= LongestInStrip), Is.LessThanOrEqualTo(once), "longer than nearly all others");
            Assert.That(longer, Is.LessThanOrEqualTo(share + (2.0 * Math.Sqrt(share))), "longer than half a second");
            Assert.That(near, Is.LessThanOrEqualTo(MostNear));
            Assert.That(tight.LongestInsideInYard, Is.LessThan(LongestInside), tight.Name);
        }

        /// <summary>Somebody is in view more than 90% of the time, at every level, and Tavi is never alone for long.</summary>
        [Test]
        public void SomebodyIsInView()
        {
            float time = Ahead.Sum(run => run.Watch.TimeIn[Yard]);
            CrewWatch worst = Ahead.OrderByDescending(run => run.Watch.NobodyIn[Yard]).First().Watch;
            TestContext.WriteLine(
                "{0} runs, {1:F0} s: somebody in view {2:P1}, two or more {3:P1}, longest nobody {4:F1} s in {5}", Ahead.Count, time, Ahead.Sum(run => run.Watch.OneIn[Yard]) / time,
                Ahead.Sum(run => run.Watch.TwoIn[Yard]) / time, worst.NobodyIn[Yard], worst.Name);
            foreach (IGrouping<int, CrewRunResult> level in Ahead.GroupBy(run => run.Plan.Level).OrderBy(group => group.Key))
            {
                float one = level.Sum(run => run.Watch.OneIn[Yard]) / level.Sum(run => run.Watch.TimeIn[Yard]);
                TestContext.WriteLine("  level {0}: {1:P1}, alone for {2:F1} s at most", level.Key, one, level.Max(run => run.Watch.NobodyIn[Yard]));
                Assert.That(one, Is.GreaterThanOrEqualTo(LeastView), "level " + level.Key);
            }

            Assert.That(worst.NobodyIn[Yard], Is.LessThan(AimAlone), worst.Name);
        }

        /// <summary>
        /// The bolsters take only those who have a card for it, from the group on the card on: one goes too early, or stops there and looks up. Two
        /// starters in a run at most, and Tavi sees it. The table of who is swept off how often is printed beside that of the design.
        /// </summary>
        [Test]
        public void TheyAreSweptByTheirCard()
        {
            int[] design = { 1, 4, 1, 2, 2, 2, 4, 1 };
            int cardsOfAll = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                List<CrewRunResult> starts = Ahead.Where(run => run.Watch.Starters[Yard].Contains(id)).ToList();
                int cards = starts.Count(run => run.Watch.Parts[Yard][id].Slip != Slip.None);
                int swept = starts.Count(run => run.Watch.SweptUnder[id] > 0);
                float ten = 10f / Math.Max(1, starts.Count);
                cardsOfAll += cards;
                TestContext.WriteLine("  runner {0}: {1} starts, in ten of them {2:F1} cards and {3:F1} times swept off; the design has {4}", id, starts.Count, cards * ten, swept * ten, design[id]);
                Assert.That(swept, Is.LessThanOrEqualTo(cards), "runner " + id);
            }

            Assert.That(Ahead.Max(run => run.Watch.SweptUnder.Count(group => group > 0)), Is.LessThanOrEqualTo(MostFail));
            Assert.That(Ahead.SelectMany(run => run.Watch.SweptUnder).Where(group => group > 0), Has.All.GreaterThanOrEqualTo(3), "the first two teach it");
            int all = Ahead.Sum(run => run.Watch.SweptUnder.Count(group => group > 0));
            int seen = Ahead.Sum(run => Enumerable.Range(0, CrewRoster.Count).Count(id => run.Watch.SweptUnder[id] > 0 && run.Watch.SeenInYard[id]));
            TestContext.WriteLine(
                "{0} runs: {1} cards, {2} swept off, Tavi sees {3} of them, {4:F0} m ahead on average", Ahead.Count, cardsOfAll, all, seen,
                Ahead.SelectMany(run => Enumerable.Range(0, CrewRoster.Count).Where(id => run.Watch.SweptUnder[id] > 0).Select(id => run.Watch.AheadInYard[id])).DefaultIfEmpty(0f).Average());
            Assert.That(all, Is.GreaterThan(Ahead.Count / 8), "somebody makes a mistake");
            Assert.That(seen, Is.GreaterThanOrEqualTo(all * 95 / 100), "he sees it");
        }

        /// <summary>
        /// A free return of the Safety bar takes nobody else along: while Tavi is out the crew runs on under the bolsters, and they swing on at the cut.
        /// Nobody breaks another rule either: who was a position only far behind him, and is before him now, stays hidden until he cannot see it.
        /// </summary>
        [Test]
        public void HisFreeReturnSweepsNobodyOff()
        {
            int count = Math.Max(100, CrewRuns.Count);
            var trials = new CrewWatch[count];
            var under = new int[count];
            var hidden = new int[count];
            var crowd = new float[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                CrewRunPlan plan = PlanOf(i);
                plan.SafetyBar = true;
                plan.CalmDangers = i % 5 == 4;
                GameLoop game = CrewRuns.Game(plan);
                game.StartAt(8);
                SwingData swing = game.Course.Data(AreaId.Zone8).swing;
                SwingPilot pilot = Pilot(game);
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                float line = ((i % 9) - 4) * 0.25f;
                float stops = swing.groups[i / Levels.Length % swing.groups.Length].from + 4f;
                trials[i] = new CrewWatch(game, "run " + (i + 1) + " level " + plan.Level + " stops at m " + stops, 8);
                bool back = false;
                float since = 0f;
                while (game.Time < 200.0 && game.Tavi.State.Area < AreaId.Plaza8 && game.Rules.Phase != RunPhase.Result)
                {
                    // Under this group he stands until it gets him.
                    bool stands = game.Rules.Phase != RunPhase.Zone || (!back && game.Tavi.State.M > stops);
                    if (game.Rules.Phase != RunPhase.Zone)
                    {
                        pilot.Begin();
                    }

                    float crowded = trials[i].TooManyInYard;
                    game.Tick(stands ? default(RunnerInput) : OnLine(pilot, game.Tavi.State, top, line));
                    trials[i].Check();
                    since += back ? GameLoop.Step : 0f;
                    crowd[i] = back && trials[i].TooManyInYard > crowded ? since : crowd[i];
                    if ((game.Rules.Events & RunEvents.FreeReturn) != 0)
                    {
                        back = true;
                        under[i] = Enumerable.Range(0, CrewRoster.Count).Count(id => game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Area == AreaId.Zone8
                            && game.Crew.Crew[id].State.Mode == RunnerMode.Run && SwingClock.GroupAt(swing, game.Crew.Crew[id].State.M) >= 0);
                        hidden[i] = Enumerable.Range(0, CrewRoster.Count).Count(id => game.Crew.PlaceOf(id) != CrewPlace.Away && !game.Crew.Crew[id].Drawn
                            && CrewSight.InView(game.Tavi.State, game.ViewYaw, game.Crew.Crew[id].State));
                    }
                }
            });

            // While he lies there nobody asks for his way, and he comes back among those who went in meanwhile. So four near him are counted apart.
            List<string> broken = Broken(trials).Where(text => !text.StartsWith("near:", StringComparison.Ordinal)).ToList();
            List<string> swept = broken.Where(text => text.StartsWith("bolster:", StringComparison.Ordinal)).ToList();
            TestContext.WriteLine(
                "{0} runs, {1} free returns, in {2} of them somebody of the crew is under the bolsters at the cut, in {3} a hidden one is before him then, {4} swept off without a card, {5} rules broken, in {6} four are near him, for {7:F1} s after the cut at most",
                count, trials.Sum(watch => watch.FreeReturns), under.Count(one => one > 0), hidden.Count(one => one > 0), swept.Count, broken.Count,
                crowd.Count(one => one > 0f), crowd.Max());
            Assert.That(trials.Sum(watch => watch.FreeReturns), Is.EqualTo(count));

            // It was so in 972 of 1,000 runs. With bolsters that begin anew at the cut 627 were swept off in 200 runs.
            Assert.That(under.Count(one => one > 0), Is.GreaterThan(count * 3 / 4), "somebody runs there at the cut");

            // It was so in 143 of 1,000 runs, and in 146 with 32 bits.
            Assert.That(hidden.Count(one => one > 0), Is.GreaterThan(count / 20), "somebody hidden is before him");
            Assert.That(broken.Take(5), Is.Empty);

            // It was so in 44 of 1,000 runs: in 43 within 2.7 s after the cut, and in one later on.
            Assert.That(crowd.Count(one => one > 3f), Is.LessThanOrEqualTo(Math.Max(1, count / 500)), "four are near him 3 s after the cut");
        }

        /// <summary>
        /// A later run in the same game goes like the first one with the same number: nobody remembers which half it ran on. With each start the crew
        /// of the next zone change sides, so the third run is the one to compare.
        /// </summary>
        [Test]
        public void ALaterRunIsLikeTheFirst()
        {
            for (int index = 0; index < 8; index++)
            {
                CrewRunPlan plan = PlanOf(index);
                GameLoop game = CrewRuns.Game(plan);
                List<string> first = PlayOnce(game, plan);
                List<string> later = first;
                for (int again = 0; again < 2; again++)
                {
                    game.Progress.level = plan.Level;
                    game.Progress.runNumber = plan.Run - 1;
                    game.Progress.medals = GearTable.HeadStartFee(8);
                    game.Progress.openRun = false;
                    game.Crew.BeginAnew(true);
                    later = PlayOnce(game, plan);
                }

                int same = first.Zip(later, (a, b) => a == b).TakeWhile(equal => equal).Count();
                Assert.That(same == first.Count && same == later.Count, Is.True, "run " + plan.Run + " differs from step " + same + " on");
            }
        }

        /// <summary>
        /// A Tavi who stands in a rest or on the deck between two groups has company there for a while, and then holds nobody up: they go on without
        /// him, his strip stays free, and when he runs on he soon sees somebody again.
        /// </summary>
        /// <param name="m">Where he stands.</param>
        /// <param name="line">How far beside the middle.</param>
        [TestCase(4f, 0f)]
        [TestCase(26f, 0f)]
        [TestCase(26f, 0.8f)]
        [TestCase(36f, 1f)]
        [TestCase(76f, 0f)]
        [TestCase(118f, -1f)]
        [TestCase(198f, 0.5f)]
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
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 28 + (run * 2), Crew = 2, StartZone = 8 });
                Assert.That(game.StartAt(8), Is.True);
                SwingPilot pilot = Pilot(game);
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                for (int i = 0; i < 60 * 60 && game.Tavi.State.M < m; i++)
                {
                    game.Tick(OnLine(pilot, game.Tavi.State, top, line));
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
                pilot.Begin();
                double goes = game.Time;
                while (!Sees(game) && game.Time < goes + 20.0 && game.Tavi.State.Mode == RunnerMode.Run)
                {
                    game.Tick(OnLine(pilot, game.Tavi.State, top, line));
                }

                alone = Math.Max(alone, (float)(game.Time - goes));
            }

            TestContext.WriteLine(
                "m {0} line {1}: {2} went on without him in ten runs of {3} s, in his strip for {4:F2} s at most, company in {5:P0} of the first 7 s, alone for {6:F1} s at most when he goes on",
                m, line, passed, Stands, longest, company / (7f * Runs), alone);
            Assert.That(longest, Is.LessThanOrEqualTo(LongestAsHeStops), "in his strip");

            // 17 were measured beside the line 1 in the first rest, 21 on the open deck, where those behind the gate wait first, 40 to 50 else.
            Assert.That(passed, Is.GreaterThanOrEqualTo(Runs * 3 / 2));
            Assert.That(company, Is.GreaterThan(0.9f * 7f * Runs), "somebody rests with him");
            Assert.That(alone, Is.LessThan(AimAlone), "when he goes on");
        }

        /// <summary>
        /// He may run beside the middle all the way, as far as the bolsters let him: they take the other half, and nobody is swept off because of it.
        /// </summary>
        /// <param name="line">His line.</param>
        /// <param name="level">His level.</param>
        [TestCase(1f, 36)]
        [TestCase(-1f, 36)]
        [TestCase(0.5f, 29)]
        [TestCase(-1.2f, 44)]
        [TestCase(1.2f, 60)]
        public void HeMayKeepHisLine(float line, int level)
        {
            CrewWatch[] trials = PlayWith(30, level, "on the line " + line, _ => line, null);
            CrewWatch worst = trials.OrderByDescending(watch => watch.LongestInStripInYard).First();
            int longer = trials.Count(watch => watch.LongestInStripInYard > Long);
            TestContext.WriteLine("line {0} level {1}: in his strip for {2:F2} s at most ({3}, {4}), longer than 0.5 s in {5} of {6} runs", line, level, worst.LongestInStripInYard, worst.Name, worst.InStripInYardAt, longer, trials.Length);
            Assert.That(Broken(trials).Take(5), Is.Empty);
            Assert.That(worst.LongestInStripInYard, Is.LessThan(LongestInStrip), worst.Name);
        }

        /// <summary>
        /// He rests for a while in each rest, each time for another time. Whoever keeps its place before him goes with the openings all the same: only
        /// the cards are swept off.
        /// </summary>
        /// <param name="level">His level.</param>
        [TestCase(29)]
        [TestCase(36)]
        [TestCase(60)]
        public void WhileHeRestsOnlyTheCardsAreSwept(int level)
        {
            CrewWatch[] trials = PlayWith(Math.Max(40, CrewRuns.Count / 5), level, "with rests", i => ((i % 9) - 4) * 0.25f, i => 1f + ((i * 13) % 17));
            List<string> broken = Broken(trials);
            TestContext.WriteLine("level {0}: {1} swept off in {2} runs, {3} rules broken", level, trials.Sum(watch => watch.SweptUnder.Count(group => group > 0)), trials.Length, broken.Count);
            Assert.That(broken.Take(5), Is.Empty);
        }

        // Through the whole zone on a line of its own, with a rest of so many seconds in every rest between two groups.
        private static CrewWatch[] PlayWith(int count, int level, string how, Func<int, float> line, Func<int, float> rests)
        {
            var trials = new CrewWatch[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = i + 1, Level = level, Crew = 2, StartZone = 8 });
                game.StartAt(8);
                SwingData swing = game.Course.Data(AreaId.Zone8).swing;
                SwingPilot pilot = Pilot(game);
                float top = SpeedLadder.TopSpeed(game.Tavi.Level);
                trials[i] = new CrewWatch(game, "run " + (i + 1) + " level " + level + " " + how, 8);
                float wait = 0f;
                int next = 0;
                while (game.Time < 200.0 && game.Tavi.State.Area < AreaId.Plaza8)
                {
                    RunnerState tavi = game.Tavi.State;
                    if (rests != null && next + 1 < swing.groups.Length && tavi.M > swing.groups[next].to + 4f)
                    {
                        wait = rests((i * 5) + next);
                        next++;
                        pilot.Begin();
                    }

                    wait -= GameLoop.Step;
                    game.Tick(wait > 0f ? default(RunnerInput) : OnLine(pilot, tavi, top, line(i)));
                    trials[i].Check();
                }
            });
            return trials;
        }

        private static List<string> PlayOnce(GameLoop game, in CrewRunPlan plan)
        {
            Assert.That(game.StartAt(8), Is.True);
            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = AreaId.Plaza8, LooksRound = plan.HallWait };
            var steps = new List<string>();
            while (game.Time < 60.0 && game.Tavi.State.Area < AreaId.Plaza8)
            {
                game.Tick(bot.Next());
                steps.Add(string.Concat(game.Crew.Crew.Select(view => Rig.Bits(view.State))));
            }

            return steps;
        }

        private static List<string> Broken(IEnumerable<CrewWatch> watches)
        {
            return watches.SelectMany(watch => watch.Problems.Select(text => text + " [" + watch.Name + "]")).Where(text => !text.StartsWith("strip:", StringComparison.Ordinal)).ToList();
        }

        private static SwingPilot Pilot(GameLoop game)
        {
            return new SwingPilot(game.Course.Data(AreaId.Zone8).swing, game.Swing);
        }

        // The pilot runs along the middle: it is told that the middle lies beside it.
        private static RunnerInput OnLine(SwingPilot pilot, RunnerState tavi, float top, float line)
        {
            tavi.U -= line;
            return pilot.Next(tavi, top);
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
                StartZone = 8,
                Style = index % 9 == 8 ? TaviStyle.Resting : TaviStyle.Typical,
                Crew = 2,
                HallWait = index % 3,
                Tail = 6f
            };
        }
    }
}
