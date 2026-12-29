using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The pictures of the warning sounds, UI_DESIGN.md section 5: which danger, and on which side.</summary>
    public sealed class SoundCaptionTests
    {
        private const float Tick = Rig.Step;
        private static readonly V3 Tavi = new V3(3f, 0f, 40f);

        /// <summary>The side is the one of the picture, whichever way it looks. Up to 1.5 m beside Tavi is the middle, also behind him.</summary>
        /// <param name="yaw">Heading of the picture in degrees.</param>
        /// <param name="ahead">Metres of the danger ahead of Tavi in the picture.</param>
        /// <param name="right">Metres to the right in the picture.</param>
        /// <param name="side">The side.</param>
        [TestCase(0f, 6f, 1.6f, 1)]
        [TestCase(0f, 6f, 1.4f, 0)]
        [TestCase(0f, 6f, 0f, 0)]
        [TestCase(0f, 6f, -1.4f, 0)]
        [TestCase(0f, 6f, -1.6f, -1)]
        [TestCase(0f, -4f, 5f, 1)]
        [TestCase(90f, 6f, 4f, 1)]
        [TestCase(90f, 6f, -4f, -1)]
        [TestCase(-60f, 15f, 1f, 0)]
        [TestCase(180f, 2f, 9f, 1)]
        [TestCase(180f, 2f, -9f, -1)]
        public void TheSideIsTheOneOfThePicture(float yaw, float ahead, float right, int side)
        {
            double turn = yaw * Math.PI / 180.0;
            var at = new V3(
                Tavi.X + (float)((ahead * Math.Sin(turn)) + (right * Math.Cos(turn))),
                0f,
                Tavi.Z + (float)((ahead * Math.Cos(turn)) - (right * Math.Sin(turn))));
            Assert.That(SoundCaption.SideOf(at, Tavi, yaw), Is.EqualTo(side));
        }

        /// <summary>
        /// A picture lasts as long as its sound and keeps the side it began on; the next sound takes its place at once, and a cut ends it.
        /// </summary>
        /// <param name="seconds">How long it sounds.</param>
        [TestCase(SoundCaption.KeySounds)]
        [TestCase(SoundCaption.LiftSounds)]
        [TestCase(SoundCaption.TyreSounds)]
        [TestCase(SoundCaption.SpinSounds)]
        [TestCase(SoundCaption.GustSounds)]
        public void APictureLastsAsLongAsItsSound(float seconds)
        {
            var caption = new SoundCaption();
            Assert.That(caption.Kind, Is.EqualTo(SoundCaption.None));
            caption.Hear(SoundCaption.Boot, new V3(9f, 0f, 45f), Tavi, 0f, seconds);
            float shown = 0f;
            while (caption.Kind != SoundCaption.None && shown < 5f)
            {
                Assert.That(caption.Kind, Is.EqualTo(SoundCaption.Boot));
                Assert.That(caption.Side, Is.EqualTo(1));
                caption.Tick(Tick);
                shown += Tick;
            }

            Assert.That(shown, Is.EqualTo(seconds).Within(1.5f * Tick));
            Assert.That(caption.Side, Is.EqualTo(0));

            caption.Hear(SoundCaption.Boot, new V3(9f, 0f, 45f), Tavi, 0f, seconds);
            caption.Hear(SoundCaption.Tyre, new V3(-9f, 0f, 45f), Tavi, 0f, seconds);
            Assert.That(caption.Kind, Is.EqualTo(SoundCaption.Tyre));
            Assert.That(caption.Side, Is.EqualTo(-1));
            caption.Hear(SoundCaption.Fan, new V3(9f, 0f, 45f), Tavi, 0f, seconds);
            Assert.That(caption.Kind, Is.EqualTo(SoundCaption.Fan));
            Assert.That(caption.Side, Is.EqualTo(1));
            caption.Silence();
            Assert.That(caption.Kind, Is.EqualTo(SoundCaption.None));
        }

        /// <summary>The sound of a row is about the tyre whose lane is nearest to Tavi.</summary>
        [Test]
        public void ARowSoundsFromItsNearestTyre()
        {
            TyreClock tyres = HillTrial.ClockAt(1f);
            int row = -1;
            foreach (TyreBody tyre in tyres.Bodies)
            {
                row = tyre.Stage == TyreStage.Rolling ? tyre.Row : row;
            }

            Assert.That(row, Is.GreaterThanOrEqualTo(0), "a row rolls");
            foreach (int lane in tyres.LanesOf(row))
            {
                float u = HillShelter.LaneU(HillTrial.Data, lane);
                int near = SoundCaption.NearestOf(tyres.Bodies, row, u + 0.4f);
                Assert.That(near, Is.GreaterThanOrEqualTo(0));
                Assert.That(tyres.Bodies[near].Row, Is.EqualTo(row));
                Assert.That(tyres.Bodies[near].Lane, Is.EqualTo(lane));
            }

            Assert.That(SoundCaption.NearestOf(tyres.Bodies, 999, 0f), Is.EqualTo(-1), "no such row");
        }
    }
}
