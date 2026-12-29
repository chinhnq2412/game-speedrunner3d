using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// A phone does not draw its pictures at an even rate: one takes 8 ms, the next one 100. The engine drives the game here on its own
    /// clock, with such pictures. The run must not depend on them, a finger must count the same in each, and what is seen must move as
    /// far as the picture took time. Each measure is taken a second time of something that is wrong on purpose, and has to find it.
    /// </summary>
    public sealed class UnevenFramesTests : WorldFixture
    {
        // Milliseconds of one picture after the other. 100 ms is what a phone takes when it loads or gets a message.
        private static readonly int[] Uneven = { 16, 33, 11, 50, 22, 8, 100, 16, 25, 67 };
        private static readonly int[] Fast = { 8 };
        private static readonly int[] Even = { 1000 / 60 };

        private const float TopSpeed = 6f;

        // Metres that a picture may be off; measured is 0.0005. Without the way between two steps it would be 0.07.
        private const float Accurate = 0.002f;
        private const float JumpSeconds = 1.2f;

        private float _longest;
        private int _jumps, _steps, _finger;
        private bool _emptyPicture;
        private Fingers _fingers;

        // What comes to a tap on purpose, to try the count: a game that forgets it in a picture without a step, or one more tap.
        private enum Extra
        {
            None,
            ForgetsWithoutAStep,
            SecondTap
        }

        /// <summary>Notes how long a picture may be for the engine.</summary>
        [SetUp]
        public void NoteTheClock()
        {
            _longest = Time.maximumDeltaTime;
        }

        /// <summary>Gives the clock of the engine back, and takes the touch screen away.</summary>
        [TearDown]
        public void EvenAgain()
        {
            Time.captureDeltaTime = 0f;
            Time.maximumDeltaTime = _longest;
            _fingers?.Dispose();
            _fingers = null;
        }

        /// <summary>Tavi and the camera move with the clock in every picture, however long it took.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator WhatIsSeenMovesWithTheClock()
        {
            Stage.Put(AreaId.Hall, -15f, 0f, 0f);
            Stage.Head(0f);
            Stage.Run(1f);
            Session.Manual = false;
            Pictures(Uneven, 0);
            yield return null;
            Pictures(Uneven, 1);
            yield return null;

            // The same measure for all three. The last one is the place of the last step, without what lies between two steps: that is how
            // a jerking picture looks.
            var body = new Mover(Stage.Tavi.Position.z);
            var eye = new Mover(Stage.View.View.transform.position.z);
            var step = new Mover(Session.Tavi.Feet.Z);
            float time = 0f;
            int before = Session.Step;
            const int pictures = 60;
            for (int i = 0; i < pictures; i++)
            {
                Pictures(Uneven, i + 2);
                yield return null;
                float way = TopSpeed * Time.deltaTime;
                time += Time.deltaTime;
                body.Picture(Stage.Tavi.Position.z, way);
                eye.Picture(Stage.View.View.transform.position.z, way);
                step.Picture(Session.Tavi.Feet.Z, way);
            }

            TestContext.WriteLine(pictures + " pictures in " + time + " s: Tavi is off by at most " + body.Worst + " m, the camera by " + eye.Worst +
                " m; without the way between two steps it would be " + step.Worst + " m");
            Assert.That((Session.Step - before) * Dt, Is.EqualTo(time).Within(0.02f), "seconds of the game");
            Assert.That(body.Worst, Is.LessThan(Accurate), "metres that Tavi is off in a picture");
            Assert.That(eye.Worst, Is.LessThan(Accurate), "metres that the camera is off in a picture");
            Assert.That(step.Worst, Is.GreaterThan(10f * Accurate), "the measure finds a picture that jerks");
        }

        /// <summary>Every co-player is seen between his last two steps, as far as the clock has come.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheCrewIsSeenBetweenTwoSteps()
        {
            Stage.SetLevel(4);
            Stage.Enter(AreaId.Zone1, 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            int count = Session.Crew.Crew.Count;
            var last = new V3[count];
            var now = new V3[count];
            void Note()
            {
                for (int i = 0; i < count; i++)
                {
                    last[i] = now[i];
                    now[i] = Session.Crew.Crew[i].State.Feet;
                }

                Stage.Follow(pilot.Next(Session.Tavi, Session.Danger, Dt));
            }

            Session.Stepped += Note;
            Stage.Step(2);
            Session.Manual = false;
            float worst = 0f;
            float worstStep = 0f;
            int seen = 0;
            for (int picture = 0; picture < 240; picture++)
            {
                Pictures(Uneven, picture);
                yield return null;
                float share = Mathf.Clamp01((float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Dt));
                for (int i = 0; i < count; i++)
                {
                    // Who was put somewhere else in this step is there at once; who stands says nothing.
                    float way = Flat(last[i], now[i]);
                    if (!Stage.Crew.Shown[i].Drawn || way > 0.5f || way < 0.05f)
                    {
                        continue;
                    }

                    var between = new V3(Mathf.Lerp(last[i].X, now[i].X, share), 0f, Mathf.Lerp(last[i].Z, now[i].Z, share));
                    worst = Mathf.Max(worst, Flat(Stage.Crew.Shown[i].State.Feet, between));
                    worstStep = Mathf.Max(worstStep, Flat(now[i], between));
                    seen++;
                }
            }

            Session.Stepped -= Note;
            TestContext.WriteLine(seen + " running co-players in the pictures are off by at most " + worst + " m; shown at their last step it would be " + worstStep + " m");
            Assert.That(seen, Is.GreaterThan(200), "running co-players that were looked at");
            Assert.That(worst, Is.LessThan(Accurate), "metres that a co-player is off");
            Assert.That(worstStep, Is.GreaterThan(10f * Accurate), "the measure finds one who is shown at his last step");
        }

        /// <summary>The same thumbs give the same run to the last digit, with even and with uneven pictures: Tavi, the crew, the dangers and the rules.</summary>
        /// <param name="area">Where the run is looked at.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheRunDoesNotDependOnThePictures([Values(AreaId.Zone1, AreaId.Zone2, AreaId.Zone3)] AreaId area)
        {
            return Through(Script());

            IEnumerator Script()
            {
                const int steps = 720, some = 180;
                var even = new List<string>();
                var uneven = new List<string>();
                yield return Play(area, Even, steps, false, even);
                yield return Play(area, Uneven, steps, false, uneven);
                Assert.That(FirstDifference(even, uneven), Is.EqualTo(-1), "first step that differs with uneven pictures");

                // A game that moves the crew with each picture: with even and with uneven ones it has to come out differently.
                var faultyEven = new List<string>();
                var faultyUneven = new List<string>();
                yield return Play(area, Even, some, true, faultyEven);
                yield return Play(area, Uneven, some, true, faultyUneven);
                int wrong = FirstDifference(faultyEven, faultyUneven);
                TestContext.WriteLine(area + ": " + steps + " steps are the same; when pictures move the crew they differ from step " + wrong);
                Assert.That(wrong, Is.GreaterThanOrEqualTo(0), "the comparison finds a game that depends on its pictures");
            }
        }

        /// <summary>A short tap of a finger on the jump button jumps once, also when no step of the game falls into the picture after it.</summary>
        /// <param name="milliseconds">Length of the pictures.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ATapOfAFingerJumpsOnce([Values(8, 16, 33, 100)] int milliseconds)
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return TakeFingers();
                for (int i = 0; i < 3; i++)
                {
                    yield return Tap(milliseconds, false, Extra.None);
                    Assert.That(_jumps, Is.EqualTo(1), "jumps after a finger that lifts a picture later");
                    Assert.That(_emptyPicture || milliseconds != Fast[0], Is.True, "a picture without a step follows the tap");
                    yield return Tap(milliseconds, true, Extra.None);
                    Assert.That(_jumps, Is.EqualTo(1), "jumps after a finger that lands and lifts within a picture");
                }

                if (milliseconds == Fast[0])
                {
                    yield return Tap(milliseconds, false, Extra.ForgetsWithoutAStep);
                    Assert.That(_jumps, Is.EqualTo(0), "the count finds a tap that is lost in a picture without a step");
                }

                yield return Tap(milliseconds, false, Extra.SecondTap);
                Assert.That(_jumps, Is.EqualTo(2), "the count finds a jump too many");
            }
        }

        /// <summary>The same way of a finger turns the camera by the same angle, whatever pictures it is spread over.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ADragTurnsAsFarInAnyPictures()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return TakeFingers();
                var turned = new float[1];
                yield return Drag(Even, false, turned);
                float even = turned[0];
                yield return Drag(Uneven, false, turned);
                float uneven = turned[0];
                yield return Drag(Fast, false, turned);
                float fast = turned[0];
                yield return Drag(Fast, true, turned);
                TestContext.WriteLine("degrees with even pictures " + even + ", uneven " + uneven + ", fast " + fast + "; forgotten without a step " + turned[0]);
                Assert.That(even, Is.GreaterThan(30f), "the finger turns the camera");
                Assert.That(uneven, Is.EqualTo(even).Within(0.1f), "degrees with uneven pictures");
                Assert.That(fast, Is.EqualTo(even).Within(0.1f), "degrees with pictures of 8 ms");
                Assert.That(turned[0], Is.LessThan(0.8f * even), "the measure finds a game that forgets the finger in pictures without a step");
            }
        }

        /// <summary>
        /// The app stands still for a second and a half, really: the engine follows the clock on the wall here. The game makes up for a third
        /// of a second at most, and Tavi is not thrown ahead.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ALongHaltThrowsNobodyAhead()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Assert.That(_longest, Is.LessThan(0.4f), "seconds that the game makes up for at most");
                int most = Mathf.CeilToInt(_longest / Dt) + 1;
                yield return Halt();
                Assert.That(_steps, Is.LessThanOrEqualTo(most), "steps that make up for the halt");

                // An engine that makes up for everything: he is thrown nine metres ahead, and the measure has to see it.
                Time.maximumDeltaTime = 2f;
                yield return Halt();
                Assert.That(_steps, Is.GreaterThan(2 * most), "the measure finds a Tavi who is thrown ahead");
            }
        }

        private static void Pictures(int[] pattern, int number)
        {
            Time.captureDeltaTime = pattern == Even ? Dt : pattern[number % pattern.Length] / 1000f;
        }

        // Tavi stands in the hall, the engine drives the game, and it listens to a touch screen.
        private IEnumerator TakeFingers()
        {
            Stage.Put(AreaId.Hall, -10f, 0f, 0f);
            Stage.Step();
            _fingers = new Fingers(Stage);
            Session.Manual = false;

            // The jump button lies where RUN was on the title screen, so it answers nobody for a moment.
            Time.captureDeltaTime = 0.1f;
            for (int i = 0; i < 8; i++)
            {
                yield return null;
            }
        }

        // One short tap on the jump button; counts how often he leaves the floor. A finger is read in the picture after its event.
        private IEnumerator Tap(int milliseconds, bool atOnce, Extra extra)
        {
            float picture = milliseconds / 1000f;
            Time.captureDeltaTime = picture;
            yield return null;

            // Of pictures of 8 ms every second one has no step. The finger lands so that one of those follows.
            for (int i = 0; i < 10 && Time.timeAsDouble - Time.fixedTimeAsDouble + picture < Dt + 1e-4f; i++)
            {
                yield return null;
            }

            Vector2 button = Fingers.Centre("Controls/Jump");
            _finger++;
            _jumps = 0;
            _emptyPicture = false;
            int heard = -1;
            int landed = 0;
            bool flew = false;
            float time = 0f;
            for (int i = 0; time < JumpSeconds * (extra == Extra.SecondTap ? 2f : 1f); i++)
            {
                if (i == 0)
                {
                    _fingers.Touch(_finger, TouchPhase.Began, button);
                }

                if (i == (atOnce ? 0 : 1))
                {
                    _fingers.Touch(_finger, TouchPhase.Ended, button);
                }

                yield return null;
                time += Time.deltaTime;
                if (i == 0)
                {
                    heard = Session.Step;
                }

                if (i == 1 && Session.Step == heard)
                {
                    _emptyPicture = true;
                    if (extra == Extra.ForgetsWithoutAStep)
                    {
                        Stage.Services.Resolve<GameInput>().ConsumeJumpPressed();
                    }
                }

                bool flies = Session.Tavi.Mode == RunnerMode.Air;
                bool lands = flew && !flies;
                _jumps += flies && !flew ? 1 : 0;
                landed += lands ? 1 : 0;
                if (extra == Extra.SecondTap && lands && landed == 1)
                {
                    _finger++;
                    _fingers.Touch(_finger, TouchPhase.Began, button);
                    _fingers.Touch(_finger, TouchPhase.Ended, button);
                }

                flew = flies;
            }

            Assert.That(flew, Is.False, "he is down again");
        }

        // A finger goes 300 px to the right beside the buttons, 20 px in each picture. A forgetful game drops what it read when no step came.
        private IEnumerator Drag(int[] pattern, bool forgets, float[] turned)
        {
            var from = new Vector2(0.62f * Fingers.Canvas * Screen.width / Screen.height, 0.4f * Fingers.Canvas);
            float yaw = Session.ViewYaw;
            _finger++;
            _fingers.Touch(_finger, TouchPhase.Began, from);
            Pictures(pattern, 0);
            yield return null;
            for (int i = 1; i <= 15; i++)
            {
                _fingers.Touch(_finger, TouchPhase.Moved, from + new Vector2(20f * i, 0f));
                Pictures(pattern, i);
                int step = Session.Step;
                yield return null;
                if (forgets && Session.Step == step)
                {
                    Stage.Services.Resolve<GameInput>().ConsumeLook();
                }
            }

            _fingers.Touch(_finger, TouchPhase.Ended, from + new Vector2(300f, 0f));
            for (int i = 0; i < 5; i++)
            {
                Pictures(Even, 0);
                yield return null;
            }

            turned[0] = Mathf.Abs(Mathf.DeltaAngle(yaw, Session.ViewYaw));
        }

        // Runs through the hall, and the app stands still for a second and a half on the way. With a fixed length for its pictures the engine
        // would not limit what it makes up for, so they have none here.
        private IEnumerator Halt()
        {
            Session.Manual = true;
            Stage.Put(AreaId.Hall, -15f, 0f, 0f);
            Stage.Head(0f);
            Stage.Run(1f);
            Session.Manual = false;
            Time.captureDeltaTime = 0f;
            yield return null;
            yield return null;
            int before = Session.Step;
            float place = Session.Tavi.Feet.Z;
            Thread.Sleep(1500);
            yield return null;
            _steps = Session.Step - before;
            float way = Session.Tavi.Feet.Z - place;
            Session.Manual = true;
            TestContext.WriteLine("a halt of 1.5 s, at most " + Time.maximumDeltaTime + " s in one picture: " + _steps + " steps and " + way + " m");
            Assert.That(way, Is.EqualTo(_steps * Dt * TopSpeed).Within(0.05f), "he runs on at his speed");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
        }

        // Runs a stretch of the way with the pilot, driven by the engine, and writes down every step. "faulty": each picture moves the crew as well.
        private IEnumerator Play(AreaId area, int[] pattern, int steps, bool faulty, List<string> lines)
        {
            // A new game each time: the number of the run picks who runs along.
            yield return OpenNew();
            Stage.SetLevel(4);
            Stage.Enter(area, 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Yard = YardPlan.StopAndPass;
            pilot.Begin();
            var line = new StringBuilder();
            void Write()
            {
                if (lines.Count < steps)
                {
                    lines.Add(LineOf(line));
                    Stage.Follow(pilot.Next(Session.Tavi, Session.Danger, Dt));
                }
            }

            Session.Stepped += Write;
            Stage.Follow(pilot.Next(Session.Tavi, Session.Danger, Dt));
            Session.Manual = false;
            for (int i = 0; lines.Count < steps && i < steps * 2; i++)
            {
                Pictures(pattern, i);
                yield return null;
                if (faulty)
                {
                    Session.Crew.Tick(Session.Tavi, Session.Danger, Dt);
                }
            }

            Session.Stepped -= Write;
            Session.Manual = true;
            Assert.That(lines.Count, Is.EqualTo(steps), "steps of the run");
        }

        private string LineOf(StringBuilder line)
        {
            RunnerState tavi = Session.Tavi;
            line.Clear();
            line.Append(Session.Phase).Append(' ').Append(tavi.Mode).Append(' ').Append(Session.LastKey).Append(' ').Append(Saved.level).Append(' ').Append(Saved.medals);
            Add(line, tavi.Feet.X, tavi.Feet.Y, tavi.Feet.Z, (float)Saved.sparks);
            foreach (CrewView mate in Session.Crew.Crew)
            {
                Add(line, mate.State.Feet.X, mate.State.Feet.Y, mate.State.Feet.Z);
            }

            line.Append(' ').Append(Session.Klonk.Stage).Append(' ').Append(Session.Danger.Marks.Count);
            Add(line, Session.Klonk.BodyM, Session.Klonk.BodyU, Session.Klonk.Lift);
            foreach (TyreBody tyre in Session.Tyres.Bodies)
            {
                Add(line, tyre.M, tyre.U, tyre.Lift);
            }

            return line.ToString();
        }

        private static void Add(StringBuilder line, params float[] numbers)
        {
            foreach (float number in numbers)
            {
                line.Append(' ').Append(number.ToString("R"));
            }
        }

        private static int FirstDifference(List<string> one, List<string> other)
        {
            for (int i = 0; i < Math.Min(one.Count, other.Count); i++)
            {
                if (one[i] != other[i])
                {
                    return i;
                }
            }

            return one.Count == other.Count ? -1 : Math.Min(one.Count, other.Count);
        }

        // How far something moves in a picture, against the way that it has in the time of the picture.
        private struct Mover
        {
            public float Worst;
            private float _at;

            public Mover(float at)
            {
                _at = at;
                Worst = 0f;
            }

            public void Picture(float at, float way)
            {
                Worst = Mathf.Max(Worst, Mathf.Abs(at - _at - way));
                _at = at;
            }
        }
    }
}
