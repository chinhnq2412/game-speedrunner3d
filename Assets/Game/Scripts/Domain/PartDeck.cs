using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The ground of a zone that is made of parts, zones 4 to 9: rows of 2 m, each shifted sideways by the centre line at its own middle and
    /// never turned. Nothing in here allocates after it was made, and a row is found without a search.
    /// </summary>
    internal sealed class PartDeck
    {
        /// <summary>Depth of a row in metres.</summary>
        public const float RowDepth = 2f;

        /// <summary>No row has more keys: 25 m in keys of 2 m.</summary>
        public const int MostKeys = 13;

        // A key at the end of a row B, and the other key of a row P or Q.
        private const float WideKey = 3f;

        // A row p or q has no ground where its key of 2 m would lie.
        private const float HoleWidth = 2f;

        private readonly ProfileData _bends;
        private readonly PartData[] _part;
        private readonly char[] _letter;
        private readonly float[] _middle;
        private readonly float[] _low;
        private readonly float[] _high;

        /// <summary>Lays out the rows.</summary>
        /// <param name="zone">Data of a zone with parts.</param>
        /// <exception cref="ArgumentException">The parts leave a gap, or their letters do not fill them.</exception>
        public PartDeck(AreaData zone)
        {
            _bends = RoadLine.Exists(zone.bends) ? zone.bends : null;
            int count = 0;
            foreach (PartData part in zone.parts)
            {
                if (part.m[0] != count * RowDepth || part.m[1] - part.m[0] != part.rows.Length * RowDepth)
                {
                    throw new ArgumentException("the rows of " + zone.id + " do not fit the part at m " + part.m[0], nameof(zone));
                }

                count += part.rows.Length;
            }

            _part = new PartData[count];
            _letter = new char[count];
            _middle = new float[count];
            _low = new float[count];
            _high = new float[count];
            int row = 0;
            foreach (PartData part in zone.parts)
            {
                foreach (char letter in part.rows)
                {
                    _part[row] = part;
                    _letter[row] = letter;
                    _middle[row] = CentreU(row * RowDepth + RowDepth * 0.5f);
                    _low[row] = _middle[row] - part.width * 0.5f + (letter == 'q' ? HoleWidth : 0f);
                    _high[row] = _middle[row] + part.width * 0.5f - (letter == 'p' ? HoleWidth : 0f);
                    row++;
                }
            }
        }

        /// <summary>Tells whether an area is made of parts.</summary>
        /// <param name="area">Its data, or null.</param>
        /// <returns>True for zones 4 to 9.</returns>
        public static bool Fits(AreaData area)
        {
            return area != null && area.parts != null && area.parts.Length > 0;
        }

        /// <summary>Gives the smooth line that runners, cameras and guides follow.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>Its u, 0 on a road that does not wind.</returns>
        public float CentreU(float m)
        {
            return _bends != null ? RoadLine.At(_bends, m) : 0f;
        }

        /// <summary>Tells whether there is ground at a place.</summary>
        /// <param name="m">Along the zone, between its ends.</param>
        /// <param name="u">Across the zone.</param>
        /// <returns>False beside its row and in a hole.</returns>
        public bool Holds(float m, float u)
        {
            int row = RowAt(m);
            return u >= _low[row] && u <= _high[row];
        }

        /// <summary>Gives the key at a place, counted from the left end of its row. A seam belongs to the key on its right.</summary>
        /// <param name="m">Along the zone.</param>
        /// <param name="u">Across the zone; beside the deck it is the nearest key.</param>
        /// <returns>Its place in the row from 0.</returns>
        public int KeyAt(float m, float u)
        {
            int row = RowAt(m);
            float width = _part[row].width;
            float left = Math.Max(0f, Math.Min(width - 0.001f, _middle[row] + (0.5f * width) - u));
            switch (_letter[row])
            {
                case 'B':
                    return left < WideKey ? 0 : left >= width - WideKey ? 1 + (int)((width - (2f * WideKey)) / HoleWidth) : 1 + (int)((left - WideKey) / HoleWidth);
                case 'P':
                case 'p':
                    return left < HoleWidth ? 0 : 1;
                case 'Q':
                case 'q':
                    return left < WideKey ? 0 : 1;
                default:
                    return (int)(left / HoleWidth);
            }
        }

        /// <summary>Gives the width of the road at a place, holes included.</summary>
        /// <param name="m">Along the zone.</param>
        /// <param name="middle">u of the middle of its row.</param>
        /// <param name="half">Half of the width in metres.</param>
        public void Width(float m, out float middle, out float half)
        {
            int row = RowAt(m);
            middle = _middle[row];
            half = _part[row].width * 0.5f;
        }

        /// <summary>Tells whether nothing stands at the sides of a place.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>True where who leaves the deck sideways falls.</returns>
        public bool IsOpen(float m)
        {
            return _part[RowAt(m)].open;
        }

        // A place on a border belongs to the row behind it.
        private int RowAt(float m)
        {
            return Math.Max(0, Math.Min(_part.Length - 1, (int)(m / RowDepth)));
        }
    }
}
