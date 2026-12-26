using System.Collections;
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
    /// V7: a fall, a knock-out and the arrival after it, as the player sees them: when the snow gives Tavi back, when the interface
    /// goes and the panel comes, when its buttons work and when the stick does.
    /// </summary>
    public sealed class SetbackTests : WorldFixture
    {
        private const float Slack = 1.5f * Dt;
        private const float Wide = 2400f / 1080f;
        private const int Wince = 4;

        /// <summary>A fall costs 1.5 s and nothing else: no panel, and Tavi stands on the return key of his island.</summary>
        /// <param name="m">Where he starts to run on island 1.</param>
        /// <param name="yaw">Where he runs to.</param>
        /// <param name="returnM">m of the key on which he comes back.</param>
        [TestCase(22f, 0f, 24f)]
        [TestCase(8f, 90f, 4f)]
        public void AFallCostsOneAndAHalfSeconds(float m, float yaw, float returnM)
        {
            Stage.HeldLevel = 1;
            Stage.Enter(AreaId.Zone1, m);
            Stage.Head(yaw);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.Fell) != 0, 5f), Is.GreaterThan(0f), "he falls into the powder");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.PowderReturn));
            float took = Stage.RunUntil(() => (Session.Events & RunEvents.BackOnDeck) != 0, 4f);
            Assert.That(took, Is.EqualTo(1.5f).Within(Slack), "seconds until the stick works");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "the run goes on");
            Assert.That(Session.Panels, Is.EqualTo(0), "no panel");
            Assert.That(Session.Tavi.M, Is.EqualTo(returnM).Within(0.2f), "on the return key");
            Assert.That(Session.Tavi.U, Is.EqualTo(0f).Within(0.2f), "on the return key");
            Assert.That(Session.Tavi.Grounded, Is.True);
            float z = Session.Tavi.Feet.Z;
            Stage.Head(0f);
            Stage.Run(0.3f);
            Assert.That(Session.Tavi.Feet.Z, Is.GreaterThan(z + 0.8f), "he runs again");
        }

        /// <summary>In the first runs a co-player falls where Tavi can see it, and is back on the island after the same time.</summary>
        [Test]
        public void ACoPlayerFallsInView()
        {
            Stage.HeldLevel = 1;
            var since = new float[CrewRoster.Count];
            var seen = new bool[CrewRoster.Count];
            int back = 0;
            var pilot = new RunPilot(Session.Course);
            pilot.Begin();
            Stage.Drive(pilot, () =>
            {
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    CrewView mate = Session.Crew.Crew[id];
                    bool climbs = mate.State.Area == AreaId.Zone1 && mate.State.Mode == RunnerMode.Scripted;
                    if (climbs)
                    {
                        since[id] += Dt;
                        seen[id] |= WorldSight.IsSeen(Stage.View.View, Wide, mate);
                        continue;
                    }

                    if (since[id] > 0f && seen[id] && mate.State.Mode == RunnerMode.Run)
                    {
                        back++;
                        Assert.That(since[id], Is.EqualTo(1.5f).Within(2f * Dt), "seconds in the powder and out of it");
                        Assert.That(IsReturnRow(mate.State.M), Is.True, "it stands in the row of the return key, m " + mate.State.M);
                    }

                    since[id] = 0f;
                    seen[id] = false;
                }

                return back > 0;
            }, 60f);
            Assert.That(back, Is.GreaterThan(0), "somebody fell in view and came back");
        }

        /// <summary>
        /// The knock-out by the clock: 80 ms still, thrown until 600 ms, the interface gone after 200 ms but for one bubble, 60% of the
        /// colours after 400 ms, one panel at 600 ms whose buttons work 400 ms later; then Try again: the cut after 120 ms and the stick
        /// after 750 ms, all within 850 ms of the tap.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator KnockOutAndArrivalKeepTheirTimes()
        {
            Stage.HeldLevel = 4;
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 20f), Is.GreaterThan(0f), "Klonk hits");
            AreaStreamer mood = Object.FindFirstObjectByType<AreaStreamer>();
            CanvasGroup hud = UiProbe.Find(UiProbe.Hud).GetComponent<CanvasGroup>();
            GameObject panel = UiProbe.Find(UiProbe.Result).gameObject;
            V3 hit = Session.Tavi.Feet;
            V3 rest = hit;
            float hitOnScreen = Stage.InterfaceSeconds;
            float opened = -1f;
            float live = -1f;
            int most = 0;
            for (int i = 0; i < 1200 && Session.Phase != RunPhase.Arrival; i++)
            {
                yield return null;
                Stage.Step();
                float time = Session.Rules.KnockOut.Elapsed;
                float onScreen = Stage.InterfaceSeconds - hitOnScreen;
                if (time <= KnockOutTimeline.Hold)
                {
                    Assert.That(Flat(Session.Tavi.Feet, hit), Is.LessThan(0.02f), "still for 80 ms, at " + time);
                }

                if (time < KnockOutTimeline.Panel - Slack)
                {
                    Assert.That(panel.activeInHierarchy, Is.False, "no panel yet at " + time);
                    rest = Session.Tavi.Feet;
                }
                else if (time > KnockOutTimeline.Panel + Slack)
                {
                    Assert.That(panel.activeInHierarchy, Is.True, "the panel at " + time);
                    Assert.That(Flat(Session.Tavi.Feet, rest), Is.LessThan(0.35f), "he lies still after 600 ms");
                }

                if (time > KnockOutTimeline.CameraDone + Slack)
                {
                    Assert.That(mood.Softness, Is.EqualTo(1f - KnockOutTimeline.SoftColours).Within(0.02f), "share of the colours that is gone, at " + time);
                }

                if (onScreen > KnockOutTimeline.HudGone + 3f * Time.captureDeltaTime)
                {
                    Assert.That(hud.alpha, Is.EqualTo(0f), "the interface is gone after 200 ms");
                    Assert.That(UiProbe.IsShown(UiProbe.Find("Screen/Feedback/Steps")), Is.False, "the numbers of the last steps are gone as well");
                    Assert.That(UiProbe.Labels("Plate") + UiProbe.Labels("Chip"), Is.EqualTo(0), "no label stays");
                    int bubbles = UiProbe.Labels("Emote");
                    Assert.That(bubbles, Is.LessThanOrEqualTo(1), "one bubble at most");
                    most = Mathf.Max(most, bubbles);
                }

                if (panel.activeInHierarchy)
                {
                    // Somebody who hammers on the button cannot answer before the panel can be read.
                    opened = opened < 0f ? Stage.InterfaceSeconds : opened;
                    UiProbe.Click(UiProbe.Result + "/Body/TryAgain");
                    live = Stage.InterfaceSeconds - opened;
                }
            }

            Assert.That(Flat(rest, hit), Is.GreaterThan(1f), "he was thrown");
            Assert.That(Session.Panels, Is.EqualTo(1), "one panel only");
            Assert.That(live, Is.InRange(0.38f, 0.46f), "seconds from the panel to a live button");
            Assert.That(most == 1 || !AnyWinceInView(), Is.True, "the co-player who winces shows its bubble");
            IEnumerator arrival = ArrivalTakes(ArrivalTimeline.Control);
            while (arrival.MoveNext())
            {
                yield return arrival.Current;
            }
        }

        /// <summary>
        /// V9: after a knock-out Klonk ends the movement he is in and then stands. While the player reads the panel nothing lands, no ring
        /// is on the floor, and he does not walk. After the choice he hunts again.
        /// </summary>
        [Test]
        public void KlonkStandsWhileThePanelIsOpen()
        {
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 20f), Is.GreaterThan(0f), "Klonk hits");
            Stage.Run(3f);
            KlonkStage rest = Session.Klonk.Stage;
            V3 body = Session.Klonk.Body;
            Transform view = Stage.View.View.transform;
            Vector3 eye = view.position;
            for (int i = 0; i < 600; i++)
            {
                Stage.Step();
                Assert.That(Vector3.Distance(view.position, eye), Is.LessThan(0.001f), "nothing shakes the picture under the panel");
                Assert.That(Session.Klonk.LandedNow, Is.False, "no landing under the panel");
                Assert.That(Session.Danger.Marks.Count, Is.EqualTo(0), "no ring under the panel");
                Assert.That(Stage.Klonk.RingShown, Is.False, "no ring in the picture");
                Assert.That(Session.Klonk.Stage, Is.EqualTo(rest), "he begins nothing new");
                Assert.That(Flat(Session.Klonk.Body, body), Is.LessThan(0.01f), "he does not walk");
            }

            Session.Command(UiCommand.TryAgain, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 2f), Is.GreaterThan(0f), "back in the hall");
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Klonk.LandedNow, 20f), Is.GreaterThan(0f), "he hunts again in the next run");
        }

        /// <summary>
        /// V7 in the pixels: 450 ms after the hit everything our shaders draw has 60% of its colour. The same picture is taken twice, as
        /// it is and with the colours given back; the sky is the kit's and takes its softer colours another way, so it is left out.
        /// </summary>
        [Test]
        public void TheColoursOfThePictureGrowSofter()
        {
            const int width = 1200, height = 540;
            NeedPictures();
            Stage.HeldLevel = 4;
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 20f), Is.GreaterThan(0f), "Klonk hits");
            Stage.Run(0.45f);
            int soften = Shader.PropertyToID("_SRSoften");
            float value = Shader.GetGlobalFloat(soften);
            Assert.That(value, Is.EqualTo(1f - KnockOutTimeline.SoftColours).Within(0.02f));
            using (var camera = new StillCapture(Stage.View.View))
            {
                camera.Shoot(width, height, false);
                Still soft = camera.Shoot(width, height, false);
                Shader.SetGlobalFloat(soften, 0f);
                Still full = camera.Shoot(width, height, false);
                Shader.SetGlobalFloat(soften, value);
                float share = ColourOf(soft, full) / ColourOf(full, full);
                TestContext.WriteLine("share of the colour that is left: " + share);
                Assert.That(share, Is.EqualTo(KnockOutTimeline.SoftColours).Within(0.05f));
            }
        }

        // Distance of the colours from their own grey in linear light, over the pixels of the lower half that have a colour to lose.
        private static float ColourOf(Still picture, Still full)
        {
            float sum = 0f;
            for (int i = 0; i < picture.Pixels.Length / 2; i++)
            {
                sum += ColourOf(full.Pixels[i]) > 0.02f ? ColourOf(picture.Pixels[i]) : 0f;
            }

            return sum;
        }

        private static float ColourOf(Color32 pixel)
        {
            Color linear = ((Color)pixel).linear;
            float grey = 0.2126f * linear.r + 0.7152f * linear.g + 0.0722f * linear.b;
            return Mathf.Abs(linear.r - grey) + Mathf.Abs(linear.g - grey) + Mathf.Abs(linear.b - grey);
        }

        /// <summary>With a quiet setting the way back is a plain cut: Tavi can run after 120 ms.</summary>
        /// <param name="calm">Calm camera; else Less motion.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator AQuietArrivalIsACut([Values(false, true)] bool calm)
        {
            Session.Progress.ApplySettings(data =>
            {
                data.calmCamera = calm;
                data.lessMotion = !calm;
            });
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 20f), Is.GreaterThan(0f), "Klonk hits");
            yield return null;
            Session.Command(UiCommand.TrainMore, 0);
            IEnumerator arrival = ArrivalTakes(ArrivalTimeline.Cut);
            while (arrival.MoveNext())
            {
                yield return arrival.Current;
            }
        }

        // Counts from the tap. The stick is pushed all the time: it must not move Tavi before he has control.
        private IEnumerator ArrivalTakes(float seconds)
        {
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Arrival));
            Stage.Head(0f);
            float cut = -1f;
            float control = -1f;
            float drop = -1f;
            float hop = -1f;
            CanvasGroup hud = UiProbe.Find(UiProbe.Hud).GetComponent<CanvasGroup>();
            for (int i = 1; i <= 60 && control < 0f; i++)
            {
                Stage.Step();
                float time = i * Dt;
                TimelineEvents now = Session.Timeline;
                cut = (now & TimelineEvents.Cut) != 0 ? time : cut;
                drop = (now & TimelineEvents.Poof) != 0 ? time : drop;
                hop = (now & TimelineEvents.Burst) != 0 ? time : hop;
                control = Session.Phase == RunPhase.Hall ? time : control;
                if (cut >= 0f)
                {
                    Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Hall), "the picture is the hall after the cut");
                }

                if (seconds > ArrivalTimeline.Cut && time < ArrivalTimeline.Hop - Slack)
                {
                    Assert.That(hud.alpha, Is.EqualTo(0f), "no interface over the drift, at " + time);
                }

                yield return null;
            }

            Assert.That(cut, Is.EqualTo(ArrivalTimeline.Cut).Within(Slack), "the cut");
            Assert.That(control, Is.EqualTo(seconds).Within(Slack), "control");
            Assert.That(control, Is.LessThanOrEqualTo(0.85f), "within 850 ms of the tap");
            if (seconds > ArrivalTimeline.Cut)
            {
                Assert.That(drop, Is.EqualTo(ArrivalTimeline.Dropped).Within(Slack), "he drops into the drift");
                Assert.That(hop, Is.EqualTo(ArrivalTimeline.Hop).Within(Slack), "he hops out of it");
                Assert.That(hud.alpha, Is.GreaterThan(0.85f), "the interface is back with the control");
            }

            Assert.That(Session.Panels, Is.EqualTo(1));
            V3 at = Session.Tavi.Feet;
            Stage.Run(0.3f);
            Assert.That(Flat(Session.Tavi.Feet, at), Is.GreaterThan(0.8f), "the stick works");
        }

        private bool IsReturnRow(float m)
        {
            foreach (IslandData island in Session.Course.Data(AreaId.Zone1).islands)
            {
                if (Mathf.Abs(island.returnKey[0] - m) < 0.6f || Mathf.Abs(island.earlyReturn[0] - m) < 0.6f)
                {
                    return true;
                }
            }

            return false;
        }

        private bool AnyWinceInView()
        {
            foreach (CrewView mate in Stage.Crew.Shown)
            {
                if (mate.Emote == Wince && WorldSight.IsSeen(Stage.View.View, Stage.View.View.aspect, mate))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
