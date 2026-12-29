using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The finish without the scene, on a road of its own that is open up to the Crown: where Tavi stops, where the camera stands, who waits on
    /// the steps and when. What the scene makes of it is asked in <see cref="FinishWorldTests"/>.
    /// </summary>
    public sealed class FinishWalkTests
    {
        private const float Dt = 1f / 60f, Turns = 1.2f;
        private const float RunUp = 25f;

        // The steps of the model, sr_grand_props.py: axis behind the foot of the lowest one, its radius, width and height of a step.
        private const float Axis = 11.7f, Lowest = 11.7f, Tread = 1.3f, Rise = 0.35f;

        private static readonly CourseMap Course = Open();

        /// <summary>From any speed he comes to rest on his place, before he turns to the player.</summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(40)]
        [TestCase(44)]
        [TestCase(SpeedLadder.MaxLevel)]
        public void HeStopsAtHisPlace(int level)
        {
            var tavi = new RunnerMotion(RunnerMotion.MakeNumbers(), Course, () => level);
            tavi.Place(Course.ToWorld(AreaId.Zone9, Course.LengthOf(AreaId.Zone9) - RunUp, 0f), 0f);
            for (int i = 0; tavi.State.Area == AreaId.Zone9; i++)
            {
                Assert.That(i, Is.LessThan(600), "he gets to the line");
                tavi.Tick(new RunnerInput { MoveZ = 1f }, Dt);
            }

            float since = 0f;
            float farthest = 0f;
            for (; since < 4f; since += Dt)
            {
                tavi.Tick(FinishWalk.Steer(tavi.State, Course, SpeedLadder.TopSpeed(level)), Dt);
                farthest = Mathf.Max(farthest, tavi.State.M);
                if (since > Turns)
                {
                    Assert.That(Mathf.Abs(tavi.State.Velocity.Z), Is.LessThan(3f), "he has nearly stopped as he turns");
                }
            }

            Assert.That(tavi.State.M, Is.EqualTo(FinishWalk.StopsAtM).Within(0.4f));
            Assert.That(tavi.State.U, Is.EqualTo(0f).Within(0.3f));
            Assert.That(farthest, Is.LessThan(Course.Data(AreaId.Crown).steps.m - 1f), "never up to the steps");
        }

        /// <summary>The camera stands behind the banner and before him, on the middle of the road, and has him in the picture from head to foot.</summary>
        [Test]
        public void TheCameraSeesHimWhole()
        {
            CameraStand stand = FinishWalk.Stand(Course);
            V3 feet = Course.ToWorld(AreaId.Crown, FinishWalk.StopsAtM, 0f);
            float away = feet.Z - stand.At.z;
            Assert.That(away, Is.InRange(5f, 9f));
            foreach (float height in new[] { 0f, 2.9f })
            {
                float up = (Mathf.Atan2(feet.Y + height - stand.At.y, away) * Mathf.Rad2Deg) + stand.Pitch;
                Assert.That(Mathf.Abs(up), Is.LessThan(0.5f * stand.FieldOfView), "his feet and his Medal are in the picture, " + height);
            }
        }

        /// <summary>With "Less motion" the camera is there at once and he cheers once; else both take their time.</summary>
        [Test]
        public void LessMotionIsQuiet()
        {
            Assert.That(FinishWalk.Camera01(0f, true), Is.EqualTo(1f));
            Assert.That(FinishWalk.Camera01(0f, false), Is.EqualTo(0f));
            Assert.That(FinishWalk.Camera01(5f, false), Is.EqualTo(1f));
            Assert.That(Cheers(true), Is.EqualTo(1));
            Assert.That(Cheers(false), Is.GreaterThan(3));
        }

        /// <summary>A round of the cheer has two hops, a rest has none, and the next wave goes on counting.</summary>
        [Test]
        public void EveryHopIsCounted()
        {
            const float Lasts = 2.4f, Every = 4.8f;
            foreach ((float since, int landings) in new[] { (-1f, 0), (0.4f, 0), (0.55f, 1), (1.15f, 2), (1.75f, 3), (2.4f, 4), (4.7f, 4), (5.35f, 5) })
            {
                Assert.That(FinishWalk.LandingsIn(since, Lasts, Every), Is.EqualTo(landings), "after " + since + " s");
            }

            Assert.That(FinishWalk.Landings(60f, true), Is.EqualTo(4), "with 'Less motion' one wave");
        }

        /// <summary>
        /// Whoever is not on the road waits on the steps, on top of one and off its edge, as many as the setting asks for. Nobody is there before
        /// Tavi comes near, and nobody stands where another one does.
        /// </summary>
        /// <param name="mode">The setting.</param>
        /// <param name="most">Most of them.</param>
        [TestCase(0, 0)]
        [TestCase(1, 3)]
        [TestCase(2, 8)]
        public void TheOthersWaitOnTheSteps(int mode, int most)
        {
            CrewDirector crew = Crew(mode);
            var guests = new FinishGuests(Course);
            guests.Follow(false, 0f, At(AreaId.Zone9, 100f), crew, mode, false);
            Assert.That(guests.Count, Is.Zero, "far from the Crown");
            guests.Follow(false, 0f, At(AreaId.Zone9, 540f), crew, mode, false);
            int runs = crew.Crew.Count(mate => mate.Drawn);
            Assert.That(guests.Count, Is.EqualTo(Mathf.Clamp(most - runs, 0, CrewRoster.Count - runs)));
            V3 foot = Course.ToWorld(AreaId.Crown, Course.Data(AreaId.Crown).steps.m, 0f);
            var places = new List<Vector3>();
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (!guests.TryLook(id, 1f, out RunnerLook look, out _))
                {
                    continue;
                }

                Assert.That(crew.Crew[id].Drawn, Is.False, "nobody is there twice");
                int step = Mathf.RoundToInt((look.Feet.y - foot.Y) / Rise) - 1;
                Assert.That(step, Is.InRange(0, 2));
                Assert.That(look.Feet.y, Is.EqualTo(foot.Y + ((step + 1) * Rise)).Within(0.01f));
                float round = new Vector2(look.Feet.x - foot.X, look.Feet.z - foot.Z - Axis).magnitude;
                Assert.That(round, Is.InRange(Lowest - ((step + 1) * Tread) + 0.2f, Lowest - (step * Tread) - 0.2f), "on step " + step);
                Assert.That(places.All(other => Vector3.Distance(other, look.Feet) > 0.8f), Is.True, "with room to cheer");
                places.Add(look.Feet);
            }

            Assert.That(places, Has.Count.EqualTo(guests.Count));
        }

        /// <summary>
        /// Once he is over the line they come to him, at most five, each onto a key of its own, two to four metres from him and from the camera
        /// beside him and his Medal. The others stay on the steps. They run there without a jump, and then hop again and again on their keys. With
        /// "Less motion" they are there at once, wave, and no key goes down.
        /// </summary>
        /// <param name="mode">The setting.</param>
        /// <param name="still">With "Less motion".</param>
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(2, true)]
        public void TheyComeToHimOnTheKeys(int mode, bool still)
        {
            const float Settled = 4f, Lasts = 12f, LongestStep = 0.8f, Beside = 7f;
            CrewDirector crew = Crew(mode);
            var guests = new FinishGuests(Course);
            var hops = new int[CrewRoster.Count];
            guests.Trod += (id, state, hop) => hops[id] += hop ? 1 : 0;
            RunnerState tavi = At(AreaId.Zone9, 540f);
            guests.Follow(false, 0f, tavi, crew, mode, still);
            var before = new Vector3?[CrewRoster.Count];
            Remember(guests, before);
            int all = guests.Count + crew.Crew.Count(mate => mate.Drawn);
            tavi = At(AreaId.Crown, FinishWalk.StopsAtM);
            for (float since = 0f; since < Lasts; since += Dt)
            {
                guests.Follow(true, since, tavi, crew, mode, still);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    if (guests.TryLook(id, 1f, out RunnerLook look, out _))
                    {
                        Assert.That(still || before[id] == null || Vector3.Distance(before[id].Value, look.Feet) < LongestStep, Is.True, "nobody jumps, " + id + " at " + since);
                        Assert.That(look.Emote, still ? Is.Not.EqualTo(CrewEmote.Cheer) : Is.Not.EqualTo(CrewEmote.Wave));
                        Assert.That(look.Speed, since > Settled || still ? Is.Zero : Is.GreaterThanOrEqualTo(0f));
                    }
                }

                Remember(guests, before);
            }

            Assert.That(guests.Count, Is.EqualTo(all));
            Vector3 eye = FinishWalk.Stand(Course).At;
            var keys = new HashSet<(int, int)>();
            float road = tavi.Feet.Y;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (before[id] == null || before[id].Value.y > road + (0.5f * Rise))
                {
                    Assert.That(hops[id], Is.Zero, "no key below the steps");
                    continue;
                }

                Vector3 at = before[id].Value;
                float m = at.z - Course.ToWorld(AreaId.Crown, 0f, 0f).Z;
                int row = Mathf.FloorToInt(0.5f * m);
                Assert.That(keys.Add((row, Mathf.FloorToInt((0.5f * at.x) + (row % 2 == 0 ? 0f : 0.5f)))), Is.True, "a key of its own");
                Assert.That(new Vector2(at.x - tavi.Feet.X, at.z - tavi.Feet.Z).magnitude, Is.InRange(2f, 4f), "round Tavi");
                Assert.That(Mathf.Abs(Mathf.Atan2(at.x - eye.x, at.z - eye.z) * Mathf.Rad2Deg), Is.GreaterThan(Beside), "not before him nor behind him");
                Assert.That(hops[id], still ? Is.Zero : Is.GreaterThan(6));
            }

            Assert.That(keys, Has.Count.EqualTo(Mathf.Min(FinishGuests.OnKeys, all)));
        }

        private static void Remember(FinishGuests guests, Vector3?[] places)
        {
            for (int id = 0; id < places.Length; id++)
            {
                places[id] = guests.TryLook(id, 1f, out RunnerLook look, out _) ? look.Feet : (Vector3?)null;
            }
        }

        private static CrewDirector Crew(int mode)
        {
            var progress = new ProgressData { crew = mode };
            return new CrewDirector(AreaReader.ReadFile<CrewData>("Crew/crew.json"), Course, () => progress, new List<DangerClock>());
        }

        private static int Cheers(bool still)
        {
            int began = 0;
            for (float time = 0f; time < 20f; time += Dt)
            {
                began += FinishWalk.Cheers(time, still) && !FinishWalk.Cheers(time - Dt, still) ? 1 : 0;
            }

            return began;
        }

        private static RunnerState At(AreaId area, float m)
        {
            return new RunnerState { Area = area, M = m, Feet = Course.ToWorld(area, m, 0f), Grounded = true };
        }

        private static CourseMap Open()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            return new CourseMap(areas);
        }
    }
}
