using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Places the finish and its credits (UI_DESIGN.md section 6.8). What stands in a row uses the middle of the screen, like the plate at the top
    /// of the HUD; offsets from above and below run from the safe rectangle.
    /// </summary>
    public sealed class FinishLayout
    {
        /// <summary>Number of the plates with a value.</summary>
        public const int Stats = 3;

        /// <summary>Most buttons beside each other.</summary>
        public const int MostButtons = 3;

        private const float Edge = 36f, Gap = 24f;
        private const float TitleTop = 72f, TitleHeight = 180f, TitleWidth = 1400f;
        private const float StatWidth = 420f, StatHeight = 120f, StatFoot = 228f;
        private const float ButtonWidth = 456f, ButtonHeight = 144f;
        private const float SkipWidth = 240f, CreditsWidth = 1200f, CreditsEdge = 72f;

        private readonly float _centre;
        private readonly float _foot;
        private readonly float _button;

        /// <summary>Places everything for one screen.</summary>
        /// <param name="width">Width of the canvas.</param>
        /// <param name="safe">The part of the canvas without cut-out and home bar.</param>
        public FinishLayout(float width, in UiRect safe)
        {
            _centre = 0.5f * width;
            _foot = safe.Bottom;

            // The narrower side counts: a cut-out takes room on one of them only.
            float half = Math.Min(_centre - safe.X, safe.Right - _centre) - Edge;
            _button = Math.Min(ButtonWidth, (2f * half - (MostButtons - 1) * Gap) / MostButtons);
            float title = Math.Min(TitleWidth, 2f * half);
            Title = new UiRect(_centre - 0.5f * title, safe.Y + TitleTop, title, TitleHeight);
            Skip = new UiRect(safe.Right - Edge - SkipWidth, safe.Y + Edge, SkipWidth, ButtonHeight);
            float credits = Math.Min(CreditsWidth, 2f * Math.Min(half, Skip.X - Gap - _centre));
            Credits = UiRect.FromEdges(_centre - 0.5f * credits, safe.Y + CreditsEdge, _centre + 0.5f * credits, safe.Bottom - CreditsEdge);
        }

        /// <summary>The title of the finish.</summary>
        public UiRect Title { get; }

        /// <summary>The button that ends the credits.</summary>
        public UiRect Skip { get; }

        /// <summary>The column of the credits, clear of their button. Rolling they come from below it and leave above it; a page stands in it.</summary>
        public UiRect Credits { get; }

        /// <summary>Places a plate with a value.</summary>
        /// <param name="index">0 time, 1 level, 2 Medals.</param>
        /// <returns>Its place.</returns>
        public UiRect Stat(int index)
        {
            return InRow(index, Stats, StatWidth, StatFoot, StatHeight);
        }

        /// <summary>Places a button.</summary>
        /// <param name="index">Its number from the left.</param>
        /// <param name="count">Buttons that show.</param>
        /// <returns>Its place.</returns>
        public UiRect Button(int index, int count)
        {
            return InRow(index, count, _button, Edge, ButtonHeight);
        }

        private UiRect InRow(int index, int count, float width, float foot, float height)
        {
            float row = count * width + (count - 1) * Gap;
            return new UiRect(_centre - 0.5f * row + index * (width + Gap), _foot - foot - height, width, height);
        }
    }
}
