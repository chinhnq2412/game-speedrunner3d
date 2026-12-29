using System.Collections;
using NUnit.Framework;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Button size Large and Jump side Left with fingers on a touch screen, in the game that is shipped (UI_DESIGN.md section 8, acceptance check 16):
    /// what is drawn and what a finger finds are the same.
    /// </summary>
    public sealed class ThumbSideTests : WorldFixture
    {
        private const int Steps = 3;

        // From the middle of the jump button towards the middle of the screen and upwards: inside the place of the large button, 216 to each
        // side, above the one of the normal button, 180 to each side, and beside the Spin Ring in both.
        private const float Inwards = 120f, Up = 200f;

        private Fingers _fingers;

        /// <summary>Gives the game a touch screen in place of the stage's own hands.</summary>
        /// <returns>The coroutine.</returns>
        [UnitySetUp]
        public IEnumerator AddScreen()
        {
            _fingers = new Fingers(Stage);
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
            _fingers?.Dispose();
            _fingers = null;
        }

        /// <summary>Stick and jump button answer where they are drawn, on both sides and in both sizes, and right stays right.</summary>
        /// <param name="large">Button size Large.</param>
        /// <param name="left">Jump side Left.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheFingersFindWhatIsDrawn([Values] bool large, [Values] bool left)
        {
            Session.Progress.ApplySettings(data =>
            {
                data.buttonSize = large ? 1 : 0;
                data.jumpSide = left ? 1 : 0;
            });
            yield return null;
            Stage.Step(Steps);
            Vector2 stick = Fingers.Centre("Controls/Stick"), jump = Fingers.Centre("Controls/Jump");
            Assert.That(jump.x < stick.x, Is.EqualTo(left), "the drawing is on its side");

            // To the right on the screen: Tavi turns to the right of the view, wherever the stick is. The view then comes round behind him.
            var way = new Vector2(large ? 144f : 120f, 0f);
            float view = Session.ViewYaw;
            _fingers.Touch(1, TouchPhase.Began, stick);
            yield return null;
            Stage.Step(Steps);
            _fingers.Touch(1, TouchPhase.Moved, stick + way);
            yield return null;
            Stage.Run(0.4f);
            Assert.That(Stage.Speed, Is.GreaterThan(2f), "the stick runs");
            Assert.That(Mathf.DeltaAngle(view, Session.Tavi.Yaw), Is.InRange(45f, 170f), "to the right");
            _fingers.Touch(1, TouchPhase.Ended, stick + way);
            yield return null;
            Stage.Run(1.5f);

            _fingers.Touch(2, TouchPhase.Began, jump);
            yield return null;
            Stage.Step(Steps);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Air), "the middle of the jump button jumps");
            _fingers.Touch(2, TouchPhase.Ended, jump);
            yield return null;
            Stage.Run(1.5f);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Run), "he has landed");

            Vector2 rim = jump + new Vector2(left ? Inwards : -Inwards, -Up);
            _fingers.Touch(3, TouchPhase.Began, rim);
            yield return null;
            Stage.Step(Steps);
            Assert.That(Session.Tavi.Mode == RunnerMode.Air, Is.EqualTo(large), "the place of the large button reaches further");
            _fingers.Touch(3, TouchPhase.Ended, rim);
            yield return null;
            Stage.Step(Steps);
        }
    }
}
