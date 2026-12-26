using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// F2: the eye of the watcher sees what a 20:9 phone shows and nothing else, and the log of the crew never calls a place unseen
    /// that this eye sees.
    /// </summary>
    public sealed class CrewEyeTests
    {
        private const float Tall = 1.6f;

        /// <summary>A body at the edge of a 20:9 picture is seen, also where a 16:9 picture has already ended.</summary>
        /// <param name="side">-1 for the left edge, 1 for the right one.</param>
        /// <param name="ahead">Metres from the camera along the road.</param>
        [TestCase(-1, 15f)]
        [TestCase(1, 15f)]
        [TestCase(-1, 40f)]
        [TestCase(1, 40f)]
        public void SeesTheEdgesOfAWidePicture(int side, float ahead)
        {
            CrewEye eye = Eye(AreaId.Zone1, 60f, out CameraPose camera, out _);
            double pitch = camera.Pitch * Math.PI / 180.0;
            double depth = ahead * Math.Cos(pitch) + camera.At.Y * Math.Sin(pitch);
            double half = depth * Math.Tan(camera.FieldOfView * 0.5 * Math.PI / 180.0);
            double common = half * 16.0 / 9.0;
            double wide = half * CrewEye.Aspect;
            var between = new V3(camera.At.X + side * (float)((common + wide) * 0.5), 0f, camera.At.Z + ahead);
            var outside = new V3(camera.At.X + side * (float)(wide * 1.1 + 0.5), 0f, camera.At.Z + ahead);
            Assert.That(eye.Sees(camera, between, Tall), Is.True, "between 16:9 and 20:9");
            Assert.That(eye.Sees(camera, outside, Tall), Is.False, "outside 20:9");
        }

        /// <summary>It sees far beyond the 30 m in which a co-player counts as company, up to the fog of the area.</summary>
        [Test]
        public void SeesUpToTheFog()
        {
            CrewEye eye = Eye(AreaId.Zone1, 20f, out CameraPose camera, out V3 tavi);
            float reach = (float)eye.ReachOf(AreaId.Zone1);
            Assert.That(reach, Is.GreaterThan(75f));
            foreach (float ahead in new[] { 31f, 45f, 65f, reach - 10f })
            {
                Assert.That(eye.Sees(camera, new V3(tavi.X, 0f, tavi.Z + ahead), Tall), Is.True, ahead + " m ahead");
            }

            Assert.That(eye.Sees(camera, new V3(tavi.X, 0f, camera.At.Z + reach + 1f), Tall), Is.False, "in the fog");
            Assert.That(eye.Sees(camera, new V3(tavi.X, 0f, camera.At.Z - 5f), Tall), Is.False, "behind the camera");
        }

        /// <summary>Below the powder, behind a post and behind a fence nobody is seen. A head above the powder is.</summary>
        [Test]
        public void CoverHides()
        {
            CourseMap course = Rig.Course;
            CrewEye eye = Eye(AreaId.Zone1, 40f, out CameraPose camera, out V3 tavi);
            float powder = -course.Data(AreaId.Zone1).basinDepth;
            Assert.That(eye.Sees(camera, new V3(tavi.X + 11f, powder - Tall - 0.05f, tavi.Z + 12f), Tall), Is.False, "below the powder");
            Assert.That(eye.Sees(camera, new V3(tavi.X + 11f, powder - 0.4f, tavi.Z + 12f), Tall), Is.True, "a head out of the powder");

            GoData go = course.Data(AreaId.Plaza1).go;
            float post = course.Data(AreaId.Hall).gate.post;
            V3 line = course.ToWorld(AreaId.Plaza1, go.lineM, go.u);
            eye = Eye(AreaId.Plaza1, go.lineM - 12f, out camera, out _);

            // On the straight line from the camera through the middle of the post, 2 m behind it.
            float middle = line.X + (go.opening + post) * 0.5f;
            float share = (line.Z + 2f - camera.At.Z) / (line.Z - camera.At.Z);
            var behind = new V3(camera.At.X + (middle - camera.At.X) * share, 0f, line.Z + 2f);
            Assert.That(eye.Sees(camera, behind, Tall), Is.False, "behind the post");
            Assert.That(eye.Sees(camera, new V3(line.X, 0f, line.Z + 2f), Tall), Is.True, "in the opening");

            AreaData yard = course.Data(AreaId.Zone2);
            BoxData box = yard.boxes[0];
            eye = Eye(AreaId.Zone2, box.fence - 8f, out camera, out _);
            float wall = box.mouth[1] + 1.5f;
            Assert.That(eye.Sees(camera, course.ToWorld(AreaId.Zone2, box.fence - 1f, wall), 1f), Is.True, "before the fence");
            Assert.That(eye.Sees(camera, course.ToWorld(AreaId.Zone2, box.fence + 0.8f, wall), 0.8f), Is.False, "behind the fence");
        }

        /// <summary>
        /// The log is honest for every reason: whatever this eye sees at the moment of a placement has TaviSeesIt set, the opening of
        /// the hall and the return out of the powder included. Nobody else is placed in view.
        /// </summary>
        /// <param name="spawn">Where the hall opens.</param>
        /// <param name="level">Tavi's level.</param>
        [TestCase("S0", 1)]
        [TestCase("S1", 1)]
        [TestCase("S2", 1)]
        [TestCase("S1", 8)]
        [TestCase("S0", 24)]
        public void LogTellsWhatThePlayerSees(string spawn, int level)
        {
            const int runs = 12;
            int opened = 0;
            int seen = 0;
            var reasons = new HashSet<PlacementReason>();
            for (int run = 3; run < 3 + runs; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = level, Crew = 2 });
                var eye = new CrewEye(game.Course);
                game.OpenHall(spawn);
                var bot = new TaviBot(game, TaviStyle.Typical, run, 2f);
                do
                {
                    foreach (CrewPlacement placement in game.Placements)
                    {
                        bool opening = placement.Reason == PlacementReason.HallOpening;
                        bool sees = eye.Sees(game.Camera, placement.At, game.Crew.Roster[placement.Id].height);
                        string what = "run " + run + ", " + placement.Reason + " of " + placement.Id + " at " + game.Time + " s";
                        Assert.That(sees && !placement.TaviSeesIt, Is.False, "seen, but the log says that it was not: " + what);
                        Assert.That(placement.TaviSeesIt && !opening && placement.Reason != PlacementReason.PowderReturn, Is.False, "placed in view: " + what);
                        opened += opening ? 1 : 0;
                        seen += opening && sees ? 1 : 0;
                        reasons.Add(placement.Reason);
                    }

                    game.Tick(bot.Next());
                }
                while (game.Time < 80.0);
            }

            Assert.That(opened, Is.EqualTo(runs * CrewRoster.Count));
            Assert.That(seen, Is.GreaterThan(0), "the hall opens with people in the picture");
            Assert.That(reasons, Does.Contain(PlacementReason.LaterArrival));
            Assert.That(reasons, Does.Contain(PlacementReason.PowderReturn));
        }

        // The eye, and the picture of a Tavi who stands on the middle of the road.
        private static CrewEye Eye(AreaId area, float m, out CameraPose camera, out V3 tavi)
        {
            tavi = Rig.Course.ToWorld(area, m, 0f);
            var state = new RunnerState { Feet = tavi, Grounded = true, Area = area, M = m };
            var rules = new CameraRules();
            rules.Snap(state);
            camera = rules.Tick(state, default, 0f);
            return new CrewEye(Rig.Course);
        }
    }
}
