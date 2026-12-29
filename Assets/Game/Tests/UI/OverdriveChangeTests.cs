using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T12: the 2.4 s of an Overdrive in their order (UI_DESIGN.md section 7).</summary>
    public sealed class OverdriveChangeTests
    {
        private const float Frame = 1f / 60f;

        private OverdriveChange _change;

        /// <summary>Level 21 with a rim that is a quarter full, at 47 km/h and x1.1.</summary>
        [SetUp]
        public void Begin()
        {
            _change = new OverdriveChange();
            _change.Begin(21, 47, 0.25f, 1.1f, false);
        }

        /// <summary>Without a change nothing is held back: what was won before is lit, and the factor is the present one.</summary>
        [Test]
        public void AtRestEverythingIsAsItIs()
        {
            var rest = new OverdriveChange();
            Assert.That(rest.Running, Is.False);
            Assert.That(rest.LightShare, Is.EqualTo(1f));
            Assert.That(rest.Multiplier(1.43f), Is.EqualTo(1.43f));
            Assert.That(rest.Tick(1f), Is.False);
        }

        /// <summary>First the level runs down, then the district lights up, then the factor stamps in, then the hall goes on.</summary>
        [Test]
        public void OneThingHappensAfterTheOther()
        {
            Assert.That(_change.Level, Is.EqualTo(21));
            Assert.That(_change.Fraction, Is.EqualTo(0.25f));
            Assert.That(_change.KmH(12), Is.EqualTo(47));
            Assert.That(Pass(0.4f), Is.Zero);
            Assert.That(_change.Level, Is.InRange(9, 12));
            Assert.That(_change.KmH(12), Is.InRange(28, 31));
            Assert.That(_change.LightShare, Is.Zero, "the city waits for the rim");
            Assert.That(_change.Multiplier(1.43f), Is.EqualTo(1.1f), "the old factor stays until the new one stamps in");
            Pass(0.42f);
            Assert.That(_change.Level, Is.Zero);
            Assert.That(_change.Fraction, Is.Zero);
            Assert.That(_change.KmH(12), Is.EqualTo(12));
            Pass(0.38f);
            Assert.That(_change.LightShare, Is.EqualTo(0.5f).Within(0.05f));
            Assert.That(_change.Stamped, Is.False);
            Pass(0.42f);
            Assert.That(_change.LightShare, Is.EqualTo(1f));
            Assert.That(_change.Stamped, Is.True);
            Assert.That(_change.Multiplier(1.43f), Is.EqualTo(1.43f));
            Assert.That(Pass(0.7f), Is.Zero, "2.32 s");
            Assert.That(Pass(0.2f), Is.EqualTo(1), "it ends once");
            Assert.That(_change.Running, Is.False);
            Assert.That(Pass(5f), Is.Zero);
        }

        /// <summary>A tap ends it only after 0.8 s: before that it is the second tap on the button.</summary>
        [Test]
        public void ATapSkipsItAfterTheRimHasDrained()
        {
            Pass(0.7f);
            _change.Skip();
            Assert.That(Pass(Frame), Is.Zero);
            Assert.That(_change.Running, Is.True);
            Pass(0.15f);
            Assert.That(_change.MaySkip, Is.True);
            _change.Skip();
            Assert.That(_change.LightShare, Is.EqualTo(1f), "what a tap skips is done and not left out");
            Assert.That(Pass(Frame), Is.EqualTo(1));
            Assert.That(_change.Running, Is.False);
        }

        /// <summary>With Less motion nothing runs down; the times stay, so that whoever looks sees the same three things.</summary>
        [Test]
        public void LessMotionShowsTheNewValuesAtOnce()
        {
            _change.Begin(21, 47, 0.25f, 1.1f, true);
            Assert.That(_change.Level, Is.Zero);
            Assert.That(_change.Fraction, Is.Zero);
            Assert.That(_change.KmH(12), Is.EqualTo(12));
            Assert.That(_change.Multiplier(1.43f), Is.EqualTo(1.1f));
            Pass(1.7f);
            Assert.That(_change.Stamped, Is.True);
        }

        /// <summary>The level never jumps up or below 0 on its way down.</summary>
        [Test]
        public void TheLevelOnlyFalls()
        {
            int last = 21;
            for (int i = 0; i < 70; i++)
            {
                Pass(Frame);
                Assert.That(_change.Level, Is.InRange(0, last));
                last = _change.Level;
            }

            Assert.That(last, Is.Zero);
        }

        // Returns how many times the change said that it is over.
        private int Pass(float seconds)
        {
            int ends = 0;
            for (int left = (int)System.Math.Round(seconds / Frame); left > 0; left--)
            {
                ends += _change.Tick(Frame) ? 1 : 0;
            }

            return ends;
        }
    }
}
