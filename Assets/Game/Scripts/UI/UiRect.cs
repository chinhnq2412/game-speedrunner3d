namespace SpeedRunner.UI
{
    /// <summary>A rectangle in canvas pixels, measured from the top left as the design does.</summary>
    public readonly struct UiRect
    {
        /// <summary>Left edge.</summary>
        public readonly float X;

        /// <summary>Top edge, counted downwards.</summary>
        public readonly float Y;

        /// <summary>Width.</summary>
        public readonly float W;

        /// <summary>Height.</summary>
        public readonly float H;

        /// <summary>Creates a rectangle from its top left corner and its size.</summary>
        /// <param name="x">Left edge.</param>
        /// <param name="y">Top edge.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        public UiRect(float x, float y, float w, float h)
        {
            X = x;
            Y = y;
            W = w;
            H = h;
        }

        /// <summary>Right edge.</summary>
        public float Right => X + W;

        /// <summary>Bottom edge.</summary>
        public float Bottom => Y + H;

        /// <summary>Middle from left to right.</summary>
        public float CentreX => X + 0.5f * W;

        /// <summary>Middle from top to bottom.</summary>
        public float CentreY => Y + 0.5f * H;

        /// <summary>Creates a rectangle from its edges.</summary>
        /// <param name="left">Left edge.</param>
        /// <param name="top">Top edge.</param>
        /// <param name="right">Right edge.</param>
        /// <param name="bottom">Bottom edge.</param>
        /// <returns>The rectangle.</returns>
        public static UiRect FromEdges(float left, float top, float right, float bottom)
        {
            return new UiRect(left, top, right - left, bottom - top);
        }

        /// <summary>Creates a rectangle around a point.</summary>
        /// <param name="x">Middle from left to right.</param>
        /// <param name="y">Middle from top to bottom.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        /// <returns>The rectangle.</returns>
        public static UiRect Around(float x, float y, float w, float h)
        {
            return new UiRect(x - 0.5f * w, y - 0.5f * h, w, h);
        }

        /// <summary>Returns the rectangle with every edge moved outwards.</summary>
        /// <param name="margin">Pixels; negative moves the edges inwards.</param>
        /// <returns>The new rectangle.</returns>
        public UiRect Grow(float margin)
        {
            return new UiRect(X - margin, Y - margin, W + 2f * margin, H + 2f * margin);
        }

        /// <summary>Tells whether two rectangles share an area. Edges that only touch do not count.</summary>
        /// <param name="other">The other rectangle.</param>
        /// <returns>True when they overlap.</returns>
        public bool Overlaps(in UiRect other)
        {
            return X < other.Right && Right > other.X && Y < other.Bottom && Bottom > other.Y;
        }

        /// <summary>Tells whether a point lies inside.</summary>
        /// <param name="x">Pixels from the left.</param>
        /// <param name="y">Pixels from the top.</param>
        /// <returns>True inside and on the edge.</returns>
        public bool Contains(float x, float y)
        {
            return x >= X && x <= Right && y >= Y && y <= Bottom;
        }

        /// <inheritdoc/>
        public override string ToString()
        {
            return $"({X:0.#}, {Y:0.#}, {W:0.#} x {H:0.#})";
        }
    }
}
