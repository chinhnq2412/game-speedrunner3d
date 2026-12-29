using System;

namespace SpeedRunner.Domain
{
    /// <summary>Speed of a level, and what the zones ask for. GDD.md section 4 and LEVEL_DESIGN.md section 1.</summary>
    public static class SpeedLadder
    {
        /// <summary>The last level: 24 m/s is reached there.</summary>
        public const int MaxLevel = 52;

        /// <summary>Km/h of one m/s.</summary>
        public const float KmhPerMetre = 3.6f;

        private const float SlowestSpeed = 6f;
        private const float FastestSpeed = 24f;
        private const float SpeedPerLevel = 0.35f;

        // All nine zones: the map tells what the later ones will ask for (GDD.md section 6).
        private static readonly int[] Recommended = { 1, 4, 8, 12, 16, 22, 29, 36, 44 };
        private static readonly int[] Floor = { 0, 3, 4, 5, 9, 12, 26, 29, 40 };

        /// <summary>Gives the top speed of a level.</summary>
        /// <param name="level">Speed level from 0.</param>
        /// <returns>Metres per second, at most 24.</returns>
        public static float TopSpeed(int level)
        {
            return Math.Min(FastestSpeed, SlowestSpeed + SpeedPerLevel * level);
        }

        /// <summary>Gives the top speed of a level as the Speedo shows it.</summary>
        /// <param name="level">Speed level from 0.</param>
        /// <returns>Km/h, rounded.</returns>
        public static int KmH(int level)
        {
            return KmHOf(TopSpeed(level));
        }

        /// <summary>Converts a speed to whole km/h.</summary>
        /// <param name="metresPerSecond">Speed in m/s.</param>
        /// <returns>Km/h, rounded.</returns>
        public static int KmHOf(float metresPerSecond)
        {
            return (int)Math.Round(metresPerSecond * KmhPerMetre, MidpointRounding.AwayFromZero);
        }

        /// <summary>Gives the level a zone is made for.</summary>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>The recommended level.</returns>
        public static int RecommendedLevel(int zone)
        {
            return Recommended[zone - 1];
        }

        /// <summary>Gives the lowest level a zone can be cleared with.</summary>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>The floor level. Nobody of the crew enters below it.</returns>
        public static int FloorLevel(int zone)
        {
            return Floor[zone - 1];
        }

        /// <summary>Compares a level with a zone. It never blocks anybody.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>0 ready, 1 risky, 2 too fast.</returns>
        public static int Hint(int level, int zone)
        {
            return level >= RecommendedLevel(zone) ? 0 : level >= FloorLevel(zone) ? 1 : 2;
        }
    }
}
