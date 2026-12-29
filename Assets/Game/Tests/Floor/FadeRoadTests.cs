using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>What carries the keys of the road that falls away: trays, lips round the holes and lamps; and the strip beside that road. No engine.</summary>
    public sealed class FadeRoadTests
    {
        private const int Tray = 5, FlatSeam = 12;

        private static KeyMap Map => TestFloor.WholeMap;

        private static AreaData Bridge => Map.Space.Data(AreaId.Zone7);

        /// <summary>A white lip hangs over every hole from the rows before and behind it, as far as those have ground there, and nowhere else.</summary>
        /// <param name="level">Detail of the mesh.</param>
        [TestCase(KeyLod.Close)]
        [TestCase(KeyLod.Middle)]
        public void ALipRunsAlongTheEndsOfEveryHole(int level)
        {
            Color32 white = TestFloor.Palette.Colour("white");
            List<Face> lips = Faces(level).FindAll(face => Same(face.Colour, white) && face.X1 - face.X0 > 0.5f && face.Z1 - face.Z0 < 0.5f);
            int wanted = 0;
            foreach (PartRow row in AreaParts.RowsOf(Bridge))
            {
                if (row.Letter != 'p' && row.Letter != 'q')
                {
                    continue;
                }

                // World X of the hole.
                float from = row.Letter == 'p' ? -row.Left - 2f : -row.Right;
                foreach (float border in new[] { row.Near, row.Far })
                {
                    PartRow next = AreaParts.RowAt(Bridge, border == row.Near ? row.Near - 1f : row.Far + 1f);
                    float left = Math.Max(from, -next.Left);
                    float right = Math.Min(from + 2f, -next.Right);
                    if (right - left < 1f)
                    {
                        continue;
                    }

                    wanted++;
                    Face lip = lips.Find(face => Math.Abs(face.Z0 - border) < 0.2f && Math.Abs(face.Z1 - border) < 0.2f && face.X0 < right && face.X1 > left);
                    Assert.That(lip, Is.Not.Null, "no lip at m " + border);
                    Assert.That(lip.X0, Is.LessThan(left + 0.2f), "m " + border);
                    Assert.That(lip.X1, Is.GreaterThan(right - 0.2f), "m " + border);
                    Assert.That(border == row.Near ? lip.Z0 : -lip.Z1, Is.GreaterThan(border == row.Near ? border : -border), "it hangs over the hole, beside the snow of the seam, m " + border);
                }
            }

            Assert.That(wanted, Is.EqualTo(6), "ends of holes");
            Assert.That(lips.Count, Is.EqualTo(wanted), "lips");
        }

        /// <summary>No two faces of light lie in one another at one height, or they would flicker.</summary>
        /// <param name="level">Detail of the mesh.</param>
        [TestCase(KeyLod.Close)]
        [TestCase(KeyLod.Middle)]
        public void NoLightLiesInAnother(int level)
        {
            List<Face> faces = Faces(level);
            Assert.That(faces.Count, Is.GreaterThan(250));
            for (int i = 0; i < faces.Count; i++)
            {
                for (int k = i + 1; k < faces.Count; k++)
                {
                    float wide = Math.Min(faces[i].X1, faces[k].X1) - Math.Max(faces[i].X0, faces[k].X0);
                    float deep = Math.Min(faces[i].Z1, faces[k].Z1) - Math.Max(faces[i].Z0, faces[k].Z0);
                    bool together = wide > 0.002f && deep > 0.002f && Math.Abs(faces[i].Y - faces[k].Y) < 0.005f;
                    Assert.That(together, Is.False, "two faces at m " + faces[i].Z0 + ", x " + faces[i].X0);
                }
            }
        }

        /// <summary>The runner sees keys tip over behind him in the middle detail: there too a tray has a front, a back and an underside.</summary>
        /// <param name="level">Detail of the mesh.</param>
        [TestCase(KeyLod.Close)]
        [TestCase(KeyLod.Near)]
        [TestCase(KeyLod.Middle)]
        public void ATrayIsShutWhereItIsSeen(int level)
        {
            var seen = new Dictionary<int, int>();
            Each(level, (mesh, chunk) =>
            {
                for (int i = 0; i < mesh.Triangles.Count; i += 3)
                {
                    KeyVertex v = mesh.Vertices[mesh.Triangles[i]];
                    if ((int)WholeRoadTests.FromHalf(v.Part) != Tray)
                    {
                        continue;
                    }

                    int key = (int)WholeRoadTests.FromHalf(v.Slot);
                    seen.TryGetValue(key, out int sides);
                    seen[key] = sides | (v.NormalZ == -127 ? 1 : v.NormalZ == 127 ? 2 : v.NormalY == -127 ? 4 : 0);
                }
            });

            KeyData keys = Map.KeysOf(AreaId.Zone7);
            for (int k = 0; k < keys.count; k++)
            {
                bool fades = AreaParts.Fades(Bridge, keys.m[k]);
                Assert.That(seen.TryGetValue(k, out int sides), Is.EqualTo(fades), "key " + k);
                Assert.That(sides, Is.EqualTo(fades ? 7 : 0), "key " + k + " at m " + keys.m[k]);
            }
        }

        /// <summary>A lamp stands on both sides of every fourth row, but not over a hole.</summary>
        /// <param name="level">Detail of the mesh.</param>
        [TestCase(KeyLod.Close)]
        [TestCase(KeyLod.Middle)]
        public void LampsStandAtEveryFourthRow(int level)
        {
            int lamps = 0;
            Each(level, (mesh, chunk) => lamps += LampsOf(mesh));
            int wanted = 0;
            foreach (PartRow row in AreaParts.RowsOf(Bridge))
            {
                bool has = AreaParts.Fades(Bridge, row.Near) && (int)Math.Round(row.Near / AreaParts.RowDepth) % 4 == 2;
                wanted += !has ? 0 : row.Letter == 'p' || row.Letter == 'q' ? 1 : 2;
            }

            Assert.That(lamps, Is.EqualTo(wanted));
            Assert.That(wanted, Is.GreaterThan(50));
        }

        /// <summary>
        /// A key tips over its own middle and shrinks towards it, and its mesh lies among those of its neighbours: so every point names its way to
        /// that middle, along the road in the normal and across it in the legend coordinates, and a flat seam in its normal.
        /// </summary>
        /// <param name="level">Detail of the mesh.</param>
        [TestCase(KeyLod.Close)]
        [TestCase(KeyLod.Near)]
        [TestCase(KeyLod.Middle)]
        public void EveryPointKnowsTheMiddleOfItsKey(int level)
        {
            KeyData keys = Map.KeysOf(AreaId.Zone7);
            int points = 0;
            Each(level, (mesh, chunk) =>
            {
                foreach (KeyVertex v in mesh.Vertices)
                {
                    int k = (int)WholeRoadTests.FromHalf(v.Slot);
                    if (!AreaParts.Fades(Bridge, keys.m[k]))
                    {
                        continue;
                    }

                    points++;
                    bool flat = (int)WholeRoadTests.FromHalf(v.Part) == FlatSeam;
                    float across = flat ? v.NormalX / 127f * 1.62f : WholeRoadTests.FromHalf(v.LocalX);
                    float along = v.NormalW / 127f * 1.27f;
                    Assert.That(across, Is.EqualTo(v.Position.x + keys.u[k]).Within(flat ? 0.007f : 0.002f), "across, key " + k + ", part " + WholeRoadTests.FromHalf(v.Part));
                    Assert.That(along, Is.EqualTo(v.Position.z + chunk.FromM - keys.m[k]).Within(0.006f), "along, key " + k + ", part " + WholeRoadTests.FromHalf(v.Part));
                }
            });

            Assert.That(points, Is.GreaterThan(10000));
        }

        /// <summary>The strip hangs in the open sky: far above any snow, with no prop in it or right under it, and out of reach from the road.</summary>
        [Test]
        public void TheStripHangsInTheOpenSky()
        {
            AreaSpace space = Map.Space;
            var ground = new GroundMeshBuilder(space, TestFloor.Palette);
            Town town = AreaReader.ReadFile<Town>("Art/backdrop.json");
            Assert.That(town.objects.Length, Is.GreaterThan(100));
            for (int row = 0; row < FadeStrip.Rows; row++)
            {
                float m = FadeStrip.FromM + ((row + 0.5f) * FadeStrip.RowDepth);
                space.ToWorld(AreaId.Zone7, m, FadeStrip.SideU, out float x, out float y, out float z);
                for (int side = -1; side <= 1; side++)
                {
                    float snow = ground.Height(x + (side * 0.5f * FadeStrip.Width), z);
                    Assert.That(y - snow, Is.GreaterThan(8f), "metres over the snow, row " + row);
                }

                foreach (Thing thing in town.objects)
                {
                    bool near = thing.follow == 0 && Math.Abs(thing.x - x) < 5f && Math.Abs(thing.z - z) < 4f && Math.Abs(thing.y - y) < 10f;
                    Assert.That(near, Is.False, thing.model + " at x " + thing.x + ", z " + thing.z + ", row " + row);
                }

                Assert.That(AreaParts.RowAt(Bridge, m).Right - FadeStrip.SideU - (0.5f * FadeStrip.Width), Is.GreaterThan(5f), "metres from the road, row " + row);
            }
        }

        /// <summary>
        /// The houses beside the bridge hang in the air. They stand far off, and as long as the fog leaves half of their colour a cloud lies before
        /// the foot of their walls. The eye of the camera counts, not the way it looks: in a fall it stays up here and only looks down.
        /// </summary>
        [Test]
        public void NoHouseBesideTheBridgeShowsItsFoot()
        {
            const float Clear = 125f, Free = 100f, WallsBelow = 3f;
            Town town = AreaReader.ReadFile<Town>("Art/backdrop.json");
            Thing[] near = Array.FindAll(town.objects, thing => thing.area == "zone7" || thing.area == "plaza7" || thing.area == "zone8");
            Thing[] houses = Array.FindAll(near, thing => thing.model.Contains("city"));
            Thing[] clouds = Array.FindAll(near, thing => thing.model == "prop-cloud-b");
            Assert.That(houses.Length, Is.GreaterThan(40));
            for (float m = 0f; m < Bridge.length; m += 10f)
            {
                Map.Space.ToWorld(AreaId.Zone7, m, 0f, out float x, out float y, out float z);

                // CameraRules: behind him at 6 and at 24 m/s, one step back as in every zone where the danger comes from behind, and on both of his sides.
                foreach (Vector3 eye in new[]
                {
                    new Vector3(x, y + 4.2f, z - 8.5f), new Vector3(x, y + 4.8f, z - 10.5f), new Vector3(x - 10.5f, y + 4.8f, z), new Vector3(x + 10.5f, y + 4.8f, z)
                })
                {
                    foreach (Thing house in houses)
                    {
                        string what = house.model + " at x " + house.x + ", z " + house.z + ", from m " + m;
                        var foot = new Vector3(house.x, house.y - (WallsBelow * house.scale), house.z);
                        Assert.That(Math.Abs(house.x - x), Is.GreaterThan(Free), what);
                        double away = Math.Sqrt(((foot.x - eye.x) * (foot.x - eye.x)) + ((foot.z - eye.z) * (foot.z - eye.z)));
                        Assert.That(away > Clear || Array.Exists(clouds, cloud => Hides(cloud, eye, foot)), Is.True, "the foot is in the open: " + what);
                    }
                }
            }
        }

        /// <summary>The strip is two straight columns of equal keys with a line of light on its outer sides and all of its lamps.</summary>
        [Test]
        public void TheStripHasStraightEdges()
        {
            AreaData area = FadeStrip.AreaOf(Bridge);
            KeyData keys = FadeStrip.KeysOf(Map.KeysOf(AreaId.Zone7));
            var builder = new KeyMeshBuilder(TestFloor.Caps, TestFloor.Palette);
            var mesh = new MeshLists<KeyVertex>();
            Assert.That(keys.count, Is.EqualTo(FadeStrip.Rows * 2));
            for (int i = 0; i < keys.count; i++)
            {
                bool left = i % 2 == 0;
                Assert.That(keys.u[i] + (left ? keys.halfU[i] : -keys.halfU[i]), Is.EqualTo(left ? 2f : -2f).Within(1e-4f), "outer edge, key " + i);
                Assert.That(keys.u[i] - (left ? keys.halfU[i] : -keys.halfU[i]), Is.EqualTo(left ? 0.12f : -0.12f).Within(1e-4f), "inner edge, key " + i);
                Assert.That(KeyEdges.Of(area, keys, i) & (KeySides.Left | KeySides.Right), Is.EqualTo(left ? KeySides.Left : KeySides.Right), "key " + i);
                var place = new KeyMeshBuilder.Place(area, keys, i, i, KeyLook.Of(area, keys, i), null);
                int first = mesh.Vertices.Count;
                builder.AddCap(mesh, place, false, 0f);
                builder.AddSeam(mesh, place, 0f, false);
                builder.AddTray(mesh, place, first, false, 0f);
            }

            FloorMeshTests.CheckFaces(mesh, "strip");
            Assert.That(LampsOf(mesh), Is.EqualTo(8), "lamps");
        }

        // Whether the line of sight goes through the inner part of the box round prop-cloud-b: 20.7 m wide, 8.4 m deep, from 1.2 m below its pivot to 3.5 m above it.
        private static bool Hides(Thing cloud, Vector3 eye, Vector3 foot)
        {
            const float HalfWide = 9.3f, HalfDeep = 3.4f, Low = -0.76f, High = 2.59f;
            double turn = cloud.turn * Math.PI / 180.0, from = 0.0, to = 1.0;
            float cos = (float)Math.Cos(turn), sin = (float)Math.Sin(turn);
            float x0 = eye.x - cloud.x, z0 = eye.z - cloud.z, x1 = foot.x - cloud.x, z1 = foot.z - cloud.z;
            foreach ((float a, float b, float low, float high) in new[]
            {
                ((x0 * cos) - (z0 * sin), (x1 * cos) - (z1 * sin), -HalfWide, HalfWide), ((x0 * sin) + (z0 * cos), (x1 * sin) + (z1 * cos), -HalfDeep, HalfDeep),
                (eye.y - cloud.y, foot.y - cloud.y, Low, High)
            })
            {
                double enters = ((low * cloud.scale) - a) / (b - a), leaves = ((high * cloud.scale) - a) / (b - a);
                from = Math.Max(from, Math.Min(enters, leaves));
                to = Math.Min(to, Math.Max(enters, leaves));
            }

            return from < to;
        }

        private static void Each(int level, Action<MeshLists<KeyVertex>, FloorPlan.Chunk> look)
        {
            foreach (FloorPlan.Chunk chunk in TestFloor.WholePlan.Chunks)
            {
                if (chunk.Area == AreaId.Zone7)
                {
                    look(TestFloor.WholePlan.Build(chunk, level), chunk);
                }
            }
        }

        // All level faces of the trays that look up, in metres along the zone.
        private static List<Face> Faces(int level)
        {
            var faces = new List<Face>();
            Each(level, (mesh, chunk) =>
            {
                for (int i = 0; i < mesh.Triangles.Count; i += 3)
                {
                    KeyVertex a = mesh.Vertices[mesh.Triangles[i]];
                    KeyVertex b = mesh.Vertices[mesh.Triangles[i + 1]];
                    KeyVertex c = mesh.Vertices[mesh.Triangles[i + 2]];
                    if ((int)WholeRoadTests.FromHalf(a.Part) != Tray || a.NormalY != 127 || b.NormalY != 127 || c.NormalY != 127)
                    {
                        continue;
                    }

                    // Two triangles are one face.
                    i += 3;
                    faces.Add(new Face
                    {
                        X0 = Math.Min(a.Position.x, c.Position.x),
                        X1 = Math.Max(a.Position.x, c.Position.x),
                        Z0 = Math.Min(a.Position.z, c.Position.z) + chunk.FromM,
                        Z1 = Math.Max(a.Position.z, c.Position.z) + chunk.FromM,
                        Y = a.Position.y,
                        Colour = a.Colour
                    });
                }
            });

            return faces;
        }

        // The ball of a lamp is white in one point only, its top.
        private static int LampsOf(MeshLists<KeyVertex> mesh)
        {
            Color32 white = TestFloor.Palette.Colour("white");
            var tops = new HashSet<int>();
            for (int i = 0; i < mesh.Triangles.Count; i += 3)
            {
                int top = mesh.Triangles[i];
                bool tray = (int)WholeRoadTests.FromHalf(mesh.Vertices[top].Part) == Tray;
                if (tray && Same(mesh.Vertices[top].Colour, white) && !Same(mesh.Vertices[mesh.Triangles[i + 1]].Colour, white))
                {
                    tops.Add(top);
                }
            }

            return tops.Count;
        }

        private static bool Same(Color32 a, Color32 b)
        {
            return a.r == b.r && a.g == b.g && a.b == b.b;
        }

        private sealed class Face
        {
            public float X0, X1, Z0, Z1, Y;
            public Color32 Colour;
        }

#pragma warning disable 0649 // AreaReader fills them.
        private sealed class Town
        {
            public string schema;
            public Model[] models;
            public Thing[] objects;
        }

        private sealed class Model
        {
            public string id;
            public int triangles, shadow;
        }

        private sealed class Thing
        {
            public string area, batch, model;
            public float x, y, z, turn, scale, sink;
            public int follow, ground, shadow;
        }
#pragma warning restore 0649
    }
}
