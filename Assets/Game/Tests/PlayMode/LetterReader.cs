using System;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>The camera of a picture, as numbers: where a point of the world lies in it.</summary>
    internal struct PictureEye
    {
        /// <summary>World point of the camera, and its axes.</summary>
        public Vector3 At, Right, Up, Forward;

        /// <summary>Tangent of half the vertical field of view.</summary>
        public float Tangent;

        /// <summary>Size of the picture in pixels.</summary>
        public int Width, Height;

        /// <summary>Gives the pixel of a world point, y from below.</summary>
        /// <param name="point">World point.</param>
        /// <param name="pixel">The pixel.</param>
        /// <returns>False when it lies behind the camera or outside the picture.</returns>
        public readonly bool TryProject(Vector3 point, out Vector2 pixel)
        {
            Vector3 way = point - At;
            float depth = Vector3.Dot(way, Forward);
            float scale = 0.5f * Height / (Tangent * Math.Max(depth, 0.01f));
            pixel = new Vector2(0.5f * Width + scale * Vector3.Dot(way, Right), 0.5f * Height + scale * Vector3.Dot(way, Up));
            return depth > 0.3f && pixel.x >= 1f && pixel.y >= 1f && pixel.x < Width - 2f && pixel.y < Height - 2f;
        }
    }

    /// <summary>What was read on the top of a key.</summary>
    internal struct LetterMatch
    {
        /// <summary>The whole letter lies inside the picture.</summary>
        public bool Inside;

        /// <summary>How well the letter or picture that the key file names fits, and the letter that fits best: 1 is the same, 0 nothing.</summary>
        public float Own, Best;

        /// <summary>The cell that fits best, 0 for A.</summary>
        public int BestCell;
    }

    /// <summary>
    /// Reads the letters in a picture of the key floor: it looks at the top of a key straight from above, through the camera of the
    /// picture, and compares what is there with the 26 letters of the atlas. A key without a letter, or with something before it, fits none.
    /// </summary>
    internal sealed class LetterReader
    {
        /// <summary>Number of letters; their cells come first in the atlas.</summary>
        public const int Letters = 26;

        // Half a letter with a little of its key around it, in metres. The atlas has 8 x 8 cells of 1 m.
        private const float Half = 0.44f;
        private const int Points = 22, Cells = 8;

        // A key top is dished by 4 cm, tilted and lifted by a few: seen from a low camera, a letter lies that much beside its flat place.
        private const float ShiftZ = 0.06f, ShiftX = 0.04f;
        private const int StepsZ = 4, StepsX = 1;

        // The letters, and behind them the pictures of the signal keys.
        private readonly float[][] _cells = new float[Cells * Cells][];

        /// <summary>Prepares the letters and the pictures.</summary>
        /// <param name="atlas">Pixels of tex-key-legends.png, the lowest row first. Ink is where the value is above one half.</param>
        /// <param name="size">Width and height of the atlas.</param>
        public LetterReader(Color32[] atlas, int size)
        {
            for (int cell = 0; cell < _cells.Length; cell++)
            {
                var ink = new float[Points * Points];
                for (int i = 0; i < ink.Length; i++)
                {
                    float x = (cell % Cells + 0.5f + Place(i % Points)) / Cells * size - 0.5f;
                    float y = (cell / Cells + 0.5f + Place(i / Points)) / Cells * size - 0.5f;
                    ink[i] = Math.Min(1f, Math.Max(0f, (Sample(atlas, size, x, y).x / 255f - 0.5f) * 6f + 0.5f));
                }

                // An empty cell stays all zero and fits nothing.
                if (!Level(ink))
                {
                    Array.Clear(ink, 0, ink.Length);
                }

                _cells[cell] = ink;
            }
        }

        /// <summary>Reads one key.</summary>
        /// <param name="pixels">The picture, the lowest row first.</param>
        /// <param name="eye">Its camera.</param>
        /// <param name="middle">World point of the middle of the key top.</param>
        /// <param name="along">Direction of the road on the key, of length 1. It climbs on the ramp; across the road every key is level.</param>
        /// <param name="turn">Turn of the letter in degrees, counter-clockwise from above.</param>
        /// <param name="top">Colour of the key.</param>
        /// <param name="letter">Colour of the letters.</param>
        /// <param name="named">Cell that the key file names.</param>
        /// <returns>What was read.</returns>
        public LetterMatch Read(Color32[] pixels, in PictureEye eye, Vector3 middle, Vector3 along, float turn, Color32 top, Color32 letter, int named)
        {
            var match = new LetterMatch { Inside = true, Own = -1f, Best = -1f, BestCell = -1 };
            float cos = (float)Math.Cos(turn * Math.PI / 180.0);
            float sin = (float)Math.Sin(turn * Math.PI / 180.0);
            var paint = new Vector3(letter.r - top.r, letter.g - top.g, letter.b - top.b);
            var seen = new float[Points * Points];
            for (int shift = 0; shift < (2 * StepsX + 1) * (2 * StepsZ + 1); shift++)
            {
                Vector3 from = middle + (shift % (2 * StepsX + 1) - StepsX) * ShiftX * Vector3.right + (shift / (2 * StepsX + 1) - StepsZ) * ShiftZ * along;
                for (int i = 0; i < seen.Length; i++)
                {
                    float x = Place(i % Points);
                    float z = Place(i / Points);
                    if (!eye.TryProject(from + (x * cos - z * sin) * Vector3.right + (x * sin + z * cos) * along, out Vector2 pixel))
                    {
                        return new LetterMatch { BestCell = -1 };
                    }

                    // How far the pixel is on the way from the paint of the key to the paint of the letter.
                    Vector3 colour = Sample(pixels, eye.Width, pixel.x - 0.5f, pixel.y - 0.5f);
                    seen[i] = Vector3.Dot(colour - new Vector3(top.r, top.g, top.b), paint) / paint.sqrMagnitude;
                }

                if (!Level(seen))
                {
                    continue;
                }

                for (int cell = 0; cell < Letters; cell++)
                {
                    float fit = Fit(seen, _cells[cell]);
                    if (fit > match.Best)
                    {
                        match.Best = fit;
                        match.BestCell = cell;
                    }
                }

                match.Own = named >= 0 && named < _cells.Length ? Math.Max(match.Own, Fit(seen, _cells[named])) : match.Own;
            }

            return match;
        }

        private static float Fit(float[] seen, float[] ink)
        {
            float fit = 0f;
            for (int i = 0; i < seen.Length; i++)
            {
                fit += seen[i] * ink[i];
            }

            return fit;
        }

        private static float Place(int point)
        {
            return ((point + 0.5f) / Points * 2f - 1f) * Half;
        }

        // Takes the mean off and gives the rest the length 1, so that the sum of products is the correlation. An even top says nothing.
        private static bool Level(float[] values)
        {
            double sum = 0.0;
            foreach (float value in values)
            {
                sum += value;
            }

            double mean = sum / values.Length;
            double square = 0.0;
            foreach (float value in values)
            {
                square += (value - mean) * (value - mean);
            }

            const double even = 0.05;
            if (square < even * even * values.Length)
            {
                return false;
            }

            double length = Math.Sqrt(square);
            for (int i = 0; i < values.Length; i++)
            {
                values[i] = (float)((values[i] - mean) / length);
            }

            return true;
        }

        private static Vector3 Sample(Color32[] pixels, int width, float x, float y)
        {
            int left = Math.Max(0, Math.Min(width - 2, (int)Math.Floor(x)));
            int low = Math.Max(0, Math.Min(pixels.Length / width - 2, (int)Math.Floor(y)));
            float a = Math.Min(1f, Math.Max(0f, x - left));
            float b = Math.Min(1f, Math.Max(0f, y - low));
            int at = low * width + left;
            return (1f - b) * ((1f - a) * Of(pixels[at]) + a * Of(pixels[at + 1])) + b * ((1f - a) * Of(pixels[at + width]) + a * Of(pixels[at + width + 1]));
        }

        private static Vector3 Of(Color32 pixel)
        {
            return new Vector3(pixel.r, pixel.g, pixel.b);
        }
    }
}
