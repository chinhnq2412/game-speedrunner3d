using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>What the picture makes of the numbers of <see cref="SwingClock"/>, without the scene: lamps, arms, trails and shades.</summary>
    public sealed class SwingViewTests
    {
        private const float Dt = 1f / 60f, DeckHalf = 3f;

        private static SwingData Swing => AreaReader.Area("zone8").swing;

        /// <summary>The first group opens at 0.5 s and is blocked again from 2.0 to 2.6 s.</summary>
        /// <param name="time">Time of the clock.</param>
        /// <param name="sign">What its lamps say.</param>
        [TestCase(0.30f, LampSign.Stop)]
        [TestCase(0.55f, LampSign.Go)]
        [TestCase(0.75f, LampSign.Late)]
        [TestCase(1.90f, LampSign.Late)]
        [TestCase(2.30f, LampSign.Stop)]
        [TestCase(2.65f, LampSign.Go)]
        public void TheLampsSayWhenToGo(float time, LampSign sign)
        {
            Assert.That(SwingView.SignOf(SwingClock.PhaseOf(Swing, time, 0)), Is.EqualTo(sign));
        }

        /// <summary>A lamp never says go while the bolsters cross, and each group has its go once in half a period.</summary>
        [Test]
        public void EveryGroupHasItsGo()
        {
            SwingData swing = Swing;
            for (int group = 0; group < swing.groups.Length; group++)
            {
                int began = 0;
                LampSign last = LampSign.Go;
                for (float time = swing.period; time < 2f * swing.period; time += Dt)
                {
                    SwingPhase phase = SwingClock.PhaseOf(swing, time, group);
                    LampSign sign = SwingView.SignOf(phase);
                    Assert.That(sign == LampSign.Stop, Is.EqualTo(phase.Blocked), "group " + group + " at " + time);
                    began += sign == LampSign.Go && last != LampSign.Go ? 1 : 0;
                    last = sign;
                }

                Assert.That(began, Is.EqualTo(2), "group " + group);
            }
        }

        /// <summary>The trail shows only behind a fast pad: none at the turn, the whole light as it crosses the middle of the road.</summary>
        [Test]
        public void OnlyAFastPadHasATrail()
        {
            Assert.That(SwingView.TrailOf(0f, 14f), Is.EqualTo(0f));
            Assert.That(SwingView.TrailOf(7f, 14f), Is.EqualTo(0f));
            Assert.That(SwingView.TrailOf(-14f, 14f), Is.EqualTo(1f));
            Assert.That(SwingView.TrailOf(11f, 14f), Is.EqualTo(SwingView.TrailOf(-11f, 14f)).And.GreaterThan(0f).And.LessThan(1f));
        }

        /// <summary>The turn that the view gives the arms carries the pads to the place that the rules have: plus is to the left, which is -X.</summary>
        [Test]
        public void ThePadsHangWhereTheRulesHaveThem()
        {
            SwingData swing = Swing;
            for (float time = 0f; time < swing.period; time += 0.1f)
            {
                SwingPhase phase = SwingClock.PhaseOf(swing, time, 0);
                Vector3 pad = Quaternion.Euler(0f, 0f, -phase.Angle) * new Vector3(0f, -swing.arm, 0f);
                Assert.That(pad.x, Is.EqualTo(-phase.U).Within(0.01f), "at " + time);
                Assert.That(swing.pivot + pad.y, Is.EqualTo(phase.Height).Within(0.01f), "at " + time);
            }
        }

        /// <summary>
        /// A group gives way while its arms hang between the camera and Tavi, and only then: not the one in which he is, none before him, and
        /// none that swings beside the line to him.
        /// </summary>
        /// <param name="eyeM">The camera along the zone.</param>
        /// <param name="taviM">Tavi along the zone.</param>
        /// <param name="time">Time of the clock: at 2.3 s the pads of the first group cross the middle, at 1.25 s they turn.</param>
        /// <param name="solid">Whether it stays solid; else it is gone.</param>
        [TestCase(15f, 24f, 2.3f, false)]
        [TestCase(15f, 24f, 1.25f, true)]
        [TestCase(9f, 18f, 2.3f, true)]
        [TestCase(-5f, 4f, 2.3f, true)]
        [TestCase(21f, 30f, 2.3f, true)]
        [TestCase(13f, 4f, 2.3f, false)]
        [TestCase(19f, 10f, 2.3f, true)]
        public void AGroupGivesWayBetweenCameraAndTavi(float eyeM, float taviM, float time, bool solid)
        {
            SwingPhase phase = SwingClock.PhaseOf(Swing, time, 0);
            Assert.That(SwingView.OpacityAt(Swing, 0, phase, new Vector3(0f, 5.2f, eyeM), new Vector3(0f, 1f, taviM)), Is.EqualTo(solid ? 1f : 0f));
        }

        /// <summary>It gives way softly: from one step to the next the opacity changes by a third at most.</summary>
        [Test]
        public void AGroupDoesNotBlink()
        {
            SwingData swing = Swing;
            float before = 1f, least = 1f;
            for (float time = 0.5f; time < 0.5f + (2f * swing.period); time += Dt)
            {
                float now = SwingView.OpacityAt(swing, 0, SwingClock.PhaseOf(swing, time, 0), new Vector3(0f, 5.2f, 15f), new Vector3(0f, 1f, 24f));
                Assert.That(Mathf.Abs(now - before), Is.LessThan(0.34f), "at " + time);
                before = now;
                least = Mathf.Min(least, now);
            }

            Assert.That(least, Is.Zero, "it is gone once");
        }

        /// <summary>
        /// The portals stand every 12 m from the start of a group to the end of the open deck that begins with it. On the climb of zone 9 the deck
        /// is open before the group already: there one stands at each end of it.
        /// </summary>
        /// <param name="id">Id of the area file.</param>
        /// <param name="group">Index of the group from 0.</param>
        /// <param name="places">Metres along the zone.</param>
        [TestCase("zone8", 0, new[] { 8f, 20f, 32f })]
        [TestCase("zone8", 5, new[] { 208f, 220f, 232f })]
        [TestCase("zone9", 0, new[] { 314f, 326f })]
        [TestCase("zone9", 1, new[] { 358f, 370f })]
        public void ThePortalsStandWhereTheDataHaveThem(string id, int group, float[] places)
        {
            AreaData data = AreaReader.Area(id);
            Assert.That(SwingRoom.PortalsOf(data, data.swing.groups[group]), Is.EqualTo(places).Within(1e-3f));
        }

        /// <summary>Where the room of the bolsters says that a camera may stand, neither a pad nor an arm comes near it at any time.</summary>
        /// <param name="area">The zone.</param>
        /// <param name="from">Metres along it from which 40 m are tried, round its first group.</param>
        [TestCase(AreaId.Zone8, 0f)]
        [TestCase(AreaId.Zone9, 300f)]
        public void NothingSwingsThroughAFreePlace(AreaId area, float from)
        {
            const float Radius = 0.3f;
            CourseMap course = OpenRoad();
            SwingData swing = course.Data(area).swing;
            var room = new SwingRoom(course);
            int free = 0, taken = 0;
            for (float m = from; m <= from + 40f; m += 0.7f)
            {
                for (float u = -16f; u <= 16f; u += 0.8f)
                {
                    for (float up = 0.5f; up < 7f; up += 0.9f)
                    {
                        V3 at = course.ToWorld(area, m, u);
                        if (!room.IsFree(new Vector3(at.X, at.Y + up, at.Z), Radius))
                        {
                            taken++;
                            continue;
                        }

                        free++;
                        float nearest = float.MaxValue;
                        foreach (float bolster in swing.groups[0].bolsters)
                        {
                            float along = Mathf.Max(0f, Mathf.Abs(m - bolster) - (0.5f * swing.length));
                            for (float time = 0f; time < swing.period; time += 0.1f)
                            {
                                SwingPhase phase = SwingClock.PhaseOf(swing, time, 0);
                                nearest = Mathf.Min(nearest, FromArm(swing, phase, u, up, along));
                            }
                        }

                        Assert.That(nearest, Is.GreaterThan(Radius), "m " + m + ", u " + u + ", " + up + " m high");
                    }
                }
            }

            Assert.That(free, Is.GreaterThan(1000));
            Assert.That(taken, Is.GreaterThan(1000));
        }

        /// <summary>A leg of a portal takes its place, and hides what stands behind it.</summary>
        /// <param name="portal">Metres along the zone.</param>
        /// <param name="side">1 left, -1 right.</param>
        /// <param name="area">The zone.</param>
        [TestCase(8f, 1, AreaId.Zone8)]
        [TestCase(20f, -1, AreaId.Zone8)]
        [TestCase(32f, 1, AreaId.Zone8)]
        [TestCase(232f, -1, AreaId.Zone8)]
        [TestCase(314f, 1, AreaId.Zone9)]
        [TestCase(370f, -1, AreaId.Zone9)]
        public void ALegStandsInTheWay(float portal, int side, AreaId area)
        {
            CourseMap course = OpenRoad();
            var room = new SwingRoom(course);
            Assert.That(room.IsLeg(Place(portal, side * SwingRoom.LegAside, SwingRoom.LegFoot), 0.1f), Is.True, "in the leg");
            Assert.That(room.IsLeg(Place(portal, side * (SwingRoom.LegAside + 0.74f), SwingRoom.LegFoot + 6f), 0.01f), Is.True, "it leans outwards");
            Assert.That(room.IsLeg(Place(portal, side * (SwingRoom.LegAside - 0.74f), SwingRoom.LegFoot + 6f), 0.01f), Is.False, "and not inwards");
            Vector3 eye = Place(portal + 3f, side * (SwingRoom.LegAside + 0.3f), 3.2f), hidden = Place(portal - 3f, side * SwingRoom.LegAside, 1f);
            Assert.That(room.Hides(eye, hidden), Is.True, "behind the leg");
            Assert.That(room.Hides(eye, Place(portal + 1f, side * SwingRoom.LegAside, 1f)), Is.False, "before it");
            Assert.That(room.Hides(eye, Place(portal - 3f, 0f, 1f)), Is.False, "beside it");

            Vector3 Place(float m, float u, float up)
            {
                V3 at = course.ToWorld(area, m, u);
                return new Vector3(at.X, at.Y + up, at.Z);
            }
        }

        /// <summary>A shade lies on the deck alone, right below its pad, and is wider and paler below a higher one.</summary>
        [Test]
        public void AShadeStaysOnTheDeck()
        {
            var shades = new GameObject("Shades").AddComponent<SwingShades>();
            try
            {
                shades.Begin();
                shades.Add(Vector3.zero, 0f, 0f, 2.65f, DeckHalf);
                shades.Add(Vector3.zero, 2.5f, 0.3f, 2.65f, DeckHalf);
                Assert.That(shades.Count, Is.EqualTo(2));
                Assert.That(Wide(shades, 0), Is.GreaterThan(Wide(shades, 1)), "the second one is cut off at the edge");
                foreach (CardVertex corner in shades.Cards)
                {
                    Assert.That(Mathf.Abs(corner.Position.x), Is.LessThanOrEqualTo(DeckHalf + 1e-4f));
                }

                Assert.That(shades.Cards[0].Colour.r, Is.Zero, "the mark of a danger for SR/Shade");
                byte low = shades.Cards[0].Colour.a;
                shades.Begin();
                shades.Add(Vector3.zero, 0f, 2f, 2.65f, DeckHalf);
                Assert.That(shades.Cards[0].Colour.a, Is.LessThan(low));
                Assert.That(Wide(shades, 0), Is.GreaterThan(2.6f));
                shades.Begin();
                shades.Add(Vector3.zero, 9f, 5f, 2.65f, DeckHalf);
                Assert.That(shades.Count, Is.EqualTo(0), "beside the deck");
            }
            finally
            {
                Object.DestroyImmediate(shades.gameObject);
            }
        }

        /// <summary>On a road that climbs a shade lies on it from end to end.</summary>
        [Test]
        public void AShadeLeansWithTheRoad()
        {
            const float Steep = 0.11f;
            var road = new Vector3(0f, 40f, 2100f);
            var shades = new GameObject("Shades").AddComponent<SwingShades>();
            try
            {
                shades.Begin();
                shades.Add(road, 0f, 0f, 2.65f, DeckHalf, Steep);
                for (int i = 0; i < 12; i++)
                {
                    Vector3 at = shades.Cards[i].Position - road;
                    Assert.That(at.y - (Steep * at.z), Is.InRange(0.005f, 0.05f), "over the road at z " + at.z);
                }
            }
            finally
            {
                Object.DestroyImmediate(shades.gameObject);
            }
        }

        // The road as it is with the gate of plaza 8 open, whatever the file says now.
        private static CourseMap OpenRoad()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            return new CourseMap(areas);
        }

        // Metres from a place to the surface of a bolster and its arms: along is the way to them along the road.
        private static float FromArm(SwingData swing, in SwingPhase phase, float u, float up, float along)
        {
            float x = phase.U, y = phase.Height - swing.pivot;
            float share = Mathf.Clamp01(((u * x) + ((up - swing.pivot) * y)) / (swing.arm * swing.arm));
            float arm = Mathf.Sqrt(((u - (share * x)) * (u - (share * x))) + ((up - swing.pivot - (share * y)) * (up - swing.pivot - (share * y))));
            float pad = Mathf.Sqrt(((u - x) * (u - x)) + ((up - swing.pivot - y) * (up - swing.pivot - y))) - (0.5f * swing.thick);
            float across = Mathf.Max(0f, Mathf.Min(arm, pad));
            return Mathf.Sqrt((across * across) + (along * along));
        }

        // The third corner of the first piece of a shade lies on its right edge, the first one on its left.
        private static float Wide(SwingShades shades, int number)
        {
            return shades.Cards[(number * 12) + 2].Position.x - shades.Cards[number * 12].Position.x;
        }
    }
}
