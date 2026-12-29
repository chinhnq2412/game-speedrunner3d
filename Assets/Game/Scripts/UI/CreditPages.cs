using System.Collections.Generic;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Puts the lines of the credits below each other: in one long column that rolls, or on pages that stand still, each in the middle of its
    /// room (UI_DESIGN.md section 8, Less motion).
    /// </summary>
    public sealed class CreditPages
    {
        private readonly List<float> _tops = new List<float>();
        private readonly List<float> _heights = new List<float>();
        private readonly List<int> _pages = new List<int>();

        /// <summary>Number of pages; 1 for a column that rolls.</summary>
        public int Count { get; private set; }

        /// <summary>Height of all lines together, or of the room of a page.</summary>
        public float Height { get; private set; }

        /// <summary>Begins again without a line.</summary>
        public void Clear()
        {
            _tops.Clear();
            _heights.Clear();
            _pages.Clear();
            Count = 0;
            Height = 0f;
        }

        /// <summary>Adds a line below the others.</summary>
        /// <param name="before">Room between it and the line above. The first line of a page has none.</param>
        /// <param name="height">Its height.</param>
        /// <param name="room">Height of a page; 0 for a column that rolls.</param>
        public void Add(float before, float height, float room)
        {
            int last = _tops.Count - 1;
            float top = last < 0 ? 0f : _tops[last] + _heights[last] + before;
            if (last < 0 || (room > 0f && top + height > room))
            {
                Count++;
                top = 0f;
            }

            _tops.Add(top);
            _heights.Add(height);
            _pages.Add(Count - 1);
            Height = room > 0f ? room : top + height;
        }

        /// <summary>Gives the page of a line.</summary>
        /// <param name="line">Its number from the top.</param>
        /// <returns>The page, from 0.</returns>
        public int PageOf(int line)
        {
            return _pages[line];
        }

        /// <summary>Gives the place of a line.</summary>
        /// <param name="line">Its number from the top.</param>
        /// <returns>Pixels from the top of the column, or of the room of its page.</returns>
        public float TopOf(int line)
        {
            int last = line;
            while (last + 1 < _pages.Count && _pages[last + 1] == _pages[line])
            {
                last++;
            }

            // A column that rolls is exactly as high as its lines, so nothing is left to share.
            return _tops[line] + 0.5f * (Height - _tops[last] - _heights[last]);
        }
    }
}
