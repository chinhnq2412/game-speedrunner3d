using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The last zone as it is played in the scene: from the gate to the Crown, a bar that is lost, the last one, Klonk behind him, and the finish
    /// the first and the second time. The rules alone have their own tests; here the scene, its views and the buttons are asked.
    /// </summary>
    public sealed class FinishWorldTests : WorldFixture
    {
        // Lowest level at which the zone can be passed, and one far below it: slower than Klonk.
        // Who runs straight on at the latter is hit by the first ball with Klonk about four metres behind him (ChaseTests).
        private const int Floor = 40, Recommended = 44, TooSlow = 29;
        private const int Beacons = 5, Bars = 3, KlonkBehind = 2;
        private const float UnderAPress = 110f, PressBeacon = 96f, LongEnough = 60f;

        private static readonly UiCommand[] NoAnswers = { UiCommand.TryAgain, UiCommand.TrainMore, UiCommand.RunAgain };

        /// <summary>The automatic player runs from the gate to the line with a full battery, and every beacon behind him is lit.</summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(Floor)]
        [TestCase(Recommended)]
        public void TheAutomaticPlayerGetsToTheCrown(int level)
        {
            NeedZone9();
            Stage.HeldLevel = level;
            Stage.Enter(AreaId.Zone9, RunRules.HeadStartM);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            float took = Stage.Drive(pilot, () => Session.Rules.Finished || Session.Rules.Battery.Bars < Bars, LongEnough);
            TestContext.WriteLine("level " + level + ": " + took + " s, at " + Session.Tavi.Area + " m " + Session.Tavi.M);
            Assert.That(Session.Rules.Battery.Bars, Is.EqualTo(Bars), "no hit; the last one was by " + Session.Rules.Cause);
            Assert.That(Session.Rules.Finished, Is.True);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result));
            BeaconView lamps = ViewOf<BeaconView>(AreaId.Zone9);
            Assert.That(Enumerable.Range(0, lamps.Lines).All(lamps.IsLit), Is.True, "all beacons, those at the line too");
        }

        /// <summary>
        /// District by district the town beside the road lights up as he passes the beacons: Harbour Steps with the second one, Market Loop and
        /// Theatre Hill with the next two. Crown Terrace stays dark until the finish.
        /// </summary>
        [Test]
        public void EachBeaconLightsItsDistrict()
        {
            NeedZone9();
            Stage.HeldLevel = Recommended;
            OverdriveSigns city = Object.FindFirstObjectByType<AreaStreamer>().Overdrive;
            Stage.Enter(AreaId.Zone9, RunRules.HeadStartM);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            var last = new float[Beacons + 1];
            Stage.Drive(pilot, () =>
            {
                bool over = Session.Rules.Finished || Session.Rules.Battery.Bars < Bars;
                last[Session.Rules.Battery.Lit] = over ? last[Session.Rules.Battery.Lit] : city.Lit;
                return over;
            }, LongEnough);
            Assert.That(Session.Rules.Finished, Is.True, "caught by " + Session.Rules.Cause);
            Assert.That(last.Skip(1), Is.EqualTo(new[] { 0, 2, 3, 4, 4 }.Select(tier => (float)DistrictLight.StepOf(tier))));
        }

        /// <summary>Whoever is slower than Klonk is caught in the chase, and hops out of the snow at the last beacon.</summary>
        [Test]
        public void KlonkCatchesWhoIsTooSlow()
        {
            NeedZone9();
            Stage.HeldLevel = TooSlow;
            Stage.Enter(AreaId.Zone9, 395f);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => (Session.Events & RunEvents.KnockedOut) != 0 || Session.Rules.Finished, LongEnough), Is.GreaterThan(0f));
            Assert.That(Session.Rules.Finished, Is.False);
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Caught).Or.EqualTo(HitCause.Snowball));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Zone && !Session.Rules.Returns, 5f), Is.GreaterThan(0f), "he comes back");
            Assert.That(Session.Tavi.M, Is.EqualTo(395f).Within(0.3f));
        }

        /// <summary>A hit takes a bar and leads back to the beacon before the beat, without a panel. The interface and the lamps say the same.</summary>
        [Test]
        public void ALostBarLeadsBackToTheBeacon()
        {
            NeedZone9();
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, UnderAPress);
            LoseABar();
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Press));
            Assert.That(Session.Hud.Bars, Is.EqualTo(Bars - 1));
            Assert.That(Session.Hud.BarsFull, Is.EqualTo(Bars));
            Assert.That(Session.Hud.Beacon, Is.EqualTo(2));
            Assert.That(Session.Hud.Beacons, Is.EqualTo(Beacons));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Zone && !Session.Rules.Returns, 5f), Is.GreaterThan(0f), "he comes back");
            Assert.That(Session.Tavi.M, Is.EqualTo(PressBeacon).Within(0.3f));
            Assert.That(Session.Tavi.Grounded, Is.True);
            Assert.That(Session.Panels, Is.EqualTo(0));
            BeaconView lamps = ViewOf<BeaconView>(AreaId.Zone9);
            Assert.That(Enumerable.Range(0, lamps.Lines).Select(lamps.IsLit), Is.EqualTo(new[] { true, true, false, false, false, false }));
            float z = Session.Tavi.Feet.Z;
            Stage.Head(0f);
            Stage.Run(0.3f);
            Assert.That(Session.Tavi.Feet.Z, Is.GreaterThan(z + 0.8f), "he runs again");
        }

        /// <summary>With the last bar the run is over: the panel comes, and the hall has no battery and no light on the road.</summary>
        [Test]
        public void TheLastBarEndsTheRun()
        {
            NeedZone9();
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, UnderAPress);
            for (int bar = 1; bar < Bars; bar++)
            {
                LoseABar();
                Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Zone && !Session.Rules.Returns, 5f), Is.GreaterThan(0f), "he comes back after hit " + bar);
                Stage.Put(AreaId.Zone9, UnderAPress, 0f, 0f);
            }

            LoseABar();
            Assert.That(Session.Hud.Bars, Is.EqualTo(0));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 3f), Is.GreaterThan(0f), "the run is over");
            Stage.Run(1f);
            Assert.That(Session.Panels, Is.EqualTo(1));
            Assert.That(Session.Result.Finished, Is.False);
            Assert.That(Session.Result.Zone, Is.EqualTo(Road.ZoneCount));
            Session.Command(UiCommand.ToHall, 0);
            Stage.Run(0.5f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Hall));
            Assert.That(Session.Hud.BarsFull, Is.EqualTo(0));
            BeaconView lamps = ViewOf<BeaconView>(AreaId.Zone9);
            Assert.That(Enumerable.Range(0, lamps.Lines).Any(lamps.IsLit), Is.False);
        }

        /// <summary>Klonk is drawn where his clock has him, and the ball where it flies.</summary>
        [Test]
        public void KlonkRunsWhereHisClockHasHim()
        {
            NeedZone9();
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, 395f);
            ChaseView view = ViewOf<ChaseView>(AreaId.Zone9);
            ChaseClock clock = Session.Clocks.OfType<ChaseClock>().Single();
            float seat = view.Position.y - Session.Course.RoadY(view.Position.z);
            Assert.That(seat, Is.GreaterThan(5f), "he sits on the portal");
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            int balls = 0, marker = 0;
            float off = 0f;
            Stage.Drive(pilot, () =>
            {
                if (clock.Stage == ChaseStage.Running && clock.Steps > 5 && !Session.Rules.Finished)
                {
                    V3 place = clock.Body;
                    off = Mathf.Max(off, Flat(place, new V3(view.Position.x, 0f, view.Position.z)));
                    marker += Session.Hud.Behind == KlonkBehind ? 1 : 0;
                }

                balls += clock.Ball.Flies && view.BallShown ? 1 : 0;
                return Session.Rules.Finished;
            }, LongEnough);
            Assert.That(Session.Rules.Finished, Is.True, "caught by " + Session.Rules.Cause);
            Assert.That(off, Is.LessThan(0.6f), "metres between the picture and the rule");
            Assert.That(balls, Is.GreaterThan(60), "steps with a ball in the air");
            Assert.That(marker, Is.GreaterThan(60), "steps with the marker of who is behind");
        }

        /// <summary>
        /// A ball hits Tavi while Klonk is four metres behind him, between him and the camera. The camera does not go round for a ball, so Klonk
        /// stays as thin as he was: else he would hide who lies there.
        /// </summary>
        [Test]
        public void KlonkDoesNotHideWhomABallHits()
        {
            NeedZone9();
            Stage.HeldLevel = TooSlow;
            Stage.Enter(AreaId.Zone9, 380f);
            ChaseView view = ViewOf<ChaseView>(AreaId.Zone9);
            ChaseClock clock = Session.Clocks.OfType<ChaseClock>().Single();
            Stage.Head(0f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 10f), Is.GreaterThan(0f), "a ball hits him");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Snowball));
            Assert.That(Session.Tavi.M - clock.BodyM, Is.InRange(3f, 6f), "metres from Klonk to him");
            Stage.LetGo();
            int pictures = 0;
            Stage.RunUntil(() =>
            {
                bool lies = Session.Tavi.Mode == RunnerMode.KnockedOut;
                if (lies && view.Position.z > Stage.View.Eye.Z + 1.5f)
                {
                    pictures++;
                    Assert.That(view.Opacity, Is.LessThan(0.4f), "Klonk before the camera, picture " + pictures);
                }

                return !lies;
            }, 3f);
            Assert.That(pictures, Is.GreaterThan(5), "pictures with Klonk between the camera and him");
        }

        /// <summary>For whom Klonk has caught the camera goes round, and he becomes solid with it. With "Less motion" it stays, and so does he.</summary>
        /// <param name="still">With "Less motion".</param>
        [TestCase(false)]
        [TestCase(true)]
        public void KlonkIsSolidWhenTheCameraGoesRound(bool still)
        {
            NeedZone9();
            Session.Progress.ApplySettings(data => data.lessMotion = still);
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, 402f);
            ChaseView view = ViewOf<ChaseView>(AreaId.Zone9);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 5f), Is.GreaterThan(0f), "Klonk reaches him");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Caught));
            Assert.That(view.Opacity, Is.LessThan(0.5f), "at the hit he stands between the camera and him");
            Stage.Run(KnockOutTimeline.CameraDone + 0.1f);
            Assert.That(view.Opacity, still ? Is.LessThan(0.5f) : Is.EqualTo(1f).Within(1e-4f));
        }

        /// <summary>"Try again" empties the battery at once, but the old picture stands until its cut, and the lit town with it.</summary>
        [Test]
        public void TheTownStaysLitUntilTheCut()
        {
            NeedZone9();
            OverdriveSigns city = Object.FindFirstObjectByType<AreaStreamer>().Overdrive;
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, UnderAPress);
            for (int bar = 1; bar <= Bars; bar++)
            {
                LoseABar();
                Assert.That(Stage.RunUntil(() => bar == Bars ? Session.Phase == RunPhase.Result : Session.Phase == RunPhase.Zone && !Session.Rules.Returns, 5f), Is.GreaterThan(0f), "after hit " + bar);
                if (bar < Bars)
                {
                    Stage.Put(AreaId.Zone9, UnderAPress, 0f, 0f);
                }
            }

            Stage.Run(1f);
            float lit = DistrictLight.StepOf(2);
            Assert.That(city.Lit, Is.EqualTo(lit), "Harbour Steps");
            Session.Command(UiCommand.TryAgain, 0);
            Assert.That(Session.Rules.Battery.Lit, Is.EqualTo(0));
            int waits = 0;
            Assert.That(Stage.RunUntil(() =>
            {
                bool cut = Session.Tavi.Area == AreaId.Hall;
                waits += cut ? 0 : 1;
                Assert.That(city.Lit, cut ? Is.LessThan(lit) : Is.EqualTo(lit), "picture " + waits);
                return cut;
            }, 1f), Is.GreaterThan(0f), "the cut");
            Assert.That(waits, Is.GreaterThan(3), "pictures between the tap and the cut");
        }

        /// <summary>
        /// The finish the first time: the city, the Crown and the Medal shine, he stands before the steps and the camera at its place, somebody of
        /// the crew is there, and the panel says that it is the first time.
        /// </summary>
        /// <param name="still">With "Less motion".</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheFirstFinish(bool still)
        {
            NeedZone9();
            Session.Progress.ApplySettings(data => data.lessMotion = still);
            FinishView finish = Object.FindFirstObjectByType<FinishView>();
            AreaStreamer mood = Object.FindFirstObjectByType<AreaStreamer>();
            CrossTheLine();
            Assert.That(Session.Events & RunEvents.FirstFinish, Is.Not.EqualTo(RunEvents.None));
            Stage.Run(4f);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Crown));
            Assert.That(Session.Tavi.M, Is.EqualTo(FinishWalk.StopsAtM).Within(0.4f));
            Assert.That(Mathf.Abs(Session.Tavi.U), Is.LessThan(0.4f));
            CameraStand stand = FinishWalk.Stand(Session.Course);
            Transform eye = Stage.View.View.transform;
            Assert.That(Vector3.Distance(eye.position, stand.At), Is.LessThan(0.1f), "the camera stands at " + eye.position);
            Assert.That(finish.Lit01, Is.EqualTo(1f));
            Assert.That(finish.City01, Is.EqualTo(1f));
            Assert.That(finish.MedalShown, Is.True);
            Assert.That(finish.Effects.ShownPieces, still ? Is.InRange(1, 40) : Is.InRange(40, 300));
            Assert.That(mood.Overdrive.Lit, Is.EqualTo((float)DistrictLight.LastStep));
            FinishGuests crew = Stage.Crew.Guests;
            Assert.That(crew.Count, Is.GreaterThan(0), "somebody is there");
            int onKeys = Enumerable.Range(0, CrewRoster.Count).Count(id => crew.Leads(id) && Stage.Crew.LookOf(id).Feet.y < Session.Tavi.Feet.Y + 0.1f);
            Assert.That(onKeys, Is.EqualTo(Mathf.Min(FinishGuests.OnKeys, crew.Count)), "they have come to him on the keys");
            Assert.That(Session.Panels, Is.EqualTo(1));
            Assert.That(Session.Result.Finished, Is.True);
            Assert.That(Session.Result.FirstFinish, Is.True);
            Assert.That(Saved.zones[Road.ZoneCount - 1].cleared, Is.True);
        }

        /// <summary>In the finish the game cannot be paused, and one way only leads out of it. Behind it the finish has left no trace.</summary>
        [Test]
        public void OnlyTheWayToTheHallLeadsOut()
        {
            NeedZone9();
            FinishView finish = Object.FindFirstObjectByType<FinishView>();
            AreaStreamer mood = Object.FindFirstObjectByType<AreaStreamer>();
            float before = mood.Overdrive.Lit;
            CrossTheLine();
            Stage.Run(3f);
            Session.Command(UiCommand.Pause, 0);
            Stage.Run(0.2f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "no pause");
            foreach (UiCommand command in NoAnswers)
            {
                Session.Command(command, 0);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), command.ToString());
            }

            Session.Command(UiCommand.ToHall, 0);
            Stage.Run(0.5f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
            Assert.That(finish.Lit01, Is.EqualTo(0f));
            Assert.That(finish.MedalShown, Is.False);
            Assert.That(finish.Effects.ShownPieces, Is.EqualTo(0));
            Assert.That(mood.Overdrive.Lit, Is.EqualTo(before));
            Assert.That(Stage.Crew.Guests.Count, Is.EqualTo(0));
        }

        /// <summary>The second finish is the same picture, but the panel knows that it is not the first one.</summary>
        [Test]
        public void TheSecondFinish()
        {
            NeedZone9();
            CrossTheLine();
            Stage.Run(1f);
            Session.Command(UiCommand.ToHall, 0);
            Stage.Run(0.2f);
            CrossTheLine();
            Assert.That(Session.Events & RunEvents.Finished, Is.Not.EqualTo(RunEvents.None));
            Assert.That(Session.Events & RunEvents.FirstFinish, Is.EqualTo(RunEvents.None));
            Stage.Run(3f);
            Assert.That(Session.Result.Finished, Is.True);
            Assert.That(Session.Result.FirstFinish, Is.False);
            Assert.That(Object.FindFirstObjectByType<FinishView>().Lit01, Is.EqualTo(1f));
        }

        /// <summary>
        /// A beacon, a flying snowball, a lost bar and the finish have a picture of their own. The last two sound as the game stops: theirs shows
        /// all the same.
        /// </summary>
        [Test]
        public void ItsSoundsHaveTheirPictures()
        {
            NeedZone9();
            Session.Progress.ApplySettings(data => data.soundCaptions = true);
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, RunRules.HeadStartM);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => (Session.Events & RunEvents.BeaconLit) != 0, LongEnough), Is.GreaterThan(0f), "a beacon lights up");
            Assert.That(Session.Hud.Caption, Is.EqualTo(SessionEffects.BeaconCaption));

            Stage.HeldLevel = TooSlow;
            Stage.Enter(AreaId.Zone9, 380f);
            ChaseClock clock = Session.Clocks.OfType<ChaseClock>().Single();
            Stage.Head(0f);
            Assert.That(Stage.RunUntil(() => Session.Sounds.Last == SoundBoard.BallThrow, 10f), Is.GreaterThan(0f), "Klonk throws");
            Assert.That(Session.Hud.Caption, Is.EqualTo(SessionEffects.BallCaption));
            Stage.RunUntil(() =>
            {
                bool hit = (Session.Events & RunEvents.KnockedOut) != 0;
                Assert.That(hit || !clock.Ball.Flies || Session.Hud.Caption != SoundCaption.Boot, Is.True, "his steps do not take its place");
                return hit;
            }, 10f);
            Assert.That(Session.Events & RunEvents.BarLost, Is.Not.EqualTo(RunEvents.None), "a hit takes a bar");
            AssertPicture(SessionEffects.BarCaption);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Zone && !Session.Rules.Returns, 5f), Is.GreaterThan(0f), "he comes back");

            CrossTheLine();
            AssertPicture(SessionEffects.FinishCaption);
        }

        // The sound has its picture, on both sides: it comes from where Tavi is.
        private void AssertPicture(int kind)
        {
            Assert.That(Session.Hud.Caption, Is.EqualTo(kind));
            Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/CaptionLeft")), Is.True, "left");
            Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/CaptionRight")), Is.True, "right");
        }

        // Runs over the line from five metres before it, far ahead of Klonk.
        private void CrossTheLine()
        {
            Stage.HeldLevel = Recommended;
            Stage.Enter(AreaId.Zone9, Session.Course.LengthOf(AreaId.Zone9) - 5f);
            Stage.Head(0f);
            Assert.That(Stage.RunUntil(() => Session.Rules.Finished, 5f), Is.GreaterThan(0f), "he crosses the line");
        }

        // Stands below a press until it comes down.
        private void LoseABar()
        {
            int bars = Session.Rules.Battery.Bars;
            Stage.LetGo();
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.KnockedOut) != 0, 15f), Is.GreaterThan(0f), "a press hits him");
            Assert.That(Session.Rules.Battery.Bars, Is.EqualTo(bars - 1));
        }
    }
}
