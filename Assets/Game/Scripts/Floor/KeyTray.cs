using System;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// What carries a key where the road falls away: a flat tray of light under it instead of a piece of deck, with a line of light along the
    /// edge of the road, a coral one with a white lip round a hole, and a lamp on a short arm at every fourth row. It belongs to the mesh of
    /// the keys and has the number of its key, so it shakes and falls with it and the sky shows where it was.
    /// </summary>
    internal sealed class KeyTray
    {
        /// <summary>Part of its vertices, beside those of <see cref="KeyMeshBuilder"/>: light, which no lamp and no shade changes.</summary>
        public const int Part = 5;

        // The tray hangs below the shoulder of its cap and ends a little before the middle of the seam, so that one sees where a row ends.
        private const float High = -0.13f, Low = -0.42f;
        private const float Gap = 0.015f;

        // The line of light beside the cap; round a hole it is broader, with the lip on its outer side.
        private const float Line = 0.07f;
        private const float Hem = 0.15f;
        private const float Lip = 0.05f;

        // Across the road the snow of the seam lies before the lip, mostly level with the shoulders: a little higher the lip is seen over it.
        private const float Brow = -0.05f;

        // Rows of a winding road stand up to 0.85 m beside each other; where a key stands out farther, the next row has a hole.
        private const float HoleLeast = 1f;

        private const int RowsToALamp = 4;
        private const float Arm = 0.42f;
        private const float ArmHalf = 0.05f;
        private const float ArmHeight = -0.28f;
        private const float Ball = 0.17f;

        private readonly Color32 _light;
        private readonly Color32 _shade;
        private readonly Color32 _coral;
        private readonly Color32 _coralShade;
        private readonly Color32 _white;

        // Alpha 0 tells the shader that this face is no light: a falling key shows a dark back with a coral edge.
        private readonly Color32 _back;

        /// <summary>Takes its colours.</summary>
        /// <param name="palette">Checked colours.</param>
        public KeyTray(PaletteData palette)
        {
            _white = palette.Colour("white");
            _light = Hex.Mix(palette.Colour("ice"), _white, 0.2f);
            _shade = Hex.Mix(palette.Colour("ice"), palette.Colour("violet"), 0.45f);
            _coral = palette.Colour("coral");
            _coralShade = Hex.Mix(_coral, palette.Colour("indigo"), 0.45f);
            _back = palette.Colour("skirt");
            _back.a = 0;
        }

        /// <summary>Adds what carries a key.</summary>
        /// <param name="into">Mesh of the chunk.</param>
        /// <param name="key">A key of a section that fades.</param>
        /// <param name="seam">Metres from a cap to the middle of a seam.</param>
        /// <param name="plain">True for the middle detail. What falls behind the runner has it too, so only the sides towards the neighbours are missing.</param>
        /// <param name="originM">Place along the road where the space of the chunk starts.</param>
        public void Add(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, float seam, bool plain, float originM)
        {
            KeyData keys = key.Keys;
            int k = key.Index;
            KeySides bare = KeyEdges.Of(key.Area, keys, k);
            PartRow row = AreaParts.RowAt(key.Area, keys.m[k]);
            bool holeLeft = row.Letter == 'p' && (bare & KeySides.Left) != 0;
            bool holeRight = row.Letter == 'q' && (bare & KeySides.Right) != 0;

            // x to the right, z along the road; the box ends where the cap does, plus what stands out.
            float x0 = -keys.u[k] - keys.halfU[k] - Out(bare, KeySides.Left, holeLeft, seam);
            float x1 = -keys.u[k] + keys.halfU[k] + Out(bare, KeySides.Right, holeRight, seam);
            float z0 = keys.m[k] - originM - keys.halfM[k] - Out(bare, KeySides.Near, false, seam);
            float z1 = keys.m[k] - originM + keys.halfM[k] + Out(bare, KeySides.Far, false, seam);

            Wall(into, key, new Vector2(x1, z0), new Vector2(x0, z0), Vector3.back, false);
            Wall(into, key, new Vector2(x0, z1), new Vector2(x1, z1), Vector3.forward, false);
            Under(into, key, new Vector2(x0, z0), new Vector2(x1, z1));
            if ((bare & KeySides.Left) != 0)
            {
                Wall(into, key, new Vector2(x0, z0), new Vector2(x0, z1), Vector3.left, holeLeft);
                Top(into, key, new Vector2(x0, z0), new Vector2(x0 + (holeLeft ? Hem : Line), z1), holeLeft, KeySides.Left);
            }

            if ((bare & KeySides.Right) != 0)
            {
                Wall(into, key, new Vector2(x1, z1), new Vector2(x1, z0), Vector3.right, holeRight);
                Top(into, key, new Vector2(x1 - (holeRight ? Hem : Line), z0), new Vector2(x1, z1), holeRight, KeySides.Right);
            }

            if (IsHole(key, -AreaParts.RowDepth, x0, x1, out float from, out float to))
            {
                Wall(into, key, new Vector2(to, z0 - Hem), new Vector2(from, z0 - Hem), Vector3.back, true, Brow);
                Top(into, key, new Vector2(from, z0 - Hem), new Vector2(to, z0), true, KeySides.Near, Brow);
                Under(into, key, new Vector2(from, z0 - Hem), new Vector2(to, z0));
            }

            if (IsHole(key, AreaParts.RowDepth, x0, x1, out from, out to))
            {
                Wall(into, key, new Vector2(from, z1 + Hem), new Vector2(to, z1 + Hem), Vector3.forward, true, Brow);
                Top(into, key, new Vector2(from, z1), new Vector2(to, z1 + Hem), true, KeySides.Far, Brow);
                Under(into, key, new Vector2(from, z1), new Vector2(to, z1 + Hem));
            }

            if (HasLamp(row))
            {
                float z = keys.m[k] - originM;
                AddLamp(into, key, (bare & KeySides.Left) != 0 && !holeLeft, new Vector3(x0, ArmHeight, z), -1f, plain);
                AddLamp(into, key, (bare & KeySides.Right) != 0 && !holeRight, new Vector3(x1, ArmHeight, z), 1f, plain);
            }

            if (plain)
            {
                return;
            }

            // The sides towards the neighbours show when one of them has gone.
            if ((bare & KeySides.Left) == 0)
            {
                Wall(into, key, new Vector2(x0, z0), new Vector2(x0, z1), Vector3.left, false);
            }

            if ((bare & KeySides.Right) == 0)
            {
                Wall(into, key, new Vector2(x1, z1), new Vector2(x1, z0), Vector3.right, false);
            }
        }

        // Tells whether the row before or behind a key has a hole beside it, and from where to where. The lip hangs over the hole and leaves room
        // for the one along the side of that row.
        private static bool IsHole(in KeyMeshBuilder.Place key, float way, float x0, float x1, out float from, out float to)
        {
            KeyData keys = key.Keys;
            int k = key.Index;
            PartRow next = AreaParts.RowAt(key.Area, keys.m[k] + way);
            bool left = keys.u[k] + keys.halfU[k] > next.Left + HoleLeast;
            bool right = keys.u[k] - keys.halfU[k] < next.Right - HoleLeast;
            from = right ? Math.Max(x0, Hem - next.Right) : x0;
            to = left ? Math.Min(x1, -Hem - next.Left) : x1;
            return left || right;
        }

        private static float Out(KeySides bare, KeySides side, bool hole, float seam)
        {
            return (bare & side) == 0 ? seam - Gap : hole ? Hem : Line;
        }

        private static bool HasLamp(in PartRow row)
        {
            return (int)Math.Round(row.Near / AreaParts.RowDepth) % RowsToALamp == RowsToALamp / 2;
        }

        private static void Point(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, Vector3 at, Vector3 normal, Color32 colour)
        {
            into.Vertices.Add(KeyMeshBuilder.Vertex(at, normal, colour, 0f, 0f, key.Slot, Part));
        }

        // From a to b clockwise round the tray from above.
        private void Wall(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, Vector2 a, Vector2 b, Vector3 outward, bool hole, float edge = High)
        {
            int first = into.Vertices.Count;
            Color32 high = hole ? _coral : _light;
            Color32 low = hole ? _coralShade : _shade;
            Point(into, key, new Vector3(a.x, Low, a.y), outward, low);
            Point(into, key, new Vector3(a.x, edge, a.y), outward, high);
            Point(into, key, new Vector3(b.x, edge, b.y), outward, high);
            Point(into, key, new Vector3(b.x, Low, b.y), outward, low);
            into.Quad(first, first + 3, first + 2, first + 1);
        }

        // Seen when the key tips over.
        private void Under(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, Vector2 from, Vector2 to)
        {
            int first = into.Vertices.Count;
            Point(into, key, new Vector3(from.x, Low, from.y), Vector3.down, _back);
            Point(into, key, new Vector3(to.x, Low, from.y), Vector3.down, _back);
            Point(into, key, new Vector3(to.x, Low, to.y), Vector3.down, _back);
            Point(into, key, new Vector3(from.x, Low, to.y), Vector3.down, _back);
            into.Quad(first, first + 1, first + 2, first + 3);
        }

        // The line of light from above. Round a hole its outer part is the white lip.
        private void Top(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, Vector2 from, Vector2 to, bool hole, KeySides side, float edge = High)
        {
            Flat(into, key, from, to, edge, hole ? _coral : _light);
            if (!hole)
            {
                return;
            }

            if (side == KeySides.Left)
            {
                to.x = from.x + Lip;
            }
            else if (side == KeySides.Right)
            {
                from.x = to.x - Lip;
            }
            else if (side == KeySides.Near)
            {
                to.y = from.y + Lip;
            }
            else
            {
                from.y = to.y - Lip;
            }

            Flat(into, key, from, to, edge + 0.02f, _white);
        }

        private static void Flat(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, Vector2 from, Vector2 to, float height, Color32 colour)
        {
            int first = into.Vertices.Count;
            Point(into, key, new Vector3(from.x, height, from.y), Vector3.up, colour);
            Point(into, key, new Vector3(from.x, height, to.y), Vector3.up, colour);
            Point(into, key, new Vector3(to.x, height, to.y), Vector3.up, colour);
            Point(into, key, new Vector3(to.x, height, from.y), Vector3.up, colour);
            into.Quad(first, first + 1, first + 2, first + 3);
        }

        // An arm to the side with a ball of light at its end: eight faces, a darker lower half.
        private void AddLamp(MeshLists<KeyVertex> into, in KeyMeshBuilder.Place key, bool there, Vector3 from, float way, bool plain)
        {
            if (!there)
            {
                return;
            }

            Vector3 middle = from + new Vector3(way * Arm, 0f, 0f);
            if (!plain)
            {
                Flat(into, key, new Vector2(Math.Min(from.x, middle.x), from.z - ArmHalf), new Vector2(Math.Max(from.x, middle.x), from.z + ArmHalf), ArmHeight, _shade);
            }

            int first = into.Vertices.Count;
            Point(into, key, middle + (Vector3.up * Ball), Vector3.up, _white);
            Point(into, key, middle + (Vector3.back * Ball), Vector3.back, _light);
            Point(into, key, middle + (Vector3.left * Ball), Vector3.left, _light);
            Point(into, key, middle + (Vector3.forward * Ball), Vector3.forward, _light);
            Point(into, key, middle + (Vector3.right * Ball), Vector3.right, _light);
            Point(into, key, middle + (Vector3.down * Ball), Vector3.down, _shade);
            for (int i = 0; i < 4; i++)
            {
                int a = first + 1 + i;
                int b = first + 1 + ((i + 1) % 4);
                into.Triangle(first, a, b);
                into.Triangle(first + 5, b, a);
            }
        }
    }
}
