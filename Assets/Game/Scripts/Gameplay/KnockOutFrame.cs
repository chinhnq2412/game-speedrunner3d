using System;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The picture of a knock-out: Tavi lies one third from the left, and the thing that did it stays in view beside the panel.
    /// UI_DESIGN.md section 7. Pure numbers.
    /// </summary>
    public static class KnockOutFrame
    {
        private const double ToRadians = Math.PI / 180.0;
        private const float Edge = 0.92f;

        /// <summary>Gives the turn of the camera around its own place.</summary>
        /// <param name="tavi">Direction of Tavi before the turn, degrees from the middle of the picture, plus to the right.</param>
        /// <param name="cause">Direction of the danger, counted the same way.</param>
        /// <param name="halfWidth">Tangent of half the horizontal field of view.</param>
        /// <param name="place">Where Tavi shall lie: 0 left edge, 1 right edge.</param>
        /// <param name="free">Where the panel begins: 0 left edge, 1 right edge.</param>
        /// <returns>Degrees, plus turns the camera to the right, so that everything moves to the left.</returns>
        public static float Turn(float tavi, float cause, float halfWidth, float place, float free)
        {
            float turn = tavi - AngleOf(place, halfWidth);
            float left = AngleOf(0.5f * (1f - Edge), halfWidth);
            float right = AngleOf(Math.Max(place, free - 0.5f * (1f - Edge)), halfWidth);

            // A danger beside Tavi may lie outside. Tavi gives way for it, but never out of the picture or under the panel.
            if (cause - turn < left)
            {
                turn = Math.Max(cause - left, tavi - right);
            }
            else if (cause - turn > right)
            {
                turn = Math.Min(cause - right, tavi - left);
            }

            return turn;
        }

        /// <summary>Gives the direction of a place in the picture.</summary>
        /// <param name="place">0 left edge, 1 right edge.</param>
        /// <param name="halfWidth">Tangent of half the horizontal field of view.</param>
        /// <returns>Degrees from the middle, plus to the right.</returns>
        public static float AngleOf(float place, float halfWidth)
        {
            return (float)(Math.Atan((2.0 * place - 1.0) * halfWidth) / ToRadians);
        }

        /// <summary>Gives the direction of a world point as the camera sees it on the map.</summary>
        /// <param name="yaw">Yaw of the camera, degrees, 0 = +Z.</param>
        /// <param name="dx">World X from the camera to the point.</param>
        /// <param name="dz">World Z from the camera to the point.</param>
        /// <returns>Degrees from the middle, -180 to 180, plus to the right.</returns>
        public static float DirectionOf(float yaw, float dx, float dz)
        {
            double angle = Math.Atan2(dx, dz) / ToRadians - yaw;
            return (float)(angle - 360.0 * Math.Floor((angle + 180.0) / 360.0));
        }
    }
}
