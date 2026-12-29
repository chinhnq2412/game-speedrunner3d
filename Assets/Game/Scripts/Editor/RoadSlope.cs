using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// How the road climbs, for what is built along it: it is level or goes straight up, and changes only at the foot and the crest of a
    /// ramp (zones 3 and 9) and where the climb of a zone has a new slope (zones 7 and 9).
    /// </summary>
    internal sealed class RoadSlope
    {
        private readonly CourseMap _course;
        private readonly List<float> _cuts = new List<float>();

        /// <summary>Creates the helper.</summary>
        /// <param name="course">The course of this build.</param>
        public RoadSlope(CourseMap course)
        {
            _course = course;
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                AreaData data = course.Data(Road.Zone(zone));
                if (data?.ramp != null && data.ramp.to > data.ramp.from)
                {
                    _cuts.Add(course.ToWorld(Road.Zone(zone), data.ramp.from, 0f).Z);
                    _cuts.Add(course.ToWorld(Road.Zone(zone), data.ramp.to, 0f).Z);
                }

                foreach (float m in data?.climb?.m ?? new float[0])
                {
                    _cuts.Add(course.ToWorld(Road.Zone(zone), m, 0f).Z);
                }
            }

            _cuts.Sort();
        }

        /// <summary>Gives the height of the road.</summary>
        /// <param name="z">World Z.</param>
        /// <returns>World Y.</returns>
        public float At(float z)
        {
            return _course.RoadY(z);
        }

        /// <summary>Gives how steep the road is at a place.</summary>
        /// <param name="course">The course.</param>
        /// <param name="area">The area.</param>
        /// <param name="m">Metres along it, not within half a metre of a place where the slope changes.</param>
        /// <returns>Metres up for each metre along world Z; 0 on a level road.</returns>
        public static float SteepAt(CourseMap course, AreaId area, float m)
        {
            const float Reach = 0.5f;
            V3 from = course.ToWorld(area, m - Reach, 0f);
            V3 to = course.ToWorld(area, m + Reach, 0f);
            return (to.Y - from.Y) / (to.Z - from.Z);
        }

        /// <summary>Gives the matrix that leans a thing with the road about its own place: every point goes up as far as the road does there.</summary>
        /// <param name="steep">Metres up for each metre along world Z.</param>
        /// <returns>The matrix for points round that place, with the axes of the world.</returns>
        public static Matrix4x4 LeanBy(float steep)
        {
            Matrix4x4 lean = Matrix4x4.identity;
            lean.m12 = steep;
            return lean;
        }

        /// <summary>Cuts a part of the road where its slope changes.</summary>
        /// <param name="from">World Z of its start.</param>
        /// <param name="to">World Z of its end.</param>
        /// <returns>One or more straight pieces.</returns>
        public List<(float From, float To)> Straight(float from, float to)
        {
            var pieces = new List<(float From, float To)>();
            foreach (float cut in _cuts)
            {
                if (cut > from && cut < to)
                {
                    pieces.Add((from, cut));
                    from = cut;
                }
            }

            pieces.Add((from, to));
            return pieces;
        }

        /// <summary>
        /// Gives the matrix that brings a thing from a level road to this one. On a slope every point goes up as far as the road does at
        /// its place, so posts stay upright and what runs along the road climbs with it.
        /// </summary>
        /// <param name="z">World Z of the middle of the thing. It must not lie across a place where the slope changes.</param>
        /// <returns>The matrix for world points.</returns>
        public Matrix4x4 Lean(float z)
        {
            Matrix4x4 lean = Matrix4x4.identity;
            int next = 0;
            while (next < _cuts.Count && _cuts[next] <= z)
            {
                next++;
            }

            if (next == 0)
            {
                return lean;
            }

            float from = _cuts[next - 1];
            if (next == _cuts.Count)
            {
                lean.m13 = At(from);
                return lean;
            }

            float steep = (At(_cuts[next]) - At(from)) / (_cuts[next] - from);
            lean.m12 = steep;
            lean.m13 = At(from) - (steep * from);
            return lean;
        }
    }
}
