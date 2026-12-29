using System;
using System.Reflection;
using GameFactory.GameKit.Domain;
using NUnit.Framework;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The settings Button size and Jump side as the fingers feel them. The places are those of UI_DESIGN.md section 8; the tests of the
    /// interface hold the drawing to the same numbers.
    /// </summary>
    public sealed class ThumbTests
    {
        private const float Width = 2064f, Height = 1020f;

        private InputNumbers _numbers;
        private TouchControls _kit;
        private ThumbControls _thumbs;

        /// <summary>Makes the controls of a phone with a safe area of 2064 x 1020.</summary>
        [SetUp]
        public void SetUp()
        {
            _numbers = new InputNumbers();
            _kit = new TouchControls(_numbers);
            _kit.SetSafeAreaSize(Width, Height);
            _thumbs = new ThumbControls(_kit, _numbers);
        }

        /// <summary>The jump button answers in its square and nowhere else, on both sides and in both sizes.</summary>
        /// <param name="large">Large buttons.</param>
        /// <param name="left">Jump button at the left.</param>
        /// <param name="fromEdge">Its centre from the edge of the safe area.</param>
        /// <param name="reach">Half the side of its square.</param>
        [TestCase(false, false, 230f, 180f)]
        [TestCase(true, false, 178f, 216f)]
        [TestCase(false, true, 230f, 180f)]
        [TestCase(true, true, 178f, 216f)]
        public void JumpAnswersWhereItIsDrawn(bool large, bool left, float fromEdge, float reach)
        {
            _thumbs.Follow(large, left);
            float inwards = left ? 1f : -1f;
            float centre = left ? fromEdge : Width - fromEdge;
            Assert.That(_thumbs.Began(1, centre, 228f), Is.EqualTo(TouchZone.Jump), "its centre");
            _kit.DropAll();
            Assert.That(_thumbs.Began(1, centre + inwards * (reach - 2f), 228f), Is.EqualTo(TouchZone.Jump), "just inside");
            _kit.DropAll();
            Assert.That(_thumbs.Began(1, centre + inwards * (reach + 2f), 228f), Is.Not.EqualTo(TouchZone.Jump), "just outside");
            _kit.DropAll();
            Assert.That(_thumbs.Began(1, Width - centre, 228f), Is.EqualTo(TouchZone.Stick), "the other side has the stick");
        }

        /// <summary>A finger that goes to the right steers to the right on both sides, and full speed needs the longer way of the large stick.</summary>
        /// <param name="large">Large buttons.</param>
        /// <param name="left">Jump button at the left.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void RightIsRight(bool large, bool left)
        {
            _thumbs.Follow(large, left);
            float x = left ? Width - 500f : 500f;
            _thumbs.Began(1, x, 400f);
            _thumbs.Moved(1, x + 60f, 400f);
            Assert.That(_thumbs.MoveX, Is.GreaterThan(0.2f), "to the right");
            Assert.That(_thumbs.MoveY, Is.Zero.Within(1e-4f));
            float half = StickMapping.Response(60f / (large ? 144f : 120f), _numbers.StickDeadZone, _numbers.StickFullAt);
            Assert.That(_thumbs.MoveX, Is.EqualTo(half).Within(1e-3f), "so far as the thumb went");
            _thumbs.Moved(1, x - 60f, 400f);
            Assert.That(_thumbs.MoveX, Is.EqualTo(-half).Within(1e-3f), "to the left");
            _thumbs.Moved(1, x, 460f);
            Assert.That(_thumbs.MoveY, Is.EqualTo(half).Within(1e-3f), "upwards");
            _kit.TouchEnded(1);
            Assert.That(_thumbs.MoveX, Is.Zero, "let go");
        }

        /// <summary>A change lets go of the fingers and comes once; the way back gives the numbers of the project again.</summary>
        [Test]
        public void AChangeLetsGoAndCanBeTakenBack()
        {
            Assert.That(_thumbs.Follow(false, false), Is.False, "nothing changes");
            _thumbs.Began(1, 500f, 400f);
            _thumbs.Began(2, Width - 230f, 228f);
            Assert.That(_kit.StickActive && _kit.JumpHeld, Is.True);
            Assert.That(_thumbs.Follow(true, true), Is.True);
            Assert.That(_kit.StickActive || _kit.JumpHeld || _kit.ConsumeJumpPressed(), Is.False, "no finger is left on a control that has moved");
            Assert.That(_thumbs.Follow(true, true), Is.False, "once");
            Assert.That(_numbers.JumpDiameter, Is.EqualTo(283f).Within(1f));
            Assert.That(_numbers.StickBaseDiameter, Is.EqualTo(365f).Within(1f));
            Assert.That(_numbers.StickBaseInset, Is.GreaterThanOrEqualTo(0.5f * _numbers.StickBaseDiameter), "the large stick stays on the screen");
            _thumbs.Follow(false, false);
            AssertSame(new InputNumbers(), _numbers);
        }

        /// <summary>The copy has every number of the kit, also one that the kit gets later.</summary>
        [Test]
        public void TheCopyIsWhole()
        {
            var from = new InputNumbers();
            float next = 3f;
            foreach (FieldInfo field in typeof(InputNumbers).GetFields())
            {
                field.SetValue(from, Convert.ChangeType(next++, field.FieldType));
            }

            InputNumbers copy = ThumbControls.Copy(from);
            Assert.That(copy, Is.Not.SameAs(from));
            AssertSame(from, copy);
        }

        private static void AssertSame(InputNumbers expected, InputNumbers found)
        {
            foreach (FieldInfo field in typeof(InputNumbers).GetFields())
            {
                Assert.That(field.GetValue(found), Is.EqualTo(field.GetValue(expected)), field.Name);
            }
        }
    }
}
