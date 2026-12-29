using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>V12, the shape of the typed path: LEVEL_DESIGN.md section 6, on the real key files. No engine.</summary>
    public sealed class PathTests
    {
        private static KeyPath _path;

        private static KeyPath Path => _path = _path ?? new KeyPath(TestFloor.Map);

        /// <summary>The lengths that the design counted on its plans.</summary>
        /// <param name="x">Tavi in the hall.</param>
        /// <param name="z">Tavi in the hall.</param>
        /// <param name="toGate">To Gate 1 instead of the training bay.</param>
        /// <param name="keys">Keys of the path.</param>
        [TestCase(0f, 0f, false, 6)]
        [TestCase(-4.6f, 7.4f, false, 1)]
        [TestCase(0f, 24f, true, 2)]
        [TestCase(0f, 0f, true, 12)]
        public void ThePathHasTheLengthOfTheDesign(float x, float z, bool toGate, int keys)
        {
            Assert.That(Path.Lay(AreaId.Hall, x, z, toGate ? Gate : Bay), Is.True);
            Assert.That(Path.Count, Is.EqualTo(keys), Written());
        }

        /// <summary>From the arch it is three keys to the edge of the Bank pad, on every plaza.</summary>
        /// <param name="plaza">The plaza.</param>
        [TestCase(AreaId.Plaza1)]
        [TestCase(AreaId.Plaza2)]
        public void FromTheArchItIsThreeKeysToThePad(AreaId plaza)
        {
            TestFloor.Map.Space.ToWorld(plaza, 0.2f, 0f, out float x, out _, out float z);
            Assert.That(Path.Lay(plaza, x, z, Pad), Is.True);
            Assert.That(Path.Count, Is.InRange(2, 3), Written());
            Assert.That(IndexOf(Path.Start), Is.EqualTo(3), "the first key behind the arch lies under Tavi");
        }

        /// <summary>On the runway the path keeps to the middle column, from the key in front of Tavi to S1.</summary>
        [Test]
        public void OnTheRunwayItKeepsToTheMiddle()
        {
            Path.Lay(AreaId.Hall, 0f, 0f, Gate);
            KeyData keys = TestFloor.Map.KeysOf(AreaId.Hall);
            for (int i = 0; i < Path.Count; i++)
            {
                int k = IndexOf(Path.KeyAt(i));
                Assert.That(keys.u[k], Is.Zero.Within(0.01f), Written());
                Assert.That(keys.m[k], Is.EqualTo(2f * (i + 1)).Within(0.01f), Written());
            }
        }

        /// <summary>From every key of the hall it goes round the shoe stands and the training bays: a lit key there would be hidden.</summary>
        /// <param name="toGate">To Gate 1 instead of the training bay.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ItGoesRoundTheStands(bool toGate)
        {
            KeyMap map = TestFloor.Map;
            AreaData hall = map.Space.Data(AreaId.Hall);
            KeyData keys = map.KeysOf(AreaId.Hall);
            for (int k = 0; k < map.CountOf(AreaId.Hall); k++)
            {
                map.Space.ToWorld(AreaId.Hall, keys.m[k], keys.u[k], out float x, out _, out float z);
                Path.Lay(AreaId.Hall, x, z, toGate ? Gate : Bay);
                for (int i = 0; i < Path.Count; i++)
                {
                    int on = IndexOf(Path.KeyAt(i));
                    foreach (SpotData stand in hall.stands)
                    {
                        Assert.That(Distance(stand, keys, on), Is.GreaterThan(0.9), k + ": " + Written());
                    }

                    foreach (SpotData bay in hall.bays)
                    {
                        Assert.That(Distance(bay, keys, on), Is.GreaterThan(1.4), k + ": " + Written());
                    }
                }
            }
        }

        /// <summary>
        /// From every key of the hall and the plazas: neighbour after neighbour, never on a sign or under a stand, at most 12 keys, and no
        /// shorter way exists: from its first key the way is one key shorter.
        /// </summary>
        /// <param name="area">Area of Tavi.</param>
        /// <param name="toGate">To Gate 1 instead of the training bay or the pad.</param>
        [TestCase(AreaId.Hall, false)]
        [TestCase(AreaId.Hall, true)]
        [TestCase(AreaId.Plaza1, false)]
        [TestCase(AreaId.Plaza2, false)]
        [TestCase(AreaId.Plaza3, false)]
        public void FromEveryKeyThePathIsAChainOfOpenKeys(AreaId area, bool toGate)
        {
            KeyMap map = TestFloor.Map;
            PathGoal goal = area != AreaId.Hall ? Pad : toGate ? Gate : Bay;
            var neighbours = new KeyNeighbours(map);
            var further = new KeyPath(map);
            KeyData keys = map.KeysOf(area);
            int laid = 0;
            for (int k = 0; k < map.CountOf(area); k++)
            {
                map.Space.ToWorld(area, keys.m[k], keys.u[k], out float x, out _, out float z);
                bool there = Path.IsAt(area, x, z, goal);
                Assert.That(Path.Lay(area, x, z, goal), Is.EqualTo(!there), "key " + k);
                if (there)
                {
                    continue;
                }

                laid++;
                int before = k;
                Assert.That(Path.Count, Is.InRange(1, KeyPath.Most));
                for (int i = 0; i < Path.Count; i++)
                {
                    int next = IndexOf(Path.KeyAt(i));
                    KeyLook look = map.LookOf(area, next);
                    Assert.That(neighbours.Touch(area, before, next), Is.True, k + ": " + Written());
                    Assert.That(Path.IsOpen(area, next), Is.True, k + ": " + Written());
                    Assert.That(look.Ink == GlyphInk.Aqua || look.Paint != CapPaint.Zone, Is.False, k + ": " + Written());
                    before = next;
                }

                map.Space.ToWorld(area, keys.m[before], keys.u[before], out x, out _, out z);
                Assert.That(Path.Count == KeyPath.Most || Path.IsAt(area, x, z, goal), Is.True, k + ": " + Written());
                if (Path.Count == KeyPath.Most)
                {
                    continue;
                }

                int first = IndexOf(Path.KeyAt(0));
                map.Space.ToWorld(area, keys.m[first], keys.u[first], out x, out _, out z);
                further.Lay(area, x, z, goal);
                Assert.That(further.Count, Is.EqualTo(Path.Count - 1), k + ": " + Written());
            }

            Assert.That(laid, Is.GreaterThan(50));
        }

        /// <summary>A key at rest has its neighbours on its four sides: across a seam, across the snow to the Charge Loop, never at a corner.</summary>
        [Test]
        public void NeighboursLieSideBySide()
        {
            KeyMap map = TestFloor.Map;
            var neighbours = new KeyNeighbours(map);
            int middle = At(0f, 24f), corner = At(-2f, 22f), beside = At(-2f, 24f), loop = At(0f, 27.5f), rim = At(0f, 29.9f);
            Assert.That(neighbours.Touch(AreaId.Hall, middle, beside), Is.True, "across a seam");
            Assert.That(neighbours.Touch(AreaId.Hall, middle, corner), Is.False, "at a corner");
            Assert.That(neighbours.Touch(AreaId.Hall, middle, loop), Is.True, "across the snow");
            Assert.That(neighbours.Touch(AreaId.Hall, loop, rim), Is.True, "loop and rim");
            Assert.That(neighbours.Touch(AreaId.Hall, middle, rim), Is.False, "not over a key");
            for (int k = 0; k < map.CountOf(AreaId.Hall); k++)
            {
                for (int i = 0; i < neighbours.CountOf(AreaId.Hall, k); i++)
                {
                    int other = neighbours.Of(AreaId.Hall, k, i);
                    Assert.That(other, Is.Not.EqualTo(k));
                    Assert.That(neighbours.Touch(AreaId.Hall, other, k), Is.True, k + " and " + other);
                }
            }
        }

        /// <summary>Never in a zone: no key of a zone has a path, whatever the goal.</summary>
        /// <param name="zone">The zone.</param>
        [TestCase(AreaId.Zone1)]
        [TestCase(AreaId.Zone2)]
        [TestCase(AreaId.Zone3)]
        public void AZoneHasNoPath(AreaId zone)
        {
            TestFloor.Map.Space.ToWorld(zone, 5f, 0f, out float x, out _, out float z);
            Assert.That(Path.Lay(zone, x, z, Gate), Is.False);
            Assert.That(Path.Count, Is.Zero);
            Assert.That(KeyNeighbours.IsSafe(zone), Is.False);
        }

        /// <summary>One key beside the path is still near it, two keys are not.</summary>
        [Test]
        public void OneKeyBesideThePathIsStillNear()
        {
            Path.Lay(AreaId.Hall, 0f, 0f, Gate);
            KeyMap map = TestFloor.Map;
            Assert.That(Path.IsNear(map.Find(AreaId.Hall, 0f, 0f)), Is.True, "where it began");
            Assert.That(Path.IsNear(map.Find(AreaId.Hall, 0f, 12f)), Is.True, "on it");
            Assert.That(Path.IsNear(map.Find(AreaId.Hall, 2f, 12f)), Is.True, "one beside it");
            Assert.That(Path.IsNear(map.Find(AreaId.Hall, 4f, 12f)), Is.False, "two beside it");
            Path.Forget();
            Assert.That(Path.IsNear(map.Find(AreaId.Hall, 0f, 12f)), Is.False, "no path");
        }

        /// <summary>Key under a point of the hall.</summary>
        private static int At(float x, float z)
        {
            return IndexOf(TestFloor.Map.Find(AreaId.Hall, x, z));
        }

        private static double Distance(SpotData spot, KeyData keys, int index)
        {
            double dx = -keys.u[index] - spot.at[0], dz = keys.m[index] - spot.at[1];
            return Math.Sqrt((dx * dx) + (dz * dz));
        }

        private static int IndexOf(int key)
        {
            Assert.That(TestFloor.Map.TryResolve(key, out _, out int index), Is.True);
            return index;
        }

        private static string Written()
        {
            var places = new List<string>();
            for (int i = 0; i < Path.Count; i++)
            {
                TestFloor.Map.TryResolve(Path.KeyAt(i), out AreaId area, out int index);
                KeyData keys = TestFloor.Map.KeysOf(area);
                places.Add("(" + Math.Round(-keys.u[index], 1) + ", " + Math.Round(keys.m[index], 1) + ")");
            }

            return string.Join(" ", places);
        }

        private static PathGoal Bay => PathGoal.Bay(TestFloor.Map.Space.Data(AreaId.Hall));

        private static PathGoal Gate => PathGoal.Gate(TestFloor.Map.Space.Data(AreaId.Hall));

        private static PathGoal Pad => PathGoal.Pad(TestFloor.Map.Space.Data(AreaId.Plaza1));
    }
}
