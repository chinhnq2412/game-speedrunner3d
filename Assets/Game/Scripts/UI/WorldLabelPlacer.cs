using System;

namespace SpeedRunner.UI
{
    /// <summary>A world point in the picture, in canvas pixels from the top left.</summary>
    public readonly struct ScreenPoint
    {
        /// <summary>False behind the camera; then the other values mean nothing.</summary>
        public readonly bool Visible;

        /// <summary>Pixels from the left and from the top, and pixels of one metre there.</summary>
        public readonly float X, Y, Scale;

        /// <summary>Creates a point in front of the camera.</summary>
        /// <param name="x">Pixels from the left.</param>
        /// <param name="y">Pixels from the top.</param>
        /// <param name="scale">Pixels of one metre.</param>
        public ScreenPoint(float x, float y, float scale)
        {
            Visible = true;
            X = x;
            Y = y;
            Scale = scale;
        }
    }

    /// <summary>Where the pointer of the BANK label sits.</summary>
    public enum LabelPointer
    {
        None,
        Down,
        Left,
        Right
    }

    /// <summary>
    /// Finds the places of BANK, GO FOR and the gate sign on a plaza, and of the gate sign and START GATE in the hall
    /// (UI_DESIGN.md 6.2 and 6.4). A label shows only where its whole box is free; the split plate keeps the words.
    /// </summary>
    public sealed class WorldLabelPlacer
    {
        /// <summary>From this size of a metre on the sign hangs at the gate of a plaza.</summary>
        public const float SignFrom = 48f;

        /// <summary>
        /// Height of the lower edge of a gate's header above the road, in metres: the header is 1.6 m high around 5.85 m, as in
        /// gate() of the art scripts. The signs hang under it, so the name on the header stays readable.
        /// </summary>
        public const float HeaderEdge = 5.05f;

        private const int MaxBlocks = 40;
        private const float Margin = 8f;
        private const float TopBand = 176f;
        private const float UnderHeader = 14f;
        private const float UnderHallHeader = 23f;
        private const float HallGap = 26f;
        private const float OverHeads = 2.1f;
        private const float OverHeadsMore = 44f;
        private const float BeforeFeet = 14f;
        private const float OnLine = 9f;
        private const float GoSlide = 2.4f;
        private const int GoPlaces = 4;
        private const float MedalTop = 4.7f;
        private const float MedalOver = 3.75f;
        private const float MedalSide = 2.7f;
        private const float ColumnLow = 0.95f;
        private const float KeyRadius = 2.5f;
        private const float UnderKey = 1.15f;
        private const float Step = 12f;

        private readonly UiRect[] _blocks = new UiRect[MaxBlocks];
        private int _blockCount;
        private float _left;
        private float _right;
        private float _top;
        private float _bottom;
        private int _bankPlace;
        private int _goPlace;

        /// <summary>True when the label found a place.</summary>
        public bool HasBank { get; private set; }

        /// <summary>True when the label found a place.</summary>
        public bool HasGo { get; private set; }

        /// <summary>True when the sign found a place.</summary>
        public bool HasSign { get; private set; }

        /// <summary>Place of BANK.</summary>
        public UiRect Bank { get; private set; }

        /// <summary>Place of GO FOR, or of START GATE in the hall.</summary>
        public UiRect Go { get; private set; }

        /// <summary>Place of the gate sign.</summary>
        public UiRect Sign { get; private set; }

        /// <summary>Side of BANK that has the pointer.</summary>
        public LabelPointer Pointer { get; private set; }

        /// <summary>Pixels of the pointer from the left edge of BANK, for a pointer at the bottom.</summary>
        public float PointerX { get; private set; }

        /// <summary>Starts a frame.</summary>
        /// <param name="layout">The places of the HUD; its regions are blocked at once.</param>
        public void Begin(HudLayout layout)
        {
            _blockCount = layout.CopyBlocks(_blocks);
            _left = layout.Safe.X;
            _right = layout.Safe.Right;
            _top = layout.Safe.Y + TopBand + Margin + 1f;
            _bottom = layout.Safe.Bottom;
            HasBank = false;
            HasGo = false;
            HasSign = false;
            Pointer = LabelPointer.None;
        }

        /// <summary>Adds an area that no label may cover: Tavi, a danger, a co-player.</summary>
        /// <param name="area">The area.</param>
        public void Block(in UiRect area)
        {
            if (_blockCount < MaxBlocks)
            {
                _blocks[_blockCount++] = area;
            }
        }

        /// <summary>Places the labels of a plaza.</summary>
        /// <param name="bank">Middle of the Bank key on the ground.</param>
        /// <param name="go">Middle of the gate line on the ground.</param>
        /// <param name="header">The point HeaderEdge above it.</param>
        /// <param name="bankSize">Width of BANK; its height is labelHeight.</param>
        /// <param name="goSize">Width of GO FOR.</param>
        /// <param name="labelHeight">Height of both labels.</param>
        /// <param name="signWidth">Width of the sign.</param>
        /// <param name="signHeight">Height of the sign.</param>
        public void PlacePlaza(in ScreenPoint bank, in ScreenPoint go, in ScreenPoint header, float bankSize, float goSize,
            float labelHeight, float signWidth, float signHeight)
        {
            if (header.Visible && header.Scale >= SignFrom)
            {
                HasSign = TryUnder(header, UnderHeader, signWidth, signHeight, out UiRect sign);
                Sign = sign;
            }

            if (go.Visible && header.Visible)
            {
                PlaceGo(go, header, goSize, labelHeight);
            }

            if (bank.Visible)
            {
                PlaceBank(bank, bankSize, labelHeight);
            }
        }

