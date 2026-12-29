using System;

namespace SpeedRunner.Keys
{
    /// <summary>Detail level of a piece of road, and how strong a letter stands on its key at a speed.</summary>
    public static class KeyLod
    {
        /// <summary>The four levels: finely piled snow, plainer snow, plain caps, a flat strip.</summary>
        public const int Close = 0, Near = 1, Middle = 2, Strip = 3;

        /// <summary>Levels that have a mesh of their own for each piece of road.</summary>
        public const int MeshLevels = 3;

        /// <summary>
        /// Metres along the road: finely piled snow to the first pair ahead and behind, caps with bevel and letter to the second,
        /// plain caps to the last value, a flat strip beyond.
        /// </summary>
        public const float CloseAhead = 10f, CloseBehind = 3f, NearAhead = 20f, NearBehind = 5f, MiddleAhead = 60f;

        /// <summary>
        /// The first two values in the hall, in every direction. The second one ends where the letters begin to fade: the hall holds the
        /// whole crew, the rings and the stands as well, so its floor saves triangles first (plan 4.6, "Triangles run short").
        /// </summary>
        public const float CloseAround = 4.5f, NearAround = 12f;

        /// <summary>
        /// The same for the wide yard of zone 2, which has over three times the keys of zone 1 on a metre of road, and Klonk, the stands
        /// and the fences besides. The middle detail shows the same letters and signs, so only bevels and piled snow end earlier.
        /// The ramp of zone 9 is as wide, with fans, presses, tyres and the town in the same picture.
        /// </summary>
        public const float CloseInYard = 4.5f, NearInYard = 10f, NearBehindInYard = 3f;

        /// <summary>Letters fade out between these distances to the runner.</summary>
        public const float LettersFadeFrom = 12f, LettersFadeTo = 20f;

        /// <summary>Strength of a letter at a walk, and at speed. The owner wants the alphabet readable: never below the second value.</summary>
        public const float LetterMost = 0.85f, LetterLeast = 0.65f;

        private const float FadeSpeed = 6f;
        private const float FadeRange = 20f;

        /// <summary>Chooses the level of a chunk from the distances of its two ends.</summary>
        /// <param name="nearEnd">Metres along the road from the runner to its start; below 0 behind the runner.</param>
        /// <param name="farEnd">The same for its end.</param>
        /// <param name="yard">True for a piece of the yard or of the ramp of zone 9.</param>
        /// <returns><see cref="Close"/>, <see cref="Near"/>, <see cref="Middle"/> or <see cref="Strip"/>.</returns>
        public static int Level(float nearEnd, float farEnd, bool yard = false)
        {
            if (nearEnd > MiddleAhead)
            {
                return Strip;
            }

            return nearEnd <= (yard ? CloseInYard : CloseAhead) && farEnd >= -CloseBehind ? Close
                : nearEnd <= (yard ? NearInYard : NearAhead) && farEnd >= -(yard ? NearBehindInYard : NearBehind) ? Near
                : Middle;
        }

        /// <summary>Chooses the level of a cell of the hall, where a runner looks in every direction.</summary>
        /// <param name="away">Metres from the runner to the cell; 0 on it.</param>
        /// <returns>The level.</returns>
        public static int LevelAround(float away)
        {
            return away <= CloseAround ? Close : away <= NearAround ? Near : away <= MiddleAhead ? Middle : Strip;
        }

        /// <summary>Strength of the letters.</summary>
        /// <param name="speed">Speed of Tavi in m/s.</param>
        /// <returns>0.65 to 0.85.</returns>
        public static float LetterStrength(float speed)
        {
            return Math.Min(LetterMost, Math.Max(LetterLeast, LetterMost * (1f - ((speed - FadeSpeed) / FadeRange))));
        }
    }
}
