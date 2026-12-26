using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// Gives every built key a number and finds keys: the one under a foot by row arithmetic (loop and rim by angle, the few
    /// alcove keys one by one), and those inside a mark or a wave. Immutable after construction, no allocation in the queries.
    /// </summary>
    public sealed class KeyMap
    {
        /// <summary>Number of key groups. A group shares one material and one state texture: the hall, or a zone with its plaza.</summary>
        public const int GroupCount = 4;

        /// <summary>Keys one group may hold: 64 x 32 texels, two for each key.</summary>
        public const int GroupSize = 1024;

        /// <summary>Highest key number plus one.</summary>
        public const int KeySpace = GroupCount * GroupSize;

        private const int GroupBits = 10;
        private const float NewRow = 0.5f;
        private const float InsideTolerance = 0.01f;
        private const double FullTurn = Math.PI * 2.0;

        private readonly KeyData[] _keys = new KeyData[AreaSpace.AreaCount];
        private readonly int[] _first = new int[AreaSpace.AreaCount];
        private readonly int[] _count = new int[AreaSpace.AreaCount];
        private readonly RowTable[] _rows = new RowTable[AreaSpace.AreaCount];
        private readonly KeyLook[][] _looks = new KeyLook[AreaSpace.AreaCount][];
        private Circle _loop;
        private Circle _rim;
        private int _alcoves;
        private float _centreM;
        private float _centreU;

        /// <summary>Numbers the keys of all built areas.</summary>
        /// <param name="space">Where the areas lie.</param>
        /// <param name="keys">All key files.</param>
        /// <exception cref="ArgumentException">A built area has no key file, or a group holds too many keys.</exception>
        public KeyMap(AreaSpace space, IReadOnlyList<KeyData> keys)
        {
            Space = space ?? throw new ArgumentNullException(nameof(space));
            if (keys == null)
            {
                throw new ArgumentNullException(nameof(keys));
            }

            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                var area = (AreaId)i;
                if (!space.Has(area))
                {
                    continue;
                }

                KeyData data = Pick(keys, space.Data(area).id);
                _keys[i] = data;
                _count[i] = BuiltCount(space.Data(area), data);
                int before = area == AreaId.Plaza1 || area == AreaId.Plaza2 || area == AreaId.Plaza3 ? _count[i - 1] : 0;
                _first[i] = (GroupOf(area) << GroupBits) + before;
                if (before + _count[i] > GroupSize)
                {
                    throw new ArgumentException("more than " + GroupSize + " keys in the group of " + area, nameof(keys));
                }

                _looks[i] = new KeyLook[_count[i]];
                for (int k = 0; k < _count[i]; k++)
                {
                    _looks[i][k] = KeyLook.Of(space.Data(area), data, k, space.IsShut(area));
                }

                _rows[i] = RowTable.Of(data, _count[i]);
            }

            if (space.Has(AreaId.Hall))
            {
                ReadCircles(space.Data(AreaId.Hall), _keys[(int)AreaId.Hall]);
            }
        }

        /// <summary>Where the areas lie.</summary>
        public AreaSpace Space { get; }

        /// <summary>Group of an area.</summary>
        /// <param name="area">The area.</param>
        /// <returns>0 hall, 1 to 3 the zones with their plazas.</returns>
        public static int GroupOf(AreaId area)
        {
            return ((int)area + 1) / 2;
        }

        /// <summary>Group of a key.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>0 to 3.</returns>
        public static int GroupOf(int key)
        {
            return key >> GroupBits;
        }

        /// <summary>Place of a key in the state texture of its group.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>0 to 1023.</returns>
        public static int SlotOf(int key)
        {
            return key & (GroupSize - 1);
        }

        /// <summary>Number of built keys in an area.</summary>
        /// <param name="area">The area.</param>
        /// <returns>0 when it is not built.</returns>
        public int CountOf(AreaId area)
        {
            return _count[(int)area];
        }

        /// <summary>Key file of an area.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The data, or null.</returns>
        public KeyData KeysOf(AreaId area)
        {
            return _keys[(int)area];
        }

        /// <summary>Number of a key.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <returns>The key number.</returns>
        public int KeyOf(AreaId area, int index)
        {
            return _first[(int)area] + index;
        }

        /// <summary>Takes a key number apart.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="area">Its area.</param>
        /// <param name="index">Its entry in the key file.</param>
        /// <returns>False when no such key is built.</returns>
        public bool TryResolve(int key, out AreaId area, out int index)
        {
            area = AreaId.Hall;
            index = -1;
            if (key < 0 || key >= KeySpace)
            {
                return false;
            }

            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                if (_count[i] > 0 && key >= _first[i] && key < _first[i] + _count[i])
                {
                    area = (AreaId)i;
                    index = key - _first[i];
                    return true;
                }
            }

            return false;
        }

        /// <summary>Look of a key at rest.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <returns>The look.</returns>
        public KeyLook LookOf(AreaId area, int index)
        {
            return _looks[(int)area][index];
        }

        /// <summary>Finds the key under a point, else the nearest one. The Bank key only when the point is on it.</summary>
        /// <param name="area">Area of the point.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>Key number, or -1 when the area is not built.</returns>
        public int Find(AreaId area, float x, float z)
        {
            int i = (int)area;
            if (_count[i] == 0)
            {
                return -1;
            }

            KeyData keys = _keys[i];
            Space.ToRoad(area, x, z, out float m, out float u);
            int last = _count[i] - 1;
            if (keys.kind[last] == KeyKind.Bank && Square(m - keys.m[last]) + Square(u - keys.u[last]) <= Square(keys.halfM[last]))
            {
                return _first[i] + last;
            }

            int best = -1;
            float bestDistance = float.MaxValue;
            RowTable rows = _rows[i];
            int row = rows.Nearest(m);
            for (int r = Math.Max(0, row - 1); r <= Math.Min(rows.Count - 1, row + 1); r++)
            {
                for (int k = rows.Start(r); k < rows.Start(r + 1); k++)
                {
                    float distance = Square(Outside(m - keys.m[k], keys.halfM[k])) + Square(Outside(u - keys.u[k], keys.halfU[k]));
                    if (distance < bestDistance)
                    {
                        bestDistance = distance;
                        best = k;
                    }
                }
            }

            if (area == AreaId.Hall)
            {
                FindOnCircles(keys, m, u, ref best, ref bestDistance);
            }

            return best < 0 ? -1 : _first[i] + best;
        }

        /// <summary>Adds the keys that lie wholly inside a mark and may turn coral.</summary>
        /// <param name="mark">Ring (radius above 0) or band.</param>
        /// <param name="into">List that receives the key numbers.</param>
        public void Collect(in MarkArea mark, List<int> into)
        {
            int i = (int)mark.Area;
            KeyData keys = _keys[i];
            float reach = Math.Max(mark.Radius, mark.HalfM);
            for (int k = _count[i] == 0 ? 0 : _rows[i].FirstFrom(mark.M - reach); k < _count[i]; k++)
            {
                if (keys.bend[k] <= 0f && keys.kind[k] != KeyKind.Bank && keys.m[k] - keys.halfM[k] > mark.M + reach)
                {
                    break;
                }

                float farM = Math.Abs(keys.m[k] - mark.M) + keys.halfM[k] - InsideTolerance;
                float farU = Math.Abs(keys.u[k] - mark.U) + keys.halfU[k] - InsideTolerance;
                bool inside = mark.Radius > 0f
                    ? Square(farM) + Square(farU) <= Square(mark.Radius)
                    : farM <= mark.HalfM && farU <= mark.HalfU;
                if (inside && _looks[i][k].MayThreaten)
                {
                    into.Add(_first[i] + k);
                }
            }
        }

        /// <summary>Adds the keys whose middle lies within a distance, with that distance.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <param name="radius">Reach in metres.</param>
        /// <param name="keysInto">Receives the key numbers.</param>
        /// <param name="distancesInto">Receives the distances in metres.</param>
        public void Within(AreaId area, float x, float z, float radius, List<int> keysInto, List<float> distancesInto)
        {
            int i = (int)area;
            if (_count[i] == 0)
            {
                return;
            }

            KeyData keys = _keys[i];
            Space.ToRoad(area, x, z, out float m, out float u);
            for (int k = 0; k < _count[i]; k++)
            {
                float square = Square(keys.m[k] - m) + Square(keys.u[k] - u);
                if (square <= Square(radius) && keys.kind[k] != KeyKind.Bank)
                {
                    keysInto.Add(_first[i] + k);
                    distancesInto.Add((float)Math.Sqrt(square));
                }
            }
        }

        private static float Square(float value)
        {
            return value * value;
        }

        private static float Outside(float offset, float half)
        {
            return Math.Max(0f, Math.Abs(offset) - half);
        }

        private static KeyData Pick(IReadOnlyList<KeyData> keys, string id)
        {
            for (int i = 0; i < keys.Count; i++)
            {
                if (keys[i] != null && keys[i].area == id)
                {
                    return keys[i];
                }
            }

            throw new ArgumentException("no key file for area " + id, nameof(keys));
        }

        // A closed zone is built up to the last row whose middle lies before the fence. Rows are stored with rising m.
        private static int BuiltCount(AreaData area, KeyData keys)
        {
            if (area.closedAt <= 0f)
            {
                return keys.count;
            }

            int count = 0;
            while (count < keys.count && keys.m[count] <= area.closedAt + InsideTolerance)
            {
                count++;
            }

            return count;
        }

        private void ReadCircles(AreaData hall, KeyData keys)
        {
            _centreM = hall.deck.centre[1];
            _centreU = -hall.deck.centre[0];
            _loop = Circle.Of(keys, KeyKind.Loop);
            _rim = Circle.Of(keys, KeyKind.Rim);
            _alcoves = Math.Max(_loop.First + _loop.Count, _rim.First + _rim.Count);
        }

        private void FindOnCircles(KeyData keys, float m, float u, ref int best, ref float bestDistance)
        {
            float dm = m - _centreM;
            float du = u - _centreU;
            double clockwise = Math.Atan2(-du, dm);
            float radius = (float)Math.Sqrt(Square(dm) + Square(du));
            TryBent(keys, _loop.At(clockwise), radius, clockwise, ref best, ref bestDistance);
            TryBent(keys, _rim.At(clockwise), radius, clockwise, ref best, ref bestDistance);
            for (int k = _alcoves; k < _count[(int)AreaId.Hall]; k++)
            {
                TryBent(keys, k, radius, clockwise, ref best, ref bestDistance);
            }
        }

        private void TryBent(KeyData keys, int k, float radius, double clockwise, ref int best, ref float bestDistance)
        {
            if (k < 0)
            {
                return;
            }

            double turn = clockwise - Math.Atan2(-(keys.u[k] - _centreU), keys.m[k] - _centreM);
            turn -= Math.Round(turn / FullTurn) * FullTurn;
            float distance = Square(Outside(radius - keys.bend[k], keys.halfM[k])) + Square(Outside((float)(turn * keys.bend[k]), keys.halfU[k]));
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = k;
            }
        }

        // One closed circle of keys: number 0 lies at +m, the others follow clockwise.
        private struct Circle
        {
            public int First;
            public int Count;

            public static Circle Of(KeyData keys, int kind)
            {
                var circle = new Circle { First = Math.Max(0, Array.IndexOf(keys.kind, kind)) };
                while (circle.First + circle.Count < keys.count && keys.kind[circle.First + circle.Count] == kind)
                {
                    circle.Count++;
                }

                return circle;
            }

            public readonly int At(double clockwise)
            {
                if (Count == 0)
                {
                    return -1;
                }

                int step = (int)Math.Round(clockwise / FullTurn * Count);
                return First + (((step % Count) + Count) % Count);
            }
        }

        // Rows of a straight field, read from the order of the file.
        private sealed class RowTable
        {
            private readonly List<int> _starts = new List<int>();
            private readonly List<float> _middles = new List<float>();
            private float _pitch = 1f;

            public int Count => _middles.Count;

            public static RowTable Of(KeyData keys, int count)
            {
                var table = new RowTable();
                int end = 0;
                while (end < count && keys.bend[end] <= 0f && keys.kind[end] != KeyKind.Bank)
                {
                    if (table.Count == 0 || keys.m[end] - table._middles[table.Count - 1] > NewRow)
                    {
                        table._starts.Add(end);
                        table._middles.Add(keys.m[end]);
                    }

                    end++;
                }

                table._starts.Add(end);
                if (table.Count > 1)
                {
                    table._pitch = (table._middles[table.Count - 1] - table._middles[0]) / (table.Count - 1);
                }

                return table;
            }

            public int Start(int row)
            {
                return _starts[row];
            }

            // Rows are nearly even, so the guess is right or a step or two off.
            public int Nearest(float m)
            {
                if (Count == 0)
                {
                    return 0;
                }

                int row = Math.Min(Count - 1, Math.Max(0, (int)Math.Round((m - _middles[0]) / _pitch)));
                while (row > 0 && Math.Abs(_middles[row - 1] - m) <= Math.Abs(_middles[row] - m))
                {
                    row--;
                }

                while (row < Count - 1 && Math.Abs(_middles[row + 1] - m) < Math.Abs(_middles[row] - m))
                {
                    row++;
                }

                return row;
            }

            // First key of the row before the one nearest to m: nothing behind it can reach m.
            public int FirstFrom(float m)
            {
                return Count == 0 ? 0 : _starts[Math.Max(0, Nearest(m) - 1)];
            }
        }
    }
}
