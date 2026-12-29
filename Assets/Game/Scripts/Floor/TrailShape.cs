using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// A small model of flat coloured faces, one metre in size, from which the pieces of a trail are copied. X points to the right, Y up and Z
    /// away from the viewer. Every triangle turns its front to the viewer, or has a second one on its back. No engine calls.
    /// </summary>
    public sealed class TrailShape
    {
        private readonly List<Vector3> _points = new List<Vector3>();
        private readonly List<Color32> _colours = new List<Color32>();

        /// <summary>Corners, three for each triangle.</summary>
        public Vector3[] Points { get; private set; } = Array.Empty<Vector3>();

        /// <summary>Colour of each corner. Alpha 0: the material shows it as it is, without light and shade.</summary>
        public Color32[] Colours { get; private set; } = Array.Empty<Color32>();

        /// <summary>Ends the drawing.</summary>
        /// <returns>This shape.</returns>
        public TrailShape Done()
        {
            Points = _points.ToArray();
            Colours = _colours.ToArray();
            return this;
        }

        /// <summary>Draws a triangle that faces the viewer.</summary>
        /// <param name="a">First corner.</param>
        /// <param name="b">Second corner.</param>
        /// <param name="c">Third corner.</param>
        /// <param name="colour">Colour.</param>
        public void Face(Vector3 a, Vector3 b, Vector3 c, Color32 colour)
        {
            bool turned = Vector3.Cross(b - a, c - a).z > 0f;
            Add(a, turned ? c : b, turned ? b : c, colour);
        }

        /// <summary>Draws a triangle that is seen from both sides, like a sheet of paper.</summary>
        /// <param name="a">First corner.</param>
        /// <param name="b">Second corner.</param>
        /// <param name="c">Third corner.</param>
        /// <param name="up">Where its front looks.</param>
        /// <param name="front">Colour of the front.</param>
        /// <param name="back">Colour of the back.</param>
        public void Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 up, Color32 front, Color32 back)
        {
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), up) < 0f;
            Add(a, turned ? c : b, turned ? b : c, front);
            Add(a, turned ? b : c, turned ? c : b, back);
        }

        /// <summary>Draws a filled circle.</summary>
        /// <param name="sides">Number of corners.</param>
        /// <param name="radius">Radius.</param>
        /// <param name="colour">Colour.</param>
        public void Disc(int sides, float radius, Color32 colour)
        {
            for (int i = 0; i < sides; i++)
            {
                Face(Vector3.zero, On(i, sides, radius), On(i + 1, sides, radius), colour);
            }
        }

        /// <summary>Draws a ring.</summary>
        /// <param name="sides">Number of corners.</param>
        /// <param name="inner">Inner radius.</param>
        /// <param name="outer">Outer radius.</param>
        /// <param name="colour">Colour.</param>
        /// <param name="dent">Outer radius of every second corner, for the lumpy rim of a puff; 0 keeps it round.</param>
        public void Ring(int sides, float inner, float outer, Color32 colour, float dent = 0f)
        {
            for (int i = 0; i < sides; i++)
            {
                Vector3 from = On(i, sides, dent > 0f && i % 2 == 1 ? dent : outer);
                Vector3 to = On(i + 1, sides, dent > 0f && i % 2 == 0 ? dent : outer);
                Face(On(i, sides, inner), from, to, colour);
                Face(On(i, sides, inner), to, On(i + 1, sides, inner), colour);
            }
        }

        /// <summary>Draws a stroke with blunt ends.</summary>
        /// <param name="middle">Its middle.</param>
        /// <param name="degrees">Its turn; 0 lies level.</param>
        /// <param name="length">Length.</param>
        /// <param name="width">Width.</param>
        /// <param name="colour">Colour.</param>
        public void Stroke(Vector3 middle, float degrees, float length, float width, Color32 colour)
        {
            float turn = degrees * Mathf.PI / 180f;
            Vector3 along = new Vector3((float)Math.Cos(turn), (float)Math.Sin(turn), 0f) * (0.5f * length);
            Vector3 across = new Vector3(-(float)Math.Sin(turn), (float)Math.Cos(turn), 0f) * (0.5f * width);
            Vector3 near = along * Math.Max(0f, 1f - (width / length));
            Face(middle - along, middle - near + across, middle - near - across, colour);
            Face(middle - near + across, middle + near + across, middle + near - across, colour);
            Face(middle - near + across, middle + near - across, middle - near - across, colour);
            Face(middle + near + across, middle + along, middle + near - across, colour);
        }

        /// <summary>Draws a frost star: six strokes from one middle, cream with a violet rim that lies behind them.</summary>
        /// <param name="middle">Its middle.</param>
        /// <param name="size">Its size.</param>
        /// <param name="cream">Colour of the strokes.</param>
        /// <param name="rim">Colour of the rim, or null for none.</param>
        public void Star(Vector3 middle, float size, Color32 cream, Color32? rim)
        {
            for (int i = 0; i < 3; i++)
            {
                float turn = 30f + (60f * i);
                if (rim.HasValue)
                {
                    Stroke(middle + (Vector3.forward * RimBehind), turn, size, 0.3f * size, rim.Value);
                }

                Stroke(middle, turn, 0.84f * size, 0.14f * size, cream);
            }
        }

        private const float RimBehind = 0.05f;

        private static Vector3 On(int corner, int sides, float radius)
        {
            double turn = 2.0 * Math.PI * (corner % sides) / sides;
            return new Vector3(radius * (float)Math.Sin(turn), radius * (float)Math.Cos(turn), 0f);
        }

        private void Add(Vector3 a, Vector3 b, Vector3 c, Color32 colour)
        {
            _points.Add(a);
            _points.Add(b);
            _points.Add(c);
            for (int i = 0; i < 3; i++)
            {
                _colours.Add(colour);
            }
        }
    }

    /// <summary>
    /// The shapes of the six trails and of the frost star in the colours of ART_DIRECTION.md section 3. Each has a body that is seen on snow
    /// and a cream part that is seen on the keys.
    /// </summary>
    public sealed class TrailShapes
    {
        /// <summary>Colours that only the trails have (sRGB); the others come from the palette.</summary>
        public static readonly Color32 Berry = new Color32(0xC2, 0x38, 0x9A, 0), PaperBlue = new Color32(0x2F, 0x5F, 0xC4, 0),
            Teal = new Color32(0x0E, 0x6F, 0x78, 0), Plum = new Color32(0x7A, 0x2E, 0x8E, 0);

        /// <summary>Creates the shapes.</summary>
        /// <param name="palette">All colours.</param>
        public TrailShapes(PaletteData palette)
        {
            Cream = Plain(palette.Colour("cream"));
            Violet = Plain(palette.Colour("violet"));
            Amber = Plain(palette.Colour("amber"));
            Ink = Plain(palette.Colour("ink"));
            Puff = MakePuff();
            Bubble = MakeBubble(false);
            FrozenBubble = MakeBubble(true);
            Plane = MakePlane();
            TealTape = MakeTape(Teal);
            PlumTape = MakeTape(Plum);
            Lamp = MakeLamp();
            var star = new TrailShape();
            star.Star(Vector3.zero, 1f, Cream, Violet);
            FrostStar = star.Done();
            var burst = new TrailShape();
            burst.Star(new Vector3(-0.38f, -0.2f, 0f), 0.52f, Cream, Violet);
            burst.Star(new Vector3(0.4f, -0.12f, 0f), 0.46f, Cream, Violet);
            burst.Star(new Vector3(0.02f, 0.42f, 0f), 0.56f, Cream, Violet);
            Burst = burst.Done();
        }

        /// <summary>Colours of the palette as the shapes use them.</summary>
        public Color32 Cream { get; }

        /// <summary>The violet of the bubbles and the ribbon.</summary>
        public Color32 Violet { get; }

        /// <summary>The light of a lamp.</summary>
        public Color32 Amber { get; }

        /// <summary>The dark band of a lamp and its string.</summary>
        public Color32 Ink { get; }

        /// <summary>A puff of chalk.</summary>
        public TrailShape Puff { get; }

        /// <summary>A soap bubble.</summary>
        public TrailShape Bubble { get; }

        /// <summary>A soap bubble with frost in it.</summary>
        public TrailShape FrozenBubble { get; }

        /// <summary>A paper plane whose nose points along Z, away from the viewer.</summary>
        public TrailShape Plane { get; }

        /// <summary>A strip of tape along X.</summary>
        public TrailShape TealTape { get; }

        /// <summary>A strip of tape in the other colour.</summary>
        public TrailShape PlumTape { get; }

        /// <summary>A street lamp.</summary>
        public TrailShape Lamp { get; }

        /// <summary>The end of every piece.</summary>
        public TrailShape FrostStar { get; }

        /// <summary>The end of a bubble: three frost stars.</summary>
        public TrailShape Burst { get; }

        /// <summary>All of them.</summary>
        /// <returns>The shapes, for tests and to reserve room.</returns>
        public TrailShape[] All()
        {
            return new[] { Puff, Bubble, FrozenBubble, Plane, TealTape, PlumTape, Lamp, FrostStar, Burst };
        }

        private static Color32 Plain(Color32 colour)
        {
            colour.a = 0;
            return colour;
        }

        private TrailShape MakePuff()
        {
            var shape = new TrailShape();
            shape.Disc(10, 0.24f, Cream);
            shape.Ring(10, 0.24f, 0.5f, Berry, 0.43f);
            return shape.Done();
        }

        private TrailShape MakeBubble(bool frozen)
        {
            var shape = new TrailShape();
            shape.Ring(12, 0.4f, 0.5f, Violet);
            shape.Ring(12, 0.35f, 0.4f, Cream);
            if (frozen)
            {
                shape.Star(Vector3.zero, 0.62f, Cream, null);
            }
            else
            {
                shape.Stroke(new Vector3(-0.15f, 0.17f, 0f), 45f, 0.2f, 0.08f, Cream);
            }

            return shape.Done();
        }

        private TrailShape MakePlane()
        {
            var shape = new TrailShape();
            var nose = new Vector3(0f, 0f, 0.5f);
            var keel = new Vector3(0f, -0.16f, -0.42f);
            for (int side = -1; side <= 1; side += 2)
            {
                var crease = new Vector3(0.05f * side, 0.03f, -0.45f);
                var fold = new Vector3(0.28f * side, 0.09f, -0.48f);
                var tip = new Vector3(0.42f * side, 0.12f, -0.5f);
                shape.Sheet(nose, crease, fold, Vector3.up, Cream, PaperBlue);
                shape.Sheet(nose, fold, tip, Vector3.up, PaperBlue, PaperBlue);
                shape.Sheet(nose, crease, keel, Vector3.right * side, PaperBlue, PaperBlue);
            }

            return shape.Done();
        }

        // It turns once about its own length, so its cream back shows on a part of it from every side.
        private TrailShape MakeTape(Color32 colour)
        {
            const int Parts = 7;
            const float Half = 0.11f;
            var shape = new TrailShape();
            for (int i = 0; i < Parts; i++)
            {
                Edge(i / (float)Parts, Half, out Vector3 low, out Vector3 high, out Vector3 up);
                Edge((i + 1) / (float)Parts, Half, out Vector3 lowNext, out Vector3 highNext, out Vector3 upNext);
                shape.Sheet(low, high, highNext, up + upNext, colour, Cream);
                shape.Sheet(low, highNext, lowNext, up + upNext, colour, Cream);
            }

            return shape.Done();
        }

        private static void Edge(float share, float half, out Vector3 low, out Vector3 high, out Vector3 up)
        {
            double turn = 2.0 * Math.PI * share;
            var middle = new Vector3(share - 0.5f, 0.09f * (float)Math.Sin(turn), 0f);
            var across = new Vector3(0f, (float)Math.Cos(turn), (float)Math.Sin(turn));
            low = middle - (across * half);
            high = middle + (across * half);
            up = new Vector3(0f, -(float)Math.Sin(turn), (float)Math.Cos(turn));
        }

        private TrailShape MakeLamp()
        {
            var shape = new TrailShape();
            shape.Disc(6, 0.13f, Cream);
            shape.Ring(6, 0.13f, 0.34f, Amber);
            shape.Ring(6, 0.34f, 0.5f, Ink);
            return shape.Done();
        }
    }
}
