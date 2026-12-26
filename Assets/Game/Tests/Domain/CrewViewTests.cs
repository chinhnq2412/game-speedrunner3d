using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>F5 and F6 of UNITY_PLAN.md 5.5, the first two visits of F9 and the arrivals of F10: what the player gets to see.</summary>
    public sealed class CrewViewTests
    {
        private const int Runs = 20;
        private const float Moves = 0.6f;

        /// <summary>
        /// F5: twenty runs of zone 1 at level 1: somebody is in view for 90% of the time, never nobody for more than 5 s, nobody stays
        /// in Tavi's strip for more than 0.5 s, and at least two move in view within a second of the gate. The strip on the plaza and
        /// in the yard, where Tavi dodges to the side, is counted in CrewRunTests.ClearWayIsSeldomTaken.
        /// </summary>
        [Test]
        public void F5_TwentyRuns()
        {
            float zone = 0f;
            float seen = 0f;
            for (int i = 0; i < Runs; i++)
            {
                CrewWatch watch = CrewRuns.Play(CrewRuns.WatchedPlan(i)).Watch;
                zone += watch.ZoneTime;
                seen += watch.OneInView;
                TestContext.WriteLine("{0}: somebody in view {1:P1} of the time, two or more {2:P1}", watch.Name, watch.OneInView / watch.ZoneTime, watch.TwoInView / watch.ZoneTime);
                Assert.That(watch.Problems.FindAll(line => !line.StartsWith("strip:", StringComparison.Ordinal)), Is.Empty, watch.Name);
                Assert.That(watch.OneInView / watch.ZoneTime, Is.GreaterThan(0.85f), watch.Name);
                Assert.That(watch.LongestNobody, Is.LessThan(5f), watch.Name);
                Assert.That(watch.LongestInStripOfZone1, Is.LessThanOrEqualTo(0.5f + GameLoop.Step), watch.Name);
                Assert.That(watch.MovingAtGate, Is.GreaterThanOrEqualTo(2), watch.Name);
            }

            Assert.That(seen / zone, Is.GreaterThanOrEqualTo(0.9f));
        }

        /// <summary>F5: the start is as lively on the first visits and with "Run again", which puts Tavi right before the gate.</summary>
        /// <param name="spawn">Where the hall opens.</param>
        /// <param name="first">The first two visits.</param>
        /// <param name="wait">Seconds before Tavi goes.</param>
        [TestCase("S0", true, 0f)]
        [TestCase("S0", true, 4f)]
        [TestCase("S1", false, 0f)]
        [TestCase("S1", false, 2f)]
        [TestCase("S1", true, 0f)]
        [TestCase("S2", false, 1f)]
        public void F5_TwoMoveAtTheGate(string spawn, bool first, float wait)
        {
            for (int run = 1; run <= (first ? 2 : 12); run++)
            {
                var plan = new CrewRunPlan { Run = run, Level = 1, Spawn = spawn, Style = TaviStyle.Typical, Crew = 2, HallWait = wait, FirstVisits = first, Banks = true };
                Assert.That(CrewRuns.Play(plan).Watch.MovingAtGate, Is.GreaterThanOrEqualTo(2), "run " + run);
            }
        }

        /// <summary>At the first place of the hall one co-player on each side of the way looks at Tavi, near and in the picture (17-hall-crew).</summary>
        /// <param name="first">The first two visits, when one of the crew waits far out on the road.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TwoWelcomeTavi(bool first)
        {
            for (int run = 1; run <= (first ? 2 : Runs); run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 1, Crew = 2, FirstVisits = first });
                var eye = new CrewEye(game.Course);
                game.OpenHall("S0");
                for (int i = 0; i < 60; i++)
                {
                    game.Tick(default);
                }

                V3 tavi = game.Tavi.State.Feet;
                int left = 0;
                int right = 0;
                foreach (CrewView one in game.Crew.Crew)
                {
                    float x = one.State.Feet.X - tavi.X;
                    float z = one.State.Feet.Z - tavi.Z;
                    double away = Math.Sqrt((x * x) + (z * z));
                    double turn = one.State.Yaw * Math.PI / 180.0;
                    bool looks = ((x * Math.Sin(turn)) + (z * Math.Cos(turn))) / away < -0.9;
                    if (one.Drawn && z > 0f && away < 8.0 && looks && eye.Sees(game.Camera, one.State.Feet, game.Crew.Roster[one.Id].height))
                    {
                        left += x < 0f ? 1 : 0;
                        right += x > 0f ? 1 : 0;
                    }
                }

                Assert.That(left, Is.GreaterThanOrEqualTo(1), "on the left in run " + run);
                Assert.That(right, Is.GreaterThanOrEqualTo(1), "on the right in run " + run);
            }
        }

        /// <summary>
        /// F6: the hall opened twenty times: enough of the crew moves within 2 s, and nobody gets the place of the visit before.
        /// </summary>
        /// <param name="spawn">Where the hall opens.</param>
        /// <param name="least">How many move at least.</param>
        [TestCase("S0", 5)]
        [TestCase("S1", 4)]
        [TestCase("S2", 5)]
        public void F6_HallIsAlive(string spawn, int least)
        {
            var progress = new ProgressData { level = 1, runNumber = 4, crew = 2 };
            progress.zones[0].visits = 5;
            var game = new GameLoop(progress);
            var before = new V3[CrewRoster.Count];
            for (int visit = 0; visit < Runs; visit++)
            {
                game.OpenHall(spawn);
                progress.runNumber++;
                var moved = new HashSet<int>();
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    V3 at = game.Crew.Crew[id].State.Feet;
                    Assert.That(game.Crew.Crew[id].Drawn, Is.True, "all eight are there");
                    float dx = at.X - before[id].X;
                    float dz = at.Z - before[id].Z;
                    Assert.That(visit == 0 || (dx * dx) + (dz * dz) > 1f, Is.True, "visit " + visit + " runner " + id + " stands where it stood");
                    before[id] = at;
                }

                for (int i = 0; i < 120; i++)
                {
                    game.Tick(default);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        RunnerState state = game.Crew.Crew[id].State;
                        if (state.Mode == RunnerMode.Ring || (state.Velocity.X * state.Velocity.X) + (state.Velocity.Z * state.Velocity.Z) > Moves * Moves)
                        {
                            moved.Add(id);
                        }
                    }
                }

                Assert.That(moved.Count, Is.GreaterThanOrEqualTo(least), "visit " + visit);
            }
        }

        /// <summary>F6: a long stay in the hall breaks no rule: nobody on bay 1, on stands 1 and 2 or on the runway, and it stays alive.</summary>
        /// <param name="spawn">Where the hall opens.</param>
        [TestCase("S0")]
        [TestCase("S1")]
        [TestCase("S2")]
        public void F6_LongStay(string spawn)
        {
            for (int run = 3; run < 9; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 1, Crew = 2 });
                game.OpenHall(spawn);
                var watch = new CrewWatch(game, "stay " + run + " " + spawn);
                float quiet = 0f;
                float quietest = 0f;
                while (game.Time < 180.0)
                {
                    game.Tick(default);
                    watch.Check();
                    int busy = game.Crew.Crew.Count(view => view.Drawn && (view.State.Mode == RunnerMode.Ring || Flat(view.State) > Moves));
                    quiet = busy < 2 ? quiet + GameLoop.Step : 0f;
                    quietest = Math.Max(quietest, quiet);
                }

                Assert.That(watch.Problems, Is.Empty, watch.Name);
                Assert.That(quietest, Is.LessThan(8f), watch.Name + ": fewer than two busy");
            }
        }

        /// <summary>
        /// F6: a Tavi who does nothing for five minutes meets the same rivals afterwards. The crew runs on, but outside a race nobody
        /// trains past its target, which is Tavi's level and its own offset.
        /// </summary>
        /// <param name="spawn">Where the hall opens.</param>
        /// <param name="level">Tavi's level.</param>
        [TestCase("S0", 1)]
        [TestCase("S1", 1)]
        [TestCase("S2", 1)]
        [TestCase("S0", 0)]
        [TestCase("S1", 8)]
        public void F6_IdleTaviIsNotOutgrown(string spawn, int level)
        {
            GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = 3, Level = level, Crew = 2 });
            game.OpenHall(spawn);
            CrewRoster roster = game.Crew.Roster;
            var way = new float[CrewRoster.Count];
            while (game.Time < 300.0)
            {
                game.Tick(default);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    int target = Math.Max(0, level + roster[id].offset);
                    Assert.That(game.Crew.LevelOf(id), Is.LessThanOrEqualTo(target), roster[id].name + " at " + game.Time);
                    RunnerState state = game.Crew.Crew[id].State;
                    way[id] += game.Time > 240.0 ? Flat(state) * GameLoop.Step : 0f;
                }
            }

            Assert.That(way.Count(metres => metres > 20f), Is.GreaterThanOrEqualTo(2), "the hall is still alive in the last minute");
        }

        /// <summary>
        /// The second run of a session is as full as the first one: in most runs somebody warms up on the start of zone 2 while Tavi
        /// is on the plaza. A game that only ever plays one run does not notice when the crew remembers the run before.
        /// </summary>
        [Test]
        public void SecondRunIsAsFullAsTheFirst()
        {
            const int sessions = 20;
            var full = new int[2];
            for (int run = 3; run < 3 + sessions; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 1, Crew = 2 });
                for (int round = 0; round < full.Length; round++)
                {
                    game.OpenHall(round == 0 ? "S0" : "S1");
                    var bot = new TaviBot(game, TaviStyle.Typical, run, 2f) { Banks = true };
                    bool ended = false;
                    bool warm = false;
                    while (!ended && game.Time < 120.0)
                    {
                        game.Tick(bot.Next());
                        ended = (game.Rules.Events & RunEvents.RunEnded) != 0;
                        warm |= game.Tavi.State.Area == AreaId.Plaza1 && Enumerable.Range(0, CrewRoster.Count).Any(id => game.Crew.PlaceOf(id) == CrewPlace.Apron);
                    }

                    Assert.That(ended, Is.True, "run " + run + " round " + round);
                    full[round] += warm ? 1 : 0;
                }
            }

            Assert.That(full, Is.All.GreaterThanOrEqualTo(sessions * 6 / 10), full[0] + " and " + full[1] + " of " + sessions);
        }

        /// <summary>F6: when Tavi runs to the gate, up to three of the hall stop what they do and run there as well.</summary>
        [Test]
        public void F6_GetReady()
        {
            int most = 0;
            for (int run = 3; run < 23; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = 1, Crew = 2 });
                game.OpenHall("S0");
                var bot = new TaviBot(game, TaviStyle.Typical, run, 4f);
                bool begun = false;
                int called = 0;
                while (!begun && game.Time < 20.0)
                {
                    game.Tick(bot.Next());
                    begun = (game.Rules.Events & RunEvents.RunStarted) != 0;
                    if (!begun)
                    {
                        called = Enumerable.Range(0, CrewRoster.Count).Count(id => game.Crew.PlaceOf(id) == CrewPlace.Hall && game.Crew.Starters.Contains(id));
                    }
                }

                Assert.That(begun, Is.True);
                Assert.That(called, Is.InRange(1, 3), "run " + run);
                most = Math.Max(most, called);

                // All five starters are on the way: nobody is left standing in the hall.
                for (int i = 0; i < 180; i++)
                {
                    game.Tick(bot.Next());
                }

                foreach (int id in game.Crew.Starters)
                {
                    Assert.That(game.Crew.PlaceOf(id), Is.EqualTo(CrewPlace.Road), "run " + run + " runner " + id);
                    Assert.That(game.Crew.BrainOf(id).Task, Is.EqualTo(CrewTask.Race), "run " + run + " runner " + id);
                }
            }

            Assert.That(most, Is.EqualTo(3));
        }

        /// <summary>F9: on the first two visits Altie is at least 10 m ahead at gap 1, and Tabbo is in view at gap 2 and runs off its lip.</summary>
        /// <param name="spawn">Where the hall opens.</param>
        /// <param name="level">Tavi's level.</param>
        [TestCase("S0", 0)]
        [TestCase("S0", 1)]
        [TestCase("S0", 2)]
        [TestCase("S1", 0)]
        [TestCase("S1", 1)]
        public void F9_FirstVisits(string spawn, int level)
        {
            FirstVisitData first = Rig.Course.Data(AreaId.Zone1).crew.firstVisit;
            foreach (TaviStyle style in new[] { TaviStyle.Clean, TaviStyle.Typical })
            {
                for (int run = 1; run <= first.visits; run++)
                {
                    var plan = new CrewRunPlan { Run = run, Level = level, Spawn = spawn, Style = style, Crew = 2, HallWait = 1f, FirstVisits = true };
                    CrewRunResult result = CrewRuns.Play(plan);
                    CrewWatch watch = result.Watch;
                    string name = watch.Name + " " + style;
                    int front = Array.FindIndex(Names(), item => item == first.front);
                    int waiter = Array.FindIndex(Names(), item => item == first.waiter);
                    Assert.That(watch.AheadAtJump[front], Is.GreaterThanOrEqualTo(10f), name);
                    Assert.That(watch.AheadAtJump[front], Is.LessThan(CrewSight.ViewTo), name + ": in view");
                    Assert.That(watch.FellAt[waiter], Is.EqualTo(first.fallGap), name);
                    Assert.That(watch.AheadAtFall[waiter], Is.GreaterThan(0f), name + ": falls in front of Tavi");
                    Assert.That(watch.SeenAtFall[waiter], Is.True, name + ": falls in view");
                    Assert.That(watch.CameBack[waiter], Is.True, name + ": back");
                }
            }
        }

        /// <summary>F10: ten arrivals after a knock-out: one "phew" each, and nobody stands on the key of the drift.</summary>
        [Test]
        public void F10_TenArrivals()
        {
            var progress = new ProgressData { level = 1, runNumber = 4, crew = 2 };
            progress.zones[0].visits = 5;
            var game = new GameLoop(progress);
            for (int arrival = 0; arrival < 10; arrival++)
            {
                game.OpenHall("S0", true);
                V3 drift = game.Rules.Arrival.Drift;
                int phews = 0;
                var last = new int[CrewRoster.Count];
                for (int i = 0; i < 60 * 8; i++)
                {
                    game.Tick(default);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        CrewView view = game.Crew.Crew[id];
                        phews += view.Emote == CrewEmote.Phew && last[id] != CrewEmote.Phew ? 1 : 0;
                        last[id] = view.Emote;
                        float dx = view.State.Feet.X - drift.X;
                        float dz = view.State.Feet.Z - drift.Z;
                        Assert.That((dx * dx) + (dz * dz), Is.GreaterThan(1f), "arrival " + arrival + " runner " + id);
                    }
                }

                Assert.That(phews, Is.EqualTo(1), "arrival " + arrival);
                progress.runNumber++;
            }
        }

        private static string[] Names()
        {
            var game = CrewRuns.Game(new CrewRunPlan { Run = 1, Crew = 2 });
            return Enumerable.Range(0, CrewRoster.Count).Select(id => game.Crew.Roster[id].name).ToArray();
        }

        private static float Flat(in RunnerState state)
        {
            return (float)Math.Sqrt((state.Velocity.X * state.Velocity.X) + (state.Velocity.Z * state.Velocity.Z));
        }
    }
}
