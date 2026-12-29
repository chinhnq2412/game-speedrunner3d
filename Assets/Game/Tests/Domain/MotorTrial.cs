using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The measurements of UNITY_PLAN.md 3.3, for the motor tests and for the crew report.</summary>
    public static class MotorTrial
    {
        /// <summary>The levels nearest to 6, 12, 18 and 24 m/s; each keeps its own speed.</summary>
        public static readonly int[] Levels = { 0, 17, 34, 52 };

        /// <summary>Metres behind the middle of an obstacle at which a runner has passed it.</summary>
        public const float Behind = 1.5f;

        /// <summary>The middle of lane 1 of zone 3, the lane beside the wall that has no shelter.</summary>
        public const float FreeLaneU = 10f;

        private const float Tick = Rig.Step;
        private const float GatePostX = 4.95f;
        private const float GatePostZ = 31f;

        /// <summary>Measures the time from rest to full speed and back to rest on flat ground.</summary>
        /// <param name="level">Level.</param>
        /// <param name="up">Seconds to full speed.</param>
        /// <param name="stop">Seconds to rest.</param>
        public static void SpeedUpAndStop(int level, out float up, out float stop)
        {
            float top = SpeedLadder.TopSpeed(level);
            RunnerMotion runner = Rig.Runner(level, default, 0f, new FlatCourse());
            int ticks = 0;
            while (Rig.SpeedOf(runner) < top - 1e-3f)
            {
                runner.Tick(Rig.Push(), Tick);
                ticks++;
            }

            up = ticks * Tick;
            ticks = 0;
            while (Rig.SpeedOf(runner) > 1e-3f)
            {
                runner.Tick(default, Tick);
                ticks++;
            }

            stop = ticks * Tick;
        }

        /// <summary>Measures a jump from full speed on flat ground.</summary>
        /// <param name="level">Level.</param>
        /// <param name="full">Holds the button; else a tap.</param>
        /// <param name="length">Metres.</param>
        /// <param name="height">Metres.</param>
        /// <param name="time">Seconds in the air.</param>
        public static void Jump(int level, bool full, out float length, out float height, out float time)
        {
            RunnerMotion runner = Rig.Runner(level, default, 0f, new FlatCourse());
            for (int i = 0; i < 60; i++)
            {
                runner.Tick(Rig.Push(), Tick);
            }

            float from = runner.State.Feet.Z;
            height = 0f;
            int ticks = 0;
            bool landedFull = !full;
            runner.Landed += value => landedFull = value;
            do
            {
                runner.Tick(Rig.Push(0f, ticks == 0, full || ticks == 0), Tick);
                height = Math.Max(height, runner.State.Feet.Y);
                ticks++;
            }
            while (!runner.State.Grounded);
            length = runner.State.Feet.Z - from;
            time = ticks * Tick;
            if (landedFull != full)
            {
                throw new InvalidOperationException("The motor reports the wrong kind of landing.");
            }
        }

        /// <summary>Measures the share of the level speed that is left uphill in zone 3, over two seconds.</summary>
        /// <param name="level">Level.</param>
        /// <param name="fromRest">Starts from rest; else at full speed.</param>
        /// <returns>The share, along the slope.</returns>
        public static float ClimbShare(int level, bool fromRest)
        {
            RunnerMotion runner = Climber(level, 10f, 0f);
            for (int i = 0; i < 60 && !fromRest; i++)
            {
                runner.Tick(Rig.Push(), Tick);
            }

            float from = runner.State.M;
            for (int i = 0; i < 120; i++)
            {
                runner.Tick(Rig.Push(), Tick);
            }

            return (runner.State.M - from) / 2f / SpeedLadder.TopSpeed(level);
        }

        /// <summary>Counts the steps without ground on a run of two seconds down the slope of zone 3.</summary>
        /// <param name="level">Level.</param>
        /// <returns>Steps.</returns>
        public static int GroundLostDownhill(int level)
        {
            RunnerMotion runner = Climber(level, 150f, 180f);
            int lost = 0;
            for (int i = 0; i < 120; i++)
            {
                runner.Tick(Rig.Push(180f), Tick);
                lost += runner.State.Grounded ? 0 : 1;
            }

            return lost;
        }

        /// <summary>Runs against fence A, B, C or D from many angles, to the side on which the fence is longer.</summary>
        /// <param name="level">Level.</param>
        /// <param name="number">Number of the box, 0 for A.</param>
        /// <returns>How often the runner came through it, of 31.</returns>
        public static int FencesCrossed(int level, int number = 0)
        {
            CourseMap course = Rig.Course;
            BoxData box = course.Data(AreaId.Zone2).boxes[number];
            float fence = course.ToWorld(AreaId.Zone2, box.fence, 0f).Z;
            float side = box.mouth[1] < 9f ? 9f : -9f;
            int crossed = 0;
            for (int degrees = -75; degrees <= 75; degrees += 5)
            {
                RunnerMotion runner = Rig.Runner(level, course.ToWorld(AreaId.Zone2, box.fence - 12f, side), 0f, course);
                bool through = false;
                for (int i = 0; i < 90; i++)
                {
                    float before = runner.State.Feet.Z;
                    runner.Tick(Rig.Push(degrees), Tick);
                    through |= before < fence && runner.State.Feet.Z >= fence && (runner.State.U > box.mouth[1] || runner.State.U < box.mouth[0]);
                }

                crossed += through ? 1 : 0;
            }

            return crossed;
        }

        /// <summary>Measures the time lost at a post of Gate 1 that stands 0.6 m beside the runner's line.</summary>
        /// <param name="level">Level.</param>
        /// <returns>Seconds.</returns>
        public static float LossAtPost(int level)
        {
            return Loss(level, GatePostX - 0.6f, GatePostZ);
        }

        /// <summary>
        /// Measures the time lost when the runner comes along the road and touches a circle where its surface stands at 45 degrees,
        /// on the free side.
        /// </summary>
        /// <param name="level">Level.</param>
        /// <param name="x">World X of the circle.</param>
        /// <param name="z">World Z.</param>
        /// <param name="radius">Radius.</param>
        /// <param name="behind">Metres behind its middle at which the runner has passed it.</param>
        /// <returns>Seconds.</returns>
        public static float LossAt(int level, float x, float z, float radius, float behind)
        {
            float side = x > 0f ? -1f : 1f;
            return Loss(level, x + side * (radius + CourseMap.RunnerRadius) * 0.7071f, z, behind);
        }

        /// <summary>
        /// Gives every round corner that a runner can meet at 45 degrees. Behind the props the deck of the hall ends soon, and a runner
        /// who goes on straight ahead stands at its rim: there the way behind them is shorter.
        /// </summary>
        /// <returns>World X, world Z and radius by name, and the way behind it where that is shorter than <see cref="Behind"/>.</returns>
        public static Dictionary<string, float[]> RoundObstacles()
        {
            var found = new Dictionary<string, float[]>();
            AreaData hall = Rig.Course.Data(AreaId.Hall);
            foreach (SpotData stand in hall.stands)
            {
                found["stand " + stand.id] = new[] { stand.at[0], stand.at[1], 0.9f };
            }

            foreach (SpotData bay in hall.bays)
            {
                found["bay " + bay.id + " post"] = new[] { bay.at[0], bay.at[1] - 1.2f, 0.4f };
            }

            foreach (SpotData prop in hall.props)
            {
                found[prop.id] = new[] { prop.at[0], prop.at[1], Array.Find(hall.blockers, blocker => blocker.id == prop.id).radius, 0.5f };
            }

            found["gate 1 post"] = new[] { 4.65f, 30.7f, 0.4f };
            found["gate 1 post on the left"] = new[] { -4.65f, 30.7f, 0.4f };
            V3 go = Rig.Course.ToWorld(AreaId.Plaza1, 22f, -2f);
            found["go post left"] = new[] { go.X - 4.65f, go.Z - 0.3f, 0.4f };
            found["go post right"] = new[] { go.X + 4.65f, go.Z - 0.3f, 0.4f };
            AreaData yard = Rig.Course.Data(AreaId.Zone2);
            foreach (BoxData box in yard.boxes)
            {
                V3 mouth = Rig.Course.ToWorld(AreaId.Zone2, box.fence, box.mouth[1]);
                found["fence " + box.id + " left end"] = new[] { mouth.X - 0.4f, mouth.Z, 0.4f };
                mouth = Rig.Course.ToWorld(AreaId.Zone2, box.fence, box.mouth[0]);
                found["fence " + box.id + " right end"] = new[] { mouth.X + 0.4f, mouth.Z, 0.4f };
            }

            // The plaza behind the arch is narrower than the yard: two walls beside it, 0.8 m thick, behind the last metre of the yard.
            float half = Rig.Course.Data(AreaId.Plaza2).width * 0.5f;
            V3 arch = Rig.Course.ToWorld(AreaId.Zone2, yard.length, 0f);
            found["arch of zone 2 left"] = new[] { -half - 0.4f, arch.Z + 0.4f, 0.4f };
            found["arch of zone 2 right"] = new[] { half + 0.4f, arch.Z + 0.4f, 0.4f };
            return found;
        }

        private static RunnerMotion Climber(int level, float m, float yaw)
        {
            CourseMap course = Rig.OpenCourse();
            return Rig.Runner(level, course.ToWorld(AreaId.Zone3, m, FreeLaneU), yaw, course);
        }

        // From rest 5 m before the obstacle to a little behind its middle, against the same way without it.
        private static float Loss(int level, float startX, float z, float behind = Behind)
        {
            RunnerMotion runner = Rig.Runner(level, new V3(startX, Rig.Course.ToWorld(Rig.Course.AreaAt(z), 0f, 0f).Y, z - 5f));
            float speed = SpeedLadder.TopSpeed(level);
            float goal = z + behind;
            int ticks = 0;
            while (runner.State.Feet.Z < goal && ticks < 600)
            {
                runner.Tick(Rig.Push(), Tick);
                ticks++;
            }

            float free = (5f + behind - speed * speed / 120f) / speed + speed / 60f;
            return ticks * Tick - free;
        }
    }
}
