using System;
using System.Collections.Generic;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Shape and time table of a warn tab, the small zigzag that stands up beside a marked place: the same around Klonk's ring and along
    /// the lane of a tyre. ART_DIRECTION.md: up in 0.10 s with 10% overshoot, 8 degrees to both sides twice a second and four times in the
    /// last 0.4 s. With less motion it comes up plainly and stands still.
    /// </summary>
    public static class WarnTab
    {
        /// <summary>Half widths of the three lines on top of each other: ink edge, coral, white core. Metres.</summary>
        public const float Ink = 0.13f, Coral = 0.095f, Core = 0.034f;

        /// <summary>The same with the setting "Clear dangers": twice the edge, and a zigzag half as wide again. Metres.</summary>
        public const float ClearInk = 0.18f, ClearCoral = 0.11f, ClearCore = 0.052f;

        /// <summary>Seconds in which it folds away.</summary>
        public const float Fold = 0.08f;

        private const float Rise = 0.1f, Overshoot = 0.1f, Rock = 8f;
        private const float RockRate = 2f, HurriedRate = 4f, HurriedFor = 0.4f;

        private static readonly Vector2[] Zigzag =
        {
            new Vector2(0.12f, 0.08f), new Vector2(-0.11f, 0.23f), new Vector2(0.12f, 0.38f), new Vector2(-0.12f, 0.53f), new Vector2(0.10f, 0.67f)
        };

        /// <summary>Gets the middle line in metres, y upwards. With its ink edge the tab is 0.8 m high.</summary>
        public static IReadOnlyList<Vector2> Line => Zigzag;

        /// <summary>Gives how far a tab stands up.</summary>
        /// <param name="age">Seconds since it began to rise.</param>
        /// <param name="lessMotion">Setting: no overshoot.</param>
        /// <returns>0 to 1, for a moment a little more.</returns>
        public static float Up(float age, bool lessMotion)
        {
            float rise = Math.Max(0f, Math.Min(1f, age / Rise));
            return lessMotion ? rise : rise * (1f + Overshoot * 4f * rise * (1f - rise));
        }

        /// <summary>Counts the rocking on by one step.</summary>
        /// <param name="phase">Swings so far.</param>
        /// <param name="age">Seconds since it began to rise.</param>
        /// <param name="left">Seconds until the danger is there.</param>
        /// <param name="lessMotion">Setting: it stands still.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <returns>Swings now.</returns>
        public static float Swings(float phase, float age, float left, bool lessMotion, float dt)
        {
            return lessMotion || age < Rise ? 0f : phase + (left < HurriedFor ? HurriedRate : RockRate) * dt;
        }

        /// <summary>Gives the lean of a tab.</summary>
        /// <param name="phase">Its swings.</param>
        /// <param name="mirrored">Every second tab leans to the other side.</param>
        /// <returns>Degrees.</returns>
        public static float Lean(float phase, bool mirrored)
        {
            return Rock * (float)Math.Sin(2.0 * Math.PI * phase) * (mirrored ? -1f : 1f);
        }
    }
}
