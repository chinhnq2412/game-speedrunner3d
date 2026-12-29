using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The trails behind the runners: how many pieces fly, how far behind, how they end, and that they are seen. No engine.</summary>
    public sealed class TrailTests
    {
        private const float Frame = 1f / 60f;
        private const int Runners = 9;

        // Metres from the runner to the camera on his way, measured along the road (camera of GDD section 3 at the slowest pace).
        private const float CameraBehind = 6.5f;

        /// <summary>There are as many trails as the shop sells.</summary>
        [Test]
        public void ThereIsATrailForEveryCardOfTheShop()
        {
            Assert.That(Enum.GetValues(typeof(TrailKind)).Length, Is.EqualTo(7), "six and none");
        }

        /// <summary>Behind Tavi at any speed several pieces fly at once, between his heels and the camera, and none of them below the ground.</summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void ATrailStaysBetweenTheHeelsAndTheCamera(TrailKind kind)
        {
            foreach (float speed in new[] { 6f, 12f, 24f, 34f })
            {
                StaysBehind(kind, speed);
            }
        }

        private static void StaysBehind(TrailKind kind, float speed)
        {
            var pieces = new TrailPieces(Runners);
            int fewest = int.MaxValue;
            for (int i = 0; i < 240; i++)
            {
                var feet = new Vector3(0f, 0f, speed * i * Frame);
                pieces.Tick(Frame);
                pieces.Follow(0, kind, RunnerRank.Tavi, feet, Vector3.forward, speed, speed, Frame);
                for (int k = 0; k < pieces.Count; k++)
                {
                    TrailPiece piece = pieces.At(k);
                    Vector3 place = piece.Place;
                    Assert.That(feet.z - place.z, Is.InRange(0.1f, CameraBehind), "behind him");
                    Assert.That(place.y, Is.InRange(0.1f, 1.1f), "above the ground and below his scarf");
                    Assert.That(Math.Abs(place.x), Is.LessThan(0.9f), "in his lane");
                }

                fewest = i > 90 ? Math.Min(fewest, pieces.Count) : fewest;
            }

            Assert.That(fewest, Is.GreaterThanOrEqualTo(4));
        }

        /// <summary>Nine runners with the same trail stay within 100 pieces, and Tavi's trail is not thinned by the others.</summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void NineRunnersKeepTheBudget(TrailKind kind)
        {
            int alone = Fly(kind, 1).Count;
            TrailPieces all = Fly(kind, Runners);
            Assert.That(all.Count, Is.LessThanOrEqualTo(TrailPieces.Capacity));
            int own = 0;
            for (int i = 0; i < all.Count; i++)
            {
                own += all.At(i).Runner == 0 ? 1 : 0;
            }

            Assert.That(own, Is.EqualTo(alone));
        }

        /// <summary>When there is no room left, a co-player's piece gives way to Tavi's, never the other way round.</summary>
        [Test]
        public void TaviIsNeverRefused()
        {
            var pieces = new TrailPieces(Runners);
            for (int i = 0; i < 40; i++)
            {
                for (int runner = 1; runner < Runners; runner++)
                {
                    pieces.Follow(runner, TrailKind.AuroraRibbon, RunnerRank.CrewFar, Vector3.zero, Vector3.forward, 24f, 24f, 0.2f);
                }
            }

            Assert.That(pieces.Count, Is.EqualTo(TrailPieces.Capacity));
            pieces.Follow(0, TrailKind.AuroraRibbon, RunnerRank.Tavi, Vector3.zero, Vector3.forward, 24f, 24f, 0.2f);
            Assert.That(CountOf(pieces, 0), Is.EqualTo(1));
            for (int i = 0; i < 40; i++)
            {
                pieces.Follow(3, TrailKind.AuroraRibbon, RunnerRank.CrewNear, Vector3.zero, Vector3.forward, 24f, 24f, 0.2f);
            }

            Assert.That(CountOf(pieces, 0), Is.EqualTo(1), "Tavi's piece stays");
        }

        /// <summary>Every piece ends as a frost star for 0.3 s and is gone; a runner who stands or has no trail leaves nothing.</summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void EveryPieceEndsAsAFrostStar(TrailKind kind)
        {
            var pieces = new TrailPieces(Runners);
            pieces.Follow(0, kind, RunnerRank.Tavi, Vector3.zero, Vector3.forward, 12f, 12f, Frame);
            Assert.That(pieces.Count, Is.EqualTo(1), "the first piece comes at once");
            pieces.Stop(0);
            float star = 0f;
            float flies = 0f;
            while (pieces.Count > 0)
            {
                pieces.Tick(0.01f);
                star += pieces.Count > 0 && pieces.At(0).IsStar ? 0.01f : 0f;
                flies += 0.01f;
            }

            Assert.That(star, Is.EqualTo(0.3f).Within(0.021f));
            Assert.That(flies, Is.InRange(1f, 1.3f));
            pieces.Follow(0, kind, RunnerRank.Tavi, Vector3.zero, Vector3.forward, 0.5f, 0.5f, Frame);
            pieces.Follow(0, TrailKind.None, RunnerRank.Tavi, Vector3.zero, Vector3.forward, 12f, 12f, Frame);
            Assert.That(pieces.Count, Is.EqualTo(0));
        }

        /// <summary>No piece lies on the floor for longer than 0.3 s, so a trail is never taken for a mark: only a plane comes to rest there.</summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void NothingStaysOnTheFloor(TrailKind kind)
        {
            const float OnTheFloor = 0.2f;
            var pieces = new TrailPieces(Runners);
            pieces.Follow(0, kind, RunnerRank.Tavi, Vector3.zero, Vector3.forward, 5f, 5f, Frame);
            pieces.Stop(0);
            float low = 0f;
            while (pieces.Count > 0)
            {
                pieces.Tick(0.01f);
                low += pieces.Count > 0 && !pieces.At(0).IsStar && pieces.At(0).Place.y < OnTheFloor ? 0.01f : 0f;
            }

            Assert.That(low, kind == TrailKind.PaperPlanes ? Is.InRange(0.15f, 0.3f) : Is.EqualTo(0f));
        }

        /// <summary>In a Spin Ring the runner stays where he is and the pieces fly away from him.</summary>
        [Test]
        public void ATrailBlowsOutOfTheSpinRing()
        {
            var pieces = new TrailPieces(Runners);
            for (int i = 0; i < 60; i++)
            {
                pieces.Tick(Frame);
                pieces.Follow(0, TrailKind.ChalkDust, RunnerRank.Tavi, Vector3.zero, Vector3.forward, 0f, 12f, Frame);
            }

            Assert.That(pieces.Count, Is.GreaterThan(5));
            for (int i = 0; i < pieces.Count; i++)
            {
                Assert.That(pieces.At(i).Speed, Is.LessThan(-3f));
            }
        }

        /// <summary>When the runner slows down, stops at once or turns round, no piece of his trail flies past him.</summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void NothingFliesPastARunnerWhoStops(TrailKind kind)
        {
            // Metres a second that he loses in a second; the last one is a wall.
            foreach (float brakes in new[] { 12f, 60f, 100000f })
            {
                var pieces = new TrailPieces(Runners);
                float speed = 24f;
                float at = 0f;
                for (int i = 0; i < 300; i++)
                {
                    speed = i < 90 ? speed : Math.Max(0f, speed - (brakes * Frame));
                    at += speed * Frame;
                    pieces.Tick(Frame);
                    pieces.Follow(0, kind, RunnerRank.Tavi, new Vector3(0f, 0f, at), Vector3.forward, speed, speed, Frame);
                    for (int k = 0; k < pieces.Count; k++)
                    {
                        Assert.That(at - pieces.At(k).Place.z, Is.InRange(0.1f, CameraBehind + 6f), "brakes " + brakes + ", picture " + i);
                    }
                }

                Assert.That(pieces.Count, Is.EqualTo(0), "and the trail ends");
            }
        }

        /// <summary>
        /// A trail keeps its height above the ground under it: over the foot and the crest of the hill, and after a jump over a step it comes down
        /// to the lower ground. No piece is ever in the ground.
        /// </summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void ATrailFollowsTheGround(TrailKind kind)
        {
            foreach (float speed in new[] { 7f, 24f })
            {
                foreach (bool jumps in new[] { false, true })
                {
                    var course = new Ramp();
                    var pieces = new TrailPieces(Runners, course);
                    float highest = 0f;
                    for (int i = 0; speed * i * Frame < 60f; i++)
                    {
                        float at = speed * i * Frame;
                        float air = jumps ? Math.Max(0f, 1.8f * (float)Math.Sin(at * 0.4f)) : 0f;
                        pieces.Tick(Frame);
                        pieces.Follow(0, kind, RunnerRank.Tavi, new Vector3(0f, Ramp.HeightAt(at) + air, at), Vector3.forward, speed, speed, Frame);
                        for (int k = 0; k < pieces.Count; k++)
                        {
                            Vector3 place = pieces.At(k).Place;
                            float over = place.y - Ramp.HeightAt(pieces.At(k).Origin.z);
                            Assert.That(over, Is.GreaterThan(0.1f), "m " + place.z);
                            highest = Math.Max(highest, over);
                        }
                    }

                    // Beside the step of one metre a piece needs a moment to sink.
                    Assert.That(highest, Is.LessThan(jumps ? 3.4f : 2.1f), "above the ground");
                }
            }
        }

        /// <summary>After a stop or a leap a new band does not hang on the end of the old one.</summary>
        /// <param name="leaps">True for a runner who is put somewhere else, false for one who stops.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void ABandDoesNotReachAcrossACut(bool leaps)
        {
            var pieces = new TrailPieces(Runners);
            Run(pieces, Vector3.zero, 20);
            int before = pieces.Count;
            if (leaps)
            {
                pieces.Follow(0, TrailKind.AuroraRibbon, RunnerRank.Tavi, new Vector3(0f, 0f, 60f), Vector3.forward, 12f, 12f, Frame);
            }
            else
            {
                pieces.Stop(0);
            }

            Run(pieces, new Vector3(0f, 0f, 60f), 20);
            Assert.That(pieces.Count, Is.GreaterThan(before));
            int ends = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                TrailPiece piece = pieces.At(i);
                if (pieces.TryBefore(piece, out TrailPiece older))
                {
                    Assert.That((older.Place - piece.Place).magnitude, Is.LessThan(1.5f));
                }
                else
                {
                    ends++;
                }
            }

            Assert.That(ends, Is.EqualTo(2), "two bands");
        }

        /// <summary>With Less motion fewer pieces fly.</summary>
        [Test]
        public void LessMotionThinsTheTrail()
        {
            var pieces = new TrailPieces(Runners) { LessMotion = true };
            Run(pieces, Vector3.zero, 120);
            var all = new TrailPieces(Runners);
            Run(all, Vector3.zero, 120);
            Assert.That(pieces.Count, Is.LessThanOrEqualTo(all.Count / 2));
        }

        /// <summary>All triangles of the flat pieces look at the camera, and a picture of nine trails stays small.</summary>
        /// <param name="kind">The trail.</param>
        [TestCase(TrailKind.ChalkDust)]
        [TestCase(TrailKind.SoapBubbles)]
        [TestCase(TrailKind.PaperPlanes)]
        [TestCase(TrailKind.TickerTape)]
        [TestCase(TrailKind.AuroraRibbon)]
        [TestCase(TrailKind.CityLights)]
        public void ThePiecesLookAtTheCamera(TrailKind kind)
        {
            TrailPieces pieces = Fly(kind, Runners);
            var mesh = new TrailMesh(new TrailShapes(Palette()));
            var camera = new Vector3(0.4f, 3.4f, (12f * 119 * Frame) - 7.5f);
            mesh.Write(pieces, camera);
            Assert.That(mesh.Count % 3, Is.EqualTo(0));
            Assert.That(mesh.Count / 3, Is.InRange(40, 6000));
            int away = 0;
            for (int i = 0; i < mesh.Count; i += 3)
            {
                Vector3 a = mesh.Vertices[i].Position;
                Vector3 front = Vector3.Cross(mesh.Vertices[i + 1].Position - a, mesh.Vertices[i + 2].Position - a);
                away += Vector3.Dot(front, camera - a) < -1e-7f ? 1 : 0;
                Assert.That(mesh.Vertices[i].Colour.a, Is.EqualTo(0), "it keeps its own colour");
            }

            // Of a sheet of paper one side always looks away.
            bool paper = kind == TrailKind.PaperPlanes || kind == TrailKind.TickerTape;
            Assert.That(away, paper ? Is.GreaterThan(0) : Is.EqualTo(0));
        }

        /// <summary>
        /// Check 35 of the GDD: the body of every trail reaches 3:1 on lit and on shaded snow, its cream part 3:1 on every key top. City
        /// Lights has its ink band as the body on snow.
        /// </summary>
        [Test]
        public void EveryTrailIsSeenOnSnowAndOnKeys()
        {
            PaletteData palette = Palette();
            var shapes = new TrailShapes(palette);
            Color32[] snows = { palette.Colour("snow"), palette.Colour("snowShade") };
            Color32[] keys = { Hex(0x5B62B8), Hex(0x1A78C4), Hex(0x14876B), Hex(0x9A4FCB) };
            foreach (TrailShape shape in new[] { shapes.Puff, shapes.Bubble, shapes.FrozenBubble, shapes.Plane, shapes.TealTape, shapes.PlumTape, shapes.Lamp })
            {
                foreach (Color32 snow in snows)
                {
                    Assert.That(Best(shape, snow), Is.GreaterThanOrEqualTo(3f));
                }

                foreach (Color32 key in keys)
                {
                    Assert.That(Best(shape, key), Is.GreaterThanOrEqualTo(3f));
                }
            }

            foreach (Color32 snow in snows)
            {
                Assert.That(Contrast(TrailShapes.Teal, snow), Is.GreaterThanOrEqualTo(3f), "the ribbon");
                Assert.That(Contrast(shapes.Violet, snow), Is.GreaterThanOrEqualTo(3f), "the ribbon");
            }
        }

        private static float Best(TrailShape shape, Color32 ground)
        {
            float best = 0f;
            foreach (Color32 colour in shape.Colours)
            {
                best = Math.Max(best, Contrast(colour, ground));
            }

            return best;
        }

        private static float Contrast(Color32 a, Color32 b)
        {
            double one = Light(a) + 0.05;
            double other = Light(b) + 0.05;
            return (float)(Math.Max(one, other) / Math.Min(one, other));
        }

        private static double Light(Color32 colour)
        {
            return (0.2126 * Linear(colour.r)) + (0.7152 * Linear(colour.g)) + (0.0722 * Linear(colour.b));
        }

        private static double Linear(byte value)
        {
            double share = value / 255.0;
            return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
        }

        private static Color32 Hex(int value)
        {
            return new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, 255);
        }

        private static PaletteData Palette()
        {
            return TestFloor.Palette;
        }

        private static int CountOf(TrailPieces pieces, int runner)
        {
            int count = 0;
            for (int i = 0; i < pieces.Count; i++)
            {
                count += pieces.At(i).Runner == runner ? 1 : 0;
            }

            return count;
        }

        private static void Run(TrailPieces pieces, Vector3 from, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                pieces.Tick(Frame);
                pieces.Follow(0, TrailKind.AuroraRibbon, RunnerRank.Tavi, from + new Vector3(0f, 0f, 12f * i * Frame), Vector3.forward, 12f, 12f, Frame);
            }
        }

        // Flat, then up one in four from metre 10 to metre 30, flat to a gap at 45, and behind the gap one metre lower.
        private sealed class Ramp : ICourse
        {
            private const float Foot = 10f, Crest = 30f, Rise = 0.25f, GapFrom = 45f, GapTo = 48f, Step = 1f;

            public static float HeightAt(float z)
            {
                return (Rise * (Math.Min(Crest, Math.Max(Foot, z)) - Foot)) - (z > GapFrom ? Step : 0f);
            }

            public bool TryGround(float x, float z, out GroundHit hit)
            {
                hit = new GroundHit { Y = HeightAt(z), SpeedShare = 1f, Rise = z > Foot && z < Crest ? Rise : 0f };
                return z < GapFrom || z > GapTo;
            }

            // A trail asks for nothing but the ground.
            public void PushOut(ref float x, ref float z, ref float vx, ref float vz, float feetY, float radius)
            {
                throw new NotSupportedException();
            }

            public void ToRoad(AreaId area, float x, float z, out float m, out float u)
            {
                throw new NotSupportedException();
            }

            public V3 ToWorld(AreaId area, float m, float u)
            {
                throw new NotSupportedException();
            }

            public V3 ReturnPoint(int deck, float m)
            {
                throw new NotSupportedException();
            }
        }

        // Two seconds of a run side by side: Tavi, three near co-players and the others.
        private static TrailPieces Fly(TrailKind kind, int runners)
        {
            var pieces = new TrailPieces(Runners);
            for (int i = 0; i < 120; i++)
            {
                pieces.Tick(Frame);
                for (int runner = 0; runner < runners; runner++)
                {
                    var feet = new Vector3(1.4f * runner, 0f, 12f * i * Frame);
                    pieces.Follow(runner, kind, runner == 0 ? RunnerRank.Tavi : runner < 4 ? RunnerRank.CrewNear : RunnerRank.CrewFar, feet, Vector3.forward, 12f, 12f, Frame);
                }
            }

            return pieces;
        }
    }
}
