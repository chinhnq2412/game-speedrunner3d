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
        public void CountsMatchThePlan(string id, int count)
        {
            KeyData keys = AreaReader.Keys(id);
            Assert.That(keys.count, Is.EqualTo(count));
            Assert.That(keys.m.Length, Is.EqualTo(count));
        }

        /// <summary>The floor of this build ends with the second plaza, whose Go gate is shut: the whole yard, and no zone 3.</summary>
        [Test]
        public void TheFloorEndsBehindTheSecondPlaza()
        {
            Assert.That(TestFloor.Map.CountOf(AreaId.Zone2), Is.EqualTo(675));
            Assert.That(TestFloor.Map.CountOf(AreaId.Plaza2), Is.EqualTo(TestFloor.Map.CountOf(AreaId.Plaza1)).And.EqualTo(78));
            Assert.That(TestFloor.Map.CountOf(AreaId.Zone3), Is.Zero);
            Assert.That(TestFloor.Map.CountOf(AreaId.Plaza3), Is.Zero);
        }

        /// <summary>
        /// On plaza 1 twelve aqua arrows and the aqua bar lead into the Go gate. On plaza 2 the gate is shut, and no key shows the way
        /// into it: those keys are blank and may turn coral like any other. The Bank key is the same on both.
        /// </summary>
        [Test]
        public void NoKeyLeadsIntoAShutGate()
        {
            int guides = 0;
            KeyMap map = TestFloor.Map;
            for (int k = 0; k < map.CountOf(AreaId.Plaza1); k++)
            {
                KeyLook open = map.LookOf(AreaId.Plaza1, k);
                KeyLook shut = map.LookOf(AreaId.Plaza2, k);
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

        /// <summary>The same letter comes back only after 6.6 m, and every letter of the alphabet is used.</summary>
        /// <param name="id">Id of the area file.</param>
        [TestCase("hall")]
        [TestCase("zone1")]
        [TestCase("plaza")]
        [TestCase("zone2")]
        [TestCase("zone3")]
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

        /// <summary>The four tops are the colours the owner chose, letter by letter.</summary>
        [Test]
        public void TopsAreTheOwnersColours()
        {
            PaletteData palette = TestFloor.Palette;
            Assert.That(palette.Group("hall").top, Is.EqualTo("#5B62B8"));
            Assert.That(palette.Group("zone1").top, Is.EqualTo("#1A78C4"));
            Assert.That(palette.Group("zone2").top, Is.EqualTo("#14876B"));
            Assert.That(palette.Group("zone3").top, Is.EqualTo("#9A4FCB"));
            Assert.That(AreaReader.Area("plaza").palette, Is.EqualTo("hall"));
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
