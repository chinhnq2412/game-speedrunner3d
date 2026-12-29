using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>T3: the motor on flat ground, on the slope and at every fixed obstacle, and F1: Tavi and Enta share it.</summary>
    public sealed class MotorTests
    {
        private const float Tick = Rig.Step;

        /// <summary>Up to speed and stop follow from 60 and 80 m/s², whatever the level.</summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(17)]
        [TestCase(34)]
        [TestCase(52)]
        public void SpeedsUpAndStops(int level)
        {
            float top = SpeedLadder.TopSpeed(level);
            MotorTrial.SpeedUpAndStop(level, out float up, out float stop);
            Assert.That(up, Is.EqualTo(top / 60f).Within(Tick + 1e-4f));
            Assert.That(stop, Is.EqualTo(top / 80f).Within(Tick + 1e-4f));
        }

        /// <summary>From rest the runner covers v squared / 2a, because the way uses the mean of the old and the new speed.</summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(52)]
        public void WayUsesTheMeanSpeed(int level)
        {
            float top = SpeedLadder.TopSpeed(level);
            RunnerMotion runner = Rig.Runner(level, default, 0f, new FlatCourse());
            int ticks = 0;
            while (Rig.SpeedOf(runner) < top - 1e-3f)
            {
                runner.Tick(Rig.Push(), Tick);
                ticks++;
            }

            float time = ticks * Tick;
            float exact = top * top / 120f + top * (time - top / 60f);
            Assert.That(runner.State.Feet.Z, Is.EqualTo(exact).Within(0.004f));
        }

        /// <summary>A full jump is 2.0 m high and lasts 0.80 s; its length is 0.80 s of running.</summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(17)]
        [TestCase(34)]
        [TestCase(52)]
        public void FullJump(int level)
        {
            MotorTrial.Jump(level, true, out float length, out float height, out float time);
            Assert.That(height, Is.EqualTo(2f).Within(0.01f));
            Assert.That(time, Is.EqualTo(0.8f).Within(Tick * 0.5f));
            Assert.That(length, Is.EqualTo(SpeedLadder.TopSpeed(level) * 0.8f).Within(0.02f));
        }

        /// <summary>A short hop is 0.8 to 1.0 m high and lasts 0.46 to 0.50 s.</summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(52)]
        public void ShortHop(int level)
        {
            MotorTrial.Jump(level, false, out _, out float height, out float time);
            Assert.That(height, Is.InRange(0.8f, 1f));
            Assert.That(time, Is.InRange(0.46f, 0.5f + 1e-3f));
        }

        /// <summary>A press in the air up to 0.15 s before the landing still jumps; an earlier one does not.</summary>
        /// <param name="ticksBefore">Fixed steps before the landing.</param>
        /// <param name="jumps">Whether a second jump follows.</param>
        [TestCase(9, true)]
        [TestCase(12, false)]
        public void JumpBuffer(int ticksBefore, bool jumps)
        {
            RunnerMotion runner = Rig.Runner(0, default, 0f, new FlatCourse());
            runner.Tick(Rig.Push(0f, true, true), Tick);
            for (int i = 1; i < 48 - ticksBefore; i++)
            {
                runner.Tick(Rig.Push(0f, false, true), Tick);
            }

            runner.Tick(Rig.Push(0f, true, true), Tick);
            int jumped = 0;
            runner.TookOff += () => jumped++;
            for (int i = 0; i < 20; i++)
            {
                runner.Tick(Rig.Push(0f, false, true), Tick);
            }

            Assert.That(jumped, Is.EqualTo(jumps ? 1 : 0));
        }

        /// <summary>A press up to 0.12 s behind an edge still jumps; a later one does not.</summary>
        /// <param name="ticksBehind">Fixed steps after the first one without ground.</param>
        /// <param name="jumps">Whether the runner jumps.</param>
        [TestCase(6, true)]
        [TestCase(9, false)]
        public void CoyoteTime(int ticksBehind, bool jumps)
        {
            RunnerMotion runner = Rig.Runner(0, default, 0f, new FlatCourse { GapFrom = 5f, GapTo = 50f });
            while (runner.State.Grounded)
            {
                runner.Tick(Rig.Push(), Tick);
            }

            for (int i = 1; i < ticksBehind; i++)
            {
                runner.Tick(Rig.Push(), Tick);
            }

            runner.Tick(Rig.Push(0f, true, true), Tick);
            Assert.That(runner.State.Velocity.Y > 0f, Is.EqualTo(jumps));
        }

        /// <summary>Behind an edge the runner has fallen from 0.5 m below the deck on, and no deck below that height catches it.</summary>
        [Test]
        public void FallenRunnersDoNotLand()
        {
            RunnerMotion runner = Rig.Runner(0, new V3(0f, 0f, 4f), 0f, new FlatCourse { GapFrom = 5f, GapTo = 7.5f });
            float lowest = 0f;
            for (int i = 0; i < 90; i++)
            {
                runner.Tick(Rig.Push(), Tick);
                lowest = Math.Min(lowest, runner.State.Feet.Y);
                if (runner.State.Mode == RunnerMode.Fallen)
                {
                    Assert.That(runner.State.Feet.Z, Is.LessThan(7.5f + 1e-3f), "the side of the next deck holds a fallen runner");
                }
            }

            Assert.That(runner.State.Mode, Is.EqualTo(RunnerMode.Fallen));
            Assert.That(lowest, Is.LessThan(-5f));
        }

        /// <summary>
        /// Uphill the runner makes 85% of its speed along the slope, downhill it keeps the ground and its full speed. Lane 1 has no shelter.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(17)]
        [TestCase(34)]
        [TestCase(52)]
        public void Slope(int level)
        {
            CourseMap course = Rig.OpenCourse();
            float top = SpeedLadder.TopSpeed(level);
            RunnerMotion runner = Rig.Runner(level, course.ToWorld(AreaId.Zone3, 10f, MotorTrial.FreeLaneU), 0f, course);
            for (int i = 0; i < 60; i++)
            {
                runner.Tick(Rig.Push(), Tick);
            }

            float from = runner.State.M;
            for (int i = 0; i < 120; i++)
            {
                runner.Tick(Rig.Push(), Tick);
                Assert.That(runner.State.Grounded, Is.True);
            }

            Assert.That((runner.State.M - from) / 2f, Is.EqualTo(top * 0.85f).Within(top * 0.01f));
            runner.Place(course.ToWorld(AreaId.Zone3, 150f, MotorTrial.FreeLaneU), 180f);
            for (int i = 0; i < 60; i++)
            {
                runner.Tick(Rig.Push(180f), Tick);
                Assert.That(runner.State.Grounded, Is.True, "ground lost downhill");
            }

            from = runner.State.M;
            for (int i = 0; i < 60; i++)
            {
                runner.Tick(Rig.Push(180f), Tick);
                Assert.That(runner.State.Grounded, Is.True, "ground lost downhill");
            }

            Assert.That(from - runner.State.M, Is.EqualTo(top).Within(top * 0.01f));
        }

        /// <summary>
        /// A jump on Tumble Hill ends on the hill: down it, up it and across it, short and full, from every place of the ramp and from the
        /// flat ground before and behind it. The ground falls away under a runner who jumps downhill, and that is no fall from an island.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(8)]
        [TestCase(12)]
        [TestCase(17)]
        [TestCase(34)]
        [TestCase(52)]
        public void AJumpOnTheHillLandsOnTheHill(int level)
        {
            CourseMap course = Rig.OpenCourse();
            foreach (float degrees in new[] { 180f, 0f, 150f, 90f })
            {
                foreach (bool held in new[] { true, false })
                {
                    for (float m = 2f; m < 159f; m += 4f)
                    {
                        JumpOnce(course, level, m, degrees, held);
                    }
                }
            }
        }

        /// <summary>None of the four fences lets a runner through outside its mouth, at any speed and from any angle.</summary>
        /// <param name="number">Number of the box, 0 for A.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void NoFenceIsCrossed(int number)
        {
            foreach (int level in MotorTrial.Levels)
            {
                Assert.That(MotorTrial.FencesCrossed(level, number), Is.EqualTo(0), "level " + level);
            }
        }

        /// <summary>No fence is crossed at any speed and from any angle.</summary>
        [Test]
        public void FencesHold()
        {
            CourseMap course = Rig.Course;
            float limit = course.ToWorld(AreaId.Zone2, 24f, 0f).Z - 0.8f + 1e-3f;
            foreach (int level in MotorTrial.Levels)
            {
                for (int degrees = -75; degrees <= 75; degrees += 5)
                {
                    RunnerMotion runner = Rig.Runner(level, course.ToWorld(AreaId.Zone2, 12f, 9f), 0f, course);
                    for (int i = 0; i < 90; i++)
                    {
                        runner.Tick(Rig.Push(degrees), Tick);
                        if (Math.Abs(runner.State.U - 9f) < 3.5f)
                        {
                            Assert.That(runner.State.Feet.Z, Is.LessThan(limit), "level " + level + ", " + degrees + " degrees");
                        }
                    }
                }
            }
        }

        /// <summary>
        /// Slide rule: a runner who meets a post, a stand, a prop or a fence end at 45 degrees loses less than 0.2 s against a free
        /// run, at levels 4 and 20.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(4)]
        [TestCase(20)]
        public void SlidesAlongEveryObstacle(int level)
        {
            foreach (KeyValuePair<string, float[]> spot in MotorTrial.RoundObstacles())
            {
                float behind = spot.Value.Length > 3 ? spot.Value[3] : MotorTrial.Behind;
                float loss = MotorTrial.LossAt(level, spot.Value[0], spot.Value[1], spot.Value[2], behind);
                TestContext.WriteLine(spot.Key + " at level " + level + ": " + loss + " s");
                Assert.That(loss, Is.LessThan(0.2f), spot.Key + " at level " + level);
            }
        }

        /// <summary>F1: the same input at the same level gives the same path to the last bit, whoever the runner is.</summary>
        [Test]
        public void SameInputSamePath()
        {
            RunnerMotion tavi = Rig.Runner(3, Rig.Course.ToWorld(AreaId.Zone1, 1f, 0f));
            RunnerMotion enta = Rig.Runner(3, Rig.Course.ToWorld(AreaId.Zone1, 1f, 0f));
            var random = new Random(20261224);
            float turn = 0f;
            bool held = false;
            int steps = 0;
            tavi.Stepped += () => steps++;
            enta.Stepped += () => steps -= 1;
            for (int i = 0; i < 60 * 60; i++)
            {
                turn += (float)(random.NextDouble() - 0.5) * 30f;
                bool press = random.Next(40) == 0;
                held = press || (held && random.Next(12) != 0);
                RunnerInput input = Rig.Push(turn, press, held);
                tavi.Tick(input, Tick);
                enta.Tick(input, Tick);
                Assert.That(Rig.Bits(enta.State), Is.EqualTo(Rig.Bits(tavi.State)), "step " + i);
                if (tavi.State.Mode == RunnerMode.Fallen && tavi.State.Feet.Y < -5f)
                {
                    V3 back = Rig.Course.ReturnPoint(tavi.State.Deck, tavi.LeftDeckM);
                    Assert.That(enta.LeftDeckM, Is.EqualTo(tavi.LeftDeckM));
                    tavi.Place(back, 0f);
                    enta.Place(back, 0f);
                    turn = 0f;
                }
            }

            Assert.That(steps, Is.EqualTo(0));
        }

        /// <summary>The Spin Ring gives the steps of running, stays in place, and is left by a jump or a push to the side.</summary>
        [Test]
        public void SpinRing()
        {
            RunnerMotion runner = Rig.Runner(0, default);
            int steps = 0;
            runner.Stepped += () => steps++;
            Assert.That(runner.EnterRing(), Is.True);
            for (int i = 0; i < 60 * 60; i++)
            {
                runner.Tick(default, Tick);
            }

            Assert.That(steps, Is.InRange(178, 180));
            Assert.That(runner.State.Feet.Z, Is.EqualTo(0f));
            for (int i = 0; i < 11; i++)
            {
                runner.Tick(Rig.Push(90f), Tick);
            }

            Assert.That(runner.State.Mode, Is.EqualTo(RunnerMode.Ring));
            runner.Tick(Rig.Push(90f), Tick);
            Assert.That(runner.State.Mode, Is.EqualTo(RunnerMode.Run));
            Assert.That(runner.EnterRing(), Is.True);
            runner.Tick(new RunnerInput { JumpPressed = true, JumpHeld = true }, Tick);
            Assert.That(runner.State.Mode, Is.EqualTo(RunnerMode.Air));
            RunnerMotion inZone = Rig.Runner(0, Rig.Course.ToWorld(AreaId.Zone1, 5f, 0f));
            Assert.That(inZone.EnterRing(), Is.False);
        }

        /// <summary>The stick: a quarter of the speed just outside the dead zone, all of it at the end, relative to the camera.</summary>
        [Test]
        public void StickIsReadRelativeToTheCamera()
        {
            RunnerInput input = RunIntent.FromStick(0f, 1f, false, false, 90f);
            Assert.That(input.MoveX, Is.EqualTo(1f).Within(1e-5f));
            Assert.That(input.MoveZ, Is.EqualTo(0f).Within(1e-5f));
            input = RunIntent.FromStick(-0.01f, 0f, false, false, 0f);
            Assert.That(input.MoveX, Is.EqualTo(-0.2575f).Within(1e-4f));
            Assert.That(RunIntent.FromStick(0f, 0f, true, true, 0f).JumpPressed, Is.True);
            input = RunIntent.AutoRun(1f, 0f, false, false, 0f);
            Assert.That(input.MoveX, Is.EqualTo(0.8660f).Within(1e-3f));
            Assert.That(RunIntent.AutoRun(0f, -1f, false, false, 0f).MoveZ, Is.EqualTo(0f));
            Assert.That(RunIntent.AutoRun(0f, 1f, false, false, 0f).MoveZ, Is.EqualTo(1f).Within(1e-5f));
        }

        // Runs up for half a second, jumps, and must stand on the ground again before two seconds are over, never below it.
        private static void JumpOnce(CourseMap course, int level, float m, float degrees, bool held)
        {
            string way = "level " + level + ", m " + m + ", " + degrees + " degrees, held " + held;
            RunnerMotion runner = Rig.Runner(level, course.ToWorld(AreaId.Zone3, m, MotorTrial.FreeLaneU), degrees, course);
            for (int i = 0; i < 30; i++)
            {
                runner.Tick(Rig.Push(degrees), Tick);
            }

            Assert.That(runner.State.Grounded, Is.True, way);
            bool full = false;
            runner.Landed += value => full = value;
            runner.Tick(Rig.Push(degrees, true, held), Tick);
            Assert.That(runner.State.Grounded, Is.False, way);
            for (int i = 0; i < 120 && !runner.State.Grounded; i++)
            {
                runner.Tick(Rig.Push(degrees, false, held), Tick);
                V3 feet = runner.State.Feet;
                Assert.That(runner.State.Mode, Is.Not.EqualTo(RunnerMode.Fallen), way + ", fell at m " + runner.State.M);
                Assert.That(feet.Y, Is.GreaterThanOrEqualTo(course.RoadY(feet.Z) - 0.01f), way + ", below the ground at m " + runner.State.M);
            }

            Assert.That(runner.State.Grounded, Is.True, way + ", still in the air");

            // How hard he lands follows from the jump, also where he lands higher than he left. Downhill a short one falls far as well. At a
            // high level the hill meets a jump on its way up, and it ends before it was a full one.
            Assert.That(full || !held || (degrees < 90f && level > 12), Is.True, way + ", a full jump lands softly");
            Assert.That(full && !held && degrees <= 90f, Is.False, way + ", a tap lands hard");
            Assert.That(runner.State.Area, Is.EqualTo(AreaId.Zone3).Or.EqualTo(AreaId.Plaza2).Or.EqualTo(AreaId.Plaza3), way);
        }
    }
}
