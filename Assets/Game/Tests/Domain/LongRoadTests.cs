using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The road of nine zones as an answer to questions: where every area lies and how high, which rows have ground, and where the road of a
    /// build ends. <see cref="LongRunTests"/> lets runners try it.
    /// </summary>
    public sealed class LongRoadTests
    {
        /// <summary>
        /// Every area begins where the one before it ends, and as high as the ramps and climbs before it have risen.
        /// </summary>
        /// <param name="area">The area.</param>
        /// <param name="z">World Z of its start.</param>
        /// <param name="y">World Y of its start.</param>
        [TestCase(AreaId.Hall, 0f, 0f)]
        [TestCase(AreaId.Zone1, 31f, 0f)]
        [TestCase(AreaId.Plaza1, 211f, 0f)]
        [TestCase(AreaId.Zone2, 235f, 0f)]
        [TestCase(AreaId.Plaza2, 345f, 0f)]
        [TestCase(AreaId.Zone3, 369f, 0f)]
        [TestCase(AreaId.Plaza3, 522.533f, 43.271f)]
        [TestCase(AreaId.Zone4, 546.533f, 43.271f)]
        [TestCase(AreaId.Plaza4, 726.533f, 43.271f)]
        [TestCase(AreaId.Zone5, 750.533f, 43.271f)]
        [TestCase(AreaId.Plaza5, 950.533f, 43.271f)]
        [TestCase(AreaId.Zone6, 974.533f, 43.271f)]
        [TestCase(AreaId.Plaza6, 1198.533f, 43.271f)]
        [TestCase(AreaId.Zone7, 1222.533f, 43.271f)]
        [TestCase(AreaId.Plaza7, 1502.533f, 68.271f)]
        [TestCase(AreaId.Zone8, 1526.533f, 68.271f)]
        [TestCase(AreaId.Plaza8, 1766.533f, 68.271f)]
        [TestCase(AreaId.Zone9, 1790.533f, 68.271f)]
        [TestCase(AreaId.Crown, 2346.863f, 141.93f)]
        public void EveryAreaHasItsPlace(AreaId area, float z, float y)
        {
            CourseMap course = Rig.WholeRoad;
            V3 start = course.ToWorld(area, 0f, 0f);
            Assert.That(start.Z, Is.EqualTo(z).Within(2e-3f));
            Assert.That(start.Y, Is.EqualTo(y).Within(2e-3f));
            Assert.That(course.Data(area), Is.Not.Null);
            if (area != AreaId.Hall)
            {
                Assert.That(course.AreaAt(z + 0.01f), Is.EqualTo(area));
                Assert.That(course.AreaAt(z - 0.01f), Is.EqualTo(area - 1));
            }
        }

        /// <summary>
        /// The Crown is 24 m long and 16 m wide on level ground. Zone 9 leads into it 12 m wide; nobody gets past beside it, back over the line,
        /// out at the sides or onto the steps, which begin at m 18. The ground goes on below them.
        /// </summary>
        [Test]
        public void TheCrownIsClosedAllAround()
        {
            CourseMap road = Rig.WholeRoad;
            Assert.That(road.LengthOf(AreaId.Crown), Is.EqualTo(24f));
            Assert.That(road.TryWidth(AreaId.Crown, 12f, out float middle, out float half) && middle == 0f && half == 8f, Is.True);
            Assert.That(road.WayEndM(AreaId.Crown), Is.EqualTo(17.6f).Within(1e-4f));
            foreach (float m in new[] { 0.01f, 12f, 17.99f, 23.99f })
            {
                foreach (float u in new[] { -7.98f, 0f, 7.98f })
                {
                    CheckGround(AreaId.Crown, m, u, true);
                }
            }

            foreach ((float x, float z, float yaw) in new[] { (0f, 0f, 0f), (5f, 0f, 40f), (-5f, 0f, -40f), (5f, 3f, 90f), (-5f, 9f, -90f), (7f, 9f, 180f), (0f, 9f, 180f), (-7f, 5f, 200f), (6f, 14f, 20f) })
            {
                RunnerMotion runner = Rig.Runner(52, road.ToWorld(AreaId.Crown, z, -x), yaw, road);
                bool inside = false;
                for (int i = 0; i < 120; i++)
                {
                    runner.Tick(Rig.Push(yaw), Rig.Step);
                    inside |= runner.State.Area == AreaId.Crown && runner.State.M > 1f;
                    Assert.That(runner.State.Mode, Is.EqualTo(RunnerMode.Run));
                    Assert.That(Math.Abs(runner.State.U), Is.LessThanOrEqualTo(7.61f));
                    Assert.That(runner.State.M, Is.LessThanOrEqualTo(17.61f));
                    Assert.That(!inside || (runner.State.Area == AreaId.Crown && runner.State.M > 0.1f), Is.True, "back over the line");
                }

                Assert.That(inside, Is.True);
            }
        }

        /// <summary>
        /// Road to world and back gives the same place along the whole road, the height is that of the ground, and the road has no step:
        /// at most the 17 degrees of a ramp.
        /// </summary>
        [Test]
        public void RoadAndWorldAreInverse()
        {
            CourseMap road = Rig.WholeRoad;
            float steepest = (float)Math.Tan(17.0 * Math.PI / 180.0);
            for (AreaId area = AreaId.Zone1; area <= AreaId.Zone9; area++)
            {
                V3 before = road.ToWorld(area, 0f, 0f);
                for (float m = 0.13f; m < road.LengthOf(area) - 0.01f; m += 0.31f)
                {
                    V3 at = road.ToWorld(area, m, 1.5f);
                    road.ToRoad(area, at.X, at.Z, out float backM, out float backU);
                    string where = area + " m " + m;
                    Assert.That(backM, Is.EqualTo(m).Within(1e-3f), where);
                    Assert.That(backU, Is.EqualTo(1.5f), where);
                    Assert.That(road.AreaAt(at.Z), Is.EqualTo(area), where);
                    Assert.That(road.RoadY(at.Z), Is.EqualTo(at.Y).Within(1e-3f), where);
                    Assert.That(at.Y - before.Y, Is.InRange(-1e-4f, (at.Z - before.Z) * steepest + 1e-3f), where);
                    before = at;
                }
            }
        }

        /// <summary>
        /// The ground of zones 4 to 9 lies exactly under the rows of the files: each row 2 m deep, moved by the centre line at its own middle,
        /// without ground in a hole and beside its part. On a climb nobody is slowed, on the ramp of zone 9 everybody.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="holes">Rows with a hole.</param>
        [TestCase(4, 0)]
        [TestCase(5, 0)]
        [TestCase(6, 0)]
        [TestCase(7, 6)]
        [TestCase(8, 0)]
        [TestCase(9, 0)]
        public void TheGroundLiesOnTheRows(int zone, int holes)
        {
            AreaId area = Road.Zone(zone);
            AreaData data = Rig.WholeRoad.Data(area);
            int found = 0;
            foreach (PartData part in data.parts)
            {
                for (int i = 0; i < part.rows.Length; i++)
                {
                    float near = part.m[0] + 2f * i;
                    float middle = Between(data.bends, near + 1f);
                    float left = middle + 0.5f * part.width - (part.rows[i] == 'p' ? 2f : 0f);
                    float right = middle - 0.5f * part.width + (part.rows[i] == 'q' ? 2f : 0f);
                    found += left - right < part.width - 1f ? 1 : 0;
                    foreach (float m in new[] { near + 0.01f, near + 1f, near + 1.99f })
                    {
                        foreach (float side in new[] { -0.02f, 0.02f, 1f })
                        {
                            CheckGround(area, m, left - side, side > 0f);
                            CheckGround(area, m, right + side, side > 0f);
                        }

                        Assert.That(Rig.WholeRoad.TryWidth(area, m, out float centre, out float half), Is.True);
                        Assert.That(centre, Is.EqualTo(middle).Within(1e-4f));
                        Assert.That(half, Is.EqualTo(0.5f * part.width));
                        Assert.That(Rig.WholeRoad.IsOpen(area, m), Is.EqualTo(part.open));
                        Assert.That(Rig.WholeRoad.CentreU(area, m), Is.EqualTo(Between(data.bends, m)).Within(1e-4f));
                        Assert.That(Rig.WholeRoad.CentreU(area, m), Is.EqualTo(middle).Within(0.43f), "the line runs over the row");
                    }
                }
            }

            Assert.That(found, Is.EqualTo(holes));
        }

        /// <summary>Zone 1 answers for its islands, and every area that is straight for itself.</summary>
        [Test]
        public void TheOldAreasHaveALineToo()
        {
            CourseMap road = Rig.WholeRoad;
            Assert.That(road.CentreU(AreaId.Zone1, 70f), Is.EqualTo(1.5f));
            Assert.That(road.CentreU(AreaId.Zone1, 59f), Is.EqualTo(0f), "over a gap");
            foreach (AreaId area in new[] { AreaId.Hall, AreaId.Plaza1, AreaId.Zone2, AreaId.Zone3, AreaId.Plaza3, AreaId.Plaza8, AreaId.Crown })
            {
                Assert.That(road.CentreU(area, 12f), Is.EqualTo(0f), area.ToString());
                Assert.That(road.IsOpen(area, 12f), Is.False, area.ToString());
            }

            Assert.That(road.IsOpen(AreaId.Zone1, 12f), Is.True);
            Assert.That(road.IsOpen(AreaId.Zone1, 59f), Is.True, "over a gap");
            Assert.That(road.IsOpen(AreaId.Zone7, 281f), Is.False, "behind its end");
        }

        /// <summary>The last zone is the last one a runner can come to: files, a closed fence and a shut gate all end the road.</summary>
        /// <param name="missing">Id of a file that is not given.</param>
        /// <param name="shutFrom">First plaza with a shut Go gate.</param>
        /// <param name="closed">Id of a zone closed by a fence.</param>
        /// <param name="last">The last zone.</param>
        [TestCase("", 3, "", 3)]
        [TestCase("", 0, "", 9)]
        [TestCase("", 1, "", 1)]
        [TestCase("", 6, "", 6)]
        [TestCase("", 3, "zone2", 2)]
        [TestCase("", 0, "zone5", 5)]
        [TestCase("zone4", 0, "", 3)]
        [TestCase("zone9", 0, "", 8)]
        [TestCase("zone9", 3, "", 3)]
        public void TheRoadHasALastZone(string missing, int shutFrom, string closed, int last)
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.RemoveAll(area => area.id == missing);
            areas.Find(area => area.id == "plaza").go.shutFrom = shutFrom;
            foreach (AreaData area in areas)
            {
                area.closedAt = area.id == closed ? 56f : 0f;
            }

            var course = new CourseMap(areas);
            Assert.That(course.LastZone, Is.EqualTo(last));
            Assert.That(Rig.OpenCourse().LastZone, Is.EqualTo(3), "with the five old files");
            Assert.That(course.Data(Road.Behind(last)), Is.Not.Null);
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                bool file = course.Data(Road.Zone(zone)) != null;
                Assert.That(course.Data(Road.Behind(zone)) != null, Is.EqualTo(file), "no plaza and no Crown without the zone before it");
                Assert.That(file, Is.EqualTo((shutFrom == 0 || zone <= shutFrom) && missing != "zone" + zone), "zone " + zone);
            }
        }

        /// <summary>
        /// With the files of the game the road goes on to the Crown. In a build whose eighth Go gate is shut there is nothing behind plaza 8: no
        /// area, no ground, no wall.
        /// </summary>
        [Test]
        public void NothingLiesBehindTheShutGate()
        {
            Assert.That(Rig.Course.LastZone, Is.EqualTo(Road.ZoneCount));
            Assert.That(Rig.Course.Data(AreaId.Crown), Is.Not.Null);
            CourseMap road = Rig.ShutRoad;
            Assert.That(road.LastZone, Is.EqualTo(8));
            for (AreaId area = AreaId.Zone9; area <= AreaId.Crown; area++)
            {
                Assert.That(road.Data(area), Is.Null);
                Assert.That(road.LengthOf(area), Is.EqualTo(0f));
                Assert.That(road.TryWidth(area, 1f, out _, out _), Is.False);
                Assert.That(road.IsShut(area), Is.False);
            }

            // The plaza ends at 1790.533, and there its own side walls have their round ends.
            for (float z = 1791f; z < 2400f; z += 1.7f)
            {
                Assert.That(road.AreaAt(z), Is.EqualTo(AreaId.Plaza8));
                for (float x = -14f; x <= 14f; x += 0.7f)
                {
                    Assert.That(road.TryGround(x, z, out _), Is.False);
                    float toX = x;
                    float toZ = z;
                    float vx = 3f;
                    float vz = 5f;
                    road.PushOut(ref toX, ref toZ, ref vx, ref vz, 68f, CourseMap.RunnerRadius);
                    Assert.That(toX == x && toZ == z, Is.True, "a wall at x " + x + " z " + z);
                }
            }
        }

        /// <summary>A file whose rows do not fill its parts is an error, never a road with a gap that nobody planned.</summary>
        [Test]
        public void RowsMustFillTheirPart()
        {
            List<AreaData> areas = OpenAreas();
            PartData part = areas.Find(area => area.id == "zone8").parts[2];
            part.rows = part.rows.Substring(1);
            Assert.That(() => new CourseMap(areas), Throws.TypeOf<ArgumentException>());
        }

        /// <summary>Asking the road costs no memory, wherever on it: ground, walls, middle and width are asked for every runner in every tick.</summary>
        [Test]
        public void AskingTheRoadCostsNoMemory()
        {
            CourseMap road = Rig.WholeRoad;
            int onGround = AskEverywhere(road);
            long before = GC.GetTotalMemory(true);
            for (int round = 0; round < 20; round++)
            {
                Assert.That(AskEverywhere(road), Is.EqualTo(onGround));
            }

            Assert.That(GC.GetTotalMemory(false) - before, Is.LessThan(64 * 1024), "40 000 places");
        }

        private static int AskEverywhere(CourseMap road)
        {
            int onGround = 0;
            for (int i = 0; i < 2000; i++)
            {
                float x = i % 13 - 6f;
                float z = 31f + 1.157f * i;
                float vx = 3f;
                float vz = 5f;
                road.PushOut(ref x, ref z, ref vx, ref vz, road.RoadY(z), CourseMap.RunnerRadius);
                onGround += road.TryGround(x, z, out GroundHit hit) ? 1 : 0;
                road.ToRoad(hit.Area, x, z, out float m, out _);
                onGround += road.TryWidth(hit.Area, m, out _, out _) && road.IsOpen(hit.Area, m) && road.CentreU(hit.Area, m) > 9f ? 1 : 0;
            }

            return onGround;
        }

        private static List<AreaData> OpenAreas()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            return areas;
        }

        private static void CheckGround(AreaId area, float m, float u, bool expected)
        {
            CourseMap road = Rig.WholeRoad;
            V3 at = road.ToWorld(area, m, u);
            string where = area + " m " + m + " u " + u;
            Assert.That(road.TryGround(at.X, at.Z, out GroundHit hit), Is.EqualTo(expected), where);
            Assert.That(hit.Area, Is.EqualTo(area), where);
            if (expected)
            {
                bool ramp = area == AreaId.Zone9 && m > 8f && m < 92f;
                Assert.That(hit.Y, Is.EqualTo(at.Y).Within(1e-3f), where);
                Assert.That(hit.SpeedShare, Is.EqualTo(ramp ? 0.85f : 1f), where);
                Assert.That(hit.Rise, Is.EqualTo(ramp ? 0.3057f : 0f).Within(1e-4f), where);
            }
        }

        // The test's own reading of a line of points.
        private static float Between(ProfileData line, float m)
        {
            if (line == null || m <= line.m[0])
            {
                return line == null ? 0f : line.value[0];
            }

            for (int i = 1; i < line.m.Length; i++)
            {
                if (m <= line.m[i])
                {
                    return line.value[i - 1] + (line.value[i] - line.value[i - 1]) * (m - line.m[i - 1]) / (line.m[i] - line.m[i - 1]);
                }
            }

            return line.value[line.value.Length - 1];
        }
    }
}
