using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The course as an answer to questions: ground, areas, the way back for the crew, posts; and the plain reader of the data files.</summary>
    public sealed class CourseTests
    {
        /// <summary>The reader finds every area file and its key file, with the numbers of the plan.</summary>
        [Test]
        public void ReaderFindsEveryFile()
        {
            Assert.That(AreaReader.AllAreas().Count, Is.EqualTo(AreaReader.Ids.Count));
            foreach (string id in AreaReader.Ids)
            {
                AreaData area = AreaReader.Area(id);
                Assert.That(area.id, Is.EqualTo(id));
                Assert.That(AreaReader.Keys(id), Is.Not.Null);
            }

            AreaData zone = AreaReader.Area("zone1");
            Assert.That(zone.islands.Length, Is.EqualTo(6));
            Assert.That(zone.islands[3].m, Is.EqualTo(new[] { 90.7f, 116.7f }));
            Assert.That(AreaReader.ReadFile<CrewData>("Crew/crew.json").crew.Length, Is.EqualTo(CrewRoster.Count));
        }

        /// <summary>A broken file is an error with a place in it, never a half-filled object.</summary>
        /// <param name="json">The text.</param>
        [TestCase("{\"id\": \"x\"")]
        [TestCase("{\"id\": }")]
        [TestCase("{\"length\": \"long\"}")]
        [TestCase("{} {}")]
        public void ReaderRefusesBrokenText(string json)
        {
            Assert.That(() => AreaReader.Parse<AreaData>(json), Throws.InstanceOf<Exception>());
        }

        /// <summary>Road to world and back gives the same place in every area, on the ramp as well.</summary>
        [Test]
        public void RoadAndWorldAgree()
        {
            foreach (AreaId area in new[] { AreaId.Zone1, AreaId.Plaza1, AreaId.Zone2, AreaId.Plaza2, AreaId.Zone3 })
            {
                for (float m = 0.5f; m < 200f && m < Rig.Course.Data(area).length; m += 7.3f)
                {
                    V3 at = Rig.Course.ToWorld(area, m, 1.5f);
                    Rig.Course.ToRoad(area, at.X, at.Z, out float backM, out float backU);
                    Assert.That(backM, Is.EqualTo(m).Within(2e-3f), area.ToString());
                    Assert.That(backU, Is.EqualTo(1.5f).Within(1e-4f), area.ToString());
                    Assert.That(Rig.Course.AreaAt(at.Z), Is.EqualTo(area), area + " " + m);
                }
            }
        }

        /// <summary>There is ground on an island and none in a gap or beside it.</summary>
        [Test]
        public void GroundEndsAtTheEdges()
        {
            AreaData zone = Rig.Course.Data(AreaId.Zone1);
            for (int i = 0; i < zone.islands.Length; i++)
            {
                IslandData island = zone.islands[i];
                foreach (float side in new[] { -1f, 1f })
                {
                    Assert.That(Ground(island.m[1] - 0.1f, island.u + side * (island.width * 0.5f - 0.1f)), Is.EqualTo(i));
                    Assert.That(Ground(island.m[1] - 0.1f, island.u + side * (island.width * 0.5f + 0.1f)), Is.EqualTo(-1));
                }

                if (i + 1 < zone.islands.Length)
                {
                    Assert.That(Ground((island.m[1] + zone.islands[i + 1].m[0]) * 0.5f, island.u), Is.EqualTo(-1));
                }
            }
        }

        /// <summary>
        /// The way back of a co-player keeps Tavi's strip free wherever the island has room for both, and it takes the side on which
        /// the co-player fell when that side is free.
        /// </summary>
        [Test]
        public void CrewComesBackBesideTavi()
        {
            AreaData zone = Rig.Course.Data(AreaId.Zone1);
            for (int i = 0; i < zone.islands.Length; i++)
            {
                IslandData island = zone.islands[i];
                for (float tavi = -island.width * 0.5f + 1f; tavi <= island.width * 0.5f - 1f; tavi += 0.25f)
                {
                    foreach (int side in new[] { -1, 1 })
                    {
                        float fell = island.u + tavi + side * 0.5f;
                        bool clear = Rig.Course.TryClearReturn(i, island.m[1], fell, island.u + tavi, out V3 at);
                        Rig.Course.ToRoad(AreaId.Zone1, at.X, at.Z, out float m, out float u);
                        Assert.That(m, Is.EqualTo(island.returnKey[0]).Within(1e-3f));
                        Assert.That(Ground(m, u), Is.EqualTo(i));
                        Assert.That(Math.Abs(u - island.returnKey[1]), Is.GreaterThanOrEqualTo(2f - 1e-3f), "never on the return key");
                        if (clear)
                        {
                            float strip = island.width < 7f ? CrewSight.NarrowStripHalf : CrewSight.StripHalf;
                            Assert.That(Math.Abs(u - island.u - tavi), Is.GreaterThan(strip));
                        }
                    }
                }

                foreach (int side in new[] { -1, 1 })
                {
                    // Its own side has room when the outermost key there is beside the return key.
                    bool room = side * (island.u - island.returnKey[1]) + island.width * 0.5f - 1f >= 2f;
                    Assert.That(Rig.Course.TryClearReturn(i, island.m[1], island.u + side, island.u, out V3 back), Is.True);
                    Assert.That(side * (-back.X - island.u) > 0f, Is.EqualTo(room), "its own side first, island " + (i + 1));
                }
            }
        }

        /// <summary>
        /// The arch of the yard is cleared: whoever runs at it inside the width of the plaza comes to plaza 2, and beside it the wall
        /// holds. Every gate of the game is open.
        /// </summary>
        /// <param name="u">Where the runner comes in.</param>
        /// <param name="open">Whether there is a way.</param>
        [TestCase(-7.5f, true)]
        [TestCase(-4f, true)]
        [TestCase(0f, true)]
        [TestCase(7.5f, true)]
        [TestCase(9f, false)]
        [TestCase(-11f, false)]
        public void TheArchOfTheYardIsCleared(float u, bool open)
        {
            foreach (int level in new[] { 0, 4, 20, 52 })
            {
                RunnerMotion runner = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Zone2, 103f, u));
                for (int i = 0; i < 180; i++)
                {
                    runner.Tick(Rig.Push(), Rig.Step);
                }

                // The quickest ones are already behind the open gate of the plaza.
                Assert.That(runner.State.Area, open ? Is.GreaterThanOrEqualTo(AreaId.Plaza2) : Is.EqualTo(AreaId.Zone2), "level " + level);
            }

            for (AreaId plaza = AreaId.Plaza1; plaza <= AreaId.Plaza8; plaza += 2)
            {
                Assert.That(Rig.Course.IsShut(plaza), Is.False, plaza + " leads on");
                Assert.That(Rig.ShutRoad.IsShut(plaza), Is.EqualTo(plaza == AreaId.Plaza8), plaza + " of a build that ends there");
            }
        }

        /// <summary>
        /// What stands along the road stands at its height: 0 up to the foot of the ramp, on the ramp the height of the ground, and
        /// behind the crest that of plaza 3. The road has no step anywhere.
        /// </summary>
        [Test]
        public void TheRoadHasAHeightEverywhere()
        {
            float before = 0f;
            for (float z = -15f; z < 546f; z += 0.25f)
            {
                float y = Rig.Course.RoadY(z);
                float ramp = z < 375f ? 0f : Math.Min(z - 375f, 141.533f) * (float)Math.Tan(17.0 * Math.PI / 180.0);
                Assert.That(y, Is.EqualTo(ramp).Within(2e-3f), "z " + z);
                Assert.That(y - before, Is.InRange(-1e-4f, 0.08f), "z " + z);
                before = y;
            }

            foreach (float m in new[] { 0f, 3f, 6f, 40f, 153.9f, 159f })
            {
                V3 at = Rig.Course.ToWorld(AreaId.Zone3, m, 4f);
                Assert.That(Rig.Course.RoadY(at.Z), Is.EqualTo(at.Y).Within(1e-3f), "m " + m);
            }

            Assert.That(before, Is.EqualTo(43.271f).Within(2e-3f));
        }

        /// <summary>
        /// In a build that ends at plaza 8 nobody gets behind it: from every place there, at every speed, running or jumping at the shut gate
        /// from any side, a runner stays in front of it.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(4)]
        [TestCase(20)]
        [TestCase(52)]
        public void TheShutGateHolds(int level)
        {
            CourseMap road = Rig.ShutRoad;
            AreaId last = Road.Behind(road.LastZone);
            Assert.That(last, Is.EqualTo(AreaId.Plaza8));
            float touch = road.WayEndM(last);
            Assert.That(touch, Is.LessThan(road.Data(last).go.lineM - 0.9f), "in front of the posts");
            float farthest = 0f;
            for (float u = -7f; u <= 7f; u += 1.75f)
            {
                for (int degrees = -75; degrees <= 75; degrees += 15)
                {
                    RunnerMotion runner = Rig.Runner(level, road.ToWorld(last, 10f, u), 0f, road);
                    for (int i = 0; i < 150; i++)
                    {
                        bool jumps = degrees % 30 == 0;
                        runner.Tick(Rig.Push(degrees, jumps && i % 45 == 20, jumps && i % 45 < 40), Rig.Step);
                        Assert.That(runner.State.Area, Is.EqualTo(last));
                        farthest = Math.Max(farthest, runner.State.M);
                    }
                }
            }

            Assert.That(farthest, Is.EqualTo(touch).Within(0.01f));
        }

        /// <summary>Nothing on the course carries a runner farther in a step than its own speed: no post and no one-way line.</summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(5)]
        [TestCase(20)]
        public void NothingPushesFasterThanItsSpeed(int level)
        {
            float most = SpeedLadder.TopSpeed(level) / 60f;
            var random = new Random(level + 1);
            var starts = new List<V3>();
            foreach (SpotData stand in Rig.Course.Data(AreaId.Hall).stands)
            {
                starts.Add(new V3(stand.at[0], 0f, stand.at[1] - 3f));
            }

            starts.Add(new V3(-4.4f, 0f, 28f));
            starts.Add(new V3(4.4f, 0f, 28f));
            starts.Add(Rig.Course.ToWorld(AreaId.Plaza1, 1f, 0f));
            starts.Add(Rig.Course.ToWorld(AreaId.Plaza1, 21f, -5f));
            starts.Add(Rig.Course.ToWorld(AreaId.Plaza1, 21.6f, 1f));
            starts.Add(Rig.Course.ToWorld(AreaId.Zone2, 21f, 5f));
            starts.Add(Rig.Course.ToWorld(AreaId.Zone2, 73f, -8f));
            starts.Add(Rig.Course.ToWorld(AreaId.Zone2, 108f, 8f));
            starts.Add(Rig.Course.ToWorld(AreaId.Plaza2, 1f, -7f));
            starts.Add(Rig.Course.ToWorld(AreaId.Plaza2, 20f, -5f));
            starts.Add(Rig.Course.ToWorld(AreaId.Zone3, 1f, -7f));
            starts.Add(Rig.Course.ToWorld(AreaId.Zone3, 38f, 7.4f));
            starts.Add(Rig.Course.ToWorld(AreaId.Zone3, 158f, 8f));
            starts.Add(Rig.Course.ToWorld(AreaId.Plaza3, 20f, -5f));
            for (int i = 0; i < 40 * starts.Count; i++)
            {
                RunnerMotion runner = Rig.Runner(level, starts[i % starts.Count]);
                float degrees = 0f;
                for (int step = 0; step < 180; step++)
                {
                    degrees = step % 20 == 0 ? (float)random.NextDouble() * 360f : degrees;
                    V3 was = runner.State.Feet;
                    runner.Tick(Rig.Push(degrees), Rig.Step);
                    double dx = runner.State.Feet.X - was.X;
                    double dz = runner.State.Feet.Z - was.Z;
                    Assert.That(Math.Sqrt(dx * dx + dz * dz), Is.LessThanOrEqualTo(most + 1e-4), "at " + was.X + " " + was.Z);
                }
            }
        }

        private static int Ground(float m, float u)
        {
            V3 at = Rig.Course.ToWorld(AreaId.Zone1, m, u);
            return Rig.Course.TryGround(at.X, at.Z, out GroundHit hit) ? hit.Deck : -1;
        }
    }
}
