using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The wind of Gust Alley: its clock, what it does to a runner, and the two ways through it. LEVEL_DESIGN.md 4.4.</summary>
    public sealed class WindTests
    {
        private const float Tick = Rig.Step;
        private const float Gust = 1.2f, Pause = 1.3f;

        private static AreaData Alley => Rig.Course.Data(AreaId.Zone4);

        /// <summary>
        /// It carries whoever is in a column with 5 m/s to the side that the zone file names, from the first metre of the column to the last
        /// one, and nobody anywhere else. It carries nobody along the road.
        /// </summary>
        [Test]
        public void ItCarriesInTheColumnsOnly()
        {
            WindClock clock = ClockAt(0.5f);
            Assert.That(clock.Phase.Blows, Is.True);
            for (int column = 0; column < 10; column++)
            {
                float from = 4f + 18f * column;
                float x = Alley.wind.push[column] > 0 ? -5f : 5f;
                foreach (var (m, vx) in new[] { (from - 0.001f, 0f), (from, x), (from + 5f, x), (from + 9.999f, x), (from + 10f, 0f), (from + 14f, 0f) })
                {
                    clock.Drift(At(m, 0f), out float driftX, out float driftZ);
                    Assert.That(driftX, Is.EqualTo(vx).Within(1e-3f), "column " + (column + 1) + " m " + m);
                    Assert.That(driftZ, Is.EqualTo(0f));
                    Assert.That(clock.ColumnAt(m), Is.EqualTo(vx == 0f ? -1 : column), "m " + m);
                }
            }

            RunnerState other = At(8f, 0f);
            other.Area = AreaId.Zone3;
            clock.Drift(other, out float beside, out _);
            Assert.That(beside, Is.EqualTo(0f), "only in zone 4");
            clock = ClockAt(Gust + 0.1f);
            clock.Drift(At(8f, 0f), out beside, out _);
            Assert.That(beside, Is.EqualTo(0f), "not in a pause");
            Assert.That(clock.Hits(At(8f, 0f)), Is.False);
            Assert.That(clock.Cause, Is.EqualTo(HitCause.None));
        }

        /// <summary>
        /// Half a second in a gust is a way of 2.5 m to the side, to the thousandth, for a runner who stands, one who runs and one who jumps.
        /// His speed, his way along the road and the rhythm of his steps are those of calm air.
        /// </summary>
        /// <param name="push">He runs.</param>
        /// <param name="jump">He jumps.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void TheDriftComesOnTopOfHisLegs(bool push, bool jump)
        {
            WindClock clock = ClockAt(0.2f);
            RunnerMotion wind = Rig.Runner(3, Rig.Course.ToWorld(AreaId.Zone4, 41f, -1.5f));
            RunnerMotion calm = Rig.Runner(3, Rig.Course.ToWorld(AreaId.Zone4, 41f, -1.5f));
            wind.Bodies = new DangerClock[] { clock };
            int windSteps = 0, calmSteps = 0;
            wind.Stepped += () => windSteps++;
            calm.Stepped += () => calmSteps++;
            for (int i = 0; i < 30; i++)
            {
                clock.Tick(At(1f, 0f), Tick);
                RunnerInput input = push ? Rig.Push(0f, jump && i == 0, jump) : new RunnerInput { JumpPressed = jump && i == 0, JumpHeld = jump };
                wind.Tick(input, Tick);
                calm.Tick(input, Tick);
            }

            Assert.That(wind.State.U - calm.State.U, Is.EqualTo(2.5f).Within(1e-3f), "to the hill side");
            Assert.That(wind.State.M, Is.EqualTo(calm.State.M));
            Assert.That(wind.State.Feet.Y, Is.EqualTo(calm.State.Feet.Y));
            Assert.That(wind.State.Velocity.X, Is.EqualTo(calm.State.Velocity.X));
            Assert.That(wind.State.Velocity.Z, Is.EqualTo(calm.State.Velocity.Z));
            Assert.That(windSteps, Is.EqualTo(calmSteps));
            Assert.That(wind.State.Grounded, Is.EqualTo(calm.State.Grounded));
        }

        /// <summary>The air stands still until Tavi crosses the gate. There a whole gust begins, and then gust and pause go on for ever.</summary>
        [Test]
        public void AFullGustBeginsAtTheGate()
        {
            var clock = new WindClock(Alley, Rig.Course);
            var plaza = new RunnerState { Area = AreaId.Plaza3, M = 23.9f };
            for (int i = 0; i < 200; i++)
            {
                clock.Tick(plaza, Tick);
                Assert.That(clock.Started || clock.Phase.Blows, Is.False);
                Assert.That(clock.Phase.Spin01, Is.EqualTo(0f));
                Assert.That(clock.Phase.NextIn, Is.EqualTo(Pause).Within(1e-4f), "the next gust stays away");
            }

            for (int i = 0; i < 60 * 25; i++)
            {
                clock.Tick(At(0.1f, 0f), Tick);
                double time = i / 60.0;
                Assert.That(clock.Time, Is.EqualTo((float)time).Within(1e-3f));
                double since = time % (Gust + Pause);
                bool blows = since < Gust - 1e-3 || since > Gust + Pause - 1e-3;
                since = blows && since > Gust ? 0.0 : since;
                Assert.That(clock.Phase.Blows, Is.EqualTo(blows), "at " + time);
                Assert.That(clock.Phase.EndsIn, Is.EqualTo(blows ? Gust - since : 0.0).Within(2e-3));
                Assert.That(clock.Phase.NextIn, Is.EqualTo(blows ? 0.0 : Gust + Pause - since).Within(2e-3));
                Assert.That(clock.Phase.Spin01, Is.EqualTo(blows ? 1.0 : Math.Max(0.0, 1.0 - (Gust + Pause - since) / 0.6)).Within(4e-3));
            }
        }

        /// <summary>The length of a step does not move a gust: after the same time it does the same, with 30, 60, 90 or 144 steps a second.</summary>
        [Test]
        public void TheStepDoesNotMatter()
        {
            foreach (int rate in new[] { 30, 60, 90, 144 })
            {
                var clock = new WindClock(Alley, Rig.Course);
                clock.Tick(At(0.1f, 0f), 1f / rate);
                double blown = 0.0;
                for (int i = 0; i < rate * 20; i++)
                {
                    blown += clock.Phase.Blows ? 1.0 / rate : 0.0;
                    clock.Tick(At(0.1f, 0f), 1f / rate);
                }

                Assert.That(clock.Time, Is.EqualTo(20f).Within(1e-3f), rate + " steps a second");
                Assert.That(blown, Is.EqualTo(8 * Gust).Within(8.0 / rate), rate + " steps a second");
            }
        }

        /// <summary>Calm dangers: gust and pause take a quarter longer, and the way of a whole gust stays 6 m.</summary>
        [Test]
        public void ACalmWindIsSlowerAndLonger()
        {
            foreach (bool calm in new[] { false, true })
            {
                var clock = new WindClock(Alley, Rig.Course) { Calm = calm };
                clock.Restart();
                RunnerState tavi = At(8f, 0f);
                float way = 0f, blown = 0f, rested = 0f;
                clock.Tick(tavi, Tick);
                while (rested <= 0f || !clock.Phase.Blows)
                {
                    clock.Drift(tavi, out float vx, out _);
                    way += Math.Abs(vx) * Tick;
                    blown += clock.Phase.Blows ? Tick : 0f;
                    rested += clock.Phase.Blows ? 0f : Tick;
                    clock.Tick(tavi, Tick);
                }

                Assert.That(way, Is.EqualTo(6f).Within(0.09f), "calm " + calm);
                Assert.That(blown, Is.EqualTo(calm ? 1.5f : Gust).Within(1.1f * Tick), "calm " + calm);
                Assert.That(rested, Is.EqualTo(calm ? 1.625f : Pause).Within(1.1f * Tick), "calm " + calm);
            }
        }

        /// <summary>
        /// The crew does not move the wind: with it and without it everything blows in the same steps. The wind is the same for Tavi and for a
        /// co-player beside him.
        /// </summary>
        [Test]
        public void TheCrewChangesNothing()
        {
            GameLoop with = InAlley(12, false), without = InAlley(12, false);
            var pilot = new WindPilot(with.Course, with.Wind);
            for (int i = 0; i < 60 * 40 && with.Tavi.State.Area == AreaId.Zone4; i++)
            {
                RunnerInput input = pilot.Next(with.Tavi.State, SpeedLadder.TopSpeed(with.Tavi.Level));
                with.Tick(input);
                without.Tick(input, false);
                Assert.That(Rig.Bits(with.Tavi.State), Is.EqualTo(Rig.Bits(without.Tavi.State)));
                Assert.That(with.Wind.Time, Is.EqualTo(without.Wind.Time));
                Assert.That(with.Wind.Phase, Is.EqualTo(without.Wind.Phase));
            }

            Assert.That(with.Tavi.State.Area, Is.EqualTo(AreaId.Plaza4));
            V3 place = with.Course.ToWorld(AreaId.Zone4, 45f, -1f);
            with.Crew.MotionOf(0).Place(place, 0f);
            WindClock clock = ClockAt(0.3f);
            clock.Drift(with.Crew.MotionOf(0).State, out float crew, out _);
            with.Tavi.Place(place, 0f);
            clock.Drift(with.Tavi.State, out float tavi, out _);
            Assert.That(crew, Is.EqualTo(tavi));
            Assert.That(crew, Is.EqualTo(-5f));
        }

        /// <summary>Whoever stands in the first two columns ends at the railing. From the third one on the first gust takes him off the deck.</summary>
        [Test]
        public void TheRailingHoldsAndTheOpenDeckDoesNot()
        {
            for (int column = 0; column < 10; column++)
            {
                WindClock clock = ClockAt(0f);
                RunnerMotion runner = Rig.Runner(12, Rig.Course.ToWorld(AreaId.Zone4, 9f + (18f * column), 0f));
                runner.Bodies = new DangerClock[] { clock };
                float falls = -1f;
                for (int i = 0; i < 60 * 8 && falls < 0f; i++)
                {
                    clock.Tick(At(1f, 0f), Tick);
                    runner.Tick(default, Tick);
                    falls = runner.State.Grounded ? -1f : i * Tick;
                }

                if (column < 2)
                {
                    Assert.That(falls, Is.EqualTo(-1f), "column " + (column + 1));
                    Assert.That(runner.State.U * Alley.wind.push[column], Is.EqualTo(3f - CourseMap.RunnerRadius).Within(0.01f), "at the railing");
                }
                else
                {
                    Assert.That(falls, Is.InRange(0.5f, 0.8f), "column " + (column + 1));
                }
            }
        }

        /// <summary>
        /// Both ways lead to plaza 4: waiting from level 5 on, leaning from level 12 on, up to the highest level, with calm dangers too, and
        /// wherever he comes through the gate. He never leaves the deck.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="waits">Waits for each pause.</param>
        [TestCase(5, true)]
        [TestCase(12, true)]
        [TestCase(12, false)]
        [TestCase(20, true)]
        [TestCase(20, false)]
        [TestCase(40, true)]
        [TestCase(40, false)]
        [TestCase(52, true)]
        [TestCase(52, false)]
        public void BothWaysLeadThrough(int level, bool waits)
        {
            foreach (bool calm in new[] { false, true })
            {
                for (int wait = 0; wait < 10; wait++)
                {
                    GameLoop game = InAlley(level, calm);
                    var pilot = new WindPilot(game.Course, game.Wind) { Waits = waits };
                    float widest = 0f;
                    string run = "level " + level + " calm " + calm + " wait " + wait;
                    for (int i = 0; i < 60 * 90 && game.Tavi.State.Area == AreaId.Zone4; i++)
                    {
                        game.Tick(i < wait * 15 ? default : pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(level)), false);
                        Assert.That(game.Tavi.State.Grounded, Is.True, run + ": off the deck at m " + game.Tavi.State.M);
                        widest = Math.Max(widest, Math.Abs(game.Tavi.State.U + (game.Tavi.State.M < 6f ? 1f : 0f)));
                    }

                    Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza4), run);
                    Assert.That(widest, Is.LessThan(2.3f), run + ": far from the edges");
                    if (wait == 0)
                    {
                        Console.WriteLine(run + " waits " + waits + ": " + game.Rules.ZoneTimes[3].ToString("0.0") + " s, farthest from the middle " + widest.ToString("0.00") + " m");
                    }
                }
            }
        }

        /// <summary>
        /// The times of the design: at level 12 one column in each pause takes about 25 s and leaning about 19 s; whoever leaves it to his
        /// speed waits below level 10 and leans from there on.
        /// </summary>
        [Test]
        public void TheTimesOfTheDesign()
        {
            Assert.That(TimeThrough(12, true), Is.EqualTo(25f).Within(2f));
            Assert.That(TimeThrough(12, false), Is.EqualTo(19f).Within(2f));
            Assert.That(TimeThrough(9, null), Is.EqualTo(TimeThrough(9, true)));
            Assert.That(TimeThrough(10, null), Is.EqualTo(TimeThrough(10, false)));
        }

        /// <summary>Level 5 is through a column of 10 m in one pause: with a running start it is in the wind for less than a tenth of a second.</summary>
        [Test]
        public void LevelFiveCrossesAColumnInOnePause()
        {
            GameLoop game = InAlley(5, false);
            var pilot = new WindPilot(game.Course, game.Wind);
            var blown = new float[10];
            for (int i = 0; i < 60 * 90 && game.Tavi.State.Area == AreaId.Zone4; i++)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(5)), false);
                int column = game.Tavi.State.Area == AreaId.Zone4 ? game.Wind.ColumnAt(game.Tavi.State.M) : -1;
                blown[Math.Max(0, column)] += column >= 0 && game.Wind.Phase.Blows ? Tick : 0f;
            }

            Assert.That(blown, Has.All.LessThan(0.1f));
        }

        /// <summary>
        /// Level 45 makes two columns and the pocket between them in one pause: 28 m in 1.3 s. Only 13 ms are to spare, less than a step, so he
        /// has to be at the line in the step in which the gust ends. In the step before or after it the wind carries him by one step of it,
        /// 8 cm. By the clock level 44 is 8 ms short, and the length of a step just makes up for it; level 43 never makes it.
        /// </summary>
        [Test]
        public void LevelFortyFiveMakesTwoColumnsInAPause()
        {
            Assert.That(28f / SpeedLadder.TopSpeed(45), Is.LessThan(Pause));
            Assert.That(28f / SpeedLadder.TopSpeed(44), Is.GreaterThan(Pause));
            Assert.That(LeastDriftOverTwoColumns(45), Is.EqualTo(0f).Within(1e-3f));
            Assert.That(LeastDriftOverTwoColumns(43), Is.GreaterThan(0.9f * Alley.wind.speed * Tick));
        }

        // How far the wind carries one who runs straight on over columns 3 and 4, with the best of many places to start from.
        private static float LeastDriftOverTwoColumns(int level)
        {
            float least = float.MaxValue;
            for (float before = 4.2f; before < 5.4f; before += 0.02f)
            {
                // From a stand 0.4 s before the gust ends. In them he runs some 4.7 m.
                WindClock clock = ClockAt(Gust - 0.4f);
                RunnerMotion runner = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Zone4, 40f - before, 0f));
                runner.Bodies = new DangerClock[] { clock };
                float carried = 0f;
                while (runner.State.M < 68f)
                {
                    float u = runner.State.U;
                    clock.Tick(At(1f, 0f), Tick);
                    runner.Tick(Rig.Push(), Tick);
                    carried += Math.Abs(runner.State.U - u);
                }

                least = Math.Min(least, carried);
            }

            return least;
        }

        /// <summary>After a knock-out the gust ends that blows, and no other one follows until Tavi runs again. Then the clock goes on.</summary>
        [Test]
        public void ItRestsWhileTaviIsOut()
        {
            WindClock clock = ClockAt(0.4f);
            RunnerState tavi = At(45f, 0f);
            tavi.Mode = RunnerMode.KnockedOut;
            float blown = 0f;
            for (int i = 0; i < 600; i++)
            {
                clock.Tick(tavi, Tick);
                blown += clock.Phase.Blows ? Tick : 0f;
            }

            Assert.That(blown, Is.EqualTo(Gust - 0.4f).Within(1.5f * Tick));
            tavi.Mode = RunnerMode.Scripted;
            clock.Tick(tavi, Tick);
            float next = clock.Phase.NextIn;
            Assert.That(next, Is.EqualTo(Pause).Within(1.5f * Tick), "a whole pause is left");
            clock.Tick(At(0.4f, 0f), Tick);
            Assert.That(clock.Phase.NextIn, Is.EqualTo(next - Tick).Within(1e-3f));
        }

        /// <summary>
        /// The lean: the stick goes against the wind by as much as it carries, what is left goes along the road, and in calm air it is the
        /// wish itself.
        /// </summary>
        [Test]
        public void TheLeanHoldsTheLine()
        {
            var wish = new RunnerInput { MoveZ = 1f, JumpHeld = true };
            RunnerInput calm = WindLean.Against(wish, 0f, 10f);
            Assert.That(calm.MoveX, Is.EqualTo(0f));
            Assert.That(calm.MoveZ, Is.EqualTo(1f));
            foreach (int level in new[] { 12, 20, 40 })
            {
                float top = SpeedLadder.TopSpeed(level);
                RunnerInput lean = WindLean.Against(wish, -5f, top);
                Assert.That(lean.MoveX * top, Is.EqualTo(5f).Within(1e-3f));
                Assert.That(lean.JumpHeld, Is.True);
                double degrees = Math.Atan2(lean.MoveX, lean.MoveZ) * 180.0 / Math.PI;
                Assert.That(degrees, Is.EqualTo(level == 12 ? 29.4 : level == 20 ? 22.6 : 14.5).Within(0.5), "level " + level);
            }

            DangerView danger = default;
            ClockAt(0.1f).Fill(ref danger);
            Assert.That(WindLean.Drift(Alley.wind, danger, 45f, 0f, 0.1f), Is.EqualTo(-5f).Within(1e-3f));
            Assert.That(WindLean.Drift(Alley.wind, danger, 55f, 0f, 0.1f), Is.EqualTo(0f));
            Assert.That(WindLean.Drift(Alley.wind, danger, 80f, 0f, 0.1f), Is.EqualTo(5f).Within(1e-3f));
            Assert.That(WindLean.BlowsIn(danger, 1f), Is.True);
            Assert.That(WindLean.BlowsIn(danger, 1.2f), Is.False);
        }

        // ---- the game around it

        private static float TimeThrough(int level, bool? waits)
        {
            GameLoop game = InAlley(level, false);
            var pilot = new WindPilot(game.Course, game.Wind) { Waits = waits };
            while (game.Tavi.State.Area == AreaId.Zone4 && game.Time < 90.0)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(level)), false);
            }

            return (float)game.Time;
        }

        private static GameLoop InAlley(int level, bool calm)
        {
            var progress = new ProgressData { level = level, crew = 2, calmDangers = calm, medals = GearTable.HeadStartFee(4) };
            for (int zone = 0; zone < 3; zone++)
            {
                progress.zones[zone].cleared = true;
            }

            var game = new GameLoop(progress);
            Assert.That(game.StartAt(4), Is.True);
            return game;
        }

        // A clock some seconds after Tavi crossed the gate.
        private static WindClock ClockAt(float seconds)
        {
            var clock = new WindClock(Alley, Rig.Course);
            clock.Tick(At(0.1f, 0f), Tick);
            for (int i = 0; i < (int)Math.Round(seconds / Tick); i++)
            {
                clock.Tick(At(0.1f, 0f), Tick);
            }

            return clock;
        }

        private static RunnerState At(float m, float u)
        {
            return new RunnerState { Area = AreaId.Zone4, M = m, U = u, Feet = Rig.Course.ToWorld(AreaId.Zone4, m, u), Grounded = true, Mode = RunnerMode.Run };
        }
    }
}
