using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The pieces of the six trails as flat pictures (ART_DIRECTION.md section 3): chalk puffs, soap bubbles, paper planes, ticker
    /// tape, the aurora ribbon and city lights. Each keeps a cream part, so that it reads on snow and on night blue.
    /// </summary>
    internal static class TrailArt
    {
        /// <summary>Pieces on a card of the shop.</summary>
        public const int Pieces = 9;

        private const uint Magenta = 0xC2389AFFu, Blue = 0x2F5FC4FFu, Teal = 0x0E6F78FFu, Plum = 0x7A2E8EFFu, Lamp = 0xFFA412FFu;
        private const float Unit = 48f, Middle = 24f, Edge = 2.5f;

        // Middle of each piece on a card as shares of its width and height, and its size as a share of the height.
        private static readonly float[] Places =
        {
            0.5f, 0.1f, 0.3f, 0.36f, 0.3f, 0.38f, 0.64f, 0.26f, 0.4f, 0.48f, 0.48f, 0.5f, 0.24f, 0.56f, 0.52f, 0.74f, 0.52f, 0.56f,
            0.56f, 0.76f, 0.68f, 0.3f, 0.82f, 0.7f, 0.82f, 0.84f, 0.66f
        };

        /// <summary>Draws the picture of a trail on its card.</summary>
        /// <param name="mesh">Where to draw.</param>
        /// <param name="trail">1 to 6; 0 is running without one, an empty ring of dashes.</param>
        /// <param name="w">Width.</param>
        /// <param name="h">Height.</param>
        public static void DrawCard(ShapeMesh mesh, int trail, float w, float h)
        {
            if (trail == 0)
            {
                for (int i = 0; i < 12; i++)
                {
                    mesh.ArcBand(0.5f * w, 0.5f * h, 42f, 8f, 30f * i, 30f * i + 18f, UiTokens.LockInk);
                }

                return;
            }

            for (int i = 0; i < Pieces; i++)
            {
                Draw(mesh, trail, i, Places[3 * i] * w, Places[3 * i + 1] * h, 0.62f * Places[3 * i + 2] * h);
            }
        }

        /// <summary>Draws one piece.</summary>
        /// <param name="mesh">Where to draw.</param>
        /// <param name="trail">1 to 6.</param>
        /// <param name="number">Number of the piece; it turns the piece and chooses its colour.</param>
        /// <param name="x">Middle from the left.</param>
        /// <param name="y">Middle from the top.</param>
        /// <param name="size">Size in pixels.</param>
        public static void Draw(ShapeMesh mesh, int trail, int number, float x, float y, float size)
        {
            switch (trail)
            {
                case 1:
                    Puff(mesh, x, y, size);
                    break;
                case 2:
                    Bubble(mesh, new Pen(mesh, x, y, size, 0f));
                    break;
                case 3:
                    Plane(mesh, new Pen(mesh, x, y, size, number * 47 % 60 - 30));
                    break;
                case 4:
                    Tape(mesh, new Pen(mesh, x, y, size, number * 67 % 180), number % 2 == 0 ? Teal : Plum);
                    break;
                case 5:
                    Ribbon(mesh, new Pen(mesh, x, y, size, 0f, 1.4f), number % 2 == 0 ? Teal : UiTokens.Violet);
                    break;
                case 6:
                    Light(mesh, new Pen(mesh, x, y, size, number * 29 % 60));
                    break;
            }
        }

        private static void Puff(ShapeMesh mesh, float x, float y, float size)
        {
            float scale = size / Unit;
            mesh.Disc(x, y, (20f + 0.5f * Edge) * scale, UiTokens.Ink);
            mesh.Disc(x, y, (20f - 0.5f * Edge) * scale, Magenta);
            mesh.Disc(x, y, 9f * scale, UiTokens.Cream);
        }

        private static void Bubble(ShapeMesh mesh, in Pen pen)
        {
            mesh.Disc(pen.X, pen.Y, 18f * pen.Scale, UiTokens.WithAlpha(UiTokens.Cream, 0.3f));
            mesh.ArcBand(pen.X, pen.Y, 18f * pen.Scale, 6f * pen.Scale, 0f, 360f, UiTokens.Violet);
            for (int i = 0; i < 3; i++)
            {
                double angle = Math.PI * (0.5 + i / 3.0);
                float dx = 10f * (float)Math.Cos(angle);
                float dy = 10f * (float)Math.Sin(angle);
                mesh.Begin();
                pen.To(Middle - dx, Middle - dy);
                pen.To(Middle + dx, Middle + dy);
                mesh.Stroke(3f * pen.Scale, UiTokens.Cream);
            }
        }

        private static void Plane(ShapeMesh mesh, in Pen pen)
        {
            mesh.Begin();
            pen.To(3f, 22f);
            pen.To(45f, 4f);
            pen.To(31f, 44f);
            pen.To(23f, 29f);
            mesh.Fill(Blue);
            mesh.Stroke(Edge * pen.Scale, UiTokens.Ink, true);
            mesh.Begin();
            pen.To(3f, 22f);
            pen.To(45f, 4f);
            pen.To(23f, 29f);
            mesh.Fill(UiTokens.Cream);
            mesh.Stroke(Edge * pen.Scale, UiTokens.Ink, true);
        }

        private static void Tape(ShapeMesh mesh, in Pen pen, uint colour)
        {
            mesh.Begin();
            pen.To(6f, 18f);
            pen.Bend(6f, 18f, 15f, 10f, 24f, 18f);
            pen.Bend(24f, 18f, 33f, 26f, 42f, 18f);
            pen.To(42f, 28f);
            pen.Bend(42f, 28f, 33f, 36f, 24f, 28f);
            pen.Bend(24f, 28f, 15f, 20f, 6f, 28f);
            mesh.Fill(colour);
            mesh.Stroke(Edge * pen.Scale, UiTokens.Ink, true);
            mesh.Begin();
            pen.To(24f, 18f);
            pen.Bend(24f, 18f, 28.5f, 22f, 33f, 21.4f);
            pen.To(33f, 31.4f);
            pen.Bend(33f, 31.4f, 28.5f, 32f, 24f, 28f);
            mesh.Fill(UiTokens.Cream);
        }

        private static void Ribbon(ShapeMesh mesh, in Pen pen, uint colour)
        {
            mesh.Begin();
            Wave(pen, 10f, true);
            Wave(pen, 24f, false);
            mesh.Fill(colour);
            mesh.Begin();
            Wave(pen, 10f, true);
            mesh.Stroke(3f * pen.Scale, UiTokens.Cream);
            mesh.Begin();
            Wave(pen, 24f, false);
            mesh.Stroke(3f * pen.Scale, UiTokens.Cream);
        }

        private static void Wave(in Pen pen, float x, bool down)
        {
            if (down)
            {
                pen.To(x, 0f);
                pen.Bend(x, 0f, x + 14f, 12f, x, 24f);
                pen.Bend(x, 24f, x - 14f, 36f, x, 48f);
                return;
            }

            pen.To(x, 48f);
            pen.Bend(x, 48f, x - 14f, 36f, x, 24f);
            pen.Bend(x, 24f, x + 14f, 12f, x, 0f);
        }

        private static void Light(ShapeMesh mesh, in Pen pen)
        {
            mesh.Begin();
            pen.To(14f, 5f);
            pen.To(34f, 5f);
            pen.To(45f, 24f);
            pen.To(34f, 43f);
            pen.To(14f, 43f);
            pen.To(3f, 24f);
            mesh.Fill(Lamp);
            mesh.Stroke(7f * pen.Scale, UiTokens.Ink, true);
            mesh.Begin();
            pen.To(19f, 18f);
            mesh.Stroke(9f * pen.Scale, UiTokens.Cream);
        }

        /// <summary>Turns points of the drawing board of 48 units into points of the mesh.</summary>
        private readonly struct Pen
        {
            public readonly float X, Y, Scale;
            private readonly ShapeMesh _mesh;
            private readonly float _cos, _sin, _tall;

            public Pen(ShapeMesh mesh, float x, float y, float size, float degrees, float tall = 1f)
            {
                _mesh = mesh;
                X = x;
                Y = y;
                Scale = size / Unit;
                _cos = (float)Math.Cos(degrees * Math.PI / 180.0);
                _sin = (float)Math.Sin(degrees * Math.PI / 180.0);
                _tall = tall;
            }

            public void To(float x, float y)
            {
                Turn(x, y, out float px, out float py);
                _mesh.To(px, py);
            }

            /// <summary>Draws a curve with one handle.</summary>
            public void Bend(float fromX, float fromY, float handleX, float handleY, float x, float y)
            {
                const float Share = 2f / 3f;
                Turn(fromX, fromY, out float ax, out float ay);
                Turn(handleX, handleY, out float hx, out float hy);
                Turn(x, y, out float bx, out float by);
                _mesh.Curve(ax, ay, ax + Share * (hx - ax), ay + Share * (hy - ay), bx + Share * (hx - bx), by + Share * (hy - by), bx, by);
            }

            private void Turn(float x, float y, out float px, out float py)
            {
                float dx = (x - Middle) * Scale;
                float dy = (y - Middle) * Scale * _tall;
                px = X + dx * _cos - dy * _sin;
                py = Y + dx * _sin + dy * _cos;
            }
        }
    }
}
