using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The keys that travel on the belts of Belt Town: which key is under a foot, and where a key is. LEVEL_DESIGN.md 4.6.</summary>
    public sealed class KeyBeltTests
    {
        private const int Blocks = 4, Lanes = 3, Rows = 23;

        // Metres of a comb at both ends of a block, which hides a key that comes or goes.
        private const float Comb = 1f;

        private static readonly float[] From = { 10f, 66f, 122f, 178f };
        private static readonly float[] MiddleU = { 4f, 0f, -4f };

        /// <summary>Only the zones with belts have keys that travel: four blocks of 23 rows and three lanes in zone 6.</summary>
        [Test]
        public void OnlyBeltsTravel()
        {
            KeyMap map = Fresh(out KeyBelts belts);
            Assert.That(belts.Blocks, Is.EqualTo(Blocks));
            Assert.That(belts.Lanes, Is.EqualTo(Lanes));
            for (int i = 0; i < Blocks; i++)
            {
                belts.FirstOf(i, out int rows);
                Assert.That(rows, Is.EqualTo(Rows));
            }

            Assert.That(map.BeltsOf(AreaId.Zone5), Is.Null);
            Assert.That(map.BeltsOf(AreaId.Plaza6), Is.Null);
        }

        /// <summary>Belts that have not moved, and belts that have gone a whole round, change no answer of the map.</summary>
        [Test]
        public void AWholeRoundChangesNothing()
        {
            KeyMap still = Fresh(out _);
            KeyMap round = Fresh(out KeyBelts belts);
            MoveAll(belts, -3 * Rows * KeyBelts.Pitch);
            foreach (V3 at in Points(still))
            {
                Assert.That(round.Find(AreaId.Zone6, at.X, at.Z), Is.EqualTo(still.Find(AreaId.Zone6, at.X, at.Z)), "x " + at.X + " z " + at.Z);
            }
        }

        /// <summary>
        /// Whoever stands on a belt has the same key under his feet from one comb to the other, forwards and back, wherever he stands on it. The
        /// distance to that key stays the same as well.
        /// </summary>
        /// <param name="speed">Metres per second.</param>
        [TestCase(6f)]
        [TestCase(-10f)]
        public void TheKeyUnderHisFeetGoesWithHim(float speed)
        {
            KeyMap map = Fresh(out KeyBelts belts);
            for (int block = 0; block < Blocks; block++)
            {
                for (int lane = 1; lane <= Lanes; lane++)
                {
                    foreach (float aside in new[] { -1.4f, 0.3f, 1f })
                    {
                        belts.Move(block, lane, 0.7);
                        float start = From[block] + (speed > 0f ? Comb : (Rows * KeyBelts.Pitch) - Comb) + (speed * 0.01f);
                        float u = MiddleU[lane - 1] + aside;
                        int key = Find(map, start, u);
                        Assert.That(key, Is.GreaterThanOrEqualTo(0));
                        map.TryResolve(key, out _, out int index);
                        float away = map.Away(AreaId.Zone6, index, start, u);
                        for (int i = 1; i / 60f * System.Math.Abs(speed) < (Rows * KeyBelts.Pitch) - (2f * Comb) - 0.2f; i++)
                        {
                            float way = speed * i / 60f;
                            belts.Move(block, lane, 0.7 + way);
                            string where = "block " + (block + 1) + " lane " + lane + " m " + (start + way);
                            Assert.That(Find(map, start + way, u), Is.EqualTo(key), where);
                            Assert.That(map.Away(AreaId.Zone6, index, start + way, u), Is.EqualTo(away).Within(1e-3f), where);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// However far each belt has gone, every place holds one key and every key has one place; the picture never stands more than a metre
        /// beside it. A belt tells that its keys lie elsewhere once for each row that passes.
        /// </summary>
        [Test]
        public void EveryPlaceHoldsOneKey()
        {
            Fresh(out KeyBelts belts);
            int changes = 0;
            for (int i = 0; i < 600; i++)
            {
                changes += belts.Move(1, 2, -i / 6.0) ? 1 : 0;
                belts.Move(1, 1, i / 10.0);
                var places = new HashSet<int>();
                int first = belts.FirstOf(1, out int rows);
                for (int key = first; key < first + (rows * Lanes * 2); key++)
                {
                    int place = belts.PlaceOf(key, out float rest);
                    Assert.That(rest, Is.InRange(-1f, 1f));
                    Assert.That(place, Is.InRange(first, first + (rows * Lanes * 2) - 1));
                    Assert.That(belts.KeyIn(place), Is.EqualTo(key));
                    Assert.That(places.Add(place), Is.True);
                    Assert.That((place - first) % (Lanes * 2), Is.EqualTo((key - first) % (Lanes * 2)), "it stays on its belt");
                }
            }

            Assert.That(changes, Is.EqualTo(50), "99.8 m back");
        }

        /// <summary>
        /// A belt goes on from row to row, so every row takes its shape from the first one: the same column, and in the snow the same point behind
        /// the border before it. A border is one point for both of its rows, and what does not travel keeps its own shape.
        /// </summary>
        [Test]
        public void EveryRowHasTheShapeOfTheFirst()
        {
            KeyMap map = Fresh(out KeyBelts belts);
            KeyData data = map.KeysOf(AreaId.Zone6);
            for (int block = 0; block < Blocks; block++)
            {
                int first = belts.FirstOf(block, out int rows);
                for (int k = first; k < first + (rows * Lanes * 2); k++)
                {
                    int row = (k - first) / (Lanes * 2);
                    int like = belts.LikeOf(k);
                    Assert.That(like, Is.EqualTo(first + ((k - first) % (Lanes * 2))));
                    Assert.That(data.u[like], Is.EqualTo(data.u[k]));
                    float near = From[block] + (row * KeyBelts.Pitch);
                    Assert.That(belts.Along(k, near), Is.EqualTo(From[block]), "the border before row " + row);
                    Assert.That(belts.Along(k, near + 0.7f), Is.EqualTo(From[block] + 0.7f).Within(1e-4f));
                    bool last = row == rows - 1;
                    Assert.That(belts.Along(k, near + KeyBelts.Pitch), Is.EqualTo(last ? near + KeyBelts.Pitch : From[block]), "the border behind row " + row);
                }
            }

            int still = belts.FirstOf(0, out _) - 1;
            Assert.That(belts.LikeOf(still), Is.EqualTo(still));
            Assert.That(belts.Along(still, 7.3f), Is.EqualTo(7.3f));
        }

        /// <summary>A wave finds the keys where they are now: from the middle of a key that has travelled, that key is at 0 m.</summary>
        [Test]
        public void AWaveFindsKeysWhereTheyAre()
        {
            KeyMap map = Fresh(out KeyBelts belts);
            MoveAll(belts, 13.3);
            var keys = new List<int>();
            var distances = new List<float>();
            KeyData data = map.KeysOf(AreaId.Zone6);
            int index = belts.FirstOf(2, out _) + 31;
            int place = belts.PlaceOf(index, out float rest);
            V3 at = World(map, data.m[place] + rest, data.u[place]);
            map.Within(AreaId.Zone6, at.X, at.Z, 3f, keys, distances);
            int own = keys.IndexOf(map.KeyOf(AreaId.Zone6, index));
            Assert.That(own, Is.GreaterThanOrEqualTo(0));
            Assert.That(distances[own], Is.EqualTo(0f).Within(1e-3f));
            Assert.That(map.Find(AreaId.Zone6, at.X, at.Z), Is.EqualTo(keys[own]));
        }

        private static KeyMap Fresh(out KeyBelts belts)
        {
            var map = new KeyMap(new AreaSpace(TestFloor.WholeAreas()), TestFloor.WholeKeys());
            belts = map.BeltsOf(AreaId.Zone6);
            return map;
        }

        private static void MoveAll(KeyBelts belts, double metres)
        {
            for (int block = 0; block < Blocks; block++)
            {
                for (int lane = 1; lane <= Lanes; lane++)
                {
                    belts.Move(block, lane, metres);
                }
            }
        }

        private static IEnumerable<V3> Points(KeyMap map)
        {
            for (float m = 0.3f; m < 224f; m += 0.7f)
            {
                for (float u = -5.8f; u < 5.9f; u += 0.9f)
                {
                    yield return World(map, m, u);
                }
            }
        }

        private static V3 World(KeyMap map, float m, float u)
        {
            map.Space.ToWorld(AreaId.Zone6, m, u, out float x, out float y, out float z);
            return new V3(x, y, z);
        }

        private static int Find(KeyMap map, float m, float u)
        {
            V3 at = World(map, m, u);
            return map.Find(AreaId.Zone6, at.X, at.Z);
        }
    }
}
