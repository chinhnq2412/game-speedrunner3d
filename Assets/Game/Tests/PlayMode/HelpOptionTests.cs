using System.Collections;
using System.Linq;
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
    /// The help options of UI_DESIGN.md section 7 in World.unity, where rules, picture, interface and sound meet: the free return of the Safety bar,
    /// the slower dangers and the pictures of the warning sounds. Their rules alone are tested without the scene.
    /// </summary>
    public sealed class HelpOptionTests : WorldFixture
    {
        // Between the hit and the stick: the knock-out up to the place where else its panel opens, then the arrival.
        private const float FreeReturnSeconds = 1.35f;
        private const float Slack = 2.5f * Dt;

        /// <summary>
        /// The first knock-out of a run leads back to the start of the zone: no panel, the camera and the interface are there again, the fee and
        /// the time stay, and Tavi runs. The second one ends the run as always.
        /// </summary>
        /// <param name="still">With Less motion, which shows no drop and no hop.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheSafetyBarBringsTaviBackOnce([Values(false, true)] bool still)
        {
            Session.Progress.ApplySettings(data =>
            {
                data.safetyBar = true;
                data.lessMotion = still;
            });
            Stage.HeldLevel = 4;
            StandInYard(40f);
            Assert.That(Session.Hud.Safety, Is.EqualTo(1), "the return is there");
            int medals = Saved.medals;
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 20f), Is.GreaterThan(0f), "Klonk hits");
            float time = Session.Rules.ZoneTime;
            float took = Stage.RunUntil(() => Session.Phase == RunPhase.Zone, 4f);
            Assert.That(took, Is.EqualTo(FreeReturnSeconds).Within(Slack), "seconds until the stick works");
            Assert.That(Session.Rules.ZoneTime, Is.EqualTo(time + took).Within(Slack), "the return costs its time");
            Assert.That(Session.Panels, Is.EqualTo(0), "no panel");
            Assert.That(Session.Hud.Safety, Is.EqualTo(2), "used");
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Zone2));
            Assert.That(Session.Tavi.M, Is.EqualTo(RunRules.FreeReturnM).Within(0.3f), "at the start of the zone");
            Assert.That(Session.Tavi.U, Is.EqualTo(0f).Within(0.2f));
            Assert.That(Session.Tavi.Grounded, Is.True);
            Assert.That(Saved.medals, Is.EqualTo(medals), "nothing paid and nothing won");
            Vector3 feet = new Vector3(Session.Tavi.Feet.X, Session.Tavi.Feet.Y, Session.Tavi.Feet.Z);
            Vector3 eye = Stage.View.View.transform.position;
            Assert.That(Vector3.Distance(eye, feet), Is.InRange(3f, 14f), "the camera has come along");
            Assert.That(eye.z, Is.LessThan(feet.z), "and stands behind him");
            yield return Settle(1f);
            CanvasGroup hud = UiProbe.Find(UiProbe.Hud).GetComponent<CanvasGroup>();
            Assert.That(hud.alpha, Is.EqualTo(1f).Within(0.01f), "the interface is back");
            Assert.That(UiProbe.Find(UiProbe.Result).gameObject.activeInHierarchy, Is.False);

            float m = Session.Tavi.M;
            Stage.Head(0f);
            Stage.Run(0.5f);
            Stage.LetGo();
            Assert.That(Session.Tavi.M, Is.GreaterThan(m + 1f), "he runs");
            Stage.Put(AreaId.Zone2, 40f, 0f, 0f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 30f), Is.GreaterThan(0f), "Klonk hits once more");
            Assert.That(Stage.RunUntil(() => Session.Panels > 0, 3f), Is.GreaterThan(0f), "the panel ends the run");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result));

            // The next run has its return again.
            Stage.Enter(AreaId.Zone1, 6f);
            Assert.That(Session.Hud.Safety, Is.EqualTo(1));
        }

        /// <summary>Without the option the first knock-out ends the run, and nothing on the screen speaks of a return.</summary>
        [Test]
        public void WithoutTheOptionThereIsNoReturn()
        {
            Stage.HeldLevel = 4;
            StandInYard(40f);
            Assert.That(Session.Hud.Safety, Is.EqualTo(0));
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 20f), Is.GreaterThan(0f), "Klonk hits");
            Assert.That(Stage.RunUntil(() => Session.Panels > 0, 3f), Is.GreaterThan(0f), "the panel");
        }

        /// <summary>
        /// Calm dangers count from the next start on: a change in the middle of the yard changes nothing, and after it Klonk and the tyres go at
        /// 80% of their speed.
        /// </summary>
        [Test]
        public void CalmDangersCountFromTheNextStart()
        {
            StandInYard(8f);
            Assert.That(PaceOf(AreaId.Zone2), Is.EqualTo(1f));
            Session.Progress.ApplySettings(data => data.calmDangers = true);
            Stage.Run(1f);
            Assert.That(PaceOf(AreaId.Zone2), Is.EqualTo(1f), "never in the middle of a zone");
            StandInYard(8f);
            Assert.That(PaceOf(AreaId.Zone2), Is.EqualTo(DangerClock.CalmPace));
            Stage.Enter(AreaId.Zone3, 2f);
            Stage.Run(0.5f);
            Assert.That(PaceOf(AreaId.Zone3), Is.EqualTo(DangerClock.CalmPace));
            Session.Progress.ApplySettings(data => data.calmDangers = false);
            StandInYard(8f);
            Assert.That(PaceOf(AreaId.Zone2), Is.EqualTo(1f), "off again");

            float PaceOf(AreaId area)
            {
                Assert.That(Session.Tavi.Area, Is.EqualTo(area));
                return DangerClock.PaceOf(Session.Danger);
            }
        }

        /// <summary>Who switches Calm dangers on in the hall and runs through the gates has it in this very run: no detour over a restart.</summary>
        [Test]
        public void CalmDangersSwitchedOnInTheHallCountInThisRun()
        {
            Stage.HeldLevel = 6;
            Session.OpenHall(RunSession.RunSpawn);
            Stage.Run(0.5f);
            Assert.That(DangerClock.PaceOf(Session.Danger), Is.EqualTo(1f), "the usual pace");
            Session.Progress.ApplySettings(data => data.calmDangers = true);
            Stage.Run(0.5f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
            Stage.Put(AreaId.Zone1, 0.5f, 0f, 0f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Zone, 1f), Is.GreaterThan(0f), "through the gate");
            foreach (AreaId area in new[] { AreaId.Zone2, AreaId.Zone3 })
            {
                Stage.Put(area, 2f, 0f, 0f);
                Stage.Run(0.5f);
                Assert.That(Session.Tavi.Area, Is.EqualTo(area));
                Assert.That(DangerClock.PaceOf(Session.Danger), Is.EqualTo(DangerClock.CalmPace), area.ToString());
            }
        }

        /// <summary>
        /// Who switches Calm dangers on in the middle of the hill has it from zone 4 on. The tyres behind him keep their pace and roll on: they
        /// would stand still for the rest of the run if they began anew without him.
        /// </summary>
        [Test]
        public void CalmDangersSwitchedOnOnTheHillLeaveItsTyresAlone()
        {
            Stage.HeldLevel = 20;
            Stage.Enter(AreaId.Zone3, 30f);
            Assert.That(Stage.RunUntil(() => Session.Danger.Tyres.Count > 0, 6f), Is.GreaterThanOrEqualTo(0f), "tyres");
            Stage.Run(0.5f);
            Session.Progress.ApplySettings(data => data.calmDangers = true);

            // Onto the plaza, behind its Go gate, and over the line of zone 4, as in a run.
            GoData go = Session.Course.Data(AreaId.Plaza3).go;
            Stage.Put(AreaId.Plaza3, 1f, 0f, 0f);
            Stage.Step();
            Stage.Put(AreaId.Plaza3, go.lineM + 0.1f, go.u, 0f);
            Stage.Step();
            Assert.That(DangerClock.PaceOf(Session.Danger), Is.EqualTo(1f), "not before he enters the zone");
            Stage.Put(AreaId.Zone4, 0.5f, 0f, 0f);
            Stage.Run(0.2f);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Zone4));
            Assert.That(DangerClock.PaceOf(Session.Danger), Is.EqualTo(DangerClock.CalmPace), "the wind is calm");
            float[] before = Session.Danger.Tyres.Select(tyre => tyre.Z).ToArray();
            Stage.Run(0.5f);
            Assert.That(before.Length, Is.GreaterThan(0));
            Assert.That(Session.Danger.Tyres.Select((tyre, i) => i < before.Length && tyre.Z != before[i]), Has.Some.True, "the tyres roll on");
        }

        /// <summary>
        /// A call in the middle of the free return: nothing can be paused while no stick works, so the run waits as soon as Tavi has control,
        /// and Klonk does not hit somebody who holds the telephone to his ear.
        /// </summary>
        [Test]
        public void ACallDuringTheReturnPausesTheRunAfterIt()
        {
            Session.Progress.ApplySettings(data => data.safetyBar = true);
            Stage.HeldLevel = 4;
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 20f), Is.GreaterThan(0f), "Klonk hits");
            Stage.Run(0.9f);
            Assert.That(Session.Rules.Returns, Is.True, "on the way back");
            Session.SendMessage("OnApplicationPause", true);
            Session.SendMessage("OnApplicationPause", false);
            Assert.That(Session.Phase, Is.Not.EqualTo(RunPhase.Paused));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Paused, 1f), Is.GreaterThan(0f), "paused with the first step he could make");
            Assert.That(Session.Tavi.M, Is.EqualTo(RunRules.FreeReturnM).Within(0.3f), "at the start of the zone");
            Session.Command(UiCommand.Resume, 0);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone));
            Stage.Run(0.5f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "it waits only once");
        }

        /// <summary>Every warning sound of the zones shows its picture in the same step, on the side it comes from.</summary>
        /// <param name="area">The zone.</param>
        /// <param name="m">Where Tavi stands.</param>
        /// <param name="kind">1 boot, 2 tyre, 3 fan, 4 press, 5 belt, 6 the road that falls away. That one is heard only by who runs on.</param>
        /// <param name="chip">Whether the setting is on.</param>
        [TestCase(AreaId.Zone2, 24f, SoundCaption.Boot, true)]
        [TestCase(AreaId.Zone3, 14f, SoundCaption.Tyre, true)]
        [TestCase(AreaId.Zone4, 36f, SoundCaption.Fan, true)]
        [TestCase(AreaId.Zone4, 36f, SoundCaption.Fan, false)]
        [TestCase(AreaId.Zone5, 28f, SoundCaption.Press, true)]
        [TestCase(AreaId.Zone5, 28f, SoundCaption.Press, false)]
        [TestCase(AreaId.Zone6, 20f, SoundCaption.Belt, true)]
        [TestCase(AreaId.Zone6, 20f, SoundCaption.Belt, false)]
        [TestCase(AreaId.Zone7, 1f, SoundCaption.Fade, true)]
        [TestCase(AreaId.Zone7, 1f, SoundCaption.Fade, false)]
        [TestCase(AreaId.Zone2, 24f, SoundCaption.Boot, false)]
        public void AWarningSoundHasItsPicture(AreaId area, float m, int kind, bool chip)
        {
            Session.Progress.ApplySettings(data => data.soundCaptions = chip);
            Stage.Enter(area, m);
            string cue = CueOf(kind);
            if (kind == SoundCaption.Fade)
            {
                Stage.HeldLevel = QuickEnough(area);
                RunPilot pilot = Stage.Pilot();
                pilot.Begin();
                Assert.That(Stage.Drive(pilot, () => Session.Sounds.Last == cue, 4f), Is.GreaterThan(0f), "the warning sounds");
            }
            else
            {
                Assert.That(Stage.RunUntil(() => Session.Sounds.Last == cue, 15f), Is.GreaterThan(0f), "the warning sounds");
            }

            Stage.Draw();
            Assert.That(Session.Hud.Caption, Is.EqualTo(chip ? kind : SoundCaption.None));
            Assert.That(Session.Hud.CaptionSide, Is.InRange(-1, 1));
            bool left = UiProbe.Find(UiProbe.Hud + "/CaptionLeft").gameObject.activeInHierarchy;
            bool right = UiProbe.Find(UiProbe.Hud + "/CaptionRight").gameObject.activeInHierarchy;
            Assert.That(left || right, Is.EqualTo(chip));
            Assert.That(left && !right, Is.EqualTo(chip && Session.Hud.CaptionSide < 0));
            Assert.That(right && !left, Is.EqualTo(chip && Session.Hud.CaptionSide > 0));
        }

        private static string CueOf(int kind)
        {
            switch (kind)
            {
                case SoundCaption.Boot: return SoundBoard.KlonkLift;
                case SoundCaption.Tyre: return SoundBoard.TyreRoll;
                case SoundCaption.Fan: return SoundBoard.FanSpin;
                case SoundCaption.Press: return SoundBoard.PressShake;
                case SoundCaption.Belt: return SoundBoard.BeltTick;
                case SoundCaption.Fade: return SoundBoard.FadeCrackle;
                default: throw new System.ArgumentOutOfRangeException(nameof(kind), kind, "a warning without a sound");
            }
        }
    }
}
