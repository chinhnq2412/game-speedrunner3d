using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>A vertex of the key floor, 28 bytes: position, normal, colour, and four half floats.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct KeyVertex
    {
        /// <summary>Size in bytes; test T5 of the plan names it.</summary>
        public const int Size = 28;

        /// <summary>Place in the space of its chunk.</summary>
        public Vector3 Position;

        /// <summary>
        /// Normal, a signed byte for each axis. On a road that falls away the fourth is the way along it from the middle of the key to the
        /// point, 1 = 1.27 m: the key tips over there. Else it is 0.
        /// </summary>
        public sbyte NormalX, NormalY, NormalZ, NormalW;

        /// <summary>sRGB colour; the alpha holds the distance to the edge of the cap, 1 = 2.55 m.</summary>
        public Color32 Colour;

        /// <summary>Half floats: place on the legend in metres, key slot, part.</summary>
        public ushort LocalX, LocalZ, Slot, Part;
    }

    /// <summary>A vertex of snow and decks, 20 bytes: position, normal, colour.</summary>
    [StructLayout(LayoutKind.Sequential)]
    public struct SurfaceVertex
    {
        /// <summary>Size in bytes.</summary>
        public const int Size = 20;

        /// <summary>World place.</summary>
        public Vector3 Position;

        /// <summary>Normal, a signed byte for each axis; the fourth is 127 on loose snow, else 0.</summary>
        public sbyte NormalX, NormalY, NormalZ, NormalW;

        /// <summary>sRGB colour; alpha 1 = snow, 0 = painted deck without snow grain.</summary>
        public Color32 Colour;
    }

    /// <summary>Vertices and triangles while a mesh is being built. Plain data: nothing here calls the engine.</summary>
    /// <typeparam name="T">Type of the vertices.</typeparam>
    public sealed class MeshLists<T>
        where T : struct
    {
        /// <summary>The vertices.</summary>
        public List<T> Vertices { get; } = new List<T>();

        /// <summary>Three vertex numbers for each triangle, clockwise from outside.</summary>
        public List<int> Triangles { get; } = new List<int>();

        /// <summary>Number of triangles.</summary>
        public int TriangleCount => Triangles.Count / 3;

        /// <summary>Adds a triangle.</summary>
        /// <param name="a">First vertex.</param>
        /// <param name="b">Second vertex, clockwise.</param>
        /// <param name="c">Third vertex.</param>
        public void Triangle(int a, int b, int c)
        {
            Triangles.Add(a);
            Triangles.Add(b);
            Triangles.Add(c);
        }

        /// <summary>Adds the two triangles of a four-sided face.</summary>
        /// <param name="a">First corner.</param>
        /// <param name="b">Second corner, clockwise from outside.</param>
        /// <param name="c">Third corner.</param>
        /// <param name="d">Fourth corner.</param>
        public void Quad(int a, int b, int c, int d)
        {
            Triangle(a, b, c);
            Triangle(a, c, d);
        }
    }

    /// <summary>Small numeric helpers of the mesh builders.</summary>
    internal static class Pack
    {
        private const int HalfBias = 15;
        private const int FloatBias = 127;
        private const int MantissaShift = 13;
        private const int SignShift = 16;
        private const float NormalSteps = 127f;

        /// <summary>One axis of a unit normal as a signed byte.</summary>
        /// <param name="value">-1 to 1.</param>
        /// <returns>-127 to 127.</returns>
        public static sbyte Normal(float value)
        {
            return (sbyte)Math.Round(Math.Min(1f, Math.Max(-1f, value)) * NormalSteps);
        }

        /// <summary>Turns a number into a 16-bit float. Whole numbers up to 2,048 stay exact.</summary>
        /// <param name="value">A number between -65,504 and 65,504.</param>
        /// <returns>The bits.</returns>
        public static ushort Half(float value)
        {
            int bits = BitConverter.SingleToInt32Bits(value);
            int sign = (bits >> SignShift) & 0x8000;
            int exponent = ((bits >> 23) & 0xFF) - FloatBias + HalfBias;
            int mantissa = bits & 0x7FFFFF;
            if (exponent <= 0)
            {
                if (exponent < -10)
                {
                    return (ushort)sign;
                }

                mantissa |= 0x800000;
                int shift = MantissaShift + 1 - exponent;
                return (ushort)(sign | ((mantissa + (1 << (shift - 1))) >> shift));
            }

            if (exponent >= 31)
            {
                return (ushort)(sign | 0x7BFF);
            }

            return (ushort)(sign + (((exponent << 10) | (mantissa >> MantissaShift)) + ((mantissa >> (MantissaShift - 1)) & 1)));
        }
    }
}
