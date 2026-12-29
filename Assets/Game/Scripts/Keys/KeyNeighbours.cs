using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// Which keys lie side by side in the hall and on the plazas: across a seam, or across the snow between the field and the Charge Loop.
    /// Keys that only touch at a corner are no neighbours. Found once from the key files; no allocation in the queries.
    /// </summary>
    public sealed class KeyNeighbours
    {
        // From the middle of a side the search goes straight on until it finds a key. The widest snow threshold that a path may cross is
        // 1.73 m (S1 to the Charge Loop); a place where a whole key is missing is wider than the search reaches.
        private const float FirstLook = 0.3f, LookEvery = 0.4f, LookUntil = 1.95f;
        private const float OnKey = 0.05f;

        // Keys in a brick pattern have two neighbours on one side: each side is searched at its middle and near both ends.
        private const float NearEnd = 0.6f;

        private readonly int[][] _start = new int[AreaSpace.AreaCount][];
        private readonly int[][] _next = new int[AreaSpace.AreaCount][];

        /// <summary>Finds the neighbours of all keys on which a typed path may lie.</summary>
        /// <param name="map">The numbered keys.</param>
        public KeyNeighbours(KeyMap map)
        {
            if (map == null)
            {
                throw new ArgumentNullException(nameof(map));
            }

            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                var area = (AreaId)i;
                if (map.CountOf(area) == 0 || !IsSafe(area))
                {
                    continue;
                }

                // All plazas are built from one file.
                if (area == AreaId.Plaza1 || !SameKeys(map, area, AreaId.Plaza1))
                {
                    Search(map, area);
                }
                else
                {
                    _start[i] = _start[(int)AreaId.Plaza1];
                    _next[i] = _next[(int)AreaId.Plaza1];
                }
            }
        }

        /// <summary>Tells whether an area has no danger, so that a typed path may lie in it.</summary>
        /// <param name="area">The area.</param>
        /// <returns>True for the hall and the plazas.</returns>
        public static bool IsSafe(AreaId area)
        {
            return area == AreaId.Hall || Road.IsPlaza(area);
        }

        /// <summary>Tells whether the neighbours in an area are known.</summary>
        /// <param name="area">The area.</param>
        /// <returns>False in a zone and where nothing is built.</returns>
        public bool Has(AreaId area)
        {
            return _start[(int)area] != null;
        }

        /// <summary>Number of neighbours of a key.</summary>
        /// <param name="area">An area with known neighbours.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <returns>The number.</returns>
        public int CountOf(AreaId area, int index)
        {
            int[] start = _start[(int)area];
            return start[index + 1] - start[index];
        }

        /// <summary>A neighbour of a key.</summary>
        /// <param name="area">An area with known neighbours.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <param name="number">0 to CountOf - 1.</param>
        /// <returns>Entry of the neighbour in the key file.</returns>
        public int Of(AreaId area, int index, int number)
        {
            return _next[(int)area][_start[(int)area][index] + number];
        }

        /// <summary>Tells whether two keys lie side by side.</summary>
        /// <param name="area">An area with known neighbours.</param>
        /// <param name="a">Entry of one key.</param>
        /// <param name="b">Entry of the other key.</param>
        /// <returns>True for neighbours.</returns>
        public bool Touch(AreaId area, int a, int b)
        {
            for (int i = 0; i < CountOf(area, a); i++)
            {
                if (Of(area, a, i) == b)
                {
                    return true;
                }
            }

            return false;
        }

        private static bool SameKeys(KeyMap map, AreaId a, AreaId b)
        {
            return map.KeysOf(a) == map.KeysOf(b) && map.CountOf(a) == map.CountOf(b);
        }

        private void Search(KeyMap map, AreaId area)
        {
            int count = map.CountOf(area);
            KeyData keys = map.KeysOf(area);
            var found = new List<int>[count];
            for (int k = 0; k < count; k++)
            {
                found[k] = new List<int>();
            }

            for (int k = 0; k < count; k++)
            {
                for (int end = -1; end <= 1; end++)
                {
                    float alongM = end * NearEnd * keys.halfM[k];
                    float alongU = end * NearEnd * keys.halfU[k];
                    Look(map, area, k, alongM, keys.halfU[k], 0f, 1f, found);
                    Look(map, area, k, alongM, -keys.halfU[k], 0f, -1f, found);
                    Look(map, area, k, keys.halfM[k], alongU, 1f, 0f, found);
                    Look(map, area, k, -keys.halfM[k], alongU, -1f, 0f, found);
                }
            }

            var start = new int[count + 1];
            var next = new List<int>();
            for (int k = 0; k < count; k++)
            {
                next.AddRange(found[k]);
                start[k + 1] = next.Count;
            }

            _start[(int)area] = start;
            _next[(int)area] = next.ToArray();
        }

        // From a point on the edge of a key, given from its middle, straight away from it to the next key.
        private static void Look(KeyMap map, AreaId area, int key, float fromM, float fromU, float awayM, float awayU, List<int>[] found)
        {
            for (float gone = FirstLook; gone <= LookUntil; gone += LookEvery)
            {
                PlaceOn(map, area, key, fromM + (awayM * gone), fromU + (awayU * gone), out float m, out float u);
                map.Space.ToWorld(area, m, u, out float x, out _, out float z);
                if (!map.TryResolve(map.Find(area, x, z), out _, out int other) || other == key || map.Away(area, other, m, u) > OnKey)
                {
                    continue;
                }

                Link(found, key, other);
                Link(found, other, key);
                return;
            }
        }

        // A key of a circle has its own directions: outwards along the radius, and round the circle.
        private static void PlaceOn(KeyMap map, AreaId area, int key, float dm, float du, out float m, out float u)
        {
            KeyData keys = map.KeysOf(area);
            m = keys.m[key] + dm;
            u = keys.u[key] + du;
            if (keys.bend[key] <= 0f)
            {
                return;
            }

            float[] centre = map.Space.Data(area).deck.centre;
            double radius = keys.bend[key] + dm;
            double angle = Math.Atan2(keys.u[key] + centre[0], keys.m[key] - centre[1]) + (du / keys.bend[key]);
            m = (float)(centre[1] + (radius * Math.Cos(angle)));
            u = (float)((radius * Math.Sin(angle)) - centre[0]);
        }

        private static void Link(List<int>[] found, int from, int to)
        {
            if (!found[from].Contains(to))
            {
                found[from].Add(to);
            }
        }
    }
}
