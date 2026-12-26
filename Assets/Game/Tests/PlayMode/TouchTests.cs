using System.Collections;
using GameFactory.GameKit.Playtest;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// P2: fingers on a touch screen. A finger on a button of the interface does nothing else, wherever it goes then; the pause area
    /// of the kit is off; nothing counts before the game is active. The same fingers beside the buttons do run, jump and turn, so the
    /// tests would notice a screen that is not read at all.
    /// </summary>
    /// <remarks>An event of one frame is read in the next one. So each act is: touch, wait a frame, make some steps.</remarks>
    public sealed class TouchTests : WorldFixture
    {
        private const float Canvas = 1080f;
        private const float Long = 600f;
        private const int Steps = 3;

        private GameViewInputRouting _routing;
        private Touchscreen _screen;

        /// <summary>Gives the game a touch screen in place of the stage's own hands.</summary>
        /// <returns>The coroutine.</returns>
        [UnitySetUp]
        public IEnumerator AddScreen()
        {
            _routing = new GameViewInputRouting();
            _screen = InputSystem.AddDevice<Touchscreen>();
            _screen.MakeCurrent();
            Stage.Hub.SetOverride(Stage.Services.Resolve<GameInput>());
            Assert.That(Stage.Hub.IsActive, Is.True, "the game takes input");
            for (int i = 0; i < 3; i++)
            {
                yield return null;
                Stage.Step();
            }
        }

        /// <summary>Takes the touch screen away.</summary>
        [TearDown]
        public void RemoveScreen()
        {
            if (_screen != null && _screen.added)
            {
                InputSystem.RemoveDevice(_screen);
            }

            _routing?.Dispose();
            _routing = null;
            _screen = null;
        }

        /// <summary>The same fingers beside the buttons: the stick runs, the jump button jumps.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator StickAndJumpAnswerAFinger()
        {
            Vector2 rest = Centre("Controls/Stick");
            Touch(1, TouchPhase.Began, rest);
            yield return null;
            Stage.Step(Steps);
            Touch(1, TouchPhase.Moved, rest + new Vector2(0f, -120f));
            yield return null;
            Stage.Run(0.5f);
            Assert.That(Stage.Speed, Is.GreaterThan(5f), "up on the stick runs");
            Assert.That(Mathf.DeltaAngle(Session.Tavi.Yaw, Session.ViewYaw), Is.EqualTo(0f).Within(3f), "into the picture");

            Touch(2, TouchPhase.Began, Centre("Controls/Jump"));
            yield return null;
            Stage.Step(Steps);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Air), "a second finger jumps");

            Touch(2, TouchPhase.Ended, Centre("Controls/Jump"));
            Touch(1, TouchPhase.Ended, rest + new Vector2(0f, -120f));
            yield return null;
            Stage.Run(1.5f);
            Assert.That(Stage.Speed, Is.LessThan(0.1f), "he stops when the finger lifts");
        }

        /// <summary>A finger that lands on a button never runs, jumps or turns the camera, also when it is drawn across the picture then.</summary>
        /// <param name="button">Path of the button in the HUD.</param>
        /// <param name="right">Where on the button, from its middle: right.</param>
        /// <param name="down">Down.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator AFingerOnAButtonDoesNothingElse(
            [Values("Controls/SpinRing", "Controls/Pause")] string button, [Values(-50f, 0f, 60f)] float right, [Values(0f, -35f)] float down)
        {
            // 60 px right of the middle of the Spin Ring lies in the jump area of the kit.
            Vector2 at = Centre(button) + new Vector2(right, down);
            float yaw = Session.ViewYaw;
            V3 feet = Session.Tavi.Feet;
            Touch(1, TouchPhase.Began, at);
            yield return null;
            Stage.Step(Steps);
            AssertStill(feet, yaw, "on the button");
            float rise = at.y > 0.5f * Canvas ? -50f : 50f;
            for (int i = 1; i <= 6; i++)
            {
                Touch(1, TouchPhase.Moved, at + new Vector2(-80f * i, rise * i));
                yield return null;
                Stage.Step(Steps);
                AssertStill(feet, yaw, "after " + (80 * i) + " px");
            }

            Touch(1, TouchPhase.Ended, at + new Vector2(-480f, 6f * rise));
            yield return null;
            Stage.Step(Steps);
            AssertStill(feet, yaw, "after it lifted");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "a finger that left the button does not press it");
        }

        /// <summary>The kit has a pause area at the top left. This game has its button at the right, so a tap there pauses nothing.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ThePauseAreaOfTheKitIsOff()
        {
            var at = new Vector2(48f + 62f, 42f + 62f);
            Touch(1, TouchPhase.Began, at);
            yield return null;
            Stage.Step(Steps);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "the finger is down and the game goes on");
            Touch(1, TouchPhase.Ended, at);
            for (int i = 0; i < 5; i++)
            {
                yield return null;
                Stage.Step(Steps);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "the finger is up and the game goes on");
            }
        }

        /// <summary>While the hub is not active a finger is not heard, and one that still lies there afterwards has to land again.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator NothingCountsBeforeTheGameIsActive()
        {
            Stage.Hub.SetActive(false);
            Vector2 rest = Centre("Controls/Stick");
            Vector2 up = rest + new Vector2(0f, -120f);
            V3 feet = Session.Tavi.Feet;
            float yaw = Session.ViewYaw;
            Touch(1, TouchPhase.Began, rest);
            Touch(2, TouchPhase.Began, Centre("Controls/Jump"));
            yield return null;
            Stage.Step(Steps);
            Touch(1, TouchPhase.Moved, up);
            yield return null;
            Stage.Step(Steps);
            AssertStill(feet, yaw, "before the game is active");

            Stage.Hub.SetActive(true);
            yield return null;
            Stage.Step(Steps);
            Touch(1, TouchPhase.Moved, up + new Vector2(40f, 0f));
            yield return null;
            Stage.Step(Steps);
            AssertStill(feet, yaw, "with the fingers of before");

            Touch(1, TouchPhase.Ended, up);
            Touch(2, TouchPhase.Ended, Centre("Controls/Jump"));
            yield return null;
            Stage.Step(Steps);
            Touch(3, TouchPhase.Began, rest);
            yield return null;
            Stage.Step(Steps);
            Touch(3, TouchPhase.Moved, up);
            yield return null;
            Stage.Run(0.4f);
            Assert.That(Flat(Session.Tavi.Feet, feet), Is.GreaterThan(0.8f), "a new finger runs");
        }

        /// <summary>During 3-2-1 after a pause a tap on the jump button and a drag are dropped; a thumb that still lies there at "go" counts.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator WhatAThumbDoesDuringTheCountIsDropped()
        {
            Stage.HeldLevel = 1;
            Stage.Enter(AreaId.Zone1, 6f);
            Stage.Step(Steps);
            float yaw = Session.ViewYaw;
            Session.Command(UiCommand.Pause, 0);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
            IEnumerator wait = Settle(0.6f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            UiProbe.Click("Popups/Pause/Body/Resume");
            wait = Settle(0.5f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), "it counts");
            Vector2 jump = Centre("Controls/Jump");
            Vector2 stick = Centre("Controls/Stick");
            var free = new Vector2(0.62f * Canvas * Screen.width / Screen.height, 0.4f * Canvas);
            Touch(1, TouchPhase.Began, jump);
            Touch(2, TouchPhase.Began, free);
            Touch(3, TouchPhase.Began, stick);
            yield return null;
            Stage.Draw();
            Touch(1, TouchPhase.Ended, jump);
            Touch(2, TouchPhase.Moved, free + new Vector2(150f, 0f));
            Touch(3, TouchPhase.Moved, stick + new Vector2(0f, -120f));
            yield return null;
            Stage.Draw();
            Touch(2, TouchPhase.Ended, free + new Vector2(150f, 0f));
            float until = Stage.InterfaceSeconds + 4f;
            while (Session.Phase == RunPhase.Paused && Stage.InterfaceSeconds < until)
            {
                yield return null;
                Stage.Draw();
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "the run goes on");
            float m = Session.Tavi.M;
            for (int i = 0; i < 20; i++)
            {
                Stage.Step();
                Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Run), "the tap of before does not jump");
            }

            Assert.That(Mathf.DeltaAngle(yaw, Session.ViewYaw), Is.EqualTo(0f).Within(1f), "the drag of before does not turn");
            Assert.That(Session.Tavi.M, Is.GreaterThan(m + 0.3f), "the thumb on the stick runs at once");
        }

        /// <summary>
        /// The app goes to the background while 3-2-1 counts: the count ends there, the pause panel stands again, and the run waits for
        /// the player for as long as he needs.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheCountDoesNotGoOnInTheBackground()
        {
            Stage.HeldLevel = 1;
            Stage.Enter(AreaId.Zone1, 6f);
            Stage.Step(Steps);
            float m = Session.Tavi.M;
            Session.Command(UiCommand.Pause, 0);
            foreach (float seconds in new[] { 0.6f, 0.8f })
            {
                IEnumerator wait = Settle(seconds);
                while (wait.MoveNext())
                {
                    yield return wait.Current;
                }

                if (seconds < 0.7f)
                {
                    UiProbe.Click("Popups/Pause/Body/Resume");
                }
            }

            GameObject panel = UiProbe.Find("Popups/Pause").gameObject;
            Assert.That(panel.activeInHierarchy, Is.False, "it counts and the panel is closed");
            Object.FindFirstObjectByType<GameUi>().SendMessage("OnApplicationPause", true);
            Session.SendMessage("OnApplicationPause", true);
            IEnumerator away = Settle(4f);
            while (away.MoveNext())
            {
                yield return away.Current;
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), "the run waits");
            Assert.That(Session.Tavi.M, Is.EqualTo(m).Within(1e-3f));
            Assert.That(panel.activeInHierarchy, Is.True, "the panel is back");
            UiProbe.Click("Popups/Pause/Body/Resume");
            float until = Stage.InterfaceSeconds + 4f;
            while (Session.Phase == RunPhase.Paused && Stage.InterfaceSeconds < until)
            {
                yield return null;
                Stage.Draw();
            }

            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "it goes on when the player says so");
        }

        /// <summary>
        /// The way out of a run through the interface: the pause button, Give up in its panel, and Tavi is in the hall without a prize,
        /// where he can run again.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator GivingUpLeadsBackToTheHall()
        {
            Stage.HeldLevel = 1;
            Stage.Enter(AreaId.Zone1, 6f);
            Stage.Step(Steps);
            int medals = Saved.medals;
            UiProbe.Tap(UiProbe.Hud + "/Controls/Pause");
            yield return null;
            Stage.Step();
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), "the button pauses");
            IEnumerator wait = Settle(0.6f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            UiProbe.Click("Popups/Pause/Body/GiveUp");
            float took = Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 3f);
            Assert.That(took, Is.GreaterThanOrEqualTo(0f), "he is back in the hall, not in " + Session.Phase);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Hall));
            Assert.That(Saved.medals, Is.EqualTo(medals), "nothing is paid");
            wait = Settle(0.6f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            Assert.That(UiProbe.Find("Popups/Pause").gameObject.activeInHierarchy, Is.False, "no panel stays");
            V3 feet = Session.Tavi.Feet;
            Touch(1, TouchPhase.Began, Centre("Controls/Stick"));
            yield return null;
            Stage.Step(Steps);
            Touch(1, TouchPhase.Moved, Centre("Controls/Stick") + new Vector2(0f, -120f));
            yield return null;
            Stage.Run(0.4f);
            Assert.That(Flat(Session.Tavi.Feet, feet), Is.GreaterThan(0.8f), "the stick works in the hall");
        }

        /// <summary>V9: a drag of 600 px beside the buttons turns the camera by 90 degrees, and the same way back.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ADragOf600PixelsTurnsNinetyDegrees()
        {
            float width = Canvas * Screen.width / Screen.height;
            float left = width - 40f - Long;
            Assume.That(left, Is.GreaterThan(0.46f * width), "the screen is wide enough for the drag");
            float yaw = Session.ViewYaw;
            float[] turned = new float[2];
            for (int way = 0; way < 2; way++)
            {
                var from = new Vector2(way == 0 ? left : left + Long, 460f);
                float step = way == 0 ? 0.1f * Long : -0.1f * Long;
                Touch(way + 1, TouchPhase.Began, from);
                yield return null;
                Stage.Step(Steps);
                for (int i = 1; i <= 10; i++)
                {
                    Touch(way + 1, TouchPhase.Moved, from + new Vector2(step * i, 0f));
                    yield return null;
                    Stage.Step(Steps);
                }

                Touch(way + 1, TouchPhase.Ended, from + new Vector2(step * 10f, 0f));
                yield return null;
                Stage.Step(Steps);
                turned[way] = Mathf.DeltaAngle(yaw, Session.ViewYaw);
            }

            Assert.That(turned[0], Is.EqualTo(90f).Within(1f), "600 px to the right");
            Assert.That(turned[1], Is.EqualTo(0f).Within(1f), "and back");
            Assert.That(Session.Tavi.Grounded && Stage.Speed < 0.01f, Is.True, "Tavi stands");
        }

        /// <summary>Fingers that lie on the result panel do not jump, run or turn when Tavi is back in the hall, until they land again.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator FingersOnAPanelDoNothingInTheHall()
        {
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 20f), Is.GreaterThan(0f), "Klonk hits");
            IEnumerator wait = Settle(0.6f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            // One finger on the button, one beside the panel at the place of the stick.
            Vector2 button = UiProbe.PlaceOf(UiProbe.Find(UiProbe.Result + "/Body/TryAgain")).center;
            Vector2 stick = Centre("Controls/Stick");
            Touch(1, TouchPhase.Began, button);
            Touch(2, TouchPhase.Began, stick);
            yield return null;
            Stage.Step(Steps);
            Session.Command(UiCommand.TryAgain, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 1f), Is.GreaterThan(0f), "he is back in the hall");
            Stage.Run(0.5f);
            V3 feet = Session.Tavi.Feet;
            float yaw = Session.ViewYaw;
            for (int i = 1; i <= 6; i++)
            {
                Touch(1, TouchPhase.Moved, button + new Vector2(-30f * i, 0f));
                Touch(2, TouchPhase.Moved, stick + new Vector2(0f, -20f * i));
                yield return null;
                Stage.Step(Steps);
                AssertStill(feet, yaw, "with the fingers of the panel");
            }
        }

        /// <summary>
        /// A phone draws 30 or 45 pictures a second while the game makes 60 steps. On its own clock Tavi and the camera move the same way in
        /// every picture, his feet keep their three steps a second, and each tap on the jump button jumps once.
        /// </summary>
        /// <param name="rate">Pictures a second.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheGameMovesEvenlyAtOtherRates([Values(30, 45)] int rate)
        {
            const float topSpeed = 6f;
            const int taps = 4;
            Stage.Put(AreaId.Hall, -15f, 0f, 0f);
            Stage.Step();
            Session.Manual = false;
            Time.captureFramerate = rate;
            Vector2 stick = Centre("Controls/Stick");
            Touch(1, TouchPhase.Began, stick);
            yield return null;
            Touch(1, TouchPhase.Moved, stick + new Vector2(0f, -120f));
            for (int i = 0; i < rate; i++)
            {
                yield return null;
            }

            float body = Stage.Tavi.Position.z;
            float eye = Stage.View.View.transform.position.z;
            float way = topSpeed / rate;
            float worstBody = 0f;
            float worstEye = 0f;
            long steps = Session.Steps;
            int fixedSteps = Session.Step;
            for (int i = 0; i < 2 * rate; i++)
            {
                yield return null;
                worstBody = Mathf.Max(worstBody, Mathf.Abs(Stage.Tavi.Position.z - body - way));
                worstEye = Mathf.Max(worstEye, Mathf.Abs(Stage.View.View.transform.position.z - eye - way));
                body = Stage.Tavi.Position.z;
                eye = Stage.View.View.transform.position.z;
            }

            TestContext.WriteLine(rate + " pictures a second: " + way + " m a picture, off by at most " + worstBody + " m, the camera by " + worstEye + " m");
            Assert.That(Session.Step - fixedSteps, Is.EqualTo(120).Within(2), "steps of the game in two seconds");
            Assert.That(Session.Steps - steps, Is.EqualTo(6).Within(1), "footsteps in two seconds");
            Assert.That(worstBody, Is.LessThan(0.05f * way), "Tavi moves by the same way in each picture");
            Assert.That(worstEye, Is.LessThan(0.05f * way), "and so does the camera");

            Vector2 jump = Centre("Controls/Jump");
            for (int tap = 1; tap <= taps; tap++)
            {
                int jumps = 0;
                bool flew = false;
                for (int i = 0; i < Mathf.RoundToInt(0.8f * rate) + tap % 2; i++)
                {
                    if (i < 2)
                    {
                        Touch(1 + tap, i == 0 ? TouchPhase.Began : TouchPhase.Ended, jump);
                    }

                    yield return null;
                    bool flies = Session.Tavi.Mode == RunnerMode.Air;
                    jumps += flies && !flew ? 1 : 0;
                    flew = flies;
                }

                Assert.That(jumps, Is.EqualTo(1), "jumps after tap " + tap);
                Assert.That(flew, Is.False, "he is down again");
            }
        }

        private static Vector2 Centre(string part)
        {
            return UiProbe.PlaceOf(UiProbe.Find(UiProbe.Hud + "/" + part)).center;
        }

        private void AssertStill(V3 feet, float yaw, string when)
        {
            Assert.That(Session.Tavi.Mode, Is.Not.EqualTo(RunnerMode.Air), "no jump " + when);
            Assert.That(Flat(Session.Tavi.Feet, feet), Is.LessThan(0.02f), "no step " + when);
            Assert.That(Mathf.DeltaAngle(yaw, Session.ViewYaw), Is.EqualTo(0f).Within(0.2f), "no turn " + when);
        }

        // at: on the canvas, which is 1080 high, from the top left corner.
        private void Touch(int id, TouchPhase phase, Vector2 at)
        {
            float scale = Screen.height / Canvas;
            InputSystem.QueueStateEvent(_screen, new TouchState
            {
                touchId = id,
                phase = phase,
                position = new Vector2(at.x * scale, Screen.height - at.y * scale),
                pressure = phase == TouchPhase.Ended ? 0f : 1f
            });
        }
    }
}
