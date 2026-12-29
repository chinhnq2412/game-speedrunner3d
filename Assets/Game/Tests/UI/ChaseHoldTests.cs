using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>When the marker of a danger behind Tavi comes and goes, what it says, and how fast it beats. Needs no engine.</summary>
    public sealed class ChaseHoldTests
    {
        private const int FallingRoad = 1, Klonk = 2;
        private const float Frame = 1f / 60f;

        private ChaseHold _hold;

        /// <summary>Begins with nothing behind Tavi.</summary>
        [SetUp]
        public void Begin()
        {
            _hold = new ChaseHold();
        }

        /// <summary>A model that nobody has filled has nothing behind Tavi.</summary>
        [Test]
        public void AnEmptyModelShowsNothing()
        {
            HudModel model = default;
            Show(model.Behind, model.BehindMetres);
            Assert.That(_hold.Kind, Is.Zero);
        }

        /// <summary>The falling road comes below 15 m and goes above 16 m, so it does not flicker between the two.</summary>
        [Test]
        public void TheFallComesAtFifteenAndGoesAtSixteen()
        {
            foreach ((float metres, int kind) in new[]
                     { (24f, 0), (15.5f, 0), (15f, 0), (14.9f, 1), (15.1f, 1), (14.9f, 1), (16f, 1), (16.1f, 0), (15.5f, 0), (14.9f, 1), (0f, 1) })
            {
                Show(FallingRoad, metres);
                Assert.That(_hold.Kind, Is.EqualTo(kind), metres + " m");
            }

            Show(0, 0f);
            Assert.That(_hold.Kind, Is.Zero, "it is over");
        }

        /// <summary>Klonk shows at any distance.</summary>
        [Test]
        public void KlonkShowsAllTheTime()
        {
            foreach (float metres in new[] { 24f, 140f, 3f })
            {
                Show(Klonk, metres);
                Assert.That(_hold.Kind, Is.EqualTo(Klonk), metres + " m");
                Assert.That(_hold.Metres, Is.EqualTo((int)metres));
            }

            Show(FallingRoad, 15.5f);
            Assert.That(_hold.Kind, Is.Zero, "a danger does not come nearer because another one was there");
        }

        /// <summary>The metres are whole, never more than there are and never below 0.</summary>
        /// <param name="metres">Metres back to the danger.</param>
        /// <param name="shown">What the marker says.</param>
        [TestCase(12f, 12)]
        [TestCase(11.99f, 11)]
        [TestCase(0.4f, 0)]
        [TestCase(-0.3f, 0)]
        public void TheMetresAreWhole(float metres, int shown)
        {
            Show(FallingRoad, metres);
            Assert.That(_hold.Metres, Is.EqualTo(shown));
        }

        /// <summary>It goes at once with the HUD, and it does not hang over.</summary>
        [Test]
        public void ItGoesWithTheHud()
        {
            Show(FallingRoad, 10f);
            _hold.Tick(FallingRoad, 10f, false, Frame);
            Assert.That(_hold.Kind, Is.Zero);
            Show(FallingRoad, 15.5f);
            Assert.That(_hold.Kind, Is.Zero, "it comes back like a new one");
        }

        /// <summary>The plate swells and falls once in 0.6 s, and below 6 m faster, but never more than three times in a second.</summary>
        /// <param name="metres">Metres back to the danger.</param>
        /// <param name="beats">Beats in six seconds.</param>
        [TestCase(12f, 10)]
        [TestCase(6f, 10)]
        [TestCase(5.9f, 18)]
        public void ItBeatsFasterWhenItIsClose(float metres, int beats)
        {
            Show(FallingRoad, metres);
            Assert.That(_hold.Swell, Is.Zero.Within(1e-6f), "it begins at rest");
            int tops = 0;
            float before = _hold.Swell, largest = 0f;
            bool rises = true;
            for (int i = 0; i < 360; i++)
            {
                Show(FallingRoad, metres);
                tops += rises && _hold.Swell < before ? 1 : 0;
                rises = _hold.Swell > before;
                before = _hold.Swell;
                Assert.That(before, Is.InRange(0f, 1f));
                largest = before > largest ? before : largest;
            }

            Assert.That(tops, Is.EqualTo(beats));
            Assert.That(largest, Is.GreaterThan(0.95f));
            Assert.That(ChaseHold.FastBeat * 3f, Is.GreaterThanOrEqualTo(1f), "three in a second");
        }

        private void Show(int kind, float metres)
        {
            _hold.Tick(kind, metres, true, Frame);
        }
    }
}
