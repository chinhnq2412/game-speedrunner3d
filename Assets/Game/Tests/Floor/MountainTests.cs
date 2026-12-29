using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The mountain beside zone 4: a slope on the hill side, nothing but air under the road and on the sky side, a soft edge at both ends. No engine.</summary>
    public sealed class MountainTests
    {
        private const float HalfDeck = 3f;
        private const float Clouds = -33f;
        private const int Most = 6000;

        private AreaSpace _space;
        private GroundMeshBuilder _ground;
        private float _from;
        private float _to;
        private float _road;

        /// <summary>Finds the zone on the road of all areas.</summary>
        [SetUp]
        public void SetUp()
        {
            _space = TestFloor.WholeMap.Space;
            _ground = new GroundMeshBuilder(_space, TestFloor.Palette);
            _space.ToWorld(AreaId.Zone4, 0f, 0f, out _, out _road, out _from);
            _space.ToWorld(AreaId.Zone4, _space.OpenLength(AreaId.Zone4), 0f, out _, out float end, out _to);
            Assert.That(end, Is.EqualTo(_road).Within(0.001f), "zone 4 is level");
        }

        /// <summary>The whole mountain is small, in pieces of its own of about 60 m, and nothing of it lies wholly below the clouds.</summary>
        [Test]
        public void TheMountainIsSmall()
        {
            int sum = 0;
            List<Vector2> pieces = Pieces();
            Assert.That(pieces[0].x, Is.EqualTo(_from).Within(0.001f));
            Assert.That(pieces[pieces.Count - 1].y, Is.EqualTo(_to).Within(0.001f));
            foreach (Vector2 piece in pieces)
            {
                Assert.That(piece.y - piece.x, Is.InRange(50f, 70f));
                MeshLists<SurfaceVertex> mesh = _ground.Build(piece.x, piece.y);
                sum += mesh.TriangleCount;
                FloorMeshTests.CheckLight(mesh, "the mountain from z " + piece.x);
                for (int t = 0; t < mesh.Triangles.Count; t += 6)
                {
                    // Two triangles make one face of the grid.
                    float highest = float.MinValue;
                    for (int i = 0; i < 6; i++)
                    {
                        highest = Math.Max(highest, mesh.Vertices[mesh.Triangles[t + i]].Position.y - _road);
                    }

                    Assert.That(highest, Is.GreaterThanOrEqualTo(Clouds - 0.001f), "a face below the clouds in the piece from z " + piece.x);
                }
            }

            Console.WriteLine("the mountain: " + pieces.Count + " pieces, " + sum + " triangles");
            Assert.That(sum, Is.InRange(500, Most));
        }

        /// <summary>Under the deck, and up to 9 m to both sides of its middle, there is only air between the two edges; on the sky side it goes on.</summary>
        [Test]
        public void ThereIsOnlyAirUnderTheRoad()
        {
            List<MeshLists<SurfaceVertex>> meshes = Meshes(Pieces());
            for (float m = 20f; m <= 160f; m += 2f)
            {
                for (float x = -9f; x <= 9f; x += 1.5f)
                {
                    Assert.That(PartDeckTests.Highest(meshes, new Vector3(x, 0f, _from + m)) - _road, Is.LessThan(-25f), "at m " + m + ", x " + x);
                }

                foreach (float x in new[] { 15f, 30f, 60f, 100f, 145f })
                {
                    Assert.That(_ground.Height(x, _from + m) - _road, Is.LessThan(Clouds), "on the sky side at m " + m + ", x " + x);
                }
            }
        }

        /// <summary>The slope rises all the way to the hill side, from below the clouds to a little above the road.</summary>
        [Test]
        public void TheSlopeRisesToTheHillSide()
        {
            const float Every = 6f;
            for (float m = 20f; m <= 160f; m += 2f)
            {
                float z = _from + m;
                for (float x = -16f; x > -58f; x -= Every)
                {
                    Assert.That(_ground.Height(x - Every, z), Is.GreaterThan(_ground.Height(x, z)), "at m " + m + ", x " + x);
                }

                Assert.That(_ground.Height(-12f, z) - _road, Is.LessThan(Clouds), "the foot at m " + m);
                Assert.That(_ground.Height(-60f, z) - _road, Is.InRange(2f, 12f), "the crest at m " + m);
            }
        }

        /// <summary>
        /// At both ends the snow beside the plaza goes over into the mountain: corner to corner at the border, still level with it one metre
        /// farther, then down within 20 m without a jump.
        /// </summary>
        [Test]
        public void TheSnowFallsAwaySoftlyAtBothEnds()
        {
            const float Every = 0.25f;
            const float MostFall = 1.2f;
            List<Vector2> all = _ground.Pieces();
            foreach (float border in new[] { _from, _to })
            {
                int before = all.FindIndex(p => Math.Abs(p.y - border) < 0.001f);
                Assert.That(before, Is.InRange(0, all.Count - 2), "a piece ends at z " + border);
                HashSet<Vector3> corners = Corners(all[before + 1], border);
                HashSet<Vector3> own = Corners(all[before], border);
                bool atTheStart = border == _from;
                corners.SymmetricExceptWith(own);
                Assert.That(corners, Is.Empty, "corners without a partner at z " + border);
                Assert.That(own.Count, Is.GreaterThan(30));

                float into = atTheStart ? 1f : -1f;
                for (float x = -150f; x <= 150f; x += 2.5f)
                {
                    float last = _ground.Height(x, border);
                    Assert.That(_ground.Height(x, border + into), Is.EqualTo(last).Within(0.7f), "beside the plaza at x " + x);
                    for (float m = Every; m <= 24f; m += Every)
                    {
                        float height = _ground.Height(x, border + (into * m));
                        Assert.That(Math.Abs(height - last), Is.LessThan(MostFall), "a jump at x " + x + ", " + m + " m from z " + border);
                        last = height;
                    }

                    if (x >= -12f)
                    {
                        Assert.That(_ground.Height(x, border + (into * 20f)) - _road, Is.LessThan(Clouds), "20 m from z " + border + ", x " + x);
                    }
                }
            }
        }

        /// <summary>No snow, drift or hill stands higher than the keys of zone 4 within 4 m of its deck.</summary>
        [Test]
        public void NothingStandsAboveTheDeck()
        {
            List<MeshLists<SurfaceVertex>> meshes = Meshes(_ground.Pieces().FindAll(p => p.y > _from - 1f && p.x < _to + 1f));
            for (float m = 0.25f; m < _to - _from; m += 0.5f)
            {
                for (float x = -HalfDeck - 4f; x <= HalfDeck + 4f; x += 0.5f)
                {
                    Assert.That(PartDeckTests.Highest(meshes, new Vector3(x, 0f, _from + m)) - _road, Is.LessThan(-0.02f), "at m " + m + ", x " + x);
                }
            }
        }

        private List<Vector2> Pieces()
        {
            return _ground.Pieces().FindAll(p => p.x > _from - 0.001f && p.y < _to + 0.001f);
        }

        private List<MeshLists<SurfaceVertex>> Meshes(List<Vector2> pieces)
        {
            return pieces.ConvertAll(p => _ground.Build(p.x, p.y));
        }

        // The corners of a piece that lie on one of its borders.
        private HashSet<Vector3> Corners(Vector2 piece, float border)
        {
            var corners = new HashSet<Vector3>();
            foreach (SurfaceVertex vertex in _ground.Build(piece.x, piece.y).Vertices)
            {
                if (Math.Abs(vertex.Position.z - border) < 0.001f)
                {
                    corners.Add(new Vector3(vertex.Position.x, vertex.Position.y, 0f));
                }
            }

            return corners;
        }
    }
}
