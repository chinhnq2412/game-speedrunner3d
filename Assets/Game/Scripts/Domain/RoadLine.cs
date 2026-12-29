using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>Reads a line of points along a zone: the bends of its centre line, or its climb.</summary>
    internal static class RoadLine
    {
        /// <summary>Tells whether a zone has such a line. One that a file leaves out is null with one reader and an empty object with the other.</summary>
        /// <param name="line">The line, or null.</param>
        /// <returns>True when it has a point.</returns>
        public static bool Exists(ProfileData line)
        {
            return line != null && line.m != null && line.m.Length > 0;
        }

        /// <summary>Gives the value at a place: straight between two points, level before the first and behind the last one.</summary>
        /// <param name="line">A line with points.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>The value in metres.</returns>
        public static float At(ProfileData line, float m)
        {
            int next = 0;
            while (next < line.m.Length && line.m[next] <= m)
            {
                next++;
            }

            if (next == 0 || next == line.m.Length)
            {
                return line.value[Math.Min(next, line.m.Length - 1)];
            }

            float before = line.value[next - 1];
            return before + (line.value[next] - before) * ((m - line.m[next - 1]) / (line.m[next] - line.m[next - 1]));
        }
    }

    /// <summary>The steep slope of zones 3 and 9. Between its two ends m runs along the slope, so it is shorter on the map than in m.</summary>
    internal readonly struct RampSlope
    {
        /// <summary>First and last m, cosine and sine of its angle, and the share of level speed that a runner keeps uphill.</summary>
        public readonly float From, To, Cos, Sin, Share;

        /// <summary>Reads the slope of an area.</summary>
        /// <param name="ramp">Its data, or null.</param>
        public RampSlope(RampData ramp)
        {
            bool found = ramp != null && ramp.to > ramp.from;
            double angle = found ? ramp.degrees * Math.PI / 180.0 : 0.0;
            From = found ? ramp.from : 0f;
            To = found ? ramp.to : 0f;
            Cos = (float)Math.Cos(angle);
            Sin = (float)Math.Sin(angle);
            Share = found ? ramp.speedShare : 1f;
        }

        /// <summary>Gets whether the area has a slope.</summary>
        public bool Exists => To > From;

        /// <summary>Gives the metres on the map that lie on the slope up to a place.</summary>
        /// <param name="along">Metres on the map from the start of the area.</param>
        /// <returns>0 before the slope and its whole length on the map behind it.</returns>
        public float OnMap(float along)
        {
            return Math.Max(0f, Math.Min((To - From) * Cos, along - From));
        }
    }
}
