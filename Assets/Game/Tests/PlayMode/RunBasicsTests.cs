using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V1 to V4: the first level, the steps with their sparks and keys, the Spin Ring and the clean line through zone 1, in the real
    /// scene and with the stick going through the input hub.
    /// </summary>
    public sealed class RunBasicsTests : WorldFixture
    {
        private const float FirstLevelWithin = 8f;
        private const float StepsPerSecond = 3f;
        private const float CleanLine = 28.3f;

        /// <summary>V1: a new player who only pushes the stick forward has level 1 in under 8 s.</summary>
        [Test]
        public void FirstLevelComesWithinEightSeconds()
        {
            Assert.That(Saved.level, Is.EqualTo(0));
            Stage.Stick(0f, 1f);
            float took = Stage.RunUntil(() => Saved.level > 0, 12f);
            Assert.That(took, Is.InRange(3f, FirstLevelWithin), "seconds to level 1");
            Assert.That(Session.Hud.Level, Is.EqualTo(1), "the interface shows it");
        }

        /// <summary>V2: three steps a second at every level; each gives the sparks of one step once and presses the key under the foot.</summary>
        /// <param name="level">Level, held.</param>
        /// <param name="speed">Speed of that level in m/s.</param>
        [TestCase(0, 6f)]
        [TestCase(20, 13f)]
        [TestCase(52, 24f)]
        public void EveryStepIsOneKeyAndOneSpark(int level, float speed)
        {
            Stage.HeldLevel = level;
            int steps = 0;
            float between = 0f;
            float fastest = 0f;
            for (int run = 0; run < 3; run++)
            {
                // From the back of the hall straight to the gate, three times: at 24 m/s it is a short way.
                Session.OpenHall("S0");
                Stage.Put(AreaId.Hall, -15f, 0f, 0f);
                Stage.Head(0f);
                int last = -1;
                for (int i = 0; i < 400 && Session.Tavi.Feet.Z < 28f; i++)
                {
                    long before = Session.Steps;
                    Stage.Step();
                    fastest = Mathf.Max(fastest, Stage.Speed);
                    if (Session.Steps == before)
                    {
                        // The level is held, and with it the sparks are 0 again before each fixed step.
                        Assert.That(Saved.sparks, Is.EqualTo(0.0), "sparks without a step");
                        if (last >= 0 && i - last == 6)
                        {
                            Assert.That(DepthOf(Session.LastKey), Is.EqualTo(0.07f).Within(0.004f), "the key is down 0.1 s after the step");
                        }

                        continue;
                    }

                    Assert.That(Session.Steps, Is.EqualTo(before + 1), "one step at a time");
                    // The highest level collects no more.
                    double sparks = level < SpeedLadder.MaxLevel ? ProgressRules.SparksPerStep(Saved, 1) : 0.0;
                    Assert.That(Saved.sparks, Is.EqualTo(sparks).Within(1e-6), "the sparks of one step");
                    Assert.That(Session.LastKey, Is.GreaterThanOrEqualTo(0).And.EqualTo(Stage.Floor.FindKey(AreaId.Hall, Session.LastFoot.X, Session.LastFoot.Z)), "the key under the foot");
                    Assert.That(Flat(Session.LastFoot, Session.Tavi.Feet), Is.LessThan(1.5f), "the foot is at the runner");
                    if (last >= 0)
                    {
                        between += (i - last) * Dt;
                        steps++;
                    }

                    last = i;
                }
            }

            Assert.That(fastest, Is.EqualTo(speed).Within(0.05f), "top speed of the level");
            Assert.That(steps, Is.GreaterThanOrEqualTo(8));
            Assert.That(steps / between, Is.EqualTo(StepsPerSecond).Within(0.05f * StepsPerSecond), "steps a second");
        }

        /// <summary>V3: 60 s in the Spin Ring give the steps and the sparks of 60 s of running in the hall, and Tavi stays where he is.</summary>
        [Test]
        public void SpinRingIsWorthRunning()
        {
            Stage.HeldLevel = 4;
            Stage.Draws = false;
            double run = 0.0;
            long steps = Session.Steps;
            Stage.Stepped += () => run += Saved.sparks;

            // A circle of 6 m around the empty middle of the hall.
            Stage.Put(AreaId.Hall, -6f, 0f, 90f);
            float yaw = 90f;
            for (int i = 0; i < 3600; i++)
            {
                Stage.Head(yaw);
                Stage.Step();
                yaw -= SpeedLadder.TopSpeed(4) / 6f * Mathf.Rad2Deg * Dt;
            }

            long ran = Session.Steps - steps;
            double byRunning = run;
            Assert.That(ran, Is.EqualTo(180).Within(9), "steps of a minute of running");
            Stage.LetGo();
            Session.OpenHall("S2");
            Session.Command(UiCommand.RingToggle, 0);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Ring));
            V3 at = Session.Tavi.Feet;
            run = 0.0;
            steps = Session.Steps;
            Stage.Run(60f);
            Assert.That(Session.Steps - steps, Is.EqualTo(ran).Within(5), "steps in the ring and on the ground");
            Assert.That(run, Is.EqualTo(byRunning).Within(0.03 * byRunning), "sparks in the ring and on the ground");
            Assert.That(Flat(Session.Tavi.Feet, at), Is.LessThan(1e-3f), "he stays in his place");
        }

        /// <summary>V3: a jump leaves the ring at once, a push to the side after 0.2 s; a push ahead does not.</summary>
        [Test]
        public void SpinRingHasTwoWaysOut()
        {
            Session.Command(UiCommand.RingToggle, 0);
            Stage.Head(0f);
            Stage.Run(1.5f);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Ring), "running straight ahead stays inside");
            Stage.Head(90f);
            float pushed = Stage.RunUntil(() => Session.Tavi.Mode != RunnerMode.Ring, 1f);
            Assert.That(pushed, Is.EqualTo(RunnerMotion.RingExitTime).Within(2f * Dt), "seconds of a push to the side");
            Stage.LetGo();
            Stage.Run(0.5f);
            Session.Command(UiCommand.RingToggle, 0);
            Stage.Run(1f);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Ring), "he is in again");
            Stage.Jump();
            Stage.Step(2);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Air), "a jump leaves the ring");
        }

        /// <summary>V3: the ring works on the plaza and not in a zone.</summary>
        [Test]
        public void SpinRingNeedsQuietGround()
        {
            Stage.Enter(AreaId.Zone1, 10f);
            Session.Command(UiCommand.RingToggle, 0);
            Stage.Step();
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Run), "not in a zone");
            Assert.That(Session.Hud.RingAllowed, Is.False);
            Stage.Enter(AreaId.Plaza1, 8f);
            Session.Command(UiCommand.RingToggle, 0);
            Stage.Step();
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Ring), "on a plaza");
        }

        /// <summary>V4: the automatic player clears zone 1 at level 1 within a fifth of the clean line, without a fall.</summary>
        [Test]
        public void ZoneOneAtItsLevel()
        {
            Stage.HeldLevel = 1;
            Stage.Draws = false;
            int falls = 0;
            Stage.Stepped += () => falls += (Session.Events & RunEvents.Fell) != 0 ? 1 : 0;
            var pilot = new RunPilot(Session.Course);
            pilot.Begin();
            float took = Stage.Drive(pilot, () => (Session.Events & RunEvents.ArchCrossed) != 0, 60f);
            Assert.That(took, Is.GreaterThan(0f), "zone 1 was not cleared; Tavi is at m " + Session.Tavi.M + " of " + Session.Tavi.Area);
            Assert.That(falls, Is.EqualTo(0));
            Assert.That(Session.Rules.ZoneTimes[0], Is.EqualTo(CleanLine).Within(0.2f * CleanLine), "seconds in zone 1");
            Assert.That(Session.Rules.ClearedZone, Is.EqualTo(1));
        }
    }
}
