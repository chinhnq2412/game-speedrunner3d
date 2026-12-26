using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The one shape all snow is made of: smooth noise with fixed seeds, so the same place always looks the same. The ridge
    /// between the keys is a function of the place alone; neighbouring caps therefore meet at the same height.
    /// </summary>
    public static class SnowShape
    {
        /// <summary>Side of the noise texture in texels.</summary>
        public const int TextureSize = 256;

        /// <summary>Height of the snow line at the foot of a cap, metres below the tops.</summary>
        public const float SeamLine = -0.062f;

        private const float RidgeLow = -0.08f;
        private const float RidgeHigh = 0.085f;
        private const float RidgeScale = 0.62f;
        private const float RidgePush = 2.3f;
        private const float RidgeShift = 0.40f;
        private const float WanderScale = 0.7f;
        private const float WanderMost = 0.045f;
        private const float CrumbleScale = 0.17f;
        private const float CrumbleMost = 0.022f;
        private const float Slope = 0.05f;
        private const float SlopeGain = 1.1f;

        /// <summary>Smooth random value of a place.</summary>
        /// <param name="x">First coordinate.</param>
        /// <param name="y">Second coordinate.</param>
        /// <param name="seed">Which of many noises.</param>
        /// <returns>0 to 1; it changes over a distance of 1.</returns>
        public static float Value(float x, float y, int seed)
        {
            int ix = (int)Math.Floor(x);
            int iy = (int)Math.Floor(y);
            float fx = Ease(x - ix);
            float fy = Ease(y - iy);
            float low = Lerp(Hash(ix, iy, seed), Hash(ix + 1, iy, seed), fx);
            float high = Lerp(Hash(ix, iy + 1, seed), Hash(ix + 1, iy + 1, seed), fx);
            return Lerp(low, high, fy);
        }

        /// <summary>Three layers of <see cref="Value"/>, each finer and weaker.</summary>
        /// <param name="x">First coordinate.</param>
        /// <param name="y">Second coordinate.</param>
        /// <param name="seed">Which of many noises.</param>
        /// <returns>0 to 1, mostly near the middle.</returns>
        public static float Layers(float x, float y, int seed)
        {
            return ((Value(x, y, seed) * 4f) + (Value(x * 2.1f, y * 2.1f, seed + 1) * 2f) + Value(x * 4.3f, y * 4.3f, seed + 2)) / 7f;
        }

        /// <summary>Height of the snow in the middle of a seam: mostly level with the shoulders of the caps, with single heaps a little
        /// above the tops and hollows between them.</summary>
        /// <param name="x">World X, or minus u.</param>
        /// <param name="z">Place along the road.</param>
        /// <returns>Metres, 0 = level with the tops.</returns>
        public static float Ridge(float x, float z)
        {
            float n = Layers(x / RidgeScale, z / RidgeScale, 11);
            float high = Math.Min(1f, Math.Max(0f, ((n - 0.5f) * RidgePush) + RidgeShift));
            return Lerp(RidgeLow, RidgeHigh, high * high * (1.6f - (0.6f * high))) + Crumble(x, z);
        }

        /// <summary>How far the crest of the ridge leaves the straight middle of a seam.</summary>
        /// <param name="x">World X, or minus u.</param>
        /// <param name="z">Place along the road.</param>
        /// <returns>A small level vector.</returns>
        public static Vector3 Wander(float x, float z)
        {
            return new Vector3(Value(x / WanderScale, z / WanderScale, 31) - 0.5f, 0f, Value(x / WanderScale, z / WanderScale, 37) - 0.5f) * (2f * WanderMost);
        }

        /// <summary>Round lumps that lie side by side in no order.</summary>
        /// <param name="x">Place; the lumps are about 1 wide.</param>
        /// <param name="z">Place.</param>
        /// <param name="seed">Chooses the pattern.</param>
        /// <returns>1 on top of a lump, 0 in the creases between them.</returns>
        public static float Lumps(float x, float z, int seed)
        {
            int cellX = (int)Math.Floor(x);
            int cellZ = (int)Math.Floor(z);
            float nearest = 1f;
            for (int i = -1; i <= 1; i++)
            {
                for (int k = -1; k <= 1; k++)
                {
                    float dx = cellX + i + 0.15f + (0.7f * Hash(cellX + i, cellZ + k, seed)) - x;
                    float dz = cellZ + k + 0.15f + (0.7f * Hash(cellX + i, cellZ + k, seed + 1)) - z;
                    nearest = Math.Min(nearest, (dx * dx) + (dz * dz));
                }
            }

            return (float)Math.Sqrt(1f - nearest);
        }

        /// <summary>Small unevenness of piled snow.</summary>
        /// <param name="x">World X, or minus u.</param>
        /// <param name="z">Place along the road.</param>
        /// <returns>Metres, above or below 0.</returns>
        public static float Crumble(float x, float z)
        {
            return (Value(x / CrumbleScale, z / CrumbleScale, 13) - 0.5f) * 2f * CrumbleMost;
        }

        /// <summary>Normal of the ridge.</summary>
        /// <param name="x">World X, or minus u.</param>
        /// <param name="z">Place along the road.</param>
        /// <returns>A unit vector that looks mostly up.</returns>
        public static Vector3 RidgeNormal(float x, float z)
        {
            return Up(Ridge(x - Slope, z) - Ridge(x + Slope, z), Ridge(x, z - Slope) - Ridge(x, z + Slope), 2f * Slope);
        }

        /// <summary>Normal of a height field from differences across a point.</summary>
        /// <param name="fallX">Height at lower X minus height at higher X.</param>
        /// <param name="fallZ">Height at lower Z minus height at higher Z.</param>
        /// <param name="distance">Distance between the two points.</param>
        /// <returns>A unit vector.</returns>
        public static Vector3 Up(float fallX, float fallZ, float distance)
        {
            float length = (float)Math.Sqrt((fallX * fallX) + (fallZ * fallZ) + (distance * distance));
            return new Vector3(fallX / length, distance / length, fallZ / length);
        }

        /// <summary>
        /// Texels of the snow noise, which repeats without a seam. The key shader takes the thin snow on the caps from it, the
        /// snow shader its grain, the particle shader the edge of a puff. Red: a value spread evenly from 0 to 255, so a
        /// threshold t covers the share 1 - t. Green and blue: its slope along x and y, 128 = level. Alpha: a finer value.
        /// </summary>
        /// <returns>256 x 256 RGBA texels, row 0 first.</returns>
        public static byte[] NoiseTexels()
        {
            float[] broad = Spread(Field(8, 0.44f, 0));
            float[] fine = Spread(Field(32, 0.6f, 100));
            float[] relief = Field(8, 0.42f, 0);
            var texels = new byte[TextureSize * TextureSize * 4];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    int at = (y * TextureSize) + x;
                    float slopeX = relief[At(x - 2, y)] - relief[At(x + 2, y)];
                    float slopeY = relief[At(x, y - 2)] - relief[At(x, y + 2)];
                    texels[at * 4] = ToByte(broad[at]);
                    texels[(at * 4) + 1] = ToByte(0.502f + (slopeX * SlopeGain));
                    texels[(at * 4) + 2] = ToByte(0.502f + (slopeY * SlopeGain));
                    texels[(at * 4) + 3] = ToByte(fine[at]);
                }
            }

            return texels;
        }

        /// <summary>Straight mixture.</summary>
        /// <param name="a">Value at 0.</param>
        /// <param name="b">Value at 1.</param>
        /// <param name="t">Share.</param>
        /// <returns>The mixture.</returns>
        internal static float Lerp(float a, float b, float t)
        {
            return a + ((b - a) * t);
        }

        /// <summary>Soft step between two values.</summary>
        /// <param name="from">Start.</param>
        /// <param name="to">End.</param>
        /// <param name="value">Value.</param>
        /// <returns>0 to 1.</returns>
        internal static float Step(float from, float to, float value)
        {
            float t = Math.Min(1f, Math.Max(0f, (value - from) / (to - from)));
            return t * t * (3f - (2f * t));
        }

        /// <summary>Random value of a grid point.</summary>
        /// <param name="x">Column.</param>
        /// <param name="y">Row.</param>
        /// <param name="seed">Which of many noises.</param>
        /// <returns>0 to 1.</returns>
        internal static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = ((uint)x * 374761393u) + ((uint)y * 668265263u) + ((uint)seed * 2246822519u);
                h = (h ^ (h >> 13)) * 1274126177u;
                h ^= h >> 16;
                return (h & 0xFFFFFF) / (float)0xFFFFFF;
            }
        }

        private static float Ease(float t)
        {
            return t * t * t * ((t * ((t * 6f) - 15f)) + 10f);
        }

        private static int At(int x, int y)
        {
            return ((y & (TextureSize - 1)) * TextureSize) + (x & (TextureSize - 1));
        }

        private static byte ToByte(float share)
        {
            return (byte)((Math.Min(1f, Math.Max(0f, share)) * 255f) + 0.5f);
        }

        // Layers of 8 or more cells across the tile, up to 128. Each wraps at its own number of cells.
        private static float[] Field(int firstCells, float fall, int seed)
        {
            var field = new float[TextureSize * TextureSize];
            float weight = 1f;
            for (int cells = firstCells; cells <= 128; cells *= 2)
            {
                for (int i = 0; i < field.Length; i++)
                {
                    field[i] += Tiled(i % TextureSize, i / TextureSize, cells, seed + cells) * weight;
                }

                weight *= fall;
            }

            return field;
        }

        private static float Tiled(int px, int py, int cells, int seed)
        {
            float x = (px + 0.5f) * cells / TextureSize;
            float y = (py + 0.5f) * cells / TextureSize;
            int ix = (int)x;
            int iy = (int)y;
            float fx = Ease(x - ix);
            int nx = (ix + 1) % cells;
            int ny = (iy + 1) % cells;
            float low = Lerp(Hash(ix, iy, seed), Hash(nx, iy, seed), fx);
            float high = Lerp(Hash(ix, ny, seed), Hash(nx, ny, seed), fx);
            return Lerp(low, high, Ease(y - iy));
        }

        // Replaces every value by its rank, so all values are equally frequent.
        private static float[] Spread(float[] field)
        {
            var order = new int[field.Length];
            for (int i = 0; i < order.Length; i++)
            {
                order[i] = i;
            }

            Array.Sort((float[])field.Clone(), order);
            var ranks = new float[field.Length];
            for (int rank = 0; rank < order.Length; rank++)
            {
                ranks[order[rank]] = rank / (float)(order.Length - 1);
            }

            return ranks;
        }
    }
}
