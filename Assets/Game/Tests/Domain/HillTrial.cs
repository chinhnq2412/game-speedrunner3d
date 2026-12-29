using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Runs up Tumble Hill without the rest of the game, for the tests of zone 3.</summary>
    public static class HillTrial
    {
        /// <summary>The course of the game. Tests must not change it.</summary>
        public static readonly CourseMap Hill = Rig.Course;

        private const float Tick = Rig.Step;
        private static CourseMap _bare;

        /// <summary>Gets the data of zone 3.</summary>
        public static AreaData Data => Hill.Data(AreaId.Zone3);

        /// <summary>Makes a clock of the tyres on the open course.</summary>
        /// <returns>A new clock that waits.</returns>
        public static TyreClock Clock()
        {
            return new TyreClock(Data, Hill);
        }

        /// <summary>Makes a clock that has started and run for some time without anybody near.</summary>
        /// <param name="seconds">Seconds since the gate.</param>
        /// <returns>The clock.</returns>
        public static TyreClock ClockAt(float seconds)
        {
            TyreClock clock = Clock();
            RunnerState far = At(0f, 0f);
            clock.Tick(far, Tick);
            for (int i = 0; i < (int)Math.Round(seconds / Tick); i++)
            {
                clock.Tick(far, Tick);
            }

            return clock;
        }

        /// <summary>Makes the state of a runner that stands on the ramp.</summary>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across the road.</param>
        /// <param name="height">Metres above the ramp.</param>
        /// <returns>The state.</returns>
        public static RunnerState At(float m, float u, float height = 0f)
        {
            V3 ground = Hill.ToWorld(AreaId.Zone3, m, u);
            var feet = new V3(ground.X, ground.Y + height, ground.Z);
            return new RunnerState { Area = AreaId.Zone3, M = m, U = u, Feet = feet, Grounded = height <= 0f, Mode = height > 0f ? RunnerMode.Air : RunnerMode.Run };
        }

        /// <summary>Tells whether a band lies on a place.</summary>
        /// <param name="view">The dangers.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across the road.</param>
        /// <returns>True inside a band.</returns>
        public static bool Marked(in DangerView view, float m, float u)
        {
            foreach (MarkArea mark in view.Marks)
            {
                if (mark.Area == AreaId.Zone3 && Math.Abs(mark.M - m) <= mark.HalfM && Math.Abs(mark.U - u) <= mark.HalfU)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Lets the automatic player run from the gate to the arch.</summary>
        /// <param name="level">Speed level.</param>
        /// <param name="wait">Seconds it stands behind the gate first.</param>
        /// <param name="u">Where it comes through the gate.</param>
        /// <param name="calm">With the help option "Calm dangers".</param>
        /// <returns>What happened.</returns>
        public static HillRun Run(int level, float wait = 0f, float u = 0f, bool calm = false)
        {
            var run = new HillRun { Nearest = float.MaxValue };
            TyreClock tyres = Clock();
            tyres.Calm = calm;
            tyres.Restart();
            RunnerMotion tavi = Rig.Runner(level, Hill.ToWorld(AreaId.Zone3, 0.05f, u), 0f, Hill);
            var pilot = new HillPilot(Hill, tyres);
            var met = new HashSet<int>();
            int ticks = 0;
            for (; tavi.State.Area == AreaId.Zone3 && ticks < 60 * 120; ticks++)
            {
                tyres.Tick(tavi.State, Tick);
                RunnerInput input = ticks * Tick < wait ? default : pilot.Next(tavi.State, SpeedLadder.TopSpeed(level));
                tavi.Tick(input, Tick);
                run.Hits += tyres.Hits(tavi.State) ? 1 : 0;
                foreach (TyreBody tyre in tyres.Bodies)
                {
                    float along = Math.Abs(tyre.M - tavi.State.M);
                    if (tyre.Stage == TyreStage.Rolling && along < 0.5f)
                    {
                        met.Add(tyre.Row);
                    }

                    if (tyre.Stage == TyreStage.Rolling && along < 2.3f && tyre.Lift <= 0f)
                    {
                        run.Nearest = Math.Min(run.Nearest, Math.Abs(tyre.U - tavi.State.U) - Data.tyres.width * 0.5f);
                    }
                }
            }

            run.Seconds = ticks * Tick;
            run.Rows = met.Count;
            run.Through = tavi.State.Area == AreaId.Plaza3;
            return run;
        }

        /// <summary>
        /// Measures the time lost at an outer corner of a shelter that a runner touches at 45 degrees, against the same way on the same hill
        /// without shelters.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="shelter">Number of the shelter.</param>
        /// <param name="side">1 for the left side, -1 for the right one.</param>
        /// <param name="down">Comes down the hill to an upper corner; else up it to a lower one.</param>
        /// <returns>Seconds.</returns>
        public static float LossAtCorner(int level, int shelter, int side, bool down)
        {
            ShelterData data = Data.shelters[shelter];
            float u = HillShelter.LaneU(Data, data.lane) + side * (Data.lanes.width * 0.5f + (0.4f + CourseMap.RunnerRadius) * 0.7071f);
            float corner = down ? data.m + data.length : data.m;
            return (TicksPast(Hill, level, corner, u, down) - TicksPast(Bare(), level, corner, u, down)) * Tick;
        }

        private static int TicksPast(CourseMap course, int level, float corner, float u, bool down)
        {
            float way = down ? -1f : 1f;
            float yaw = down ? 180f : 0f;
            RunnerMotion runner = Rig.Runner(level, course.ToWorld(AreaId.Zone3, corner - 5f * way, u), yaw, course);
            int ticks = 0;
            while ((runner.State.M - corner) * way < 2f && ticks < 600)
            {
                runner.Tick(Rig.Push(yaw), Tick);
                ticks++;
            }

            return ticks;
        }

        private static CourseMap Bare()
        {
            if (_bare == null)
            {
                List<AreaData> areas = AreaReader.AllAreas();
                areas.Find(area => area.id == "zone3").shelters = new ShelterData[0];
                _bare = new CourseMap(areas);
            }

            return _bare;
        }
    }

    /// <summary>One run up the hill.</summary>
    public struct HillRun
    {
        /// <summary>It came through the arch.</summary>
        public bool Through;

        /// <summary>Steps in which a tyre touched the runner, and the rows that passed it.</summary>
        public int Hits, Rows;

        /// <summary>Seconds from the gate to the arch, and the least room beside a tyre in metres, from the middle of the runner.</summary>
        public float Seconds, Nearest;
    }
}
