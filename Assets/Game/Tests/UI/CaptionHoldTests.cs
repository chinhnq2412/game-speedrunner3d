using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T12: the picture of a sound stays at least 0.9 s, however short the sound is.</summary>
    public sealed class CaptionHoldTests
    {
        private const int Boot = 1, Tyre = 2, Roller = 8, Bar = 9, Finish = 10, Beacon = 11, Ball = 12;
        private const float Frame = 1f / 30f;

        private CaptionHold _hold;

        /// <summary>Begins in silence.</summary>
        [SetUp]
        public void Begin()
        {
            _hold = new CaptionHold();
        }

        /// <summary>A stamp of one frame can be read, and then the picture goes.</summary>
        [Test]
        public void AShortSoundIsReadable()
        {
            _hold.Tick(Boot, -1, true, Frame);
            Quiet(0.8f);
            Assert.That(_hold.Kind, Is.EqualTo(Boot));
            Assert.That(_hold.Side, Is.EqualTo(-1), "silence does not move it");
            Quiet(0.2f);
            Assert.That(_hold.Kind, Is.Zero);
        }

        /// <summary>A sound that lasts shows as long as it is there and not longer.</summary>
        [Test]
        public void ALongSoundEndsWithItself()
        {
            for (int i = 0; i < 60; i++)
            {
                _hold.Tick(Tyre, 0, true, Frame);
                Assert.That(_hold.Kind, Is.EqualTo(Tyre));
            }

            _hold.Tick(0, 0, true, Frame);
            Assert.That(_hold.Kind, Is.Zero);
        }

        /// <summary>The next stamp begins its own 0.9 s, also while the picture of the last one is still there.</summary>
        [Test]
        public void TheNextSoundBeginsAnew()
        {
            _hold.Tick(Boot, 0, true, Frame);
            Quiet(0.6f);
            _hold.Tick(Boot, 0, true, Frame);
            Quiet(0.8f);
            Assert.That(_hold.Kind, Is.EqualTo(Boot));
        }

        /// <summary>Another danger, or the same one on the other side, takes the place at once.</summary>
        [Test]
        public void ANewSoundTakesThePlaceAtOnce()
        {
            _hold.Tick(Boot, -1, true, Frame);
            _hold.Tick(Tyre, 1, true, Frame);
            Assert.That(_hold.Kind, Is.EqualTo(Tyre));
            Assert.That(_hold.Side, Is.EqualTo(1));
        }

        /// <summary>Nothing hangs over from a run into a panel or into the hall.</summary>
        [Test]
        public void ItGoesWithTheGame()
        {
            _hold.Tick(Boot, 1, true, Frame);
            _hold.Tick(Boot, 1, false, Frame);
            Assert.That(_hold.Kind, Is.Zero);
            _hold.Tick(0, 0, true, Frame);
            Assert.That(_hold.Kind, Is.Zero);
        }

        /// <summary>The roller, a lost bar and the finish sound as the HUD goes: they can still be read, also while Klonk steps on.</summary>
        /// <param name="kind">Number of the sound.</param>
        [TestCase(Roller)]
        [TestCase(Bar)]
        [TestCase(Finish)]
        public void WhatEndsARunOutlastsTheHud(int kind)
        {
            _hold.Tick(Boot, -1, true, Frame);
            _hold.Leave(kind, 0, Frame);
            Assert.That(_hold.Kind, Is.EqualTo(kind));
            for (float t = 0f; t < 0.8f; t += Frame)
            {
                _hold.Leave(Boot, -1, Frame);
                Assert.That(_hold.Kind, Is.EqualTo(kind), "after " + t + " s");
                Assert.That(_hold.Side, Is.Zero, "a step does not move it");
            }

            _hold.Leave(0, 0, 0.2f);
            Assert.That(_hold.Kind, Is.Zero, "it goes after its time");
            _hold.Leave(kind, 0, Frame);
            _hold.Tick(kind, 0, false, Frame);
            Assert.That(_hold.Kind, Is.Zero, "a panel takes it away");
        }

        /// <summary>The picture of a danger goes with the HUD, whether it still sounds or not.</summary>
        /// <param name="kind">Number of the sound.</param>
        [TestCase(Boot)]
        [TestCase(Tyre)]
        [TestCase(Beacon)]
        [TestCase(Ball)]
        public void ADangerGoesWithTheHud(int kind)
        {
            _hold.Tick(kind, 1, true, Frame);
            _hold.Leave(kind, 1, Frame);
            Assert.That(_hold.Kind, Is.Zero);
        }

        private void Quiet(float seconds)
        {
            for (float t = 0f; t < seconds - 0.001f; t += Frame)
            {
                _hold.Tick(0, 0, true, Frame);
            }
        }
    }
}
