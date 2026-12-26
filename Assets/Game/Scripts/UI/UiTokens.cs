using System;

namespace SpeedRunner.UI
{
    /// <summary>Colours, sizes and times of the interface (UI_DESIGN.md section 3). A colour is 0xRRGGBBAA in sRGB.</summary>
    public static class UiTokens
    {
        /// <summary>Text on light fills, outlines, rim track.</summary>
        public const uint Ink = 0x221A55FF;

        /// <summary>Plates of the HUD, always opaque: on snow a translucent plate loses its contrast.</summary>
        public const uint Indigo = 0x372B8CFF;

        /// <summary>Secondary button.</summary>
        public const uint Violet = 0x6A4BE0FF;

        /// <summary>Panels and text on indigo.</summary>
        public const uint Cream = 0xFFF4DEFF;

        /// <summary>Rows and wells on a panel.</summary>
        public const uint CreamInset = 0xF0E2C4FF;

        /// <summary>Primary button and gain.</summary>
        public const uint Amber = 0xFFC21AFF;

        /// <summary>Safe, Go, Ready.</summary>
        public const uint Aqua = 0x1FC8E3FF;

        /// <summary>Danger shapes, never text.</summary>
        public const uint Coral = 0xFF4F4AFF;

        /// <summary>Danger button and danger text.</summary>
        public const uint CoralDeep = 0xB3221FFF;

        /// <summary>Gain text on cream.</summary>
        public const uint AmberDeep = 0x8A4B00FF;

        /// <summary>Safe text and icons on cream.</summary>
        public const uint AquaDeep = 0x00667AFF;

        /// <summary>Fill of a locked or disabled control.</summary>
        public const uint Lock = 0xC9C7D4FF;

        /// <summary>Text on a locked or disabled control.</summary>
        public const uint LockInk = 0x4A4760FF;

        /// <summary>Plain white: pointer of the dial, text on violet and coral-deep.</summary>
        public const uint White = 0xFFFFFFFF;

        /// <summary>
        /// The layer behind a panel. The design blends ink at 75% in sRGB; the project blends in linear space, where 90% gives the
        /// same darkness.
        /// </summary>
        public const uint Dim = 0x221A55E6;

        /// <summary>Size of the countdown.</summary>
        public const int Display = 144;

        /// <summary>Size of the level in the Speedo.</summary>
        public const int Level = 102;

        /// <summary>Size of a panel title.</summary>
        public const int Title = 72;

        /// <summary>Size of km/h and prizes.</summary>
        public const int Value = 60;

        /// <summary>Size of button texts and "+n".</summary>
        public const int Button = 54;

        /// <summary>Size of sentences and names.</summary>
        public const int Body = 42;

        /// <summary>Smallest text allowed.</summary>
        public const int Label = 36;

        /// <summary>Width of the ink outline of plates and buttons.</summary>
        public const float Stroke = 6f;

        /// <summary>Slant of the plates in degrees. What stands on a plate is not slanted.</summary>
        public const float Skew = 12f;

        /// <summary>Corner of chips.</summary>
        public const float RadiusChip = 12f;

        /// <summary>Corner of buttons and plates.</summary>
        public const float RadiusPlate = 24f;

        /// <summary>Corner of panels.</summary>
        public const float RadiusPanel = 36f;

        /// <summary>Drop of the ink edge under plates and buttons, and under panels.</summary>
        public const float Drop = 6f, PanelDrop = 12f;

        /// <summary>Seconds of a button going down.</summary>
        public const float TapSeconds = 0.08f;

        /// <summary>Seconds of a value that pops.</summary>
        public const float PopSeconds = 0.24f;

        /// <summary>Seconds of a panel coming in, and with Less motion.</summary>
        public const float PanelSeconds = 0.28f, PanelSecondsCalm = 0.12f;

        /// <summary>Seconds of a number counting up.</summary>
        public const float CountSeconds = 0.6f;

        /// <summary>Seconds a new panel ignores taps (KitHudStyle.ButtonGuardSeconds).</summary>
        public const float GuardSeconds = 0.4f;

        /// <summary>Seconds of a label or a panel fading.</summary>
        public const float FadeSeconds = 0.12f;

        /// <summary>Returns a colour with another alpha.</summary>
        /// <param name="colour">0xRRGGBBAA.</param>
        /// <param name="alpha">0 to 1.</param>
        /// <returns>The same colour with this alpha.</returns>
        public static uint WithAlpha(uint colour, float alpha)
        {
            float clamped = alpha < 0f ? 0f : alpha > 1f ? 1f : alpha;
            return (colour & 0xFFFFFF00u) | (uint)Math.Round(clamped * 255f);
        }

        /// <summary>Contrast of two opaque colours by the WCAG 2.x formula, 1 to 21.</summary>
        /// <param name="a">First colour.</param>
        /// <param name="b">Second colour.</param>
        /// <returns>The ratio.</returns>
        public static double Contrast(uint a, uint b)
        {
            double la = Luminance(a);
            double lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        private static double Luminance(uint colour)
        {
            return 0.2126 * Linear(colour >> 24) + 0.7152 * Linear(colour >> 16) + 0.0722 * Linear(colour >> 8);
        }

        private static double Linear(uint channel)
        {
            double value = (channel & 0xFFu) / 255.0;
            return value <= 0.03928 ? value / 12.92 : Math.Pow((value + 0.055) / 1.055, 2.4);
        }
    }
}
