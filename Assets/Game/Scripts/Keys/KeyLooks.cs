using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>Kinds of cap, the numbers of KeyData.kind.</summary>
    public static class KeyKind
    {
        /// <summary>2 x 2 m, 3 x 2 m, the 2.5 to 3 m deep end rows, and the 5 m shelter bar.</summary>
        public const int Step = 0, Wide = 1, Tall = 2, Bar = 3;

        /// <summary>The 8 m bar under a Go gate, the round Bank key, and the bent keys of the hall.</summary>
        public const int GoBar = 4, Bank = 5, Loop = 6, Rim = 7;
    }

    /// <summary>Colour of a legend. The number goes to the shader.</summary>
    public enum GlyphInk : byte
    {
        /// <summary>A letter: cream, mixed into the top, fades with speed and distance.</summary>
        Cream,

        /// <summary>A white picture.</summary>
        White,

        /// <summary>An aqua picture with a cream outline.</summary>
        Aqua,

        /// <summary>An ink picture on an amber top.</summary>
        Ink,

        /// <summary>An amber picture with a cream outline.</summary>
        Amber
    }

    /// <summary>How a cap is painted apart from its zone's colours.</summary>
    public enum CapPaint : byte
    {
        /// <summary>Zone colours.</summary>
        Zone,

        /// <summary>Amber top and cream shoulder: the take-off row of island 1.</summary>
        TakeOff,

        /// <summary>Cream shoulder on the side of the gap.</summary>
        Lip,

        /// <summary>Aqua edge around the top.</summary>
        GoBar,

        /// <summary>Amber top, ink band, cream shoulder.</summary>
        Bank
    }

    /// <summary>The look of a key at rest: the table "Which picture, in which colour" of DevTools/formats.md section 2.</summary>
    public readonly struct KeyLook
    {
        /// <summary>First cell behind the letters.</summary>
        public const int FirstPicture = 26;

        /// <summary>Cell of the threat picture, which the code names.</summary>
        public const int Zigzag = 35;

        /// <summary>Cell of the atlas, -1 none.</summary>
        public readonly int Glyph;

        /// <summary>Colour of the legend.</summary>
        public readonly GlyphInk Ink;

        /// <summary>Paint of the cap.</summary>
        public readonly CapPaint Paint;

        /// <summary>True for a key with a picture. A step never changes its top, only its shoulder.</summary>
        public readonly bool Signal;

        /// <summary>False for bars, the Bank key and the amber take-off row: they never turn coral.</summary>
        public readonly bool MayThreaten;

        private const int Chevron = 26;
        private const int DoubleChevron = 27;
        private const int Hook = 31;
        private const int BankMark = 32;
        private const int GoMark = 33;
        private const int Roof = 34;
        private const float RowTolerance = 0.1f;

        private KeyLook(int glyph, GlyphInk ink, CapPaint paint, bool mayThreaten)
        {
            Glyph = glyph;
            Ink = ink;
            Paint = paint;
            Signal = glyph >= FirstPicture;
            MayThreaten = mayThreaten;
        }

        /// <summary>Looks a key up.</summary>
        /// <param name="area">File of the area.</param>
        /// <param name="keys">Key file of the area.</param>
        /// <param name="index">Entry in the key file.</param>
        /// <param name="gateShut">True on a plaza whose Go gate is shut: no key shows the way into it.</param>
        /// <returns>The look at rest.</returns>
        public static KeyLook Of(AreaData area, KeyData keys, int index, bool gateShut = false)
        {
            int glyph = keys.glyph[index];
            int kind = keys.kind[index];
            if (gateShut && (glyph == Chevron || kind == KeyKind.GoBar))
            {
                return new KeyLook(-1, GlyphInk.Cream, CapPaint.Zone, kind != KeyKind.GoBar);
            }

            GlyphInk ink = InkOf(area, glyph);
            CapPaint paint = kind == KeyKind.Bank ? CapPaint.Bank
                : kind == KeyKind.GoBar ? CapPaint.GoBar
                : glyph == DoubleChevron ? CapPaint.TakeOff
                : kind == KeyKind.Tall && IsLip(area, keys.m[index]) ? CapPaint.Lip
                : CapPaint.Zone;
            bool mayThreaten = kind != KeyKind.Bar && paint != CapPaint.Bank && paint != CapPaint.GoBar && paint != CapPaint.TakeOff;
            return new KeyLook(glyph, ink, paint, mayThreaten);
        }

        /// <summary>
        /// Look of a key on a belt: aqua double chevrons on every second row of the belt that helps, single white ones on every third row of the others, and
        /// its letter on the rows between. For a white one the shader shows an arrow that points back: the way of the belt.
        /// </summary>
        /// <param name="rest">Look of the key without a sign.</param>
        /// <param name="row">Row of the key that travels, from 0.</param>
        /// <param name="helps">The belt carries a runner on.</param>
        /// <returns>The look.</returns>
        public static KeyLook OnBelt(in KeyLook rest, int row, bool helps)
        {
            bool sign = helps ? row % 2 == 1 : row % 3 == 1 && row < 22;
            return sign ? new KeyLook(helps ? DoubleChevron : Chevron, helps ? GlyphInk.Aqua : GlyphInk.White, CapPaint.Zone, true) : rest;
        }

        private static GlyphInk InkOf(AreaData area, int glyph)
        {
            switch (glyph)
            {
                case Chevron:
                    return area.id == "hall" ? GlyphInk.White : GlyphInk.Aqua;
                case Hook:
                case GoMark:
                case Roof:
                    return GlyphInk.Aqua;
                case DoubleChevron:
                case BankMark:
                    return GlyphInk.Ink;
                default:
                    return glyph >= FirstPicture ? GlyphInk.White : GlyphInk.Cream;
            }
        }

        // The take-off row of an island is its last row. Only islands 2 to 5 show the cream lip.
        private static bool IsLip(AreaData area, float m)
        {
            if (area.islands == null)
            {
                return false;
            }

            foreach (IslandData island in area.islands)
            {
                if (m > island.m[0] && m < island.m[1])
                {
                    return string.Equals(island.takeoff, "lip", StringComparison.Ordinal) && m > island.m[1] - island.tall[1] - RowTolerance;
                }
            }

            return false;
        }
    }

    /// <summary>Sides of a straight cap that have no seam of snow beside them: the edge of a deck, or a swept lane seam.</summary>
    [Flags]
    public enum KeySides : byte
    {
        /// <summary>Snow on all sides.</summary>
        None = 0,

        /// <summary>Higher u, lower u.</summary>
        Left = 1,

        /// <summary>Lower u.</summary>
        Right = 2,

        /// <summary>Lower m.</summary>
        Near = 4,

        /// <summary>Higher m.</summary>
        Far = 8
    }

    /// <summary>Finds the bare sides of a cap by comparing its edges with the outline of its deck and with the lane lines.</summary>
    public static class KeyEdges
    {
        private const float OnEdge = 0.06f;
        private const float LaneSeamLeast = 0.15f;
        private const float LaneSeamMost = 0.25f;

        /// <summary>Bare sides of one key. A cap that reaches the outline of its deck grew there (DevTools/formats.md section 2).</summary>
        /// <param name="area">File of the area.</param>
        /// <param name="keys">Key file of the area.</param>
        /// <param name="index">Entry in the key file.</param>
        /// <returns>The sides; none for bent and round keys and for the whole hall.</returns>
        public static KeySides Of(AreaData area, KeyData keys, int index)
        {
            if (area.id == "hall" || keys.bend[index] > 0f || keys.kind[index] == KeyKind.Bank)
            {
                return KeySides.None;
            }

            float left = keys.u[index] + keys.halfU[index];
            float right = keys.u[index] - keys.halfU[index];
            float near = keys.m[index] - keys.halfM[index];
            float far = keys.m[index] + keys.halfM[index];
            Outline(area, keys.m[index], out float deckLeft, out float deckRight, out float deckNear, out float deckFar);
            KeySides sides = KeySides.None;
            sides |= deckLeft - left < OnEdge ? KeySides.Left : KeySides.None;
            sides |= right - deckRight < OnEdge ? KeySides.Right : KeySides.None;
            sides |= near - deckNear < OnEdge ? KeySides.Near : KeySides.None;
            sides |= deckFar - far < OnEdge ? KeySides.Far : KeySides.None;
            if (area.lanes != null && area.lanes.count > 0)
            {
                sides |= AtLaneLines(area.lanes.firstU + (area.lanes.width / 2f), area.lanes.width, area.lanes.count, left, right);
            }
            else if (AreaParts.Has(area))
            {
                PartRow row = AreaParts.RowAt(area, keys.m[index]);
                sides |= row.InLanes ? AtLaneLines(row.Left, row.Part.width / row.Part.lanes, row.Part.lanes, left, right) : KeySides.None;
            }

            return sides;
        }

        /// <summary>
        /// The rectangle of the deck around a place. In a zone of parts it is the row: its left and right side are the edge of the deck or of a
        /// hole, and a cap reaches the near or the far side only where the deck ends there.
        /// </summary>
        /// <param name="area">File of a straight area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <param name="left">Highest u.</param>
        /// <param name="right">Lowest u.</param>
        /// <param name="near">Lowest m.</param>
        /// <param name="far">Highest m.</param>
        public static void Outline(AreaData area, float m, out float left, out float right, out float near, out float far)
        {
            left = area.width / 2f;
            right = -left;
            near = 0f;
            far = area.length;
            if (AreaParts.Has(area))
            {
                PartRow row = AreaParts.RowAt(area, m);
                left = row.Left;
                right = row.Right;
                near = row.Near;
                far = row.Far;
                return;
            }

            if (area.islands == null)
            {
                return;
            }

            foreach (IslandData island in area.islands)
            {
                if (m >= island.m[0] && m <= island.m[1])
                {
                    left = island.u + (island.width / 2f);
                    right = island.u - (island.width / 2f);
                    near = island.m[0];
                    far = island.m[1];
                    return;
                }
            }
        }

        // Lane 1 begins at u "first" on the left.
        private static KeySides AtLaneLines(float first, float width, int count, float left, float right)
        {
            return (AtLaneLine(first, width, count, left, -1f) ? KeySides.Left : KeySides.None)
                | (AtLaneLine(first, width, count, right, 1f) ? KeySides.Right : KeySides.None);
        }

        // A lane line lies halfway between two lanes. The cap ends 0.20 m before it, a seam inside a lane is only 0.12 m to its middle.
        private static bool AtLaneLine(float first, float width, int count, float edge, float towardsCap)
        {
            for (int i = 1; i < count; i++)
            {
                float line = first - (i * width);
                float gap = (edge - line) * towardsCap;
                if (gap > LaneSeamLeast && gap < LaneSeamMost)
                {
                    return true;
                }
            }

            return false;
        }
    }
}
