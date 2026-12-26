using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V13: snow you can see. It is in the picture 50 ms after a step, and takes more of it at 12 and again at 24 m/s; the steps of a
    /// co-player beside Tavi throw less; with Less motion there is none.
    /// </summary>
    public sealed class SnowWorldTests : WorldFixture
    {
        private const int Width = 2400, Height = 1080;
        private const int After = 3;
        private const float NearSteps = 12f, Stride = 1.5f;

        // Tavi starts at four places, because every step throws its snow a little differently.
        private static readonly float[] Starts = { 0.6f, 1.3f, 2f, 2.7f };

        /// <summary>
        /// Two pictures of the same moment, one without the snow object, differ around the feet: at each speed in at least 1% of the
        /// picture, and in more pixels than at the speed before. The step has at least the 14, 16 and 20 pieces of the plan.
        /// </summary>
        [Test]
        public void SnowOfAStepGrowsWithTheSpeed()
        {
            NeedPictures();
            Session.Progress.ApplySettings(data => data.crew = 0);
            int[] least = { 14, 16, 20 };
            float[] speeds = { 6f, 12f, 24f };
            var pixels = new int[speeds.Length];
            var pieces = new int[speeds.Length];
            using (var camera = new StillCapture(Stage.View.View))
            {
                for (int i = 0; i < speeds.Length; i++)
                {
                    foreach (float start in Starts)
                    {
                        AfterStep(LevelFor(speeds[i]), start);
                        Assert.That(Stage.Speed, Is.EqualTo(speeds[i]).Within(0.6f), "speed of the picture");
                        int own = Fresh(SnowRank.Tavi, (After + 1.5f) * Dt, null);
                        Assert.That(own, Is.GreaterThanOrEqualTo(least[i]), "pieces of the step at " + speeds[i] + " m/s");
                        pieces[i] += own;
                        Still with = camera.Shoot(Width, Height, false);
                        Stage.Snow.gameObject.SetActive(false);
                        Still without = camera.Shoot(Width, Height, false);
                        Stage.Snow.gameObject.SetActive(true);
                        pixels[i] += with.Differs(without, WorldSight.AroundFeet(Stage.View.View, Width, Height, Session.Tavi.Feet));
                    }

                    TestContext.WriteLine(speeds[i] + " m/s: " + pixels[i] / Starts.Length + " pixels, " + pieces[i] / Starts.Length + " pieces");
                    Assert.That(pixels[i] / Starts.Length, Is.GreaterThan(0.01f * Width * Height), "pixels that the snow changes around the feet at " + speeds[i] + " m/s");
                }
            }

            for (int i = 1; i < speeds.Length; i++)
            {
                Assert.That(pixels[i], Is.GreaterThan(pixels[i - 1]), "more snow in the picture at " + speeds[i] + " than at " + speeds[i - 1] + " m/s");
                Assert.That(pieces[i], Is.GreaterThan(pieces[i - 1]), "more pieces at " + speeds[i] + " than at " + speeds[i - 1] + " m/s");
            }
        }

        /// <summary>One step of a co-player near Tavi throws two puffs and three clods, which is visible and less than his own.</summary>
        [Test]
        public void AStepOfANearCoPlayerThrowsLess()
        {
            Stage.HeldLevel = 1;

            // Written down in the moment of the step, as the snow is made then.
            int near = 0;
            bool other = false;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                int mate = id;
                RunnerMotion motion = Session.Crew.MotionOf(id);
                motion.Stepped += () =>
                {
                    // After the test the game goes on by itself for a moment, and there is no stage any more.
                    if (Stage == null)
                    {
                        return;
                    }

                    CrewView view = Session.Crew.Crew[mate];
                    if (!view.Drawn || view.Rank != RunnerRank.CrewNear)
                    {
                        return;
                    }

                    // The foot stands up to a stride away from the body, so nobody at the very limit is judged.
                    Vector3 tavi = Stage.Floor.Runner;
                    float away = Flat(motion.State.Feet, new V3(tavi.x, tavi.y, tavi.z));
                    near += away < NearSteps - Stride ? 1 : 0;
                    other |= Mathf.Abs(away - NearSteps) <= Stride;
                };
                motion.TookOff += () => other = true;
                motion.Landed += full => other = true;
            }

            int seen = 0;
            bool busyBefore = false;
            var pilot = new RunPilot(Session.Course);
            pilot.Begin();
            Stage.Drive(pilot, () =>
            {
                bool busy = false;
                foreach (CrewView view in Session.Crew.Crew)
                {
                    // These throw snow of their own kind: into the powder and out of it, after a hit.
                    busy |= view.State.Mode == RunnerMode.Fallen || view.State.Mode == RunnerMode.Scripted || view.State.Mode == RunnerMode.KnockedOut;
                }

                if (near > 0 && !other && !busy && !busyBefore)
                {
                    Assert.That(Fresh(SnowRank.CrewNear, 1.5f * Dt, SnowForm.Puff), Is.EqualTo(2 * near), "puffs of " + near + " steps");
                    Assert.That(Fresh(SnowRank.CrewNear, 1.5f * Dt, SnowForm.Clod), Is.EqualTo(3 * near), "clods of " + near + " steps");
                    seen++;
                }

                near = 0;
                other = false;
                busyBefore = busy;
                return seen >= 40;
            }, 40f);
            Assert.That(seen, Is.GreaterThanOrEqualTo(20), "moments with a step of a near co-player");
        }

        /// <summary>With everybody around and at the highest speed the pool never runs over, and Tavi's steps keep all their snow.</summary>
        [Test]
        public void TaviKeepsHisSnowInACrowd()
        {
            Stage.HeldLevel = SpeedLadder.MaxLevel;
            int steps = 0;
            int most = 0;
            long before = Session.Steps;
            var pilot = new RunPilot(Session.Course);
            pilot.Begin();
            Stage.Drive(pilot, () =>
            {
                SnowPool kick = Stage.Snow.Source.Kick;
                most = Mathf.Max(most, kick.Count);
                if (Session.Steps > before && Session.Tavi.Area == AreaId.Zone1 && Stage.Speed > 23f)
                {
                    steps++;
                    Assert.That(Fresh(SnowRank.Tavi, 1.5f * Dt, null), Is.GreaterThanOrEqualTo(20), "pieces of step " + steps + " with " + kick.Count + " in the air");
                }

                before = Session.Steps;
                return Session.Tavi.Area == AreaId.Plaza1;
            }, 40f);
            Assert.That(steps, Is.GreaterThan(10), "steps at full speed");
            Assert.That(most, Is.InRange(40, Stage.Snow.Source.Kick.Capacity), "most pieces in the air");
            Assert.That(Stage.Snow.Source.Kick.Capacity + Stage.Snow.Source.Flakes.Capacity, Is.EqualTo(152), "places for kicked snow and flakes, snow-tiers.json");
        }

        /// <summary>With Less motion the same steps throw nothing and no flake falls.</summary>
        [Test]
        public void LessMotionShowsNoSnow()
        {
            Session.Progress.ApplySettings(data => data.lessMotion = true);
            Stage.HeldLevel = 4;
            Stage.Enter(AreaId.Zone1, 1f);
            Stage.Head(0f);
            long before = Session.Steps;
            Stage.RunUntil(() =>
            {
                Assert.That(Stage.Snow.ShownPieces, Is.EqualTo(0), "pieces in the picture");
                return Session.Tavi.M > 24f;
            }, 6f);
            Assert.That(Session.Steps - before, Is.GreaterThan(5), "he made steps");
        }

        private void AfterStep(int level, float start)
        {
            Stage.HeldLevel = level;
            Stage.Enter(AreaId.Zone1, start);
            Stage.Head(0f);
            Stage.Run(0.8f);
            long before = Session.Steps;
            Assert.That(Stage.RunUntil(() => Session.Steps > before, 1f), Is.GreaterThan(0f), "he makes a step");
            Stage.Step(After);
            Assert.That(Session.Tavi.Grounded, Is.True, "he is still on the first island");
        }

        // Pieces that are not older than some seconds.
        private int Fresh(SnowRank rank, float age, SnowForm? form)
        {
            SnowPool kick = Stage.Snow.Source.Kick;
            int count = 0;
            for (int i = 0; i < kick.Count; i++)
            {
                SnowBit bit = kick.At(i);
                count += bit.Rank == rank && bit.Age <= age && (form == null || bit.Form == form) ? 1 : 0;
            }

            return count;
        }

        // The level whose speed is nearest.
        private static int LevelFor(float speed)
        {
            int best = 0;
            for (int level = 1; level <= SpeedLadder.MaxLevel; level++)
            {
                best = Math.Abs(SpeedLadder.TopSpeed(level) - speed) < Math.Abs(SpeedLadder.TopSpeed(best) - speed) ? level : best;
            }

            return best;
        }
    }
}
