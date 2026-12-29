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
    /// the banks of snow along the rails. The zones that are made of parts have a builder of their own, <see cref="PartDeckBuilder"/>.
    /// All in world space; plain numbers, no engine calls.
    /// </summary>
    public sealed class DeckMeshBuilder
    {
        /// <summary>Height of the plane under the seams: lower than the middle of the lowest pressed cap, or it would show through it.</summary>
        public const float PlaneHeight = -0.16f;

        /// <summary>Height of the open ground beside a deck.</summary>
        public const float GroundHeight = -0.22f;

        /// <summary>Metres along the road from one line of the plane to the next.</summary>
        internal const float PlaneStep = 4f;

        /// <summary>The indigo strip between two lanes reaches this far under the snow beside it, or the sky would show through the step.</summary>
        internal const float SeamUnder = 0.25f;

        private const float OutlineStep = 2f;

        // An island is a slab with a bevelled lower edge that stands in the powder on a violet foot (concepts 05 and 11): how wide and
        // long the foot is for an island of 1 m by 1 m, how far it goes into the snow, and its width at five heights.
        private const float SlabUnder = -1.07f, SlabBevel = 0.12f;
        private const float KeelWide = 0.36f, KeelLong = 0.20f, KeelTuck = 0.7f;
        private const int KeelSides = 12;
        private static readonly float[] KeelShape = { 1f, 0.90f, 0.68f, 0.40f };

        private const float NeckStart = 29f;

        private readonly AreaSpace _space;
        private readonly DeckFaces _faces;
        private readonly SnowPiles _piles;
        private readonly PartDeckBuilder _parts;
        private readonly Color32 _violet;

        /// <summary>Creates a builder.</summary>
        /// <param name="map">The numbered keys.</param>
        /// <param name="palette">Checked colours.</param>
        public DeckMeshBuilder(KeyMap map, PaletteData palette)
        {
            _space = map == null ? throw new ArgumentNullException(nameof(map)) : map.Space;
            _faces = new DeckFaces(_space, palette ?? throw new ArgumentNullException(nameof(palette)));
            _piles = new SnowPiles(map, _faces);
            _parts = new PartDeckBuilder(_space, _faces, _piles);
            _violet = DeckFaces.Painted(palette.Colour("violet"), false);
        }

        /// <summary>
        /// Number of meshes for one area. A long zone of parts is cut into pieces of about 100 m, so that what lies behind the runner can leave
        /// the picture; every other area is one piece.
        /// </summary>
        /// <param name="area">A built area.</param>
        /// <returns>1 or more.</returns>
        public int PiecesOf(AreaId area)
        {
            AreaData data = _space.Data(area);
            return AreaParts.Has(data) ? PartDeckBuilder.CutsOf(data).Count - 1 : 1;
        }

        /// <summary>Builds the decks of one area.</summary>
        /// <param name="area">A built area.</param>
        /// <param name="piece">0 to <see cref="PiecesOf"/> - 1.</param>
        /// <returns>The mesh in world space.</returns>
        public MeshLists<SurfaceVertex> Build(AreaId area, int piece = 0)
        {
            var mesh = new MeshLists<SurfaceVertex>();
            AreaData data = _space.Data(area);
            if (AreaParts.Has(data))
            {
                _parts.Build(mesh, area, piece);
                return mesh;
            }

            Color32 shade = _faces.ShadeOf(data.palette);
            foreach (Deck deck in DecksOf(area))
            {
                AddPlane(mesh, area, data, deck, shade);
                AddSides(mesh, area, data, deck, shade);
            }

            if (data.islands == null || data.islands.Length == 0)
            {
                Deck whole = DecksOf(area)[0];
                _piles.Add(mesh, area, whole, whole.Near, whole.Far, shade);
            }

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

            bool hangs = Footing.Hangs(_space, area, 0f);
            float far = _space.OpenLength(area) + (data.closedAt > 0f ? 1f : 0f);
            decks.Add(new Deck { Left = data.width / 2f, Right = -data.width / 2f, Near = 0f, Far = far, Banks = !hangs, Hangs = hangs });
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
                AddStrip(mesh, area, deck, x0, x1, PlaneHeight, DeckFaces.Mixed(shade, _faces.Snow, 0.35f, true));
                if (s > 0)
                {
                    AddStrip(mesh, area, deck, x0 - (2f * gap) - SeamUnder, x0 + SeamUnder, PlaneHeight - 0.02f, _faces.Indigo);
                }
            }
        }

        private void AddStrip(MeshLists<SurfaceVertex> mesh, AreaId area, in Deck deck, float x0, float x1, float height, Color32 colour)
        {
            int first = mesh.Vertices.Count;
            List<float> rows = PlaneRows(_space.Data(area), deck);
            foreach (float m in rows)
            {
                // Lit as level road, like the keys: see SR/KeyCap.
                mesh.Vertices.Add(Vertex(_faces.World(area, x0, m, height), Vector3.up, colour));
                mesh.Vertices.Add(Vertex(_faces.World(area, x1, m, height), Vector3.up, colour));
            }

            for (int r = 0; r < rows.Count - 1; r++)
            {
                int a = first + (2 * r);
                mesh.Quad(a, a + 2, a + 3, a + 1);
            }
        }

        // The plane folds where the ramp begins and ends: a piece that went over the fold would lie on top of the keys at its foot.
        private static List<float> PlaneRows(AreaData data, in Deck deck)
        {
            var rows = new List<float>();
            for (float m = deck.Near; m < deck.Far; m += PlaneStep)
            {
                rows.Add(m);
            }

            rows.Add(deck.Far);
            foreach (float fold in AreaSpace.Folds(data))
            {
                if (!rows.Contains(fold))
                {
                    rows.Add(fold);
                }
            }

            rows.Sort();
            return rows;
        }

        private void AddRoundPlane(MeshLists<SurfaceVertex> mesh, AreaData data, Color32 shade)
        {
            Color32 colour = DeckFaces.Mixed(shade, _faces.Snow, 0.35f, true);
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
            bool slab = deck.Depth > 0f || deck.Hangs;
            float bottom = slab ? DeckFaces.SlabLow : DeckFaces.LowSide;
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
                Vector3 from = _faces.World(area, a.x, a.y, 0f);
                Vector3 to = _faces.World(area, b.x, b.y, 0f);
                _faces.AddSide(mesh, from, to, bottom, outward);
                if (!slab)
                {
                    _faces.AddLip(mesh, from, to, outward, DeckFaces.LowHang, 1, shade);
                    continue;
                }

                // The two ends look into a gap. A runner has to see where the road stops, so their snow is short.
                Vector2 hang = Math.Abs(outward.z) > 0.5f ? DeckFaces.ShortHang : DeckFaces.LongHang;
                _faces.AddLip(mesh, from, to, outward, hang, (int)Math.Ceiling(length / DeckFaces.DripStep), shade);
                Vector2 underA = Inside(deck, a);
                Vector2 underB = Inside(deck, b);
                _faces.AddWall(mesh, from + (Vector3.up * bottom), to + (Vector3.up * bottom), _faces.World(area, underA.x, underA.y, SlabUnder),
                    _faces.World(area, underB.x, underB.y, SlabUnder), (outward + Vector3.down).normalized);
            }

            if (slab)
            {
                AddUnderside(mesh, area, deck);
            }

            if (deck.Depth > 0f)
            {
                AddKeel(mesh, area, deck);
            }

            if (deck.Banks || deck.Round)
            {
                AddBank(mesh, area, data, deck, outline, shade);
            }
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
            mesh.Vertices.Add(Vertex(_faces.World(area, x0, m0, SlabUnder), Vector3.down, _faces.Indigo));
            mesh.Vertices.Add(Vertex(_faces.World(area, x1, m0, SlabUnder), Vector3.down, _faces.Indigo));
            mesh.Vertices.Add(Vertex(_faces.World(area, x1, m1, SlabUnder), Vector3.down, _faces.Indigo));
            mesh.Vertices.Add(Vertex(_faces.World(area, x0, m1, SlabUnder), Vector3.down, _faces.Indigo));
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
                    Vector3 at = _faces.World(area, middleX + (x * halfX * KeelShape[r]), middleM + (m * halfM * KeelShape[r]), SlabUnder - (tall * share));
                    Vector3 normal = new Vector3(x / halfX, 0f, m / halfM).normalized + (Vector3.down * fall);
                    mesh.Vertices.Add(Vertex(at, normal.normalized, DeckFaces.Mixed(_faces.Indigo, _violet, 0.35f + (0.65f * share), false)));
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

        // Low bank of ploughed snow outside the long sides. It covers the line where the deck meets the ground.
        private void AddBank(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, in Deck deck, List<Vector2> outline, Color32 shade)
        {
            int before = -1;
            for (int i = 0; i < outline.Count; i++)
            {
                Vector2 at = outline[i];
                if (deck.Round && at.y >= NeckStart + 0.5f)
                {
                    before = -1;
                    continue;
                }

                bool turnsBack = !deck.Round && i > 0 && Math.Abs(outline[i - 1].x - at.x) > 1f;
                before = _faces.AddBankCut(mesh, area, at, OutwardAt(data, deck, at), BankStrength(data, deck, at), shade, turnsBack ? -1 : before);
            }
        }

        // The bank runs out softly towards the gate of the hall and towards both ends of a straight deck.
        private static float BankStrength(AreaData data, in Deck deck, Vector2 at)
        {
            if (!deck.Round)
            {
                return SnowShape.Step(0f, PlaneStep, Math.Min(at.y - deck.Near, deck.Far - at.y));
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
    }
}
