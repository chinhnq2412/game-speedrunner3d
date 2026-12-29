using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The rows of Fade Bridge: what wakes a section, when each row and each touched key falls, when all are back, and at which levels a runner
    /// gets over it. LEVEL_DESIGN.md 4.7, GDD.md 7.
    /// </summary>
    public sealed class FadeTests
    {
        private const float Tick = Rig.Step;

        private static FadeData Fade => Rig.WholeRoad.Data(AreaId.Zone7).fade;

        /// <summary>The bridge sleeps for as long as nobody has stepped on it: on the plaza, in the air over it, and on the island.</summary>
        [Test]
        public void TheBridgeSleepsUntilTheFirstStep()
        {
            CourseMap road = Bridge(out FadeClock clock);
            foreach (RunnerState still in new[] { On(road, AreaId.Plaza6, 23f, 0f), InTheAir(On(road, AreaId.Zone7, 1f, 0f)), On(road, AreaId.Zone7, 140f, 0f) })
            {
                Wait(clock, still, 20f);
                Assert.That(clock.IsAwake(0) || clock.IsAwake(1), Is.False, still.Area + " m " + still.M);
            }

            Assert.That(clock.FrontOf(0), Is.EqualTo(float.NegativeInfinity));
            clock.Tick(On(road, AreaId.Zone7, 0.1f, 0f), Tick);
            Assert.That(clock.IsAwake(0), Is.True);
            Assert.That(clock.IsAwake(1), Is.False, "each section has its own first step");
            Assert.That(clock.FrontOf(0), Is.EqualTo(-16f).Within(1e-4f));
        }

        /// <summary>The rows fall one after the other, the first one second after the step and the last nine seconds after it; what lies behind a row stays.</summary>
        /// <param name="calm">The help option.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheRowsFallInOrder(bool calm)
        {
            CourseMap road = Bridge(out FadeClock clock);
            clock.Calm = calm;
            clock.Restart();
            float pace = calm ? DangerClock.CalmPace : 1f;
            foreach (int section in new[] { 0, 1 })
            {
                float from = Fade.sections[section].from;
                clock.Tick(On(road, AreaId.Zone7, from + 0.1f, 2.4f), Tick);
                RunnerState air = InTheAir(On(road, AreaId.Zone7, from + 1f, 0f));
                int gone = 0;
                for (int step = 1; step <= 60 * 12; step++)
                {
                    clock.Tick(air, Tick);
                    double time = step * (double)Tick * pace;
                    while (gone < 65 && FadeClock.RowFallsAt(Fade, gone) <= time + 1e-4)
                    {
                        gone++;
                    }

                    for (int row = Math.Max(0, gone - 2); row < Math.Min(65, gone + 2); row++)
                    {
                        float m = from + (2f * row) + 1f;
                        bool there = road.TryGround(road.ToWorld(AreaId.Zone7, m, road.CentreU(AreaId.Zone7, m)).X, road.ToWorld(AreaId.Zone7, m, 0f).Z, out _);
                        Assert.That(there, Is.EqualTo(row >= gone), "section " + section + " row " + row + " after " + time + " s");
                    }
                }

                Assert.That(gone, Is.EqualTo(65));
                Assert.That(FadeClock.RowFallsAt(Fade, 64), Is.EqualTo(9.0).Within(1e-9));
            }
        }

        /// <summary>A key that Tavi has touched is gone 0.6 s after the first touch, whether he stays on it or not. Its neighbours stay.</summary>
        [Test]
        public void ATouchedKeyFallsSoon()
        {
            CourseMap road = Bridge(out FadeClock clock);
            float m = 21f, middle = road.CentreU(AreaId.Zone7, m);
            clock.Tick(On(road, AreaId.Zone7, m, middle), Tick);
            for (int step = 1; step <= 40; step++)
            {
                float now = step < 10 ? m : 30f;
                clock.Tick(On(road, AreaId.Zone7, now, road.CentreU(AreaId.Zone7, now)), Tick);
                Assert.That(clock.IsGone(m, middle), Is.EqualTo(step >= 36), "step " + step);
                Assert.That(clock.IsGone(m, middle + 2f) || clock.IsGone(m, middle - 2f) || clock.IsGone(m + 2f, middle), Is.False);
            }

            Assert.That(clock.FallenFor(m, middle), Is.EqualTo((40 * Tick) - 0.6f).Within(1e-4f));
        }

        /// <summary>All rows come back three seconds after he has solid ground, in front of the section as behind it; a moment on the bridge begins the wait anew.</summary>
        [Test]
        public void TheRowsComeBack()
        {
            CourseMap road = Bridge(out FadeClock clock);
            RunnerState island = On(road, AreaId.Zone7, 131f, 0f), plaza = On(road, AreaId.Plaza6, 23f, 0f), bridge = On(road, AreaId.Zone7, 129f, 0f);
            foreach (RunnerState solid in new[] { island, plaza })
            {
                clock.Tick(bridge, Tick);
                Wait(clock, solid, 2.9f);
                Assert.That(clock.IsAwake(0) && clock.IsGone(1f, 0f), Is.True);
                Wait(clock, bridge, 0.1f);
                Wait(clock, InTheAir(solid), 4f);
                Assert.That(clock.IsAwake(0), Is.True, "who jumps off the bridge has no solid ground until he lands");
                Wait(clock, solid, 2.9f);
                Assert.That(clock.IsAwake(0), Is.True);
                Wait(clock, InTheAir(solid), 0.12f);
                Assert.That(clock.IsAwake(0) || clock.IsGone(1f, 0f), Is.False, "a jump from solid ground does not begin the wait anew");
            }

            clock.Tick(bridge, Tick);
            Wait(clock, bridge, 5f);
            clock.Restart();
            Assert.That(clock.IsAwake(0) || clock.IsGone(1f, 0f), Is.False, "who returns to a beacon finds all rows at once");
        }

        /// <summary>
        /// The recommended level and the floor of the design get over both sections on the centre line, whatever the pause on the island. One
        /// level below the floor falls there, so that zone has no slower way for who runs straight on.
        /// </summary>
        /// <param name="level">Level.</param>
        /// <param name="passes">He gets to the plaza.</param>
        [TestCase(29, true)]
        [TestCase(26, true)]
        [TestCase(25, false)]
        [TestCase(20, false)]
        [TestCase(52, true)]
        public void TheCentreLineNeedsTheFloor(int level, bool passes)
        {
            CourseMap road = Bridge(out FadeClock clock);
            RunnerMotion runner = Rig.Runner(level, road.ToWorld(AreaId.Plaza6, 12f, 0f), 0f, road);
            float least = float.PositiveInfinity;
            for (int i = 0; i < 60 * 60 && runner.State.Area < AreaId.Plaza7 && runner.State.Feet.Y > road.RoadY(runner.State.Feet.Z) - 5f; i++)
            {
                clock.Tick(runner.State, Tick);
                runner.Tick(LongRunTests.AlongTheLine(road, runner.State), Tick);
                int section = runner.State.Area == AreaId.Zone7 ? clock.SectionAt(runner.State.M) : -1;
                least = section < 0 ? least : Math.Min(least, runner.State.M - clock.FrontOf(section));
            }

            TestContext.WriteLine("level " + level + ": ends in " + runner.State.Area + " at m " + runner.State.M + ", the fall came within " + least + " m");
            Assert.That(runner.State.Area == AreaId.Plaza7, Is.EqualTo(passes));
        }

        /// <summary>
        /// In the second section a key is missing in two rows one after the other, three times. Who runs straight along that side of the deck falls into the
        /// hole, at the floor level and with the highest speed, and who runs along the other side does not.
        /// </summary>
        /// <param name="from">Where the hole begins.</param>
        /// <param name="level">Level.</param>
        [TestCase(184f, 26)]
        [TestCase(184f, 52)]
        [TestCase(214f, 26)]
        [TestCase(214f, 52)]
        [TestCase(244f, 26)]
        [TestCase(244f, 52)]
        public void WhoRunsAlongTheLineOfAMissingKeyFalls(float from, int level)
        {
            var part = Rig.WholeRoad.Data(AreaId.Zone7).parts[2];
            int row = (int)((from - part.m[0]) / 2f);
            char letter = part.rows[row];
            Assert.That(letter == 'p' || letter == 'q', Is.True);
            Assert.That(part.rows[row + 1], Is.EqualTo(letter));
            float side = letter == 'p' ? 1.5f : -1.5f;
            foreach (float beside in new[] { side, -side })
            {
                CourseMap road = Bridge(out FadeClock clock);
                float m = from - 12f;
                RunnerMotion runner = Rig.Runner(level, road.ToWorld(AreaId.Zone7, m, road.CentreU(AreaId.Zone7, m) + beside), 0f, road);
                while (runner.State.M < from + 8f && runner.State.Feet.Y > road.RoadY(runner.State.Feet.Z) - 3f)
                {
                    clock.Tick(runner.State, Tick);
                    runner.Tick(LongRunTests.AlongTheLine(road, runner.State, beside), Tick);
                }

                bool falls = beside == side;
                Assert.That(runner.State.M, falls ? Is.InRange(from, from + 8f) : Is.GreaterThanOrEqualTo(from + 8f));
                Assert.That(runner.State.Grounded, Is.EqualTo(!falls), "m " + runner.State.M + " u " + runner.State.U + ", feet " + runner.State.Feet.Y);
            }
        }

        /// <summary>
        /// Who jumps and comes down where the row has gone meanwhile finds no ground: a slow runner takes off right before the fall, and it is quicker than
        /// he is. On the island he lands.
        /// </summary>
        [Test]
        public void WhoComesDownOnARowThatIsGoneFalls()
        {
            CourseMap road = Bridge(out FadeClock clock);
            RunnerMotion runner = Rig.Runner(14, road.ToWorld(AreaId.Zone7, 0.5f, 0f), 0f, road);
            for (int i = 0; i < 60 * 12 && (!clock.IsAwake(0) || runner.State.M - clock.FrontOf(0) > 2.5f); i++)
            {
                clock.Tick(runner.State, Tick);
                runner.Tick(LongRunTests.AlongTheLine(road, runner.State), Tick);
            }

            float off = runner.State.M;
            Assert.That(runner.State.Grounded && !clock.IsGone(off, runner.State.U), Is.True, "he takes off from a key at m " + off);
            Assert.That(clock.SectionAt(off + 20f), Is.Zero, "and would come down on the same section");
            Assert.That(ComesDown(road, clock, runner), Is.False, "at m " + runner.State.M);
            Assert.That(clock.IsGone(runner.State.M, runner.State.U), Is.True);
            Assert.That(runner.State.M, Is.GreaterThan(off + 4f), "on another row");
            Assert.That(ComesDown(road, clock, Rig.Runner(14, road.ToWorld(AreaId.Zone7, 135f, 0f), 0f, road)), Is.True);
        }

        // Jumps along the line, and tells whether he has ground under him when he is down again.
        private static bool ComesDown(CourseMap road, FadeClock clock, RunnerMotion runner)
        {
            for (int i = 0; i < 180 && runner.State.Feet.Y > road.RoadY(runner.State.Feet.Z) - 1f; i++)
            {
                RunnerInput input = LongRunTests.AlongTheLine(road, runner.State);
                input.JumpPressed = i == 0;
                input.JumpHeld = true;
                clock.Tick(runner.State, Tick);
                runner.Tick(input, Tick);
                if (i > 5 && runner.State.Grounded)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The automatic player gets over the bridge from the gate of plaza 6 on, at the levels of the design and at the highest one, and keeps
        /// away from the edges and the holes. The deck is asked without its fall: at level 26 the last rows go from under his heels.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(26)]
        [TestCase(29)]
        [TestCase(36)]
        [TestCase(40)]
        [TestCase(52)]
        public void TheAutomaticPlayerGetsOver(int level)
        {
            CourseMap road = Bridge(out FadeClock clock);
            RunnerMotion runner = Rig.Runner(level, road.ToWorld(AreaId.Zone7, 0.5f, 0f), 0f, road);
            var pilot = new RunPilot(road, new DangerClock[] { clock }, () => level);
            pilot.Begin();
            for (int i = 0; i < 60 * 40 && runner.State.Area == AreaId.Zone7 && runner.State.Feet.Y > road.RoadY(runner.State.Feet.Z) - 5f; i++)
            {
                clock.Tick(runner.State, Tick);
                runner.Tick(pilot.Next(runner.State, default, Tick), Tick);
                for (int side = -1; side <= 1 && runner.State.Area == AreaId.Zone7; side += 2)
                {
                    V3 shoulder = road.ToWorld(AreaId.Zone7, runner.State.M, runner.State.U + (side * CourseMap.RunnerRadius));
                    Assert.That(Rig.WholeRoad.TryGround(shoulder.X, shoulder.Z, out _), Is.True, "deck on both sides of him, also beside a hole: m " + runner.State.M + ", u " + runner.State.U);
                }
            }

            Assert.That(runner.State.Area, Is.EqualTo(AreaId.Plaza7), "he ends at m " + runner.State.M);
        }

        /// <summary>
        /// The fall is so many metres behind Tavi as he is before it, on the ground and in a jump. It is behind nobody while the section sleeps,
        /// on solid ground, in another area, and after it has passed him.
        /// </summary>
        /// <param name="section">Index from 0.</param>
        [TestCase(0)]
        [TestCase(1)]
        public void TheFallIsBehindWhoIsOnTheBridge(int section)
        {
            CourseMap road = Bridge(out FadeClock clock);
            float from = Fade.sections[section].from;
            RunnerState first = On(road, AreaId.Zone7, from + 0.1f, 0f), later = On(road, AreaId.Zone7, from + 40f, 0f);
            Assert.That(clock.TryBehind(later, out float metres), Is.False, "the section sleeps");
            Assert.That(metres, Is.Zero);
            clock.Tick(first, Tick);
            Assert.That(clock.TryBehind(first, out metres), Is.True);
            Assert.That(metres, Is.EqualTo(16.1f).Within(1e-3f), "the wait is worth 16 m");
            Wait(clock, later, 2f);
            Assert.That(clock.TryBehind(later, out metres), Is.True);
            Assert.That(metres, Is.EqualTo(24f).Within(1e-3f));
            Assert.That(clock.TryBehind(InTheAir(later), out metres), Is.True, "a jump does not end it");
            Assert.That(metres, Is.EqualTo(24f).Within(1e-3f));
            foreach (RunnerState other in new[] { On(road, AreaId.Zone7, 140f, 0f), On(road, AreaId.Plaza6, 23f, 0f), On(road, AreaId.Zone6, from + 40f, 0f), first })
            {
                Assert.That(clock.TryBehind(other, out metres), Is.False, other.Area + " m " + other.M);
                Assert.That(metres, Is.Zero);
            }

            clock.Restart();
            Assert.That(clock.TryBehind(later, out _), Is.False, "all rows are back");
        }

        /// <summary>
        /// A head start and the free return of the Safety bar lead into the gate before the bridge. There he may look round for as long as he likes: the
        /// bridge sleeps, and all rows are there when he steps onto it. The time of the zone goes on meanwhile. A second fall ends the run.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="still">With Less motion.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void HeBeginsAndComesBackInTheGate(bool calm, bool still)
        {
            GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = 1, Level = 29, StartZone = 7, CalmDangers = calm, SafetyBar = true });
            game.Progress.lessMotion = still;
            Assert.That(game.StartAt(7), Is.True);
            StandsInTheGate(game);
            FallsOff(game, 41f);
            float time = game.Rules.ZoneTime;
            int steps = 0;
            for (; (game.Rules.Events & RunEvents.FreeReturn) == 0 && steps < 600; steps++)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Fade.IsAwake(0) || game.Fade.IsGone(1f, 0f), Is.False, "all rows are back from the cut on");
            for (; game.Rules.Phase != RunPhase.Zone && steps < 900; steps++)
            {
                game.Tick(default, false);
            }

            StandsInTheGate(game);
            Assert.That(game.Rules.ZoneTime - time, Is.EqualTo((steps * Tick) + 10f).Within(0.05f), "the way back costs its time");
            Assert.That(game.Fade.Pace, Is.EqualTo(calm ? DangerClock.CalmPace : 1f));
            FallsOff(game, 160f);
            Assert.That(game.Rules.Events & RunEvents.RunEnded, Is.EqualTo(RunEvents.RunEnded), "the second fall ends the run");
        }

        // In the middle of the gate for ten seconds.
        private static void StandsInTheGate(GameLoop game)
        {
            for (int i = 0; i < 600; i++)
            {
                game.Tick(default, false);
                Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza6));
                Assert.That(game.Tavi.State.M, Is.EqualTo(23f).Within(0.05f));
                Assert.That(game.Fade.IsAwake(0) || game.Fade.IsAwake(1), Is.False);
            }
        }

        // Runs on to a place of the bridge and over its edge there.
        private static void FallsOff(GameLoop game, float m)
        {
            while (game.Rules.Phase != RunPhase.KnockOut && game.Rules.Phase != RunPhase.Result && game.Time < 90.0)
            {
                RunnerState tavi = game.Tavi.State;
                bool leaves = tavi.Area == AreaId.Zone7 && tavi.M > m;
                game.Tick(leaves ? new RunnerInput { MoveX = 1f } : LongRunTests.AlongTheLine(game.Course, tavi), false);
            }

            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Fall));
            Assert.That(game.Tavi.State.M, Is.GreaterThan(m));
            Assert.That(game.Fade.IsAwake(game.Fade.SectionAt(m)), Is.True);
        }

        /// <summary>Two games on the same road do not take the ground from each other.</summary>
        [Test]
        public void EveryGameHasItsOwnFall()
        {
            CourseMap one = Bridge(out FadeClock clock), other = Bridge(out _);
            clock.Tick(On(one, AreaId.Zone7, 1f, 0f), Tick);
            Wait(clock, InTheAir(On(one, AreaId.Zone7, 1f, 0f)), 3f);
            V3 start = one.ToWorld(AreaId.Zone7, 3f, 0f);
            Assert.That(one.TryGround(start.X, start.Z, out _), Is.False);
            Assert.That(other.TryGround(start.X, start.Z, out _), Is.True);
            Assert.That(Rig.WholeRoad.TryGround(start.X, start.Z, out _), Is.True);
        }

        private static CourseMap Bridge(out FadeClock clock)
        {
            CourseMap road = Rig.WholeRoad.Copy();
            clock = new FadeClock(road.Data(AreaId.Zone7), road);
            return road;
        }

        private static RunnerState On(CourseMap road, AreaId area, float m, float u)
        {
            return new RunnerState { Feet = road.ToWorld(area, m, u), Area = area, M = m, U = u, Grounded = true };
        }

        private static RunnerState InTheAir(RunnerState state)
        {
            state.Grounded = false;
            return state;
        }

        private static void Wait(FadeClock clock, in RunnerState state, float seconds)
        {
            for (int i = 0; i < (int)Math.Round(seconds / Tick); i++)
            {
                clock.Tick(state, Tick);
            }
        }
    }
}
