using System;
using System.Collections.Generic;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Draws flat vector shapes into a list of triangles: plates, rings, arcs, icons. Each edge gets a border of one pixel that
    /// fades out, so shapes are smooth without a texture. Coordinates count from the top left, y downwards, angles clockwise
    /// from the right, in degrees.
    /// </summary>
    /// <remarks>
    /// Lines and joints overlap, so a stroke needs an opaque colour; <see cref="Disc"/>, <see cref="ArcBand"/> and fills may be
    /// translucent. The lists are kept between drawings: after the first few there is no new memory.
    /// </remarks>
    public sealed class ShapeMesh
    {
        /// <summary>One corner of a triangle.</summary>
        public struct Vertex
        {
            /// <summary>Place in pixels from the left and from the top.</summary>
            public float X, Y;

            /// <summary>Colour as 0xRRGGBBAA.</summary>
            public uint Colour;
        }

        private const float HalfFringe = 0.5f;
        private const float MiterLimit = 4f;
        private const float DegToRad = (float)(Math.PI / 180.0);

        // Below this turn two segments share one mitred edge; above it a round joint closes the corner.
        private const float SmoothTurnCosine = 0.9f;

        private readonly List<Vertex> _vertices = new List<Vertex>(256);
        private readonly List<int> _indices = new List<int>(512);
        private readonly List<float> _px = new List<float>(64);
        private readonly List<float> _py = new List<float>(64);
        private readonly List<float> _nx = new List<float>(64);
        private readonly List<float> _ny = new List<float>(64);
        private readonly List<int> _ring = new List<int>(64);
        private float _originX;
        private float _originY;
        private float _scaleX = 1f;
        private float _scaleY = 1f;
        private float _skew;
        private float _skewBase;

        /// <summary>Number of corners.</summary>
        public int VertexCount => _vertices.Count;

        /// <summary>Number of indices, three for each triangle.</summary>
        public int IndexCount => _indices.Count;

        /// <summary>Returns a corner.</summary>
        /// <param name="index">0 to VertexCount - 1.</param>
        /// <returns>The corner.</returns>
        public Vertex VertexAt(int index)
        {
            return _vertices[index];
        }

        /// <summary>Returns the number of a corner.</summary>
        /// <param name="index">0 to IndexCount - 1.</param>
        /// <returns>The number of the corner.</returns>
        public int IndexAt(int index)
        {
            return _indices[index];
        }

        /// <summary>Removes everything and resets the frame.</summary>
        public void Clear()
        {
            _vertices.Clear();
            _indices.Clear();
            Frame(0f, 0f, 1f, 1f);
        }

        /// <summary>Sets where the next shapes go: a point p is drawn at origin + p * scale.</summary>
        /// <param name="x">Origin from the left.</param>
        /// <param name="y">Origin from the top.</param>
        /// <param name="scaleX">Scale to the right.</param>
        /// <param name="scaleY">Scale downwards; negative turns the picture over.</param>
        public void Frame(float x, float y, float scaleX, float scaleY)
        {
            _originX = x;
            _originY = y;
            _scaleX = scaleX;
            _scaleY = scaleY;
            _skew = 0f;
            _skewBase = 0f;
        }

        /// <summary>Slants the next shapes to the right around one height.</summary>
        /// <param name="degrees">Angle; 0 ends the slant.</param>
        /// <param name="aroundY">Height that keeps its place, in the units of the frame.</param>
        public void Slant(float degrees, float aroundY)
        {
            _skew = (float)Math.Tan(degrees * DegToRad);
            _skewBase = aroundY;
        }

        /// <summary>Starts a new outline.</summary>
        public void Begin()
        {
            _px.Clear();
            _py.Clear();
        }

        /// <summary>Adds a point to the outline.</summary>
        /// <param name="x">From the left.</param>
        /// <param name="y">From the top.</param>
        public void To(float x, float y)
        {
            float slanted = x - (y - _skewBase) * _skew;
            float fx = _originX + slanted * _scaleX;
            float fy = _originY + y * _scaleY;
            int last = _px.Count - 1;
            if (last >= 0 && Math.Abs(_px[last] - fx) < 0.01f && Math.Abs(_py[last] - fy) < 0.01f)
            {
                return;
            }

            _px.Add(fx);
            _py.Add(fy);
        }

        /// <summary>Adds a cubic curve from the last point.</summary>
        /// <param name="fromX">First point again, from the left.</param>
        /// <param name="fromY">First point again, from the top.</param>
        /// <param name="ax">First handle.</param>
        /// <param name="ay">First handle.</param>
        /// <param name="bx">Second handle.</param>
        /// <param name="by">Second handle.</param>
        /// <param name="x">End.</param>
        /// <param name="y">End.</param>
        public void Curve(float fromX, float fromY, float ax, float ay, float bx, float by, float x, float y)
        {
            // A piece of 6 pixels is as good as round. Large curves keep 8 pieces.
            float length = Length(ax - fromX, ay - fromY) + Length(bx - ax, by - ay) + Length(x - bx, y - by);
            int steps = Math.Max(3, Math.Min(8, (int)Math.Ceiling(length / 6f)));
            for (int i = 1; i <= steps; i++)
            {
                float t = i / (float)steps;
                float u = 1f - t;
                float w0 = u * u * u;
                float w1 = 3f * u * u * t;
                float w2 = 3f * u * t * t;
                float w3 = t * t * t;
                To(w0 * fromX + w1 * ax + w2 * bx + w3 * x, w0 * fromY + w1 * ay + w2 * by + w3 * y);
            }
        }

        /// <summary>Adds an arc of an ellipse.</summary>
        /// <param name="cx">Middle.</param>
        /// <param name="cy">Middle.</param>
        /// <param name="rx">Radius to the side.</param>
        /// <param name="ry">Radius up and down.</param>
        /// <param name="fromDegrees">First angle.</param>
        /// <param name="toDegrees">Last angle.</param>
        public void Arc(float cx, float cy, float rx, float ry, float fromDegrees, float toDegrees)
        {
            float size = Math.Max(Math.Abs(rx * _scaleX), Math.Abs(ry * _scaleY));
            int steps = Math.Max(3, (int)Math.Ceiling(Segments(size) * Math.Abs(toDegrees - fromDegrees) / 360f));
            for (int i = 0; i <= steps; i++)
            {
                float angle = (fromDegrees + (toDegrees - fromDegrees) * i / steps) * DegToRad;
                To(cx + rx * (float)Math.Cos(angle), cy + ry * (float)Math.Sin(angle));
            }
        }

        /// <summary>Fills the outline. It may have dents but must not cross itself.</summary>
        /// <param name="colour">0xRRGGBBAA.</param>
        public void Fill(uint colour)
        {
            CloseOutline();
            int count = _px.Count;
            if (count < 3)
            {
                return;
            }

            float area = 0f;
            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                area += _px[i] * _py[j] - _px[j] * _py[i];
            }

            CornerNormals(area >= 0f ? 1f : -1f);
            int inner = _vertices.Count;
            uint clear = colour & 0xFFFFFF00u;
            for (int i = 0; i < count; i++)
            {
                Add(_px[i] - _nx[i] * HalfFringe, _py[i] - _ny[i] * HalfFringe, colour);
            }

            for (int i = 0; i < count; i++)
            {
                Add(_px[i] + _nx[i] * HalfFringe, _py[i] + _ny[i] * HalfFringe, clear);
            }

            for (int i = 0; i < count; i++)
            {
                int j = (i + 1) % count;
                Quad(inner + i, inner + j, inner + count + j, inner + count + i);
            }

            CutEars(inner, count, area >= 0f);
        }

        /// <summary>Draws the outline as a line with round ends and joints.</summary>
        /// <param name="width">Width in the units of the frame.</param>
        /// <param name="colour">0xRRGGBBAA, opaque.</param>
        /// <param name="closed">True to join the last point to the first.</param>
        public void Stroke(float width, uint colour, bool closed = false)
        {
            float half = 0.5f * width * Math.Abs(_scaleX);
            if (closed)
            {
                CloseOutline();
            }

            int count = _px.Count;
            if (count == 1)
            {
                DiscAt(_px[0], _py[0], half, colour);
                return;
            }

            if (count < 2)
            {
                return;
            }

            int segments = closed ? count : count - 1;
            for (int i = 0; i < segments; i++)
            {
                int j = (i + 1) % count;
                Direction(i, j, out float dx, out float dy);
                float startX = -dy;
                float startY = dx;
                float endX = startX;
                float endY = startY;
                if (closed || i > 0)
                {
                    Direction((i + count - 1) % count, i, out float px, out float py);
                    if (Smooth(px, py, dx, dy))
                    {
                        Miter(-py, px, startX, startY, out startX, out startY);
                    }
                    else
                    {
                        DiscAt(_px[i], _py[i], half, colour);
                    }
                }
                else
                {
                    DiscAt(_px[i], _py[i], half, colour);
                }

                if (closed || i < segments - 1)
                {
                    Direction(j, (j + 1) % count, out float qx, out float qy);
                    if (Smooth(dx, dy, qx, qy))
                    {
                        Miter(-dy, dx, -qy, qx, out endX, out endY);
                    }
                }
                else
                {
                    DiscAt(_px[j], _py[j], half, colour);
                }

                Band(_px[i], _py[i], startX, startY, _px[j], _py[j], endX, endY, half, colour);
            }
        }

        /// <summary>Draws a filled circle.</summary>
        /// <param name="cx">Middle.</param>
        /// <param name="cy">Middle.</param>
        /// <param name="radius">Radius.</param>
        /// <param name="colour">0xRRGGBBAA.</param>
        public void Disc(float cx, float cy, float radius, uint colour)
        {
            DiscAt(_originX + cx * _scaleX, _originY + cy * _scaleY, radius * Math.Abs(_scaleX), colour);
        }

        /// <summary>Draws a band along a circle. A full turn makes a ring.</summary>
        /// <param name="cx">Middle.</param>
        /// <param name="cy">Middle.</param>
        /// <param name="radius">Radius of the middle of the band.</param>
        /// <param name="width">Width of the band.</param>
        /// <param name="fromDegrees">First angle.</param>
        /// <param name="toDegrees">Last angle.</param>
        /// <param name="colour">0xRRGGBBAA.</param>
        public void ArcBand(float cx, float cy, float radius, float width, float fromDegrees, float toDegrees, uint colour)
        {
            float x = _originX + cx * _scaleX;
            float y = _originY + cy * _scaleY;
            float r = radius * Math.Abs(_scaleX);
            float half = 0.5f * width * Math.Abs(_scaleX);
            float turn = toDegrees - fromDegrees;
            if (turn == 0f)
            {
                return;
            }

            int steps = Math.Max(2, (int)Math.Ceiling(Segments(r + half) * Math.Abs(turn) / 360f));
            uint clear = colour & 0xFFFFFF00u;
            int first = _vertices.Count;
            for (int i = 0; i <= steps; i++)
            {
                float angle = (fromDegrees + turn * i / steps) * DegToRad;
                float c = (float)Math.Cos(angle);
                float s = (float)Math.Sin(angle);
                Add(x + c * (r + half + HalfFringe), y + s * (r + half + HalfFringe), clear);
                Add(x + c * (r + half - HalfFringe), y + s * (r + half - HalfFringe), colour);
                Add(x + c * (r - half + HalfFringe), y + s * (r - half + HalfFringe), colour);
                Add(x + c * (r - half - HalfFringe), y + s * (r - half - HalfFringe), clear);
            }

            for (int i = 0; i < steps; i++)
            {
                int row = first + 4 * i;
                for (int k = 0; k < 3; k++)
                {
                    Quad(row + k, row + k + 1, row + k + 5, row + k + 4);
                }
            }
        }

        /// <summary>Fills a rectangle with round corners.</summary>
        /// <param name="x">Left edge.</param>
        /// <param name="y">Top edge.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        /// <param name="radius">Radius of the corners.</param>
        /// <param name="colour">0xRRGGBBAA.</param>
        public void Box(float x, float y, float w, float h, float radius, uint colour)
        {
            BoxOutline(x, y, w, h, radius);
            Fill(colour);
        }

        /// <summary>
        /// Draws a plate of the interface: an ink edge that hangs a little lower, an ink frame and the fill. The frame lies
        /// inside the rectangle.
        /// </summary>
        /// <param name="x">Left edge.</param>
        /// <param name="y">Top edge.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        /// <param name="radius">Radius of the corners.</param>
        /// <param name="fill">Colour of the plate.</param>
        /// <param name="drop">How far the edge hangs below the plate, 0 for none.</param>
        /// <param name="slant">Slant in degrees.</param>
        /// <param name="stroke">Width of the frame.</param>
        /// <param name="frame">Colour of the frame.</param>
        public void Plate(float x, float y, float w, float h, float radius, uint fill, float drop = UiTokens.Drop,
            float slant = UiTokens.Skew, float stroke = UiTokens.Stroke, uint frame = UiTokens.Ink)
        {
            Slant(slant, y + 0.5f * h);
            if (drop > 0f)
            {
                // The edge belongs to the same slanted body, moved straight down.
                float shift = drop * _skew;
                Box(x + shift, y + drop, w, h, radius, frame);
            }

            Box(x, y, w, h, radius, frame);
            Box(x + stroke, y + stroke, w - 2f * stroke, h - 2f * stroke, Math.Max(1f, radius - stroke), fill);
            Slant(0f, 0f);
        }

        /// <summary>Fills a rectangle whose colour changes from left to right.</summary>
        /// <param name="x">Left edge.</param>
        /// <param name="y">Top edge.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        /// <param name="left">Colour at the left edge.</param>
        /// <param name="right">Colour at the right edge.</param>
        public void Blend(float x, float y, float w, float h, uint left, uint right)
        {
            float x0 = _originX + x * _scaleX;
            float y0 = _originY + y * _scaleY;
            float x1 = x0 + w * _scaleX;
            float y1 = y0 + h * _scaleY;
            int first = _vertices.Count;
            Add(x0, y0, left);
            Add(x1, y0, right);
            Add(x1, y1, right);
            Add(x0, y1, left);
            Quad(first, first + 1, first + 2, first + 3);
        }

        /// <summary>Fills a rectangle whose colour changes from top to bottom.</summary>
        /// <param name="x">Left edge.</param>
        /// <param name="y">Top edge.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        /// <param name="top">Colour at the upper edge.</param>
        /// <param name="bottom">Colour at the lower edge.</param>
        public void BlendDown(float x, float y, float w, float h, uint top, uint bottom)
        {
            float x0 = _originX + x * _scaleX;
            float y0 = _originY + y * _scaleY;
            float x1 = x0 + w * _scaleX;
            float y1 = y0 + h * _scaleY;
            int first = _vertices.Count;
            Add(x0, y0, top);
            Add(x1, y0, top);
            Add(x1, y1, bottom);
            Add(x0, y1, bottom);
            Quad(first, first + 1, first + 2, first + 3);
        }

        private void BoxOutline(float x, float y, float w, float h, float radius)
        {
            float r = Math.Max(0f, Math.Min(radius, 0.5f * Math.Min(w, h)));
            Begin();
            if (r < 0.5f)
            {
                To(x, y);
                To(x + w, y);
                To(x + w, y + h);
                To(x, y + h);
                return;
            }

            Arc(x + r, y + r, r, r, 180f, 270f);
            Arc(x + w - r, y + r, r, r, 270f, 360f);
            Arc(x + w - r, y + h - r, r, r, 0f, 90f);
            Arc(x + r, y + h - r, r, r, 90f, 180f);
        }

        // Length in canvas pixels of a way on the drawing board.
        private float Length(float x, float y)
        {
            float px = x * _scaleX;
            float py = y * _scaleY;
            return (float)Math.Sqrt((px * px) + (py * py));
        }

        private static int Segments(float radius)
        {
            int count = (int)Math.Ceiling(4f * Math.Sqrt(Math.Max(1f, radius)));

            // The joints of a thin line are discs of a pixel or two, and there are many of them: six sides are round enough.
            return Math.Max(radius < 2.5f ? 6 : 12, Math.Min(96, count));
        }

        private static bool Smooth(float ax, float ay, float bx, float by)
        {
            return ax * bx + ay * by > SmoothTurnCosine;
        }

        private static void Miter(float ax, float ay, float bx, float by, out float x, out float y)
        {
            float sx = ax + bx;
            float sy = ay + by;
            float squared = sx * sx + sy * sy;
            if (squared < 1e-6f)
            {
                x = bx;
                y = by;
                return;
            }

            // For unit normals the mitre is 2 (a + b) / |a + b|^2; the limit keeps spikes short.
            float k = Math.Min(2f / squared, MiterLimit / (float)Math.Sqrt(squared));
            x = sx * k;
            y = sy * k;
        }

        private void Direction(int from, int to, out float x, out float y)
        {
            float dx = _px[to] - _px[from];
            float dy = _py[to] - _py[from];
            float length = (float)Math.Sqrt(dx * dx + dy * dy);
            x = length > 0f ? dx / length : 1f;
            y = length > 0f ? dy / length : 0f;
        }

        private void CloseOutline()
        {
            int last = _px.Count - 1;
            if (last > 0 && Math.Abs(_px[last] - _px[0]) < 0.01f && Math.Abs(_py[last] - _py[0]) < 0.01f)
            {
                _px.RemoveAt(last);
                _py.RemoveAt(last);
            }
        }

        private void CornerNormals(float side)
        {
            _nx.Clear();
            _ny.Clear();
            int count = _px.Count;
            for (int i = 0; i < count; i++)
            {
                Direction((i + count - 1) % count, i, out float ax, out float ay);
                Direction(i, (i + 1) % count, out float bx, out float by);
                Miter(ay * side, -ax * side, by * side, -bx * side, out float x, out float y);
                _nx.Add(x);
                _ny.Add(y);
            }
        }

        private void DiscAt(float x, float y, float radius, uint colour)
        {
            int count = Segments(radius);
            uint clear = colour & 0xFFFFFF00u;
            int middle = _vertices.Count;
            Add(x, y, colour);
            float inner = Math.Max(0f, radius - HalfFringe);
            for (int i = 0; i < count; i++)
            {
                float angle = 2f * (float)Math.PI * i / count;
                float c = (float)Math.Cos(angle);
                float s = (float)Math.Sin(angle);
                Add(x + c * inner, y + s * inner, colour);
                Add(x + c * (radius + HalfFringe), y + s * (radius + HalfFringe), clear);
            }

            for (int i = 0; i < count; i++)
            {
                int a = middle + 1 + 2 * i;
                int b = middle + 1 + 2 * ((i + 1) % count);
                Triangle(middle, a, b);
                Quad(a, a + 1, b + 1, b);
            }
        }

        private void Band(float x0, float y0, float nx0, float ny0, float x1, float y1, float nx1, float ny1, float half, uint colour)
        {
            float solid = Math.Max(0f, half - HalfFringe);
            float faded = half + HalfFringe;
            uint clear = colour & 0xFFFFFF00u;
            int first = _vertices.Count;
            Add(x0 + nx0 * faded, y0 + ny0 * faded, clear);
            Add(x0 + nx0 * solid, y0 + ny0 * solid, colour);
            Add(x0 - nx0 * solid, y0 - ny0 * solid, colour);
            Add(x0 - nx0 * faded, y0 - ny0 * faded, clear);
            Add(x1 + nx1 * faded, y1 + ny1 * faded, clear);
            Add(x1 + nx1 * solid, y1 + ny1 * solid, colour);
            Add(x1 - nx1 * solid, y1 - ny1 * solid, colour);
            Add(x1 - nx1 * faded, y1 - ny1 * faded, clear);
            for (int k = 0; k < 3; k++)
            {
                Quad(first + k, first + k + 1, first + k + 5, first + k + 4);
            }
        }

        private void CutEars(int first, int count, bool clockwise)
        {
            _ring.Clear();
            for (int i = 0; i < count; i++)
            {
                _ring.Add(first + (clockwise ? i : count - 1 - i));
            }

            int guard = count * count;
            while (_ring.Count > 3 && guard-- > 0)
            {
                bool cut = false;
                for (int i = 0; i < _ring.Count; i++)
                {
                    int a = _ring[(i + _ring.Count - 1) % _ring.Count];
                    int b = _ring[i];
                    int c = _ring[(i + 1) % _ring.Count];
                    if (IsEar(a, b, c))
                    {
                        Triangle(a, b, c);
                        _ring.RemoveAt(i);
                        cut = true;
                        break;
                    }
                }

                if (!cut)
                {
                    break;
                }
            }

            // Three corners are left, or a rest of straight lines that a fan closes.
            for (int i = 1; i + 1 < _ring.Count; i++)
            {
                Triangle(_ring[0], _ring[i], _ring[i + 1]);
            }
        }

        private bool IsEar(int a, int b, int c)
        {
            if (Cross(a, b, c) <= 0f)
            {
                return false;
            }

            foreach (int p in _ring)
            {
                if (p != a && p != b && p != c && Cross(a, b, p) > 0f && Cross(b, c, p) > 0f && Cross(c, a, p) > 0f)
                {
                    return false;
                }
            }

            return true;
        }

        private float Cross(int a, int b, int c)
        {
            Vertex p = _vertices[a];
            Vertex q = _vertices[b];
            Vertex r = _vertices[c];
            return (q.X - p.X) * (r.Y - p.Y) - (q.Y - p.Y) * (r.X - p.X);
        }

        private void Add(float x, float y, uint colour)
        {
            _vertices.Add(new Vertex { X = x, Y = y, Colour = colour });
        }

        private void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }

        private void Triangle(int a, int b, int c)
        {
            _indices.Add(a);
            _indices.Add(b);
            _indices.Add(c);
        }
    }
}
