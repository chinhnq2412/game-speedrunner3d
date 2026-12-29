using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Small helpers of the domain tests: the real course, a runner on it, and straight inputs.</summary>
    internal static class Rig
    {
        /// <summary>Length of a fixed step in seconds.</summary>
        public const float Step = 1f / 60f;

        private static CourseMap _course;
        private static CourseMap _wholeRoad;
        private static CourseMap _shutRoad;

        /// <summary>Gets the course made from the files of the game. Tests must not change it.</summary>
        public static CourseMap Course => _course ?? (_course = new CourseMap(AreaReader.AllAreas()));

        /// <summary>Gets the course with all nine zones and every Go gate open, whatever this build shuts. Tests must not change it.</summary>
        public static CourseMap WholeRoad => _wholeRoad ?? (_wholeRoad = Open(AreaReader.AllAreas()));

        /// <summary>Gets the course of a build that ends at the shut Go gate of plaza 8, as it did before zone 9 stood there. Tests must not change it.</summary>
        public static CourseMap ShutRoad
        {
            get
            {
                if (_shutRoad == null)
                {
                    List<AreaData> areas = AreaReader.AllAreas();
                    areas.Find(area => area.id == "plaza").go.shutFrom = 8;
                    _shutRoad = new CourseMap(areas);
                }

                return _shutRoad;
            }
        }

        /// <summary>Makes the course of zones 1 to 3 with every zone open to its end and every Go gate open.</summary>
        /// <returns>A new course.</returns>
        public static CourseMap OpenCourse()
        {
            return Open(AreaReader.FirstAreas());
        }

        /// <summary>Makes the course of the game once more, for a test that changes its data.</summary>
        /// <returns>A new course.</returns>
        public static CourseMap OwnCourse()
        {
            return new CourseMap(AreaReader.AllAreas());
        }

        /// <summary>
        /// Makes the course of a build that ends at a closed fence in the yard, 6 m behind fence B, as U1 did. The third Go gate is shut, as it
        /// was then, wherever the game has its shut gate now.
        /// </summary>
        /// <returns>A new course.</returns>
        public static CourseMap ClosedCourse()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "zone2").closedAt = 56f;
            areas.Find(area => area.id == "plaza").go.shutFrom = 3;
            return new CourseMap(areas);
        }

        /// <summary>Makes a runner of a fixed level at rest.</summary>
        /// <param name="level">Speed level.</param>
        /// <param name="feet">Where it stands.</param>
        /// <param name="yaw">Heading in degrees.</param>
        /// <param name="course">The course; null for the real one.</param>
        /// <returns>The runner.</returns>
        public static RunnerMotion Runner(int level, V3 feet, float yaw = 0f, ICourse course = null)
        {
            var runner = new RunnerMotion(RunnerMotion.MakeNumbers(), course ?? Course, () => level);
            runner.Place(feet, yaw);
            return runner;
        }

        /// <summary>Makes a full push of the stick.</summary>
        /// <param name="degrees">Direction, 0 = along the road, plus to the right.</param>
        /// <param name="press">The jump button goes down.</param>
        /// <param name="held">The jump button is down.</param>
        /// <returns>The input.</returns>
        public static RunnerInput Push(float degrees = 0f, bool press = false, bool held = false)
        {
            double angle = degrees * Math.PI / 180.0;
            return new RunnerInput { MoveX = (float)Math.Sin(angle), MoveZ = (float)Math.Cos(angle), JumpPressed = press, JumpHeld = held };
        }

        /// <summary>Writes a state so that two states are the same text only when every number is the same to the last bit.</summary>
        /// <param name="state">The state.</param>
        /// <returns>The text.</returns>
        public static string Bits(in RunnerState state)
        {
            var bits = new System.Text.StringBuilder();
            foreach (float value in new[] { state.Feet.X, state.Feet.Y, state.Feet.Z, state.Velocity.X, state.Velocity.Y, state.Velocity.Z, state.Yaw, state.M, state.U })
            {
                bits.Append(BitConverter.ToInt32(BitConverter.GetBytes(value), 0)).Append(' ');
            }

            return bits.Append(state.Grounded).Append(' ').Append(state.Mode).Append(' ').Append(state.Area).Append(' ').Append(state.Deck).ToString();
        }

        /// <summary>Gives the horizontal speed of a runner.</summary>
        /// <param name="runner">The runner.</param>
        /// <returns>Metres per second.</returns>
        public static float SpeedOf(RunnerMotion runner)
        {
            V3 velocity = runner.State.Velocity;
            return (float)Math.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
        }

        private static CourseMap Open(List<AreaData> areas)
        {
            areas.Find(area => area.id == "zone2").closedAt = 0f;
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            return new CourseMap(areas);
        }
    }

    /// <summary>An endless flat floor with nothing on it, or with a gap, for measurements.</summary>
    internal sealed class FlatCourse : ICourse
    {
        /// <summary>First and last Z of a gap; none while both are 0.</summary>
        public float GapFrom, GapTo;

        /// <inheritdoc/>
        public bool TryGround(float x, float z, out GroundHit hit)
        {
            hit = new GroundHit { SpeedShare = 1f, Area = AreaId.Zone1 };
            return !(z > GapFrom && z < GapTo);
        }

        /// <inheritdoc/>
        public void PushOut(ref float x, ref float z, ref float vx, ref float vz, float feetY, float radius)
        {
        }

        /// <inheritdoc/>
        public void ToRoad(AreaId area, float x, float z, out float m, out float u)
        {
            m = z;
            u = -x;
        }

        /// <inheritdoc/>
        public V3 ToWorld(AreaId area, float m, float u)
        {
            return new V3(-u, 0f, m);
        }

        /// <inheritdoc/>
        public V3 ReturnPoint(int deck, float m)
        {
            return default;
        }
    }
}
