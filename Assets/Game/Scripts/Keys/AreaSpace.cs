using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// Where every area lies in the world. This is the floor's own copy of the area-to-world rule of DevTools/formats.md
    /// section 1, because this assembly may not reach <see cref="ICourse"/>; lane A compares the two in a test.
    /// Nothing behind a closed zone (AreaData.closedAt above 0) or behind the first plaza with a shut Go gate (GoData.shutFrom) exists
    /// here, so nobody builds it. Immutable after construction.
    /// </summary>
    public sealed class AreaSpace
    {
        /// <summary>Number of values in <see cref="AreaId"/>.</summary>
        public const int AreaCount = 7;

        private const double DegreesToRadians = Math.PI / 180.0;

        private readonly AreaData[] _data = new AreaData[AreaCount];
        private readonly float[] _startZ = new float[AreaCount];
        private readonly float[] _startY = new float[AreaCount];
        private readonly AreaId _shut;

        /// <summary>Places the areas one behind the other. A missing file only leaves its area out.</summary>
        /// <param name="areas">The area files; the plaza file is used once behind every open zone, up to the first shut Go gate.</param>
        /// <exception cref="ArgumentNullException">The list is null.</exception>
        public AreaSpace(IReadOnlyList<AreaData> areas)
        {
            if (areas == null)
            {
                throw new ArgumentNullException(nameof(areas));
            }

            AreaData plaza = Pick(areas, "plaza");
            Put(AreaId.Hall, Pick(areas, "hall"), 0f, 0f);
            for (int i = 0; i < 3; i++)
            {
                AreaData zone = Pick(areas, "zone" + (i + 1));
                if (zone == null)
                {
                    continue;
                }

                Put((AreaId)((int)AreaId.Zone1 + (2 * i)), zone, zone.originZ, 0f);
                if (zone.closedAt > 0f)
                {
                    break;
                }

                float end = HasRamp(zone)
                    ? zone.originZ + zone.ramp.from + zone.ramp.run + (zone.length - zone.ramp.to)
                    : zone.originZ + zone.length;
                Put((AreaId)((int)AreaId.Plaza1 + (2 * i)), plaza, end, HasRamp(zone) ? zone.ramp.rise : 0f);
                if (plaza != null && plaza.go.shutFrom > 0 && i + 1 >= plaza.go.shutFrom)
                {
                    // The Go gate of this plaza is shut: no floor is built behind it.
                    _shut = (AreaId)((int)AreaId.Plaza1 + (2 * i));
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

        /// <summary>The climb at a place.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>Degrees, 0 on level ground.</returns>
        public float Slope(AreaId area, float m)
        {
            AreaData data = _data[(int)area];
            return HasRamp(data) && m > data.ramp.from && m < data.ramp.to ? data.ramp.degrees : 0f;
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

        /// <summary>Tells whether an area file describes a climb.</summary>
        /// <param name="data">The file, or null.</param>
        /// <returns>True for zone 3.</returns>
        public static bool HasRamp(AreaData data)
        {
            return data != null && data.ramp != null && data.ramp.degrees > 0f;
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
