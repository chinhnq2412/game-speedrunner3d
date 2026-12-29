using System;
using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>T5: the key files against the counts of the plan and the letter rules of SURFACE_AND_CREW.md 2.3. No engine.</summary>
    public sealed class KeyLayoutTests
    {
        private const float NearestSameLetter = 6.6f;

        // The files have four decimals, and an edge is the sum of two numbers of them.
        private const float Rounding = 0.0005f;

        // The rows of three keyboard layouts and the plain alphabet; a row of the floor may hold no three neighbours of them.
        private static readonly string[] KeyboardRows =
        {
            "QWERTYUIOP", "ASDFGHJKL", "ZXCVBNM", "AZERTYUIOP", "QSDFGHJKLM", "WXCVBN", "QWERTZUIOP", "YXCVBNM", "ABCDEFGHIJKLMNOPQRSTUVWXYZ"
        };

        // Everyday words a person would notice at once. The generator checks a whole dictionary; this is the alarm in the project.
        private static readonly string[] Words =
        {
            "THE", "AND", "YOU", "RUN", "RED", "SUN", "TOP", "HOT", "WIN", "BAD", "SEX", "ASS", "FAT", "DIE", "GUN", "GOD", "CAT", "DOG", "NAZI", "KILL", "SHIT",
            "FUCK", "DEAD", "SNOW", "JUMP", "FAST", "STOP", "HELP", "LOVE", "HATE"
        };

        /// <summary>Every area has the number of keys of the plan.</summary>
        /// <param name="id">Id of the area file.</param>
        /// <param name="count">Keys.</param>
        [TestCase("hall", 364)]
        [TestCase("zone1", 296)]
        [TestCase("plaza", 78)]
        [TestCase("zone2", 675)]
        [TestCase("zone3", 791)]
        [TestCase("zone4", 225)]
        [TestCase("zone5", 550)]
        [TestCase("zone6", 640)]
        [TestCase("zone7", 342)]
        [TestCase("zone8", 380)]
        [TestCase("zone9", 1677)]
        [TestCase("crown", 90)]
        public void CountsMatchThePlan(string id, int count)
        {
            KeyData keys = AreaReader.Keys(id);
            Assert.That(keys.count, Is.EqualTo(count));
            Assert.That(keys.m.Length, Is.EqualTo(count));
        }

        /// <summary>
        /// In zones 4 to 9 and on the Crown every row of a part has the keys of its letter. They stand on the centre line at the middle of the row, inside the
        /// deck and with their seams, and no row stands more than 0.85 m beside the one before it.
        /// </summary>
        /// <param name="id">Id of the area file.</param>
        [TestCase("zone4")]
        [TestCase("zone5")]
        [TestCase("zone6")]
        [TestCase("zone7")]
        [TestCase("zone8")]
        [TestCase("zone9")]
        [TestCase("crown")]
        public void RowsStandWhereThePartsSay(string id)
        {
            AreaData area = AreaReader.Area(id);
            KeyData keys = AreaReader.Keys(id);
            int next = 0;
            float before = MiddleAt(area.bends, 1f);
            foreach (PartData part in area.parts)
            {
                for (int row = 0; row < part.rows.Length; row++)
                {
                    float near = part.m[0] + (2f * row);
                    float middle = MiddleAt(area.bends, near + 1f);
                    string place = id + " row at m " + near;
                    Assert.That(Math.Abs(middle - before), Is.LessThanOrEqualTo(0.85f), place);
                    before = middle;
                    float free = middle + (part.width / 2f) + Rounding;
                    float seam = 0f;
                    for (int left = KeysOf(part, part.rows[row]); left > 0; left--, next++)
                    {
                        Assert.That(keys.m[next] - keys.halfM[next], Is.GreaterThanOrEqualTo(near - Rounding), place);
                        Assert.That(keys.m[next] + keys.halfM[next], Is.LessThanOrEqualTo(near + 2f + Rounding), place);
                        Assert.That(keys.u[next] + keys.halfU[next], Is.LessThanOrEqualTo(free - seam), place + ", key " + next);
                        free = keys.u[next] - keys.halfU[next] + Rounding;
                        seam = 0.24f;
                    }

                    Assert.That(free, Is.GreaterThanOrEqualTo(middle - (part.width / 2f)), place);
                }
            }

            Assert.That(next, Is.EqualTo(keys.count));
        }

        /// <summary>The floor goes to the Crown. In a build whose eighth Go gate is shut it ends with that plaza, and on the first road with the third.</summary>
        [Test]
        public void TheFloorEndsBehindTheShutGate()
        {
            Assert.That(TestFloor.Map.CountOf(AreaId.Zone2), Is.EqualTo(675));
            Assert.That(TestFloor.Map.CountOf(AreaId.Zone3), Is.EqualTo(791));
            foreach (AreaId plaza in new[] { AreaId.Plaza1, AreaId.Plaza2, AreaId.Plaza3 })
            {
                Assert.That(TestFloor.Map.CountOf(plaza), Is.EqualTo(78), plaza.ToString());
            }

            // As the game loads it: all twelve files.
            var game = new KeyMap(new AreaSpace(AreaReader.AllAreas()), TestFloor.WholeKeys());
            Assert.That(game.CountOf(AreaId.Zone4), Is.EqualTo(225));
            Assert.That(game.CountOf(AreaId.Plaza4), Is.EqualTo(78));
            Assert.That(game.CountOf(AreaId.Zone5), Is.EqualTo(550));
            Assert.That(game.CountOf(AreaId.Plaza5), Is.EqualTo(78));
            Assert.That(game.CountOf(AreaId.Zone6), Is.EqualTo(640));
            Assert.That(game.CountOf(AreaId.Plaza6), Is.EqualTo(78));
            Assert.That(game.CountOf(AreaId.Zone7), Is.EqualTo(342));
            Assert.That(game.CountOf(AreaId.Plaza7), Is.EqualTo(78));
            Assert.That(game.CountOf(AreaId.Zone8), Is.EqualTo(380));
            Assert.That(game.CountOf(AreaId.Plaza8), Is.EqualTo(78));
            Assert.That(game.CountOf(AreaId.Zone9), Is.EqualTo(1677));
            Assert.That(game.CountOf(AreaId.Crown), Is.EqualTo(90));
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 8;
            var shut = new KeyMap(new AreaSpace(areas), TestFloor.WholeKeys());
            Assert.That(shut.CountOf(AreaId.Plaza8), Is.EqualTo(78));
            for (AreaId behind = AreaId.Zone9; behind <= AreaId.Crown; behind++)
            {
                Assert.That(shut.CountOf(behind), Is.Zero, "no floor behind it: " + behind);
            }
        }

        /// <summary>
        /// On plazas 1 and 2 twelve aqua arrows and the aqua bar lead into the Go gate. On plaza 3 the gate is shut, and no key shows the
        /// way into it: those keys are blank and may turn coral like any other. The Bank key is the same on all.
        /// </summary>
        [Test]
        public void NoKeyLeadsIntoAShutGate()
        {
            int guides = 0;
            KeyMap map = TestFloor.Map;
            for (int k = 0; k < map.CountOf(AreaId.Plaza1); k++)
            {
                KeyLook open = map.LookOf(AreaId.Plaza1, k);
                KeyLook shut = map.LookOf(AreaId.Plaza3, k);
                Assert.That(map.LookOf(AreaId.Plaza2, k), Is.EqualTo(open), "key " + k + " of plaza 2");
                if (open.Ink != GlyphInk.Aqua)
                {
                    Assert.That(shut, Is.EqualTo(open), "key " + k);
                    continue;
                }

                guides++;
                Assert.That(shut.Glyph, Is.EqualTo(-1), "key " + k);
                Assert.That(shut.Signal, Is.False, "key " + k);
                Assert.That(shut.Paint, Is.EqualTo(CapPaint.Zone), "key " + k);
            }

            Assert.That(guides, Is.EqualTo(13), "arrows and the bar on plaza 1");
        }

        /// <summary>In a build that ends at a fence in the yard only the part before that line is built, 351 keys up to m 56.</summary>
        [Test]
        public void ZoneTwoEndsAtItsClosedLine()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "zone2").closedAt = 56f;
            KeyMap map = TestFloor.MapOf(areas);
            Assert.That(map.CountOf(AreaId.Zone2), Is.EqualTo(351));
            Assert.That(map.CountOf(AreaId.Plaza2), Is.Zero);
        }

        /// <summary>An ordinary key carries one letter of the alphabet, a signal key carries a picture and no letter.</summary>
        /// <param name="id">Id of the area file.</param>
        [TestCase("hall")]
        [TestCase("zone1")]
        [TestCase("plaza")]
        [TestCase("zone2")]
        [TestCase("zone3")]
        [TestCase("zone4")]
        [TestCase("zone5")]
        [TestCase("zone6")]
        [TestCase("zone7")]
        [TestCase("zone8")]
        [TestCase("zone9")]
        [TestCase("crown")]
        public void OrdinaryKeysCarryLettersAndSignalsDoNot(string id)
        {
            AreaData area = AreaReader.Area(id);
            KeyData keys = AreaReader.Keys(id);
            int letters = 0;
            int blank = 0;
            for (int k = 0; k < keys.count; k++)
            {
                KeyLook look = KeyLook.Of(area, keys, k);
                bool letter = look.Glyph >= 0 && look.Glyph < KeyLook.FirstPicture;
                if (look.Glyph < 0)
                {
                    // The landing row of island 1 and the last rows of islands 2 to 6 are blank by the plan.
                    Assert.That(id == "zone1" && keys.kind[k] == KeyKind.Tall, id + " key " + k + " is blank");
                    blank++;
                    continue;
                }

                Assert.That(look.Signal, Is.Not.EqualTo(letter), id + " key " + k + " glyph " + look.Glyph);
                Assert.That(look.Ink, letter ? Is.EqualTo(GlyphInk.Cream) : Is.Not.EqualTo(GlyphInk.Cream), id + " key " + k);
                letters += letter ? 1 : 0;
            }

            Assert.That(blank, Is.EqualTo(id == "zone1" ? 25 : 0));
            Assert.That(letters, Is.GreaterThan(keys.count * 3 / 4), "the floor has to read as a keyboard");
        }

        /// <summary>White arrows lie on the first and on the last row of every fan column and nowhere else, and they point where that column pushes.</summary>
        /// <param name="id">Id of the area file.</param>
        /// <param name="count">Keys with an arrow.</param>
        [TestCase("zone4", 50)]
        [TestCase("zone9", 40)]
        public void ArrowsShowWhereTheWindPushes(string id, int count)
        {
            const int left = 29;
            const int right = 30;
            var cells = AreaReader.ReadFile<LegendCellsData>("Art/legend-cells.json");
            Assert.That(cells.name[left], Is.EqualTo("arrow_left"));
            Assert.That(cells.name[right], Is.EqualTo("arrow_right"));
            AreaData area = AreaReader.Area(id);
            KeyData keys = AreaReader.Keys(id);
            int arrows = 0;
            for (int k = 0; k < keys.count; k++)
            {
                int column = (int)Math.Floor((keys.m[k] - area.wind.from) / area.wind.every);
                float inside = keys.m[k] - area.wind.from - (column * area.wind.every);
                bool ends = column >= 0 && column < area.wind.push.Length && (inside < 2f || (inside > area.wind.length - 2f && inside < area.wind.length));
                if (!ends)
                {
                    Assert.That(IsLetter(keys, k), "key " + k + " at m " + keys.m[k]);
                    continue;
                }

                arrows++;
                Assert.That(keys.glyph[k], Is.EqualTo(area.wind.push[column] > 0 ? left : right), "key " + k + " at m " + keys.m[k]);
                Assert.That(KeyLook.Of(area, keys, k).Ink, Is.EqualTo(GlyphInk.White), "key " + k);
            }

            Assert.That(arrows, Is.EqualTo(count));
        }

        /// <summary>The first row of the Crown is the finish line: eight amber keys from side to side, and no other key there is amber.</summary>
        [Test]
        public void TheFinishLineIsARowOfAmberKeys()
        {
            AreaData crown = AreaReader.Area("crown");
            KeyData keys = AreaReader.Keys("crown");
            for (int k = 0; k < keys.count; k++)
            {
                bool line = k < 8;
                Assert.That(keys.m[k] < 2f, Is.EqualTo(line), "key " + k);
                Assert.That(KeyLook.Of(crown, keys, k).Paint == CapPaint.TakeOff, Is.EqualTo(line), "key " + k);
            }
        }

        /// <summary>The same letter comes back only after 6.6 m, and every letter of the alphabet is used.</summary>
        /// <param name="id">Id of the area file.</param>
        [TestCase("hall")]
        [TestCase("zone1")]
        [TestCase("plaza")]
        [TestCase("zone2")]
        [TestCase("zone3")]
        [TestCase("zone4")]
        [TestCase("zone5")]
        [TestCase("zone6")]
        [TestCase("zone7")]
        [TestCase("zone8")]
        [TestCase("zone9")]
        [TestCase("crown")]
        public void SameLettersKeepApart(string id)
        {
            KeyData keys = AreaReader.Keys(id);
            var used = new HashSet<int>();
            for (int a = 0; a < keys.count; a++)
            {
                if (!IsLetter(keys, a))
                {
                    continue;
                }

                used.Add(keys.glyph[a]);
                for (int b = a + 1; b < keys.count; b++)
                {
                    if (keys.glyph[a] == keys.glyph[b])
                    {
                        double apart = Math.Sqrt(Math.Pow(keys.m[a] - keys.m[b], 2) + Math.Pow(keys.u[a] - keys.u[b], 2));
                        Assert.That(apart, Is.GreaterThan(NearestSameLetter), id + ": " + (char)('A' + keys.glyph[a]) + " on keys " + a + " and " + b);
                    }
                }
            }

            Assert.That(used.Count, Is.EqualTo(26));
        }

        /// <summary>No row shows three neighbours of a real keyboard or of the plain alphabet, and none of the words above.</summary>
        /// <param name="id">Id of the area file.</param>
        [TestCase("hall")]
        [TestCase("zone1")]
        [TestCase("plaza")]
        [TestCase("zone2")]
        [TestCase("zone3")]
        [TestCase("zone4")]
        [TestCase("zone5")]
        [TestCase("zone6")]
        [TestCase("zone7")]
        [TestCase("zone8")]
        [TestCase("zone9")]
        [TestCase("crown")]
        public void RowsAreNoKeyboardAndNoWords(string id)
        {
            foreach (string row in Rows(AreaReader.Keys(id)))
            {
                foreach (string line in new[] { row, Reversed(row) })
                {
                    foreach (string keyboard in KeyboardRows)
                    {
                        for (int i = 0; i + 3 <= keyboard.Length; i++)
                        {
                            Assert.That(line, Does.Not.Contain(keyboard.Substring(i, 3)), id);
                        }
                    }

                    foreach (string word in Words)
                    {
                        Assert.That(line, Does.Not.Contain(word), id);
                    }
                }
            }
        }

        /// <summary>The ten tops are the colours the owner chose, letter by letter.</summary>
        [Test]
        public void TopsAreTheOwnersColours()
        {
            PaletteData palette = TestFloor.Palette;
            Assert.That(palette.Group("hall").top, Is.EqualTo("#5B62B8"));
            Assert.That(palette.Group("zone1").top, Is.EqualTo("#1A78C4"));
            Assert.That(palette.Group("zone2").top, Is.EqualTo("#14876B"));
            Assert.That(palette.Group("zone3").top, Is.EqualTo("#9A4FCB"));
            Assert.That(palette.Group("zone4").top, Is.EqualTo("#0F7D89"));
            Assert.That(palette.Group("zone5").top, Is.EqualTo("#8B6A5B"));
            Assert.That(palette.Group("zone6").top, Is.EqualTo("#C23898"));
            Assert.That(palette.Group("zone7").top, Is.EqualTo("#5C7390"));
            Assert.That(palette.Group("zone8").top, Is.EqualTo("#617A15"));
            Assert.That(palette.Group("zone9").top, Is.EqualTo("#725DD9"));
            Assert.That(AreaReader.Area("plaza").palette, Is.EqualTo("hall"));
            Assert.That(Array.Find(AreaReader.Area("zone7").parts, part => part.width == 12f).palette, Is.EqualTo("hall"), "the island of zone 7");
        }

        /// <summary>The palette is refused when a zone has no key colours or no light, and the message names the zone.</summary>
        [Test]
        public void APaletteWithoutAZoneIsRefused()
        {
            Assert.DoesNotThrow(TestFloor.Palette.Check);
            var palette = AreaReader.ReadFile<PaletteData>("Art/sr-palette.json");
            palette.lights = Array.FindAll(palette.lights, light => light.id != "zone7");
            Assert.That(Assert.Throws<FormatException>(palette.Check).Message, Does.Contain("zone7").And.Contain("lights"));
            palette.groups = Array.FindAll(palette.groups, group => group.id != "zone4");
            Assert.That(Assert.Throws<FormatException>(palette.Check).Message, Does.Contain("zone4").And.Contain("groups"));
        }

        /// <summary>The pictures stand in the atlas where the code expects them.</summary>
        [Test]
        public void AtlasCellsMatchTheCode()
        {
            var cells = AreaReader.ReadFile<LegendCellsData>("Art/legend-cells.json");
            cells.Check();
            Assert.That(cells.name[0], Is.EqualTo("A"));
            Assert.That(cells.name[25], Is.EqualTo("Z"));
            Assert.That(cells.name[KeyLook.FirstPicture], Is.EqualTo("chevron"));
            Assert.That(cells.name[KeyLook.Zigzag], Is.EqualTo("zigzag"));
        }

        // Number of keys of one row, by the letters of PartData.rows.
        private static int KeysOf(PartData part, char letter)
        {
            switch (letter)
            {
                case 'A':
                    return (int)(part.width / 2f);
                case 'B':
                    return (int)(part.width / 2f) - 1;
                case 'P':
                case 'Q':
                    return 2;
                case 'p':
                case 'q':
                    return 1;
                case 'L':
                    return 2 * part.lanes;
                default:
                    return 0;
            }
        }

        // u of the centre line of a zone; a straight zone has none.
        private static float MiddleAt(ProfileData line, float m)
        {
            if (line?.m == null || line.m.Length == 0)
            {
                return 0f;
            }

            int i = 1;
            while (i < line.m.Length - 1 && m > line.m[i])
            {
                i++;
            }

            float share = Math.Min(1f, Math.Max(0f, (m - line.m[i - 1]) / (line.m[i] - line.m[i - 1])));
            return line.value[i - 1] + ((line.value[i] - line.value[i - 1]) * share);
        }

        private static bool IsLetter(KeyData keys, int k)
        {
            return keys.glyph[k] >= 0 && keys.glyph[k] < KeyLook.FirstPicture;
        }

        // Straight rows as they are read from left to right; a picture or a wide gap ends a line.
        private static List<string> Rows(KeyData keys)
        {
            var rows = new List<string>();
            var line = new StringBuilder();
            for (int k = 0; k < keys.count; k++)
            {
                bool follows = k > 0 && keys.bend[k] <= 0f && keys.bend[k - 1] <= 0f && Math.Abs(keys.m[k] - keys.m[k - 1]) < 0.3f &&
                    keys.u[k - 1] - keys.halfU[k - 1] - (keys.u[k] + keys.halfU[k]) < 0.5f;
                if (!follows || !IsLetter(keys, k))
                {
                    rows.Add(line.ToString());
                    line.Clear();
                }

                if (IsLetter(keys, k))
                {
                    line.Append((char)('A' + keys.glyph[k]));
                }
            }

            rows.Add(line.ToString());
            return rows;
        }

        private static string Reversed(string text)
        {
            char[] letters = text.ToCharArray();
            Array.Reverse(letters);
            return new string(letters);
        }
    }
}
