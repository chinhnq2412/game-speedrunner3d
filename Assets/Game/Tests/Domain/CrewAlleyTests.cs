using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The co-players in the wind of Gust Alley: seeded runs that begin with a head start there, at eight levels, and those of
    /// <see cref="CrewRuns.Many"/> that come through all four zones. AI_CO_PLAYERS.md sections 4, 6 and 8, LEVEL_DESIGN.md 4.4.
    /// </summary>
    public sealed class CrewAlleyTests
    {
        private const float Long = 0.5f + GameLoop.Step;
        private const int Alley = 3;
        private const int MostNear = 3;
        private const int MostFail = 2;

        // Seconds that somebody may be in Tavi's strip on the plaza behind the alley, as on the others.
        private const float LongestOnPlaza = 2f;

        // Seconds that somebody may lean in one place on an open column while Tavi stands. In the trials of CrewLaneTests it is one more.
        private const float LongestOnDeck = 5f;

        // Seconds without anybody in view: the aim of the design, and what was measured with a small margin, after a head start and in runs from the
        // hall. There he comes over the crest with everybody around him or behind him. Whoever he has passed there begins a new run after 10 s and
        // its way from the gate at the earliest, and until then no hut has anybody to send out.
        private const float AimAlone = 5f, LongestAhead = 9f, LongestFromTheHall = 20f;

        private static readonly int[] Levels = { 8, 12, 17, 26, 34, 52, 5, 20 };
        private static List<CrewRunResult> _ahead;

        // Played once: runs with a head start, then the ones from the hall that came to the alley.
        private static List<CrewRunResult> Ahead => _ahead ?? (_ahead = CrewRuns.PlayAll(Math.Max(100, CrewRuns.Count), PlanOf));

        private static List<CrewRunResult> FromTheHall => CrewRuns.Many.Where(run => run.Watch.TimeIn[Alley] > 0f).ToList();

        /// <summary>
        /// Every rule of the other zones holds here as well: nobody falls without a card, stands before a doorway where another one comes out,
        /// appears or goes in the picture, is one too many near Tavi, or makes its mistake before his eyes while another one does. The time in his
        /// strip is counted in the next test.
        /// </summary>
        [Test]
        public void NobodyBreaksARule()
        {
            List<string> broken = Ahead.SelectMany(run => run.Watch.Problems).Where(line => !line.StartsWith("strip:", StringComparison.Ordinal)).ToList();
            Assert.That(broken.Take(5), Is.Empty, broken.Count + " in " + Ahead.Count + " runs");
            List<CrewRunResult> two = FromTheHall.Where(run => run.Watch.TwoFailInAlley > 0f).ToList();
            Assert.That(two.Select(run => run.Watch.Name).Take(5), Is.Empty, "two make their mistake at the same time, in " + two.Count + " runs from the hall");
        }

        /// <summary>
        /// A run that broke a rule once, whatever the number of runs above, and only with the numbers of the phone: two went over the edge in the
        /// same gust, 0.4 s apart.
        /// </summary>
        [Test]
        public void TwoNeverFailTogether()
        {
            CrewRunResult run = CrewRuns.Play(CrewRuns.PlanOf(412));
            Assert.That(run.Watch.TimeIn[Alley], Is.GreaterThan(0f), run.Watch.Name);
            Assert.That(run.Watch.TwoFailInAlley, Is.EqualTo(0f), run.Watch.Name);
        }

        /// <summary>
        /// Nobody is in Tavi's strip for more than half a second in the alley, three at most are within 30 m of him, and nobody is inside another
        /// one for long. On plaza 4 somebody walks past the key as on every plaza: there it may be longer, once in a hundred runs, but no 2 s.
        /// </summary>
        [Test]
        public void HisWayIsFree()
        {
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                CrewWatch worst = runs.OrderByDescending(run => run.Watch.LongestInStripInAlley).First().Watch;
                CrewWatch behind = runs.OrderByDescending(run => run.Watch.LongestInStripBehindAlley).First().Watch;
                CrewWatch tight = runs.OrderByDescending(run => run.Watch.LongestInsideInAlley).First().Watch;
                int longer = runs.Count(run => run.Watch.LongestInStripInAlley > Long);
                int walked = runs.Count(run => run.Watch.LongestInStripBehindAlley > Long);
                int near = runs.Max(run => run.Watch.MostNearInAlley);
                string numbers = string.Format(
                    "{0} runs: in his strip in the alley for {1:F2} s at most ({2}, {3}), longer than 0.5 s in {4}; on plaza 4 for {5:F2} s ({6}, {7}), longer in {8}",
                    runs.Count, worst.LongestInStripInAlley, worst.Name, worst.InStripInAlleyAt, longer, behind.LongestInStripBehindAlley, behind.Name, behind.InStripBehindAlleyAt, walked);
                TestContext.WriteLine(numbers);
                numbers = string.Format("{0} within 30 m at most; two inside each other for {1:F2} s at most ({2}, {3})", near, tight.LongestInsideInAlley, tight.Name, tight.InsideInAlleyAt);
                TestContext.WriteLine(numbers);
                Assert.That(worst.LongestInStripInAlley, Is.LessThanOrEqualTo(Long), worst.Name);
                Assert.That(walked, Is.LessThanOrEqualTo(1 + (runs.Count / 100)), behind.Name);
                Assert.That(behind.LongestInStripBehindAlley, Is.LessThan(LongestOnPlaza), behind.Name);
                Assert.That(near, Is.LessThanOrEqualTo(MostNear), numbers);
                Assert.That(tight.LongestInsideInAlley, Is.LessThan(0.8f), numbers);
            }
        }

        /// <summary>
        /// Somebody is in view 90% of the time. The limit is one point below, because samples differ by that much. Whoever passes the first ones
        /// is alone until somebody can come out of a hut that he does not see.
        /// </summary>
        [Test]
        public void SomebodyIsInView()
        {
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                float time = runs.Sum(run => run.Watch.TimeIn[Alley]);
                float one = runs.Sum(run => run.Watch.OneIn[Alley]) / time;
                float two = runs.Sum(run => run.Watch.TwoIn[Alley]) / time;
                CrewWatch worst = runs.OrderByDescending(run => run.Watch.NobodyIn[Alley]).First().Watch;
                TestContext.WriteLine("{0} runs, {1:F0} s: somebody in view {2:P1}, two or more {3:P1}, longest nobody {4:F1} s in {5}", runs.Count, time, one, two, worst.NobodyIn[Alley], worst.Name);
                foreach (IGrouping<int, CrewRunResult> level in runs.GroupBy(run => run.Plan.Level).OrderBy(group => group.Key))
                {
                    TestContext.WriteLine("  level {0}: {1:P1}", level.Key, level.Sum(run => run.Watch.OneIn[Alley]) / level.Sum(run => run.Watch.TimeIn[Alley]));
                }

                bool ahead = runs == Ahead;
                int alone = runs.Count(run => run.Watch.NobodyIn[Alley] > AimAlone);
                TestContext.WriteLine("  alone for more than 5 s in {0} runs, {1:P1}", alone, (float)alone / runs.Count);
                Assert.That(one, Is.GreaterThanOrEqualTo(ahead || runs.Count > 200 ? 0.89f : 0.86f));
                Assert.That(alone, Is.LessThanOrEqualTo(2 + (runs.Count / (ahead ? 15 : 5))), "runs in which he is alone for more than 5 s");
                Assert.That(worst.NobodyIn[Alley], Is.LessThan(ahead ? LongestAhead : LongestFromTheHall), worst.Name);
            }
        }

        /// <summary>
        /// The wind takes only those who have a card for it, from the column of the card on: whoever waves there forgets to lean, and whoever
        /// weaves ends over the edge. Two starters fall in a run at most, and Tavi sees nearly every fall. The table of who falls how often
        /// is printed beside that of the design.
        /// </summary>
        [Test]
        public void TheyFallByTheirCard()
        {
            int[] design = { 1, 4, 1, 3, 2, 2, 3, 1 };
            foreach (List<CrewRunResult> runs in new[] { Ahead, FromTheHall })
            {
                int falls = 0;
                int seen = 0;
                foreach (CrewRunResult run in runs)
                {
                    int[] fell = Enumerable.Range(0, CrewRoster.Count).Where(id => run.Watch.FellInColumn[id] > 0).ToArray();
                    foreach (int id in fell)
                    {
                        CrewPart part = run.Watch.Parts[Alley][id];
                        string who = run.Watch.Name + " runner " + id + " column " + run.Watch.FellInColumn[id] + ", card " + part.Slip + " at " + part.SlipAt;
                        Assert.That(part.Slip == Slip.Wave || part.Slip == Slip.Weave, Is.True, who);
                        Assert.That(run.Watch.FellInColumn[id], Is.GreaterThanOrEqualTo(part.SlipAt).And.GreaterThan(3), who);
                        falls++;
                        seen += run.Watch.SeenInAlley[id] ? 1 : 0;
                    }

                    Assert.That(fell.Length, Is.LessThanOrEqualTo(MostFail), run.Watch.Name);
                }

                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    List<CrewRunResult> starts = runs.Where(run => run.Watch.Starters[Alley].Contains(id)).ToList();
                    int cards = starts.Count(run => run.Watch.Parts[Alley][id].Slip != Slip.None);
                    int fell = starts.Count(run => run.Watch.FellInColumn[id] > 0);
                    float ten = 10f / Math.Max(1, starts.Count);
                    TestContext.WriteLine("  runner {0}: {1} starts, in ten of them {2:F1} cards and {3:F1} falls; the design has {4}", id, starts.Count, cards * ten, fell * ten, design[id]);
                    Assert.That(fell, Is.LessThanOrEqualTo(cards), "runner " + id);
                }

                TestContext.WriteLine("{0} runs: {1} falls, Tavi sees {2} of them", runs.Count, falls, seen);
                Assert.That(falls, Is.GreaterThan(runs.Count / 8), "somebody makes a mistake");
                Assert.That(seen, Is.GreaterThanOrEqualTo(falls * 85 / 100), "he sees it");
            }
        }

        /// <summary>
        /// A Tavi who stops, in a pocket or between two fans in the calm, holds nobody up: whoever is behind him goes past, his strip stays
        /// free meanwhile, and nobody waits out on an open column.
        /// </summary>
        /// <param name="m">Where he stops.</param>
        /// <param name="u">On which side.</param>
        [TestCase(54f, 0f)]
        [TestCase(71f, 1f)]
        [TestCase(108f, -1f)]
        [TestCase(126f, 0.4f)]
        public void NobodyWaitsBehindHimForEver(float m, float u)
        {
            const float Stands = 25f;
            int passed = 0;
            float longest = 0f;
            for (int run = 1; run <= 10; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 6 + run, Crew = 2, StartZone = 4 });
                Assert.That(game.StartAt(4), Is.True);
                RunTo(game, m, u);
                double from = game.Time;
                var behind = new HashSet<int>();
                var past = new HashSet<int>();
                var inStrip = new float[CrewRoster.Count];
                var onDeck = new float[CrewRoster.Count];
                while (game.Time < from + Stands)
                {
                    game.Tick(default);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        CrewView view = game.Crew.Crew[id];
                        bool here = view.Drawn && view.State.Grounded && view.State.Area == AreaId.Zone4;
                        bool still = Math.Abs(view.State.Velocity.Z) < 0.3f && game.Wind.ColumnAt(view.State.M) >= 2;
                        inStrip[id] = here && CrewSight.InStrip(game.Tavi.State, view.State, game.Course) ? inStrip[id] + GameLoop.Step : 0f;
                        onDeck[id] = here && still ? onDeck[id] + GameLoop.Step : 0f;
                        longest = Math.Max(longest, onDeck[id]);
                        string who = "run " + run + " runner " + id + " at m " + view.State.M + " u " + view.State.U + " after " + (game.Time - from) + " s";
                        Assert.That(inStrip[id], Is.LessThanOrEqualTo(1f), "in his strip, " + who);
                        Assert.That(onDeck[id], Is.LessThan(LongestOnDeck), "stands on the open deck, " + who);
                        if (IsBehind(game, id))
                        {
                            behind.Add(id);
                        }
                        else if (here && behind.Contains(id))
                        {
                            past.Add(id);
                        }
                    }
                }

                passed += past.Count;
            }

            TestContext.WriteLine("m {0} u {1}: {2} went past him in ten runs of {3} s, in one place on an open column for {4:F1} s at most", m, u, passed, Stands, longest);
            Assert.That(passed, Is.GreaterThanOrEqualTo(10));
        }

        private static bool IsBehind(GameLoop game, int id)
        {
            return game.Crew.PlaceOf(id) == CrewPlace.Road && game.Crew.Crew[id].State.Feet.Z < game.Tavi.State.Feet.Z;
        }

        // Leans through every gust, so that he is there soon, and then stands.
        private static void RunTo(GameLoop game, float m, float u)
        {
            WindData wind = game.Course.Data(AreaId.Zone4).wind;
            for (int i = 0; i < 60 * 60 && !(game.Tavi.State.Area == AreaId.Zone4 && game.Tavi.State.M >= m); i++)
            {
                RunnerState tavi = game.Tavi.State;
                float side = tavi.Area == AreaId.Zone4 ? -(u - tavi.U) : 0f;
                RunnerInput wish = Rig.Push((float)(Math.Atan2(side, 2.0) * 180.0 / Math.PI));
                game.Tick(WindLean.Against(wish, tavi.Area == AreaId.Zone4 ? WindLean.Drift(wind, game.Danger, tavi.M, tavi.Velocity.Z, 0.08f) : 0f, SpeedLadder.TopSpeed(game.Tavi.Level)));
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Zone4));
            Assert.That(game.Tavi.State.Mode, Is.EqualTo(RunnerMode.Run), "he got there");
        }

        private static CrewRunPlan PlanOf(int index)
        {
            return new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                StartZone = 4,
                Style = index % 9 == 8 ? TaviStyle.Resting : TaviStyle.Typical,
                Crew = 2,
                HallWait = index % 3,
                Tail = 6f
            };
        }
    }
}
