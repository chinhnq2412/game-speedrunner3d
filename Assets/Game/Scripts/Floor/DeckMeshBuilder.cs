using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Builds what carries the keys: the snow plane 0.16 m below their tops, piled snow wherever no key lies (the odd corners
    /// of the hall, around the Bank key, under the arches of the yard), the dark sides of the decks with their snow lip, and
    /// the banks of snow along the rails. All in world space; plain numbers, no engine calls.
    /// </summary>
    public sealed class DeckMeshBuilder
    {
        /// <summary>Height of the plane under the seams: lower than the middle of the lowest pressed cap, or it would show through it.</summary>
        public const float PlaneHeight = -0.16f;

        /// <summary>Height of the open ground beside a deck.</summary>
        public const float GroundHeight = -0.22f;

        private const float PlaneStep = 4f;

        // The indigo strip between two lanes reaches this far under the snow beside it, or the sky would show through the step.
        private const float SeamUnder = 0.25f;
        private const float Cell = 0.5f;
        private const float OutlineStep = 2f;
        private const float LipTop = -0.085f;
        private const float LipOut = 0.06f;
        private const float LowSide = 0.6f;

        // Snow that hangs over an edge: least length and how much longer it may be. On a gap, on the long side of an island, elsewhere.
        private static readonly Vector2 ShortHang = new Vector2(0.15f, 0.17f), LongHang = new Vector2(0.17f, 0.42f), LowHang = new Vector2(0.34f, 0f);
        private const float DripStep = 0.7f;

        // An island is a slab with a bevelled lower edge that stands in the powder on a violet foot (concepts 05 and 11): how wide and
        // long the foot is for an island of 1 m by 1 m, how far it goes into the snow, and its width at five heights.
        private const float SlabLow = -0.95f, SlabUnder = -1.07f, SlabBevel = 0.12f;
        private const float KeelWide = 0.36f, KeelLong = 0.20f, KeelTuck = 0.7f;
        private const int KeelSides = 12;
        private static readonly float[] KeelShape = { 1f, 0.90f, 0.68f, 0.40f };

        private const float RidgeTuck = 0.012f;
        private const float PileHeight = 0.045f;
        private const float PadLine = -KeyFloor.BankDepth - 0.045f;
        private const float KeyReach = 0.13f;
        private const float NeckStart = 29f;

        private static readonly float[] BankOut = { 0.04f, 0.42f, 0.95f, 1.55f, 2.3f };
        private static readonly float[] BankUp = { -0.17f, 0.22f, 0.46f, 0.26f, -0.3f };

        private readonly AreaSpace _space;
        private readonly KeyMap _map;
        private readonly PaletteData _palette;
        private readonly Color32 _snow;
        private readonly Color32 _indigo;
        private readonly Color32 _violet;

        /// <summary>Creates a builder.</summary>
        /// <param name="map">The numbered keys.</param>
        /// <param name="palette">Checked colours.</param>
        public DeckMeshBuilder(KeyMap map, PaletteData palette)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _palette = palette ?? throw new ArgumentNullException(nameof(palette));
            _space = map.Space;
            _snow = Painted(palette.Colour("snow"), true);
            _indigo = Painted(palette.Colour("skirt"), false);
            _violet = Painted(palette.Colour("violet"), false);
        }

        /// <summary>Builds the decks of one area.</summary>
        /// <param name="area">A built area.</param>
        /// <returns>The mesh in world space.</returns>
        public MeshLists<SurfaceVertex> Build(AreaId area)
        {
            var mesh = new MeshLists<SurfaceVertex>();
            AreaData data = _space.Data(area);
            Color32 shade = Painted(Hex.Parse(_palette.Group(data.palette).snowShade), true);
            foreach (Deck deck in DecksOf(area))
            {
                AddPlane(mesh, area, data, deck, shade);
                AddSides(mesh, area, data, deck, shade);
            }

            AddPiles(mesh, area, data, shade);
            return mesh;
        }

        internal static SurfaceVertex Vertex(Vector3 at, Vector3 normal, Color32 colour)
        {
            return new SurfaceVertex
            {
                Position = at,
                NormalX = Pack.Normal(normal.x),
                NormalY = Pack.Normal(normal.y),
                NormalZ = Pack.Normal(normal.z),
                Colour = colour
            };
        }

        private static Color32 Painted(Color32 colour, bool snow)
        {
            colour.a = snow ? (byte)255 : (byte)0;
            return colour;
        }

        private static Color32 Mixed(Color32 a, Color32 b, float share, bool snow)
        {
            return Painted(Hex.Mix(a, b, share), snow);
        }

        // ---------------------------------------------------------------- outlines

        // Rectangles in area coordinates; the hall is one round deck with a neck.
        private List<Deck> DecksOf(AreaId area)
        {
            AreaData data = _space.Data(area);
            var decks = new List<Deck>();
            if (area == AreaId.Hall)
            {
                float r = data.deck.radius;
                decks.Add(new Deck { Left = r, Right = -r, Near = data.deck.centre[1] - r, Far = data.deck.neckToY, Round = true });
                return decks;
            }

            if (data.islands != null && data.islands.Length > 0)
            {
                foreach (IslandData island in data.islands)
                {
                    float half = island.width / 2f;
                    decks.Add(new Deck { Left = island.u + half, Right = island.u - half, Near = island.m[0], Far = island.m[1], Depth = data.basinDepth });
                }

                return decks;
            }

            float far = _space.OpenLength(area) + (data.closedAt > 0f ? 1f : 0f);
            decks.Add(new Deck { Left = data.width / 2f, Right = -data.width / 2f, Near = 0f, Far = far, Banks = true });
            return decks;
        }

        // Clockwise from above, in area coordinates (x = right, y = along).
        private static List<Vector2> OutlineOf(AreaData data, in Deck deck)
        {
            var points = new List<Vector2>();
            if (deck.Round)
            {
                float r = data.deck.radius;
                float half = data.deck.neckHalfWidth;
                float cy = data.deck.centre[1];
                double open = Math.Asin(half / r);
                points.Add(new Vector2(-half, deck.Far));
                points.Add(new Vector2(half, deck.Far));
                int steps = (int)Math.Ceiling((2.0 * (Math.PI - open)) * r / OutlineStep);
                for (int i = 0; i <= steps; i++)
                {
                    double a = open + (2.0 * (Math.PI - open) * i / steps);
                    points.Add(new Vector2((float)(Math.Sin(a) * r), cy + (float)(Math.Cos(a) * r)));
                }

                return points;
            }

            var along = new List<float>();
            float step = (deck.Far - deck.Near) / (float)Math.Ceiling((deck.Far - deck.Near) / OutlineStep);
            for (float m = deck.Near; m < deck.Far - (step / 2f); m += step)
            {
                along.Add(m);
            }

            along.Add(deck.Far);
            foreach (float m in along)
            {
                points.Add(new Vector2(-deck.Left, m));
            }

            for (int i = along.Count - 1; i >= 0; i--)
            {
                points.Add(new Vector2(-deck.Right, along[i]));
            }

            return points;
        }

        private Vector3 World(AreaId area, float x, float along, float height)
        {
            _space.ToWorld(area, along, -x, out float wx, out float wy, out float wz);
            return new Vector3(wx, wy + height, wz);
        }

        // ---------------------------------------------------------------- plane under the seams

        private void AddPlane(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, in Deck deck, Color32 shade)
        {
            if (deck.Round)
            {
                AddRoundPlane(mesh, data, shade);
                return;
            }

            bool lanes = data.lanes != null && data.lanes.count > 0;
            int strips = lanes ? data.lanes.count : 1;
            float width = (deck.Left - deck.Right) / strips;
            float gap = lanes ? data.lanes.seam / 2f : 0f;
            for (int s = 0; s < strips; s++)
            {
                float x0 = -deck.Left + (s * width) + (s > 0 ? gap : 0f);
                float x1 = -deck.Left + ((s + 1) * width) - (s < strips - 1 ? gap : 0f);
                AddStrip(mesh, area, deck, x0, x1, PlaneHeight, Mixed(shade, _snow, 0.35f, true));
                if (s > 0)
                {
                    AddStrip(mesh, area, deck, x0 - (2f * gap) - SeamUnder, x0 + SeamUnder, PlaneHeight - 0.02f, _indigo);
                }
            }
        }

        private void AddStrip(MeshLists<SurfaceVertex> mesh, AreaId area, in Deck deck, float x0, float x1, float height, Color32 colour)
        {
            int rows = (int)Math.Ceiling((deck.Far - deck.Near) / PlaneStep);
            int first = mesh.Vertices.Count;
            for (int r = 0; r <= rows; r++)
            {
                // The ramp starts and ends on a row border of 2 m, and PlaneStep never steps over it by more than the plane is deep.
                float m = Math.Min(deck.Far, deck.Near + (r * PlaneStep));
                // Lit as level road, like the keys: see SR/KeyCap.
                mesh.Vertices.Add(Vertex(World(area, x0, m, height), Vector3.up, colour));
                mesh.Vertices.Add(Vertex(World(area, x1, m, height), Vector3.up, colour));
            }

            for (int r = 0; r < rows; r++)
            {
                int a = first + (2 * r);
                mesh.Quad(a, a + 2, a + 3, a + 1);
            }
        }

        private void AddRoundPlane(MeshLists<SurfaceVertex> mesh, AreaData data, Color32 shade)
        {
            Color32 colour = Mixed(shade, _snow, 0.35f, true);
            float cy = data.deck.centre[1];
            int centre = mesh.Vertices.Count;
            mesh.Vertices.Add(Vertex(new Vector3(0f, PlaneHeight, cy), Vector3.up, colour));
            const int Sides = 40;
            for (int i = 0; i < Sides; i++)
            {
                double a = Math.PI * 2.0 * i / Sides;
                float r = data.deck.radius - 0.02f;
                mesh.Vertices.Add(Vertex(new Vector3((float)(Math.Sin(a) * r), PlaneHeight, cy + (float)(Math.Cos(a) * r)), Vector3.up, colour));
            }

            for (int i = 0; i < Sides; i++)
            {
                mesh.Triangle(centre, centre + 1 + i, centre + 1 + ((i + 1) % Sides));
            }

            float half = data.deck.neckHalfWidth;
            int first = mesh.Vertices.Count;
            float from = NeckStart - 1f;
            mesh.Vertices.Add(Vertex(new Vector3(-half, PlaneHeight, from), Vector3.up, colour));
            mesh.Vertices.Add(Vertex(new Vector3(-half, PlaneHeight, data.deck.neckToY), Vector3.up, colour));
            mesh.Vertices.Add(Vertex(new Vector3(half, PlaneHeight, data.deck.neckToY), Vector3.up, colour));
            mesh.Vertices.Add(Vertex(new Vector3(half, PlaneHeight, from), Vector3.up, colour));
            mesh.Quad(first, first + 1, first + 2, first + 3);
        }

        // ---------------------------------------------------------------- sides, lip, banks

        private void AddSides(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, in Deck deck, Color32 shade)
        {
            List<Vector2> outline = OutlineOf(data, deck);
            bool island = deck.Depth > 0f;
            float bottom = island ? SlabLow : -LowSide;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 a = outline[i];
                Vector2 b = outline[(i + 1) % outline.Count];
                Vector2 step = b - a;
                float length = step.magnitude;
                if (length < 0.01f)
                {
                    continue;
                }

                var outward = new Vector3(-step.y / length, 0f, step.x / length);
                Vector3 from = World(area, a.x, a.y, 0f);
                Vector3 to = World(area, b.x, b.y, 0f);
                AddWall(mesh, from + (Vector3.up * LipTop), to + (Vector3.up * LipTop), from + (Vector3.up * bottom), to + (Vector3.up * bottom), outward);
                if (!island)
                {
                    AddLip(mesh, from, to, outward, LowHang, 1, shade);
                    continue;
                }

                // The two ends look into a gap. A runner has to see where the road stops, so their snow is short.
                AddLip(mesh, from, to, outward, Math.Abs(outward.z) > 0.5f ? ShortHang : LongHang, (int)Math.Ceiling(length / DripStep), shade);
                Vector2 underA = Inside(deck, a);
                Vector2 underB = Inside(deck, b);
                AddWall(mesh, from + (Vector3.up * bottom), to + (Vector3.up * bottom), World(area, underA.x, underA.y, SlabUnder),
                    World(area, underB.x, underB.y, SlabUnder), (outward + Vector3.down).normalized);
            }

            if (island)
            {
                AddUnderside(mesh, area, deck);
                AddKeel(mesh, area, deck);
            }

            if (deck.Banks || deck.Round)
            {
                AddBank(mesh, area, data, deck, outline, shade);
            }
        }

        private void AddWall(MeshLists<SurfaceVertex> mesh, Vector3 highA, Vector3 highB, Vector3 lowA, Vector3 lowB, Vector3 normal)
        {
            int first = mesh.Vertices.Count;
            mesh.Vertices.Add(Vertex(highB, normal, _indigo));
            mesh.Vertices.Add(Vertex(highA, normal, _indigo));
            mesh.Vertices.Add(Vertex(lowA, normal, _indigo));
            mesh.Vertices.Add(Vertex(lowB, normal, _indigo));
            mesh.Quad(first, first + 1, first + 2, first + 3);
        }

        private static Vector2 Inside(in Deck deck, Vector2 at)
        {
            return new Vector2(Mathf.Clamp(at.x, SlabBevel - deck.Left, -deck.Right - SlabBevel), Mathf.Clamp(at.y, deck.Near + SlabBevel, deck.Far - SlabBevel));
        }

        // Seen by a runner who lies in the powder beside the island.
        private void AddUnderside(MeshLists<SurfaceVertex> mesh, AreaId area, in Deck deck)
        {
            float x0 = SlabBevel - deck.Left;
            float x1 = -deck.Right - SlabBevel;
            float m0 = deck.Near + SlabBevel;
            float m1 = deck.Far - SlabBevel;
            int first = mesh.Vertices.Count;
            mesh.Vertices.Add(Vertex(World(area, x0, m0, SlabUnder), Vector3.down, _indigo));
            mesh.Vertices.Add(Vertex(World(area, x1, m0, SlabUnder), Vector3.down, _indigo));
            mesh.Vertices.Add(Vertex(World(area, x1, m1, SlabUnder), Vector3.down, _indigo));
            mesh.Vertices.Add(Vertex(World(area, x0, m1, SlabUnder), Vector3.down, _indigo));
            mesh.Quad(first, first + 1, first + 2, first + 3);
        }

        // The violet foot on which an island stands in the powder: a bowl that gets narrower downwards.
        private void AddKeel(MeshLists<SurfaceVertex> mesh, AreaId area, in Deck deck)
        {
            float middleX = -(deck.Left + deck.Right) / 2f;
            float middleM = (deck.Near + deck.Far) / 2f;
            float halfX = (deck.Left - deck.Right) * KeelWide;
            float halfM = (deck.Far - deck.Near) * KeelLong;
            float tall = deck.Depth + KeelTuck + SlabUnder;
            int first = mesh.Vertices.Count;
            for (int r = 0; r < KeelShape.Length; r++)
            {
                float share = r / (KeelShape.Length - 1f);
                float narrower = KeelShape[Math.Max(0, r - 1)] - KeelShape[Math.Min(KeelShape.Length - 1, r + 1)];
                float fall = narrower * halfX / (tall * (r == 0 || r == KeelShape.Length - 1 ? 1f : 2f) / (KeelShape.Length - 1f));
                for (int i = 0; i < KeelSides; i++)
                {
                    double turn = Math.PI * 2.0 * i / KeelSides;
                    float x = (float)Math.Sin(turn);
                    float m = (float)Math.Cos(turn);
                    Vector3 at = World(area, middleX + (x * halfX * KeelShape[r]), middleM + (m * halfM * KeelShape[r]), SlabUnder - (tall * share));
                    Vector3 normal = new Vector3(x / halfX, 0f, m / halfM).normalized + (Vector3.down * fall);
                    mesh.Vertices.Add(Vertex(at, normal.normalized, Mixed(_indigo, _violet, 0.35f + (0.65f * share), false)));
                }
            }

            for (int r = 0; r < KeelShape.Length - 1; r++)
            {
                for (int i = 0; i < KeelSides; i++)
                {
                    int a = first + (r * KeelSides) + i;
                    int b = first + (r * KeelSides) + ((i + 1) % KeelSides);
                    mesh.Quad(b, a, a + KeelSides, b + KeelSides);
                }
            }
        }

        // A band of snow that sticks to the side below the caps. On an island it hangs down unevenly, like drips.
        private void AddLip(MeshLists<SurfaceVertex> mesh, Vector3 a, Vector3 b, Vector3 outward, Vector2 hang, int pieces, Color32 shade)
        {
            Vector3 up = (Vector3.up * 0.8f) + (outward * 0.6f);
            Color32 under = Mixed(shade, _snow, 0.2f, true);

            // At the corners of an island the snow of two sides meets; at a round deck the pieces are so short that nobody sees it.
            Vector3 corner = pieces > 1 ? (b - a).normalized * LipOut : Vector3.zero;
            for (int i = 0; i <= pieces; i++)
            {
                Vector3 at = Vector3.Lerp(a, b, i / (float)pieces);
                Vector3 beside = at + (outward * LipOut) + (i == 0 ? -corner : i == pieces ? corner : Vector3.zero);
                int row = mesh.Vertices.Count;
                mesh.Vertices.Add(Vertex(at + (Vector3.up * LipTop), Vector3.up, _snow));
                mesh.Vertices.Add(Vertex(beside + (Vector3.up * (LipTop - 0.03f)), up, _snow));
                mesh.Vertices.Add(Vertex(beside + (Vector3.down * Hang(at, hang)), outward, under));
                if (i > 0)
                {
                    mesh.Quad(row - 3, row - 2, row + 1, row);
                    mesh.Quad(row + 1, row - 2, row - 1, row + 2);
                }
            }
        }

        // hang: how far the snow comes down at least, and how much longer a drip may be.
        private static float Hang(Vector3 at, Vector2 hang)
        {
            return hang.x + (hang.y * SnowShape.Step(0.35f, 0.9f, SnowShape.Value((at.x + at.z) * 1.1f, at.x - at.z, 41)));
        }

        // Low bank of ploughed snow outside the long sides. It covers the line where the deck meets the ground.
        private void AddBank(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, in Deck deck, List<Vector2> outline, Color32 shade)
        {
            int before = -1;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 at = outline[i];
                bool banked = deck.Round
                    ? at.y < NeckStart + 0.5f
                    : true;
                if (!banked)
                {
                    before = -1;
                    continue;
                }

                Vector2 outward = OutwardAt(data, deck, at);
                int row = mesh.Vertices.Count;
                float rise = BankStrength(data, deck, at);
                for (int c = 0; c < BankOut.Length; c++)
                {
                    mesh.Vertices.Add(BankVertex(area, at, outward, c, rise, shade));
                }

                bool turnsBack = !deck.Round && i > 0 && Math.Abs(outline[i - 1].x - at.x) > 1f;
                if (before >= 0 && !turnsBack)
                {
                    for (int c = 0; c < BankOut.Length - 1; c++)
                    {
                        mesh.Quad(before + c, before + c + 1, row + c + 1, row + c);
                    }
                }

                before = row;
            }
        }

        private SurfaceVertex BankVertex(AreaId area, Vector2 at, Vector2 outward, int column, float rise, Color32 shade)
        {
            Vector2 p = BankPoint(at, outward, BankOut[column]);
            float height = BankHeight(p, column, rise);
            const float D = 0.35f;
            float inner = column > 0 ? BankHeight(BankPoint(at, outward, BankOut[column - 1]), column - 1, rise) : height;
            float outer = column < BankOut.Length - 1 ? BankHeight(BankPoint(at, outward, BankOut[column + 1]), column + 1, rise) : height;
            float span = BankOut[Math.Min(BankOut.Length - 1, column + 1)] - BankOut[Math.Max(0, column - 1)];
            float fall = (inner - outer) / span;
            var along = new Vector2(-outward.y, outward.x);
            float roll = (BankHeight(p - (along * D), column, rise) - BankHeight(p + (along * D), column, rise)) / (2f * D);
            Vector3 normal = new Vector3((outward.x * fall) + (along.x * roll), 1f, (outward.y * fall) + (along.y * roll)).normalized;
            Color32 colour = Mixed(shade, _snow, 0.45f + (height * 1.2f), true);
            return Vertex(World(area, p.x, p.y, height), normal, colour);
        }

        private static Vector2 BankPoint(Vector2 at, Vector2 outward, float distance)
        {
            float wobble = 0.8f + (0.4f * SnowShape.Value(at.x * 0.35f, at.y * 0.35f, 53));
            return at + (outward * (distance * (distance < 0.1f ? 1f : wobble)));
        }

        private static float BankHeight(Vector2 p, int column, float rise)
        {
            float up = BankUp[column];
            float strength = (0.25f + (1.5f * SnowShape.Layers(p.x * 0.34f, p.y * 0.34f, 47))) * rise;
            return up <= 0f ? up : (up * strength) - ((1f - Math.Min(1f, strength)) * 0.12f);
        }

        // The bank runs out softly towards the gate of the hall and towards both ends of a straight deck.
        private static float BankStrength(AreaData data, in Deck deck, Vector2 at)
        {
            if (!deck.Round)
            {
                return SnowShape.Step(0f, 4f, Math.Min(at.y - deck.Near, deck.Far - at.y));
            }

            float neck = data.deck.neckHalfWidth;
            return at.y < data.deck.centre[1] ? 1f : SnowShape.Step(neck, neck + 6f, Math.Abs(at.x));
        }

        private static Vector2 OutwardAt(AreaData data, in Deck deck, Vector2 at)
        {
            if (!deck.Round)
            {
                return new Vector2(at.x < 0f ? -1f : 1f, 0f);
            }

            Vector2 away = at - new Vector2(data.deck.centre[0], data.deck.centre[1]);
            return away.normalized;
        }

        // ---------------------------------------------------------------- piles where no key lies

        private void AddPiles(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, Color32 shade)
        {
            if (data.islands != null && data.islands.Length > 0)
            {
                return;
            }

            Deck deck = DecksOf(area)[0];
            var grid = new CoverGrid(data, _map.KeysOf(area), _map.CountOf(area), deck);
            var numbers = new int[(grid.Columns + 1) * (grid.Rows + 1)];
            for (int r = 0; r < grid.Rows; r++)
            {
                for (int c = 0; c < grid.Columns; c++)
                {
                    if (!grid.IsFree(c, r))
                    {
                        continue;
                    }

                    int a = PileVertex(mesh, area, data, grid, numbers, c, r, shade);
                    int b = PileVertex(mesh, area, data, grid, numbers, c, r + 1, shade);
                    int d = PileVertex(mesh, area, data, grid, numbers, c + 1, r + 1, shade);
                    int e = PileVertex(mesh, area, data, grid, numbers, c + 1, r, shade);
                    mesh.Quad(a, b, d, e);
                }
            }
        }

        private int PileVertex(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, CoverGrid grid, int[] numbers, int column, int row, Color32 shade)
        {
            int at = (row * (grid.Columns + 1)) + column;
            if (numbers[at] > 0)
            {
                return numbers[at] - 1;
            }

            Vector2 p = grid.Corner(column, row);
            float height = PileHeightAt(data, grid, column, row, p);
            float x0 = PileHeightAt(data, grid, column - 1, row, p + (Vector2.left * Cell));
            float x1 = PileHeightAt(data, grid, column + 1, row, p + (Vector2.right * Cell));
            float z0 = PileHeightAt(data, grid, column, row - 1, p + (Vector2.down * Cell));
            float z1 = PileHeightAt(data, grid, column, row + 1, p + (Vector2.up * Cell));
            Vector3 normal = SnowShape.Up(x0 - x1, z0 - z1, 2f * Cell);
            Color32 colour = Mixed(shade, _snow, 0.6f + (height * 6f), true);
            mesh.Vertices.Add(Vertex(World(area, p.x, p.y, height), normal, colour));
            numbers[at] = mesh.Vertices.Count;
            return mesh.Vertices.Count - 1;
        }

        // Beside a key the pile meets the ridge of its seam; one cell further in it is a few centimetres higher.
        private static float PileHeightAt(AreaData data, CoverGrid grid, int column, int row, Vector2 p)
        {
            float ridge = SnowShape.Ridge(p.x, p.y) - RidgeTuck;
            float height = grid.TouchesKey(column, row) ? ridge : ridge + (PileHeight * (0.5f + SnowShape.Value(p.x * 0.7f, p.y * 0.7f, 61)));
            if (data.bank != null && data.bank.diameter > 0f)
            {
                float beside = Vector2.Distance(p, new Vector2(-data.bank.u, data.bank.m)) - (data.bank.diameter / 2f);

                // The pad sinks while the runner stands on it, and still has to lie on top of the snow then.
                height = SnowShape.Lerp(PadLine, height, SnowShape.Step(0.1f, 0.8f, beside));
            }

            return height;
        }

        private struct Deck
        {
            public float Left;
            public float Right;
            public float Near;
            public float Far;
            public float Depth;
            public bool Banks;
            public bool Round;
        }

        // Which squares of half a metre are covered by a key and its seam.
        private sealed class CoverGrid
        {
            private readonly bool[] _covered;
            private readonly AreaData _data;
            private readonly Deck _deck;

            public CoverGrid(AreaData data, KeyData keys, int count, in Deck deck)
            {
                _data = data;
                _deck = deck;
                Columns = (int)Math.Round((deck.Left - deck.Right) / Cell);
                Rows = (int)Math.Round((deck.Far - deck.Near) / Cell);
                _covered = new bool[Columns * Rows];
                for (int k = 0; k < count; k++)
                {
                    Cover(keys, k);
                }
            }

            public int Columns { get; }

            public int Rows { get; }

            public bool IsFree(int column, int row)
            {
                return Inside(column, row) && !_covered[(row * Columns) + column];
            }

            public bool TouchesKey(int column, int row)
            {
                return IsCovered(column, row) || IsCovered(column - 1, row) || IsCovered(column, row - 1) || IsCovered(column - 1, row - 1);
            }

            // Corners outside the round deck are pulled back to its edge.
            public Vector2 Corner(int column, int row)
            {
                var p = new Vector2(-_deck.Left + (column * Cell), _deck.Near + (row * Cell));
                if (!_deck.Round || (p.y > _data.deck.centre[1] && Math.Abs(p.x) <= _data.deck.neckHalfWidth))
                {
                    return p;
                }

                var centre = new Vector2(_data.deck.centre[0], _data.deck.centre[1]);
                Vector2 away = p - centre;
                float r = away.magnitude;
                return r > _data.deck.radius ? centre + (away * (_data.deck.radius / r)) : p;
            }

            private bool IsCovered(int column, int row)
            {
                return column >= 0 && row >= 0 && column < Columns && row < Rows && _covered[(row * Columns) + column];
            }

            private bool Inside(int column, int row)
            {
                if (column < 0 || row < 0 || column >= Columns || row >= Rows)
                {
                    return false;
                }

                if (!_deck.Round)
                {
                    return true;
                }

                float x = -_deck.Left + ((column + 0.5f) * Cell);
                float y = _deck.Near + ((row + 0.5f) * Cell);
                float r = Vector2.Distance(new Vector2(x, y), new Vector2(_data.deck.centre[0], _data.deck.centre[1]));
                return r < _data.deck.radius || (y > _data.deck.centre[1] && Math.Abs(x) < _data.deck.neckHalfWidth);
            }

            private void Cover(KeyData keys, int k)
            {
                bool round = keys.kind[k] == KeyKind.Bank;
                float reach = Math.Max(keys.halfM[k], keys.halfU[k]) * 1.45f;
                int c0 = Math.Max(0, (int)((-keys.u[k] - reach + _deck.Left) / Cell));
                int c1 = Math.Min(Columns - 1, (int)((-keys.u[k] + reach + _deck.Left) / Cell));
                int r0 = Math.Max(0, (int)((keys.m[k] - reach - _deck.Near) / Cell));
                int r1 = Math.Min(Rows - 1, (int)((keys.m[k] + reach - _deck.Near) / Cell));
                for (int r = r0; r <= r1; r++)
                {
                    for (int c = c0; c <= c1; c++)
                    {
                        float x = -_deck.Left + ((c + 0.5f) * Cell);
                        float y = _deck.Near + ((r + 0.5f) * Cell);
                        _covered[(r * Columns) + c] |= round
                            ? Vector2.Distance(new Vector2(x, y), new Vector2(-keys.u[k], keys.m[k])) < keys.halfM[k] - (Cell * 0.8f)
                            : IsUnder(keys, k, x, y);
                    }
                }
            }

            private bool IsUnder(KeyData keys, int k, float x, float y)
            {
                float across = x + keys.u[k];
                float along = y - keys.m[k];
                if (keys.bend[k] > 0f)
                {
                    float cx = x - _data.deck.centre[0];
                    float cy = y - _data.deck.centre[1];
                    double turn = Math.Atan2(cx, cy) - Math.Atan2(-keys.u[k] - _data.deck.centre[0], keys.m[k] - _data.deck.centre[1]);
                    turn -= Math.Round(turn / (Math.PI * 2.0)) * Math.PI * 2.0;
                    across = (float)(turn * keys.bend[k]);
                    along = (float)Math.Sqrt((cx * cx) + (cy * cy)) - keys.bend[k];
                }

                return Math.Abs(across) < keys.halfU[k] + KeyReach && Math.Abs(along) < keys.halfM[k] + KeyReach;
            }
        }
    }
}
