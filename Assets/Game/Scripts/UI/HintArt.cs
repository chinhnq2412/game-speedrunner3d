using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>The pictures of the hint: a tick, one chevron or three chevrons. They say the hint without any colour.</summary>
    internal static class HintArt
    {
        /// <summary>Width of the picture at a height of 36 pixels.</summary>
        public static float WidthOf(int hint)
        {
            return hint == 2 ? 64f : 36f;
        }

        /// <summary>Draws the picture into its rectangle.</summary>
        /// <param name="mesh">Where to draw.</param>
        /// <param name="hint">0 ready, 1 risky, 2 too fast.</param>
        /// <param name="height">Height of the rectangle.</param>
        /// <param name="colour">Colour of the picture.</param>
        public static void Draw(ShapeMesh mesh, int hint, float height, uint colour)
        {
            float half = 0.5f * height;
            if (hint == 0)
            {
                IconSet.Draw(mesh, UiIcon.Tick, half, half, height, colour);
                return;
            }

            int chevrons = hint == 1 ? 1 : 3;
            for (int i = 0; i < chevrons; i++)
            {
                IconSet.Draw(mesh, UiIcon.Chevron, half + 14f * i, half, height, colour);
            }
        }

        /// <summary>Colour of the picture on an indigo plate.</summary>
        public static uint OnIndigo(int hint)
        {
            return hint == 0 ? UiTokens.Aqua : UiTokens.Coral;
        }

        /// <summary>Draws the box of the hint chip of a gate sign.</summary>
        public static void DrawChip(ShapeMesh mesh, int hint, float w, float h)
        {
            uint fill = hint == 0 ? UiTokens.Aqua : hint == 1 ? UiTokens.Cream : UiTokens.Coral;
            mesh.Box(-2f, -2f, w + 4f, h + 4f, UiTokens.RadiusChip + 2f, UiTokens.Ink);
            if (hint == 1)
            {
                mesh.Box(2f, 2f, w - 4f, h - 4f, UiTokens.RadiusChip - 2f, UiTokens.Coral);
                mesh.Box(6f, 6f, w - 12f, h - 12f, UiTokens.RadiusChip - 6f, fill);
                return;
            }

            mesh.Box(4f, 4f, w - 8f, h - 8f, UiTokens.RadiusChip - 4f, fill);
        }

        /// <summary>Colour of the picture on the hint chip.</summary>
        public static uint OnChip(int hint)
        {
            return hint == 0 ? UiTokens.Ink : hint == 1 ? UiTokens.CoralDeep : UiTokens.White;
        }

        /// <summary>Keeps a hint inside its range.</summary>
        public static int Clamp(int hint)
        {
            return Mathf.Clamp(hint, 0, 2);
        }
    }
}
