using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Writes the pieces of all trails as solid triangles into fixed arrays. Puffs, bubbles, lamps and stars face the camera, planes and tape
    /// turn in the air, the ribbon hangs from piece to piece. No engine calls.
    /// </summary>
    public sealed class TrailMesh
    {
        // Diameters or lengths in metres, in the order of the shop, and of the star at the end.
        private static readonly float[] Sizes = { 0f, 0.34f, 0.36f, 0.5f, 0.52f, 0.46f, 0.5f };
        private const float StarSize = 0.36f, BurstSize = 0.5f;

        private const float GrowTime = 0.08f, StarShrinks = 0.4f;
        private const float FreezesFrom = 0.45f;
        private const float StringWidth = 0.05f, StringBehind = 0.05f;

        // The ribbon: its cream edges as a share of its width, its slant, and pieces from teal to violet.
        private const float RibbonEdge = 0.15f, RibbonSlant = 35f;
        private const int RibbonRun = 9;

        // Every so many pieces of the ribbon one ends as a star, for all of them are one band.
        private const int RibbonStars = 3;

        private readonly TrailShapes _shapes;
        private readonly SurfaceVertex[] _vertices;
        private Vector3 _camera;

        /// <summary>Creates the arrays.</summary>
        /// <param name="shapes">The shapes of all trails.</param>
        public TrailMesh(TrailShapes shapes)
        {
            _shapes = shapes ?? throw new ArgumentNullException(nameof(shapes));
            int most = 0;
            foreach (TrailShape shape in shapes.All())
            {
                most = Math.Max(most, shape.Points.Length);
            }

            // Room for every piece as the largest shape, with the string of a lamp.
            _vertices = new SurfaceVertex[TrailPieces.Capacity * (most + 6)];
        }

        /// <summary>Corners, three for each triangle.</summary>
        public SurfaceVertex[] Vertices => _vertices;

        /// <summary>Corners that the last <see cref="Write"/> made.</summary>
        public int Count { get; private set; }

        /// <summary>Triangle corners for the whole array: each vertex is used once.</summary>
        /// <returns>The numbers 0, 1, 2 and so on.</returns>
        public ushort[] Indices()
        {
            var indices = new ushort[_vertices.Length];
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = (ushort)i;
            }

            return indices;
        }

        /// <summary>Writes all pieces.</summary>
        /// <param name="pieces">The pieces.</param>
        /// <param name="camera">World point of the camera.</param>
        public void Write(TrailPieces pieces, Vector3 camera)
        {
            Count = 0;
            _camera = camera;
            for (int i = 0; i < pieces.Count; i++)
            {
                ref readonly TrailPiece piece = ref pieces.At(i);
                if (piece.IsStar)
                {
                    WriteStar(piece);
                    continue;
                }

                float size = Sizes[(int)piece.Kind] * piece.Size * Math.Min(1f, 0.25f + (piece.Age / GrowTime));
                float share = piece.Age / piece.Life;
                switch (piece.Kind)
                {
                    case TrailKind.ChalkDust:
                        Card(_shapes.Puff, piece.Place, size * (0.75f + (0.4f * share)), 360f * piece.Seed);
                        break;
                    case TrailKind.SoapBubbles:
                        Card(share < FreezesFrom ? _shapes.Bubble : _shapes.FrozenBubble, piece.Place, size * (0.7f + (0.45f * share)), 0f);
                        break;
                    case TrailKind.PaperPlanes:
                        WritePlane(piece, size, share);
                        break;
                    case TrailKind.TickerTape:
                        WriteTape(piece, size);
                        break;
                    case TrailKind.AuroraRibbon:
                        if (pieces.TryBefore(piece, out TrailPiece older))
                        {
                            WriteRibbon(piece, older);
                        }

                        break;
                    default:
                        if (pieces.TryBefore(piece, out TrailPiece before))
                        {
                            WriteString(piece.Place, before.Place);
                        }

                        Card(_shapes.Lamp, piece.Place, size, 30f * (piece.Seed - 0.5f));
                        break;
                }
            }
        }

        private void WriteStar(in TrailPiece piece)
        {
            if (piece.Kind == TrailKind.AuroraRibbon && piece.Serial % RibbonStars != 0)
            {
                return;
            }

            bool burst = piece.Kind == TrailKind.SoapBubbles;
            float over = piece.Star01;
            float size = (burst ? BurstSize * (0.8f + (0.4f * over)) : StarSize) * piece.Size * Math.Min(1f, (1f - over) / StarShrinks);
            Card(burst ? _shapes.Burst : _shapes.FrostStar, piece.Place, size, 60f * piece.Seed);
        }

        // A flat shape that looks at the camera.
        private void Card(TrailShape shape, Vector3 place, float size, float degrees)
        {
            Facing(place, out Vector3 right, out Vector3 up, out Vector3 away);
            float turn = degrees * Mathf.PI / 180f;
            float cos = (float)Math.Cos(turn);
            float sin = (float)Math.Sin(turn);
            Copy(shape, place, ((right * cos) + (up * sin)) * size, ((up * cos) - (right * sin)) * size, away * size);
        }

        // It flies nose first with its runner, banks away from him and dips before it lands.
        private void WritePlane(in TrailPiece piece, float size, float share)
        {
            Vector3 right = piece.Right;
            Vector3 ahead = Vector3.Cross(right, Vector3.up);
            float dip = (35f - (75f * Math.Min(1f, share * 1.15f))) * Mathf.PI / 180f;
            Vector3 nose = (ahead * (float)Math.Cos(dip)) + (Vector3.up * (float)Math.Sin(dip));
            Vector3 up = Vector3.Cross(nose, right);
            float bank = -Math.Sign(piece.Aside) * 0.45f * (float)Math.Sin(share * Mathf.PI);
            Vector3 wing = (right * (float)Math.Cos(bank)) + (up * (float)Math.Sin(bank));
            Copy(_shapes.Plane, piece.Place, wing * size, Vector3.Cross(nose, wing) * size, nose * size);
        }

        private void WriteTape(in TrailPiece piece, float size)
        {
            float heading = (piece.Seed * 6.28f) + (2.2f * piece.Age);
            float roll = (piece.Seed * 11f) + (9f * piece.Age);
            Vector3 along = new Vector3((float)Math.Cos(heading), 0.35f * (float)Math.Sin(roll * 0.5f), (float)Math.Sin(heading)).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, along).normalized;
            Vector3 top = Vector3.Cross(along, side);
            Vector3 up = (top * (float)Math.Cos(roll)) + (side * (float)Math.Sin(roll));
            Copy(piece.Serial % 2 == 0 ? _shapes.TealTape : _shapes.PlumTape, piece.Place, along * size, up * size, Vector3.Cross(along, up) * size);
        }

        // The band leans, so that it is broad for a camera behind the runner; its colour runs from teal to violet and back.
        private void WriteRibbon(in TrailPiece piece, in TrailPiece before)
        {
            float half = 0.5f * Sizes[(int)TrailKind.AuroraRibbon] * piece.Size;
            Vector3 from = piece.Place;
            Vector3 to = before.Place;
            Vector3 fromWide = Slant(piece) * half;
            Vector3 toWide = Slant(before) * half;
            float inner = 1f - (2f * RibbonEdge);
            Color32 body = Mixed(TrailShapes.Teal, _shapes.Violet, Math.Abs((piece.Serial % (2 * RibbonRun)) - RibbonRun) / (float)RibbonRun);
            Quad(from + fromWide, from + (fromWide * inner), to + toWide, to + (toWide * inner), _shapes.Cream);
            Quad(from + (fromWide * inner), from - (fromWide * inner), to + (toWide * inner), to - (toWide * inner), body);
            Quad(from - (fromWide * inner), from - fromWide, to - (toWide * inner), to - toWide, _shapes.Cream);
        }

        private static Vector3 Slant(in TrailPiece piece)
        {
            float turn = (RibbonSlant + (28f * (float)Math.Sin((0.5f * piece.Serial) + (3f * piece.Age)))) * Mathf.PI / 180f;
            return (piece.Right * (float)Math.Cos(turn)) + (Vector3.up * (float)Math.Sin(turn));
        }

        // Behind the lamps that hang on it.
        private void WriteString(Vector3 from, Vector3 to)
        {
            Facing(0.5f * (from + to), out _, out _, out Vector3 away);
            Vector3 across = Vector3.Cross(to - from, away);
            if (across.sqrMagnitude < 1e-6f)
            {
                return;
            }

            across = across.normalized * (0.5f * StringWidth);
            from += away * StringBehind;
            to += away * StringBehind;
            Quad(from + across, from - across, to + across, to - across, _shapes.Ink);
        }

        // From a strip of two points to the next one.
        private void Quad(Vector3 a, Vector3 b, Vector3 nextA, Vector3 nextB, Color32 colour)
        {
            Side(a, nextA, b, colour);
            Side(b, nextA, nextB, colour);
        }

        // With its front to the camera. A band is twisted, so its two triangles can look to different sides.
        private void Side(Vector3 a, Vector3 b, Vector3 c, Color32 colour)
        {
            bool turned = Vector3.Dot(Vector3.Cross(b - a, c - a), _camera - a) < 0f;
            Corner(a, colour);
            Corner(turned ? c : b, colour);
            Corner(turned ? b : c, colour);
        }

        private void Facing(Vector3 place, out Vector3 right, out Vector3 up, out Vector3 away)
        {
            away = (place - _camera).normalized;
            right = Vector3.Cross(Vector3.up, away);
            right = right.sqrMagnitude < 1e-4f ? Vector3.right : right.normalized;
            up = Vector3.Cross(away, right);
        }

        private void Copy(TrailShape shape, Vector3 place, Vector3 x, Vector3 y, Vector3 z)
        {
            for (int i = 0; i < shape.Points.Length; i++)
            {
                Vector3 point = shape.Points[i];
                Corner(place + (x * point.x) + (y * point.y) + (z * point.z), shape.Colours[i]);
            }
        }

        private void Corner(Vector3 place, Color32 colour)
        {
            _vertices[Count++] = new SurfaceVertex { Position = place, NormalY = sbyte.MaxValue, Colour = colour };
        }

        private static Color32 Mixed(Color32 a, Color32 b, float share)
        {
            return new Color32(Mixed(a.r, b.r, share), Mixed(a.g, b.g, share), Mixed(a.b, b.b, share), 0);
        }

        private static byte Mixed(byte a, byte b, float share)
        {
            return (byte)Math.Round(a + ((b - a) * share));
        }
    }
}
