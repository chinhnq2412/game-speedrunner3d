using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Finds the places of the name plates and AI chips (UI_DESIGN.md section 5): at most three labels, the nearest co-players
    /// first, and never on the HUD, Tavi, a danger, another label or another co-player.
    /// </summary>
    /// <remarks>
    /// The same rules as crewPlace of the design prototype. It remembers where a chip was, so that a chip does not jump between
    /// two free places. It allocates nothing after its creation.
    /// </remarks>
    public sealed class CrewLabelPlacer
    {
        /// <summary>Most labels at once.</summary>
        public const int MaxLabels = 3;

        /// <summary>Size of the name row and the AI strip together, without the frame.</summary>
        public const float PlateWidth = 360f, PlateHeight = 108f;

        /// <summary>Size of a chip without its frame.</summary>
        public const float ChipWidth = 108f, ChipHeight = 60f;

        /// <summary>Side of an emote bubble without its frame.</summary>
        public const float EmoteSize = 72f;

        /// <summary>Smallest height of a figure that gets a plate, and that gets a chip.</summary>
        public const float PlateFrom = 140f, ChipFrom = 80f;

        /// <summary>No plate starts above this line.</summary>
        public const float HighestPlate = 170f;

        /// <summary>Most a chip slides to a side while it hangs over the head.</summary>
        public const float ChipSlide = 54f;

        private const int CrewCount = 8;
        private const int MaxBlocks = 32;
        private const float Step = 12f;
        private const float ChipGap = 12f;
        private const float ChipRaise = 60f;
        private const float PlateGap = 24f;
        private const float Frame = 6f;
        private const float PlateFrame = 9f;
        private const float SideMargin = 12f;
        private const float SmallestFigure = 30f;
        private const int FramesBeforeReturn = 24;
        private const int SlidePlaces = 9;
        private const int PlaceCount = 2 * SlidePlaces + 2;

        private struct Memory
        {
            public bool Shown;
            public int Place;
            public int FreeFrames;
            public float OffsetX;
            public float OffsetY;
        }

        private readonly Memory[] _memory = new Memory[CrewCount];
        private readonly UiRect[] _blocks = new UiRect[MaxBlocks];
        private readonly CrewLabel[] _labels = new CrewLabel[MaxLabels];
        private CrewFigure[] _figures;
        private int _figureCount;
        private int _blockCount;
        private float _left;
        private float _right;
        private float _width;

        /// <summary>Number of labels of the last call.</summary>
        public int Count { get; private set; }

        /// <summary>The bubble of the last call: its emote, 0 when there is none, and its place without the frame.</summary>
        public int Emote { get; private set; }

        /// <summary>Place of the bubble.</summary>
        public UiRect EmoteBox { get; private set; }

        /// <summary>Returns a label of the last call.</summary>
        /// <param name="index">0 to Count - 1.</param>
        /// <returns>The label.</returns>
        public CrewLabel this[int index] => _labels[index];

        /// <summary>Starts a frame.</summary>
        /// <param name="layout">The places of the HUD; its regions are blocked at once.</param>
        /// <param name="hall">True in the hall.</param>
        public void Begin(HudLayout layout, bool hall = false)
        {
            _blockCount = layout.CopyBlocks(_blocks, hall);
            _left = layout.Safe.X;
            _right = layout.Safe.Right;
            _width = layout.Width;
            Count = 0;
            Emote = 0;
        }

        /// <summary>Adds an area that no label may cover.</summary>
        /// <param name="area">The area.</param>
        public void Block(in UiRect area)
        {
            if (_blockCount < MaxBlocks)
            {
                _blocks[_blockCount++] = area;
            }
        }

        /// <summary>Places the labels.</summary>
        /// <param name="figures">The co-players in the picture, the nearest one first.</param>
        /// <param name="count">Number of figures.</param>
        /// <param name="nameTags">False: chips take the place of all plates.</param>
        /// <param name="emoteOnly">True after a knock-out: only one bubble is left.</param>
        public void Place(CrewFigure[] figures, int count, bool nameTags, bool emoteOnly)
        {
            _figures = figures;
            _figureCount = count;
            int emoteOf = -1;
            int emoteLabel = -1;
            for (int i = 0; i < count; i++)
            {
                ref CrewFigure figure = ref figures[i];
                if (figure.Emote > 0 && emoteOf < 0)
                {
                    emoteOf = i;
                }

                if (emoteOnly || Count >= MaxLabels || figure.Wanted == LabelKind.None || figure.Tall < ChipFrom ||
                    figure.X < 0f || figure.X > _width || figure.Top > HudLayout.Height || !PlaceLabel(i, nameTags))
                {
                    Forget(figure.Id);
                    continue;
                }

                if (emoteOf == i)
                {
                    emoteLabel = Count - 1;
                }
            }

            if (emoteOf >= 0)
            {
                PlaceEmote(emoteOf, emoteLabel);
            }
        }

        private bool PlaceLabel(int index, bool nameTags)
        {
            ref CrewFigure figure = ref _figures[index];

            // Who is too small for a plate carries the chip everywhere, the hall included: the player always sees who is an AI.
            bool plate = nameTags && figure.Wanted == LabelKind.Plate && figure.Tall >= PlateFrom;
            return (plate && PlacePlate(index)) || PlaceChip(index);
        }

        private bool PlacePlate(int index)
        {
            ref CrewFigure figure = ref _figures[index];
            float y = figure.Top - PlateGap - PlateHeight;
            if (y < HighestPlate)
            {
                return false;
            }

            float middle = figure.X - 0.5f * PlateWidth;
            for (int k = 0; k <= 2 * (int)(0.5f * PlateWidth / Step); k++)
            {
                float x = Clamp(middle + Slide(k), _left + SideMargin + Frame, _right - PlateWidth - SideMargin - Frame);
                var box = new UiRect(x, y, PlateWidth, PlateHeight);
                if (Math.Abs(x - middle) <= 0.5f * PlateWidth && !Blocked(box.Grow(PlateFrame), figure.Id))
                {
                    Forget(figure.Id);
                    Accept(figure.Id, LabelKind.Plate, box, PlateFrame);
                    return true;
                }
            }

            return false;
        }

        private bool PlaceChip(int index)
        {
            ref CrewFigure figure = ref _figures[index];
            ref Memory memory = ref _memory[figure.Id & (CrewCount - 1)];
            bool overHead = TryChip(index, 0, out UiRect box);
            memory.FreeFrames = overHead ? memory.FreeFrames + 1 : 0;
            int place = 0;
            bool found = overHead && (!memory.Shown || memory.Place == 0 || memory.FreeFrames > FramesBeforeReturn);
            if (!found)
            {
                place = memory.Place;
                found = memory.Shown && TryChip(index, place, out box);
            }

            if (!found)
            {
                float best = float.MaxValue;
                for (int candidate = 0; candidate < PlaceCount; candidate++)
                {
                    if (!TryChip(index, candidate, out UiRect other))
                    {
                        continue;
                    }

                    float distance = memory.Shown
                        ? Math.Abs(other.X - figure.X - memory.OffsetX) + Math.Abs(other.Y - figure.Top - memory.OffsetY)
                        : candidate;
                    if (distance < best)
                    {
                        best = distance;
                        box = other;
                        place = candidate;
                        found = true;
                    }
                }
            }

            if (!found)
            {
                memory.Shown = false;
                return false;
            }

            if (memory.Shown)
            {
                box = Glide(index, box, memory);
            }

            memory.Shown = true;
            memory.Place = place;
            memory.OffsetX = box.X - figure.X;
            memory.OffsetY = box.Y - figure.Top;
            Accept(figure.Id, LabelKind.Chip, box, Frame);
            return true;
        }

        /// <summary>Moves a chip towards a new place by one step a frame. Where the way is not free it goes there at once.</summary>
        private UiRect Glide(int index, in UiRect target, in Memory memory)
        {
            ref CrewFigure figure = ref _figures[index];
            float dx = target.X - figure.X - memory.OffsetX;
            float dy = target.Y - figure.Top - memory.OffsetY;
            float distance = (float)Math.Sqrt(dx * dx + dy * dy);
            if (distance <= Step)
            {
                return target;
            }

            float x = Clamp(figure.X + memory.OffsetX + dx * Step / distance, _left + SideMargin, _right - ChipWidth - SideMargin);
            var box = new UiRect(x, figure.Top + memory.OffsetY + dy * Step / distance, ChipWidth, ChipHeight);
            return ChipFits(index, box) ? box : target;
        }

        private bool TryChip(int index, int place, out UiRect box)
        {
            ref CrewFigure figure = ref _figures[index];
            float left = _left + SideMargin;
            float right = _right - ChipWidth - SideMargin;
            float middle = figure.X - 0.5f * ChipWidth;
            float x;
            float y;
            if (place < 2 * SlidePlaces)
            {
                x = Clamp(middle + Slide(place % SlidePlaces), left, right);
                y = figure.Top - ChipGap - ChipHeight - (place < SlidePlaces ? 0f : ChipRaise);
                box = new UiRect(x, y, ChipWidth, ChipHeight);
                return Math.Abs(x - middle) <= ChipSlide && ChipFits(index, box);
            }

            // Beside the head, the side towards the middle of the picture first.
            float side = (figure.X < 0.5f * _width ? 1f : -1f) * (place == 2 * SlidePlaces ? 1f : -1f);
            x = middle + side * (0.3f * figure.Tall + 0.5f * ChipWidth + 10f);
            box = new UiRect(x, figure.Top + 4f, ChipWidth, ChipHeight);
            return x >= left && x <= right && ChipFits(index, box);
        }

        /// <summary>True when a chip covers nothing and hangs nearer to its owner's head than to any other.</summary>
        private bool ChipFits(int index, in UiRect box)
        {
            ref CrewFigure owner = ref _figures[index];
            if (Blocked(box.Grow(Frame), owner.Id))
            {
                return false;
            }

            float own = ToHead(box, owner);
            for (int i = 0; i < _figureCount; i++)
            {
                if (i != index && _figures[i].Tall > SmallestFigure && ToHead(box, _figures[i]) < own)
                {
                    return false;
                }
            }

            return true;
        }

        private static float ToHead(in UiRect box, in CrewFigure figure)
        {
            float dx = box.CentreX - figure.X;
            float dy = box.CentreY - figure.Top - 0.2f * figure.Tall;
            return (float)Math.Sqrt(dx * dx + dy * dy);
        }

        private bool Blocked(in UiRect box, int owner)
        {
            for (int i = 0; i < _blockCount; i++)
            {
                if (box.Overlaps(_blocks[i]))
                {
                    return true;
                }
            }

            for (int i = 0; i < _figureCount; i++)
            {
                ref CrewFigure figure = ref _figures[i];
                if (figure.Id != owner && figure.Tall > SmallestFigure && box.Overlaps(FigureBox(figure)))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>The part of the picture a co-player fills, with its feet and the snow around them.</summary>
        /// <param name="figure">The co-player.</param>
        /// <returns>The area.</returns>
        public static UiRect FigureBox(in CrewFigure figure)
        {
            return new UiRect(figure.X - 0.3f * figure.Tall, figure.Top, 0.6f * figure.Tall, 1.25f * figure.Tall);
        }

        private void PlaceEmote(int index, int label)
        {
            ref CrewFigure figure = ref _figures[index];
            if (figure.X < 0f || figure.X > _width || figure.Tall < SmallestFigure)
            {
                return;
            }

            float middle = figure.X - 0.5f * EmoteSize;
            float bottom = label >= 0 ? _labels[label].Box.Y - Frame : figure.Top;
            float x = Clamp(middle, _left + SideMargin, _right - EmoteSize - SideMargin - Frame);
            var box = new UiRect(x, bottom - ChipGap - EmoteSize, EmoteSize, EmoteSize);
            if (Math.Abs(x - middle) <= ChipSlide && !Blocked(box.Grow(Frame), figure.Id))
            {
                Emote = figure.Emote;
                EmoteBox = box;
            }
        }

        private void Accept(int id, LabelKind kind, in UiRect box, float frame)
        {
            _labels[Count] = new CrewLabel { Id = id, Kind = kind, Box = box };
            Count++;
            Block(box.Grow(frame));
        }

        private void Forget(int id)
        {
            _memory[id & (CrewCount - 1)].Shown = false;
        }

        /// <summary>0, -12, 12, -24, 24 and so on.</summary>
        private static float Slide(int index)
        {
            return (index + 1) / 2 * ((index & 1) == 1 ? -Step : Step);
        }

        private static float Clamp(float value, float low, float high)
        {
            return value < low ? low : value > high ? high : value;
        }
    }
}
