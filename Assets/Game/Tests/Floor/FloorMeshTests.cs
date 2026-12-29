using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>B1 and the meshes of the floor, as plain numbers. No engine: only Vector3 and Color32 are used.</summary>
    public sealed class FloorMeshTests
    {
        private const float CameraBehind = 9f;

        // Part of the light trays in a key mesh.
        private const int TrayPart = 5;
        private const int MostInFirstPicture = 32000, MostInTheHall = 46000, MostOnTheRoad = 42000;

        /// <summary>Every shape has its number of triangles: 20 more than the plan for a cap, because three points made its round corners look cut off.</summary>
        /// <param name="id">Name of the shape.</param>
        /// <param name="triangles">Triangles.</param>
        [TestCase("cap", 100)]
        [TestCase("bar", 108)]
        [TestCase("gobar", 116)]
        [TestCase("bank", 168)]
        [TestCase("cap-far", 22)]
        public void ShapesHaveTheirTriangles(string id, int triangles)
        {
            KeycapTemplate shape = Array.Find(TestFloor.Caps.templates, t => t.id == id);
            Assert.That(shape, Is.Not.Null);
            Assert.That(shape.triangles.Length / 3, Is.EqualTo(triangles));
        }

        /// <summary>The structs have the size that the vertex layout names, or the graphics card reads nonsense.</summary>
        [Test]
        public void VerticesHaveTheirSize()
        {
            Assert.That(Marshal.SizeOf(typeof(KeyVertex)), Is.EqualTo(28));
            Assert.That(Marshal.SizeOf(typeof(SurfaceVertex)), Is.EqualTo(20));
            Assert.That(Marshal.SizeOf(typeof(CardVertex)), Is.EqualTo(24));
        }

        /// <summary>Every key is in exactly one chunk, and a chunk has all its keys in each detail and in the strip.</summary>
        [Test]
        public void ChunksHoldEveryKeyOnce()
        {
            var seen = new HashSet<int>();
            foreach (FloorPlan.Chunk chunk in TestFloor.Plan.Chunks)
            {
                Assert.That(chunk.ToZ, Is.GreaterThan(chunk.FromZ));
                foreach (int index in chunk.Keys)
                {
                    Assert.That(seen.Add(TestFloor.Map.KeyOf(chunk.Area, index)));
                }
            }

            int all = 0;
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                all += TestFloor.Map.CountOf((AreaId)i);
            }

            Assert.That(seen.Count, Is.EqualTo(all));
        }

        /// <summary>Faces look up or outwards: no triangle of a cap, a seam or the strip looks down, and none has no area.</summary>
        [Test]
        public void NothingLooksDown()
        {
            foreach (FloorPlan.Chunk chunk in TestFloor.Plan.Chunks)
            {
                for (int level = 0; level < KeyLod.MeshLevels; level++)
                {
                    CheckFaces(TestFloor.Plan.Build(chunk, level), chunk.Area + " " + chunk.FromM + " level " + level);
                }
            }

            for (int group = 0; group < KeyMap.GroupCount; group++)
            {
                CheckFaces(TestFloor.Plan.BuildStrip(group, new List<int>()), "strip " + group);
            }
        }

        /// <summary>
        /// Piled snow closes the seams: the rings of two neighbours meet in the same points of the middle of the seam. There they have the
        /// same height and overlap by a few millimetres. A ring alone at a place lies at the edge of a deck.
        /// </summary>
        [Test]
        public void SeamsShowNoCrack()
        {
            int shared = 0;
            int total = 0;
            foreach (AreaId area in new[] { AreaId.Zone1, AreaId.Zone2, AreaId.Plaza1 })
            {
                var place = new Dictionary<int, Vector3>();
                var owner = new Dictionary<int, int>();
                foreach (FloorPlan.Chunk chunk in TestFloor.Plan.Chunks)
                {
                    if (chunk.Area != area)
                    {
                        continue;
                    }

                    foreach (KeyVertex v in TestFloor.Plan.Build(chunk, KeyLod.Close).Vertices)
                    {
                        // The outer points of a ring have alpha 0 and the part "snow in the seam".
                        if (v.Colour.a != 0 || v.Part != Half(4f))
                        {
                            continue;
                        }

                        // The legend coordinates of snow name the point where both rings meet.
                        int point = (v.LocalX << 16) + v.LocalZ;
                        Vector3 at = v.Position + new Vector3(0f, 0f, chunk.FromM);
                        bool open = Math.Abs(v.Position.y - SnowShape.SeamLine) < 1e-4f;
                        if (open)
                        {
                            continue;
                        }

                        if (place.TryGetValue(point, out Vector3 other) && owner[point] != v.Slot)
                        {
                            Assert.That(at.y, Is.EqualTo(other.y).Within(0.002f), area + " at " + at);
                            Assert.That(new Vector2(at.x - other.x, at.z - other.z).magnitude, Is.LessThan(0.013f), area + " at " + at);
                            shared++;
                        }

                        total++;
                        place[point] = at;
                        owner[point] = v.Slot;
                    }
                }
            }

            Assert.That(shared, Is.GreaterThan(1000), "places " + total);
        }

        /// <summary>
        /// The picture of a belt slides by a row and then goes on from the row behind it: point for point both have to be the same, or the snow
        /// round every key jumps several times a second. The first and the last row lie under a comb.
        /// </summary>
        /// <param name="level">Detail of the mesh.</param>
        [TestCase(KeyLod.Close)]
        [TestCase(KeyLod.Near)]
        [TestCase(KeyLod.Middle)]
        public void AllRowsOfABeltLookAlike(int level)
        {
            FloorPlan plan = TestFloor.WholePlan;
            KeyBelts belts = TestFloor.WholeMap.BeltsOf(AreaId.Zone6);
            var points = new Dictionary<int, List<KeyVertex>>();
            foreach (FloorPlan.Chunk chunk in plan.Chunks)
            {
                foreach (KeyVertex vertex in chunk.Area == AreaId.Zone6 ? plan.Build(chunk, level).Vertices : new List<KeyVertex>())
                {
                    KeyVertex v = vertex;
                    v.Position += new Vector3(0f, 0f, chunk.FromM);
                    int slot = (int)Mathf.HalfToFloat(v.Slot);
                    if (!points.TryGetValue(slot, out List<KeyVertex> own))
                    {
                        points[slot] = own = new List<KeyVertex>();
                    }

                    own.Add(v);
                }
            }

            int row = belts.Lanes * 2;
            for (int block = 0; block < belts.Blocks; block++)
            {
                int first = KeyMap.SlotOf(TestFloor.WholeMap.KeyOf(AreaId.Zone6, belts.FirstOf(block, out int rows)));
                for (int k = first + row; k < first + ((rows - 2) * row); k++)
                {
                    List<KeyVertex> here = points[k];
                    List<KeyVertex> next = points[k + row];
                    Assert.That(next.Count, Is.EqualTo(here.Count));
                    for (int i = 0; i < here.Count; i++)
                    {
                        Vector3 way = next[i].Position - here[i].Position - new Vector3(0f, 0f, KeyBelts.Pitch);
                        Assert.That(way.magnitude, Is.LessThan(1e-3f), "block " + block + ", key " + k + ", point " + i);
                        Assert.That(next[i].Colour, Is.EqualTo(here[i].Colour), "block " + block + ", key " + k + ", point " + i);
                    }
                }
            }
        }

        /// <summary>
        /// Every piece of the floor is drawn once, wherever Tavi stands. The far strip is one range that runs from the first far piece to
        /// the end of the road, so no piece behind it may be drawn in detail: the strip would lie over its letters, its glow and its snow.
        /// </summary>
        /// <param name="x">World X of the runner: in the middle, and near both edges of the hall.</param>
        [TestCase(0f)]
        [TestCase(-13f)]
        [TestCase(13f)]
        public void TheFarStripNeverLiesOverDetailedKeys(float x)
        {
            IReadOnlyList<FloorPlan.Chunk> chunks = TestFloor.Plan.Chunks;
            float end = chunks[chunks.Count - 1].ToZ;
            int withStrip = 0;
            for (float z = -14f; z < end; z += 0.5f)
            {
                int first = 0;
                while (first < chunks.Count && chunks[first].LevelFor(x, z) != KeyLod.Strip)
                {
                    first++;
                }

                withStrip += first < chunks.Count ? 1 : 0;
                for (int i = first; i < chunks.Count; i++)
                {
                    Assert.That(chunks[i].FromZ, Is.GreaterThan(z), "the strip starts behind the runner at z " + z);
                    Assert.That(chunks[i].LevelFor(x, z), Is.EqualTo(KeyLod.Strip), "piece " + i + " of " + chunks[i].Area + " is drawn twice at z " + z);
                }
            }

            Assert.That(withStrip, Is.GreaterThan(100), "the far strip was not looked at");
        }

        /// <summary>
        /// The most triangles of keys in front of the camera, wherever Tavi stands. The plan estimated 26,208 for the hall and
        /// 23,850 for zone 2. Rounder caps and uneven snow in the seams cost more; the scene as a whole may have 120,000, and
        /// characters, props, ground and interface need about 80,000 of them in the yard.
        /// </summary>
        [Test]
        public void TrianglesInViewStayBelowTheLimit()
        {
            var triangles = new List<int[]>();
            foreach (FloorPlan.Chunk chunk in TestFloor.Plan.Chunks)
            {
                var one = new int[KeyLod.MeshLevels];
                for (int level = 0; level < one.Length; level++)
                {
                    one[level] = TestFloor.Plan.Build(chunk, level).TriangleCount;
                }

                Assert.That(one[KeyLod.Close], Is.GreaterThan(one[KeyLod.Near]));
                Assert.That(one[KeyLod.Near], Is.GreaterThan(2 * one[KeyLod.Middle]));
                triangles.Add(one);
            }

            int most = 0;
            float where = 0f;
            float end = TestFloor.Plan.Chunks[TestFloor.Plan.Chunks.Count - 1].ToZ;
            for (float z = -14f; z < end; z += 0.5f)
            {
                int sum = 0;
                for (int i = 0; i < triangles.Count; i++)
                {
                    FloorPlan.Chunk chunk = TestFloor.Plan.Chunks[i];
                    int level = chunk.LevelFor(0f, z);
                    bool inView = chunk.ToZ > z - CameraBehind;
                    sum += !inView || level == KeyLod.Strip ? 0 : triangles[i][level];
                }

                if (sum > most)
                {
                    most = sum;
                    where = z;
                }
            }

            Console.WriteLine("most triangles of keys in view: " + most + " at z " + where);
            Assert.That(most, Is.LessThan(MostOnTheRoad), "at z " + where);

            // The hall holds the whole crew, the rings and the stands as well, so its floor has less to spend, above all in the first picture.
            int hall = 0;
            for (float x = -16f; x <= 16f; x += 1f)
            {
                for (float z = -14f; z <= 24f; z += 1f)
                {
                    hall = Math.Max(hall, InTheHall(triangles, x, z));
                }
            }

            int first = InTheHall(triangles, 0f, 0f);
            Console.WriteLine("triangles of keys in the first picture: " + first + ", anywhere in the hall at most " + hall);
            Assert.That(first, Is.LessThan(MostInFirstPicture));
            Assert.That(hall, Is.LessThan(MostInTheHall));
        }

        private static int InTheHall(List<int[]> triangles, float x, float z)
        {
            int sum = 0;
            for (int i = 0; i < triangles.Count; i++)
            {
                FloorPlan.Chunk chunk = TestFloor.Plan.Chunks[i];
                int level = chunk.LevelFor(x, z);
                sum += chunk.ToZ > z - CameraBehind && level != KeyLod.Strip ? triangles[i][level] : 0;
            }

            return sum;
        }

        /// <summary>The decks and the ground are there for every built area and stay small.</summary>
        [Test]
        public void DecksAndGroundStaySmall()
        {
            var decks = new DeckMeshBuilder(TestFloor.Map, TestFloor.Palette);
            int sum = 0;
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                if (TestFloor.Map.Space.Has((AreaId)i))
                {
                    int one = decks.Build((AreaId)i).TriangleCount;
                    Assert.That(one, Is.InRange(200, 4000), ((AreaId)i).ToString());
                    sum += one;
                }
            }

            var ground = new GroundMeshBuilder(TestFloor.Map.Space, TestFloor.Palette);
            List<Vector2> pieces = ground.Pieces();
            int most = 0;
            foreach (Vector2 piece in pieces)
            {
                most = Math.Max(most, ground.Build(piece.x, piece.y).TriangleCount);
            }

            Console.WriteLine("decks " + sum + ", largest piece of ground " + most + " of " + pieces.Count);
            Assert.That(most, Is.LessThan(6000));
        }

        /// <summary>Every face of a deck, its sides, its foot and its snow is turned the way its light says; the other way it would be a hole.</summary>
        [Test]
        public void DeckFacesLookWhereTheirLightDoes()
        {
            var decks = new DeckMeshBuilder(TestFloor.Map, TestFloor.Palette);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                if (!TestFloor.Map.Space.Has((AreaId)i))
                {
                    continue;
                }

                CheckLight(decks.Build((AreaId)i), ((AreaId)i).ToString());
            }
        }

        /// <summary>Fails when a triangle is turned away from its light.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="label">Its name in the message.</param>
        internal static void CheckLight(MeshLists<SurfaceVertex> mesh, string label)
        {
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                SurfaceVertex a = mesh.Vertices[mesh.Triangles[t]];
                SurfaceVertex b = mesh.Vertices[mesh.Triangles[t + 1]];
                SurfaceVertex c = mesh.Vertices[mesh.Triangles[t + 2]];
                Vector3 face = Vector3.Cross(b.Position - a.Position, c.Position - a.Position);
                var light = new Vector3(a.NormalX + b.NormalX + c.NormalX, a.NormalY + b.NormalY + c.NormalY, a.NormalZ + b.NormalZ + c.NormalZ);
                if (face.magnitude > 1e-5f && Vector3.Dot(face, light) <= 0f)
                {
                    Assert.Fail(label + ": triangle " + (t / 3) + " at " + a.Position + " looks " + face + ", its light " + light);
                }
            }
        }

        /// <summary>
        /// An island is a slab of about one metre on a foot that goes into the powder: below the slab there is nothing at its corners.
        /// </summary>
        [Test]
        public void AnIslandIsASlabOnAFoot()
        {
            AreaData zone = TestFloor.Map.Space.Data(AreaId.Zone1);
            MeshLists<SurfaceVertex> mesh = new DeckMeshBuilder(TestFloor.Map, TestFloor.Palette).Build(AreaId.Zone1);
            float deepest = 0f;
            foreach (SurfaceVertex vertex in mesh.Vertices)
            {
                deepest = Math.Min(deepest, vertex.Position.y);
                if (vertex.Position.y < -1.2f)
                {
                    float m = vertex.Position.z - zone.originZ;
                    IslandData island = Array.Find(zone.islands, i => m >= i.m[0] && m <= i.m[1]);
                    Assert.That(island, Is.Not.Null, "a foot stands in a gap at " + vertex.Position);
                    Assert.That(m, Is.InRange(island.m[0] + 5f, island.m[1] - 5f), "the foot of island " + island.id);
                }
            }

            Assert.That(deepest, Is.LessThan(-zone.basinDepth - 0.5f), "the feet end in the snow and not above it");
        }

        /// <summary>The Bank pad stays on top of the snow around it, also when the runner has pressed it down.</summary>
        [Test]
        public void SnowStaysUnderTheSunkenBankPad()
        {
            AreaData plaza = TestFloor.Map.Space.Data(AreaId.Plaza1);
            TestFloor.Map.Space.ToWorld(AreaId.Plaza1, plaza.bank.m, plaza.bank.u, out float x, out float y, out float z);
            MeshLists<SurfaceVertex> mesh = new DeckMeshBuilder(TestFloor.Map, TestFloor.Palette).Build(AreaId.Plaza1);
            const int Steps = 8;
            int found = 0;
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[t]].Position;
                Vector3 b = mesh.Vertices[mesh.Triangles[t + 1]].Position;
                Vector3 c = mesh.Vertices[mesh.Triangles[t + 2]].Position;
                for (int i = 0; i <= Steps; i++)
                {
                    for (int j = 0; j <= Steps - i; j++)
                    {
                        Vector3 p = a + ((b - a) * (i / (float)Steps)) + ((c - a) * (j / (float)Steps));
                        float away = Mathf.Sqrt(((p.x - x) * (p.x - x)) + ((p.z - z) * (p.z - z)));
                        if (away < plaza.bank.diameter / 2f)
                        {
                            found++;
                            Assert.That(p.y - y, Is.LessThan(-KeyFloor.BankDepth - 0.01f), "snow at " + p + ", " + away + " m from the middle of the pad");
                        }
                    }
                }
            }

            Assert.That(found, Is.GreaterThan(100), "points of the snow under the pad");
        }

        /// <summary>
        /// The snow under the keys follows the fold at the foot of the ramp and the one at its crest: it neither lies on top of them nor
        /// leaves them in the air.
        /// </summary>
        [Test]
        public void TheSnowFollowsTheFoldsOfTheRamp()
        {
            AreaSpace space = TestFloor.Map.Space;
            AreaData hill = space.Data(AreaId.Zone3);
            float inside = (hill.width / 2f) - 0.5f;
            MeshLists<SurfaceVertex> mesh = new DeckMeshBuilder(TestFloor.Map, TestFloor.Palette).Build(AreaId.Zone3);
            const int Steps = 16;
            int found = 0;
            for (int t = 0; t < mesh.Triangles.Count; t += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[t]].Position;
                Vector3 b = mesh.Vertices[mesh.Triangles[t + 1]].Position;
                Vector3 c = mesh.Vertices[mesh.Triangles[t + 2]].Position;
                for (int i = 0; i <= Steps; i++)
                {
                    for (int j = 0; j <= Steps - i; j++)
                    {
                        Vector3 p = a + ((b - a) * (i / (float)Steps)) + ((c - a) * (j / (float)Steps));
                        space.ToRoad(AreaId.Zone3, p.x, p.z, out float m, out _);
                        bool near = Math.Abs(m - hill.ramp.from) < 4f || Math.Abs(m - hill.ramp.to) < 4f;
                        if (!near || Math.Abs(p.x) > inside)
                        {
                            continue;
                        }

                        found++;
                        space.ToWorld(AreaId.Zone3, m, 0f, out _, out float road, out _);
                        Assert.That(p.y - road, Is.InRange(-0.2f, -0.1f), "metres above the tops of the keys, at m " + m + ", x " + p.x);
                    }
                }
            }

            Assert.That(found, Is.GreaterThan(1000), "points of the snow at the two folds");
        }

        private static ushort Half(float value)
        {
            // Small whole numbers only: 4 is 0x4400.
            return value == 4f ? (ushort)0x4400 : throw new ArgumentOutOfRangeException(nameof(value));
        }

        /// <summary>Fails when a triangle of keys looks down or has no area. A light tray has sides and an underside: its faces look where their normals do.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="label">Its name in the message.</param>
        internal static void CheckFaces(MeshLists<KeyVertex> mesh, string label)
        {
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                Vector3 a = mesh.Vertices[mesh.Triangles[i]].Position;
                Vector3 b = mesh.Vertices[mesh.Triangles[i + 1]].Position;
                Vector3 c = mesh.Vertices[mesh.Triangles[i + 2]].Position;
                Vector3 face = Vector3.Cross(b - a, c - a);
                KeyVertex first = mesh.Vertices[mesh.Triangles[i]];
                bool tray = (int)WholeRoadTests.FromHalf(first.Part) % KeyMeshBuilder.FarPart == TrayPart;
                float looks = tray ? Vector3.Dot(face, new Vector3(first.NormalX, first.NormalY, first.NormalZ) / 127f) - (0.5f * face.magnitude) : face.y + (0.02f * face.magnitude);
                if (face.magnitude < 1e-7f || looks < 0f)
                {
                    Assert.Fail(label + ": triangle " + (i / 3) + " " + a + " " + b + " " + c + " looks " + face);
                }
            }
        }
    }
}
