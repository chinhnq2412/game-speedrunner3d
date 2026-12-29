using System;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>A deck of the hall, an island, a plaza or a straight zone: a rectangle in area coordinates, or the round deck with its neck.</summary>
    internal struct Deck
    {
        /// <summary>Highest and lowest u, first and last m.</summary>
        public float Left, Right, Near, Far;

        /// <summary>Depth of the powder under an island, 0 elsewhere.</summary>
        public float Depth;

        /// <summary>Snow is piled outside its long sides; it is the round deck; it hangs in the air like a slab.</summary>
        public bool Banks, Round, Hangs;
    }

    /// <summary>The faces that all decks are made of: dark walls, the snow that sticks to an edge, and the bank of ploughed snow beside a road.</summary>
    internal sealed class DeckFaces
    {
        /// <summary>Lower edge of a slab that is seen from the side, and of a deck that lies in the snow. Metres below the tops of the keys.</summary>
        public const float SlabLow = -0.95f, LowSide = -0.6f;

        /// <summary>Points across the bank of snow.</summary>
        public const int BankPoints = 5;

        /// <summary>Snow that hangs over an edge: least length and how much longer it may be. On a gap, on the long side of an island, elsewhere.</summary>
        public static readonly Vector2 ShortHang = new Vector2(0.15f, 0.17f), LongHang = new Vector2(0.17f, 0.42f), LowHang = new Vector2(0.34f, 0f);

        /// <summary>Metres of one drip of the hanging snow.</summary>
        public const float DripStep = 0.7f;

        private const float LipTop = -0.085f;
        private const float LipOut = 0.06f;

        private static readonly float[] BankOut = { 0.04f, 0.42f, 0.95f, 1.55f, 2.3f };
        private static readonly float[] BankUp = { -0.17f, 0.22f, 0.46f, 0.26f, -0.3f };

        private readonly AreaSpace _space;
        private readonly PaletteData _palette;
        private readonly Color32 _night;

        /// <summary>Creates the faces of a road.</summary>
        /// <param name="space">Where the areas lie.</param>
        /// <param name="palette">Checked colours.</param>
        public DeckFaces(AreaSpace space, PaletteData palette)
        {
            _space = space;
            _palette = palette;
            _night = palette.Colour("snowNight");
            Snow = Painted(palette.Colour("snow"), true);
            Indigo = Painted(palette.Colour("skirt"), false);
        }

        /// <summary>Colour of lit snow, and of the dark sides.</summary>
        public Color32 Snow { get; }

        /// <summary>Colour of the dark sides.</summary>
        public Color32 Indigo { get; }

        /// <summary>Marks a colour as snow, which gets a grain, or as paint.</summary>
        /// <param name="colour">The colour.</param>
        /// <param name="snow">True for snow.</param>
        /// <returns>The colour with its mark in the alpha.</returns>
        public static Color32 Painted(Color32 colour, bool snow)
        {
            colour.a = snow ? (byte)255 : (byte)0;
            return colour;
        }

        /// <summary>Mixes two colours and marks the result.</summary>
        /// <param name="a">First colour.</param>
        /// <param name="b">Second colour.</param>
        /// <param name="share">0 gives the first, 1 the second.</param>
        /// <param name="snow">True for snow.</param>
        /// <returns>The mixture.</returns>
        public static Color32 Mixed(Color32 a, Color32 b, float share, bool snow)
        {
            return Painted(Hex.Mix(a, b, share), snow);
        }

        /// <summary>Colour of snow in the shade.</summary>
        /// <param name="palette">Name of a palette group.</param>
        /// <returns>The colour.</returns>
        public Color32 ShadeOf(string palette)
        {
            return Painted(Hex.Parse(_palette.Group(palette).snowShade), true);
        }

        /// <summary>World point above or below the road.</summary>
        /// <param name="area">Its area.</param>
        /// <param name="x">Metres to the right of the axis.</param>
        /// <param name="along">Metres along the road.</param>
        /// <param name="height">Metres above the tops of the keys.</param>
        /// <returns>The point.</returns>
        public Vector3 World(AreaId area, float x, float along, float height)
        {
            _space.ToWorld(area, along, -x, out float wx, out float wy, out float wz);
            return new Vector3(wx, wy + height, wz);
        }

        /// <summary>Adds the dark side below an edge of the deck.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="from">Start of the edge, clockwise round the deck from above.</param>
        /// <param name="to">End of the edge.</param>
        /// <param name="bottom">Height of the lower edge.</param>
        /// <param name="outward">Away from the deck.</param>
        public void AddSide(MeshLists<SurfaceVertex> mesh, Vector3 from, Vector3 to, float bottom, Vector3 outward)
        {
            AddWall(mesh, from + (Vector3.up * LipTop), to + (Vector3.up * LipTop), from + (Vector3.up * bottom), to + (Vector3.up * bottom), outward);
        }

        /// <summary>
        /// Adds the back of a side, from the snow under the seams up to the lip. Where a cap ends before the edge and the crest of its snow has
        /// wandered inwards, one would look out through the side from behind.
        /// </summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="from">Start of the edge, clockwise round the deck from above.</param>
        /// <param name="to">End of the edge.</param>
        /// <param name="outward">Away from the deck.</param>
        public void AddBack(MeshLists<SurfaceVertex> mesh, Vector3 from, Vector3 to, Vector3 outward)
        {
            Vector3 low = Vector3.up * DeckMeshBuilder.PlaneHeight;
            AddWall(mesh, to + (Vector3.up * LipTop), from + (Vector3.up * LipTop), to + low, from + low, -outward);
        }

        /// <summary>Adds a dark face with four corners.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="highA">Upper corner at the start.</param>
        /// <param name="highB">Upper corner at the end.</param>
        /// <param name="lowA">Lower corner at the start.</param>
        /// <param name="lowB">Lower corner at the end.</param>
        /// <param name="normal">Where it looks.</param>
        public void AddWall(MeshLists<SurfaceVertex> mesh, Vector3 highA, Vector3 highB, Vector3 lowA, Vector3 lowB, Vector3 normal)
        {
            int first = mesh.Vertices.Count;
            mesh.Vertices.Add(DeckMeshBuilder.Vertex(highB, normal, Indigo));
            mesh.Vertices.Add(DeckMeshBuilder.Vertex(highA, normal, Indigo));
            mesh.Vertices.Add(DeckMeshBuilder.Vertex(lowA, normal, Indigo));
            mesh.Vertices.Add(DeckMeshBuilder.Vertex(lowB, normal, Indigo));
            mesh.Quad(first, first + 1, first + 2, first + 3);
        }

        /// <summary>Adds a band of snow that sticks to the side below the caps. On an island it hangs down unevenly, like drips.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="a">Start of the edge, clockwise round the deck from above.</param>
        /// <param name="b">End of the edge.</param>
        /// <param name="outward">Away from the deck.</param>
        /// <param name="hang">How far the snow comes down at least, and how much longer a drip may be.</param>
        /// <param name="pieces">Number of pieces along the edge.</param>
        /// <param name="shade">Colour of snow in the shade.</param>
        public void AddLip(MeshLists<SurfaceVertex> mesh, Vector3 a, Vector3 b, Vector3 outward, Vector2 hang, int pieces, Color32 shade)
        {
            Vector3 up = (Vector3.up * 0.8f) + (outward * 0.6f);
            Color32 under = Mixed(shade, Snow, 0.2f, true);

            // At the corners of an island the snow of two sides meets; at a round deck the pieces are so short that nobody sees it.
            Vector3 corner = pieces > 1 ? (b - a).normalized * LipOut : Vector3.zero;
            for (int i = 0; i <= pieces; i++)
            {
                Vector3 at = Vector3.Lerp(a, b, i / (float)pieces);
                Vector3 beside = at + (outward * LipOut) + (i == 0 ? -corner : i == pieces ? corner : Vector3.zero);
                int row = mesh.Vertices.Count;
                mesh.Vertices.Add(DeckMeshBuilder.Vertex(at + (Vector3.up * LipTop), Vector3.up, Snow));
                mesh.Vertices.Add(DeckMeshBuilder.Vertex(beside + (Vector3.up * (LipTop - 0.03f)), up, Snow));
                mesh.Vertices.Add(DeckMeshBuilder.Vertex(beside + (Vector3.down * Hang(at, hang)), outward, under));
                if (i > 0)
                {
                    mesh.Quad(row - 3, row - 2, row + 1, row);
                    mesh.Quad(row + 1, row - 2, row - 1, row + 2);
                }
            }
        }

        /// <summary>Adds the points of one cut through the bank of snow.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="area">Area of the deck.</param>
        /// <param name="at">Point on the edge of the deck: metres to the right, metres along the road.</param>
        /// <param name="outward">Away from the deck.</param>
        /// <param name="rise">Height of the bank, 0 to 1.</param>
        /// <param name="shade">Colour of snow in the shade.</param>
        /// <param name="before">First point of the cut before this one clockwise round the deck, or -1 when the bank begins here.</param>
        /// <returns>First point of this cut.</returns>
        public int AddBankCut(MeshLists<SurfaceVertex> mesh, AreaId area, Vector2 at, Vector2 outward, float rise, Color32 shade, int before)
        {
            int row = mesh.Vertices.Count;
            for (int c = 0; c < BankPoints; c++)
            {
                mesh.Vertices.Add(BankVertex(area, at, outward, c, rise, shade));
            }

            for (int c = 0; before >= 0 && c < BankPoints - 1; c++)
            {
                mesh.Quad(before + c, before + c + 1, row + c + 1, row + c);
            }

            return row;
        }

        private static float Hang(Vector3 at, Vector2 hang)
        {
            return hang.x + (hang.y * SnowShape.Step(0.35f, 0.9f, SnowShape.Value((at.x + at.z) * 1.1f, at.x - at.z, 41)));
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
            Color32 colour = Mixed(shade, Snow, 0.45f + (height * 1.2f), true);
            if (area >= GroundMeshBuilder.Night)
            {
                // From the light of the road out to the dark ground.
                colour = Hex.Mix(colour, Hex.Times(colour, _night), BankOut[column] / BankOut[BankOut.Length - 1]);
            }

            return DeckMeshBuilder.Vertex(World(area, p.x, p.y, height), normal, colour);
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
    }
}
