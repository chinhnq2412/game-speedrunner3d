using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// A rectangle of ground in a zone of parts: rows that follow one another without a shift, as long as width, lanes and colours stay the
    /// same. On a bend every row is one, and so are the rows beside a hole. Area coordinates.
    /// </summary>
    internal readonly struct PartSlab
    {
        /// <summary>Its first row; the others are like it.</summary>
        public readonly PartRow Row;

        /// <summary>Last m.</summary>
        public readonly float Far;

        /// <summary>It hangs in the air.</summary>
        public readonly bool Hangs;

        /// <summary>It falls away. There is no deck: each key carries its own piece, see <see cref="KeyTray"/>.</summary>
        public readonly bool Fades;

        private PartSlab(in PartRow row, float far, bool hangs, bool fades)
        {
            Row = row;
            Far = far;
            Hangs = hangs;
            Fades = fades;
        }

        /// <summary>First m.</summary>
        public float Near => Row.Near;

        /// <summary>Highest u.</summary>
        public float Left => Row.Left;

        /// <summary>Lowest u.</summary>
        public float Right => Row.Right;

        /// <summary>Number of strips with a swept seam between them.</summary>
        public int Lanes => LanesOf(Row);

        /// <summary>Puts the rows of a zone together.</summary>
        /// <param name="zone">File of a zone of parts.</param>
        /// <param name="cuts">Places on row borders at which a slab ends in any case, or null.</param>
        /// <returns>The slabs in the order of the road.</returns>
        public static List<PartSlab> Of(AreaData zone, List<float> cuts = null)
        {
            var slabs = new List<PartSlab>();
            foreach (PartRow row in AreaParts.RowsOf(zone))
            {
                bool hangs = Footing.Hangs(zone, row.Near);
                bool fades = AreaParts.Fades(zone, row.Near);
                int last = slabs.Count - 1;
                if (last >= 0 && slabs[last].Fades == fades && slabs[last].Continues(zone, row, hangs) && (cuts == null || !cuts.Contains(row.Near)))
                {
                    slabs[last] = new PartSlab(slabs[last].Row, row.Far, hangs, fades);
                }
                else
                {
                    slabs.Add(new PartSlab(row, row.Far, hangs, fades));
                }
            }

            return slabs;
        }

        private static int LanesOf(in PartRow row)
        {
            return row.InLanes ? row.Part.lanes : 1;
        }

        private bool Continues(AreaData zone, in PartRow row, bool hangs)
        {
            return row.Left == Left && row.Right == Right && LanesOf(row) == Lanes && row.IsBlank == Row.IsBlank && hangs == Hangs
                && AreaParts.PaletteOf(zone, row.Part) == AreaParts.PaletteOf(zone, Row.Part);
        }
    }
}
