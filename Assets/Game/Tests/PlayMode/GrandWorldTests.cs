using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using UnityEngine;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Grand Sparkway and the Crown in the scene, a road that climbs 74 m and bends: what stands beside it stands at the places of the data and
    /// at the height of the road, and nothing stands in the way. A build that ends before zone 9 has none of it.
    /// </summary>
    public sealed class GrandWorldTests : WorldFixture
    {
        private const string Road9 = "zone9-road-", Finish = "crown-finish-", Plain = "far";

        // A low wall is 1 m high with its snow, 0.5 m thick, and its face lies on the edge of the deck.
        private const float WallTop = 1.25f, WallLow = 0.7f, WallThick = 0.75f, WallIn = 0.15f;

        /// <summary>Beside every closed part a low wall goes along on both sides, with its foot on the road, up the climb and round the bends.</summary>
        [Test]
        public void TheLowWallsFollowTheRoad()
        {
            NeedZone9();
            AreaData road = Session.Course.Data(AreaId.Zone9);
            ILookup<int, Point> points = Points(AreaId.Zone9, Road9).ToLookup(point => Mathf.FloorToInt(point.M));
            var missing = new List<string>();
            int seen = 0;
            foreach (PartData part in road.parts.Where(part => !part.open))
            {
                float half = 0.5f * part.width;
                for (float m = part.m[0] + 1.5f; m < part.m[1] - 1f; m += 2f)
                {
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Point[] wall = Enumerable.Range(Mathf.FloorToInt(m) - 1, 3).SelectMany(at => points[at])
                            .Where(point => (side * point.U) - half > -WallIn && (side * point.U) - half < WallThick).ToArray();
                        bool stands = wall.Any(point => point.Above > WallLow && point.Above < WallTop) && wall.Any(point => Mathf.Abs(point.Above) < 0.4f);
                        seen++;
                        if (!stands)
                        {
                            missing.Add("m " + m + (side > 0 ? " left" : " right"));
                        }
                    }
                }
            }

            TestContext.WriteLine(seen + " places beside the road");
            Assert.That(seen, Is.GreaterThan(400));
            Assert.That(missing, Is.Empty, string.Join(", ", missing));
        }

        /// <summary>Two beacons stand at each stage line, on the road and beside the deck, and their faces are dark at the start.</summary>
        [Test]
        public void TheBeaconsStandAtTheLines()
        {
            const float Behind = 2.6f, Out = 2.5f, Tallest = 5f, Tall = 3f;
            NeedZone9();
            AreaData road = Session.Course.Data(AreaId.Zone9);
            List<Point> points = Points(AreaId.Zone9, Road9);
            foreach (float line in road.beacons.m)
            {
                float half = 0.5f * road.parts.First(part => line < part.m[1]).width;
                for (int side = -1; side <= 1; side += 2)
                {
                    Assert.That(points.Any(point => point.M > line - 1f && point.M < line + Behind && (side * point.U) - half > 0f && (side * point.U) - half < Out &&
                        point.Above > Tall && point.Above < Tallest), Is.True, "a lamp at m " + line + ", side " + side);
                }
            }

            LampFaces faces = UnityEngine.Object.FindObjectsByType<LampFaces>(FindObjectsInactive.Include, FindObjectsSortMode.None).Single(lamps => lamps.name == "Faces of the beacons");
            for (int i = 0; i < 2 * (road.beacons.m.Length + 1); i++)
            {
                Assert.That(faces.SignOf(i), Is.EqualTo(LampSign.Dark), "face " + i);
            }
        }

        /// <summary>
        /// Between the edges of the deck nothing stands at the height of a runner: masts, portals, lamps and gantries are beside it or above it.
        /// The heads, belts and bolsters are drawn by their views and belong to the clocks. The two beacons at the finish stand beside the end of
        /// zone 9, on the first metres of the Crown, which is wider: there he runs by himself, from the line to the middle.
        /// </summary>
        [Test]
        public void NothingStandsInTheWay()
        {
            const float FromHeight = 0.6f, ToHeight = 2.4f, Beside = 0.4f, Corner = 0.8f, BesideTheLine = 2.5f;
            NeedZone9();
            float road = HalfAt(AreaId.Zone9, Session.Course.LengthOf(AreaId.Zone9) - 1f);
            var inTheWay = new List<string>();
            foreach ((AreaId area, string batch) in new[] { (AreaId.Zone9, Road9), (AreaId.Crown, Finish) })
            {
                float length = Session.Course.LengthOf(area);
                List<Point> points = Points(area, batch);
                Assert.That(points, Has.Count.GreaterThan(500), batch);
                foreach (Point point in points.Where(point => point.M > 1f && point.M < length - 1f && point.Above > FromHeight && point.Above < ToHeight))
                {
                    // Across a corner a wall stands in the wider one of the two parts.
                    float half = Mathf.Min(HalfAt(area, point.M - Corner), HalfAt(area, point.M + Corner));
                    half = area == AreaId.Crown && point.M < BesideTheLine ? Mathf.Min(half, road) : half;
                    if (Mathf.Abs(point.U) < half - Beside)
                    {
                        inTheWay.Add(area + " m " + point.M.ToString("0.0") + " u " + point.U.ToString("0.0") + " at " + point.Above.ToString("0.0") + " m");
                    }
                }
            }

            Assert.That(inTheWay, Is.Empty, string.Join("\n", inTheWay.Take(20)));
        }

        /// <summary>Each bolster hangs from an axle of its own, 13.2 m over the road below it, although the road climbs.</summary>
        [Test]
        public void EachBolsterHangsOverItsRoad()
        {
            NeedZone9();
            SwingData swing = Session.Course.Data(AreaId.Zone9).swing;
            SwingView view = ViewOf<SwingView>(AreaId.Zone9);
            Assert.That(view, Is.Not.Null);
            Transform[] arms = view.GetComponentsInChildren<Transform>(true).Where(part => part.name.StartsWith("Group ", StringComparison.Ordinal)).ToArray();
            float[] bolsters = swing.groups.SelectMany(group => group.bolsters).ToArray();
            Assert.That(arms, Has.Length.EqualTo(bolsters.Length));
            for (int i = 0; i < bolsters.Length; i++)
            {
                V3 road = Session.Course.ToWorld(AreaId.Zone9, bolsters[i], 0f);
                Assert.That(arms[i].position.y - road.Y, Is.EqualTo(swing.pivot).Within(0.05f), "bolster at m " + bolsters[i]);
                Assert.That(arms[i].position.z, Is.EqualTo(road.Z).Within(0.05f), "bolster at m " + bolsters[i]);
            }
        }

        /// <summary>Every danger that the data give zone 9 has its view there, and the zones before it keep theirs.</summary>
        [Test]
        public void EveryBeatHasItsView()
        {
            NeedZone9();
            Assert.That(new ZoneView[] { ViewOf<WindView>(AreaId.Zone9), ViewOf<PressView>(AreaId.Zone9), ViewOf<BeltView>(AreaId.Zone9), ViewOf<FadeView>(AreaId.Zone9), ViewOf<SwingView>(AreaId.Zone9) },
                Has.None.Null);
            Assert.That(new ZoneView[] { ViewOf<WindView>(AreaId.Zone4), ViewOf<PressView>(AreaId.Zone5), ViewOf<BeltView>(AreaId.Zone6), ViewOf<FadeView>(AreaId.Zone7), ViewOf<SwingView>(AreaId.Zone8) },
                Has.None.Null);
        }

        /// <summary>Klonk sits on the last portal and looks down: before his chase no arrow speaks of him.</summary>
        [Test]
        public void KlonkIsNoDangerBeforeTheChase()
        {
            NeedZone9();
            float chase = Session.Course.Data(AreaId.Zone9).chase.from;
            foreach (float before in new[] { 90f, 60f, 20f })
            {
                Stage.Enter(AreaId.Zone9, chase - before);
                Stage.Run(0.2f);
                Assert.That(Session.Hud.DangerNear, Is.False, before + " m before the chase");
            }
        }

        private float HalfAt(AreaId area, float m)
        {
            AreaData data = Session.Course.Data(area);
            PartData part = data.parts == null ? null : data.parts.FirstOrDefault(entry => m >= entry.m[0] && m < entry.m[1]);
            return 0.5f * (part == null ? data.width : part.width);
        }

        // All points of the batches of an area: metres along the road, across it from its middle, and above it.
        private List<Point> Points(AreaId area, string batch)
        {
            var points = new List<Point>();
            foreach (MeshFilter form in UnityEngine.Object.FindObjectsByType<MeshFilter>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (!form.name.StartsWith(batch, StringComparison.Ordinal) || form.name.Contains(Plain))
                {
                    continue;
                }

                foreach (Vector3 corner in Corners(form.sharedMesh))
                {
                    Vector3 at = form.transform.TransformPoint(corner);
                    Session.Course.ToRoad(area, at.x, at.z, out float m, out float u);
                    points.Add(new Point { M = m, U = u - Session.Course.CentreU(area, m), Above = at.y - Session.Course.RoadY(at.z) });
                }
            }

            Assert.That(points, Is.Not.Empty, "has WorldBuilder.BuildWorld been run? No " + batch);
            return points;
        }

        // The batches are on the graphics device only. The Editor reads those that are files.
        private static Vector3[] Corners(Mesh mesh)
        {
            if (mesh.isReadable)
            {
                return mesh.vertices;
            }
#if UNITY_EDITOR
            using (Mesh.MeshDataArray all = MeshUtility.AcquireReadOnlyMeshData(mesh))
            using (var corners = new Unity.Collections.NativeArray<Vector3>(all[0].vertexCount, Unity.Collections.Allocator.Temp))
            {
                all[0].GetVertices(corners);
                return corners.ToArray();
            }
#else
            Assert.Ignore("NOT VERIFIED: only the Editor can read " + mesh.name);
            return Array.Empty<Vector3>();
#endif
        }

        private struct Point
        {
            public float M, U, Above;
        }
    }
}
