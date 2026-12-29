using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T12 and V12: the chips of the Safety bar, of a sound and of the multiplier, each in its place and only where it means something.</summary>
    public sealed class ChipTests
    {
        private const string Safety = "Screen/Hud/Safety", Factor = "Screen/Hud/Multiplier";
        private const string Left = "Screen/Hud/CaptionLeft", Right = "Screen/Hud/CaptionRight";
        private const int Boot = 1, Tyre = 2, Roller = 8, Bar = 9, Finish = 10, Beacon = 11, Ball = 12;

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>The Safety bar says 1 until its return was used and 0 after it, in a run and nowhere else.</summary>
        /// <param name="textSize">Setting Text size, 0 to 2.</param>
        [TestCase(0)]
        [TestCase(2)]
        public void TheSafetyChipCountsTheFreeReturn(int textSize)
        {
            Build("en", textSize);
            _bench.Model.Safety = 1;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Safety), Is.False, "nothing to be saved from in the hall");
            GoToZone();
            Assert.That(_bench.Shown(Safety), Is.True);
            Assert.That(_bench.TextOf(Safety + "/Text"), Is.EqualTo("1"));
            AssertPlace(Safety, _bench.Ui.Layout.Safety);
            _bench.AssertTextsFit(Safety, "the free return");
            _bench.AssertTextsStandOut(Safety, "the free return");
            _bench.Model.Safety = 2;
            _bench.Frames(1);
            Assert.That(_bench.TextOf(Safety + "/Text"), Is.EqualTo("0"));
            _bench.AssertTextsStandOut(Safety, "used");
            _bench.Model.Safety = 0;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Safety), Is.False, "the option is off");
        }

        /// <summary>A sound shows on the side it comes from, and on both sides when it is ahead; it stays 0.9 s.</summary>
        /// <param name="kind">1 boot, 2 tyre, 11 beacon, 12 snowball.</param>
        /// <param name="side">-1 left, 0 ahead, 1 right.</param>
        [TestCase(Beacon, 0)]
        [TestCase(Ball, 1)]
        [TestCase(Boot, -1)]
        [TestCase(Boot, 0)]
        [TestCase(Boot, 1)]
        [TestCase(Tyre, 0)]
        public void ACaptionShowsWhereTheSoundComesFrom(int kind, int side)
        {
            Build("en", 0);
            GoToZone();
            Assert.That(_bench.Shown(Left) || _bench.Shown(Right), Is.False);
            _bench.Model.Caption = kind;
            _bench.Model.CaptionSide = side;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Left), Is.EqualTo(side <= 0));
            Assert.That(_bench.Shown(Right), Is.EqualTo(side >= 0));
            AssertPlace(Left, _bench.Ui.Layout.Caption(-1));
            AssertPlace(Right, _bench.Ui.Layout.Caption(1));
            _bench.Model.Caption = 0;
            _bench.Model.CaptionSide = 0;
            _bench.Frames(7);
            Assert.That(_bench.Shown(Left), Is.EqualTo(side <= 0), "it can still be read");
            Assert.That(_bench.Shown(Right), Is.EqualTo(side >= 0), "it can still be read");
            _bench.Frames(4);
            Assert.That(_bench.Shown(Left) || _bench.Shown(Right), Is.False);
        }

        /// <summary>
        /// The roller, a lost bar and the finish sound as the HUD goes. Their chip stays without it, also while another danger sounds, and goes
        /// with the panel; that of a danger goes with the HUD.
        /// </summary>
        /// <param name="kind">Number of the sound.</param>
        /// <param name="phase">What begins with it.</param>
        /// <param name="stays">Whether it can still be read.</param>
        [TestCase(Roller, RunPhase.KnockOut, true)]
        [TestCase(Bar, RunPhase.KnockOut, true)]
        [TestCase(Finish, RunPhase.Result, true)]
        [TestCase(Boot, RunPhase.KnockOut, false)]
        [TestCase(Ball, RunPhase.KnockOut, false)]
        public void WhatEndsARunCanStillBeRead(int kind, RunPhase phase, bool stays)
        {
            Build("en", 0);
            GoToZone();
            _bench.Model.Phase = phase;
            _bench.Model.Caption = kind;
            _bench.Model.CaptionSide = 0;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Left) && _bench.Shown(Right), Is.EqualTo(stays));
            _bench.Model.Caption = Boot;
            _bench.Frames(4);
            Assert.That(_bench.Shown("Screen/Hud/Speedo"), Is.False, "the HUD has gone");
            Assert.That(_bench.Shown(Left) && _bench.Shown(Right), Is.EqualTo(stays));
            _bench.Model.Caption = kind;
            _bench.Model.Phase = RunPhase.Paused;
            _bench.Frames(3);
            Assert.That(_bench.Shown(Left) || _bench.Shown(Right), Is.False, "nothing over a panel");
        }

        /// <summary>Without the option no sound shows, whatever the game says.</summary>
        [Test]
        public void WithoutTheOptionThereAreNoCaptions()
        {
            Build("en", 0);
            _bench.Save.Current.soundCaptions = false;
            GoToZone();
            _bench.Model.Caption = Boot;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Left) || _bench.Shown(Right), Is.False);
        }

        /// <summary>Check 28: the factor of trail and Overdrive stands in the hall with the decimal sign of the language, and not in a run.</summary>
        /// <param name="language">Language.</param>
        /// <param name="factor">What it says.</param>
        [TestCase("en", "x1.43")]
        [TestCase("vi", "x1,43")]
        public void TheFactorStandsInTheHallOnly(string language, string factor)
        {
            Build(language, 0);
            _bench.Model.Multiplier = 1.43f;
            _bench.Frames(1);
            Assert.That(_bench.TextOf(Factor + "/Text"), Is.EqualTo(factor));
            Assert.That(_bench.Shown(Factor), Is.True);
            GoToZone();
            Assert.That(_bench.Shown(Factor), Is.False);
        }

        private void Build(string language, int textSize)
        {
            ProgressData data = UiBench.Rich();
            data.textSize = textSize;
            data.soundCaptions = true;
            _bench = new UiBench(language, data);
        }

        private void GoToZone()
        {
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone2;
            _bench.Frames(2);
        }

        private void AssertPlace(string path, in UiRect place)
        {
            Rect drawn = _bench.PlaceOf(_bench.Find(path));
            Assert.That(drawn.x, Is.EqualTo(place.X).Within(4f), path + " x");
            Assert.That(drawn.y, Is.EqualTo(place.Y).Within(4f), path + " y");
            Assert.That(drawn.width, Is.EqualTo(place.W).Within(4f), path + " width");
            Assert.That(drawn.height, Is.EqualTo(place.H).Within(4f), path + " height");
        }
    }
}
