using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// The typed path: the shortest chain of neighbouring keys from the key in front of Tavi to the next useful thing, at most 12 keys
    /// (LEVEL_DESIGN.md section 6). Of several shortest chains it takes the one that keeps closest to the straight way, or to the middle
    /// column of the runway. It never lies on a sign (guide key, Bank pad, Go bar), and not on a key that a stand hides. No allocation after
    /// construction.
    /// </summary>
    public sealed class KeyPath
    {
        /// <summary>Most keys of a path: 24 m. A longer way shows its first 12.</summary>
        public const int Most = 12;

        private const int Nowhere = -1;

        // Two chains that differ by less are equal, so that the same one is taken with 32 and with 64 bits.
        private const float SameWay = 0.001f;

        // A key whose middle lies under a stand is hidden. The stand of a bay is flat at its edge: there a key is still seen, and the path
        // from S2 ends on it.
        private const float BayEdge = 0.3f;

        private readonly KeyMap _map;
        private readonly KeyNeighbours _neighbours;
        private readonly bool[][] _closed = new bool[AreaSpace.AreaCount][];
        private readonly int[] _keys = new int[Most];
        private readonly int[] _steps = new int[KeyMap.GroupSize];
        private readonly int[] _before = new int[KeyMap.GroupSize];
        private readonly int[] _queue = new int[KeyMap.GroupSize];
        private readonly float[] _aside = new float[KeyMap.GroupSize];
        private PathGoal _goal;

        /// <summary>Prepares the search. Call it once for a loaded floor.</summary>
        /// <param name="map">The numbered keys.</param>
        public KeyPath(KeyMap map)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _neighbours = new KeyNeighbours(map);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                if (_neighbours.Has((AreaId)i))
                {
                    _closed[i] = ClosedKeys((AreaId)i);
                }
            }
        }

        /// <summary>Number of keys, 0 when there is no path.</summary>
        public int Count { get; private set; }

        /// <summary>Number of the key under Tavi when the path was laid, -1 before that. It is no part of the path.</summary>
        public int Start { get; private set; } = Nowhere;

        /// <summary>A key of the path.</summary>
        /// <param name="i">0 to Count - 1, the first one next to Tavi.</param>
        /// <returns>Key number.</returns>
        public int KeyAt(int i)
        {
            return _keys[i];
        }

        /// <summary>Lays the path. Costs nothing when neither the key under Tavi nor the goal has changed.</summary>
        /// <param name="area">Tavi's area.</param>
        /// <param name="x">World X of Tavi.</param>
        /// <param name="z">World Z of Tavi.</param>
        /// <param name="goal">Where it leads, in the same area.</param>
        /// <returns>False when no path is needed or possible: Tavi is there, is in a zone, or no chain of keys leads there.</returns>
        public bool Lay(AreaId area, float x, float z, in PathGoal goal)
        {
            int key = _neighbours.Has(area) ? _map.Find(area, x, z) : Nowhere;
            if (key == Start && key != Nowhere && goal.Equals(_goal))
            {
                return Count > 0;
            }

            Forget();
            if (key == Nowhere || IsAt(area, x, z, goal))
            {
                return false;
            }

            Start = key;
            _goal = goal;
            _map.TryResolve(key, out _, out int start);
            int last = Search(area, start, goal);
            if (last == Nowhere)
            {
                return false;
            }

            Count = Math.Min(Most, _steps[last]);
            for (int k = last; k != start; k = _before[k])
            {
                if (_steps[k] <= Most)
                {
                    _keys[_steps[k] - 1] = _map.KeyOf(area, k);
                }
            }

            return true;
        }

        /// <summary>Forgets the path.</summary>
        public void Forget()
        {
            Count = 0;
            Start = Nowhere;
        }

        /// <summary>Tells whether a runner has arrived.</summary>
        /// <param name="area">Area of the goal and the runner.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <param name="goal">The goal.</param>
        /// <returns>True on a key at which the path would end, and past a goal that lies across the way.</returns>
        public bool IsAt(AreaId area, float x, float z, in PathGoal goal)
        {
            if (!_map.TryResolve(_map.Find(area, x, z), out _, out int index))
            {
                return false;
            }

            _map.Space.ToRoad(area, x, z, out float m, out float u);
            return goal.InGateway(m, u) || Ends(area, index, goal);
        }

        /// <summary>Tells whether a key is on the path, where it began, or next to one of these keys. Beyond that it is laid again.</summary>
        /// <param name="key">Key under Tavi.</param>
        /// <returns>True there, false without a path.</returns>
        public bool IsNear(int key)
        {
            if (Count == 0 || !_map.TryResolve(key, out AreaId area, out int index) || !_map.TryResolve(Start, out AreaId own, out int start) || area != own)
            {
                return false;
            }

            bool near = index == start || _neighbours.Touch(area, index, start);
            for (int i = 0; i < Count && !near; i++)
            {
                _map.TryResolve(_keys[i], out _, out int other);
                near = index == other || _neighbours.Touch(area, index, other);
            }

            return near;
        }

        /// <summary>Tells whether a path may lie on a key.</summary>
        /// <param name="area">The hall or a plaza.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <returns>False for signs and for keys under a stand.</returns>
        public bool IsOpen(AreaId area, int index)
        {
            return _closed[(int)area] != null && !_closed[(int)area][index];
        }

        // Row by row outwards from Tavi. When the first key at the goal is taken from the queue, its row is complete: the best one of the row
        // ends the path.
        private int Search(AreaId area, int start, in PathGoal goal)
        {
            KeyData keys = _map.KeysOf(area);
            int count = _map.CountOf(area);
            for (int k = 0; k < count; k++)
            {
                _steps[k] = Nowhere;
            }

            _steps[start] = 0;
            _aside[start] = 0f;
            _before[start] = start;
            _queue[0] = start;
            int read = 0, written = 1, best = Nowhere;
            while (read < written)
            {
                int from = _queue[read++];
                if (best != Nowhere && _steps[from] > _steps[best])
                {
                    break;
                }

                if (from != start && Ends(area, from, goal))
                {
                    best = best == Nowhere || _aside[from] < _aside[best] - SameWay ? from : best;
                }

                for (int i = 0; i < _neighbours.CountOf(area, from); i++)
                {
                    int to = _neighbours.Of(area, from, i);
                    if (_closed[(int)area][to] || (_steps[to] != Nowhere && _steps[to] != _steps[from] + 1))
                    {
                        continue;
                    }

                    float aside = _aside[from] + Aside(keys, start, to, goal);
                    if (_steps[to] == Nowhere)
                    {
                        _queue[written++] = to;
                    }
                    else if (aside >= _aside[to] - SameWay)
                    {
                        continue;
                    }

                    _steps[to] = _steps[from] + 1;
                    _aside[to] = aside;
                    _before[to] = from;
                }
            }

            return best;
        }

        private bool Ends(AreaId area, int index, in PathGoal goal)
        {
            KeyData keys = _map.KeysOf(area);
            return goal.Across ? goal.InGateway(keys.m[index], keys.u[index]) : _map.Away(area, index, goal.M, goal.U) <= goal.Reach;
        }

        // Metres of a key from the way the path should take.
        private static float Aside(KeyData keys, int start, int key, in PathGoal goal)
        {
            if (goal.Across)
            {
                return Math.Abs(keys.u[key] - goal.U);
            }

            float wayM = goal.M - keys.m[start];
            float wayU = goal.U - keys.u[start];
            float cross = ((keys.m[key] - keys.m[start]) * wayU) - ((keys.u[key] - keys.u[start]) * wayM);
            return (float)(Math.Abs(cross) / Math.Max(0.01, Math.Sqrt((wayM * wayM) + (wayU * wayU))));
        }

        private bool[] ClosedKeys(AreaId area)
        {
            var closed = new bool[_map.CountOf(area)];
            AreaData data = _map.Space.Data(area);
            KeyData keys = _map.KeysOf(area);
            for (int k = 0; k < closed.Length; k++)
            {
                KeyLook look = _map.LookOf(area, k);
                bool sign = look.Paint == CapPaint.Bank || look.Paint == CapPaint.GoBar || look.Ink == GlyphInk.Aqua;
                closed[k] = sign || (area == AreaId.Hall && IsHidden(data, keys.m[k], keys.u[k]));
            }

            return closed;
        }

        private static bool IsHidden(AreaData hall, float m, float u)
        {
            return IsUnder(hall.bays, hall.bayRadius - BayEdge, m, u)
                || IsUnder(hall.stands, RadiusOf(hall, "stand"), m, u)
                || Array.Exists(hall.props, prop => IsUnder(prop, RadiusOf(hall, prop.id), m, u));
        }

        private static float RadiusOf(AreaData hall, string kind)
        {
            SpotData blocker = Array.Find(hall.blockers, item => item.id == kind);
            return blocker == null ? 0f : blocker.radius;
        }

        private static bool IsUnder(SpotData[] spots, float radius, float m, float u)
        {
            return Array.Exists(spots, spot => IsUnder(spot, radius, m, u));
        }

        private static bool IsUnder(SpotData spot, float radius, float m, float u)
        {
            float dm = m - spot.at[1];
            float du = u + spot.at[0];
            return (dm * dm) + (du * du) < radius * radius;
        }
    }
}
