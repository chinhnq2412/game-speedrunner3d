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

        // Pictures of the way back on which the edge of an island may pass before him: a twentieth of a second.
        private const int HiddenAtMost = 3;

        // The same for who runs towards the camera and falls off the near end of an island: a little above the 19 that were measured.
        private const int HiddenOverTheNearEnd = 21;

        // The same for a camera that the finger has pulled up at the edge: 4 were measured, as the edge passes before him on the way back.
        private const int HiddenFromAbove = 5;

        // Width of the result panel in canvas pixels, as in CameraTuning, and how many looks go to the part of the picture beside it.
        private const float PanelWidth = 996f;
        private const int Looks = 12;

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

        /// <summary>The stick is read in the picture, not on the map. In the hall the camera stays as the finger has left it, wherever he runs.</summary>
        [Test]
        public void TheStickIsReadInThePicture()
        {
            Stage.Look(new Vector2(90f, 0f));
            Stage.Stick(0f, 1f);
            Stage.Run(0.5f);
            Assert.That(Session.ViewYaw, Is.EqualTo(90f).Within(1f), "the finger has turned the camera to the right");
            Assert.That(Session.Tavi.Yaw, Is.EqualTo(90f).Within(3f), "up on the stick runs into the picture");
            Stage.Head(0f);
            Stage.Run(1.5f);
            Assert.That(Session.ViewYaw, Is.EqualTo(90f).Within(0.01f), "it stays there");
            Session.OpenHall("S0");
            Stage.Head(90f);
            Stage.Run(1.5f);
            Assert.That(Session.ViewYaw, Is.EqualTo(0f).Within(0.01f), "a new visit looks to the gate, and his turn does not turn it");
        }

        /// <summary>
        /// The owner's play test of 2026-12-29: the picture swung to and fro while he ran. A thumb that dodges from side to side moves Tavi
        /// and never turns the picture. A finger turns it, and on the road it comes back when the finger has gone.
        /// </summary>
        /// <param name="area">Where he runs.</param>
        /// <param name="m">Where he begins.</param>
        [TestCase(AreaId.Hall, 0f)]
        [TestCase(AreaId.Zone2, 1f)]
        [TestCase(AreaId.Zone4, 1f)]
        public void DodgingDoesNotSwingThePicture(AreaId area, float m)
        {
            if (area != AreaId.Hall)
            {
                Stage.Enter(area, m);
            }

            float least = 0f, most = 0f, turned = 0f;
            for (int dodge = 0; dodge < 6; dodge++)
            {
                Stage.Stick(dodge % 2 == 0 ? 0.7f : -0.7f, 0.7f);
                for (int i = 0; i < 24; i++)
                {
                    Stage.Step();
                    least = Mathf.Min(least, Mathf.DeltaAngle(0f, Session.Tavi.Yaw));
                    most = Mathf.Max(most, Mathf.DeltaAngle(0f, Session.Tavi.Yaw));
                    turned = Mathf.Max(turned, Mathf.Abs(Mathf.DeltaAngle(0f, Stage.View.View.transform.eulerAngles.y)));
                }
            }

            TestContext.WriteLine("he turns from " + least + " to " + most + " degrees, the picture by " + turned);
            Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Run), "nothing has hit him: a knock-out turns the picture");
            Assert.That(least, Is.LessThan(-30f), "he dodges to the left");
            Assert.That(most, Is.GreaterThan(30f), "and to the right");
            Assert.That(turned, Is.LessThan(0.01f), "degrees by which the picture turns");
            Stage.LetGo();
            Stage.Look(new Vector2(40f, 0f));
            Stage.Run(0.5f);
            Assert.That(Session.ViewYaw, Is.EqualTo(40f).Within(0.01f), "the finger turns it");
            Stage.Run(2f);
            Assert.That(Session.ViewYaw, Is.EqualTo(area == AreaId.Hall ? 40f : 0f).Within(0.01f), "after the finger has gone");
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
        [TestCase(Wide, AreaId.Plaza3)]
        [TestCase(Narrow, AreaId.Plaza3)]
        [TestCase(Wide, AreaId.Plaza4)]
        [TestCase(Narrow, AreaId.Plaza4)]
        [TestCase(Wide, AreaId.Plaza5)]
        [TestCase(Narrow, AreaId.Plaza5)]
        [TestCase(Wide, AreaId.Plaza6)]
        [TestCase(Narrow, AreaId.Plaza6)]
        [TestCase(Wide, AreaId.Plaza7)]
        [TestCase(Narrow, AreaId.Plaza7)]
        [TestCase(Wide, AreaId.Plaza8)]
        [TestCase(Narrow, AreaId.Plaza8)]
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

        /// <summary>
        /// On its way round Tavi after a hit the camera lets no post or fence pass before him: in the free part of the picture nothing stands
        /// between the camera and him, but for the few pictures in which the edge of something goes by.
        /// </summary>
        /// <param name="box">Number of the box, 0 to 3 for A to D.</param>
        /// <param name="u">Where he stands across the box.</param>
        [TestCase(0, 0f)]
        [TestCase(1, -3f)]
        [TestCase(1, 0f)]
        [TestCase(1, 3f)]
        [TestCase(2, -3f)]
        [TestCase(2, 0f)]
        [TestCase(2, 3f)]
        [TestCase(3, -3f)]
        [TestCase(3, 0f)]
        [TestCase(3, 3f)]
        public void NoPostPassesBeforeAKnockOut(int box, float u)
        {
            Stage.HeldLevel = 1;
            Camera view = Stage.View.View;
            view.aspect = Narrow;
            StandInYard(Session.Course.Data(AreaId.Zone2).boxes[box].line + 8f, u);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 20f), Is.GreaterThan(0f), "Klonk hits");
            float before = view.transform.eulerAngles.y;
            float free = 1f - PanelWidth / (Canvas * Narrow);
            int walls = LayerMask.GetMask("CameraBlocker");
            int covered = 0, hidden = 0, pictures = 0;
            for (float time = 0f; time < KnockOutTimeline.Panel; time += RunSession.Dt)
            {
                Stage.Step();
                pictures++;
                V3 at = Session.Tavi.Feet;
                Vector3 eye = view.transform.position;
                var chest = new Vector3(at.X, at.Y + 1f, at.Z);
                Vector3 place = view.WorldToViewportPoint(chest);
                int posts = 0;
                for (int i = 0; i < Looks; i++)
                {
                    Vector3 there = view.ViewportToWorldPoint(new Vector3((i + 0.5f) / Looks * free, place.y, place.z));
                    posts += Physics.Linecast(eye, there, walls, QueryTriggerInteraction.Ignore) ? 1 : 0;
                }

                covered += posts > Looks / 4 ? 1 : 0;
                hidden += Physics.Linecast(eye, chest, walls, QueryTriggerInteraction.Ignore) ? 1 : 0;
            }

            float round = Mathf.DeltaAngle(before, view.transform.eulerAngles.y);
            TestContext.WriteLine("box " + box + ", u " + u + ": something before him in " + hidden + " and over a quarter of the free part in " + covered +
                " of " + pictures + " pictures, the view turned by " + round.ToString("0") + " degrees");
            Assert.That(hidden, Is.LessThanOrEqualTo(HiddenAtMost), "pictures in which something hides him");
            Assert.That(covered, Is.LessThanOrEqualTo(2 * HiddenAtMost), "pictures in which a post covers much of the free part");
        }

        /// <summary>When Tavi falls into the powder the camera sinks with him and never comes into an island; nothing hides him.</summary>
        /// <param name="level">Tavi's level: how far he flies.</param>
        /// <param name="m">Where he starts to run on an island: near its end, or in the middle to go over a side.</param>
        /// <param name="yaw">Where he runs to.</param>
        [TestCase(1, 22f, 0f)]
        [TestCase(1, 8f, 90f)]
        [TestCase(1, 8f, -90f)]
        [TestCase(1, 50f, 0f)]
        [TestCase(1, 80f, 0f)]
        [TestCase(1, 138f, 0f)]
        [TestCase(1, 75f, -90f)]
        [TestCase(12, 22f, 0f)]
        [TestCase(12, 45f, 90f)]
        [TestCase(12, 100f, -90f)]
        public void AFallIsSeenFromOutsideTheIsland(int level, float m, float yaw)
        {
            Stage.HeldLevel = level;
            Stage.View.View.aspect = Wide;
            Stage.Enter(AreaId.Zone1, m);
            Stage.Head(yaw);
            FallAndComeBack(HiddenAtMost);
            Stage.LetGo();
            Stage.Run(1f);
            Assert.That(Stage.View.Pose.Up, Is.EqualTo(SlowUp).Within(0.3f), "the camera is where it was before");
        }

        /// <summary>
        /// He runs over the one side and then at once over the other one: each fall is seen from its own side, also when the player has
        /// lifted the camera with a finger before. In the last case the edge is 1.5 m away the second time: he falls again before the camera
        /// has settled.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="m">Where he starts to run on an island.</param>
        /// <param name="yaw">Where he runs to first.</param>
        /// <param name="lifted">Degrees by which the finger lifts the camera.</param>
        [TestCase(1, 8f, 90f, 0f)]
        [TestCase(1, 8f, 90f, 10f)]
        [TestCase(12, 45f, -90f, 10f)]
        [TestCase(12, 100f, -90f, 10f)]
        [TestCase(12, 100f, 90f, 0f)]
        public void ASecondFallIsSeenFromItsOwnSide(int level, float m, float yaw, float lifted)
        {
            Stage.HeldLevel = level;
            Stage.View.View.aspect = Wide;
            Stage.Enter(AreaId.Zone1, m);
            Stage.Look(new Vector2(0f, -lifted));
            Stage.Head(yaw);
            FallAndComeBack(HiddenAtMost);
            Stage.Head(-yaw);
            FallAndComeBack(HiddenAtMost);
        }

        /// <summary>
        /// The player has turned the camera far round before he runs back over the near end of an island. The way back to the road is long
        /// then, and still the stick and the picture agree when he has control again, also after he has pulled the camera down or up. Without a
        /// turn he runs towards the camera, and the end of the island hides him for a part of the fall: that is known, and may not grow.
        /// </summary>
        /// <param name="turned">Degrees by which the finger turns the camera.</param>
        /// <param name="lowered">Degrees by which the finger pulls it down just before the edge; minus is up.</param>
        /// <param name="hidden">Pictures at most, on the way down and on the way back, in which the island hides him.</param>
        [TestCase(120f, 0f, HiddenAtMost)]
        [TestCase(-120f, 0f, HiddenAtMost)]
        [TestCase(170f, 0f, HiddenAtMost)]
        [TestCase(170f, 30f, HiddenAtMost)]
        [TestCase(170f, -30f, HiddenFromAbove)]
        [TestCase(0f, 0f, HiddenOverTheNearEnd)]
        public void TheStickAgreesAfterAFallWithTheViewTurned(float turned, float lowered, int hidden)
        {
            Stage.HeldLevel = 1;
            Stage.View.View.aspect = Wide;
            Stage.Enter(AreaId.Zone1, 44f);
            Stage.Look(new Vector2(turned, 0f));
            Stage.Head(180f);
            if (lowered != 0f)
            {
                // The island ends at metre 32. The view lifts itself again within a second, so the finger pulls it down just before that.
                Assert.That(Stage.RunUntil(() => Session.Tavi.M < 33.5f, 4f), Is.GreaterThan(0f), "he comes to the edge");
                Stage.Look(new Vector2(0f, lowered));
            }

            FallAndComeBack(hidden);
        }

        /// <summary>With Less motion or Calm camera a fall does not turn the picture.</summary>
        /// <param name="calm">Calm camera; else Less motion.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void AQuietFallTurnsNothing(bool calm)
        {
            Session.Progress.ApplySettings(data =>
            {
                data.calmCamera = calm;
                data.lessMotion = !calm;
            });
            Stage.Enter(AreaId.Zone1, 22f);
            Stage.Head(0f);
            float most = 0f;
            Assert.That(Stage.RunUntil(() =>
            {
                most = Mathf.Max(most, OffTheStick());
                return (Session.Events & RunEvents.BackOnDeck) != 0;
            }, 8f), Is.GreaterThan(0f), "he falls and comes back");
            Assert.That(most, Is.LessThan(1f), "degrees by which the picture turned");
        }

        /// <summary>
        /// Who jumps while he walks back down the hill lands lower than he took off. That is no fall, and the picture stays as it is. He
        /// walks here, because the rules of the runner count a jump that ends more than 0.5 m lower as a fall: WA_HANDOFF.md section 7.
        /// </summary>
        [Test]
        public void AJumpDownTheSlopeTurnsNothing()
        {
            Stage.HeldLevel = 1;
            Stage.Enter(AreaId.Zone3, 24f);
            Stage.Head(180f, 0.25f);
            Stage.Run(0.4f);
            float from = Session.Tavi.Feet.Y;
            Stage.Jump();
            int below = 0;
            float most = 0f;
            Assert.That(Stage.RunUntil(() =>
            {
                below += Session.Tavi.Mode == RunnerMode.Air && Session.Tavi.Feet.Y < from - 0.1f ? 1 : 0;
                most = Mathf.Max(most, OffTheStick());
                return below > 0 && Session.Tavi.Grounded;
            }, 2f), Is.GreaterThan(0f), "he lands farther down");
            Assert.That(from - Session.Tavi.Feet.Y, Is.GreaterThan(0.3f), "metres that he lands lower");
            Assert.That(most, Is.LessThan(1f), "degrees by which the picture turned");
        }

        // Degrees between the picture and the view that the stick is read against.
        private float OffTheStick()
        {
            return Mathf.Abs(Mathf.DeltaAngle(Stage.View.View.transform.eulerAngles.y, Session.ViewYaw));
        }

        // Runs on until he has fallen into the powder and stands again, and looks at every picture of it. An island may hide him in so many
        // pictures on the way down, and in so many on the way back.
        private void FallAndComeBack(int hiddenAtMost)
        {
            float deck = Session.Tavi.Feet.Y;
            int pictures = 0;
            int hidden = 0;
            Assert.That(Stage.RunUntil(() =>
            {
                if (Session.Tavi.Mode == RunnerMode.Fallen)
                {
                    pictures++;
                    hidden += IsHidden(Session.Tavi.Feet) ? 1 : 0;
                }

                return (Session.Events & RunEvents.Fell) != 0;
            }, 5f), Is.GreaterThan(0f), "he falls into the powder");
            TestContext.WriteLine("hidden in " + hidden + " of " + pictures + " pictures on the way down");
            Assert.That(pictures, Is.GreaterThan(10));
            Assert.That(hidden, Is.LessThanOrEqualTo(hiddenAtMost), "pictures in which an island hides him on the way down");
            pictures = 0;
            hidden = 0;
            int free = 0;
            string where = string.Empty;
            float before = Stage.View.View.transform.eulerAngles.y;
            float height = float.MaxValue;
            float away = 0f, fastest = 0f, moved = 0f, highest = 0f;
            float took = Stage.RunUntil(() =>
            {
                pictures++;
                Vector3 eye = Stage.View.View.transform.position;
                float looks = Stage.View.View.transform.eulerAngles.y;
                float rate = Mathf.Abs(Mathf.DeltaAngle(before, looks)) / RunSession.Dt;

                // The camera is still on its way down when he is in the powder already, and turns away until it is there. Its own height tells
                // the way: a wall behind it can push the eye forwards and up while it still goes down.
                V3 own = Stage.View.Pose.At;
                away = own.Y > height ? away : Mathf.Max(away, rate);
                fastest = own.Y > height ? Mathf.Max(fastest, rate) : fastest;
                moved = Mathf.Max(moved, Vector3.Distance(eye, new Vector3(own.X, own.Y, own.Z)));
                height = own.Y;
                before = looks;
                bool under = eye.y < deck + 0.2f && Session.Course.TryGround(eye.x, eye.z, out _);
                Assert.That(under, Is.False, "the camera is in the island at " + eye + ", picture " + pictures);
                V3 feet = Session.Tavi.Feet;
                var head = new V3(feet.X, feet.Y + 1.2f, feet.Z);
                Assert.That(Stage.View.TryProject(head, out float x, out float y, out _), Is.True, "Tavi is before the camera, picture " + pictures);
                Assert.That(y, Is.InRange(40f, Canvas - 40f), "Tavi is in the picture, picture " + pictures);
                Assert.That(x, Is.InRange(0.2f * Canvas * Wide, 0.8f * Canvas * Wide), "Tavi is in the picture, picture " + pictures);
                Assert.That(Stage.View.TryProject(new V3(feet.X, feet.Y + 1.75f, feet.Z), out _, out float hair, out _), Is.True);
                if (Vector3.Distance(eye, new Vector3(own.X, own.Y, own.Z)) < 0.1f)
                {
                    free++;
                    highest = Mathf.Max(highest, hair);
                }

                if (IsHidden(feet))
                {
                    hidden++;
                    where += " " + pictures;
                }

                return (Session.Events & RunEvents.BackOnDeck) != 0;
            }, 4f);
            TestContext.WriteLine("hidden in " + hidden + " of " + pictures + " pictures" + where);
            Assert.That(took, Is.GreaterThan(0f), "he comes back");
            Assert.That(pictures, Is.GreaterThan(60));
            Assert.That(hidden, Is.LessThanOrEqualTo(hiddenAtMost), "pictures in which an island hides him");
            float left = OffTheStick();
            TestContext.WriteLine("fastest turn " + away.ToString("0") + " degrees a second on the way out and " + fastest.ToString("0") + " on the way back, " +
                left.ToString("0.0") + " degrees left when the stick works again, moved by walls by at most " + moved.ToString("0.0") + " m, his hair at most " +
                highest.ToString("0") + " pixels high in the " + free + " pictures where no wall moves it");
            Assert.That(highest, Is.InRange(0.85f * Canvas, Canvas), "the picture cuts nothing off him, and he is seen where he is highest");
            Assert.That(away, Is.LessThan(270f), "degrees a second on the way out");
            Assert.That(fastest, Is.LessThan(180f), "degrees a second on the way back");
            Assert.That(left, Is.LessThan(8f), "the picture agrees with the stick");
        }

        // His knees, his chest and his head: he is hidden when something stands before two of them.
        private bool IsHidden(V3 feet)
        {
            int parts = 0;
            foreach (float height in new[] { 0.5f, 1.2f, 1.7f })
            {
                parts += Physics.Linecast(Stage.View.View.transform.position, new Vector3(feet.X, feet.Y + height, feet.Z)) ? 1 : 0;
            }

            return parts > 1;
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

        /// <summary>From the bridge on nothing of the horizon hangs below the road. It melts into the fog on the plaza before, and comes back on the way back.</summary>
        [Test]
        public void TheHorizonIsGoneFromTheBridgeOn()
        {
            Renderer[] far = GameObject.Find("Horizon").GetComponentsInChildren<Renderer>(true);
            Assert.That(far, Is.Not.Empty);
            foreach ((AreaId area, float m, bool seen) in new[]
            {
                (AreaId.Zone6, 100f, true), (AreaId.Plaza6, 10f, true), (AreaId.Zone7, 2f, false), (AreaId.Zone7, 180f, false), (AreaId.Zone8, 60f, false),
                (AreaId.Zone9, 40f, false), (AreaId.Zone2, 30f, true)
            })
            {
                Stage.Enter(area, m);
                Stage.Run(0.1f);
                Assert.That(System.Array.TrueForAll(far, part => part.enabled == seen), Is.True, area + " m " + m);
            }

            float end = Session.Course.ToWorld(AreaStreamer.HorizonEnds, 0f, 0f).Z;
            Assert.That(AreaStreamer.HorizonVeil(end - (2f * AreaStreamer.FadeLength), end), Is.EqualTo(0f));
            Assert.That(AreaStreamer.HorizonVeil(end - AreaStreamer.FadeLength, end), Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(AreaStreamer.HorizonVeil(end, end), Is.EqualTo(1f));
        }

        /// <summary>
        /// The colour of the fog reaches the horizon itself, all of it, and none of the town that wears the same material. The last of it goes through
        /// holes, so that nothing vanishes in one picture.
        /// </summary>
        [Test]
        public void OnlyTheHorizonMeltsIntoTheFog()
        {
            const string Veil = "_Veil", Opacity = "_Opacity", Holes = "_SR_FADES";
            Renderer[] far = GameObject.Find("Horizon").GetComponentsInChildren<Renderer>(true);
            Material town = far[0].sharedMaterial;
            float end = Session.Course.ToWorld(AreaStreamer.HorizonEnds, 0f, 0f).Z;
            foreach ((float m, bool holes) in new[] { (14f, false), (22.5f, true), (14f, false) })
            {
                Stage.Enter(AreaId.Plaza6, m);
                Stage.Run(0.1f);
                float veil = AreaStreamer.HorizonVeil(Session.Tavi.Feet.Z, end);
                Assert.That(veil, holes ? Is.InRange(0.95f, 0.999f) : Is.InRange(0.2f, 0.85f), "he is on his way through the fade at m " + m);
                foreach (Renderer part in far)
                {
                    Material worn = part.sharedMaterial;
                    Assert.That(part.enabled, Is.True, part.name);
                    Assert.That(worn.HasFloat(Veil), Is.True, part.name);
                    Assert.That(worn.GetFloat(Veil), Is.EqualTo(veil).Within(0.01f), part.name);
                    Assert.That(worn.IsKeywordEnabled(Holes), Is.EqualTo(holes), part.name + " at m " + m);
                    Assert.That(worn.GetFloat(Opacity), holes ? Is.InRange(0.01f, 0.5f) : Is.EqualTo(1f), part.name + " at m " + m);
                }
            }

            Assert.That(town.GetFloat(Veil), Is.EqualTo(0f), "the material of the town");
            Assert.That(town.IsKeywordEnabled(Holes), Is.False, "the material of the town");
        }

        private void RunOntoThePlaza(AreaId plaza = AreaId.Plaza1)
        {
            // From the end of Belt Town only the belt that helps brings him on. He stands on its inner side, as near to the middle as it goes.
            const float FromTheMiddleOfTheBelt = 1.7f;
            AreaData before = Session.Course.Data(plaza - 1);
            float u = 0f;
            if (before.belts != null)
            {
                var road = new BeltRoad(before);
                int block = before.belts.blocks.Length - 1;
                u = Mathf.MoveTowards(road.MiddleOf(block, BeltClock.PhaseOf(before.belts, 0.0, block).Helps), 0f, FromTheMiddleOfTheBelt);
            }

            // Klonk stands with his back to who appears behind his last fence.
            Stage.Enter(plaza - 1, Session.Course.LengthOf(plaza - 1) - (plaza == AreaId.Plaza1 ? 4f : 5f), u);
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
