using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// One row of a zone that is made of parts, as it lies on the ground: 2 m deep, shifted by the centre line at its own middle and never
    /// turned. Where a key is missing the row is narrower, because there is no ground either.
    /// </summary>
    public readonly struct PartRow
    {
        /// <summary>The part it belongs to.</summary>
        public readonly PartData Part;

        /// <summary>Its letter in <see cref="PartData.rows"/>.</summary>
        public readonly char Letter;

        /// <summary>First m of the row, and u of the middle of the road there.</summary>
        public readonly float Near, Centre;

        /// <summary>Highest and lowest u of its ground.</summary>
        public readonly float Left, Right;

        private const float Hole = 2f;

        internal PartRow(PartData part, char letter, float near, float centre)
        {
            Part = part;
            Letter = letter;
            Near = near;
            Centre = centre;
            Left = centre + (part.width / 2f) - (letter == 'p' ? Hole : 0f);
            Right = centre - (part.width / 2f) + (letter == 'q' ? Hole : 0f);
        }

        /// <summary>Last m of the row.</summary>
        public float Far => Near + AreaParts.RowDepth;

        /// <summary>Tells whether the row has the two keys of every lane, with a swept seam between the lanes.</summary>
        public bool InLanes => Letter == 'L';

        /// <summary>Tells whether the row is solid ground without keys.</summary>
        public bool IsBlank => Letter == '-';
    }

    /// <summary>Reads the parts of zones 4 to 9: which row lies at a place, how wide its ground is and which colours its keys have.</summary>
    public static class AreaParts
    {
        /// <summary>Depth of a row in metres.</summary>
        public const float RowDepth = 2f;

        /// <summary>Tells whether an area is made of parts.</summary>
        /// <param name="area">The file, or null.</param>
        /// <returns>True for zones 4 to 9.</returns>
        public static bool Has(AreaData area)
        {
            return area != null && area.parts != null && area.parts.Length > 0;
        }

        /// <summary>Tells whether the road falls away at a place.</summary>
        /// <param name="area">The file, or null.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>True in a section that fades. A place on a border belongs to what lies behind it.</returns>
        public static bool Fades(AreaData area, float m)
        {
            if (area == null || area.fade == null || area.fade.sections == null)
            {
                return false;
            }

            foreach (FadeSectionData section in area.fade.sections)
            {
                if (m >= section.from && m < section.to)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The centre line of a winding road.</summary>
        /// <param name="area">File of the area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>u of the line, 0 without bends.</returns>
        public static float CentreU(AreaData area, float m)
        {
            return AreaSpace.HasPoints(area.bends) ? AreaSpace.ValueAt(area.bends, m) : 0f;
        }

        /// <summary>The row at a place.</summary>
        /// <param name="area">File of an area with parts.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>The row; the first or the last one outside the area. A place on a border belongs to the row behind it.</returns>
        public static PartRow RowAt(AreaData area, float m)
        {
            int at = 0;
            while (at < area.parts.Length - 1 && m >= area.parts[at + 1].m[0])
            {
                at++;
            }

            PartData part = area.parts[at];
            int row = Math.Min(part.rows.Length - 1, Math.Max(0, (int)Math.Floor((m - part.m[0]) / RowDepth)));
            return RowOf(area, part, row);
        }

        /// <summary>All rows in the order of the road.</summary>
        /// <param name="area">File of an area with parts.</param>
        /// <returns>A new list.</returns>
        public static List<PartRow> RowsOf(AreaData area)
        {
            var rows = new List<PartRow>();
            foreach (PartData part in area.parts)
            {
                for (int i = 0; i < part.rows.Length; i++)
                {
                    rows.Add(RowOf(area, part, i));
                }
            }

            return rows;
        }

        /// <summary>Colours of the keys and the snow at a place. A part may have its own, as the island of zone 7 has those of the hall.</summary>
        /// <param name="area">File of an area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>Name of a palette group.</returns>
        public static string PaletteAt(AreaData area, float m)
        {
            return Has(area) ? PaletteOf(area, RowAt(area, m).Part) : area.palette;
        }

        /// <summary>Colours of a part.</summary>
        /// <param name="area">File of the area.</param>
        /// <param name="part">One of its parts.</param>
        /// <returns>Name of a palette group.</returns>
        public static string PaletteOf(AreaData area, PartData part)
        {
            return string.IsNullOrEmpty(part.palette) ? area.palette : part.palette;
        }

        private static PartRow RowOf(AreaData area, PartData part, int row)
        {
            float near = part.m[0] + (row * RowDepth);
            return new PartRow(part, part.rows[row], near, CentreU(area, near + (RowDepth / 2f)));
        }
    }
}
