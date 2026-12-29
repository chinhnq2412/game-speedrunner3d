using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// The keys of a zone that travel on belts. A key number belongs to the key that travels: whoever stands still on a belt has the same key
    /// under his feet all the way. All rows of a belt have the same shape, so their picture moves by half a key at most and then goes on from
    /// the row behind it: a place is the row where the mesh has a key, a key is what lies there now.
    /// </summary>
    public sealed class KeyBelts
    {
        /// <summary>Metres from one row to the next.</summary>
        public const float Pitch = 2f;

        private const int KeysOfLane = 2;

        // Two points of the border between two rows are the same place, whichever row they belong to.
        private const float SamePlace = 0.005f;

        // The last row of a zone reaches to its end: it is half a seam longer than the others. The shape belongs to the place, so nobody sees it.
        private const float HalfSeam = 0.07f;

        private readonly KeyData _keys;
        private readonly Block[] _blocks;

        private KeyBelts(KeyData keys, Block[] blocks, int lanes)
        {
            _keys = keys;
            _blocks = blocks;
            Lanes = lanes;
        }

        /// <summary>Gets the number of blocks.</summary>
        public int Blocks => _blocks.Length;

        /// <summary>Gets the number of belts side by side.</summary>
        public int Lanes { get; }

        /// <summary>Finds the belts of an area.</summary>
        /// <param name="area">Data of the area.</param>
        /// <param name="keys">Its keys.</param>
        /// <returns>The belts, or null where nothing travels.</returns>
        /// <exception cref="ArgumentException">A block has rows that are not all alike.</exception>
        public static KeyBelts Of(AreaData area, KeyData keys)
        {
            if (area.belts == null || area.belts.blocks == null || area.belts.blocks.Length == 0)
            {
                return null;
            }

            var blocks = new Block[area.belts.blocks.Length];
            int lanes = 0;
            for (int i = 0; i < blocks.Length; i++)
            {
                BeltBlockData data = area.belts.blocks[i];
                PartData part = Array.Find(area.parts, p => p.lanes > 0 && p.m[0] <= data.m && p.m[1] > data.m);
                lanes = part?.lanes ?? 0;
                int first = 0;
                while (first < keys.count && keys.m[first] < data.m)
                {
                    first++;
                }

                int end = first;
                while (end < keys.count && keys.m[end] < data.m + data.length)
                {
                    end++;
                }

                int row = lanes * KeysOfLane;
                blocks[i] = new Block
                {
                    First = first, Rows = row > 0 ? (end - first) / row : 0, From = keys.m[Math.Min(first, keys.count - 1)] - (Pitch * 0.5f), Steps = new int[lanes], Rest = new float[lanes],
                    Span = new V3(data.m, data.m + area.belts.slot, data.m + data.length)
                };
                if (!IsEven(keys, blocks[i], row, end))
                {
                    throw new ArgumentException("the rows of block " + (i + 1) + " in " + area.id + " are not alike", nameof(keys));
                }
            }

            return new KeyBelts(keys, blocks, lanes);
        }

        /// <summary>Moves a belt to where it is now.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="lane">Lane, counted from 1 on the left.</param>
        /// <param name="metres">Metres it has gone since the start, plus along the road.</param>
        /// <returns>True when its keys lie in other places than before.</returns>
        public bool Move(int block, int lane, double metres)
        {
            Block b = _blocks[block];
            double rows = Math.Floor((metres / Pitch) + 0.5);
            var steps = (int)(rows - (Math.Floor(rows / b.Rows) * b.Rows));
            b.Rest[lane - 1] = (float)(metres - (rows * Pitch));
            bool other = steps != b.Steps[lane - 1];
            b.Steps[lane - 1] = steps;
            return other;
        }

        /// <summary>Gives how far the picture of a belt stands beside its places.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="lane">Lane, counted from 1 on the left.</param>
        /// <returns>Metres along the road, -1 to 1.</returns>
        public float RestOf(int block, int lane)
        {
            return _blocks[block].Rest[lane - 1];
        }

        /// <summary>Gives the first place of a block and the number of its rows.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="rows">Number of rows.</param>
        /// <returns>Entry in the key file.</returns>
        public int FirstOf(int block, out int rows)
        {
            rows = _blocks[block].Rows;
            return _blocks[block].First;
        }

        /// <summary>Gives the measures of a block that its plates follow.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>Metres along the road: where it begins, where the slot of its roller ends, and where it ends.</returns>
        public V3 SpanOf(int block)
        {
            return _blocks[block].Span;
        }

        /// <summary>Gives the place in the first row of a block whose shape a place has: a belt goes on from row to row, so all rows look alike.</summary>
        /// <param name="place">Entry in the key file.</param>
        /// <returns>The place in the same column; the place itself where nothing travels.</returns>
        public int LikeOf(int place)
        {
            return TryBelt(place, out int block, out _, out int row) ? place - (row * Lanes * KeysOfLane) : place;
        }

        /// <summary>
        /// Gives the point in the first row of a block that looks like a point of one of its rows. The border between two rows is the same point
        /// for both of them. Behind the last row lie keys that do not travel, so the last border is left as it is.
        /// </summary>
        /// <param name="place">Entry in the key file.</param>
        /// <param name="m">Metres along the road, on that key or in the snow around it.</param>
        /// <returns>Metres along the road; the point itself where nothing travels.</returns>
        public float Along(int place, float m)
        {
            if (!TryBelt(place, out int block, out _, out _) || m > _blocks[block].From + (_blocks[block].Rows * Pitch) - SamePlace)
            {
                return m;
            }

            float from = _blocks[block].From;
            float within = m - from - ((float)Math.Floor((m - from + SamePlace) / Pitch) * Pitch);
            return within < SamePlace ? from : from + within;
        }

        /// <summary>Gives the place where a key lies now.</summary>
        /// <param name="key">Entry in the key file.</param>
        /// <param name="rest">Metres along the road from that place to the key.</param>
        /// <returns>The place; the key itself where nothing travels.</returns>
        public int PlaceOf(int key, out float rest)
        {
            return Turn(key, 1, out rest);
        }

        /// <summary>Gives the key that lies in a place now.</summary>
        /// <param name="place">Entry in the key file.</param>
        /// <returns>The key; the place itself where nothing travels.</returns>
        public int KeyIn(int place)
        {
            return Turn(place, -1, out _);
        }

        /// <summary>
        /// Takes the way of the belt from a point, so that the key which is under it now lies in its place. Between the ends of a block and its
        /// first and last key, where a comb covers the belt, it is the nearest of them.
        /// </summary>
        /// <param name="m">Metres along the road.</param>
        /// <param name="u">Metres across, plus on the left.</param>
        /// <returns>Metres along the road.</returns>
        public float Still(float m, float u)
        {
            foreach (Block b in _blocks)
            {
                float to = b.From + (b.Rows * Pitch);
                if (m >= b.From && m < to)
                {
                    float still = m - b.Rest[LaneAt(b, u)];
                    return Math.Max(b.From + 0.01f, Math.Min(to - 0.01f, still));
                }
            }

            return m;
        }

        /// <summary>Gives the belt of a key.</summary>
        /// <param name="key">Entry in the key file.</param>
        /// <param name="block">Index of its block from 0.</param>
        /// <param name="lane">Its lane, counted from 1 on the left.</param>
        /// <param name="row">Its row on the belt from 0, which travels with it.</param>
        /// <returns>False when it lies on no belt.</returns>
        public bool TryBelt(int key, out int block, out int lane, out int row)
        {
            for (block = 0; block < _blocks.Length; block++)
            {
                int within = key - _blocks[block].First;
                if (within >= 0 && within < _blocks[block].Rows * Lanes * KeysOfLane)
                {
                    row = within / (Lanes * KeysOfLane);
                    lane = 1 + (within % (Lanes * KeysOfLane) / KeysOfLane);
                    return true;
                }
            }

            lane = 0;
            row = 0;
            return false;
        }

        /// <summary>Lists the keys of a belt.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="lane">Lane, counted from 1 on the left.</param>
        /// <param name="into">Receives the entries in the key file.</param>
        public void Collect(int block, int lane, List<int> into)
        {
            Block b = _blocks[block];
            for (int row = 0; row < b.Rows; row++)
            {
                for (int k = 0; k < KeysOfLane; k++)
                {
                    into.Add(b.First + (((row * Lanes) + lane - 1) * KeysOfLane) + k);
                }
            }
        }

        private static bool IsEven(KeyData keys, Block block, int row, int end)
        {
            if (row == 0 || block.Rows == 0 || block.First + (block.Rows * row) != end)
            {
                return false;
            }

            for (int k = block.First; k < end; k++)
            {
                int like = block.First + ((k - block.First) % row);
                float m = block.From + ((((k - block.First) / row) + 0.5f) * Pitch);
                if (keys.u[k] != keys.u[like] || keys.halfU[k] != keys.halfU[like] || Math.Abs(keys.halfM[k] - keys.halfM[like]) > HalfSeam || Math.Abs(keys.m[k] - m) > HalfSeam)
                {
                    return false;
                }
            }

            return true;
        }

        // The seam between two belts lies between the keys of both.
        private int LaneAt(Block block, float u)
        {
            int lane = 0;
            while (lane < Lanes - 1)
            {
                int last = block.First + (lane * KeysOfLane) + KeysOfLane - 1;
                float seam = 0.5f * ((_keys.u[last] - _keys.halfU[last]) + (_keys.u[last + 1] + _keys.halfU[last + 1]));
                if (u >= seam)
                {
                    break;
                }

                lane++;
            }

            return lane;
        }

        private int Turn(int k, int way, out float rest)
        {
            rest = 0f;
            int row = Lanes * KeysOfLane;
            foreach (Block b in _blocks)
            {
                int within = k - b.First;
                if (within >= 0 && within < b.Rows * row)
                {
                    int lane = within % row / KeysOfLane;
                    rest = b.Rest[lane];
                    int to = ((within / row) + (way * b.Steps[lane]) + b.Rows) % b.Rows;
                    return b.First + (to * row) + (within % row);
                }
            }

            return k;
        }

        private sealed class Block
        {
            public int First, Rows;
            public float From;
            public V3 Span;
            public int[] Steps;
            public float[] Rest;
        }
    }
}
