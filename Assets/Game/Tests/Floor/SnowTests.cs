using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>B4 and B5: how much snow a step throws, who is refused, and what a danger mark forbids. No engine.</summary>
    public sealed class SnowTests
    {
        private const float Frame = 1f / 60f;

        private static readonly Vector3 Foot = new Vector3(0f, 0f, 60f);
        private static readonly Vector3 Camera = new Vector3(0f, 3.4f, 53f);
        private static readonly Vector3 Ahead = new Vector3(0f, 0f, 12f);

        /// <summary>Pieces of one step of Tavi: eight rim pops, more puffs and clods with speed, and streaks of powder at a run.</summary>
        /// <param name="speed">Speed in m/s.</param>
        /// <param name="all">Pieces.</param>
        /// <param name="clods">Clods among them.</param>
        [TestCase(6f, 16, 5)]
        [TestCase(12f, 22, 7)]
        [TestCase(24f, 32, 11)]
        public void AStepThrowsMoreSnowWithSpeed(float speed, int all, int clods)
        {
            SnowSource source = Stepped(speed, SnowTuning.DefaultSet);
            Assert.That(source.Kick.Count, Is.EqualTo(all));
            Assert.That(Count(source.Kick, SnowForm.Clod), Is.EqualTo(clods));
        }

        /// <summary>The puffs of a step cover at least 2.7 times the area at top speed.</summary>
        [Test]
        public void PuffsGrowWithSpeed()
        {
            Assert.That(PuffArea(24f) / PuffArea(6f), Is.GreaterThanOrEqualTo(2.7f));
        }

        /// <summary>Snow is visible: lumps rise to at least 0.4 m, and the puffs move away from the feet.</summary>
        /// <param name="speed">Speed in m/s.</param>
        [TestCase(6f)]
        [TestCase(12f)]
        [TestCase(24f)]
        public void SnowReallyBouncesUp(float speed)
        {
            SnowSource source = Stepped(speed, SnowTuning.DefaultSet);
            float highest = 0f;
            for (int i = 0; i < 40; i++)
            {
                source.Tick(Camera + new Vector3(0f, 0f, speed * i * Frame), Frame);
                for (int k = 0; k < source.Kick.Count; k++)
                {
                    highest = Math.Max(highest, source.Kick.At(k).Position.y);
                }
            }

            Assert.That(highest, Is.GreaterThan(0.4f));
        }

        /// <summary>
        /// No piece lives longer than 0.7 s, and none covers the road when the camera, which follows at the same speed, comes up to it:
        /// with the pose of the player camera (GDD.md section 3) no card in the picture is nearer than 1.2 m or higher than 40% of the
        /// picture at any moment of its life.
        /// </summary>
        /// <param name="speed">Speed in m/s.</param>
        /// <param name="back">Distance of the camera behind the runner.</param>
        /// <param name="up">Its height.</param>
        /// <param name="aim">Metres ahead of the runner at which it looks.</param>
        /// <param name="fieldOfView">Degrees from the lower to the upper edge of the picture.</param>
        [TestCase(6f, 6.5f, 3.4f, 5.5f, 50f)]
        [TestCase(12f, 7.17f, 3.6f, 7.67f, 53.3f)]
        [TestCase(24f, 8.5f, 4f, 12f, 60f)]
        public void NothingFliesIntoTheLens(float speed, float back, float up, float aim, float fieldOfView)
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Tick(Foot + new Vector3(0f, up, -back), 0f);
            source.Flakes.Clear();
            for (int i = 0; i < 12; i++)
            {
                source.Step(Foot + new Vector3(i % 2 == 0 ? -0.2f : 0.2f, 0f, 0f), new Vector3(0f, 0f, speed), SnowRank.Tavi, Rim(Foot.z));
                if (source.Kick.Count > source.Kick.Capacity - 34)
                {
                    break;
                }
            }

            for (int i = 0; i < source.Kick.Count; i++)
            {
                Assert.That(source.Kick.At(i).Life, Is.LessThanOrEqualTo(0.7f));
            }

            var cards = new SnowCards(source.Kick.Capacity);
            var none = new SnowPool(1);
            Vector3 ahead = new Vector3(0f, -up, back + aim).normalized;
            Vector3 above = Vector3.Cross(ahead, Vector3.right);
            float half = (float)Math.Tan(fieldOfView * Math.PI / 360.0);
            float nearest = float.MaxValue;
            float largest = 0f;
            for (int frame = 1; source.Kick.Count > 0; frame++)
            {
                Vector3 eye = Foot + new Vector3(0f, up, (speed * frame * Frame) - back);
                source.Tick(eye, Frame);
                source.Flakes.Clear();
                cards.Write(source.Kick, none, eye, new Color32(255, 255, 255, 255));
                for (int i = 0; i < cards.Count; i++)
                {
                    float low = float.MaxValue;
                    float high = float.MinValue;
                    for (int part = 0; part <= 16; part++)
                    {
                        // Along the middle of the card, because the tail of a streak runs out of the picture below the camera.
                        Vector3 from = (cards.Vertices[i * 4].Position + cards.Vertices[(i * 4) + 3].Position) * 0.5f;
                        Vector3 to = (cards.Vertices[(i * 4) + 1].Position + cards.Vertices[(i * 4) + 2].Position) * 0.5f;
                        Vector3 at = from + ((to - from) * (part / 16f)) - eye;
                        float away = Vector3.Dot(at, ahead);
                        float height = away > 0.1f ? Vector3.Dot(at, above) / (away * half) : float.MaxValue;
                        if (Math.Abs(height) <= 1f)
                        {
                            low = Math.Min(low, height);
                            high = Math.Max(high, height);
                            nearest = Math.Min(nearest, away);
                        }
                    }

                    // From -1 at the lower edge of the picture to 1 at the upper one.
                    largest = Math.Max(largest, 0.5f * (high - low));
                }
            }

            Console.WriteLine(speed + " m/s: nearest card in the picture " + nearest + " m, highest " + largest + " of the picture");
            Assert.That(nearest, Is.GreaterThan(1.2f));
            Assert.That(largest, Is.LessThan(0.4f));
        }

        /// <summary>A near co-player gives two puffs and three clods, a far one a puff and a clod, one beyond 30 m nothing.</summary>
        [Test]
        public void CoPlayersThrowLess()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Tavi = Foot;
            source.Step(Foot + new Vector3(3f, 0f, 0f), new Vector3(0f, 0f, 9f), SnowRank.CrewNear, null);
            Assert.That(source.Kick.Count, Is.EqualTo(5));
            source.Kick.Clear();
            source.Step(Foot + new Vector3(3f, 0f, 20f), new Vector3(0f, 0f, 9f), SnowRank.CrewFar, null);
            Assert.That(source.Kick.Count, Is.EqualTo(2));
            source.Kick.Clear();
            source.Step(Foot + new Vector3(3f, 0f, 31f), new Vector3(0f, 0f, 9f), SnowRank.CrewFar, null);
            Assert.That(source.Kick.Count, Is.Zero);
        }

        /// <summary>A full pool refuses the far crew first, then the near crew, then dangers, and never Tavi.</summary>
        [Test]
        public void AFullPoolRefusesInOrder()
        {
            var pool = new SnowPool(4);
            foreach (SnowRank rank in new[] { SnowRank.CrewFar, SnowRank.CrewNear, SnowRank.Danger, SnowRank.Tavi })
            {
                Assert.That(pool.Add(Bit(rank)));
            }

            Assert.That(pool.Add(Bit(SnowRank.CrewFar)), Is.False, "far crew into a full pool");
            Assert.That(pool.Add(Bit(SnowRank.CrewNear)), "near crew takes the place of far crew");
            Assert.That(Ranks(pool), Is.EqualTo("CrewNear CrewNear Danger Tavi"));
            Assert.That(pool.Add(Bit(SnowRank.CrewNear)), Is.False);
            Assert.That(pool.Add(Bit(SnowRank.Danger)));
            Assert.That(pool.Add(Bit(SnowRank.Danger)));
            Assert.That(pool.Add(Bit(SnowRank.Danger)), Is.False);
            for (int i = 0; i < 9; i++)
            {
                Assert.That(pool.Add(Bit(SnowRank.Tavi)), "Tavi is never refused");
            }

            Assert.That(Ranks(pool), Is.EqualTo("Tavi Tavi Tavi Tavi"));
        }

        /// <summary>The two pools have 128 and 24 places, and flakes never take a place of the feet.</summary>
        [Test]
        public void PoolsHaveTheirSize()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            for (int i = 0; i < 60; i++)
            {
                source.Tick(Camera, Frame);
            }

            Assert.That(source.Kick.Capacity, Is.EqualTo(128));
            Assert.That(source.Flakes.Capacity, Is.EqualTo(24));
            Assert.That(source.Flakes.Count, Is.EqualTo(24));
            Assert.That(source.Kick.Count, Is.Zero);
        }

        /// <summary>Events have the pieces of the plan.</summary>
        /// <param name="kind">Event.</param>
        /// <param name="puffs">Puffs.</param>
        /// <param name="clods">Clods.</param>
        [TestCase(SnowBurst.TakeOff, 6, 0)]
        [TestCase(SnowBurst.Land, 12, 6)]
        [TestCase(SnowBurst.LandShort, 8, 3)]
        [TestCase(SnowBurst.Poof, 16, 8)]
        [TestCase(SnowBurst.PoofOut, 8, 0)]
        [TestCase(SnowBurst.Tumble, 8, 0)]
        [TestCase(SnowBurst.ArrivalDrop, 8, 0)]
        [TestCase(SnowBurst.ArrivalHop, 8, 4)]
        [TestCase(SnowBurst.Stomp, 36, 0)]
        [TestCase(SnowBurst.Bank, 12, 0)]
        public void EventsHaveTheirSnow(SnowBurst kind, int puffs, int clods)
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Burst(kind, Foot, Vector3.zero, SnowRank.Tavi);
            Assert.That(Count(source.Kick, SnowForm.Puff), Is.EqualTo(puffs));
            Assert.That(Count(source.Kick, SnowForm.Clod), Is.EqualTo(clods));
        }

        /// <summary>
        /// A co-player's jump throws the same snow, but it takes no place from Tavi's or from a danger's in a full pool, and there is
        /// none beyond the distance at which its steps show snow. A stomp is a danger whoever is named.
        /// </summary>
        [Test]
        public void ACoPlayersLandingGivesWay()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Tavi = Foot;
            source.Burst(SnowBurst.Land, Foot + new Vector3(3f, 0f, 0f), Vector3.zero, SnowRank.CrewNear);
            Assert.That(source.Kick.Count, Is.EqualTo(18));
            Assert.That(CountOf(source.Kick, SnowRank.CrewNear), Is.EqualTo(18));
            source.Kick.Clear();
            source.Burst(SnowBurst.Land, Foot + new Vector3(3f, 0f, 12f), Vector3.zero, SnowRank.CrewNear);
            source.Burst(SnowBurst.TakeOff, Foot + new Vector3(3f, 0f, 31f), Vector3.zero, SnowRank.CrewFar);
            Assert.That(source.Kick.Count, Is.Zero, "too far away to be seen");
            source.Burst(SnowBurst.Stomp, Foot + new Vector3(3f, 0f, 40f), Vector3.zero, SnowRank.CrewFar);
            Assert.That(CountOf(source.Kick, SnowRank.Danger), Is.EqualTo(36));
            for (int i = 0; source.Kick.Count < source.Kick.Capacity || i < 3; i++)
            {
                source.Step(Foot, new Vector3(0f, 0f, 24f), SnowRank.Tavi, null);
            }

            int own = CountOf(source.Kick, SnowRank.Tavi);
            int danger = CountOf(source.Kick, SnowRank.Danger);
            Assert.That(own + danger, Is.EqualTo(source.Kick.Capacity));
            source.Burst(SnowBurst.Land, Foot + new Vector3(3f, 0f, 0f), Vector3.zero, SnowRank.CrewNear);
            source.Burst(SnowBurst.Land, Foot + new Vector3(3f, 0f, 0f), Vector3.zero, SnowRank.CrewFar);
            Assert.That(CountOf(source.Kick, SnowRank.Tavi), Is.EqualTo(own));
            Assert.That(CountOf(source.Kick, SnowRank.Danger), Is.EqualTo(danger));
        }

        /// <summary>
        /// The cloud over Klonk's landing never hides the coral ring, also in the step in which the ring is not yet, or no longer, in the
        /// list of marks: its puffs are at most 40% opaque by themselves. With both sets.
        /// </summary>
        /// <param name="set">Name of the set.</param>
        [TestCase(SnowTuning.DefaultSet)]
        [TestCase(SnowTuning.SoftSet)]
        public void TheStompCloudStaysThinWithoutAMark(string set)
        {
            SnowSource source = Source(set);
            source.SetMarks(new List<MarkArea>());
            source.Burst(SnowBurst.Stomp, Foot, Vector3.zero, SnowRank.Danger);
            int inside = 0;
            for (int i = 0; i < source.Kick.Count; i++)
            {
                SnowBit bit = source.Kick.At(i);
                if ((bit.Position - Foot).magnitude < 2.9f)
                {
                    Assert.That(bit.Opacity, Is.LessThanOrEqualTo(0.4f));
                    inside++;
                }
            }

            Assert.That(inside, Is.EqualTo(12));
        }

        /// <summary>The threat of a key and the three marks on the floor share one coral, and the palette has no second danger red.</summary>
        [Test]
        public void DangerHasOneColour()
        {
            Color32 coral = TestFloor.Palette.Colour("coral");
            Assert.That(new[] { coral.r, coral.g, coral.b }, Is.EqualTo(new byte[] { 0xFF, 0x4F, 0x4A }));
            Assert.That(Array.Find(TestFloor.Palette.colours, colour => colour.id == "danger"), Is.Null);
        }

        /// <summary>A tyre and a Spin Ring puff at their own pace.</summary>
        [Test]
        public void SpraysRepeat()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            Assert.That(source.Every(SnowSpray.SpinRing), Is.EqualTo(0.25f));
            Assert.That(source.Every(SnowSpray.Tyre), Is.EqualTo(0.1f));
            Assert.That(source.Every(SnowSpray.Ball), Is.EqualTo(0.03f));
            source.Spray(SnowSpray.Tyre, Foot, Vector3.zero);
            Assert.That(source.Kick.Count, Is.EqualTo(1));
            source.Spray(SnowSpray.Ball, Foot, new Vector3(0f, 0f, -20f));
            Assert.That(source.Kick.Count, Is.EqualTo(2));
            Assert.That(CountOf(source.Kick, SnowRank.Danger), Is.EqualTo(2));
        }

        /// <summary>
        /// A snowball bursts into powder and lumps, whole also over its own ring, which is over in this moment. With "Less motion" two puffs lie
        /// there. A tail and three bursts leave Tavi's feet their places.
        /// </summary>
        [Test]
        public void ASnowballBursts()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Shatter(Foot);
            Assert.That(Count(source.Kick, SnowForm.Puff), Is.EqualTo(18));
            Assert.That(Count(source.Kick, SnowForm.Clod), Is.EqualTo(12));
            Assert.That(CountOf(source.Kick, SnowRank.Danger), Is.EqualTo(30));
            source.LessMotion = true;
            source.Kick.Clear();
            source.Shatter(Foot);
            Assert.That(source.Kick.Count, Is.EqualTo(2));
            Assert.That(source.Kick.At(0).Velocity.magnitude, Is.Zero);
        }

        /// <summary>Inside a mark Tavi's step shows only its rim pops and the crew nothing; near it snow is at most 40% opaque.</summary>
        [Test]
        public void SnowNeverHidesAMark()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Space = TestFloor.Map.Space;
            source.Space.ToWorld(AreaId.Zone2, 30f, 0f, out float x, out float y, out float z);
            var inside = new Vector3(x, y, z);
            source.SetMarks(new List<MarkArea> { new MarkArea { Area = AreaId.Zone2, M = 30f, U = 0f, Radius = 3f } });
            Assert.That(source.DistanceToMark(inside), Is.EqualTo(-3f).Within(0.01f));
            source.Step(inside, new Vector3(0f, 0f, 12f), SnowRank.CrewNear, null);
            Assert.That(source.Kick.Count, Is.Zero);
            source.Step(inside, new Vector3(0f, 0f, 12f), SnowRank.Tavi, null);
            Assert.That(source.Kick.Count, Is.EqualTo(4));
            source.Kick.Clear();
            source.Step(inside + new Vector3(4.6f, 0f, 0f), new Vector3(0f, 0f, 12f), SnowRank.Tavi, null);
            Assert.That(source.Kick.Count, Is.EqualTo(22));
            for (int i = 0; i < source.Kick.Count; i++)
            {
                SnowBit bit = source.Kick.At(i);
                if (source.DistanceToMark(bit.Position) < 1f)
                {
                    Assert.That(bit.Opacity, Is.LessThanOrEqualTo(0.4f));
                }
            }
        }

        /// <summary>Tavi's own poof is the end of a run and shows whole, also inside the mark that hit him; the one of a co-player stays thin there.</summary>
        [Test]
        public void ThePoofOfTheEndShowsWhole()
        {
            float free = ThickestPoof(SnowRank.Tavi, false);
            Assert.That(free, Is.GreaterThan(0.4f));
            Assert.That(ThickestPoof(SnowRank.Tavi, true), Is.EqualTo(free));
            Assert.That(ThickestPoof(SnowRank.CrewNear, true), Is.LessThanOrEqualTo(0.4f));
        }

        /// <summary>The crown of the round Bank pad stands around the pad: no wall lies across it or away from it.</summary>
        [Test]
        public void TheCrownOfARoundPadIsRound()
        {
            const float radius = 1.2f;
            var crowns = new SnowCrown(new Color32(243, 247, 255, 255), new Color32(201, 205, 245, 255), new Color32(149, 145, 198, 255));
            var pad = new SnowRim { Centre = Vector3.zero, Right = new Vector3(radius, 0f, 0f), Forward = new Vector3(0f, 0f, radius), Round = true };
            Assert.That(crowns.Add(pad, Ahead, 1f, 1f, true));
            crowns.Tick(0.06f);
            int raised = 0;
            for (int i = 0; i < crowns.VerticesUsed; i++)
            {
                SurfaceVertex vertex = crowns.Vertices[i];
                if (vertex.Position.y > 0.01f)
                {
                    float away = new Vector2(vertex.Position.x, vertex.Position.z).magnitude;
                    Assert.That(away, Is.InRange(radius - 0.1f, radius + 0.8f));
                    raised++;
                }
            }

            Assert.That(raised, Is.GreaterThan(20));
        }

        /// <summary>Less motion: no snow at a step, no flakes, two still puffs at a landing, a still ring for Klonk.</summary>
        [Test]
        public void LessMotionStandsStill()
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.LessMotion = true;
            source.Tick(Camera, Frame);
            source.Step(Foot, new Vector3(0f, 0f, 12f), SnowRank.Tavi, null);
            Assert.That(source.Kick.Count + source.Flakes.Count, Is.Zero);
            source.Burst(SnowBurst.Land, Foot, Vector3.zero, SnowRank.Tavi);
            Assert.That(source.Kick.Count, Is.EqualTo(2));
            source.Burst(SnowBurst.Stomp, Foot, Vector3.zero, SnowRank.Tavi);
            Assert.That(source.Kick.Count, Is.EqualTo(26));
            for (int i = 0; i < source.Kick.Count; i++)
            {
                Assert.That(source.Kick.At(i).Velocity.magnitude, Is.Zero);
            }
        }

        /// <summary>The softer set is there for the comparison and really is softer.</summary>
        [Test]
        public void TheSoftSetIsSofter()
        {
            SnowTiersData values = TestFloor.Snow();
            Assert.That(SnowTuning.Find(values, SnowTuning.SoftSet), Is.Not.Null);
            Assert.That(values.sets[0].id, Is.EqualTo(SnowTuning.DefaultSet));
            Assert.That(Stepped(24f, SnowTuning.SoftSet).Kick.Count, Is.LessThan(Stepped(24f, SnowTuning.DefaultSet).Kick.Count));
        }

        /// <summary>Cards are drawn from the farthest to the nearest, one for each living piece.</summary>
        [Test]
        public void CardsAreSorted()
        {
            SnowSource source = Stepped(12f, SnowTuning.DefaultSet);
            source.Tick(Camera, 0.1f);
            var cards = new SnowCards(source.Kick.Capacity + source.Flakes.Capacity);
            cards.Write(source.Kick, source.Flakes, Camera, new Color32(255, 255, 255, 255));
            Assert.That(cards.Count, Is.EqualTo(source.Kick.Count + source.Flakes.Count));
            float last = float.MaxValue;
            for (int i = 0; i < cards.Count; i++)
            {
                Vector3 middle = (cards.Vertices[i * 4].Position + cards.Vertices[(i * 4) + 2].Position) * 0.5f;
                float distance = (middle - Camera).magnitude;
                Assert.That(distance, Is.LessThanOrEqualTo(last + 0.001f));
                last = distance;
            }
        }

        /// <summary>A crown stands up around a pressed key, higher with speed, and is gone after 0.55 s. A co-player takes only a free place.</summary>
        [Test]
        public void CrownsRiseAndSink()
        {
            var crowns = new SnowCrown(new Color32(243, 247, 255, 255), new Color32(201, 205, 245, 255), new Color32(149, 145, 198, 255));
            Assert.That(crowns.Add(Rim(0f), Ahead, 1f, 1f, true));
            crowns.Tick(0.06f);
            float fast = Highest(crowns);
            Assert.That(Highest(crowns, -1f), Is.GreaterThan(1.3f * Highest(crowns, 1f)), "behind the heel and before the toe");
            crowns.Clear();
            Assert.That(crowns.Add(Rim(0f), Ahead, 0f, 1f, true));
            crowns.Tick(0.06f);
            Assert.That(fast, Is.GreaterThan(Highest(crowns) * 1.4f));
            Assert.That(Highest(crowns), Is.GreaterThan(0.08f));
            for (int i = 1; i < SnowCrown.Capacity; i++)
            {
                Assert.That(crowns.Add(Rim(i * 2f), Ahead, 0f, 1f, false));
            }

            Assert.That(crowns.Add(Rim(40f), Ahead, 0f, 1f, false), Is.False);
            Assert.That(crowns.Add(Rim(40f), Ahead, 0f, 1f, true), Is.True);
            crowns.Tick(0.6f);
            Assert.That(crowns.IsActive, Is.False);
            Assert.That(crowns.Count, Is.Zero);
        }

        /// <summary>
        /// The crown of a co-player costs a third of the triangles and is as high and as wide as Tavi's. Whatever stands together, the
        /// triangles that are drawn lie in one piece and use only vertices that were just written.
        /// </summary>
        [Test]
        public void CrownsOfCoPlayersArePlain()
        {
            var fine = new SnowCrown(new Color32(243, 247, 255, 255), new Color32(201, 205, 245, 255), new Color32(149, 145, 198, 255));
            var plain = new SnowCrown(new Color32(243, 247, 255, 255), new Color32(201, 205, 245, 255), new Color32(149, 145, 198, 255));
            Assert.That(fine.Add(Rim(0f), Ahead, 1f, 1f, true));
            Assert.That(plain.Add(Rim(0f), Ahead, 1f, 1f, false));
            fine.Tick(0.06f);
            plain.Tick(0.06f);
            Assert.That(3 * plain.IndicesUsed, Is.LessThanOrEqualTo(fine.IndicesUsed));
            Bounds own = Around(fine, 0, fine.VerticesUsed);
            Bounds other = Around(plain, SnowCrown.VertexCount, plain.PlainVerticesUsed);
            Assert.That(other.max.y, Is.EqualTo(own.max.y).Within(0.08f), "height");
            Assert.That(other.size.x, Is.EqualTo(own.size.x).Within(0.05f), "width");
            Assert.That(other.size.z, Is.EqualTo(own.size.z).Within(0.05f), "depth");

            for (int i = 1; i <= 4; i++)
            {
                Assert.That(plain.Add(Rim(6f * i), Ahead, 1f, 1f, i % 2 == 0));
            }

            plain.Tick(0.02f);
            Assert.That(plain.Count, Is.EqualTo(5));
            ushort[] corners = SnowCrown.Indices();
            Assert.That(corners.Length, Is.EqualTo(SnowCrown.AllIndices));
            var used = new HashSet<int>();
            for (int i = plain.FirstIndex; i < plain.FirstIndex + plain.IndicesUsed; i++)
            {
                used.Add(corners[i]);
            }

            Assert.That(used.Count, Is.EqualTo(plain.VerticesUsed + plain.PlainVerticesUsed));
            foreach (int vertex in used)
            {
                Assert.That(vertex < plain.VerticesUsed || (vertex >= SnowCrown.VertexCount && vertex < SnowCrown.VertexCount + plain.PlainVerticesUsed), "vertex " + vertex);
            }
        }

        /// <summary>Only crowns that stand are drawn: they lie side by side at the start of the mesh, whichever of the eight places they have.</summary>
        [Test]
        public void OnlyStandingCrownsAreDrawn()
        {
            const int one = SnowCrown.IndexCount / SnowCrown.Capacity;
            var crowns = new SnowCrown(new Color32(243, 247, 255, 255), new Color32(201, 205, 245, 255), new Color32(149, 145, 198, 255));
            Assert.That(crowns.Count, Is.Zero, "at the start");
            Assert.That(crowns.Add(Rim(0f), Ahead, 1f, 1f, true));
            crowns.Tick(0.3f);
            Assert.That(crowns.IndicesUsed, Is.EqualTo(one), "one crown");
            Assert.That(crowns.Add(Rim(6f), Ahead, 1f, 1f, true));
            crowns.Tick(0.1f);
            Assert.That(crowns.IndicesUsed, Is.EqualTo(2 * one), "two crowns");
            crowns.Tick(0.2f);

            // The first one is over now. The second moves to its place and stands around its own key.
            Assert.That(crowns.IndicesUsed, Is.EqualTo(one), "the later crown alone");
            Assert.That(crowns.VerticesUsed, Is.EqualTo(SnowCrown.VertexCount / SnowCrown.Capacity));
            for (int i = 0; i < crowns.VerticesUsed; i++)
            {
                Assert.That(crowns.Vertices[i].Position.z, Is.InRange(4f, 8f), "vertex " + i);
            }

            Assert.That(Highest(crowns), Is.GreaterThan(0.05f));
        }

        private static SnowSource Source(string set)
        {
            return new SnowSource(TestFloor.Snow(), set);
        }

        private static SnowSource Stepped(float speed, string set)
        {
            SnowSource source = Source(set);
            source.Tick(Camera, 0f);
            source.Flakes.Clear();
            source.Step(Foot, new Vector3(0f, 0f, speed), SnowRank.Tavi, Rim(Foot.z));
            return source;
        }

        // Opacity of the thickest piece of a poof in the yard, with or without a mark around it.
        private static float ThickestPoof(SnowRank rank, bool marked)
        {
            SnowSource source = Source(SnowTuning.DefaultSet);
            source.Space = TestFloor.Map.Space;
            source.Space.ToWorld(AreaId.Zone2, 30f, 0f, out float x, out float y, out float z);
            source.SetMarks(marked ? new List<MarkArea> { new MarkArea { Area = AreaId.Zone2, M = 30f, U = 0f, Radius = 3f } } : new List<MarkArea>());
            source.Burst(SnowBurst.Poof, new Vector3(x, y, z), Vector3.zero, rank);
            float thickest = 0f;
            for (int i = 0; i < source.Kick.Count; i++)
            {
                thickest = Math.Max(thickest, source.Kick.At(i).Opacity);
            }

            return thickest;
        }

        private static SnowRim Rim(float z)
        {
            return new SnowRim { Centre = new Vector3(0f, 0f, z), Right = new Vector3(0.88f, 0f, 0f), Forward = new Vector3(0f, 0f, 0.88f) };
        }

        private static float PuffArea(float speed)
        {
            SnowSource source = Stepped(speed, SnowTuning.DefaultSet);
            float area = 0f;
            for (int i = 0; i < source.Kick.Count; i++)
            {
                SnowBit bit = source.Kick.At(i);
                area += bit.Form == SnowForm.Puff && bit.End > 0.5f ? bit.End * bit.End : 0f;
            }

            return area;
        }

        private static Bounds Around(SnowCrown crowns, int first, int count)
        {
            var box = new Bounds(crowns.Vertices[first].Position, Vector3.zero);
            for (int i = first; i < first + count; i++)
            {
                box.Encapsulate(crowns.Vertices[i].Position);
            }

            return box;
        }

        // side: 1 only beyond the far seam of the key at 0, -1 only before the near one, 0 everywhere.
        private static float Highest(SnowCrown crowns, float side = 0f)
        {
            float highest = 0f;
            for (int i = 0; i < crowns.VerticesUsed; i++)
            {
                SurfaceVertex vertex = crowns.Vertices[i];
                highest = side == 0f || vertex.Position.z * side > 0.9f ? Math.Max(highest, vertex.Position.y) : highest;
            }

            return highest;
        }

        private static int Count(SnowPool pool, SnowForm form)
        {
            int count = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                count += pool.At(i).Form == form ? 1 : 0;
            }

            return count;
        }

        private static int CountOf(SnowPool pool, SnowRank rank)
        {
            int count = 0;
            for (int i = 0; i < pool.Count; i++)
            {
                count += pool.At(i).Rank == rank ? 1 : 0;
            }

            return count;
        }

        private static SnowBit Bit(SnowRank rank)
        {
            return new SnowBit { Life = 1f, Start = 0.2f, End = 0.4f, Opacity = 1f, Rank = rank };
        }

        private static string Ranks(SnowPool pool)
        {
            var ranks = new List<SnowRank>();
            for (int i = 0; i < pool.Count; i++)
            {
                ranks.Add(pool.At(i).Rank);
            }

            ranks.Sort();
            return string.Join(" ", ranks);
        }
    }
}
