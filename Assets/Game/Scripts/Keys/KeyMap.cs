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
        /// <summary>Number of key groups. A group shares one material and one state texture: the hall, or a zone with what lies behind it.</summary>
        public const int GroupCount = Road.ZoneCount + 1;

        /// <summary>
        /// Keys one group may hold: 64 x 64 texels, two for each key. Zone 9 has 1,677 keys and the Crown about 90 more. The number of a key
        /// inside its group travels as a half float in the mesh, which is exact for whole numbers up to 2,048; SR/KeyCap takes five bits of it
        /// for the column and all others for the line, so it reads 64 lines as well as 32.
        /// </summary>
        public const int GroupSize = 1 << GroupBits;

        /// <summary>Highest key number plus one.</summary>
        public const int KeySpace = GroupCount * GroupSize;

        private const int GroupBits = 11;

        // Beside a hole and on a row without keys a foot may be metres away from the nearest key. Then it stands on none.
        private const float OffKeys = 0.5f;
        private const float NewRow = 0.5f;
        private const float InsideTolerance = 0.01f;
        private const double FullTurn = Math.PI * 2.0;

        private readonly KeyData[] _keys = new KeyData[AreaSpace.AreaCount];
        private readonly int[] _first = new int[AreaSpace.AreaCount];
        private readonly int[] _count = new int[AreaSpace.AreaCount];
        private readonly RowTable[] _rows = new RowTable[AreaSpace.AreaCount];
        private readonly KeyLook[][] _looks = new KeyLook[AreaSpace.AreaCount][];
        private readonly KeyBelts[] _belts = new KeyBelts[AreaSpace.AreaCount];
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
                int before = area == AreaId.Hall || Road.IsZone(area) ? 0 : _count[i - 1];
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
                _belts[i] = KeyBelts.Of(space.Data(area), data);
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
        /// <returns>0 hall, 1 to 9 the zones with what lies behind them.</returns>
        public static int GroupOf(AreaId area)
        {
            return Road.NumberOf(area);
        }

        /// <summary>Group of a key.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>0 to 9.</returns>
        public static int GroupOf(int key)
        {
            return key >> GroupBits;
        }

        /// <summary>Place of a key in the state texture of its group.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>0 to 2047.</returns>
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

        /// <summary>Gives the keys of an area that travel on belts. Whoever moves the belts tells them; all queries here follow.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The belts, or null where no key travels.</returns>
        public KeyBelts BeltsOf(AreaId area)
        {
            return _belts[(int)area];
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

            // A group is one zone and the area behind it; the hall is alone.
            int behind = (int)Road.Behind(GroupOf(key));
            int i = behind > 0 && key < _first[behind - 1] + _count[behind - 1] ? behind - 1 : behind;
            if (_count[i] == 0 || key < _first[i] || key >= _first[i] + _count[i])
            {
                return false;
            }

            area = (AreaId)i;
            index = key - _first[i];
            return true;
        }

        /// <summary>Look of a key at rest.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <returns>The look.</returns>
        public KeyLook LookOf(AreaId area, int index)
        {
            return _looks[(int)area][index];
        }

        /// <summary>
        /// Finds the key under a point, else the nearest one. The Bank key only when the point is on it. In a zone of parts nothing is found
        /// over a hole and on a row without keys, where the nearest key is more than half a metre away.
        /// </summary>
        /// <param name="area">Area of the point.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>Key number, or -1 when there is none.</returns>
        public int Find(AreaId area, float x, float z)
        {
            int i = (int)area;
            if (_count[i] == 0)
            {
                return -1;
            }

            KeyData keys = _keys[i];
            Space.ToRoad(area, x, z, out float m, out float u);
            KeyBelts belts = _belts[i];
            m = belts?.Still(m, u) ?? m;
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

            bool offKeys = bestDistance > Square(OffKeys) && AreaParts.Has(Space.Data(area));
            return best < 0 || offKeys ? -1 : _first[i] + (belts?.KeyIn(best) ?? best);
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
                float rest = 0f;
                int place = _belts[i]?.PlaceOf(k, out rest) ?? k;
                float square = Square(keys.m[place] + rest - m) + Square(keys.u[place] - u);
                if (square <= Square(radius) && keys.kind[k] != KeyKind.Bank)
                {
                    keysInto.Add(_first[i] + k);
                    distancesInto.Add((float)Math.Sqrt(square));
                }
            }
        }

        /// <summary>Metres from a point to the edge of a key.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="index">Entry in its key file.</param>
        /// <param name="m">Metres along the road.</param>
        /// <param name="u">Metres across, plus on the left.</param>
        /// <returns>0 on the key.</returns>
        public float Away(AreaId area, int index, float m, float u)
        {
            KeyData keys = _keys[(int)area];
            if (_belts[(int)area] != null)
            {
                index = _belts[(int)area].PlaceOf(index, out float rest);
                m -= rest;
            }

            if (keys.kind[index] == KeyKind.Bank)
            {
                return Math.Max(0f, (float)Math.Sqrt(Square(m - keys.m[index]) + Square(u - keys.u[index])) - keys.halfM[index]);
            }

            if (keys.bend[index] <= 0f)
            {
                return (float)Math.Sqrt(Square(Outside(m - keys.m[index], keys.halfM[index])) + Square(Outside(u - keys.u[index], keys.halfU[index])));
            }

            float dm = m - _centreM;
            float du = u - _centreU;
            return (float)Math.Sqrt(AwayBent(keys, index, (float)Math.Sqrt(Square(dm) + Square(du)), Math.Atan2(-du, dm)));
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

            float distance = AwayBent(keys, k, radius, clockwise);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                best = k;
            }
        }

        // Square of the metres between a point and a key of a circle.
        private float AwayBent(KeyData keys, int k, float radius, double clockwise)
        {
            double turn = clockwise - Math.Atan2(-(keys.u[k] - _centreU), keys.m[k] - _centreM);
            turn -= Math.Round(turn / FullTurn) * FullTurn;
            return Square(Outside(radius - keys.bend[k], keys.halfM[k])) + Square(Outside((float)(turn * keys.bend[k]), keys.halfU[k]));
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
