using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Cuts the road into chunks of 5 m (the hall into cells of 8 by 10 m) and builds their meshes. Plain numbers, no engine calls:
    /// <see cref="KeyFloor"/> turns the results into meshes and objects, a test counts their triangles.
    /// </summary>
    public sealed class FloorPlan
    {
        /// <summary>Length of a chunk along the road in metres.</summary>
        public const float ChunkLength = 5f;

        private const float HallBand = 8f;
        private const int HallColumns = 5;

        // What is left at the end of a slope is added to its last piece when it is shorter than this.
        private const float ShortestChunk = 2f;
        private const float LongestChunk = ChunkLength + ShortestChunk;

        // A road wider than this has two to three times the keys of the narrow ones.
        private const float WideRoad = 20f;

        private readonly KeyMeshBuilder _builder;
        private readonly List<Chunk> _chunks = new List<Chunk>();

        /// <summary>Plans the floor of all built areas.</summary>
        /// <param name="map">The numbered keys.</param>
        /// <param name="caps">Checked cap shapes.</param>
        /// <param name="palette">Checked colours.</param>
        public FloorPlan(KeyMap map, KeycapsData caps, PaletteData palette)
        {
            Map = map ?? throw new ArgumentNullException(nameof(map));
            _builder = new KeyMeshBuilder(caps, palette);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                var area = (AreaId)i;
                if (area == AreaId.Hall && map.Space.Has(area))
                {
                    AddBands(map.Space.Data(area));
                }
                else if (map.Space.Has(area))
                {
                    AddRoad(area);
                }
            }
        }

        /// <summary>The numbered keys.</summary>
        public KeyMap Map { get; }

        /// <summary>The chunks in the order of the road.</summary>
        public IReadOnlyList<Chunk> Chunks => _chunks;

        /// <summary>A piece of the key floor that switches its detail as a whole.</summary>
        public sealed class Chunk
        {
            /// <summary>Creates an empty chunk.</summary>
            /// <param name="area">Its area.</param>
            /// <param name="fromM">Place along the road where it starts.</param>
            /// <param name="fromZ">World Z where it starts.</param>
            /// <param name="toZ">World Z where it ends.</param>
            /// <param name="fromX">World X of its left side. For a cell of the hall only: a piece of road is as wide as the road.</param>
            /// <param name="toX">World X of its right side.</param>
            /// <param name="yard">True where the fine detail ends as early as in the yard of zone 2.</param>
            public Chunk(AreaId area, float fromM, float fromZ, float toZ, float fromX = float.MinValue, float toX = float.MaxValue, bool yard = false)
            {
                Area = area;
                Yard = yard;
                FromX = fromX;
                ToX = toX;
                FromM = fromM;
                FromZ = fromZ;
                ToZ = toZ;
            }

            /// <summary>Its area.</summary>
            public AreaId Area { get; }

            /// <summary>World X of its left side; the lowest number for a piece of road.</summary>
            public float FromX { get; }

            /// <summary>World X of its right side; the highest number for a piece of road.</summary>
            public float ToX { get; }

            /// <summary>Place along the road where its own space starts.</summary>
            public float FromM { get; }

            /// <summary>World Z of its start.</summary>
            public float FromZ { get; }

            /// <summary>World Z of its end.</summary>
            public float ToZ { get; }

            /// <summary>True where the fine detail ends early, <see cref="KeyLod.CloseInYard"/>.</summary>
            public bool Yard { get; }

            /// <summary>Entries of its keys in the key file of the area.</summary>
            public List<int> Keys { get; } = new List<int>();

            /// <summary>Detail that it needs for a runner.</summary>
            /// <param name="x">World X of the runner.</param>
            /// <param name="z">World Z of the runner.</param>
            /// <returns>A level of <see cref="KeyLod"/>.</returns>
            public int LevelFor(float x, float z)
            {
                if (Area != AreaId.Hall)
                {
                    return KeyLod.Level(FromZ - z, ToZ - z, Yard);
                }

                float aside = Math.Max(0f, Math.Max(FromX - x, x - ToX));
                float along = Math.Max(0f, Math.Max(FromZ - z, z - ToZ));

                // The far strip is one range from the first far piece to the end of the road. So only what lies far ahead belongs to it, as
                // on the road; a cell far behind or far aside keeps plain caps, or the strip would cover everything in front of the runner.
                return FromZ - z > KeyLod.MiddleAhead
                    ? KeyLod.Strip
                    : Math.Min(KeyLod.Middle, KeyLod.LevelAround((float)Math.Sqrt((aside * aside) + (along * along))));
            }
        }

        /// <summary>Builds the caps of a chunk with the snow in their seams: piled up in the near detail, flat in the middle one.</summary>
        /// <param name="chunk">The chunk.</param>
        /// <param name="level"><see cref="KeyLod.Close"/>, <see cref="KeyLod.Near"/> or <see cref="KeyLod.Middle"/>.</param>
        /// <returns>The mesh in the space of the chunk.</returns>
        public MeshLists<KeyVertex> Build(Chunk chunk, int level)
        {
            var mesh = new MeshLists<KeyVertex>();
            bool plain = level == KeyLod.Middle;
            foreach (int index in chunk.Keys)
            {
                KeyMeshBuilder.Place key = PlaceOf(chunk.Area, index);
                int first = mesh.Vertices.Count;
                _builder.AddCap(mesh, key, plain, chunk.FromM);
                if (!plain)
                {
                    _builder.AddSeam(mesh, key, chunk.FromM, level == KeyLod.Close);
                }
                else
                {
                    _builder.AddFlatSeam(mesh, key, chunk.FromM);
                }

                if (AreaParts.Fades(key.Area, key.Keys.m[index]))
                {
                    _builder.AddTray(mesh, key, first, plain, chunk.FromM);
                }
            }

            return mesh;
        }

        /// <summary>Builds the far strip of a group, chunk after chunk along the road.</summary>
        /// <param name="group">0 to 9, see <see cref="KeyMap.GroupOf(AreaId)"/>.</param>
        /// <param name="starts">Receives for every chunk of the whole road the first index of what lies beyond its start in this strip.</param>
        /// <returns>The mesh in world space.</returns>
        public MeshLists<KeyVertex> BuildStrip(int group, List<int> starts)
        {
            var mesh = new MeshLists<KeyVertex>();
            foreach (Chunk chunk in _chunks)
            {
                starts.Add(mesh.Triangles.Count);
                if (KeyMap.GroupOf(chunk.Area) != group)
                {
                    continue;
                }

                foreach (int index in chunk.Keys)
                {
                    _builder.AddStrip(mesh, PlaceOf(chunk.Area, index), Map.Space, chunk.Area);
                }
            }

            return mesh;
        }

        private KeyMeshBuilder.Place PlaceOf(AreaId area, int index)
        {
            return new KeyMeshBuilder.Place(Map.Space.Data(area), Map.KeysOf(area), index, KeyMap.SlotOf(Map.KeyOf(area, index)), Map.LookOf(area, index), Map.BeltsOf(area));
        }

        // The hall is cut into cells, the rows in the order of the road. The outer cells take what lies beyond them, as the alcoves do.
        private void AddBands(AreaData hall)
        {
            float from = hall.deck.centre[1] - hall.deck.radius;
            float to = hall.deck.neckToY;
            int bands = (int)Math.Round((to - from) / HallBand);
            float step = (to - from) / bands;
            float left = hall.deck.centre[0] - hall.deck.radius;
            float width = 2f * hall.deck.radius / HallColumns;
            var cells = new Chunk[bands * HallColumns];
            for (int i = 0; i < cells.Length; i++)
            {
                int band = i / HallColumns;
                int column = i % HallColumns;
                cells[i] = new Chunk(AreaId.Hall, 0f, from + (band * step), from + ((band + 1) * step), left + (column * width), left + ((column + 1) * width));
            }

            KeyData keys = Map.KeysOf(AreaId.Hall);
            for (int k = 0; k < Map.CountOf(AreaId.Hall); k++)
            {
                int band = Math.Min(bands - 1, Math.Max(0, (int)((keys.m[k] - from) / step)));
                int column = Math.Min(HallColumns - 1, Math.Max(0, (int)((-keys.u[k] - left) / width)));
                cells[(band * HallColumns) + column].Keys.Add(k);
            }

            foreach (Chunk cell in cells)
            {
                if (cell.Keys.Count > 0)
                {
                    _chunks.Add(cell);
                }
            }
        }

        private void AddRoad(AreaId area)
        {
            AreaSpace space = Map.Space;
            List<float> borders = Borders(space.Data(area), space.OpenLength(area));
            int first = _chunks.Count;
            for (int i = 0; i < borders.Count - 1; i++)
            {
                space.ToWorld(area, borders[i], 0f, out _, out _, out float from);
                space.ToWorld(area, borders[i + 1], 0f, out _, out _, out float to);
                _chunks.Add(new Chunk(area, borders[i], from, to, yard: IsYard(area, space.Data(area), borders[i])));
            }

            KeyData keys = Map.KeysOf(area);
            for (int k = 0; k < Map.CountOf(area); k++)
            {
                int i = borders.Count - 2;
                while (i > 0 && keys.m[k] < borders[i])
                {
                    i--;
                }

                _chunks[first + i].Keys.Add(k);
            }
        }

        // The yard of zone 2, and the ramp of zone 9 until its road gets narrow.
        private static bool IsYard(AreaId area, AreaData data, float m)
        {
            return area == AreaId.Zone2 || (area == AreaId.Zone9 && AreaParts.RowAt(data, m).Part.width > WideRoad);
        }

        // Every 5 m; a piece ends where the slope of the road changes, because a chunk is flat in itself. The level metres in front of the
        // ramp of zone 3 are one piece.
        private static List<float> Borders(AreaData data, float length)
        {
            var borders = new List<float> { 0f };
            float start = 0f;
            foreach (float fold in AreaSpace.Folds(data))
            {
                if (start > 0f || fold > LongestChunk)
                {
                    AddSteps(borders, start, fold);
                }
                else
                {
                    borders.Add(fold);
                }

                start = fold;
            }

            AddSteps(borders, start, length);
            return borders;
        }

        private static void AddSteps(List<float> borders, float from, float to)
        {
            for (float m = from + ChunkLength; m < to - ShortestChunk; m += ChunkLength)
            {
                borders.Add(m);
            }

            borders.Add(to);
        }
    }
}
