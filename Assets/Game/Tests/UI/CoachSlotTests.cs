using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>V12: a coach mark lies on nothing that is in use, on every screen, with Large buttons and with the jump button at the left.</summary>
    public sealed class CoachSlotTests
    {
        private const float Width = 504f, Height = 132f, TallText = 146f;

        private readonly UiRect[] _taken = new UiRect[4];

        /// <summary>
        /// The places of the design: marks 1 and 2 high in the hall, lower while a toast shows; 3 and 7 clear of the menu buttons. Mark 5 stands
        /// at the right against the design: at the left it lay on the Medal over the Bank pad.
        /// </summary>
        [Test]
        public void EachMarkStandsWhereTheDesignPutsIt()
        {
            var layout = new HudLayout(1920f);
            AssertPlace(layout, CoachGuide.Steps, 36f, 372f);
            AssertPlace(layout, CoachGuide.Steps, 36f, 468f, layout.Toast);
            AssertPlace(layout, CoachGuide.Steps, 36f, 468f, layout.Multiplier);
            AssertPlace(layout, CoachGuide.Spin, 1380f, 516f);
            AssertPlace(layout, CoachGuide.Jump, 1380f, 516f);
            AssertPlace(layout, CoachGuide.Bank, 1380f, 516f);
            AssertPlace(layout, CoachGuide.Look, 1380f, 582f);
            AssertPlace(new HudLayout(1920f, large: true), CoachGuide.Look, 1380f, 572f);
        }

        /// <summary>With the jump button at the left the marks of the stick are at the right and the others at the left.</summary>
        [Test]
        public void TheSlotsChangeSidesWithTheButtons()
        {
            var layout = new HudLayout(1920f, jumpLeft: true);
            AssertPlace(layout, CoachGuide.Steps, 1380f, 372f);
            AssertPlace(layout, CoachGuide.Spin, 36f, 516f);
            AssertPlace(layout, CoachGuide.Look, 36f, 582f);
            AssertPlace(layout, CoachGuide.Bank, 1380f, 468f);
        }

        /// <summary>The Bank pad lies at the left of every plaza: the left half of the picture stays free of mark 5, wherever the buttons are.</summary>
        /// <param name="width">Width of the canvas.</param>
        /// <param name="large">Button size Large.</param>
        /// <param name="jumpLeft">Jump side Left.</param>
        [TestCase(1920f, false, false)]
        [TestCase(1920f, true, false)]
        [TestCase(1920f, false, true)]
        [TestCase(1920f, true, true)]
        [TestCase(2400f, false, false)]
        [TestCase(2400f, true, true)]
        public void TheBankMarkLeavesTheMedalFree(float width, bool large, bool jumpLeft)
        {
            var layout = new HudLayout(width, large: large, jumpLeft: jumpLeft);
            int slot = CoachSlots.Find(layout, CoachGuide.Bank, CoachSlots.Nowhere, Width, TallText, _taken, 0, out UiRect box);
            Assert.That(slot, Is.Not.EqualTo(CoachSlots.Nowhere));
            Assert.That(box.X, Is.GreaterThan(0.5f * width));
            Assert.That(box.Overlaps(layout.Jump) || box.Overlaps(layout.Ring) || box.Overlaps(layout.Stick), Is.False, "on a button");
        }

        /// <summary>A mark that is as narrow as its text stays at its edge of the screen.</summary>
        /// <param name="jumpLeft">Jump side Left.</param>
        /// <param name="x">Its left edge.</param>
        [TestCase(false, 36f)]
        [TestCase(true, 1524f)]
        public void ANarrowMarkStaysAtItsEdge(bool jumpLeft, float x)
        {
            CoachSlots.Find(new HudLayout(1920f, jumpLeft: jumpLeft), CoachGuide.Run, CoachSlots.Nowhere, 360f, Height, _taken, 0, out UiRect box);
            Assert.That(box.X, Is.EqualTo(x).Within(0.01f));
            Assert.That(box.W, Is.EqualTo(360f));
        }

        /// <summary>A mark goes out of the way and does not jump back while its new place is free.</summary>
        [Test]
        public void AMarkMovesOnlyWhenItHasTo()
        {
            var layout = new HudLayout(2400f);
            int slot = CoachSlots.Find(layout, CoachGuide.Steps, CoachSlots.Nowhere, Width, Height, _taken, 0, out UiRect box);
            Assert.That(box.Y, Is.EqualTo(layout.CoachLeftHigh.Y));
            _taken[0] = layout.Toast;
            slot = CoachSlots.Find(layout, CoachGuide.Steps, slot, Width, Height, _taken, 1, out box);
            Assert.That(box.Y, Is.EqualTo(layout.CoachLeft.Y));
            CoachSlots.Find(layout, CoachGuide.Steps, slot, Width, Height, _taken, 0, out box);
            Assert.That(box.Y, Is.EqualTo(layout.CoachLeft.Y), "the toast has gone, the mark stays");
        }

        /// <summary>
        /// Whatever shows in the hall, a mark lies on none of it, on none of the buttons under the thumbs and inside the safe area; or it does not
        /// show. The marks 1 to 3 and 7 find a place beside the menu buttons on every screen.
        /// </summary>
        /// <param name="width">Width of the canvas.</param>
        /// <param name="edge">Unsafe pixels at both sides.</param>
        /// <param name="bottom">Unsafe pixels at the bottom.</param>
        /// <param name="large">Button size Large.</param>
        /// <param name="jumpLeft">Jump side Left.</param>
        [TestCase(1920f, 0f, 0f, false, false)]
        [TestCase(1920f, 0f, 0f, true, false)]
        [TestCase(1920f, 0f, 0f, false, true)]
        [TestCase(1920f, 0f, 0f, true, true)]
        [TestCase(2400f, 0f, 0f, true, true)]
        [TestCase(2340f, 130f, 60f, false, false)]
        [TestCase(2340f, 130f, 60f, true, false)]
        [TestCase(2340f, 130f, 60f, false, true)]
        public void NoMarkLiesOnWhatIsInUse(float width, float edge, float bottom, bool large, bool jumpLeft)
        {
            var layout = new HudLayout(width, edge, edge, 0f, bottom, large, jumpLeft);
            _taken[0] = layout.Menu.Grid;
            _taken[1] = layout.Multiplier;
            foreach (int mark in new[] { CoachGuide.Run, CoachGuide.Steps, CoachGuide.Spin, CoachGuide.Look })
            {
                int slot = CoachSlots.Find(layout, mark, CoachSlots.Nowhere, Width, Height, _taken, 2, out UiRect box);
                Assert.That(slot, Is.Not.EqualTo(CoachSlots.Nowhere), "mark " + mark + " has a place in the hall");
                Assert.That(box.Overlaps(layout.Jump) || box.Overlaps(layout.Ring), Is.False, "mark " + mark + " on a button");
                Assert.That(box.Overlaps(layout.Speedo), Is.False, "mark " + mark + " on the Speedo");
                Assert.That(box.X, Is.GreaterThanOrEqualTo(layout.Safe.X));
                Assert.That(box.Right, Is.LessThanOrEqualTo(layout.Safe.Right));
            }

            _taken[1] = layout.Gear;
            foreach (int mark in new[] { CoachGuide.Run, CoachGuide.Steps, CoachGuide.Spin, CoachGuide.Look })
            {
                if (CoachSlots.Find(layout, mark, CoachSlots.Nowhere, Width, Height, _taken, 2, out UiRect box) != CoachSlots.Nowhere)
                {
                    Assert.That(box.Overlaps(layout.Gear), Is.False, "mark " + mark + " on the panel of a stand");
                }
            }
        }

        /// <summary>The reason of the locked Spin Ring takes the place of mark 4; then the mark waits.</summary>
        [Test]
        public void TheNoteOfTheRingWins()
        {
            var layout = new HudLayout(1920f);
            _taken[0] = layout.RingNote;
            Assert.That(CoachSlots.Find(layout, CoachGuide.Jump, 0, Width, Height, _taken, 1, out _), Is.EqualTo(CoachSlots.Nowhere));
        }

        /// <summary>A text of three lines makes the plate higher: under the Speedo downwards, over the buttons upwards.</summary>
        [Test]
        public void AThirdLineGrowsAwayFromWhatIsThere()
        {
            var layout = new HudLayout(1920f);
            CoachSlots.Find(layout, CoachGuide.Steps, CoachSlots.Nowhere, Width, TallText, _taken, 0, out UiRect high);
            Assert.That(high.Y, Is.EqualTo(layout.CoachLeftHigh.Y));
            Assert.That(high.H, Is.EqualTo(TallText));
            CoachSlots.Find(layout, CoachGuide.Spin, CoachSlots.Nowhere, Width, TallText, _taken, 0, out UiRect right);
            Assert.That(right.Bottom, Is.EqualTo(layout.CoachRight.Bottom).Within(0.01f));
            Assert.That(right.H, Is.EqualTo(TallText));
        }

        private void AssertPlace(HudLayout layout, int mark, float x, float y, params UiRect[] taken)
        {
            CoachSlots.Find(layout, mark, CoachSlots.Nowhere, Width, Height, taken, taken.Length, out UiRect box);
            Assert.That(box.X, Is.EqualTo(x).Within(0.01f), "mark " + mark + " x");
            Assert.That(box.Y, Is.EqualTo(y).Within(0.01f), "mark " + mark + " y");
        }
    }
}
