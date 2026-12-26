using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V9: the player camera in the real scene. The numbers of the rules are checked elsewhere; here the camera component has to stand
    /// where they say, and what matters has to be in its picture. The drag of a finger is part of <see cref="TouchTests"/>.
    /// </summary>
    public sealed class WorldCameraTests : WorldFixture
    {
        private const float Wide = 2400f / 1080f, Narrow = 1920f / 1080f;
        private const float SlowBack = 6.5f, SlowUp = 3.4f;
        private const float MoreBack = 2f, MoreUp = 0.6f, SpeedFrom = 6f, SpeedSpan = 18f;
        private const float PlazaBack = 2f, PlazaUp = 0.8f;
        private const float Canvas = 1080f;

        /// <summary>At 6 m/s and at 24 m/s the camera has the distance, height, aim and field of view of the design.</summary>
        /// <param name="level">Level, held.</param>
        /// <param name="field">Field of view in degrees.</param>
        /// <param name="back">Metres behind Tavi.</param>
        /// <param name="up">Metres above his feet.</param>
        /// <param name="aim">Metres ahead at which it looks.</param>
        [TestCase(0, 50f, 6.5f, 3.4f, 5.5f)]
        [TestCase(52, 60f, 8.5f, 4f, 12f)]
        public void GrowsWithTheSpeed(int level, float field, float back, float up, float aim)
        {
            Stage.HeldLevel = level;
            Stage.Enter(AreaId.Zone1, 1f);
            var pilot = new RunPilot(Session.Course);
            pilot.Begin();
            float until = level == 0 ? 24f : 174f;
            Assert.That(Stage.Drive(pilot, () => Session.Tavi.Grounded && Session.Tavi.M > until, 15f), Is.GreaterThan(0f), "he gets there");
            Assert.That(Stage.Speed, Is.EqualTo(SpeedLadder.TopSpeed(level)).Within(0.1f));
            Vector3 eye = Stage.View.View.transform.position;
            Vector3 tavi = Stage.Tavi.Position;
            Assert.That(Stage.View.View.fieldOfView, Is.EqualTo(field).Within(0.3f), "field of view");
            Assert.That(tavi.z - eye.z, Is.EqualTo(back).Within(0.1f), "metres behind");
            Assert.That(eye.y - tavi.y, Is.EqualTo(up).Within(0.1f), "metres above");
            Assert.That(Stage.View.Pose.Aim, Is.EqualTo(aim).Within(0.1f), "metres ahead");
            Assert.That(eye.x, Is.EqualTo(tavi.x).Within(0.1f), "straight behind");
        }

        /// <summary>The stick is read in the picture, not on the map, and the camera comes behind a runner who has turned.</summary>
        [Test]
        public void StickAndCameraFollowEachOther()
        {
            Stage.Look(new Vector2(90f, 0f));
            Stage.Stick(0f, 1f);
            Stage.Run(0.5f);
            Assert.That(Session.ViewYaw, Is.EqualTo(90f).Within(1f), "the finger has turned the camera to the right");
            Assert.That(Session.Tavi.Yaw, Is.EqualTo(90f).Within(3f), "up on the stick runs into the picture");
            Session.OpenHall("S0");
            Stage.Head(90f);
            Stage.Run(1.5f);
            Assert.That(Session.ViewYaw, Is.EqualTo(90f).Within(3f), "behind him within 1.5 s after a turn");
        }

        /// <summary>
        /// On the plaza the camera steps back, up and to the side within about 1.2 s, also with the quiet settings; it stays while he
        /// banks and goes back behind the Go gate.
        /// </summary>
        /// <param name="calm">Calm camera and Less motion.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ThePlazaIsShownFromFartherBack(bool calm)
        {
            Session.Progress.ApplySettings(data =>
            {
                data.calmCamera = calm;
                data.lessMotion = calm;
            });
            Stage.HeldLevel = 1;
            RunOntoThePlaza();
            Stage.Run(1.2f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Plaza));
            AssertPlaza(1f, "1.2 s behind the arch");
            BankData bank = Session.Course.Data(AreaId.Plaza1).bank;
            Stage.LetGo();
            Stage.Put(AreaId.Plaza1, bank.m, bank.u, 0f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 2f), Is.GreaterThan(0f), "he banks");
            Stage.Run(1.5f);
            AssertPlaza(1f, "while the panel is open");

            Session.Command(UiCommand.RunAgain, 0);
            RunOntoThePlaza();
            Stage.Run(1.5f);
            AssertPlaza(1f, "in the next run");
            var pilot = new RunPilot(Session.Course);
            pilot.Begin();

            // The gate stands 2 m beside the middle. From m 17 on he runs straight again, and a camera that follows late has caught up.
            Assert.That(Stage.Drive(pilot, () => Session.Tavi.Area == AreaId.Zone2 && Session.Tavi.M > 17f, 8f), Is.GreaterThan(0f), "through the Go gate");
            AssertPlaza(0f, "behind the Go gate");
        }

        /// <summary>From where the player chooses, the pad, the column with the Medal and the whole Go gate are in the picture, at both sizes.</summary>
        /// <param name="aspect">Width of the picture divided by its height.</param>
        /// <param name="place">The plaza.</param>
        [TestCase(Wide, AreaId.Plaza1)]
        [TestCase(Narrow, AreaId.Plaza1)]
        [TestCase(Wide, AreaId.Plaza2)]
        [TestCase(Narrow, AreaId.Plaza2)]
        public void TheChoiceIsInThePicture(float aspect, AreaId place)
        {
            Stage.HeldLevel = 1;
            Stage.View.View.aspect = aspect;
            RunOntoThePlaza(place);
            Assert.That(Stage.RunUntil(() => Session.Tavi.M > 3f, 2f), Is.GreaterThan(0f));
            Stage.LetGo();
            Stage.Run(1.5f);
            AreaData plaza = Session.Course.Data(place);
            float pad = 0.5f * plaza.bank.diameter;
            float post = Session.Course.Data(AreaId.Hall).gate.post;
            float gate = 0.5f * plaza.go.opening + post;
            AssertSeen(aspect, place, plaza.bank.m, plaza.bank.u + pad, 0f, "left edge of the pad");
            AssertSeen(aspect, place, plaza.bank.m - pad, plaza.bank.u, 0f, "near edge of the pad");
            AssertSeen(aspect, place, plaza.bank.m, plaza.bank.u, plaza.bank.column, "the Medal over the column");
            AssertSeen(aspect, place, plaza.go.lineM, plaza.go.u - gate, 0f, "right post of the Go gate");
            AssertSeen(aspect, place, plaza.go.lineM, plaza.go.u + gate, plaza.go.header, "left end of the header");
            AssertSeen(aspect, place, plaza.go.lineM, plaza.go.u - gate, plaza.go.header, "right end of the header");
        }

        /// <summary>
        /// At a knock-out the camera goes 1.8 m closer and 0.9 m lower within 0.4 s and then holds still. Tavi lies one third from the
        /// left, beside the panel, and the boot that hit him is in the picture.
        /// </summary>
        /// <param name="aspect">Width of the picture divided by its height.</param>
        [TestCase(Wide)]
        [TestCase(Narrow)]
        public void AKnockOutShowsItsReason(float aspect)
        {
            Stage.HeldLevel = 4;
            Stage.View.View.aspect = aspect;
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 20f), Is.GreaterThan(0f), "Klonk hits");
            CameraPose hit = Stage.View.Pose;
            Assert.That(hit.Back, Is.EqualTo(SlowBack + MoreBack).Within(0.2f), "it has stepped back for Klonk");
            Stage.Run(KnockOutTimeline.CameraDone);
            CameraPose pose = Stage.View.Pose;
            Assert.That(pose.Back, Is.EqualTo(hit.Back - 1.8f).Within(0.1f), "closer");
            Assert.That(pose.Up, Is.EqualTo(hit.Up - 0.9f).Within(0.1f), "lower");
            float turn = Stage.View.Turn;
            Stage.Run(1f);
            Assert.That(Flat(Stage.View.Pose.At, pose.At), Is.LessThan(0.05f), "then it holds still");
            Assert.That(Stage.View.Turn, Is.EqualTo(turn).Within(0.5f));
            Assert.That(Stage.View.TryProject(Session.Tavi.Feet, out float x, out float y, out _), Is.True);
            Assert.That(x / (Canvas * aspect), Is.EqualTo(1f / 3f).Within(0.1f), "Tavi lies one third from the left");
            Assert.That(y, Is.InRange(60f, Canvas - 60f), "and not at the edge");
            Assert.That(Stage.View.TryProject(Session.Danger.Boot, out x, out y, out _), Is.True, "the boot is in front of the camera");
            Assert.That(x, Is.InRange(0f, Canvas * aspect), "the boot is in the picture");
            Assert.That(y, Is.InRange(0f, Canvas), "the boot is in the picture");
        }

        /// <summary>When Tavi falls into the powder the camera sinks with him and never comes into an island; nothing hides him.</summary>
        /// <param name="m">Where he starts to run on island 1.</param>
        /// <param name="yaw">Where he runs to.</param>
        [TestCase(22f, 0f)]
        [TestCase(8f, 90f)]
        [TestCase(8f, -90f)]
        public void AFallIsSeenFromOutsideTheIsland(float m, float yaw)
        {
            Stage.HeldLevel = 1;
            Stage.View.View.aspect = Wide;
            Stage.Enter(AreaId.Zone1, m);
            float deck = Session.Tavi.Feet.Y;
            Stage.Head(yaw);
            int pictures = 0;
            int hidden = 0;
            Assert.That(Stage.RunUntil(() =>
            {
                if (Session.Tavi.Mode == RunnerMode.Fallen)
                {
                    pictures++;
                    V3 at = Session.Tavi.Feet;
                    hidden += Physics.Linecast(Stage.View.View.transform.position, new Vector3(at.X, at.Y + 1.2f, at.Z)) ? 1 : 0;
                }

                return (Session.Events & RunEvents.Fell) != 0;
            }, 5f), Is.GreaterThan(0f), "he falls into the powder");
            TestContext.WriteLine("hidden in " + hidden + " of " + pictures + " pictures on the way down");
            Assert.That(pictures, Is.GreaterThan(10));
            Assert.That(hidden, Is.LessThan(pictures / 3), "pictures in which an island hides him on the way down");
            pictures = 0;
            hidden = 0;
            float before = Stage.View.View.transform.eulerAngles.y;
            float fastest = 0f;
            float took = Stage.RunUntil(() =>
            {
                pictures++;
                Vector3 eye = Stage.View.View.transform.position;
                float looks = Stage.View.View.transform.eulerAngles.y;
                fastest = Mathf.Max(fastest, Mathf.Abs(Mathf.DeltaAngle(before, looks)) / RunSession.Dt);
                before = looks;
                bool under = eye.y < deck + 0.2f && Session.Course.TryGround(eye.x, eye.z, out _);
                Assert.That(under, Is.False, "the camera is in the island at " + eye + ", picture " + pictures);
                V3 feet = Session.Tavi.Feet;
                var head = new V3(feet.X, feet.Y + 1.2f, feet.Z);
                Assert.That(Stage.View.TryProject(head, out float x, out float y, out _), Is.True, "Tavi is before the camera, picture " + pictures);
                Assert.That(y, Is.InRange(40f, Canvas - 40f), "Tavi is in the picture, picture " + pictures);
                Assert.That(x, Is.InRange(0.2f * Canvas * Wide, 0.8f * Canvas * Wide), "Tavi is in the picture, picture " + pictures);
                hidden += Physics.Linecast(eye, new Vector3(head.X, head.Y, head.Z)) ? 1 : 0;
                return (Session.Events & RunEvents.BackOnDeck) != 0;
            }, 4f);
            TestContext.WriteLine("hidden in " + hidden + " of " + pictures + " pictures");
            Assert.That(took, Is.GreaterThan(0f), "he comes back");
            Assert.That(pictures, Is.GreaterThan(60));
            Assert.That(hidden, Is.LessThan(pictures / 3), "pictures in which an island hides him");
            float left = Mathf.Abs(Mathf.DeltaAngle(Stage.View.View.transform.eulerAngles.y, Session.ViewYaw));
            TestContext.WriteLine("fastest turn " + fastest.ToString("0") + " degrees a second, " + left.ToString("0.0") + " degrees left when the stick works again");
            Assert.That(fastest, Is.LessThan(180f), "degrees a second on the way back");
            Assert.That(left, Is.LessThan(8f), "the picture agrees with the stick");
            Stage.Run(1f);
            Assert.That(Stage.View.Pose.Up, Is.EqualTo(SlowUp).Within(0.3f), "the camera is where it was before");
        }

        /// <summary>With Less motion or Calm camera the camera stays as it was at the hit.</summary>
        /// <param name="calm">Calm camera; else Less motion.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void AQuietKnockOutMovesNothing(bool calm)
        {
            Session.Progress.ApplySettings(data =>
            {
                data.calmCamera = calm;
                data.lessMotion = !calm;
            });
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 20f), Is.GreaterThan(0f), "Klonk hits");
            Vector3 eye = Stage.View.View.transform.position;
            Stage.Run(1f);
            Assert.That((Stage.View.View.transform.position - eye).magnitude, Is.LessThan(0.05f));
            Assert.That(Stage.View.Turn, Is.EqualTo(0f));
        }

        /// <summary>After Try again the hall is shown from 2.0 m farther back and 0.6 m higher until Tavi has control; then the camera comes to him.</summary>
        [Test]
        public void TheArrivalIsShownFromFartherBack()
        {
            StandInYard(40f);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 20f), Is.GreaterThan(0f), "Klonk hits");
            Session.Command(UiCommand.TryAgain, 0);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 1f), Is.GreaterThan(0f), "control");
            Assert.That(Stage.View.Pose.Back, Is.EqualTo(SlowBack + 2f).Within(0.1f));
            Assert.That(Stage.View.Pose.Up, Is.EqualTo(SlowUp + 0.6f).Within(0.1f));
            Stage.Run(ArrivalTimeline.Shaken - ArrivalTimeline.Control + 0.1f);
            Assert.That(Stage.View.Pose.Back, Is.EqualTo(SlowBack).Within(0.1f));
            Assert.That(Stage.View.Pose.Up, Is.EqualTo(SlowUp).Within(0.1f));
        }

        /// <summary>The hills on the horizon stand around the camera in the first picture after a cut too, not where the camera was before it.</summary>
        [Test]
        public void TheHorizonComesAlongWithACut()
        {
            Transform far = GameObject.Find("Horizon").transform;
            Stage.Enter(AreaId.Zone2, 30f);
            Stage.Run(0.2f);
            Assert.That(far.position.z, Is.EqualTo(Stage.View.View.transform.position.z).Within(0.01f), "in the yard");
            Stage.Enter(AreaId.Zone1, 1f);
            Assert.That(far.position.z, Is.EqualTo(Stage.View.View.transform.position.z).Within(0.01f), "after the cut to zone 1");
        }

        private void RunOntoThePlaza(AreaId plaza = AreaId.Plaza1)
        {
            // Klonk stands with his back to who appears behind his last fence.
            Stage.Enter(plaza - 1, Session.Course.LengthOf(plaza - 1) - (plaza == AreaId.Plaza1 ? 4f : 5f));
            Stage.Head(0f);
            Assert.That(Stage.RunUntil(() => (Session.Events & RunEvents.ArchCrossed) != 0, 3f), Is.GreaterThan(0f), "through the arch");
        }

        // share: 1 on the plaza, 0 elsewhere. What the speed adds is taken off first.
        private void AssertPlaza(float share, string when)
        {
            CameraPose pose = Stage.View.Pose;
            float fast = Mathf.Clamp01((Stage.Speed - SpeedFrom) / SpeedSpan);
            Assert.That(pose.Back - SlowBack - MoreBack * fast, Is.EqualTo(share * PlazaBack).Within(0.15f), when + ": metres farther back");
            Assert.That(pose.Up - SlowUp - MoreUp * fast, Is.EqualTo(share * PlazaUp).Within(0.08f), when + ": metres higher");
            AreaData plaza = Session.Course.Data(AreaId.Plaza1);
            float middle = 0.5f * (plaza.bank.u + plaza.go.u);
            float side = Session.Tavi.Feet.X - pose.At.X;
            Assert.That(side, Is.EqualTo(share * 0.3f * (middle - Session.Tavi.U)).Within(0.12f), when + ": metres towards the middle");
        }

        private void AssertSeen(float aspect, AreaId plaza, float m, float u, float height, string what)
        {
            V3 at = Session.Course.ToWorld(plaza, m, u);
            Assert.That(WorldSight.InFrame(Stage.View.View, aspect, new Vector3(at.X, at.Y + height, at.Z), out _), Is.True, what + " is in the picture");
        }
    }
}
