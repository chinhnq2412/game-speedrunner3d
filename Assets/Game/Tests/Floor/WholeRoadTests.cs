using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The keys of the road of all eleven files with every gate open: numbers, places, holes, colours and chunks. No engine.</summary>
    public sealed class WholeRoadTests
    {
        private const float Close = 0.002f;
        private const float Grown = 0.06f;
        private const float Seam = 0.12f;

        /// <summary>A key number leads back to its key, the middle of a key finds that key, and no two keys of a group share a place.</summary>
        [Test]
        public void EveryKeyIsFoundAtItsMiddle()
        {
            KeyMap map = TestFloor.WholeMap;
            var numbers = new HashSet<int>();
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                var area = (AreaId)i;
                for (int k = 0; k < map.CountOf(area); k++)
                {
                    int key = map.KeyOf(area, k);
                    Assert.That(numbers.Add(key), "number " + key + " is used twice");
                    Assert.That(KeyMap.GroupOf(key), Is.EqualTo(Road.NumberOf(area)));
                    Assert.That(map.TryResolve(key, out AreaId found, out int index));
                    Assert.That(found, Is.EqualTo(area));
                    Assert.That(index, Is.EqualTo(k));
                    KeyData keys = map.KeysOf(area);
                    map.Space.ToWorld(area, keys.m[k], keys.u[k], out float x, out _, out float z);
                    Assert.That(map.Find(area, x, z), Is.EqualTo(key), area + " key " + k);
                }
            }

            Assert.That(numbers.Count, Is.GreaterThan(5000));
        }

        /// <summary>
        /// Every row of zones 4 to 9 has the keys of its letter on its own ground, one beside the other from edge to edge: none reaches over
        /// the side, over a hole or into the next row, and a row without keys has none.
        /// </summary>
        /// <param name="area">A zone of parts.</param>
        [TestCase(AreaId.Zone4)]
        [TestCase(AreaId.Zone5)]
        [TestCase(AreaId.Zone6)]
        [TestCase(AreaId.Zone7)]
        [TestCase(AreaId.Zone8)]
        [TestCase(AreaId.Zone9)]
        public void EveryKeyLiesOnTheGroundOfItsRow(AreaId area)
        {
            KeyMap map = TestFloor.WholeMap;
            AreaData zone = map.Space.Data(area);
            KeyData keys = map.KeysOf(area);
            int k = 0;
            foreach (PartRow row in AreaParts.RowsOf(zone))
            {
                float edge = row.Left;
                int first = k;
                for (; k < map.CountOf(area) && keys.m[k] < row.Far; k++)
                {
                    string label = area + " key " + k + " in the row at m " + row.Near + " (" + row.Letter + ")";
                    Assert.That(keys.m[k] - keys.halfM[k], Is.InRange(row.Near - Close, row.Near + Seam + Close), label);
                    Assert.That(keys.m[k] + keys.halfM[k], Is.InRange(row.Far - Seam - Close, row.Far + Close), label);
                    Assert.That(edge - keys.u[k] - keys.halfU[k], Is.InRange(-Close, (2f * 0.2f) + Close), label + ": left side");
                    edge = keys.u[k] - keys.halfU[k];
                }

                if (row.IsBlank)
                {
                    Assert.That(k, Is.EqualTo(first), area + " has keys in the row without keys at m " + row.Near);
                    continue;
                }

                // At a hole the cap may end half a seam before the edge.
                Assert.That(edge - row.Right, Is.InRange(-Close, (row.Letter == 'q' ? Seam : 0f) + Close), area + ": right side of the row at m " + row.Near);
            }

            Assert.That(k, Is.EqualTo(map.CountOf(area)), "keys behind the last row");
        }

        /// <summary>
        /// The caps lie on the road: a chunk is flat and tilted by the slope at its start, and each corner of each of its caps still is at the
        /// height of the road there. So no chunk goes over a fold, and the chunks of a climb reach one another.
        /// </summary>
        [Test]
        public void EveryCapLiesAtTheHeightOfTheRoad()
        {
            KeyMap map = TestFloor.WholeMap;
            AreaSpace space = map.Space;
            foreach (FloorPlan.Chunk chunk in TestFloor.WholePlan.Chunks)
            {
                if (chunk.Area == AreaId.Hall)
                {
                    continue;
                }

                KeyData keys = map.KeysOf(chunk.Area);
                space.ToWorld(chunk.Area, chunk.FromM, 0f, out _, out float y0, out float z0);
                double angle = space.Slope(chunk.Area, chunk.FromM + 0.01f) * Math.PI / 180.0;
                double stretch = space.Stretch(chunk.Area, chunk.FromM + 0.01f);
                foreach (int k in chunk.Keys)
                {
                    foreach (float m in new[] { keys.m[k] - keys.halfM[k], keys.m[k] + keys.halfM[k] })
                    {
                        space.ToWorld(chunk.Area, m, 0f, out _, out float y, out float z);
                        double way = (m - chunk.FromM) * stretch;
                        string label = chunk.Area + " key " + k + " at m " + m;
                        Assert.That(y0 + (way * Math.Sin(angle)), Is.EqualTo(y).Within(0.003f), label);
                        Assert.That(z0 + (way * Math.Cos(angle)), Is.EqualTo(z).Within(0.003f), label);
                    }
                }
            }
        }

        /// <summary>
        /// A foot on the ground of a row finds a key that it touches or nearly touches, also where the rows are shifted; over a hole and on a
        /// row without keys it finds none.
        /// </summary>
        /// <param name="area">A zone of parts.</param>
        /// <param name="holes">Rows with a hole.</param>
        /// <param name="blanks">Rows without keys.</param>
        [TestCase(AreaId.Zone5, 0, 0)]
        [TestCase(AreaId.Zone6, 0, 4)]
        [TestCase(AreaId.Zone7, 6, 0)]
        [TestCase(AreaId.Zone9, 0, 2)]
        public void AFootFindsTheKeyUnderItAndNoneOverAHole(AreaId area, int holes, int blanks)
        {
            KeyMap map = TestFloor.WholeMap;
            KeyData keys = map.KeysOf(area);
            int open = 0;
            int bare = 0;
            foreach (PartRow row in AreaParts.RowsOf(map.Space.Data(area)))
            {
                float middle = row.Near + 1f;
                if (row.IsBlank)
                {
                    bare++;
                    Assert.That(FindAt(map, area, middle, row.Centre), Is.EqualTo(-1), area + ": the row without keys at m " + row.Near);
                    continue;
                }

                if (row.Letter == 'p' || row.Letter == 'q')
                {
                    open++;
                    float hole = row.Letter == 'p' ? row.Left + 1f : row.Right - 1f;
                    Assert.That(FindAt(map, area, middle, hole), Is.EqualTo(-1), area + ": the hole at m " + row.Near);
                }

                for (float u = row.Right + 0.05f; u < row.Left; u += 0.35f)
                {
                    for (float m = row.Near + 0.05f; m < row.Far; m += 0.38f)
                    {
                        int key = FindAt(map, area, m, u);
                        Assert.That(map.TryResolve(key, out AreaId found, out int k), area + ": no key at m " + m + ", u " + u);
                        Assert.That(found, Is.EqualTo(area));
                        float aside = Math.Max(Math.Abs(m - keys.m[k]) - keys.halfM[k], Math.Abs(u - keys.u[k]) - keys.halfU[k]);
                        Assert.That(aside, Is.LessThan(0.2f + Close), area + ": key " + k + " is not the one at m " + m + ", u " + u);
                    }
                }
            }

            Assert.That(open, Is.EqualTo(holes));
            Assert.That(bare, Is.EqualTo(blanks));
        }

        /// <summary>
        /// The outer sides of the outer caps are free of snow, in shifted rows too; between two caps there is a seam with snow, and between two
        /// lanes a swept one. The side at a hole is left out: it is free when the cap has grown there, else it has its snow.
        /// </summary>
        /// <param name="area">A zone of parts.</param>
        [TestCase(AreaId.Zone4)]
        [TestCase(AreaId.Zone5)]
        [TestCase(AreaId.Zone6)]
        [TestCase(AreaId.Zone7)]
        [TestCase(AreaId.Zone8)]
        [TestCase(AreaId.Zone9)]
        public void OnlyFreeSidesHaveNoSeam(AreaId area)
        {
            KeyMap map = TestFloor.WholeMap;
            AreaData zone = map.Space.Data(area);
            KeyData keys = map.KeysOf(area);
            List<PartRow> rows = AreaParts.RowsOf(zone);
            int k = 0;
            for (int r = 0; r < rows.Count; r++)
            {
                PartRow row = rows[r];
                int perLane = row.InLanes ? 2 : int.MaxValue;
                for (int first = k; k < map.CountOf(area) && keys.m[k] < row.Far; k++)
                {
                    KeySides sides = KeyEdges.Of(zone, keys, k);
                    bool last = k + 1 == map.CountOf(area) || keys.m[k + 1] >= row.Far;
                    int place = k - first;
                    string label = area + " key " + k + " in the row at m " + row.Near;
                    if (row.Letter != 'p')
                    {
                        Assert.That((sides & KeySides.Left) != 0, Is.EqualTo(place % perLane == 0), label + ": left");
                    }

                    if (row.Letter != 'q')
                    {
                        Assert.That((sides & KeySides.Right) != 0, Is.EqualTo(last || place % perLane == perLane - 1), label + ": right");
                    }

                    // A cap grows towards the next row only where the deck ends; the other rows of the zone go on.
                    bool grown = keys.halfM[k] > 1f - Seam + (Grown / 2f);
                    Assert.That((sides & (KeySides.Near | KeySides.Far)) != 0, Is.EqualTo(grown), label + ": near and far");
                }
            }
        }

        /// <summary>The marks and waves of a zone reach over shifted rows: every key whose middle is near enough is found.</summary>
        [Test]
        public void NeighboursOnShiftedRowsAreFound()
        {
            KeyMap map = TestFloor.WholeMap;
            KeyData keys = map.KeysOf(AreaId.Zone9);
            var found = new List<int>();
            var distances = new List<float>();
            for (float at = 381f; at < 555f; at += 13f)
            {
                float u = map.Space.CentreU(AreaId.Zone9, at);
                map.Space.ToWorld(AreaId.Zone9, at, u, out float x, out _, out float z);
                found.Clear();
                distances.Clear();
                map.Within(AreaId.Zone9, x, z, 4f, found, distances);
                for (int k = 0; k < keys.m.Length; k++)
                {
                    float away = (float)Math.Sqrt(((keys.m[k] - at) * (keys.m[k] - at)) + ((keys.u[k] - u) * (keys.u[k] - u)));
                    if (away < 4f - Close)
                    {
                        Assert.That(found, Has.Member(map.KeyOf(AreaId.Zone9, k)), "key " + k + ", " + away + " m from m " + at);
                    }
                }

                Assert.That(found.Count, Is.GreaterThan(8));
            }
        }

        /// <summary>
        /// The rings of snow of two shifted rows do not meet in the same points, but in the same line: as far as both rows have ground at their
        /// border the snow has the same height on both sides and leaves no slit.
        /// </summary>
        /// <param name="area">A winding zone.</param>
        [TestCase(AreaId.Zone7)]
        [TestCase(AreaId.Zone9)]
        public void TheSnowOfShiftedRowsMeets(AreaId area)
        {
            KeyMap map = TestFloor.WholeMap;
            AreaData zone = map.Space.Data(area);
            KeyData keys = map.KeysOf(area);
            var before = new Dictionary<int, List<Vector3>>();
            var behind = new Dictionary<int, List<Vector3>>();
            foreach (FloorPlan.Chunk chunk in TestFloor.WholePlan.Chunks)
            {
                if (chunk.Area != area)
                {
                    continue;
                }

                foreach (KeyVertex v in TestFloor.WholePlan.Build(chunk, KeyLod.Close).Vertices)
                {
                    // The outer points of a ring have alpha 0 and the part "snow in the seam".
                    if (v.Colour.a != 0 || FromHalf(v.Part) != 4f)
                    {
                        continue;
                    }

                    Vector3 at = v.Position + new Vector3(0f, 0f, chunk.FromM);
                    float key = keys.m[(int)FromHalf(v.Slot)];
                    int border = (int)Math.Round(at.z / 2f);
                    if (Math.Abs(at.z - (border * 2f)) < 0.1f)
                    {
                        Dictionary<int, List<Vector3>> side = key < border * 2f ? before : behind;
                        side.TryGetValue(border, out List<Vector3> line);
                        side[border] = line = line ?? new List<Vector3>();
                        line.Add(at);
                    }
                }
            }

            int compared = 0;
            float most = 0f;
            foreach (KeyValuePair<int, List<Vector3>> one in before)
            {
                if (!behind.TryGetValue(one.Key, out List<Vector3> other))
                {
                    continue;
                }

                PartRow a = AreaParts.RowAt(zone, (one.Key * 2f) - 1f);
                PartRow b = AreaParts.RowAt(zone, (one.Key * 2f) + 1f);
                one.Value.Sort((p, q) => p.x.CompareTo(q.x));
                other.Sort((p, q) => p.x.CompareTo(q.x));
                for (float x = 0.05f - Math.Min(a.Left, b.Left); a.Centre != b.Centre && x < -Math.Max(a.Right, b.Right) - 0.05f; x += 0.11f)
                {
                    Vector2 first = LineAt(one.Value, x);
                    Vector2 second = LineAt(other, x);

                    // Between the last point and the end of a row the line is a little different.
                    float end = Math.Min(Math.Min(a.Left, b.Left) + x, -x - Math.Max(a.Right, b.Right));
                    compared++;
                    most = Math.Max(most, Math.Abs(first.x - second.x));
                    Assert.That(first.x, Is.EqualTo(second.x).Within(end < 0.4f ? 0.025f : 0.004f), area + ": a step between two rows at m " + (one.Key * 2f) + ", x " + x);
                    Assert.That(first.y - second.y, Is.GreaterThan(0f), area + ": a slit between two rows at m " + (one.Key * 2f) + ", x " + x);
                }
            }

            Console.WriteLine(area + ": snow of shifted rows differs by at most " + most.ToString("0.0000") + " m in height, " + compared + " places");
            Assert.That(compared, Is.GreaterThan(1000));
        }

        /// <summary>The keys of a part take the colours that the part names: the island of zone 7 has those of the hall.</summary>
        /// <param name="m">Metres along zone 7.</param>
        /// <param name="palette">Name of the palette group.</param>
        [TestCase(129f, "zone7")]
        [TestCase(131f, "hall")]
        [TestCase(149f, "hall")]
        [TestCase(151f, "zone7")]
        public void APartHasItsOwnColours(float m, string palette)
        {
            KeyMap map = TestFloor.WholeMap;
            Assert.That(AreaParts.PaletteAt(map.Space.Data(AreaId.Zone7), m), Is.EqualTo(palette));
            int k = Array.FindIndex(map.KeysOf(AreaId.Zone7).m, at => Math.Abs(at - m) < 0.2f);
            int before = 0;
            foreach (FloorPlan.Chunk chunk in TestFloor.WholePlan.Chunks)
            {
                if (chunk.Area != AreaId.Zone7 || !chunk.Keys.Contains(k))
                {
                    continue;
                }

                // The cap of a key is the first thing of its key in a mesh; its top is the colour of the group.
                Color32 top = Hex.Parse(TestFloor.Palette.Group(palette).top);
                foreach (KeyVertex vertex in TestFloor.WholePlan.Build(chunk, KeyLod.Middle).Vertices)
                {
                    bool same = vertex.Colour.r == top.r && vertex.Colour.g == top.g && vertex.Colour.b == top.b;
                    before += same && FromHalf(vertex.Slot) == KeyMap.SlotOf(map.KeyOf(AreaId.Zone7, k)) ? 1 : 0;
                }
            }

            Assert.That(before, Is.GreaterThan(3), "corners in the colour of " + palette);
        }

        /// <summary>
        /// Zone 9 with a Crown that fills its group to the last of 2,048 keys: every key has two texels of its own, and the number that the
        /// mesh carries as a half float is exact, so the shader reads the texels of the right key.
        /// </summary>
        [Test]
        public void AGroupHoldsTwoThousandKeys()
        {
            KeyMap map = FullGroup(KeyMap.GroupSize);
            var slots = new HashSet<int>();
            var texels = new byte[KeyStatePacker.Bytes];
            Assert.That(texels.Length, Is.EqualTo(KeyStatePacker.Width * KeyStatePacker.Height * 4));
            foreach (AreaId area in new[] { AreaId.Zone9, AreaId.Crown })
            {
                for (int k = 0; k < map.CountOf(area); k++)
                {
                    int key = map.KeyOf(area, k);
                    int slot = KeyMap.SlotOf(key);
                    Assert.That(slots.Add(slot), "slot " + slot + " is used twice");
                    Assert.That(map.TryResolve(key, out AreaId found, out int index));
                    Assert.That(found, Is.EqualTo(area));
                    Assert.That(index, Is.EqualTo(k));

                    // SR/KeyCap: column = (slot & 31) * 2, line = slot >> 5.
                    Assert.That(slot >> 5, Is.LessThan(KeyStatePacker.Height));
                    Assert.That(((slot & 31) * 2) + 1, Is.LessThan(KeyStatePacker.Width));
                    KeyStatePacker.Write(texels, slot, StateOf(slot));
                }
            }

            Assert.That(slots.Count, Is.EqualTo(KeyMap.GroupSize));
            var drawn = new HashSet<float>();
            foreach (KeyVertex vertex in new FloorPlan(map, TestFloor.Caps, TestFloor.Palette).BuildStrip(Road.ZoneCount, new List<int>()).Vertices)
            {
                drawn.Add(FromHalf(vertex.Slot));
            }

            foreach (int slot in slots)
            {
                Assert.That(drawn.Remove(slot), "the mesh names no key " + slot);
            }

            Assert.That(drawn, Is.Empty, "numbers in the mesh that are no key");
            for (int slot = 0; slot < KeyMap.GroupSize; slot++)
            {
                KeyState state = KeyStatePacker.Read(texels, slot);
                Assert.That(state.Depth, Is.EqualTo(StateOf(slot).Depth).Within(0.0003f), "slot " + slot);
                Assert.That(state.Amber, Is.EqualTo(StateOf(slot).Amber).Within(0.01f), "slot " + slot);
            }

            Assert.Throws<ArgumentException>(() => FullGroup(KeyMap.GroupSize + 1));
        }

        /// <summary>No triangle of a cap, a seam or a strip looks down in any zone, a light tray is shut on all sides, and no triangle has no area.</summary>
        [Test]
        public void NothingLooksDown()
        {
            foreach (FloorPlan.Chunk chunk in TestFloor.WholePlan.Chunks)
            {
                for (int level = 0; chunk.Area > AreaId.Plaza3 && level < KeyLod.MeshLevels; level++)
                {
                    FloorMeshTests.CheckFaces(TestFloor.WholePlan.Build(chunk, level), chunk.Area + " " + chunk.FromM + " level " + level);
                }
            }

            for (int group = KeyMap.GroupOf(AreaId.Zone4); group < KeyMap.GroupCount; group++)
            {
                MeshLists<KeyVertex> strip = TestFloor.WholePlan.BuildStrip(group, new List<int>());
                Assert.That(strip.TriangleCount, Is.GreaterThan(400));
                FloorMeshTests.CheckFaces(strip, "strip " + group);
            }
        }

        // Height (x) and place along the road (y) of a line of points at one x.
        private static Vector2 LineAt(List<Vector3> line, float x)
        {
            int next = 1;
            while (next < line.Count - 1 && line[next].x < x)
            {
                next++;
            }

            Vector3 a = line[next - 1];
            Vector3 b = line[next];
            float share = b.x - a.x < 1e-5f ? 0f : (x - a.x) / (b.x - a.x);
            return new Vector2(a.y + ((b.y - a.y) * share), a.z + ((b.z - a.z) * share));
        }

        private static int FindAt(KeyMap map, AreaId area, float m, float u)
        {
            map.Space.ToWorld(area, m, u, out float x, out _, out float z);
            return map.Find(area, x, z);
        }

        // Zone 9 as it is, and behind it a Crown of rows of eight keys that brings the group to so many keys.
        private static KeyMap FullGroup(int keys)
        {
            List<AreaData> areas = TestFloor.WholeAreas();
            List<KeyData> files = TestFloor.WholeKeys();
            int count = keys - files.Find(f => f.area == "zone9").m.Length;
            areas.RemoveAll(a => a.id == "crown");
            files.RemoveAll(f => f.area == "crown");
            areas.Add(new AreaData { id = "crown", length = 2f * ((count / 8) + 1), width = 16f, palette = "zone9", keyFactor = 1 });
            KeyData like = files.Find(f => f.area == "plaza");
            var crown = new KeyData { schema = like.schema, area = "crown", count = count };
            crown.m = Fill(count, k => ((k / 8) * 2f) + 1f);
            crown.u = Fill(count, k => 7f - ((k % 8) * 2f));
            crown.halfM = Fill(count, k => 0.88f);
            crown.halfU = Fill(count, k => 0.88f);
            crown.bend = Fill(count, k => 0f);
            crown.turn = Fill(count, k => 0f);
            crown.tiltM = Fill(count, k => 0f);
            crown.tiltU = Fill(count, k => 0f);
            crown.lift = Fill(count, k => 0f);
            crown.kind = Fill(count, k => like.kind[0]);
            crown.glyph = Fill(count, k => like.glyph[0]);
            files.Add(crown);
            return new KeyMap(new AreaSpace(areas), files);
        }

        private static T[] Fill<T>(int count, Func<int, T> of)
        {
            var values = new T[count];
            for (int i = 0; i < count; i++)
            {
                values[i] = of(i);
            }

            return values;
        }

        private static KeyState StateOf(int slot)
        {
            return new KeyState { Depth = (slot % 7) * 0.01f, Amber = (slot % 11) / 10f };
        }

        internal static float FromHalf(ushort half)
        {
            int exponent = (half >> 10) & 31;
            return exponent == 0 ? 0f : (float)((half >> 15 == 0 ? 1.0 : -1.0) * (1024 + (half & 1023)) * Math.Pow(2.0, exponent - 25));
        }
    }
}
