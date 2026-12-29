using System;
using GameFactory.GameKit.Domain;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The numbers of the camera, before Unity uses them (the picture itself is test V9).</summary>
    public sealed class CameraTests
    {
        private const float Tick = Rig.Step;

        /// <summary>Field of view, distance, height and aim at both ends of the speed.</summary>
        /// <param name="speed">Metres per second.</param>
        /// <param name="fov">Degrees.</param>
        /// <param name="back">Metres.</param>
        /// <param name="up">Metres.</param>
        /// <param name="aim">Metres.</param>
        [TestCase(6f, 50f, 6.5f, 3.4f, 5.5f)]
        [TestCase(24f, 60f, 8.5f, 4f, 12f)]
        public void FollowsTheSpeed(float speed, float fov, float back, float up, float aim)
        {
            CameraPose pose = Settle(new CameraRules(), Running(speed), default, 5f);
            Assert.That(pose.FieldOfView, Is.EqualTo(fov).Within(0.01f));
            Assert.That(pose.Back, Is.EqualTo(back).Within(0.01f));
            Assert.That(pose.Up, Is.EqualTo(up).Within(0.01f));
            Assert.That(pose.Aim, Is.EqualTo(aim).Within(0.01f));
            Assert.That(pose.At.Z, Is.EqualTo(-back).Within(0.02f));
            Assert.That(pose.At.Y, Is.EqualTo(up).Within(0.02f));
            Assert.That(pose.LookAt.Z, Is.EqualTo(aim).Within(0.02f));
        }

        /// <summary>A drag of 600 px turns 90 degrees; 0.8 s later the camera goes back, never faster than 60 degrees a second, and is behind Tavi 2.2 s after that.</summary>
        [Test]
        public void DragAndReturn()
        {
            var camera = new CameraRules();
            RunnerState tavi = Running(8f);
            Settle(camera, tavi, default, 1f);
            for (int i = 0; i < 60; i++)
            {
                camera.Drag(10f, 0f, 1f);
            }

            Assert.That(camera.Yaw, Is.EqualTo(90f).Within(0.01f));
            Settle(camera, tavi, default, 0.75f);
            Assert.That(camera.Yaw, Is.EqualTo(90f).Within(0.01f));
            for (int i = 0; i < 135; i++)
            {
                float before = camera.Yaw;
                camera.Tick(tavi, default, Tick);
                Assert.That(before - camera.Yaw, Is.InRange(0f, 60.01f * Tick), "step " + i);
            }

            Assert.That(camera.Yaw, Is.EqualTo(0f).Within(0.5f));
        }

        /// <summary>
        /// The owner's play test of 2026-12-29: the picture swung to and fro while he ran. A player who dodges from side to side, sees the
        /// picture and answers it a fifth of a second later must not turn it, neither on the road nor in the hall.
        /// </summary>
        /// <param name="speed">Metres per second.</param>
        /// <param name="area">Where he runs.</param>
        [TestCase(8f, AreaId.Zone1)]
        [TestCase(16f, AreaId.Zone6)]
        [TestCase(24f, AreaId.Zone9)]
        [TestCase(6f, AreaId.Hall)]
        public void DodgingDoesNotSwingThePicture(float speed, AreaId area)
        {
            const float Lane = 2f, Ahead = 5f, Every = 1.2f, Acceleration = 60f;
            const int Late = 12;
            var camera = new CameraRules();
            RunnerState tavi = Running(speed);
            tavi.Area = area;
            camera.Snap(tavi);
            var thumb = new float[Late];
            float turned = 0f, most = 0f, rate = 0f, way = 0f, before = 0f;
            int swings = 0;
            for (int i = 0; i < 1200; i++)
            {
                // He aims at a place ahead in the other lane, as he sees it in the picture; the thumb does what he saw a moment ago.
                float lane = (int)(i * Tick / Every) % 2 == 0 ? Lane : -Lane;
                float sees = (float)(Math.Atan2(lane - tavi.Feet.X, Ahead) * 180.0 / Math.PI) - camera.Yaw;
                float stick = thumb[i % Late];
                thumb[i % Late] = sees;
                double goes = (camera.Yaw + stick) * Math.PI / 180.0;
                float x = speed * (float)Math.Sin(goes) - tavi.Velocity.X, z = speed * (float)Math.Cos(goes) - tavi.Velocity.Z;
                float share = Math.Min(1f, Acceleration * Tick / Math.Max(1e-4f, (float)Math.Sqrt(x * x + z * z)));
                tavi.Velocity = new V3(tavi.Velocity.X + share * x, 0f, tavi.Velocity.Z + share * z);
                tavi.Feet = new V3(tavi.Feet.X + tavi.Velocity.X * Tick, 0f, tavi.Feet.Z + tavi.Velocity.Z * Tick);
                camera.Tick(tavi, default, Tick);
                float by = camera.Yaw - before;
                before = camera.Yaw;
                turned += Math.Abs(by);
                most = Math.Max(most, Math.Abs(camera.Yaw));
                rate = Math.Max(rate, Math.Abs(by) / Tick);
                swings += by * way < 0f ? 1 : 0;
                way = by != 0f ? by : way;
            }

            TestContext.WriteLine(area + ", " + speed + " m/s, 20 s: the picture turns " + turned + " degrees in all, up to " + most + " to a side, "
                + rate + " a second at most, and changes its way " + swings + " times");
            Assert.That(turned, Is.LessThan(0.01f), "degrees in 20 seconds");
        }

        /// <summary>In a gust the camera keeps its heading, also in the middle of its way back to the road; it goes on when the air is calm.</summary>
        [Test]
        public void KeepsItsHeadingInAGust()
        {
            RunnerState leans = Running(8f);
            leans.Velocity = new V3(5f, 0f, 9f);
            var camera = new CameraRules();
            Settle(camera, Running(10f), default, 1f);
            Settle(camera, leans, new CameraCues { CarriedAside = true }, 1.2f);
            Assert.That(camera.Yaw, Is.EqualTo(0f).Within(0.01f));

            // It takes the turn it was in along into no gust.
            camera.Drag(400f, 0f, 1f);
            Settle(camera, leans, default, CameraRules.FollowDelay + 0.4f);
            float yaw = camera.Yaw;
            Assert.That(yaw, Is.InRange(5f, 55f), "on its way back");
            Settle(camera, leans, new CameraCues { CarriedAside = true }, 1.2f);
            Assert.That(camera.Yaw, Is.EqualTo(yaw).Within(0.01f));
            Settle(camera, leans, default, 2f);
            Assert.That(camera.Yaw, Is.EqualTo(0f).Within(0.01f));
        }

        /// <summary>
        /// Whichever way Tavi runs, the camera looks along the road and comes back to it from a drag of up to 100 degrees. In the hall it
        /// stays as the finger has left it.
        /// </summary>
        /// <param name="drag">Degrees that the finger turns it.</param>
        /// <param name="way">Tavi's way in degrees.</param>
        [TestCase(0f, 90f)]
        [TestCase(0f, 150f)]
        [TestCase(0f, 180f)]
        [TestCase(40f, 40f)]
        [TestCase(-95f, -95f)]
        public void LooksAlongTheRoad(float drag, float way)
        {
            foreach (AreaId area in new[] { AreaId.Zone2, AreaId.Plaza2, AreaId.Hall })
            {
                var camera = new CameraRules();
                RunnerState tavi = Heading(way, area);
                camera.Drag(drag / CameraRules.DegreesPerPixel, 0f, 1f);
                Settle(camera, tavi, default, CameraRules.FollowDelay - 0.05f);
                Assert.That(camera.Yaw, Is.EqualTo(drag).Within(0.01f), area + ": the finger was there a moment ago");
                Settle(camera, tavi, default, 2.5f);
                Assert.That(camera.Yaw, Is.EqualTo(area == AreaId.Hall ? drag : 0f).Within(0.01f), area.ToString());
            }
        }

        /// <summary>
        /// A player who has turned the camera round and runs back sees where he goes, also when he runs to a side of that way. When he goes
        /// up the road again, by the side, the camera comes back to it; straight towards it he is not followed, or he would run in circles.
        /// </summary>
        [Test]
        public void LooksBackWhenTheFingerWantsIt()
        {
            var camera = new CameraRules();
            camera.Drag(180f / CameraRules.DegreesPerPixel, 0f, 1f);
            Settle(camera, Heading(180f, AreaId.Zone2), default, 3f);
            Assert.That(Off(camera.Yaw, 180f), Is.LessThan(0.01f), "back");
            Settle(camera, Heading(150f, AreaId.Zone2), default, 3f);
            Assert.That(Off(camera.Yaw, 150f), Is.LessThan(0.01f), "back and to a side");
            Settle(camera, Heading(0f, AreaId.Zone2), default, 3f);
            Assert.That(Off(camera.Yaw, 150f), Is.LessThan(0.01f), "towards the camera");
            Settle(camera, Heading(80f, AreaId.Zone2), default, 4f);
            Assert.That(Off(camera.Yaw, 0f), Is.LessThan(0.01f), "along the road again");
        }

        /// <summary>The pitch stays between 10 and 35 degrees however far the finger goes.</summary>
        [Test]
        public void PitchHasLimits()
        {
            var camera = new CameraRules();
            camera.Drag(0f, -2000f, 1f);
            Assert.That(camera.Tick(Running(8f), default, Tick).Pitch, Is.EqualTo(35f).Within(0.01f));
            camera.Drag(0f, 5000f, 1f);
            Assert.That(camera.Tick(Running(8f), default, Tick).Pitch, Is.EqualTo(10f).Within(0.01f));
        }

        /// <summary>On a plaza: 2.0 m further back, 0.8 m higher and 30% of the way to the middle, 95% of it within 1.2 s, also with the quiet settings.</summary>
        [Test]
        public void PlazaStep()
        {
            var cues = new CameraCues { OnPlaza = true, PlazaMiddleU = 1.25f, CalmCamera = true, LessMotion = true };
            CameraPose pose = Settle(new CameraRules(), Running(6f), cues, 1.2f);
            Assert.That(pose.Back, Is.EqualTo(8.5f).Within(0.11f));
            Assert.That(pose.Up, Is.EqualTo(4.2f).Within(0.05f));
            Assert.That(pose.At.X, Is.EqualTo(-0.375f).Within(0.03f));
            Assert.That(pose.FieldOfView, Is.EqualTo(52f));
        }

        /// <summary>With a danger behind him the camera takes the same step back, but it stays behind him and does not lean to a middle.</summary>
        [Test]
        public void StepsBackForADangerFromBehind()
        {
            CameraPose pose = Settle(new CameraRules(), Running(6f), new CameraCues { FromBehind = true, PlazaMiddleU = 1.25f }, 1.2f);
            Assert.That(pose.Back, Is.EqualTo(8.5f).Within(0.11f));
            Assert.That(pose.Up, Is.EqualTo(4.2f).Within(0.05f));
            Assert.That(pose.At.X, Is.EqualTo(0f).Within(1e-3f));
        }

        /// <summary>While Klonk hops close by, a slow runner is seen from the place of a fast one, and a knock-out keeps it.</summary>
        [Test]
        public void StepsBackForKlonk()
        {
            var camera = new CameraRules();
            CameraPose pose = Settle(camera, Running(6f), new CameraCues { Overhead = true }, 1.25f);
            Assert.That(pose.Back, Is.EqualTo(8.5f).Within(0.1f), "as far back as at 24 m/s before the boot lands");
            Assert.That(pose.Up, Is.EqualTo(4f).Within(0.05f));
            Assert.That(pose.FieldOfView, Is.EqualTo(60f).Within(0.5f));
            RunnerState hit = Running(0f);
            hit.Mode = RunnerMode.KnockedOut;
            Assert.That(Settle(camera, hit, new CameraCues { KnockOut01 = 1f }, 1f).Back, Is.EqualTo(pose.Back - 1.8f).Within(0.01f), "1.8 m closer from there");
            Assert.That(Settle(camera, Running(6f), default, 2f).Back, Is.EqualTo(6.5f).Within(0.05f), "and back again");
        }

        /// <summary>Knock-out 1.8 m closer and 0.9 m lower, arrival 2.0 m back and 0.6 m higher; both off with either quiet setting.</summary>
        [Test]
        public void KnockOutAndArrivalSteps()
        {
            CameraPose hit = Settle(new CameraRules(), Running(6f), new CameraCues { KnockOut01 = 1f }, 1f);
            Assert.That(hit.Back, Is.EqualTo(4.7f).Within(0.01f));
            Assert.That(hit.Up, Is.EqualTo(2.5f).Within(0.01f));
            CameraPose arrival = Settle(new CameraRules(), Running(6f), new CameraCues { Arrival01 = 1f }, 1f);
            Assert.That(arrival.Back, Is.EqualTo(8.5f).Within(0.01f));
            Assert.That(arrival.Up, Is.EqualTo(4f).Within(0.01f));
            CameraPose calm = Settle(new CameraRules(), Running(6f), new CameraCues { KnockOut01 = 1f, Arrival01 = 1f, LessMotion = true }, 1f);
            Assert.That(calm.Back, Is.EqualTo(6.5f).Within(0.01f));
        }

        /// <summary>The camera stays on the floor while Tavi jumps, and while the arrival drops him into the hall.</summary>
        /// <param name="mode">What Tavi does up there.</param>
        /// <param name="area">Where.</param>
        [TestCase(RunnerMode.Air, AreaId.Zone1)]
        [TestCase(RunnerMode.Scripted, AreaId.Hall)]
        public void StaysDownWhileTaviIsAbove(RunnerMode mode, AreaId area)
        {
            CameraRules camera = OnTheFloor(4f, out float up);
            for (float height = 0f; height < 6f; height += 0.1f)
            {
                Assert.That(camera.Tick(At(4f + height, mode, area), default, Tick).At.Y, Is.EqualTo(4f + up).Within(0.001f));
            }
        }

        /// <summary>
        /// A fall into the powder and the throw out of it: the camera goes down with Tavi at 6 m/s at most, comes up with him at 9 m/s at
        /// most, does not follow him above the floor, and is up there again when he lands, so the landing does not pull it.
        /// </summary>
        [Test]
        public void GoesDownWithAFallAndComesUpWithTheThrow()
        {
            const float Floor = 4f;
            CameraRules camera = OnTheFloor(Floor, out float up);
            float before = Floor + up;
            float lowest = before;
            void Look(in RunnerState tavi, string when)
            {
                float ground = camera.Ground;
                float now = camera.Tick(tavi, default, Tick).At.Y;
                Assert.That(ground - camera.Ground, Is.LessThanOrEqualTo(CameraRules.SinkSpeed * Tick + 0.0001f), when + ": down");
                Assert.That(camera.Ground - ground, Is.LessThanOrEqualTo(CameraRules.RiseSpeed * Tick + 0.0001f), when + ": up");
                Assert.That(Math.Abs(now - before), Is.LessThanOrEqualTo(CameraRules.RiseSpeed * Tick + 0.0001f), when + ": in the picture");
                Assert.That(now, Is.LessThanOrEqualTo(Floor + up + 0.0001f), when + ": not above the floor");
                before = now;
                lowest = Math.Min(lowest, now);
            }

            for (float feet = Floor; feet > Floor - 5f; feet -= 20f * Tick)
            {
                Look(At(feet, RunnerMode.Fallen, AreaId.Zone1), "falls");
            }

            for (int i = 0; i < 40; i++)
            {
                Look(At(Floor - 5f, RunnerMode.Fallen, AreaId.Zone1), "lies in the powder");
            }

            Assert.That(camera.Deck, Is.EqualTo(Floor), "the floor he fell from");
            Assert.That(lowest, Is.LessThan(Floor + up - 3f), "it went down with him");
            for (float feet = Floor - 5f; feet < Floor + 2.5f; feet += 9f * Tick)
            {
                Look(At(feet, RunnerMode.Scripted, AreaId.Zone1), "is thrown up");
            }

            for (float feet = Floor + 2.5f; feet > Floor; feet -= 9f * Tick)
            {
                Look(At(feet, RunnerMode.Scripted, AreaId.Zone1), "comes down on the floor");
            }

            Assert.That(before, Is.EqualTo(Floor + up).Within(0.25f), "up again before he lands");
            RunnerState stands = At(Floor, RunnerMode.Run, AreaId.Zone1);
            stands.Grounded = true;
            Look(stands, "lands");
            Assert.That(camera.Ground, Is.EqualTo(Floor).Within(0.001f));
        }

        /// <summary>With Calm camera or Less motion the camera waits on the floor for him to come back.</summary>
        /// <param name="calm">Calm camera.</param>
        /// <param name="less">Less motion.</param>
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void QuietCameraWaitsUpstairs(bool calm, bool less)
        {
            CameraRules camera = OnTheFloor(4f, out float up);
            var cues = new CameraCues { CalmCamera = calm, LessMotion = less };
            foreach (RunnerMode mode in new[] { RunnerMode.Fallen, RunnerMode.Scripted })
            {
                for (int i = 0; i < 60; i++)
                {
                    Assert.That(camera.Tick(At(-1f, mode, AreaId.Zone1), cues, Tick).At.Y, Is.EqualTo(4f + up).Within(0.001f), mode.ToString());
                }
            }
        }

        /// <summary>Who falls off a deck above the clouds does not come back: the camera stays up there, also while the panel opens.</summary>
        [Test]
        public void StaysAboveADeckOverTheClouds()
        {
            CameraRules camera = OnTheFloor(43f, out float up);
            foreach (RunnerMode mode in new[] { RunnerMode.Fallen, RunnerMode.KnockedOut })
            {
                for (int i = 0; i < 60; i++)
                {
                    Assert.That(camera.Tick(At(43f - (0.1f * i), mode, AreaId.Zone4), default, Tick).At.Y, Is.EqualTo(43f + up).Within(0.001f), mode + " " + i);
                }
            }
        }

        /// <summary>A finger still turns the picture while the wind blows, and it stays where the finger has left it until the gust is over.</summary>
        [Test]
        public void AFingerTurnsItInAGustToo()
        {
            var camera = new CameraRules();
            var gust = new CameraCues { CarriedAside = true };
            Settle(camera, Running(10f), gust, 0.5f);
            camera.Drag(100f, 0f, 1f);
            Assert.That(camera.Yaw, Is.EqualTo(15f).Within(0.01f));
            Settle(camera, Running(10f), gust, 1.2f);
            Assert.That(camera.Yaw, Is.EqualTo(15f).Within(0.01f));
            Settle(camera, Running(10f), default, 1.5f);
            Assert.That(camera.Yaw, Is.EqualTo(0f).Within(0.01f));
        }

        /// <summary>A slope at top speed: the camera keeps up with it, 7 m/s in zone 3, and it goes down a slope as fast as Tavi does.</summary>
        /// <param name="climb">Metres per second.</param>
        [TestCase(7f)]
        [TestCase(-7f)]
        public void KeepsUpWithASlope(float climb)
        {
            CameraRules camera = OnTheFloor(0f, out _);
            RunnerState tavi = Running(24f);
            for (int i = 0; i < 180; i++)
            {
                tavi.Feet = new V3(0f, tavi.Feet.Y + climb * Tick, 0f);
                camera.Tick(tavi, default, Tick);
                Assert.That(camera.Ground, Is.EqualTo(tavi.Feet.Y).Within(0.001f));
            }
        }

        // A camera that has stood behind Tavi for a while.
        private static CameraRules OnTheFloor(float height, out float up)
        {
            var camera = new CameraRules();
            RunnerState tavi = At(height, RunnerMode.Run, AreaId.Zone1);
            tavi.Grounded = true;
            camera.Snap(tavi);
            up = Settle(camera, tavi, default, 1f).At.Y - height;
            return camera;
        }

        private static RunnerState At(float height, RunnerMode mode, AreaId area)
        {
            return new RunnerState { Feet = new V3(0f, height, 0f), Mode = mode, Area = area };
        }

        private static CameraPose Settle(CameraRules camera, in RunnerState tavi, in CameraCues cues, float seconds)
        {
            CameraPose pose = default;
            for (int i = 0; i < Math.Round(seconds * 60f); i++)
            {
                pose = camera.Tick(tavi, cues, Tick);
            }

            return pose;
        }

        private static float Off(float yaw, float from)
        {
            return Math.Abs(MotorMath.DeltaAngle(from, yaw));
        }

        private static RunnerState Heading(float degrees, AreaId area)
        {
            double way = degrees * Math.PI / 180.0;
            return new RunnerState { Velocity = new V3(8f * (float)Math.Sin(way), 0f, 8f * (float)Math.Cos(way)), Yaw = degrees, Grounded = true, Area = area };
        }

        private static RunnerState Running(float speed)
        {
            return new RunnerState { Velocity = new V3(0f, 0f, speed), Grounded = true, Area = AreaId.Zone1 };
        }
    }
}
