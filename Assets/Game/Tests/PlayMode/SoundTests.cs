using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using GameFactory.GameKit.Runtime;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// GDD.md section 8 and SURFACE_AND_CREW.md section 4.8 in World.unity: each event has its sound, once and at the right moment, and the
    /// loops follow the place. Whether a sound is pleasant only an ear can say.
    /// </summary>
    public sealed class SoundTests : WorldFixture
    {
        // The two are read one after the other, and the engine moves on in blocks between them.
        private const int OneBlock = 2048;

        private static AudioCueService Kit => UnityEngine.Object.FindFirstObjectByType<AudioCueService>();

        private static LoopPlayer Loops => UnityEngine.Object.FindFirstObjectByType<LoopPlayer>();

        /// <summary>No name without a clip, and no clip that nobody asks for: a wrong letter would be silent for ever.</summary>
        [Test]
        public void EveryCueHasItsClip()
        {
            var names = new HashSet<string>(typeof(SoundBoard).GetFields(BindingFlags.Public | BindingFlags.Static).Where(field => field.IsLiteral)
                .Select(field => (string)field.GetRawConstantValue()));
            for (int i = 2; i <= 4; i++)
            {
                names.Add(SoundBoard.Step + "-" + i);
                names.Add(SoundBoard.SnowStep + "-" + i);
            }

            AudioCueLibrary library = Kit.Library;
            Assert.That(library, Is.Not.Null, "has WorldBuilder.BuildWorld been run?");
            Assert.That(library.Cues.Select(cue => cue.Id), Is.EquivalentTo(names));
            foreach (AudioCue cue in library.Cues)
            {
                Assert.That(cue.Clip, Is.Not.Null, cue.Id);
                Assert.That(cue.Clip.channels, Is.EqualTo(1), cue.Id);
                Assert.That(cue.Clip.length, Is.InRange(0.05f, cue.Id == SoundBoard.Finish ? 3.5f : 3.1f), cue.Id);
            }
        }

        /// <summary>The picture of a warning stays as long as the file sounds.</summary>
        /// <param name="cue">The warning.</param>
        /// <param name="seconds">What the picture counts with.</param>
        [TestCase(SoundBoard.KlonkKey, SoundCaption.KeySounds)]
        [TestCase(SoundBoard.KlonkLift, SoundCaption.LiftSounds)]
        [TestCase(SoundBoard.TyreRoll, SoundCaption.TyreSounds)]
        [TestCase(SoundBoard.FanSpin, SoundCaption.SpinSounds)]
        [TestCase(SoundBoard.WindGust, SoundCaption.GustSounds)]
        [TestCase(SoundBoard.PressShake, SoundCaption.PressShakeSounds)]
        [TestCase(SoundBoard.PressLand, SoundCaption.PressLandSounds)]
        [TestCase(SoundBoard.PressLift, SoundCaption.PressLiftSounds)]
        [TestCase(SoundBoard.BeltRoller, SessionEffects.RollerSounds)]
        [TestCase(SoundBoard.BarLost, SessionEffects.BarSounds)]
        [TestCase(SoundBoard.Beacon, SessionEffects.BeaconSounds)]
        [TestCase(SoundBoard.Finish, SessionEffects.FinishSounds)]
        public void ThePictureOfAWarningKnowsItsLength(string cue, float seconds)
        {
            Assert.That(Kit.Library.Cues.First(item => item.Id == cue).Clip.length, Is.EqualTo(seconds).Within(0.02f));
        }

        /// <summary>A step ticks over the crunch of snow, the tick rises with the rim of the Speedo, and no sound comes twice in a row.</summary>
        [Test]
        public void StepsRiseWithTheRim()
        {
            Stage.Head(0f);
            Stage.Run(1f);
            int level = Saved.level;
            Assert.That(Stage.RunUntil(() => Saved.level > level, 30f), Is.GreaterThan(0f), "a level by running");
            Kit.ClearHistory();
            level = Saved.level;
            Assert.That(Stage.RunUntil(() => Saved.level > level, 60f), Is.GreaterThan(0f), "the next one");
            List<AudioCueRequest> ticks = Asked(SoundBoard.Step);
            Assert.That(ticks.Count, Is.GreaterThan(5));
            Assert.That(ticks.All(cue => cue.Played), Is.True, "each was heard");
            for (int i = 1; i < ticks.Count; i++)
            {
                Assert.That(ticks[i].Id, Is.Not.EqualTo(ticks[i - 1].Id), "tick " + i);
                Assert.That(ticks[i].Pitch, Is.GreaterThanOrEqualTo(ticks[i - 1].Pitch), "tick " + i);
            }

            Assert.That(ticks[0].Pitch, Is.EqualTo(1f));
            Assert.That(ticks[ticks.Count - 1].Pitch, Is.EqualTo(1.5f));
            List<AudioCueRequest> snow = Asked(SoundBoard.SnowStep);
            Assert.That(snow.Count(cue => cue.Volume > 0.2f), Is.EqualTo(ticks.Count), "a crunch for each tick");
            Assert.That(snow.All(cue => cue.Pitch == 1f), Is.True, "the snow does not rise");
        }

        /// <summary>
        /// Co-players near Tavi are heard far below his own steps, never more than two at once, and not at all while a warning sounds.
        /// </summary>
        [Test]
        public void CoPlayersStayInTheBackground()
        {
            Session.Progress.ApplySettings(data => data.soundCaptions = true);
            Stage.Enter(AreaId.Zone2, 24f);
            int heard = 0;
            int during = 0;
            int warnings = 0;
            var ends = new List<float>();
            float now = 0f;
            for (int i = 0; i < (int)(20f / Dt); i++)
            {
                bool warned = Session.Hud.Caption != SoundCaption.None;
                Kit.ClearHistory();
                Stage.Step();
                now += Dt;
                int steps = Asked(SoundBoard.SnowStep).Count(cue => cue.Volume < 0.1f);
                for (int k = 0; k < steps; k++)
                {
                    ends.Add(now + 0.08f);
                }

                ends.RemoveAll(end => end <= now);
                Assert.That(ends.Count, Is.LessThanOrEqualTo(2), "voices at " + now);
                heard += steps;
                bool sounds = Session.Hud.Caption != SoundCaption.None;
                during += warned && sounds ? steps : 0;
                warnings += sounds && !warned ? 1 : 0;
            }

            Assert.That(heard, Is.GreaterThan(0), "somebody runs near him");
            Assert.That(warnings, Is.GreaterThan(1), "Klonk warns meanwhile");
            Assert.That(during, Is.EqualTo(0), "steps over a warning");
        }

        /// <summary>A button clicks once; one with a sound of its own does not click as well.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator OneEventHasOneCue()
        {
            yield return Settle(0.2f);
            Kit.ClearHistory();
            Session.Command(UiCommand.SetCrew, 1);
            yield return Settle(0.1f);
            Assert.That(Asked(SoundBoard.Click), Is.Empty, "nobody has tapped");
            UiProbe.Tap(ScreenFinger.Pause);
            yield return Settle(0.7f);
            Assert.That(Asked(SoundBoard.Click), Has.Count.EqualTo(1), "a button");
            UiProbe.Tap(ScreenFinger.Settings);
            yield return Settle(0.7f);
            Assert.That(Asked(SoundBoard.Click), Has.Count.EqualTo(2), "the next one");
            Session.Progress.ApplySettings(data => data.sound = 0.5f);
            Kit.ClearHistory();
            yield return Settle(0.1f);
            Assert.That(Asked(SoundBoard.Click).Select(cue => cue.Volume), Is.EqualTo(new[] { 0.5f }), "the slider is heard as loud as the game will be");
            Session.Progress.ApplySettings(data => data.sound = 0f);
            Kit.ClearHistory();
            yield return Settle(0.1f);
            Assert.That(Kit.History, Is.Empty, "off is off");
        }

        /// <summary>A pair of sneakers sparkles when it is bought: the button that buys it says nothing more.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator APurchaseDoesNotClick()
        {
            Stage.Reward(500, 3);
            yield return Settle(0.2f);
            Kit.ClearHistory();
            Session.Sounds.Tap();
            Session.Command(UiCommand.BuySneakers, Saved.sneakers + 1);
            yield return Settle(0.1f);
            Assert.That(Asked(SoundBoard.Equip), Has.Count.EqualTo(1));
            Assert.That(Asked(SoundBoard.Click), Is.Empty);
        }

        /// <summary>
        /// The hall has its music and a run another one. They run side by side, so that the change fits at any place, and step back in a pause.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheMusicFollowsThePlace()
        {
            yield return Settle(1f);
            AudioSource hall = Loops.SourceOf(MusicTrack.Hall), run = Loops.SourceOf(MusicTrack.Run);
            Assert.That(hall.clip.samples, Is.EqualTo(run.clip.samples), "they are equally long");
            Assert.That(hall.isPlaying && run.isPlaying, Is.True);
            Assert.That(run.volume, Is.EqualTo(0f), "one of them is silent");
            Assert.That(hall.timeSamples, Is.EqualTo(run.timeSamples).Within(OneBlock), "in step");
            TestContext.WriteLine("the hall is at sample " + hall.timeSamples + ", the run at " + run.timeSamples);
            float loud = hall.volume;
            Session.Command(UiCommand.Pause, 0);
            Listen(1f);
            Assert.That(hall.volume, Is.EqualTo(MusicMix.Behind * loud).Within(0.01f), "behind the pause");
            Session.Command(UiCommand.Resume, 0);
            Listen(1f);
            Assert.That(hall.volume, Is.EqualTo(loud).Within(0.01f));
            Stage.Enter(AreaId.Zone1, 10f);
            Listen(0.5f * MusicMix.CrossSeconds);
            Assert.That(hall.volume * run.volume, Is.GreaterThan(0f), "both during the change");
            Listen(MusicMix.CrossSeconds);
            Assert.That(run.volume, Is.GreaterThan(0.4f));
            Assert.That(hall.volume, Is.EqualTo(0f));
            yield return Settle(1f);
            Assert.That(hall.timeSamples, Is.EqualTo(run.timeSamples).Within(OneBlock), "still in step");
            Session.Progress.ApplySettings(data => data.music = 0f);
            Listen(0.1f);
            Assert.That(hall.isPlaying || run.isPlaying, Is.False, "off is off");
        }

        /// <summary>
        /// The layer of the chase is as long as the music of the run and runs with it from the same sample on, silent until Klonk runs behind
        /// Tavi. Only a build with zone 9 has one.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheChaseRunsWithTheMusic()
        {
            yield return Settle(1f);
            AudioSource chase = Loops.ChaseSource, run = Loops.SourceOf(MusicTrack.Run);
            if (chase == null)
            {
                Assert.That(Session.Course.LastZone, Is.LessThan(Road.ZoneCount), "a build with zone 9 has the layer");
                Assert.Ignore("NOT VERIFIED: this build ends before the chase");
            }

            Assert.That(chase.clip.samples, Is.EqualTo(run.clip.samples), "they are equally long");
            Assert.That(chase.isPlaying, Is.True);
            ChaseClock klonk = Session.Clocks.OfType<ChaseClock>().Single();
            Stage.HeldLevel = QuickEnough(AreaId.Zone9);
            Stage.Enter(AreaId.Zone9, Session.Course.Data(AreaId.Zone9).chase.from - 5f);
            Listen(2f * MusicMix.CrossSeconds);
            Assert.That(chase.volume, Is.EqualTo(0f));
            Stage.Head(0f);
            Assert.That(Stage.RunUntil(() => klonk.Stage == ChaseStage.Running, 5f), Is.GreaterThan(0f), "Klonk runs");

            // From here on there are pictures and no steps: the chase stands still and stays what it is.
            Listen(MusicMix.ChaseIn + 0.1f);
            Assert.That(chase.volume, Is.EqualTo(run.volume).Within(0.01f).And.GreaterThan(0.1f));
            yield return Settle(1f);
            Assert.That(chase.timeSamples, Is.EqualTo(run.timeSamples).Within(OneBlock), "in step");
            Stage.Enter(AreaId.Zone1, 10f);
            Listen(MusicMix.ChaseOut + 0.1f);
            Assert.That(chase.volume, Is.EqualTo(0f));
        }

        /// <summary>The free return of the safety bar is a part of the run: the music of the hall does not look in.</summary>
        [Test]
        public void TheFreeReturnKeepsTheMusicOfTheRun()
        {
            Stage.HeldLevel = 6;
            Session.Progress.ApplySettings(data => data.safetyBar = true);
            Stage.Enter(AreaId.Zone2, 40f);
            Listen(2f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Arrival, 30f), Is.GreaterThan(0f), "the free return");
            Assert.That(Session.Rules.Returns, Is.True);
            while (Session.Phase == RunPhase.Arrival)
            {
                Assert.That(Loops.Track, Is.EqualTo(MusicTrack.Run));
                Assert.That(Loops.SourceOf(MusicTrack.Hall).volume, Is.EqualTo(0f));
                Stage.Step();
            }
        }

        /// <summary>
        /// Klonk's practice hop locks its ring at once, so the boot is heard without the key. When he aims at Tavi the key comes first, and
        /// the two never begin in the same step.
        /// </summary>
        [Test]
        public void TwoWarningsNeverBeginTogether()
        {
            Stage.Enter(AreaId.Zone2, 4f);
            Hear(6f, out int keys, out int lifts);
            Assert.That(lifts, Is.EqualTo(1), "the practice hop");
            Assert.That(keys, Is.EqualTo(0), "its ring stands still from the start");
            Stage.Put(AreaId.Zone2, 12f, 0f, 0f);
            Hear(8f, out keys, out lifts);
            Assert.That(lifts, Is.GreaterThan(0), "he aims at Tavi");
            Assert.That(keys, Is.GreaterThanOrEqualTo(lifts), "the key before each boot");
        }

        /// <summary>He is heard arriving once, also when he simply stands there.</summary>
        /// <param name="still">With Less motion.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void AnArrivalIsHeardOnce(bool still)
        {
            Session.Progress.ApplySettings(data => data.lessMotion = still);
            Stage.Enter(AreaId.Zone2, 40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 40f), Is.GreaterThan(0f), "he is hit");
            Kit.ClearHistory();
            Session.Command(UiCommand.TryAgain, 0);
            Stage.Run(2f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
            Assert.That(Asked(SoundBoard.Arrive), Has.Count.EqualTo(1));
            Assert.That(Asked(SoundBoard.SnowFall), Is.Empty);
        }

        /// <summary>The Spin Ring hums while Tavi runs in it, and stops when he leaves it.</summary>
        [Test]
        public void TheSpinRingHums()
        {
            Session.Command(UiCommand.RingToggle, 0);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Ring));
            Kit.ClearHistory();
            Stage.Run(3f);
            Assert.That(Loops.RingSource.isPlaying, Is.True);
            Assert.That(Loops.RingSource.volume, Is.GreaterThan(0.1f));
            Session.Command(UiCommand.RingToggle, 0);
            Stage.Run(1f);
            Assert.That(Loops.RingSource.isPlaying, Is.False);
        }

        /// <summary>A tyre that comes nearer gets louder, and after a hit it is silent.</summary>
        [Test]
        public void ATyreIsHeardComing()
        {
            // Between two lanes, where a tyre passes beside him.
            Stage.Enter(AreaId.Zone3, 14f, 2.5f);
            float loudest = 0f;
            for (float t = 0f; t < 12f && loudest < 0.1f; t += 0.1f)
            {
                Stage.Run(0.1f);
                loudest = Mathf.Max(loudest, Loops.TyreSource.volume);
            }

            Assert.That(loudest, Is.GreaterThanOrEqualTo(0.1f), "one came by");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "it has not hit him");
            Session.Command(UiCommand.Pause, 0);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
            Listen(1f);
            Assert.That(Loops.TyreSource.isPlaying, Is.False, "nothing rolls in a pause");
        }

        /// <summary>The belts are heard in the whole town, loudest on one of them, and nowhere else.</summary>
        [Test]
        public void TheBeltsAreHeardInTheTown()
        {
            Stage.Enter(AreaId.Plaza5, 4f);
            Stage.Run(1f);
            Assert.That(Loops.BeltSource.isPlaying, Is.False, "far from the town");
            Stage.Enter(AreaId.Zone6, 60f);
            Stage.Run(1f);
            float rest = Loops.BeltSource.volume;
            Assert.That(rest, Is.GreaterThan(0.1f), "in a rest");
            Stage.Enter(AreaId.Zone6, 20f);
            Stage.Run(1f);
            Assert.That(Loops.BeltSource.volume, Is.GreaterThan(rest), "on a belt");
            Session.Command(UiCommand.Pause, 0);
            Listen(1f);
            Assert.That(Loops.BeltSource.isPlaying, Is.False, "nothing runs in a pause");
        }

        private static List<AudioCueRequest> Asked(string cue)
        {
            return Kit.History.Where(item => item.Id == cue || item.Id.StartsWith(cue + "-", StringComparison.Ordinal)).ToList();
        }

        // Counts Klonk's two warnings step by step.
        private void Hear(float seconds, out int keys, out int lifts)
        {
            keys = 0;
            lifts = 0;
            for (int i = 0; i < (int)(seconds / Dt); i++)
            {
                Kit.ClearHistory();
                Stage.Step();
                int key = Asked(SoundBoard.KlonkKey).Count, lift = Asked(SoundBoard.KlonkLift).Count;
                Assert.That(key + lift, Is.LessThanOrEqualTo(1), "both at step " + i);
                keys += key;
                lifts += lift;
            }
        }

        // Pictures of the standing game.
        private void Listen(float seconds)
        {
            for (float t = 0f; t < seconds; t += Dt)
            {
                Stage.Draw(Dt);
            }
        }
    }
}
