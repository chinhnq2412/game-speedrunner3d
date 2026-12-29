using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// Where every area lies in the world. This is the floor's own copy of the area-to-world rule of DevTools/formats.md
    /// section 1, because this assembly may not reach <see cref="ICourse"/>; lane A compares the two in a test.
    /// Nothing behind a closed zone (AreaData.closedAt above 0) or behind the first plaza with a shut Go gate (GoData.shutFrom) exists
    /// here, so nobody builds it. What lies behind a zone exists only together with the zone. Immutable after construction.
    /// </summary>
    public sealed class AreaSpace
    {
        /// <summary>Number of values in <see cref="AreaId"/>.</summary>
        public const int AreaCount = Road.AreaCount;

        private const double DegreesToRadians = Math.PI / 180.0;
        private const double RadiansToDegrees = 180.0 / Math.PI;

        private readonly AreaData[] _data = new AreaData[AreaCount];
        private readonly float[] _startZ = new float[AreaCount];
        private readonly float[] _startY = new float[AreaCount];
        private readonly AreaId _shut;

        /// <summary>Places the areas one behind the other. A missing file only leaves its area out.</summary>
        /// <param name="areas">The area files; the plaza file is used once behind each of the zones 1 to 8, up to the first shut Go gate.</param>
        /// <exception cref="ArgumentNullException">The list is null.</exception>
        public AreaSpace(IReadOnlyList<AreaData> areas)
        {
            if (areas == null)
            {
                throw new ArgumentNullException(nameof(areas));
            }

            AreaData plaza = Pick(areas, "plaza");
            Put(AreaId.Hall, Pick(areas, "hall"), 0f, 0f);
            float height = 0f;
            for (int number = 1; number <= Road.ZoneCount; number++)
            {
                AreaData zone = Pick(areas, "zone" + number);
                if (zone == null)
                {
                    continue;
                }

                Put(Road.Zone(number), zone, zone.originZ, height);
                if (zone.closedAt > 0f)
                {
                    break;
                }

                float end = HasRamp(zone)
                    ? zone.originZ + zone.ramp.from + zone.ramp.run + (zone.length - zone.ramp.to)
                    : zone.originZ + zone.length;
                height += HasRamp(zone) ? zone.ramp.rise : 0f;
                height += HasPoints(zone.climb) ? zone.climb.value[zone.climb.value.Length - 1] : 0f;
                AreaId behind = Road.Behind(number);
                Put(behind, Road.IsPlaza(behind) ? plaza : Pick(areas, "crown"), end, height);
                if (Road.IsPlaza(behind) && plaza != null && plaza.go.shutFrom > 0 && number >= plaza.go.shutFrom)
                {
                    // The Go gate of this plaza is shut: no floor is built behind it.
                    _shut = behind;
                    break;
                }
            }
        }

        /// <summary>Tells whether an area is built.</summary>
        /// <param name="area">The area.</param>
        /// <returns>True when its file was given and neither a closed zone nor a shut Go gate lies before it.</returns>
        public bool Has(AreaId area)
        {
            return _data[(int)area] != null;
        }

        /// <summary>Tells whether an area is the plaza with the shut Go gate.</summary>
        /// <param name="area">The area.</param>
        /// <returns>True for that plaza, false for every other area.</returns>
        public bool IsShut(AreaId area)
        {
            // The hall has no Go gate, so its number stands for "none is shut".
            return area != AreaId.Hall && area == _shut;
        }

        /// <summary>The file of an area.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The data, or null when the area is not built.</returns>
        public AreaData Data(AreaId area)
        {
            return _data[(int)area];
        }

        /// <summary>The place in area coordinates up to which the area is built.</summary>
        /// <param name="area">A built area.</param>
        /// <returns>Metres along the road.</returns>
        public float OpenLength(AreaId area)
        {
            AreaData data = _data[(int)area];
            if (area == AreaId.Hall)
            {
                return data.deck.neckToY;
            }

            return data.closedAt > 0f ? data.closedAt : data.length;
        }

        /// <summary>Turns an area point into a world point on the flat surface of the key tops.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <param name="u">Metres across, plus on the left.</param>
        /// <param name="x">World X.</param>
        /// <param name="y">World Y.</param>
        /// <param name="z">World Z.</param>
        public void ToWorld(AreaId area, float m, float u, out float x, out float y, out float z)
        {
            int i = (int)area;
            AreaData data = _data[i];
            x = -u;
            y = _startY[i];
            z = _startZ[i] + m;
            if (HasPoints(data.climb))
            {
                y += ValueAt(data.climb, m);
            }

            if (!HasRamp(data) || m <= data.ramp.from)
            {
                return;
            }

            if (m >= data.ramp.to)
            {
                y += data.ramp.rise;
                z = _startZ[i] + data.ramp.from + data.ramp.run + (m - data.ramp.to);
                return;
            }

            double angle = data.ramp.degrees * DegreesToRadians;
            y += (float)((m - data.ramp.from) * Math.Sin(angle));
            z = (float)(_startZ[i] + data.ramp.from + ((m - data.ramp.from) * Math.Cos(angle)));
        }

        /// <summary>Turns a world point into area coordinates. The height is not needed: every road is a graph over X and Z.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <param name="m">Metres along the road; along the slope on a ramp.</param>
        /// <param name="u">Metres across, plus on the left.</param>
        public void ToRoad(AreaId area, float x, float z, out float m, out float u)
        {
            int i = (int)area;
            AreaData data = _data[i];
            u = -x;
            m = z - _startZ[i];
            if (!HasRamp(data) || m <= data.ramp.from)
            {
                return;
            }

            float onRamp = m - data.ramp.from;
            m = onRamp >= data.ramp.run
                ? data.ramp.to + (onRamp - data.ramp.run)
                : (float)(data.ramp.from + (onRamp / Math.Cos(data.ramp.degrees * DegreesToRadians)));
        }

        /// <summary>The middle of the road: the smooth line that runners, cameras and guides follow. The same numbers as in the rules.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>u of the line where the road winds, u of the island in zone 1; 0 over a gap and in every straight area.</returns>
        public float CentreU(AreaId area, float m)
        {
            AreaData data = _data[(int)area];
            for (int i = 0; data.islands != null && i < data.islands.Length; i++)
            {
                IslandData island = data.islands[i];
                if (m >= island.m[0] && m <= island.m[1])
                {
                    return island.u;
                }
            }

            return AreaParts.CentreU(data, m);
        }

        /// <summary>
        /// How steep the road is at a place: the slow ramp and a gentle climb alike, because the caps lie on both. It says nothing about the
        /// speed of a runner; only the rules know which slope slows him.
        /// </summary>
        /// <param name="area">A built area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>Degrees, 0 on level ground.</returns>
        public float Slope(AreaId area, float m)
        {
            AreaData data = _data[(int)area];
            return HasRamp(data) && m > data.ramp.from && m < data.ramp.to
                ? data.ramp.degrees
                : (float)(Math.Atan(RiseAt(data.climb, m)) * RadiansToDegrees);
        }

        /// <summary>
        /// Length of the road for one metre of m. On the ramp m runs along the slope, so it is 1 there as on level ground. A climb is measured
        /// on the map: there the road is a little longer than its m, and a flat piece has to be stretched so that it reaches the next one.
        /// </summary>
        /// <param name="area">A built area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>1 or a little more.</returns>
        public float Stretch(AreaId area, float m)
        {
            double rise = RiseAt(_data[(int)area].climb, m);
            return rise == 0.0 ? 1f : (float)Math.Sqrt(1.0 + (rise * rise));
        }

        /// <summary>Finds the area over which a world point lies, by its place along the road.</summary>
        /// <param name="z">World Z.</param>
        /// <param name="area">The area, or the nearest one before or behind the built road.</param>
        /// <returns>False when nothing is built.</returns>
        public bool TryFind(float z, out AreaId area)
        {
            area = AreaId.Hall;
            bool found = false;
            for (int i = 0; i < AreaCount; i++)
            {
                if (_data[i] != null && (!found || z >= _startZ[i]))
                {
                    area = (AreaId)i;
                    found = true;
                }
            }

            return found;
        }

        /// <summary>Tells whether an area file describes the steep slope on which m runs along the slope.</summary>
        /// <param name="data">The file, or null.</param>
        /// <returns>True for zone 3 and zone 9.</returns>
        public static bool HasRamp(AreaData data)
        {
            return data != null && data.ramp != null && data.ramp.degrees > 0f;
        }

        /// <summary>
        /// The places inside an area where the road changes its slope: both ends of the ramp and the points of the climb. A flat piece of
        /// floor may not go over one of them.
        /// </summary>
        /// <param name="data">File of an area.</param>
        /// <returns>Metres along the road, rising, without the two ends of the area.</returns>
        public static List<float> Folds(AreaData data)
        {
            var folds = new List<float>();
            if (HasRamp(data))
            {
                folds.Add(data.ramp.from);
                folds.Add(data.ramp.to);
            }

            for (int i = 0; HasPoints(data.climb) && i < data.climb.m.Length; i++)
            {
                float m = data.climb.m[i];
                if (m > 0f && m < data.length && !folds.Contains(m))
                {
                    folds.Add(m);
                }
            }

            folds.Sort();
            return folds;
        }

        /// <summary>Tells whether a line of points is given. A line that a file leaves out may be null or an empty object.</summary>
        /// <param name="line">The line, or null.</param>
        /// <returns>True when it has a point.</returns>
        internal static bool HasPoints(ProfileData line)
        {
            return line != null && line.m != null && line.m.Length > 0;
        }

        /// <summary>Value of a line at a place: straight between two points, level before the first and behind the last one.</summary>
        /// <param name="line">A line with points.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>The value in metres.</returns>
        internal static float ValueAt(ProfileData line, float m)
        {
            int next = NextPoint(line, m);
            if (next == 0 || next == line.m.Length)
            {
                return line.value[Math.Min(next, line.m.Length - 1)];
            }

            float share = (m - line.m[next - 1]) / (line.m[next] - line.m[next - 1]);
            return line.value[next - 1] + ((line.value[next] - line.value[next - 1]) * share);
        }

        // Metres up for one metre of m on a climb; 0 without a climb and on its level ends.
        private static double RiseAt(ProfileData climb, float m)
        {
            int next = HasPoints(climb) ? NextPoint(climb, m) : 0;
            return next == 0 || next == climb.m.Length
                ? 0.0
                : (climb.value[next] - climb.value[next - 1]) / (double)(climb.m[next] - climb.m[next - 1]);
        }

        // Number of the first point behind a place; the number of points when all lie before it.
        private static int NextPoint(ProfileData line, float m)
        {
            int next = 0;
            while (next < line.m.Length && line.m[next] <= m)
            {
                next++;
            }

            return next;
        }

        private static AreaData Pick(IReadOnlyList<AreaData> areas, string id)
        {
            for (int i = 0; i < areas.Count; i++)
            {
                if (areas[i] != null && areas[i].id == id)
                {
                    return areas[i];
                }
            }

            return null;
        }

        private void Put(AreaId area, AreaData data, float z, float y)
        {
            _data[(int)area] = data;
            _startZ[(int)area] = area == AreaId.Hall && data != null ? data.originZ : z;
            _startY[(int)area] = y;
        }
    }
}
