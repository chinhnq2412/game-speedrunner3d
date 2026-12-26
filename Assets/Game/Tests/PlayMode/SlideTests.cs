using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V8: a runner who meets a post, a stand or the end of a fence at 45 degrees slides along it and loses less than 0.2 s, and the
    /// body never goes into what stands there: the walls of the scene are where the rules think they are.
    /// </summary>
    public sealed class SlideTests : WorldFixture
    {
        private const float MostLoss = 0.2f;
        private const float RunUp = 3.2f, ShortRunUp = 2.1f, Behind = 1.5f, BehindProp = 0.5f;

        // The rules round the corners of a wall by 0.4 m and the boxes of the scene do not, so a corner of the scene reaches 0.17 m into
        // the 0.4 m that a runner keeps: 0.23 m are left there. A wall that stands farther out than the rules think is still found.
        private const float BodyRadius = 0.2f, BodyMiddle = 0.8f;
        private const float PostCorner = 0.4f, BayPostOffset = 1.2f, FrontOfPost = 0.3f;

        private struct Corner
        {
            public string Name;
            public AreaId Area;
            public float M, U, Radius, RunUp, Behind;
        }

        /// <summary>Every round obstacle of the hall, all four gate posts, both ends of the four fences and the two walls beside the arch at the end of the yard. The shut gate of plaza 2 is one flat wall, without a corner on a way.</summary>
        /// <param name="level">Level, held.</param>
        [TestCase(4)]
        [TestCase(20)]
        public void EveryObstacleLetsARunnerSlide(int level)
        {
            Stage.HeldLevel = level;
            int walls = LayerMask.GetMask("Default", "CameraBlocker");
            float speed = SpeedLadder.TopSpeed(level);
            var faults = new List<string>();
            foreach (Corner corner in Corners())
            {
                // On the side of the middle of the road, where the surface stands at 45 degrees to his way.
                float side = corner.U > 0f ? -1f : 1f;
                Stage.Enter(corner.Area, corner.M - corner.RunUp, corner.U + side * (corner.Radius + CourseMap.RunnerRadius) * 0.7071f);
                float from = Session.Tavi.U;
                float goal = Session.Course.ToWorld(corner.Area, corner.M, 0f).Z + corner.Behind;
                bool inside = false;
                Stage.Head(0f);
                float took = Stage.RunUntil(() =>
                {
                    V3 feet = Session.Tavi.Feet;
                    inside |= Physics.CheckSphere(new Vector3(feet.X, feet.Y + BodyMiddle, feet.Z), BodyRadius, walls, QueryTriggerInteraction.Ignore);
                    return feet.Z >= goal;
                }, 6f);
                float way = corner.RunUp + corner.Behind;
                float loss = took - ((way - speed * speed / 120f) / speed + speed / 60f);
                if (took < 0f || loss >= MostLoss)
                {
                    faults.Add(corner.Name + ": loses " + loss + " s");
                }

                if (inside)
                {
                    faults.Add(corner.Name + ": the body goes into a wall of the scene");
                }

                if ((Session.Tavi.U - from) * side < 0.05f)
                {
                    faults.Add(corner.Name + ": he was not pushed aside, so there is no obstacle");
                }
            }

            Assert.That(faults, Is.Empty);
        }

        // Audit compares all walls of the scene with all obstacles of the rules; these are the ones with a round corner on a way.
        private List<Corner> Corners()
        {
            var found = new List<Corner>();
            AreaData hall = Session.Course.Data(AreaId.Hall);
            foreach (SpotData stand in hall.stands)
            {
                found.Add(At("stand " + stand.id, AreaId.Hall, stand.at[1], -stand.at[0], 0.9f, RunUp));
            }

            foreach (SpotData bay in hall.bays)
            {
                found.Add(At("bay " + bay.id, AreaId.Hall, bay.at[1] - BayPostOffset, -bay.at[0], PostCorner, ShortRunUp));
            }

            // Behind the props the deck of the hall ends soon.
            foreach (SpotData prop in hall.props)
            {
                float radius = System.Array.Find(hall.blockers, blocker => blocker.id == prop.id).radius;
                Corner corner = At(prop.id, AreaId.Hall, prop.at[1], -prop.at[0], radius, RunUp);
                corner.Behind = BehindProp;
                found.Add(corner);
            }

            float post = 0.5f * hall.gate.opening + PostCorner;
            found.Add(At("gate 1, right post", AreaId.Hall, hall.gate.at[1] - FrontOfPost, -post, PostCorner, RunUp));
            found.Add(At("gate 1, left post", AreaId.Hall, hall.gate.at[1] - FrontOfPost, post, PostCorner, RunUp));
            GoData go = Session.Course.Data(AreaId.Plaza1).go;
            found.Add(At("go gate, right post", AreaId.Plaza1, go.lineM - FrontOfPost, go.u - post, PostCorner, RunUp));
            found.Add(At("go gate, left post", AreaId.Plaza1, go.lineM - FrontOfPost, go.u + post, PostCorner, RunUp));
            AreaData yard = Session.Course.Data(AreaId.Zone2);
            float arch = 0.5f * Session.Course.Data(AreaId.Plaza2).width + PostCorner;
            found.Add(At("arch of zone 2, left wall", AreaId.Zone2, yard.length + PostCorner, arch, PostCorner, RunUp));
            found.Add(At("arch of zone 2, right wall", AreaId.Zone2, yard.length + PostCorner, -arch, PostCorner, RunUp));
            BoxData[] boxes = yard.boxes;
            for (int i = 0; i < boxes.Length; i++)
            {
                found.Add(At("fence " + boxes[i].id + ", left end", AreaId.Zone2, boxes[i].fence, boxes[i].mouth[1] + PostCorner, PostCorner, RunUp));
                found.Add(At("fence " + boxes[i].id + ", right end", AreaId.Zone2, boxes[i].fence, boxes[i].mouth[0] - PostCorner, PostCorner, RunUp));
            }

            return found;
        }

        private static Corner At(string name, AreaId area, float m, float u, float radius, float runUp)
        {
            return new Corner { Name = name, Area = area, M = m, U = u, Radius = radius, RunUp = runUp, Behind = Behind };
        }
    }
}
