using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Floor;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>Fireworks, paper and the light of a beacon: how many pieces, how they fly and what "Less motion" leaves. No engine.</summary>
    public sealed class FinaleTests
    {
        private const float Frame = 1f / 60f;

        // Budget of a whole picture, and what the finish leaves free of it: the snow of one foot.
        private const int MostParticles = 300, Spare = 10;

        private const float High = 12f;

        private static readonly Vector3 Sky = new Vector3(0f, 24f, 40f);

        /// <summary>The richest finish and all beacons at once stay in the pool, and with all the snow in the budget.</summary>
        /// <param name="still">With "Less motion".</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheFinishStaysInTheBudget(bool still)
        {
            SnowTiersData snow = TestFloor.Snow();
            Assert.That(snow.pool + snow.flakes + FinaleSource.Most, Is.LessThanOrEqualTo(MostParticles - Spare));
            FinaleSource source = Source(still);
            source.Celebrate(Sky, 10f, Vector3.zero, 7f, 10f);
            int most = 0;
            for (float time = 0f; time < 12f; time += Frame)
            {
                source.Tick(Frame);
                most = Math.Max(most, source.Pool.Count);
            }

            Assert.That(source.Celebrates, Is.False);
            Console.WriteLine("most pieces: " + most);
            Assert.That(most, still ? Is.InRange(8, 40) : Is.InRange(60, FinaleSource.Most));
            for (int i = 0; i < 20; i++)
            {
                source.Light(Vector3.zero, 1f);
                source.Burst(Sky, default);
            }

            Assert.That(source.Pool.Count, Is.LessThanOrEqualTo(FinaleSource.Most), "a full pool refuses");
        }

        /// <summary>A rocket comes to rest at its top, and there a firework opens in its colour.</summary>
        [Test]
        public void ARocketOpensAtItsTop()
        {
            FinaleSource source = Source(false);
            source.Launch(Vector3.zero, High);
            Assert.That(source.Pool.Count, Is.EqualTo(1));
            Color32 colour = source.Pool.At(0).Colour;
            float last = 0f;
            for (float time = 0f; source.Pool.Count == 1; time += Frame)
            {
                Assert.That(time, Is.LessThan(FinaleSource.RiseLasts + (2f * Frame)));
                FinaleBit rocket = source.Pool.At(0);
                Assert.That(rocket.Position.y, Is.GreaterThanOrEqualTo(last - 0.05f), "it only rises");
                last = rocket.Position.y;
                source.Tick(Frame);
            }

            Assert.That(last, Is.EqualTo(High).Within(0.5f));
            Assert.That(source.Pool.Count, Is.EqualTo(FinaleSource.FirePieces));
            for (int i = 0; i < source.Pool.Count; i++)
            {
                Assert.That(source.Pool.At(i).Colour, Is.EqualTo(colour));
                Assert.That((source.Pool.At(i).Position - new Vector3(0f, last, 0f)).magnitude, Is.LessThan(0.5f));
            }
        }

        /// <summary>The rays of a firework go evenly to all sides of the picture, and it opens fast and then rests.</summary>
        /// <param name="still">With "Less motion".</param>
        [TestCase(false)]
        [TestCase(true)]
        public void AFireworkIsRound(bool still)
        {
            FinaleSource source = Source(still);
            source.Burst(Vector3.zero, default);
            var angles = new List<double>();
            for (int i = 0; i < source.Pool.Count; i++)
            {
                FinaleBit bit = source.Pool.At(i);
                if (bit.Form == FinaleForm.Ray)
                {
                    Assert.That(bit.Way.magnitude, Is.EqualTo(1f).Within(0.001f));
                    double angle = Math.Atan2(bit.Way.y, bit.Way.x) * 180.0 / Math.PI;
                    angles.Add(angle < 0.0 ? angle + 180.0 : angle);
                    float start = bit.Size;
                    bit.Age = 0.3f * bit.Life;
                    Assert.That((bit.Size - start) / (bit.End - start), Is.GreaterThan(0.7f), "open after a third of its time");
                }
            }

            // Each goes to two sides, so half a turn holds all of them.
            angles.Sort();
            Assert.That(angles, Has.Count.EqualTo(still ? FinaleSource.CalmFirePieces : FinaleSource.FirePieces - 1));
            for (int i = 0; i < angles.Count; i++)
            {
                double next = i + 1 < angles.Count ? angles[i + 1] : angles[0] + 180.0;
                Assert.That(next - angles[i], Is.EqualTo(180.0 / angles.Count).Within(0.5));
            }
        }

        /// <summary>
        /// Picture 12 has five fireworks in the sky at the same time. So has the finish once it runs, and none loses rays because the pool is full.
        /// </summary>
        [Test]
        public void SomeFireworksAreOpenAtOnce()
        {
            FinaleSource source = Source(false);
            source.Celebrate(Sky, 40f, Vector3.zero, 7f, 20f);
            int fewest = int.MaxValue;
            for (float time = 0f; time < 20f; time += Frame)
            {
                source.Tick(Frame);
                Assert.That(source.Pool.Count, Is.LessThan(FinaleSource.Most), "room for all at " + time + " s");
                var middles = new HashSet<Vector3>();
                for (int i = 0; i < source.Pool.Count; i++)
                {
                    FinaleBit bit = source.Pool.At(i);
                    if (bit.Form == FinaleForm.Ray && bit.Alpha > 0.1f)
                    {
                        middles.Add(bit.Position);
                    }
                }

                fewest = time > 4f ? Math.Min(fewest, middles.Count) : fewest;
            }

            Assert.That(fewest, Is.GreaterThanOrEqualTo(4));
        }

        /// <summary>The first rain is the richest one, and there is paper low enough for the picture from its start. "Less motion" has no such rain.</summary>
        /// <param name="still">With "Less motion".</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheFirstRainIsTheRichest(bool still)
        {
            FinaleSource source = Source(still);
            source.Celebrate(Sky, 40f, Vector3.zero, 7f, 20f);
            source.Tick(Frame);
            int papers = 0;
            float lowest = float.MaxValue;
            for (int i = 0; i < source.Pool.Count; i++)
            {
                FinaleBit bit = source.Pool.At(i);
                if (bit.Form == FinaleForm.Paper)
                {
                    papers++;
                    lowest = Math.Min(lowest, bit.Position.y);
                }
            }

            Assert.That(papers, Is.EqualTo(still ? FinaleSource.CalmPaperPieces : FinaleSource.FirstPaper));
            Assert.That(lowest, still ? Is.GreaterThan(4.9f) : Is.LessThan(4f));
        }

        /// <summary>With "Less motion" there are few pieces and slow ones: no rocket, no flash, no ring, and paper that does not turn.</summary>
        [Test]
        public void LessMotionIsCalm()
        {
            FinaleSource source = Source(true);
            source.Launch(Vector3.zero, High);
            Assert.That(source.Pool.Count, Is.EqualTo(FinaleSource.CalmFirePieces));
            source.Rain(Vector3.zero, 5f);
            Assert.That(source.Pool.Count, Is.EqualTo(FinaleSource.CalmFirePieces + FinaleSource.CalmPaperPieces));
            source.Light(Vector3.zero, 1f);
            Assert.That(source.Pool.Count, Is.EqualTo(FinaleSource.CalmFirePieces + FinaleSource.CalmPaperPieces + FinaleSource.CalmBeaconPieces));
            int glows = 0;
            for (int i = 0; i < source.Pool.Count; i++)
            {
                FinaleBit bit = source.Pool.At(i);
                Assert.That(bit.Velocity.magnitude, Is.LessThanOrEqualTo(4.51f));
                Assert.That(bit.TurnRate, Is.Zero);
                Assert.That(bit.Form, Is.Not.EqualTo(FinaleForm.Rocket).And.Not.EqualTo(FinaleForm.Ring));
                glows += bit.Form == FinaleForm.Glow ? 1 : 0;
            }

            Assert.That(glows, Is.EqualTo(1), "the light of the beacon alone");
        }

        /// <summary>Paper sinks to the ground beside Tavi and not into it.</summary>
        [Test]
        public void PaperEndsOnTheGround()
        {
            var ground = new Vector3(2f, 73f, 2300f);
            FinaleSource source = Source(false);
            source.Rain(ground, 7f);
            Assert.That(source.Pool.Count, Is.EqualTo(FinaleSource.PaperPieces));
            while (source.Pool.Count > 0)
            {
                source.Tick(Frame);
                for (int i = 0; i < source.Pool.Count; i++)
                {
                    Vector3 at = source.Pool.At(i).Position - ground;
                    Assert.That(at.y, Is.InRange(-0.05f, 8.6f));
                    Assert.That(Math.Max(Math.Abs(at.x), Math.Abs(at.z)), Is.LessThan(8f));
                }
            }
        }

        /// <summary>Coral means danger, and there is none any more.</summary>
        [Test]
        public void NothingIsCoral()
        {
            Color32 coral = TestFloor.Palette.Colour("coral");
            FinaleSource source = Source(false);
            source.Celebrate(Sky, 10f, Vector3.zero, 7f, 8f);
            source.Light(Vector3.zero, 1f);
            var colours = new HashSet<Color32>();
            for (float time = 0f; time < 8f; time += Frame)
            {
                source.Tick(Frame);
                for (int i = 0; i < source.Pool.Count; i++)
                {
                    colours.Add(source.Pool.At(i).Colour);
                }
            }

            Assert.That(colours.Count, Is.GreaterThanOrEqualTo(7), "it is colourful");
            Assert.That(colours, Has.None.EqualTo(coral));
        }

        /// <summary>The cards take the right pictures of the atlas.</summary>
        [Test]
        public void TheCellsAreThoseOfTheAtlas()
        {
            VfxCells cells = AreaReader.ReadFile<VfxCells>("Art/vfx-cells.json");
            Assert.That(cells.columns, Is.EqualTo(4));
            Assert.That(cells.rows, Is.EqualTo(4));
            foreach ((int cell, string name) in new[] { (FinaleCards.SparkCell, "spark"), (FinaleCards.GlowCell, "glow"), (FinaleCards.RingCell, "ring"),
                (FinaleCards.RocketCell, "blob"), (FinaleCards.PaperCell, "solid") })
            {
                Assert.That(cells.name[cell], Is.EqualTo(name));
                Assert.That(cells.tint[cell], Is.EqualTo(1), name + " takes the colour of its piece");
            }
        }

        /// <summary>A card faces the camera, has the size of its piece, fades when it comes near, and paper is drawn over the lights.</summary>
        [Test]
        public void CardsFaceTheCamera()
        {
            var pool = new FinalePool(4);
            var camera = new Vector3(0f, 3f, -10f);
            pool.Add(Bit(FinaleForm.Paper, new Vector3(1f, 2f, 0f)));
            pool.Add(Bit(FinaleForm.Spark, new Vector3(-3f, 5f, 4f)));
            pool.Add(Bit(FinaleForm.Spark, camera + new Vector3(0f, 0f, 1.5f)));
            pool.Add(Bit(FinaleForm.Spark, camera + new Vector3(0f, 0f, 0.5f)));
            var cards = new FinaleCards(4);
            cards.Write(pool, camera);
            Assert.That(cards.Count, Is.EqualTo(3), "one is in the lens");
            CardVertex[] all = cards.Vertices;
            Vector3 right = all[3].Position - all[0].Position;
            Vector3 up = all[1].Position - all[0].Position;
            Vector3 middle = (all[0].Position + all[2].Position) * 0.5f;
            Assert.That(right.magnitude, Is.EqualTo(1f).Within(0.001f));
            Assert.That(up.magnitude, Is.EqualTo(1f).Within(0.001f));
            Assert.That(Vector3.Cross(up, right).normalized == (middle - camera).normalized || Vector3.Cross(right, up).normalized == (middle - camera).normalized, Is.True, "square to the view");
            Assert.That(all[0].Colour.a, Is.EqualTo(255));
            Assert.That(all[4].Colour.a, Is.InRange(1, 254), "half gone near the lens");
            Assert.That(all[8].Colour, Is.EqualTo((Color32)new Color32(10, 20, 30, 255)), "the paper comes last");
        }

        /// <summary>
        /// A ray goes from tip to tip through the middle of the firework, lies below the other lights, and has the coordinates and the measures by
        /// which SR/Particle draws its lights.
        /// </summary>
        [Test]
        public void ARayGoesThroughTheMiddle()
        {
            var pool = new FinalePool(2);
            FinaleBit rocket = Bit(FinaleForm.Rocket, new Vector3(3f, 20f, 40f));
            FinaleBit ray = Bit(FinaleForm.Ray, rocket.Position);
            ray.Way = Vector3.right;
            ray.Start = ray.End = 2f;
            pool.Add(rocket);
            pool.Add(ray);
            var cards = new FinaleCards(2);
            cards.Write(pool, new Vector3(0f, 3f, 0f));
            Assert.That(cards.Count, Is.EqualTo(2));
            CardVertex[] all = cards.Vertices;
            Vector3 one = (all[0].Position + all[1].Position) * 0.5f;
            Vector3 other = (all[2].Position + all[3].Position) * 0.5f;
            Assert.That((((one + other) * 0.5f) - ray.Position).magnitude, Is.LessThan(0.001f), "the ray comes first");
            Assert.That((other - one - (2f * FinaleCards.RayReach * Vector3.right)).magnitude, Is.LessThan(0.001f), "a little longer than from light to light");
            Assert.That((all[1].Position - all[0].Position).magnitude, Is.EqualTo(2f * FinaleCards.RayHalf).Within(0.001f));

            // 2 and 3 as the half numbers of a vertex.
            const int Two = 0x4000, Three = 0x4200;
            Assert.That(FinaleCards.RayFrom, Is.EqualTo(2f));
            Assert.That((int)all[0].U, Is.EqualTo(Two));
            Assert.That((int)all[2].U, Is.EqualTo(Three));
            string shader = System.IO.File.ReadAllText(System.IO.Path.Combine(AreaReader.DataFolder(), "..", "Shaders", "SRParticle.shader"));
            foreach (float number in new[] { FinaleCards.RayReach, FinaleCards.RayHalf })
            {
                Assert.That(shader, Does.Contain("* " + number.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + ";"));
            }
        }

        /// <summary>The same calls give the same picture, so that pictures of the scene can be compared.</summary>
        [Test]
        public void ItIsTheSameEveryTime()
        {
            FinaleSource a = Source(false), b = Source(false);
            foreach (FinaleSource source in new[] { a, b })
            {
                source.Celebrate(Sky, 10f, Vector3.zero, 7f, 5f);
                for (int i = 0; i < 200; i++)
                {
                    source.Tick(Frame);
                }
            }

            Assert.That(a.Pool.Count, Is.EqualTo(b.Pool.Count).And.GreaterThan(0));
            for (int i = 0; i < a.Pool.Count; i++)
            {
                Assert.That(a.Pool.At(i).Position, Is.EqualTo(b.Pool.At(i).Position));
            }
        }

        private static FinaleBit Bit(FinaleForm form, Vector3 at)
        {
            return new FinaleBit { Position = at, Start = 1f, End = 1f, Life = 1f, Opacity = 1f, Colour = new Color32(10, 20, 30, 255), Form = form };
        }

        private static FinaleSource Source(bool still)
        {
            return new FinaleSource(TestFloor.Palette) { LessMotion = still };
        }

        /// <summary>Wire class of vfx-cells.json.</summary>
        public sealed class VfxCells
        {
            /// <summary>Schema.</summary>
            public string schema;

            /// <summary>Numbers of the picture.</summary>
            public int columns, rows, cellPixels, gutterPixels, count;

            /// <summary>Name of each cell.</summary>
            public string[] name;

            /// <summary>1 for a white cell that takes the colour of its piece.</summary>
            public int[] tint;
        }
    }
}
