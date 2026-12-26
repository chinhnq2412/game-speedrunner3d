using System;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>Corner of a card that shows one piece of snow, 24 bytes.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct CardVertex
    {
        /// <summary>World place.</summary>
        public Vector3 Position;

        /// <summary>Tint (sRGB) and opacity.</summary>
        public Color32 Colour;

        /// <summary>Place on the card, a random number, and age from 0 to 1 (a firm lump: -1 to -2, a streak: -3 to -4), as half floats.</summary>
        public ushort U, V, Seed, Age;
    }

    /// <summary>
    /// Writes the pieces of the snow pools as cards that face the camera, the farthest first, into fixed arrays. No engine calls.
    /// </summary>
    public sealed class SnowCards
    {
        private const float FirmLump = -1f;
        private const float Drawn = -3f;

        // The card of a lump is larger than the lump, because crumbs fly around it.
        private const float CrumbReach = 1.9f;

        // A streak, as shares of its length: how wide it is and how far its tail rises.
        private const float StreakWidth = 0.42f, StreakRise = 0.03f;
        private const float SmallestSize = 0.005f;

        private readonly CardVertex[] _vertices;
        private readonly SnowBit[] _bits;
        private readonly float[] _distance;
        private readonly ushort _zero = Pack.Half(0f);
        private readonly ushort _one = Pack.Half(1f);

        /// <summary>Creates the arrays.</summary>
        /// <param name="capacity">Most pieces at once.</param>
        public SnowCards(int capacity)
        {
            _vertices = new CardVertex[capacity * 4];
            _bits = new SnowBit[capacity];
            _distance = new float[capacity];
        }

        /// <summary>Corners, four for each card.</summary>
        public CardVertex[] Vertices => _vertices;

        /// <summary>Cards that the last <see cref="Write"/> made.</summary>
        public int Count { get; private set; }

        /// <summary>Triangle corners for a number of cards.</summary>
        /// <param name="cards">Number of cards.</param>
        /// <returns>Six vertex numbers for each card.</returns>
        public static ushort[] Indices(int cards)
        {
            var indices = new ushort[cards * 6];
            for (int i = 0; i < cards; i++)
            {
                int first = i * 4;
                indices[i * 6] = (ushort)first;
                indices[(i * 6) + 1] = (ushort)(first + 1);
                indices[(i * 6) + 2] = (ushort)(first + 2);
                indices[(i * 6) + 3] = (ushort)first;
                indices[(i * 6) + 4] = (ushort)(first + 2);
                indices[(i * 6) + 5] = (ushort)(first + 3);
            }

            return indices;
        }

        /// <summary>Writes all visible pieces.</summary>
        /// <param name="kick">Snow of feet and events.</param>
        /// <param name="flakes">Falling snow.</param>
        /// <param name="camera">World point of the camera.</param>
        /// <param name="colour">Colour of lit snow.</param>
        public void Write(SnowPool kick, SnowPool flakes, Vector3 camera, Color32 colour)
        {
            Count = 0;
            Collect(flakes, camera);
            Collect(kick, camera);
            for (int i = 0; i < Count; i++)
            {
                WriteCard(i, _bits[i], camera, colour);
            }
        }

        // Keeps the pieces in order while it takes them in; from frame to frame there are at most a few dozen.
        private void Collect(SnowPool pool, Vector3 camera)
        {
            for (int i = 0; i < pool.Count && Count < _bits.Length; i++)
            {
                ref readonly SnowBit bit = ref pool.At(i);
                if (bit.Alpha <= 0f || bit.Size < SmallestSize)
                {
                    continue;
                }

                Vector3 middle = bit.Form == SnowForm.Streak ? bit.Position + (Tail(bit) * 0.5f) : bit.Position;
                float distance = (middle - camera).sqrMagnitude;
                int at = Count++;
                while (at > 0 && _distance[at - 1] < distance)
                {
                    _distance[at] = _distance[at - 1];
                    _bits[at] = _bits[at - 1];
                    at--;
                }

                _distance[at] = distance;
                _bits[at] = bit;
            }
        }

        private void WriteCard(int card, in SnowBit bit, Vector3 camera, Color32 colour)
        {
            colour.a = (byte)Math.Round(Math.Min(1f, bit.Alpha) * 255f);
            Vector3 toCamera = (camera - bit.Position).normalized;
            if (bit.Form == SnowForm.Streak)
            {
                WriteStreak(card, bit, toCamera, colour);
                return;
            }

            Vector3 right = Vector3.Cross(toCamera, Vector3.up);
            right = right.sqrMagnitude < 1e-4f ? Vector3.right : right.normalized;
            Vector3 up = Vector3.Cross(right, toCamera);
            bool firm = bit.Form == SnowForm.Clod;
            float half = bit.Size * (firm ? 0.5f * CrumbReach : 0.5f);
            ushort seed = Pack.Half(bit.Seed);
            ushort age = Pack.Half(firm ? FirmLump - bit.Share : bit.Share);
            Corner(card * 4, bit.Position - (right * half) - (up * half), colour, _zero, _zero, seed, age);
            Corner((card * 4) + 1, bit.Position - (right * half) + (up * half), colour, _zero, _one, seed, age);
            Corner((card * 4) + 2, bit.Position + (right * half) + (up * half), colour, _one, _one, seed, age);
            Corner((card * 4) + 3, bit.Position + (right * half) - (up * half), colour, _one, _zero, seed, age);
        }

        // From the heel to the end of a streak.
        private static Vector3 Tail(in SnowBit bit)
        {
            var back = new Vector3(-bit.Velocity.x, 0f, -bit.Velocity.z);
            back = back.sqrMagnitude < 1e-4f ? Vector3.back : back.normalized;
            return ((back * 0.93f) + (Vector3.up * StreakRise)) * bit.Size;
        }

        // Lies along its way: narrow at the heel, its tail behind and a little higher.
        private void WriteStreak(int card, in SnowBit bit, Vector3 toCamera, Color32 colour)
        {
            Vector3 tail = Tail(bit);
            Vector3 side = Vector3.Cross(tail, toCamera);
            side = side.sqrMagnitude < 1e-4f ? Vector3.right : side.normalized;
            side *= bit.Size * StreakWidth * 0.5f;
            ushort seed = Pack.Half(bit.Seed);
            ushort age = Pack.Half(Drawn - bit.Share);
            Corner(card * 4, bit.Position - side, colour, _zero, _zero, seed, age);
            Corner((card * 4) + 1, bit.Position - side + tail, colour, _zero, _one, seed, age);
            Corner((card * 4) + 2, bit.Position + side + tail, colour, _one, _one, seed, age);
            Corner((card * 4) + 3, bit.Position + side, colour, _one, _zero, seed, age);
        }

        private void Corner(int at, Vector3 place, Color32 colour, ushort u, ushort v, ushort seed, ushort age)
        {
            _vertices[at] = new CardVertex { Position = place, Colour = colour, U = u, V = v, Seed = seed, Age = age };
        }
    }
}
