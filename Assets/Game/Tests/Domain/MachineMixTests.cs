using NUnit.Framework;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The hum of the Spin Ring, the rolling of the nearest tyre and the drone of the belts: when they are heard, and that they never jump.</summary>
    public sealed class MachineMixTests
    {
        private const float Frame = 1f / 60f, Far = float.PositiveInfinity;

        /// <summary>The ring zips alone at first; the hum comes up below the end of the zip and is gone soon after Tavi has left.</summary>
        [Test]
        public void TheHumTakesOverFromTheZip()
        {
            var mix = new MachineMix();
            float ring = 0f;
            for (; ring < 0.2f; ring += Frame)
            {
                mix.Tick(false, ring, Far, 0f, Far, Frame);
                Assert.That(mix.Hum, Is.EqualTo(0f), "the zip sounds alone at " + ring);
            }

            for (; ring < 0.7f; ring += Frame)
            {
                mix.Tick(false, ring, Far, 0f, Far, Frame);
            }

            float full = mix.Hum;
            Assert.That(full, Is.GreaterThan(0.2f), "before the zip ends at 0.7 s");
            Run(mix, false, 0f, Far, 0.5f);
            Assert.That(mix.Hum, Is.EqualTo(0f));
        }

        /// <summary>A tyre gets louder all the way to Tavi and is heard from its side, and none is heard from far away.</summary>
        [Test]
        public void ATyreGrowsAsItComes()
        {
            var mix = new MachineMix();
            Run(mix, false, 0f, MachineMix.TyreReach, 1f);
            Assert.That(mix.Tyre, Is.EqualTo(0f));
            float before = 0f;
            for (float away = 18f; away >= 2f; away -= 4f)
            {
                Run(mix, false, 0f, away, 1f);
                Assert.That(mix.Tyre, Is.GreaterThan(before), "at " + away + " m");
                before = mix.Tyre;
            }

            Assert.That(before, Is.InRange(0.3f, 0.5f), "its warning stays on top");
            Run(mix, false, 0f, 2f, 1f, -0.8f);
            Assert.That(mix.Side, Is.EqualTo(-0.8f).Within(0.01f));
        }

        /// <summary>The belts are loudest under him, softer in a rest between two blocks, and gone some metres before the first one.</summary>
        [Test]
        public void TheBeltsHumAroundHim()
        {
            const float middleOfARest = 4f;
            var mix = new MachineMix();
            Run(mix, false, 0f, Far, 1f, 0f, MachineMix.BeltReach);
            Assert.That(mix.Belt, Is.EqualTo(0f));
            Run(mix, false, 0f, Far, 1f, 0f, middleOfARest);
            float rest = mix.Belt;
            Run(mix, false, 0f, Far, 1f, 0f, 0f);
            Assert.That(rest, Is.InRange(0.5f * mix.Belt, 0.8f * mix.Belt));
            Assert.That(mix.Belt, Is.InRange(0.3f, 0.5f), "the ticks of the lamps stay on top");
        }

        /// <summary>Rest silences all within half a second, and no step from picture to picture is large enough to click.</summary>
        [Test]
        public void NothingJumps()
        {
            var mix = new MachineMix();
            Run(mix, false, 5f, 1f, 1f, 0f, 0f);
            Assert.That(mix.Hum * mix.Tyre * mix.Belt, Is.GreaterThan(0f));
            for (int i = 0; i < 30; i++)
            {
                float hum = mix.Hum, tyre = mix.Tyre, side = mix.Side, belt = mix.Belt;
                mix.Tick(true, 5f, i < 15 ? 1f : Far, -1f, i < 15 ? 0f : Far, Frame);
                Assert.That(hum - mix.Hum, Is.InRange(0f, 0.05f));
                Assert.That(tyre - mix.Tyre, Is.InRange(0f, 0.05f));
                Assert.That(side - mix.Side, Is.InRange(0f, 0.11f));
                Assert.That(belt - mix.Belt, Is.InRange(0f, 0.05f));
            }

            Assert.That(mix.Hum + mix.Tyre + mix.Belt, Is.EqualTo(0f));
        }

        private static void Run(MachineMix mix, bool rests, float ringTime, float tyreAway, float seconds, float side = 0f, float beltAway = Far)
        {
            for (float t = 0f; t < seconds; t += Frame)
            {
                mix.Tick(rests, ringTime, tyreAway, side, beltAway, Frame);
            }
        }
    }
}
