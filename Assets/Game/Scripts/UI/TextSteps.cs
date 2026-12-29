using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The setting "Text size" (UI_DESIGN.md section 8): 100, 115 and 130% for sentences, labels and buttons. Titles, the level and the prizes
    /// are large already and keep their size.
    /// </summary>
    public static class TextSteps
    {
        /// <summary>Number of steps.</summary>
        public const int Count = 3;

        private const int Percent = 15;

        // Height of a line of the present font as a part of its size, a little more than the font says.
        private const float LineFactor = 1.17f;

        /// <summary>Gives the size of a text at a step.</summary>
        /// <param name="size">Its normal size.</param>
        /// <param name="step">0 normal, 1 large, 2 largest. Other numbers count as the nearest one.</param>
        /// <returns>The size in pixels of the canvas.</returns>
        public static int Size(int size, int step)
        {
            int clamped = Math.Max(0, Math.Min(Count - 1, step));
            return size > UiTokens.Button ? size : (size * (100 + Percent * clamped) + 50) / 100;
        }

        /// <summary>Gives the height that one line takes.</summary>
        /// <param name="size">Size of the text.</param>
        /// <returns>Pixels of the canvas.</returns>
        public static float LineHeight(int size)
        {
            return LineFactor * size;
        }

        /// <summary>Finds the step whose lines a box can hold. How wide a text gets only the font knows; HudFactory asks it.</summary>
        /// <param name="size">Normal size of the text.</param>
        /// <param name="step">The step of the setting.</param>
        /// <param name="height">Room from top to bottom; 0 or less when it does not matter.</param>
        /// <param name="lines">Number of lines.</param>
        /// <returns>The step, or a smaller one; 0 when none has room.</returns>
        public static int StepFor(int size, int step, float height, int lines = 1)
        {
            int fitting = Math.Max(0, Math.Min(Count - 1, step));
            while (height > 0f && fitting > 0 && lines * LineHeight(Size(size, fitting)) > height)
            {
                fitting--;
            }

            return fitting;
        }
    }
}
