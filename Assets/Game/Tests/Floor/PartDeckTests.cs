using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The decks and the ground of the zones made of parts: closed on bends, open over holes, with walls, and small. No engine.</summary>
    public sealed class PartDeckTests
    {
        private const float Near = 0.004f;
        private const float WallTop = -0.085f;
        private const float CameraBehind = 9f;
        private const int MostOnTheRoad = 42000;

        // The ramp of zone 9 has fans, presses, tyres and the town in the same picture: its keys end their fine detail early, as in the yard.
        private const int MostOnTheRamp = 31000;

        /// <summary>
        /// The snow under the keys is closed. Every edge of its triangles belongs to two of them, corner to corner, also between two shifted
        /// rows; an edge with one triangle lies where the ground really ends: at a side, at a hole, at a lane seam or at an end of the zone.
        /// Such a free edge has a wall below it. The faces together are as large as the ground of all rows.
        /// </summary>
        /// <param name="area">A zone of parts.</param>
        [TestCase(AreaId.Zone4)]
        [TestCase(AreaId.Zone5)]
        [TestCase(AreaId.Zone6)]
        [TestCase(AreaId.Zone7)]
        [TestCase(AreaId.Zone8)]
        [TestCase(AreaId.Zone9)]
        public void TheSnowUnderTheKeysHasNoCrack(AreaId area)
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            AreaData zone = space.Data(area);
            var edges = new Dictionary<(Vector2Int, Vector2Int), int>();
            var walls = new List<(Vector2 A, Vector2 B)>();
            float size = 0f;
            foreach (MeshLists<SurfaceVertex> mesh in PiecesOf(area))
            {
                size += AddFaces(space, area, mesh, edges, walls);
            }

            float ground = 0f;
            foreach (PartRow row in AreaParts.RowsOf(zone))
            {
                ground += AreaParts.Fades(zone, row.Near) ? 0f : (row.Left - row.Right - (row.InLanes ? (row.Part.lanes - 1) * row.Part.seam : 0f)) * 2f;
            }

            Assert.That(size, Is.EqualTo(ground).Within(ground * 0.0005f), "square metres of snow under the keys");
            int free = 0;
            foreach (KeyValuePair<(Vector2Int, Vector2Int), int> edge in edges)
            {
                Assert.That(edge.Value, Is.LessThanOrEqualTo(2), "faces on one edge");
                Vector2 a = Point(edge.Key.Item1);
                Vector2 b = Point(edge.Key.Item2);
                Vector2 middle = (a + b) / 2f;
                Vector2 aside = Vector2.Perpendicular(b - a).normalized * 0.05f;
                bool ends = !IsGround(zone, middle + aside) || !IsGround(zone, middle - aside);
                bool swept = InLaneSeam(zone, middle + aside) || InLaneSeam(zone, middle - aside);
                string label = area + ": from (m " + a.y + ", x " + a.x + ") to (m " + b.y + ", x " + b.x + ")";
                Assert.That(edge.Value == 1, Is.EqualTo(ends || swept), label);
                if (ends && edge.Value == 1)
                {
                    free++;
                    Assert.That(HasWall(walls, a, b), "no wall below the free edge " + label);
                }
            }

            Assert.That(free, Is.GreaterThan(area == AreaId.Zone7 ? 10 : 80), "free edges");
        }

        /// <summary>
        /// Where the road falls away nothing lies under its keys but what each of them carries: no triangle of a deck, of its snow or of the ground,
        /// neither over a hole nor beside it. The island between the two sections has a deck like every other.
        /// </summary>
        [Test]
        public void AHoleIsOpen()
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            List<MeshLists<SurfaceVertex>> meshes = PiecesOf(AreaId.Zone7);
            meshes.AddRange(GroundPieces());
            int holes = 0;
            foreach (PartRow row in AreaParts.RowsOf(space.Data(AreaId.Zone7)))
            {
                bool fades = AreaParts.Fades(space.Data(AreaId.Zone7), row.Near);
                bool cliff = row.Near < 14f;
                float hole = row.Letter == 'p' ? row.Left + 1f : row.Letter == 'q' ? row.Right - 1f : float.NaN;
                if (float.IsNaN(hole))
                {
                    Assert.That(cliff || Covers(meshes, At(space, AreaId.Zone7, row.Near + 1f, row.Centre)) != fades, "the row at m " + row.Near);
                    continue;
                }

                holes++;
                Assert.That(Covers(meshes, At(space, AreaId.Zone7, row.Near + 1f, hole)), Is.False, "the hole at m " + row.Near);
                Assert.That(Covers(meshes, At(space, AreaId.Zone7, row.Near + 0.2f, hole + 0.7f)), Is.False, "the hole at m " + row.Near);
            }

            Assert.That(holes, Is.EqualTo(6));
        }

        /// <summary>
        /// A row without keys is covered with piled snow as high as the seams around it, but for the slots before the belts: rollers turn in them, so
        /// they are pits without snow.
        /// </summary>
        /// <param name="area">A zone with such rows.</param>
        [TestCase(AreaId.Zone6)]
        [TestCase(AreaId.Zone9)]
        public void ARowWithoutKeysIsPiledWithSnow(AreaId area)
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            List<MeshLists<SurfaceVertex>> meshes = PiecesOf(area);
            BeltBlockData[] blocks = space.Data(area).belts?.blocks ?? Array.Empty<BeltBlockData>();
            foreach (PartRow row in AreaParts.RowsOf(space.Data(area)))
            {
                bool slot = Array.Exists(blocks, block => Math.Abs(block.m - row.Near) < 0.01f);
                for (float u = row.Right + 0.3f; row.IsBlank && u < row.Left; u += 1.1f)
                {
                    Vector3 at = At(space, area, row.Near + 0.9f, u);
                    float highest = Highest(meshes, at);
                    float least = slot ? DeckMeshBuilder.PlaneHeight - 0.01f : -0.1f;
                    float most = slot ? DeckMeshBuilder.PlaneHeight + 0.01f : 0.11f;
                    Assert.That(highest - at.y, Is.InRange(least, most), area + " at m " + (row.Near + 0.9f) + ", u " + u);
                }
            }
        }

        /// <summary>Every face of a deck, its sides and its snow is turned the way its light says; the other way it would be a hole.</summary>
        [Test]
        public void DeckFacesLookWhereTheirLightDoes()
        {
            for (int i = (int)AreaId.Zone4; i <= (int)AreaId.Zone9; i++)
            {
                List<MeshLists<SurfaceVertex>> pieces = PiecesOf((AreaId)i);
                for (int p = 0; p < pieces.Count; p++)
                {
                    FloorMeshTests.CheckLight(pieces[p], (AreaId)i + " piece " + p);
                }
            }
        }

        /// <summary>
        /// The ground ends where the road hangs in the air and goes on behind it: below zones 7 and 8, below the plaza between them, and below
        /// the open beat of zone 9 there is none but the snow that breaks off, 14 m at both ends. Beside all other areas there is, up to the edge
        /// of their decks. Zone 4 hangs as well, but beside a mountain: see <see cref="MountainTests"/>.
        /// </summary>
        [Test]
        public void NoGroundUnderARoadInTheAir()
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            List<Vector2> pieces = new GroundMeshBuilder(space, TestFloor.Palette).Pieces();
            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.That(pieces[i].y - pieces[i].x, Is.InRange(5f, 127f), "one and a half times 84 m at the most");
                Assert.That(i == 0 || pieces[i].x >= pieces[i - 1].y, "pieces follow one another");
            }

            const float Cliff = 14f;
            for (int i = (int)AreaId.Hall; i <= (int)AreaId.Zone9; i++)
            {
                var area = (AreaId)i;
                for (float m = 0.5f; m < space.OpenLength(area); m += 1f)
                {
                    bool air = (area == AreaId.Zone7 && m > Cliff) || area == AreaId.Plaza7 || (area == AreaId.Zone8 && m < space.OpenLength(area) - Cliff)
                        || (area == AreaId.Zone9 && m > 306f + Cliff && m < 372f - Cliff);
                    float z = At(space, area, m, 0f).z;
                    Assert.That(pieces.Exists(p => z >= p.x && z <= p.y), Is.EqualTo(!air), area + " at m " + m);
                }
            }
        }

        /// <summary>
        /// Where the road goes out into the air the snow breaks off within its short piece: level with the plaza at the border, at its end so far
        /// down that the clouds hide it.
        /// </summary>
        [Test]
        public void TheSnowBreaksOffWhereTheRoadHangs()
        {
            const float Clouds = -25f;
            AreaSpace space = TestFloor.WholeMap.Space;
            var ground = new GroundMeshBuilder(space, TestFloor.Palette);
            foreach (float x in new[] { -60f, -20f, -8f, 0f, 8f, 20f, 60f })
            {
                float road = At(space, AreaId.Zone7, 0f, 0f).y;
                float z = At(space, AreaId.Zone7, 0f, 0f).z;
                Assert.That(Math.Abs(ground.Height(x, z - 0.1f) - ground.Height(x, z + 0.1f)), Is.LessThan(0.2f), "no step at the border, x " + x);
                Assert.That(ground.Height(x, z + 13f) - road, Is.LessThan(Clouds), "x " + x);
            }
        }

        /// <summary>Beside a deck in the snow the ground lies a little below the keys, not above them and not far down.</summary>
        [Test]
        public void TheGroundMeetsTheDecks()
        {
            AreaSpace space = TestFloor.WholeMap.Space;
            var ground = new GroundMeshBuilder(space, TestFloor.Palette);
            foreach (AreaId area in new[] { AreaId.Zone5, AreaId.Zone6, AreaId.Zone9 })
            {
                foreach (PartRow row in AreaParts.RowsOf(space.Data(area)))
                {
                    if (row.Part.open)
                    {
                        continue;
                    }

                    foreach (float u in new[] { row.Left + 0.4f, row.Centre, row.Right - 0.4f })
                    {
                        Vector3 at = At(space, area, row.Near + 1f, u);
                        Assert.That(ground.Height(at.x, at.z) - at.y, Is.InRange(-0.85f, -0.05f), area + " at m " + (row.Near + 1f) + ", u " + u);
                        Assert.That(u != row.Centre || ground.Height(at.x, at.z) - at.y < DeckMeshBuilder.PlaneHeight - 0.02f, area + ": ground above the deck at m " + row.Near);
                    }
                }
            }
        }

        /// <summary>Decks, ground and keys of the whole road stay small enough, and the numbers of the report.</summary>
        [Test]
        public void TheWholeRoadStaysSmall()
        {
            var clock = Stopwatch.StartNew();
            var plan = new FloorPlan(TestFloor.WholeMap, TestFloor.Caps, TestFloor.Palette);
            var levels = new List<int[]>();
            long bytes = 0;
            int keyTriangles = 0;
            foreach (FloorPlan.Chunk chunk in plan.Chunks)
            {
                var one = new int[KeyLod.MeshLevels];
                for (int level = 0; level < one.Length; level++)
                {
                    MeshLists<KeyVertex> mesh = plan.Build(chunk, level);
                    one[level] = mesh.TriangleCount;
                    keyTriangles += mesh.TriangleCount;
                    bytes += BytesOf(mesh);
                    Assert.That(mesh.TriangleCount, Is.GreaterThan(0), chunk.Area + " has an empty piece at m " + chunk.FromM);
                }

                levels.Add(one);
            }

            int stripTriangles = 0;
            for (int group = 0; group < KeyMap.GroupCount; group++)
            {
                MeshLists<KeyVertex> strip = plan.BuildStrip(group, new List<int>());
                stripTriangles += strip.TriangleCount;
                bytes += BytesOf(strip);
            }

            double keySeconds = clock.Elapsed.TotalSeconds;
            int decks = 0;
            int deckTriangles = 0;
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                foreach (MeshLists<SurfaceVertex> mesh in PiecesOf((AreaId)i))
                {
                    if (i == (int)AreaId.Zone7 && mesh.TriangleCount == 0)
                    {
                        // The road falls away there, and there is no deck.
                        continue;
                    }

                    decks++;
                    deckTriangles += mesh.TriangleCount;
                    bytes += BytesOf(mesh);
                    Assert.That(mesh.TriangleCount, Is.InRange(200, 4000), ((AreaId)i).ToString());
                }
            }

            double deckSeconds = clock.Elapsed.TotalSeconds - keySeconds;
            List<MeshLists<SurfaceVertex>> ground = GroundPieces();
            int groundTriangles = 0;
            foreach (MeshLists<SurfaceVertex> mesh in ground)
            {
                groundTriangles += mesh.TriangleCount;
                bytes += BytesOf(mesh);
                Assert.That(mesh.TriangleCount, Is.LessThan(6000));
            }

            Console.WriteLine("whole road: " + plan.Chunks.Count + " chunks, " + ((plan.Chunks.Count * KeyLod.MeshLevels) + KeyMap.GroupCount) + " meshes of keys, "
                + decks + " of decks, " + ground.Count + " of ground");
            Console.WriteLine("triangles in memory: keys " + keyTriangles + ", strips " + stripTriangles + ", decks " + deckTriangles + ", ground " + groundTriangles
                + "; " + (bytes / 1048576.0).ToString("0.0") + " MB");
            Console.WriteLine("seconds: keys " + keySeconds.ToString("0.00") + ", decks " + deckSeconds.ToString("0.00") + ", ground "
                + (clock.Elapsed.TotalSeconds - keySeconds - deckSeconds).ToString("0.00"));
            CheckView(plan, levels);
        }

        // The most triangles of keys in front of the camera in every area, as in FloorMeshTests.
        private static void CheckView(FloorPlan plan, List<int[]> levels)
        {
            var most = new int[AreaSpace.AreaCount];
            var where = new float[AreaSpace.AreaCount];
            float end = plan.Chunks[plan.Chunks.Count - 1].ToZ;
            for (float z = -14f; z < end; z += 0.5f)
            {
                int sum = 0;
                for (int i = 0; i < levels.Count; i++)
                {
                    int level = plan.Chunks[i].LevelFor(0f, z);
                    sum += plan.Chunks[i].ToZ <= z - CameraBehind || level == KeyLod.Strip ? 0 : levels[i][level];
                }

                if (plan.Map.Space.TryFind(z, out AreaId area) && sum > most[(int)area])
                {
                    most[(int)area] = sum;
                    where[(int)area] = z;
                }
            }

            for (int i = 0; i < most.Length; i++)
            {
                if (most[i] > 0)
                {
                    Console.WriteLine("most triangles of keys in view in " + (AreaId)i + ": " + most[i] + " at z " + where[i]);
                }
            }

            for (int i = 0; i < most.Length; i++)
            {
                Assert.That(most[i], Is.LessThan(i == (int)AreaId.Zone9 ? MostOnTheRamp : MostOnTheRoad), (AreaId)i + " at z " + where[i]);
            }
        }

        private static long BytesOf<T>(MeshLists<T> mesh)
            where T : struct
        {
            return ((long)mesh.Vertices.Count * Marshal.SizeOf(typeof(T))) + (mesh.Triangles.Count * (mesh.Vertices.Count > ushort.MaxValue ? 4L : 2L));
        }

        private static List<MeshLists<SurfaceVertex>> PiecesOf(AreaId area)
        {
            var pieces = new List<MeshLists<SurfaceVertex>>();
            var decks = new DeckMeshBuilder(TestFloor.WholeMap, TestFloor.Palette);
            int count = TestFloor.WholeMap.Space.Has(area) ? decks.PiecesOf(area) : 0;
            for (int i = 0; i < count; i++)
            {
                pieces.Add(decks.Build(area, i));
            }

            return pieces;
        }

        private static List<MeshLists<SurfaceVertex>> GroundPieces()
        {
            var ground = new GroundMeshBuilder(TestFloor.WholeMap.Space, TestFloor.Palette);
            return ground.Pieces().ConvertAll(p => ground.Build(p.x, p.y));
        }

        private static Vector3 At(AreaSpace space, AreaId area, float m, float u)
        {
            space.ToWorld(area, m, u, out float x, out float y, out float z);
            return new Vector3(x, y, z);
        }

        // Counts the edges of the plane in steps of a millimetre and collects the upper edges of the walls. Returns the size of the plane on the map.
        private static float AddFaces(AreaSpace space, AreaId area, MeshLists<SurfaceVertex> mesh, Dictionary<(Vector2Int, Vector2Int), int> edges,
            List<(Vector2 A, Vector2 B)> walls)
        {
            float size = 0f;
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                var corner = new Vector2[3];
                var height = new float[3];
                for (int i = 0; i < 3; i++)
                {
                    Vector3 at = mesh.Vertices[mesh.Triangles[t + i]].Position;
                    space.ToRoad(area, at.x, at.z, out float m, out _);
                    space.ToWorld(area, m, 0f, out _, out float road, out _);
                    corner[i] = new Vector2(at.x, m);
                    height[i] = at.y - road;
                }

                bool plane = true;
                for (int i = 0; i < 3; i++)
                {
                    plane &= Math.Abs(height[i] - DeckMeshBuilder.PlaneHeight) < Near;
                    int next = (i + 1) % 3;
                    if (Math.Abs(height[i] - WallTop) < Near && Math.Abs(height[next] - WallTop) < Near && mesh.Vertices[mesh.Triangles[t + i]].Colour.a == 0)
                    {
                        walls.Add((corner[i], corner[next]));
                    }
                }

                if (!plane)
                {
                    continue;
                }

                size += Math.Abs(((corner[1].x - corner[0].x) * (corner[2].y - corner[0].y)) - ((corner[2].x - corner[0].x) * (corner[1].y - corner[0].y))) / 2f;
                for (int i = 0; i < 3; i++)
                {
                    Vector2Int a = Cell(corner[i]);
                    Vector2Int b = Cell(corner[(i + 1) % 3]);
                    (Vector2Int, Vector2Int) edge = a.x < b.x || (a.x == b.x && a.y < b.y) ? (a, b) : (b, a);
                    edges.TryGetValue(edge, out int count);
                    edges[edge] = count + 1;
                }
            }

            return size;
        }

        private static Vector2Int Cell(Vector2 at)
        {
            return new Vector2Int((int)Math.Round(at.x * 500f), (int)Math.Round(at.y * 500f));
        }

        private static Vector2 Point(Vector2Int cell)
        {
            return new Vector2(cell.x / 500f, cell.y / 500f);
        }

        private static bool IsGround(AreaData zone, Vector2 at)
        {
            if (at.y < 0f || at.y > zone.length || AreaParts.Fades(zone, at.y))
            {
                return false;
            }

            PartRow row = AreaParts.RowAt(zone, at.y);
            return -at.x < row.Left && -at.x > row.Right;
        }

        private static bool InLaneSeam(AreaData zone, Vector2 at)
        {
            PartRow row = AreaParts.RowAt(zone, at.y);
            if (!IsGround(zone, at) || !row.InLanes)
            {
                return false;
            }

            float lane = row.Part.width / row.Part.lanes;
            float line = (row.Left + at.x) / lane;
            double nearest = Math.Round(line);
            return nearest > 0 && nearest < row.Part.lanes && Math.Abs(line - nearest) * lane < row.Part.seam / 2f;
        }

        private static bool HasWall(List<(Vector2 A, Vector2 B)> walls, Vector2 a, Vector2 b)
        {
            const float Reach = 0.01f;
            foreach ((Vector2 from, Vector2 to) in walls)
            {
                bool x = Math.Min(from.x, to.x) <= Math.Min(a.x, b.x) + Reach && Math.Max(from.x, to.x) >= Math.Max(a.x, b.x) - Reach;
                bool m = Math.Min(from.y, to.y) <= Math.Min(a.y, b.y) + Reach && Math.Max(from.y, to.y) >= Math.Max(a.y, b.y) - Reach;
                bool line = (from - to).x == 0f || Math.Abs((from - to).y) < Reach;
                if (x && m && line)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool Covers(List<MeshLists<SurfaceVertex>> meshes, Vector3 at)
        {
            return Highest(meshes, at) > float.MinValue;
        }

        /// <summary>Height of the uppermost triangle above or below a place.</summary>
        /// <param name="meshes">Meshes in world space.</param>
        /// <param name="at">The place; its height does not matter.</param>
        /// <returns>World Y, or the lowest number when there is no triangle.</returns>
        internal static float Highest(List<MeshLists<SurfaceVertex>> meshes, Vector3 at)
        {
            float highest = float.MinValue;
            foreach (MeshLists<SurfaceVertex> mesh in meshes)
            {
                for (int t = 0; t < mesh.Triangles.Count; t += 3)
                {
                    Vector3 a = mesh.Vertices[mesh.Triangles[t]].Position;
                    Vector3 b = mesh.Vertices[mesh.Triangles[t + 1]].Position;
                    Vector3 c = mesh.Vertices[mesh.Triangles[t + 2]].Position;
                    float whole = ((b.x - a.x) * (c.z - a.z)) - ((c.x - a.x) * (b.z - a.z));
                    if (Math.Abs(whole) < 1e-6f)
                    {
                        continue;
                    }

                    float toB = (((at.x - a.x) * (c.z - a.z)) - ((c.x - a.x) * (at.z - a.z))) / whole;
                    float toC = (((b.x - a.x) * (at.z - a.z)) - ((at.x - a.x) * (b.z - a.z))) / whole;
                    if (toB >= 0f && toC >= 0f && toB + toC <= 1f)
                    {
                        highest = Math.Max(highest, a.y + ((b.y - a.y) * toB) + ((c.y - a.y) * toC));
                    }
                }
            }

            return highest;
        }
    }
}
