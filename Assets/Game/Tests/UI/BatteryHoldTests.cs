using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>When a lost bar of the battery in zone 9 falls out, and when it does not. Needs no engine.</summary>
    public sealed class BatteryHoldTests
    {
        private const float Frame = 1f / 60f;

        private BatteryHold _hold;

        /// <summary>Begins outside zone 9.</summary>
        [SetUp]
        public void Begin()
        {
            _hold = new BatteryHold();
        }

        /// <summary>A model that nobody has filled has no battery, and the first picture of one lets nothing fall.</summary>
        [Test]
        public void TheFirstPictureStandsStill()
        {
            Assert.That(Tick(0, 0), Is.False);
            Assert.That(_hold.Full, Is.Zero);
            Assert.That(Tick(2, 3), Is.True);
            AssertBars(3, 2, 0);
            Assert.That(Tick(2, 3), Is.False, "nothing is drawn again");
        }

        /// <summary>A lost bar falls for 0.3 s, further in every picture, and is gone then.</summary>
        [Test]
        public void ALostBarFallsForThreeTenths()
        {
            Tick(3, 3);
            Assert.That(Tick(2, 3), Is.True);
            AssertBars(3, 2, 1);
            Assert.That(_hold.Fall, Is.Zero, "the picture in which it is hit takes nothing from its fall");
            float before = 0f;
            for (int i = 1; i <= 17; i++)
            {
                Assert.That(Tick(2, 3), Is.False);
                Assert.That(_hold.Fall, Is.GreaterThan(before).And.LessThan(1f), "picture " + i);
                before = _hold.Fall;
            }

            Tick(2, 3);
            Tick(2, 3);
            AssertBars(3, 2, 0);
            Assert.That(_hold.Fall, Is.Zero);
            Assert.That(Tick(2, 3), Is.False, "it falls once");
        }

        /// <summary>As long as the HUD is away the bar stays where it was, and then it falls for its whole time.</summary>
        [Test]
        public void ALostBarWaitsUntilItIsSeen()
        {
            Tick(3, 3);
            Tick(2, 3, false);
            for (int i = 0; i < 60; i++)
            {
                Assert.That(Tick(2, 3, false), Is.False);
            }

            AssertBars(3, 2, 1);
            Assert.That(_hold.Fall, Is.Zero);
            Tick(2, 3);
            Assert.That(_hold.Fall, Is.EqualTo(Frame / BatteryHold.FallSeconds).Within(0.001f));
        }

        /// <summary>With Less motion a lost bar is gone at once, seen or not.</summary>
        /// <param name="seen">The HUD is there.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void WithLessMotionItJustGoes(bool seen)
        {
            _hold.Tick(3, 3, seen, true, Frame);
            Assert.That(_hold.Tick(2, 3, seen, true, Frame), Is.True);
            AssertBars(3, 2, 0);
        }

        /// <summary>The fourth bar of the Safety bar is a bar like the others: the battery empties from the right, one by one.</summary>
        [Test]
        public void FourBarsEmptyOneByOne()
        {
            Tick(4, 4);
            for (int left = 3; left >= 0; left--)
            {
                Tick(left, 4);
                AssertBars(4, left, 1);
                Wait(4, left);
                AssertBars(4, left, 0);
            }
        }

        /// <summary>A second loss in the middle of the first fall loses no bar out of sight.</summary>
        [Test]
        public void TwoLossesFallTogether()
        {
            Tick(3, 3);
            Tick(2, 3);
            Tick(2, 3);
            Tick(1, 3);
            AssertBars(3, 1, 2);
            Wait(3, 1);
            AssertBars(3, 1, 0);
        }

        /// <summary>A new run has a full battery at once, also in the middle of a fall, and the hall has none.</summary>
        [Test]
        public void ANewRunIsFullAtOnce()
        {
            Tick(3, 3);
            Tick(2, 3);
            Assert.That(Tick(3, 3), Is.True);
            AssertBars(3, 3, 0);
            Tick(1, 3);
            Assert.That(Tick(0, 0), Is.True);
            AssertBars(0, 0, 0);
            Tick(4, 4);
            AssertBars(4, 4, 0);
        }

        /// <summary>Numbers that cannot be are held in the battery.</summary>
        [Test]
        public void ImpossibleNumbersStayInTheBattery()
        {
            Tick(5, 3);
            AssertBars(3, 3, 0);
            Tick(-1, 3);
            AssertBars(3, 0, 3);
            Tick(2, -1);
            AssertBars(0, 0, 0);
        }

        private bool Tick(int bars, int full, bool seen = true)
        {
            return _hold.Tick(bars, full, seen, false, Frame);
        }

        private void Wait(int full, int left)
        {
            for (int i = 0; i < 20; i++)
            {
                Tick(left, full);
            }
        }

        private void AssertBars(int full, int left, int falling)
        {
            Assert.That(_hold.Full, Is.EqualTo(full), "places");
            Assert.That(_hold.Left, Is.EqualTo(left), "bars that are left");
            Assert.That(_hold.Falling, Is.EqualTo(falling), "bars that fall");
        }
    }
}
