using System;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Piled snow wherever a deck has no key: the odd corners of the hall, around the Bank key, under the arches of the yard, and the rows
    /// without keys of the later zones.
    /// </summary>
    internal sealed class SnowPiles
    {
        private const float Cell = 0.5f;
        private const float RidgeTuck = 0.012f;
        private const float PileHeight = 0.045f;
        private const float PadLine = -KeyFloor.BankDepth - 0.045f;
        private const float KeyReach = 0.13f;

        private readonly KeyMap _map;
        private readonly DeckFaces _faces;

        /// <summary>Creates a builder.</summary>
        /// <param name="map">The numbered keys.</param>
        /// <param name="faces">Colours and places of the decks.</param>
        public SnowPiles(KeyMap map, DeckFaces faces)
        {
            _map = map;
            _faces = faces;
        }

        /// <summary>Adds the piles of a deck.</summary>
        /// <param name="mesh">The mesh.</param>
        /// <param name="area">Area of the deck.</param>
        /// <param name="deck">The piece of deck in which keys are looked for. Snow at its edge that is not free has to lie inside it.</param>
        /// <param name="fromM">First m that gets snow.</param>
        /// <param name="toM">Last m that gets snow.</param>
        /// <param name="shade">Colour of snow in the shade.</param>
        public void Add(MeshLists<SurfaceVertex> mesh, AreaId area, in Deck deck, float fromM, float toM, Color32 shade)
        {
            AreaData data = _map.Space.Data(area);
            var grid = new CoverGrid(data, _map.KeysOf(area), _map.CountOf(area), deck);
            var numbers = new int[(grid.Columns + 1) * (grid.Rows + 1)];
            for (int r = grid.RowAt(fromM); r < grid.RowAt(toM); r++)
            {
                for (int c = 0; c < grid.Columns; c++)
                {
                    if (!grid.IsFree(c, r))
                    {
                        continue;
                    }

                    int a = Vertex(mesh, area, data, grid, numbers, c, r, shade);
                    int b = Vertex(mesh, area, data, grid, numbers, c, r + 1, shade);
                    int d = Vertex(mesh, area, data, grid, numbers, c + 1, r + 1, shade);
                    int e = Vertex(mesh, area, data, grid, numbers, c + 1, r, shade);
                    mesh.Quad(a, b, d, e);
                }
            }
        }

        private int Vertex(MeshLists<SurfaceVertex> mesh, AreaId area, AreaData data, CoverGrid grid, int[] numbers, int column, int row, Color32 shade)
        {
            int at = (row * (grid.Columns + 1)) + column;
            if (numbers[at] > 0)
            {
                return numbers[at] - 1;
            }

            Vector2 p = grid.Corner(column, row);
            float height = HeightAt(data, grid, column, row, p);
            float x0 = HeightAt(data, grid, column - 1, row, p + (Vector2.left * Cell));
            float x1 = HeightAt(data, grid, column + 1, row, p + (Vector2.right * Cell));
            float z0 = HeightAt(data, grid, column, row - 1, p + (Vector2.down * Cell));
            float z1 = HeightAt(data, grid, column, row + 1, p + (Vector2.up * Cell));
            Vector3 normal = SnowShape.Up(x0 - x1, z0 - z1, 2f * Cell);
            Color32 colour = DeckFaces.Mixed(shade, _faces.Snow, 0.6f + (height * 6f), true);
            mesh.Vertices.Add(DeckMeshBuilder.Vertex(_faces.World(area, p.x, p.y, height), normal, colour));
            numbers[at] = mesh.Vertices.Count;
            return mesh.Vertices.Count - 1;
        }

        // Beside a key the pile meets the ridge of its seam; one cell further in it is a few centimetres higher.
        private static float HeightAt(AreaData data, CoverGrid grid, int column, int row, Vector2 p)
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

            public int RowAt(float m)
            {
                return (int)Math.Round((m - _deck.Near) / Cell);
            }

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