        /// <summary>Places the sign and START GATE at Gate 1: under the beam, one above the other.</summary>
        /// <param name="header">The point HeaderEdge above the gate line.</param>
        /// <param name="goSize">Width of START GATE.</param>
        /// <param name="labelHeight">Height of START GATE.</param>
        /// <param name="signWidth">Width of the sign.</param>
        /// <param name="signHeight">Height of the sign.</param>
        public void PlaceHall(in ScreenPoint header, float goSize, float labelHeight, float signWidth, float signHeight)
        {
            if (!header.Visible)
            {
                return;
            }

            HasSign = TryUnder(header, UnderHallHeader, signWidth, signHeight, out UiRect sign);
            Sign = sign;
            HasGo = TryPut(header.X, sign.Bottom + HallGap + 0.5f * labelHeight, goSize, labelHeight, out UiRect go);
            Go = go;
        }

        /// <summary>Hangs a box under the header; a gate that leaves the picture at the top keeps it below the top band.</summary>
        private bool TryUnder(in ScreenPoint header, float gap, float width, float height, out UiRect box)
        {
            return TryPut(header.X, Math.Max(_top, header.Y + gap) + 0.5f * height, width, height, out box);
        }

        /// <summary>
        /// Tries the places of GO FOR: under the header while there is no sign; else over the heads of those who go through, right
        /// under the sign, on the gate line, or on the road before their feet; there it also slides to a side, but stays in front of
        /// the gate. The place it has now comes first.
        /// </summary>
        private void PlaceGo(in ScreenPoint go, in ScreenPoint header, float width, float height)
        {
            if (!HasSign)
            {
                HasGo = TryUnder(header, UnderHeader, width, height, out UiRect far);
                Go = far;
                return;
            }

            for (int i = 0; i < GoPlaces && !HasGo; i++)
            {
                int place = i == 0 ? _goPlace : i <= _goPlace ? i - 1 : i;
                float y = place == 0 ? go.Y - OverHeads * go.Scale - OverHeadsMore
                    : place == 1 ? Sign.Bottom + 2f * Margin + 1f + 0.5f * height
                    : place == 2 ? go.Y - OnLine
                    : go.Y + BeforeFeet + 0.5f * height;
                HasGo = TrySlide(go.X, y, width, height, GoSlide * go.Scale, out UiRect box);
                if (HasGo)
                {
                    Go = box;
                    _goPlace = place;
                }
            }
        }

        /// <summary>Tries a place and then others beside it, the nearest first.</summary>
        private bool TrySlide(float x, float y, float width, float height, float furthest, out UiRect box)
        {
            box = default;
            for (float shift = 0f; shift <= furthest; shift += Step)
            {
                if (TryPut(x - shift, y, width, height, out box) || TryPut(x + shift, y, width, height, out box))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Tries the places of BANK in their order; the place it has now comes first, so it does not flicker.</summary>
        private void PlaceBank(in ScreenPoint key, float width, float height)
        {
            for (int i = 0; i < 5 && !HasBank; i++)
            {
                int place = i == 0 ? _bankPlace : i <= _bankPlace ? i - 1 : i;
                HasBank = TryBank(place, key, width, height, out UiRect box);
                if (HasBank)
                {
                    Bank = box;
                    _bankPlace = place;
                }
            }

            if (!HasBank)
            {
                return;
            }

            float half = 0.5f * width;
            PointerX = half + Math.Max(46f - half, Math.Min(half - 46f, key.X - Bank.CentreX));
            Pointer = _bankPlace == 0 && Math.Abs(key.X - Bank.CentreX) > 1f ? LabelPointer.Down
                : _bankPlace == 3 ? LabelPointer.Left
                : _bankPlace == 4 ? LabelPointer.Right
                : LabelPointer.None;
        }

        /// <summary>0 over the Medal, 1 low on the column, 2 under the key, 3 and 4 beside the column.</summary>
        private bool TryBank(int place, in ScreenPoint key, float width, float height, out UiRect box)
        {
            float s = key.Scale;
            float side = KeyRadius * s + 18f + 0.5f * width;
            switch (place)
            {
                case 0:
                    if (TryPut(key.X, key.Y - MedalTop * s, width, height, out box))
                    {
                        return true;
                    }

                    float over = key.Y - MedalOver * s - 0.5f * height;
                    return TrySlide(key.X, over, width, height, 0.5f * width + 0.55f * s, out box);
                case 1:
                    box = default;
                    return 1.9f * s > height + 16f && TryPut(key.X, key.Y - ColumnLow * s - 10f, width, height, out box);
                case 2:
                    return TryPut(key.X, key.Y + UnderKey * s + 0.5f * height, width, height, out box);
                case 3:
                    return TryPut(key.X + side, key.Y - MedalSide * s, width, height, out box);
                default:
                    return TryPut(key.X - side, key.Y - MedalSide * s, width, height, out box);
            }
        }

        private bool TryPut(float x, float y, float width, float height, out UiRect box)
        {
            box = UiRect.Around(x, y, width, height);
            UiRect wide = box.Grow(Margin);
            if (wide.X < _left || wide.Right > _right || wide.Y < 0f || wide.Bottom > _bottom)
            {
                return false;
            }

            for (int i = 0; i < _blockCount; i++)
            {
                if (wide.Overlaps(_blocks[i]))
                {
                    return false;
                }
            }

            Block(wide);
            return true;
        }
    }
}
