using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>Where the areas of the road of nine zones lie: starts, heights, slopes, bends, and what does not exist. No engine.</summary>
    public sealed class RoadSpaceTests
    {
        /// <summary>Every area starts at the end of the one before it, as high as all slopes before it together.</summary>
        /// <param name="area">The area.</param>
        /// <param name="z">World Z of its start.</param>
        /// <param name="y">World Y of its start.</param>
        [TestCase(AreaId.Hall, 0f, 0f)]
        [TestCase(AreaId.Zone1, 31f, 0f)]
        [TestCase(AreaId.Zone3, 369f, 0f)]
        [TestCase(AreaId.Plaza3, 522.533f, 43.271f)]
        [TestCase(AreaId.Zone4, 546.533f, 43.271f)]
        [TestCase(AreaId.Plaza4, 726.533f, 43.271f)]
        [TestCase(AreaId.Zone5, 750.533f, 43.271f)]
        [TestCase(AreaId.Zone6, 974.533f, 43.271f)]
        [TestCase(AreaId.Zone7, 1222.533f, 43.271f)]
        [TestCase(AreaId.Plaza7, 1502.533f, 68.271f)]
        [TestCase(AreaId.Zone8, 1526.533f, 68.271f)]
        [TestCase(AreaId.Zone9, 1790.533f, 68.271f)]
        public void AreasStartWhereTheOneBeforeEnds(AreaId area, float z, float y)
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            Assert.That(space.Has(area));
            space.ToWorld(area, 0f, 0f, out _, out float startY, out float startZ);
            Assert.That(startZ, Is.EqualTo(z).Within(0.002f));
            Assert.That(startY, Is.EqualTo(y).Within(0.002f));
        }

        /// <summary>The end of zone 9: 2,346.9 m from the hall and 141.9 m above it. Without its file the Crown is not built.</summary>
        [Test]
        public void TheRoadEndsBehindZoneNine()
        {
            List<AreaData> areas = TestFloor.WholeAreas();
            Assert.That(areas.RemoveAll(a => a.id == "crown"), Is.EqualTo(1));
            var space = new AreaSpace(areas);
            space.ToWorld(AreaId.Zone9, space.Data(AreaId.Zone9).length, 0f, out _, out float y, out float z);
            Assert.That(z, Is.EqualTo(2346.863f).Within(0.003f));
            Assert.That(y, Is.EqualTo(141.93f).Within(0.003f));
            Assert.That(space.Has(AreaId.Crown), Is.False);
        }

        /// <summary>The Crown lies behind zone 9, and no number of a shut gate can close the way to it. The road ends with it.</summary>
        [Test]
        public void TheCrownLiesBehindZoneNine()
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            Assert.That(space.OpenLength(AreaId.Crown), Is.EqualTo(24f));
            space.ToWorld(AreaId.Crown, 0f, 0f, out _, out float y, out float z);
            Assert.That(z, Is.EqualTo(2346.863f).Within(0.003f));
            Assert.That(y, Is.EqualTo(141.93f).Within(0.003f));
        }

        /// <summary>Behind the first shut Go gate nothing is built, whatever files there are.</summary>
        /// <param name="shutFrom">Number of the plaza.</param>
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(6)]
        [TestCase(8)]
        public void NothingLiesBehindAShutGate(int shutFrom)
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(a => a.id == "plaza").go.shutFrom = shutFrom;
            var space = new AreaSpace(areas);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                Assert.That(space.Has((AreaId)i), Is.EqualTo(i <= (int)Road.Behind(shutFrom)), ((AreaId)i).ToString());
                Assert.That(space.IsShut((AreaId)i), Is.EqualTo((AreaId)i == Road.Behind(shutFrom)), ((AreaId)i).ToString());
            }
        }

        /// <summary>A plaza exists only behind a zone that exists: with the five old files the road is the old one, also with every gate open.</summary>
        [Test]
        public void NoPlazaWithoutItsZone()
        {
            List<AreaData> areas = AreaReader.FirstAreas();
            areas.Find(a => a.id == "plaza").go.shutFrom = 0;
            var space = new AreaSpace(areas);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                Assert.That(space.Has((AreaId)i), Is.EqualTo(i <= (int)AreaId.Plaza3), ((AreaId)i).ToString());
            }
        }

        /// <summary>There and back between road and world, on climbs, bends and ramps. A climb does not shorten the way on the map.</summary>
        /// <param name="area">Area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <param name="y">World Y of the road there.</param>
        [TestCase(AreaId.Zone5, 100f, 43.271f)]
        [TestCase(AreaId.Zone7, 65f, 48.771f)]
        [TestCase(AreaId.Zone7, 140f, 54.271f)]
        [TestCase(AreaId.Zone7, 215f, 61.271f)]
        [TestCase(AreaId.Zone9, 50f, 80.5505f)]
        [TestCase(AreaId.Zone9, 96f, 92.83f)]
        [TestCase(AreaId.Zone9, 250f, 105.83f)]
        [TestCase(AreaId.Zone9, 480f, 131.93f)]
        public void RoadAndWorldAgree(AreaId area, float m, float y)
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            space.ToWorld(area, m, 1.5f, out float x, out float height, out float z);
            space.ToRoad(area, x, z, out float back, out float u);
            Assert.That(back, Is.EqualTo(m).Within(0.001f));
            Assert.That(u, Is.EqualTo(1.5f).Within(0.001f));
            Assert.That(height, Is.EqualTo(y).Within(0.01f));
            Assert.That(space.TryFind(z, out AreaId found));
            Assert.That(found, Is.EqualTo(area));
        }

        /// <summary>The caps lie as steep as the road rises, on the ramp and on a climb, and a flat piece on a climb reaches the next one.</summary>
        [Test]
        public void SlopeAndStretchFollowTheRoad()
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            int steep = 0;
            foreach (AreaId area in TestFloor.PartZones)
            {
                for (float m = 0.5f; m < space.Data(area).length; m += 1f)
                {
                    const float Step = 0.25f;
                    space.ToWorld(area, m, 0f, out _, out float y0, out float z0);
                    space.ToWorld(area, m + Step, 0f, out _, out float y1, out float z1);
                    double angle = space.Slope(area, m) * Math.PI / 180.0;
                    double way = Step * space.Stretch(area, m);
                    Assert.That(z1 - z0, Is.EqualTo(way * Math.Cos(angle)).Within(0.0015f), area + " at m " + m);
                    Assert.That(y1 - y0, Is.EqualTo(way * Math.Sin(angle)).Within(0.0015f), area + " at m " + m);
                    steep += angle > 0.0 ? 1 : 0;
                }
            }

            Assert.That(steep, Is.GreaterThan(500), "metres on a slope");
            Assert.That(space.Stretch(AreaId.Zone3, 50f), Is.EqualTo(1f), "on the ramp m runs along the slope");
            Assert.That(space.Slope(AreaId.Plaza3, 5f), Is.Zero);
        }

        /// <summary>
        /// The middle of the road winds in zone 7 and at the end of zone 9, straight between the points of the file. In zone 1 it is the middle
        /// of the island.
        /// </summary>
        /// <param name="area">Area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <param name="u">u of the middle.</param>
        [TestCase(AreaId.Zone1, 59f, 0f)]
        [TestCase(AreaId.Zone1, 70f, 1.5f)]
        [TestCase(AreaId.Zone2, 30f, 0f)]
        [TestCase(AreaId.Zone5, 70f, 0f)]
        [TestCase(AreaId.Zone7, 0f, 0f)]
        [TestCase(AreaId.Zone7, 20f, 3.175f)]
        [TestCase(AreaId.Zone7, 65f, -6.35f)]
        [TestCase(AreaId.Zone7, 140f, 0f)]
        [TestCase(AreaId.Zone9, 300f, 0f)]
        [TestCase(AreaId.Zone9, 435f, 6f)]
        [TestCase(AreaId.Zone9, 480f, 0f)]
        [TestCase(AreaId.Zone9, 560f, 0f)]
        public void TheMiddleOfTheRoadWinds(AreaId area, float m, float u)
        {
            Assert.That(TestFloor.WholeMap.Space.CentreU(area, m), Is.EqualTo(u).Within(0.001f));
        }
    }
}
