using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Writes the pieces of a <see cref="FinalePool"/> as cards that face the camera, each with its picture of tex-vfx.png, into a fixed array.
    /// Fireworks come first, then the other lights and paper last, so that paper falls before the fireworks. A ray has no cell: SR/Particle draws
    /// its row of lights, so one card shows ten of them. No engine calls.
    /// </summary>
    public sealed class FinaleCards
    {
        /// <summary>Cells of tex-vfx.png as vfx-cells.json counts them: "spark", "glow", "ring", "blob" and "solid".</summary>
        public const int SparkCell = 8, GlowCell = 10, RingCell = 11, RocketCell = 12, PaperCell = 15;

        /// <summary>First texture coordinate at which SR/Particle draws a ray: from here it goes 1 on to the other tip.</summary>
        public const float RayFrom = 2f;

        /// <summary>
        /// Half the length and half the width of the card of a ray, as shares of the way from the middle to its last light. SR/Particle has the
        /// same two numbers.
        /// </summary>
        public const float RayReach = 1.06f, RayHalf = 0.06f;

        // Four cells in a row. The full one has a clear edge like the others: paper takes its middle.
        private const int Row = 4;
        private const float Cell = 1f / Row, PaperInset = 0.02f;

        // Metres from the camera: a piece that comes nearer would cover the picture, so it fades.
        private const float GoneWithin = 0.8f, WholeFrom = 2.5f;

        // Paper is higher than it is wide, never quite edge-on, and leans in radians.
        private const float PaperHigh = 1.4f, PaperThin = 0.12f, PaperLean = 0.5f, LeanRate = 0.7f;
        private const float Smallest = 0.01f, Faintest = 0.004f;

        private const int Layers = 3;

        private readonly CardVertex[] _vertices;

        /// <summary>Creates the array.</summary>
        /// <param name="capacity">Most pieces at once.</param>
        public FinaleCards(int capacity)
        {
            _vertices = new CardVertex[capacity * 4];
        }

        /// <summary>Corners, four for each card.</summary>
        public CardVertex[] Vertices => _vertices;

        /// <summary>Cards that the last <see cref="Write(FinalePool, Vector3)"/> made.</summary>
        public int Count { get; private set; }

        /// <summary>Writes all pieces that can be seen.</summary>
        /// <param name="pool">The pieces.</param>
        /// <param name="camera">World point of the camera.</param>
        public void Write(FinalePool pool, Vector3 camera)
        {
            Count = 0;
            for (int layer = 0; layer < Layers; layer++)
            {
                Write(pool, camera, layer);
            }
        }

        private static int LayerOf(FinaleForm form)
        {
            return form == FinaleForm.Ray || form == FinaleForm.Glow ? 0 : form == FinaleForm.Paper ? Layers - 1 : 1;
        }

        private void Write(FinalePool pool, Vector3 camera, int layer)
        {
            for (int i = 0; i < pool.Count; i++)
            {
                ref readonly FinaleBit bit = ref pool.At(i);
                if (LayerOf(bit.Form) != layer || bit.Size < Smallest)
                {
                    continue;
                }

                Vector3 toCamera = camera - bit.Position;
                float away = toCamera.magnitude;
                float opacity = Math.Min(1f, bit.Alpha) * Math.Min(1f, Math.Max(0f, (away - GoneWithin) / (WholeFrom - GoneWithin)));
                if (opacity > Faintest)
                {
                    Card(Count++ * 4, bit, toCamera / away, opacity);
                }
            }
        }

        // From tip to tip through the middle of the firework.
        private void Ray(int first, in FinaleBit bit, Vector3 toCamera, Color32 colour)
        {
            Vector3 side = Vector3.Cross(bit.Way, toCamera);
            side = (side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized) * (0.5f * RayHalf * bit.Size);
            Vector3 way = 0.5f * RayReach * bit.Size * bit.Way;
            Corner(first, bit.Position - way - side, colour, RayFrom, 0f);
            Corner(first + 1, bit.Position - way + side, colour, RayFrom, 1f);
            Corner(first + 2, bit.Position + way + side, colour, RayFrom + 1f, 1f);
            Corner(first + 3, bit.Position + way - side, colour, RayFrom + 1f, 0f);
        }

        private void Card(int first, in FinaleBit bit, Vector3 toCamera, float opacity)
        {
            Color32 colour = bit.Colour;
            colour.a = (byte)Math.Round(255f * opacity);
            if (bit.Form == FinaleForm.Ray)
            {
                Ray(first, bit, toCamera, colour);
                return;
            }

            Vector3 right = Vector3.Cross(toCamera, Vector3.up);
            right = right.sqrMagnitude < 1e-4f ? Vector3.right : right.normalized;
            Vector3 up = Vector3.Cross(right, toCamera);
            float half = 0.5f * bit.Size;
            float high = half;
            float inset = 0f;
            int cell = bit.Form == FinaleForm.Glow ? GlowCell : bit.Form == FinaleForm.Ring ? RingCell : bit.Form == FinaleForm.Spark ? SparkCell : RocketCell;
            if (bit.Form == FinaleForm.Paper)
            {
                // It tumbles: its sides come together and part again, and it leans to and fro.
                float lean = PaperLean * (float)Math.Sin(LeanRate * bit.Turn);
                Vector3 across = right;
                right = ((float)Math.Cos(lean) * across) + ((float)Math.Sin(lean) * up);
                up = ((float)Math.Cos(lean) * up) - ((float)Math.Sin(lean) * across);
                high = half * PaperHigh;
                half *= Math.Max(PaperThin, Math.Abs((float)Math.Cos(bit.Turn)));
                inset = PaperInset;
                cell = PaperCell;
            }

            float u = (cell % Row * Cell) + inset;
            float v = (cell / Row * Cell) + inset;
            float wide = Cell - (2f * inset);
            Corner(first, bit.Position - (half * right) - (high * up), colour, u, v);
            Corner(first + 1, bit.Position - (half * right) + (high * up), colour, u, v + wide);
            Corner(first + 2, bit.Position + (half * right) + (high * up), colour, u + wide, v + wide);
            Corner(first + 3, bit.Position + (half * right) - (high * up), colour, u + wide, v);
        }

        private void Corner(int at, Vector3 place, Color32 colour, float u, float v)
        {
            _vertices[at] = new CardVertex { Position = place, Colour = colour, U = Pack.Half(u), V = Pack.Half(v) };
        }
    }
}
