using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Which piece of music plays how loud.</summary>
    public sealed class MusicMixTests
    {
        private const float Dt = 1f / 60f;
        private const float Hall = 0.4f, Run = 0.5f;

        /// <summary>The place decides the piece; a knock-out and its panel keep the one that plays.</summary>
        /// <param name="phase">Part of the game.</param>
        /// <param name="track">The piece.</param>
        [TestCase(RunPhase.Home, MusicTrack.Hall)]
        [TestCase(RunPhase.Hall, MusicTrack.Hall)]
        [TestCase(RunPhase.Zone, MusicTrack.Run)]
        [TestCase(RunPhase.PowderReturn, MusicTrack.Run)]
        [TestCase(RunPhase.Plaza, MusicTrack.Run)]
        public void EachPlaceHasItsPiece(RunPhase phase, MusicTrack track)
        {
            var mix = new MusicMix();
            mix.Tick(phase, false, Dt);
            Assert.That(mix.Track, Is.EqualTo(track));
            Assert.That(mix.Volume(track, 1f), Is.EqualTo(track == MusicTrack.Hall ? Hall : Run).Within(0.001f), "no fade before the first picture");
            Assert.That(mix.Volume(Other(track), 1f), Is.EqualTo(0f));
            Play(mix, RunPhase.KnockOut, 1f);
            Play(mix, RunPhase.Result, 1f);
            Assert.That(mix.Track, Is.EqualTo(track), "it goes on behind the panel");
        }

        /// <summary>One piece becomes the other in 1.2 s. Both together are never quieter than the calm one and never louder than the driving one.</summary>
        [Test]
        public void OnePieceBecomesTheOther()
        {
            var mix = new MusicMix();
            mix.Tick(RunPhase.Hall, false, Dt);
            float seconds = 0f;
            while (mix.Volume(MusicTrack.Hall, 1f) > 0f)
            {
                mix.Tick(RunPhase.Zone, false, Dt);
                seconds += Dt;
                float hall = mix.Volume(MusicTrack.Hall, 1f);
                float run = mix.Volume(MusicTrack.Run, 1f);
                Assert.That(System.Math.Sqrt(hall * hall + run * run), Is.InRange(Hall - 0.001, Run + 0.001), "after " + seconds + " s");
                Assert.That(seconds, Is.LessThan(2f));
            }

            Assert.That(seconds, Is.EqualTo(MusicMix.CrossSeconds).Within(2f * Dt));
            Assert.That(mix.Volume(MusicTrack.Run, 1f), Is.EqualTo(Run).Within(0.001f));
        }

        /// <summary>Behind a panel and in a pause the music steps back within 0.2 s, and comes again after it.</summary>
        /// <param name="panel">A knock-out; else a pause.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void TheMusicStepsBack(bool panel)
        {
            var mix = new MusicMix();
            mix.Tick(RunPhase.Zone, false, Dt);
            for (int i = 0; i < 13; i++)
            {
                mix.Tick(panel ? RunPhase.KnockOut : RunPhase.Zone, !panel, Dt);
            }

            Assert.That(mix.Volume(MusicTrack.Run, 1f), Is.EqualTo(MusicMix.Behind * Run).Within(0.001f));
            Play(mix, RunPhase.Zone, 0.25f);
            Assert.That(mix.Volume(MusicTrack.Run, 1f), Is.EqualTo(Run).Within(0.001f));
        }

        /// <summary>The slider of the settings counts at once; at 0 nothing has to play.</summary>
        [Test]
        public void TheSettingCountsAtOnce()
        {
            var mix = new MusicMix();
            mix.Tick(RunPhase.Hall, false, Dt);
            Assert.That(mix.Volume(MusicTrack.Hall, 0.5f), Is.EqualTo(0.5f * Hall).Within(0.001f));
            Assert.That(mix.Volume(MusicTrack.Hall, 0f), Is.EqualTo(0f));
        }

        /// <summary>The layer of the chase comes in over 0.5 s and goes over 1 s, as loud as the music of the run, and steps back with it.</summary>
        [Test]
        public void TheChaseLiesOverTheRun()
        {
            var mix = new MusicMix();
            mix.Tick(RunPhase.Zone, false, Dt);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(0f), "nobody hunts him yet");
            mix.Chase = true;
            Play(mix, RunPhase.Zone, 0.5f * MusicMix.ChaseIn);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(0.5f * Run).Within(0.03f));
            Play(mix, RunPhase.Zone, MusicMix.ChaseIn);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(Run).Within(0.001f));
            Assert.That(mix.ChaseVolume(0.5f), Is.EqualTo(0.5f * Run).Within(0.001f), "the setting");
            Play(mix, RunPhase.KnockOut, 0.25f);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(MusicMix.Behind * Run).Within(0.001f), "behind a panel");
            Play(mix, RunPhase.Zone, 0.25f);
            mix.Chase = false;
            Play(mix, RunPhase.Zone, 0.5f * MusicMix.ChaseOut);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(0.5f * Run).Within(0.03f));
            Assert.That(mix.Volume(MusicTrack.Run, 1f), Is.EqualTo(Run).Within(0.001f), "the run goes on below it");
            Play(mix, RunPhase.Zone, MusicMix.ChaseOut);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(0f));
        }

        /// <summary>Whoever is back in the hall hears no chase, even if nobody has called it off.</summary>
        [Test]
        public void TheHallHasNoChase()
        {
            var mix = new MusicMix { Chase = true };
            Play(mix, RunPhase.Zone, 1f);
            Play(mix, RunPhase.Hall, MusicMix.CrossSeconds + Dt);
            Assert.That(mix.ChaseVolume(1f), Is.EqualTo(0f));
        }

        private static MusicTrack Other(MusicTrack track)
        {
            return track == MusicTrack.Hall ? MusicTrack.Run : MusicTrack.Hall;
        }

        private static void Play(MusicMix mix, RunPhase phase, float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                mix.Tick(phase, false, Dt);
            }
        }
    }
}
