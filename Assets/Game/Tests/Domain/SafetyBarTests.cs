using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The help option "Safety bar", GDD.md 9 and UI_DESIGN.md section 7: once in a run a knock-out leads back to the start of its zone.
    /// The run, its fee, its prize and the time of the zone go on.
    /// </summary>
    public sealed class SafetyBarTests
    {
        private const float Tick = GameLoop.Step;

        /// <summary>
        /// The first hit: no end of the run and no panel, the cut 0.72 s after it, control after 1.35 s at metre 2 of the zone. It takes as
        /// long with Less motion, where he stands there at once. Nothing of the saved game changes.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="still">With Less motion.</param>
        /// <param name="calm">With Calm dangers.</param>
        [TestCase(2, false, false)]
        [TestCase(2, true, false)]
        [TestCase(3, false, false)]
        [TestCase(3, true, false)]
        [TestCase(2, false, true)]
        [TestCase(3, false, true)]
        public void TheFirstHitLeadsBack(int zone, bool still, bool calm)
        {
            GameLoop game = InZone(zone, still, calm);
            RunRules rules = game.Rules;
            Assert.That(rules.Safety, Is.EqualTo(1), "it is there");
            string saved = Saved(game.Progress);
            BeHit(game);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.KnockedOut), "no end of the run");
            Assert.That(rules.Safety, Is.EqualTo(2), "it is used");
            Assert.That(rules.Returns, Is.True);
            float time = rules.ZoneTime;
            int steps = 0, cut = 0;
            V3 before = game.Tavi.State.Feet;
            while (rules.Phase != RunPhase.Zone && steps < 200)
            {
                // The step of the hit is the first one of the timeline.
                Assert.That(rules.Phase, Is.EqualTo((steps + 1.5f) * Tick < KnockOutTimeline.Panel ? RunPhase.KnockOut : RunPhase.Arrival), "step " + steps);
                game.Tick(new RunnerInput { MoveZ = 1f, JumpPressed = true });
                steps++;
                Assert.That(rules.Events & (RunEvents.PanelDue | RunEvents.RunEnded | RunEvents.InHall | RunEvents.ZoneEntered), Is.EqualTo(RunEvents.None), "step " + steps);
                RunnerState tavi = game.Tavi.State;
                Assert.That(tavi.Area, Is.EqualTo(zone == 2 ? AreaId.Zone2 : AreaId.Zone3), "he never leaves the zone");
                if ((rules.Events & RunEvents.FreeReturn) != 0)
                {
                    Assert.That(cut, Is.EqualTo(0), "one cut");
                    cut = steps;
                    Assert.That(tavi.M, Is.EqualTo(2f).Within(2.1f), "at the start of the zone from the cut on");
                    Assert.That(Speed(tavi), Is.LessThan(20f), "a cut is no speed");
                    Assert.That(rules.KnockOut.Active, Is.False);
                }
                else if (cut > 0)
                {
                    Assert.That(Flat(tavi.Feet, before), Is.LessThan(0.35f), "step " + steps + ": no second jump");
                }

                before = tavi.Feet;
            }

            Assert.That(cut * Tick, Is.EqualTo(0.72f).Within(1.5f * Tick), "the cut");
            Assert.That(steps * Tick, Is.EqualTo(1.35f).Within(1.5f * Tick), "control");
            Assert.That(rules.Returns, Is.False);
            RunnerState back = game.Tavi.State;
            Assert.That(back.M, Is.EqualTo(RunRules.FreeReturnM).Within(1e-3f));
            Assert.That(back.U, Is.EqualTo(0f).Within(1e-3f));
            Assert.That(back.Yaw, Is.EqualTo(0f));
            Assert.That(back.Mode, Is.EqualTo(RunnerMode.Run));
            Assert.That(rules.ZoneTime - time, Is.EqualTo(steps * Tick).Within(1e-3f), "the time of the zone goes on");
            Assert.That(rules.Cause, Is.EqualTo(HitCause.None));
            Assert.That(Saved(game.Progress), Is.EqualTo(saved), "nothing is paid and nothing is taken");
            Assert.That(game.Progress.openRun, Is.True);
            for (int i = 0; i < 20; i++)
            {
                game.Tick(Rig.Push());
            }

            Assert.That(game.Tavi.State.M, Is.GreaterThan(RunRules.FreeReturnM + 1f), "he runs");
        }

        /// <summary>Where it puts him nothing can hit him, however long he looks round, at both paces.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="calm">With Calm dangers.</param>
        [TestCase(2, false)]
        [TestCase(2, true)]
        [TestCase(3, false)]
        [TestCase(3, true)]
        public void TheStartIsASafePlace(int zone, bool calm)
        {
            GameLoop game = InZone(zone, false, calm);
            BeHit(game);
            for (int i = 0; i < 60 * 30; i++)
            {
                game.Tick(default);
                Assert.That(game.Rules.Events & RunEvents.KnockedOut, Is.EqualTo(RunEvents.None), "after " + (i * Tick) + " s");
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Zone));
        }

        /// <summary>
        /// Klonk guards the first box again and begins with his practice, wherever he was: he never goes back to a box by himself, so Tavi would
        /// run through empty ones. The tyres roll on, for the crew is among them.
        /// </summary>
        [Test]
        public void KlonkBeginsAnewAndTheTyresRollOn()
        {
            GameLoop yard = InZone(2, false, true);
            BeHit(yard, 92f);
            Assert.That(yard.Klonk.Box, Is.EqualTo(3), "the last box");
            Until(yard, () => (yard.Rules.Events & RunEvents.FreeReturn) != 0);
            Assert.That(yard.Klonk.Box, Is.EqualTo(0));
            Assert.That(yard.Klonk.Pace, Is.EqualTo(DangerClock.CalmPace), "at the pace of this run");
            Assert.That(yard.Danger.Marks == null || yard.Danger.Marks.Count == 0, Is.True, "his old ring is gone");
            yard.Tick(default);
            Assert.That(yard.Klonk.Stage, Is.EqualTo(KlonkStage.Demo));

            GameLoop hill = InZone(3, false, false);
            BeHit(hill);
            float before = hill.Tyres.Time;
            int steps = 0;
            for (; hill.Rules.Phase != RunPhase.Zone && steps < 200; steps++)
            {
                hill.Tick(default);
            }

            for (int i = 0; i < 60; i++)
            {
                hill.Tick(default);
            }

            // They stand while he lies in front of one, 0.72 s, and roll from the cut on: not only when he has control again.
            Assert.That(hill.Tyres.Time - before, Is.EqualTo((steps + 60) * Tick - 0.72f).Within(3f * Tick), "seconds of the tyres since the hit");
        }

        /// <summary>A second hit ends the run as always, with its panel after 0.6 s, also while he still shakes off the snow.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="atOnce">It comes in the first step with control.</param>
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(2, true)]
        [TestCase(3, true)]
        [TestCase(5, false)]
        public void TheSecondHitEndsTheRun(int zone, bool atOnce)
        {
            GameLoop game = InZone(zone, false, false);
            RunRules rules = game.Rules;
            BeHit(game);
            Until(game, () => rules.Phase == RunPhase.Zone);
            if (atOnce)
            {
                Assert.That(rules.Arrival.Active, Is.True, "he still shakes off the snow");
                rules.Tick(game.Tavi.State, HitCause.Boot, Tick);
                Assert.That(rules.Arrival.Active, Is.False);
            }
            else
            {
                BeHit(game);
            }

            Assert.That(rules.Events, Is.EqualTo(RunEvents.KnockedOut | RunEvents.RunEnded));
            Assert.That(rules.Safety, Is.EqualTo(2));
            Assert.That(rules.Payout, Is.EqualTo(0));
            int steps = 0;
            while (rules.Phase != RunPhase.Result && steps < 200)
            {
                rules.Drive(game.Tavi, Tick);
                steps++;
            }

            Assert.That(rules.Events & RunEvents.PanelDue, Is.EqualTo(RunEvents.PanelDue));
            Assert.That(steps * Tick, Is.EqualTo(KnockOutTimeline.Panel).Within(1.5f * Tick));
        }

        /// <summary>Without the option the first hit ends the run.</summary>
        [Test]
        public void WithoutItNothingChanges()
        {
            GameLoop game = InZone(2, false, false);
            game.Progress.safetyBar = false;
            BeHit(game);
            Assert.That(game.Rules.Events, Is.EqualTo(RunEvents.KnockedOut | RunEvents.RunEnded));
            Assert.That(game.Rules.Safety, Is.EqualTo(0));
            Assert.That(game.Rules.Returns, Is.False);
            Assert.That(game.Progress.openRun, Is.False);
        }

        /// <summary>Every run has its own, one from the hall as well as one with a head start.</summary>
        [Test]
        public void EveryRunHasItsOwn()
        {
            GameLoop game = InZone(2, false, false);
            BeHit(game);
            Until(game, () => game.Rules.Phase == RunPhase.Zone);
            Assert.That(game.Rules.Safety, Is.EqualTo(2));
            ProgressRules.EndRun(game.Progress, 0, 1);
            game.OpenHall("S1");
            game.Tick(default);
            Assert.That(game.Rules.Safety, Is.EqualTo(1), "from the hall");
            game.Progress.medals = 9;
            Assert.That(game.StartAt(3), Is.True);
            Assert.That(game.Rules.Safety, Is.EqualTo(1), "with a head start");
        }

        /// <summary>The prize of the zone is the usual one after a free return, and the time of the zone holds the return as well.</summary>
        [Test]
        public void ThePrizeStaysTheSame()
        {
            var rules = new RunRules(Rig.Course) { SafetyBar = true };
            RunnerMotion tavi = Rig.Runner(5, rules.StartAt(2), 0f);
            rules.Tick(At(AreaId.Zone2, 1f, 0f), HitCause.None, Tick);
            tavi.Place(Rig.Course.ToWorld(AreaId.Zone2, 40f, 0f), 0f);
            rules.DangerPoint = tavi.State.Feet;
            rules.Tick(tavi.State, HitCause.Boot, Tick);
            int steps = 0;
            for (; rules.Phase != RunPhase.Zone && steps < 200; steps++)
            {
                rules.Drive(tavi, Tick);
                rules.Tick(tavi.State, HitCause.None, Tick);
            }

            rules.Tick(At(AreaId.Plaza2, 0.1f, 0f), HitCause.None, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.ArchCrossed));
            Assert.That(rules.Prize, Is.EqualTo(GearTable.Prize(2)));
            Assert.That(rules.ZoneTimes[1], Is.GreaterThan(1.35f), "the return is in the time of the zone");
            int paid = 0;
            for (int i = 0; i < 90; i++)
            {
                rules.Tick(At(AreaId.Plaza2, 7f, 4.5f), HitCause.None, Tick);
                paid += (rules.Events & RunEvents.RunEnded) != 0 ? rules.Payout : 0;
            }

            Assert.That(paid, Is.EqualTo(GearTable.Prize(2)));
        }

        /// <summary>
        /// For the crew the run goes on as well: nobody stops, nobody stands where he comes down, the one who is near winces, and who is within
        /// 20 m of the start is glad to have him back.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="m">Where he is hit.</param>
        /// <param name="level">Speed level; a slow company is still near the start when he comes back.</param>
        [TestCase(2, 40f, 5)]
        [TestCase(3, 40f, 5)]
        [TestCase(3, 12f, 0)]
        [TestCase(5, 40f, 16)]
        public void TheCrewRunsOn(int zone, float m, int level)
        {
            int winced = 0, glad = 0, moving = 0;
            const int Runs = 24;
            for (int run = 1; run <= Runs; run++)
            {
                GameLoop game = InZone(zone, false, false, run, level);
                BeHit(game, m);
                var was = new int[CrewRoster.Count];
                bool wince = false, phew = false;
                var from = new float[CrewRoster.Count];
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    from[id] = game.Crew.Crew[id].State.Feet.Z;
                }

                // Between the presses they wait in a rest for a Tavi who stands, for 12 s at most and one lift of the heads more.
                for (int i = 0; i < 60 * (zone == 5 ? 15 : 3); i++)
                {
                    game.Tick(default);
                    bool cut = (game.Rules.Events & RunEvents.FreeReturn) != 0;
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        CrewView mate = game.Crew.Crew[id];
                        wince |= mate.Emote == CrewEmote.Wince && was[id] != mate.Emote;
                        phew |= mate.Emote == CrewEmote.Phew && was[id] != mate.Emote;
                        was[id] = mate.Emote;
                        if (cut && mate.Drawn)
                        {
                            Assert.That(Flat(mate.State.Feet, game.Rules.Arrival.Drift), Is.GreaterThan(0.7f), "run " + run + ", " + id + " at the drift");
                            Assert.That(Flat(mate.State.Feet, game.Course.ToWorld(game.Tavi.State.Area, RunRules.FreeReturnM, 0f)), Is.GreaterThan(0.7f), "run " + run + ", " + id + " at his place");
                        }
                    }
                }

                winced += wince ? 1 : 0;
                glad += phew ? 1 : 0;
                moving += Enumerable.Range(0, CrewRoster.Count).Any(id => game.Crew.PlaceOf(id) == CrewPlace.Road && game.Crew.Crew[id].State.Feet.Z > from[id] + 2f) ? 1 : 0;
                Assert.That(game.Crew.RanWith.Count, Is.EqualTo(0), "their run has not ended");
            }

            TestContext.WriteLine("zone {0}, hit at m {1}, {2} runs: somebody winced in {3}, was glad in {4}, and ran on in {5}", zone, m, Runs, winced, glad, moving);
            Assert.That(moving, Is.EqualTo(Runs));
            Assert.That(winced, Is.GreaterThan(Runs / 3));
            Assert.That(m > 20f || glad > Runs / 3, Is.True, "somebody near the start is glad");
        }

        /// <summary>
        /// Whole runs with the option on keep every rule of the crew, before a free return and after it: nobody appears in the picture, nobody
        /// is too fast, nobody is hit without a mistake of his own.
        /// </summary>
        [Test]
        public void WholeRunsStayFair()
        {
            int count = Math.Max(60, CrewRuns.Count / 4);
            var problems = new List<string>();
            int back = 0, through = 0;

            // In these runs somebody runs on unseen when he is hit, and is right before him when he comes back.
            var numbers = new List<int>(Enumerable.Range(1, count));
            numbers.AddRange(new[] { 92, 110, 250 }.Where(number => number > count));
            foreach (CrewRunResult run in CrewRuns.PlayAll(numbers.Count, index => new CrewRunPlan
            {
                Run = numbers[index],
                Level = CrewRuns.Levels[(numbers[index] - 1) % CrewRuns.Levels.Length],
                Spawn = "S0",
                Style = numbers[index] % 2 == 1 ? TaviStyle.Typical : TaviStyle.Wandering,
                Crew = 2,
                SafetyBar = true,
                CalmDangers = (numbers[index] - 1) % 4 > 1,
                Tail = 6f
            }))
            {
                back += run.Watch.FreeReturns;
                through += run.Watch.FreeReturns > 0 && run.WasBanked ? 1 : 0;
                Assert.That(run.Ended, Is.True, run.Watch.Name);
                problems.AddRange(run.Watch.Problems.FindAll(line => !line.StartsWith("strip:", StringComparison.Ordinal)).ConvertAll(line => run.Watch.Name + ": " + line));
            }

            TestContext.WriteLine("{0} free returns in {1} runs, {2} of them ended with a prize", back, count, through);
            Assert.That(back, Is.GreaterThan(count / 20), "the bot is hit now and then");
            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(12)));
        }

        /// <summary>
        /// He is not alone after his return: the time until somebody is in his picture again stays short.
        /// </summary>
        /// <param name="zone">The zone.</param>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(5)]
        public void HeHasCompanyAgain(int zone)
        {
            const int Runs = 60;
            var alone = new List<float>();
            for (int run = 1; run <= Runs; run++)
            {
                GameLoop game = InZone(zone, false, false, run, zone == 5 ? 16 : 5);
                BeHit(game);
                Until(game, () => game.Rules.Phase == RunPhase.Zone);
                float since = 0f;
                bool seen = false;
                var bot = new TaviBot(game, TaviStyle.Typical, run);
                while (!seen && since < 20f && game.Rules.Phase == RunPhase.Zone)
                {
                    game.Tick(bot.Next());
                    since += Tick;
                    RunnerState tavi = game.Tavi.State;
                    seen = Enumerable.Range(0, CrewRoster.Count).Any(id => game.Crew.Crew[id].Drawn && CrewSight.InView(tavi, game.ViewYaw, game.Crew.Crew[id].State));
                }

                alone.Add(since);
            }

            alone.Sort();
            TestContext.WriteLine("zone {0}: somebody in view after {1:F1} s in the middle run, {2:F1} s in nine of ten, {3:F1} s at most", zone, alone[Runs / 2], alone[Runs * 9 / 10], alone[Runs - 1]);
            Assert.That(alone[Runs / 2], Is.LessThan(3f));
            Assert.That(alone[Runs * 9 / 10], Is.LessThan(6f));
        }

        // A run that has come to the middle of a zone by a head start and some steps through it.
        private static GameLoop InZone(int zone, bool still, bool calm, int run = 7, int level = 5)
        {
            var progress = new ProgressData { level = level,runNumber = run, medals = 9, crew = 2, safetyBar = true, lessMotion = still, calmDangers = calm };
            for (int i = 0; i < zone; i++)
            {
                progress.zones[i].cleared = true;
            }

            var game = new GameLoop(progress);
            Assert.That(game.StartAt(zone), Is.True);
            game.Tick(Rig.Push());
            Until(game, () => game.Tavi.State.Area == Road.Zone(zone) && game.Tavi.State.M > 8f, Rig.Push());
            return game;
        }

        // Stands in the way of the danger until it comes: in box B, or in the middle lane of the hill, which no shelter covers there.
        private static void BeHit(GameLoop game, float m = 40f)
        {
            AreaId area = game.Tavi.State.Area;
            game.Tavi.Place(game.Course.ToWorld(area, m, 0f), 0f);
            for (int i = 0; i < 60 * 40 && (game.Rules.Events & RunEvents.KnockedOut) == 0; i++)
            {
                game.Tick(default);
            }

            Assert.That(game.Rules.Events & RunEvents.KnockedOut, Is.EqualTo(RunEvents.KnockedOut), "he is hit");
        }

        private static void Until(GameLoop game, Func<bool> done, RunnerInput input = default)
        {
            for (int i = 0; i < 60 * 20 && !done(); i++)
            {
                game.Tick(input);
            }

            Assert.That(done(), Is.True);
        }

        private static RunnerState At(AreaId area, float m, float u)
        {
            return new RunnerState { Area = area, M = m, U = u, Feet = Rig.Course.ToWorld(area, m, u), Grounded = true, Mode = RunnerMode.Run };
        }

        private static string Saved(ProgressData data)
        {
            return data.medals + " " + data.openRun + " " + data.openRunFee + " " + data.runNumber + " " + data.level + " " + string.Join(" ", data.zones.Select(zone => zone.visits + "/" + zone.cleared));
        }

        private static float Speed(in RunnerState tavi)
        {
            return (float)Math.Sqrt((tavi.Velocity.X * tavi.Velocity.X) + (tavi.Velocity.Y * tavi.Velocity.Y) + (tavi.Velocity.Z * tavi.Velocity.Z));
        }

        private static float Flat(V3 a, V3 b)
        {
            return (float)Math.Sqrt(((a.X - b.X) * (a.X - b.X)) + ((a.Z - b.Z) * (a.Z - b.Z)));
        }
    }
}
