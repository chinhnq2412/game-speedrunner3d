using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>The places of the HUD in both frames of UI_DESIGN.md section 4, within 4 px.</summary>
    public sealed class HudLayoutTests
    {
        private const float Tolerance = 4f;

        /// <summary>2400 x 1080 with 168 px at both sides and 60 px at the bottom.</summary>
        [Test]
        public void PlacesAtTwentyToNine()
        {
            HudLayout layout = Wide();
            Assert.That(layout.Width, Is.EqualTo(2400f).Within(0.01f));
            AssertRect("safe", layout.Safe, 168f, 0f, 2064f, 1020f);
            AssertRect("speedo", layout.Speedo, 204f, 24f, 504f, 336f);
            AssertRect("top plate", layout.TopPlate, 810f, 24f, 780f, 108f);
            AssertRect("bank", layout.BankPlate, 810f, 24f, 378f, 108f);
            AssertRect("go", layout.GoPlate, 1212f, 24f, 378f, 108f);
            AssertRect("medals", layout.Medals, 1740f, 48f, 288f, 96f);
            AssertRect("pause", layout.Pause, 2072f, 24f, 124f, 124f);
            AssertRect("stick", layout.Stick, 280f, 620f, 304f, 304f);
            AssertRect("jump", layout.Jump, 1884f, 674f, 236f, 236f);
            AssertRect("ring", layout.Ring, 1692f, 816f, 168f, 168f);
            AssertRect("multiplier", layout.Multiplier, 204f, 372f, 180f, 60f);
            AssertRect("spark count", layout.SparkCount, 396f, 372f, 312f, 60f);
            AssertRect("corridor", layout.Corridor, 780f, 132f, 840f, 948f);
        }

        /// <summary>1920 x 1080 without insets.</summary>
        [Test]
        public void PlacesAtSixteenToNine()
        {
            HudLayout layout = Narrow();
            AssertRect("safe", layout.Safe, 0f, 0f, 1920f, 1080f);
            AssertRect("speedo", layout.Speedo, 36f, 24f, 504f, 336f);
            AssertRect("top plate", layout.TopPlate, 570f, 24f, 780f, 108f);
            AssertRect("medals", layout.Medals, 1428f, 48f, 288f, 96f);
            AssertRect("pause", layout.Pause, 1760f, 24f, 124f, 124f);
            AssertRect("stick", layout.Stick, 112f, 680f, 304f, 304f);
            AssertRect("jump", layout.Jump, 1572f, 734f, 236f, 236f);
            AssertRect("ring", layout.Ring, 1380f, 876f, 168f, 168f);
            AssertRect("multiplier", layout.Multiplier, 36f, 372f, 180f, 60f);
            AssertRect("spark count", layout.SparkCount, 228f, 372f, 312f, 60f);
            AssertRect("corridor", layout.Corridor, 540f, 132f, 840f, 948f);
        }

        /// <summary>No fixed part reaches the corridor in front of the runner, and none covers another one.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void PartsLeaveTheCorridorFree(bool wide)
        {
            HudLayout layout = wide ? Wide() : Narrow();
            UiRect[] parts =
            {
                layout.Speedo, layout.TopPlate, layout.Medals, layout.PauseTouch, layout.Stick, layout.Jump, layout.Ring,
                layout.Multiplier, layout.SparkCount
            };
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(parts[i].Overlaps(layout.Corridor), Is.False, "part " + i + " at " + parts[i]);
                Assert.That(Inside(layout.Safe, parts[i]), Is.True, "part " + i + " at " + parts[i]);
                for (int k = i + 1; k < parts.Length; k++)
                {
                    Assert.That(parts[i].Overlaps(parts[k]), Is.False, i + " and " + k);
                }
            }

            Assert.That(layout.RingNote.Overlaps(layout.Corridor), Is.False);
            Assert.That(layout.RingNote.Overlaps(layout.Jump), Is.False);
            Assert.That(layout.RingNote.Overlaps(layout.Ring), Is.False);
            Assert.That(layout.Gear.Overlaps(layout.Corridor), Is.False);
            Assert.That(layout.Gear.Overlaps(layout.PauseTouch), Is.False);
            Assert.That(layout.Gear.Overlaps(layout.Jump), Is.False);
        }

        /// <summary>Panels stay inside the safe rectangle at their largest size.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void PanelsFitTheSafeArea(bool wide)
        {
            HudLayout layout = wide ? Wide() : Narrow();
            Assert.That(Inside(layout.Safe, layout.SidePanel(960f, 984f)), Is.True, "result");
            Assert.That(Inside(layout.Safe, layout.CentrePanel(900f, 780f)), Is.True, "pause");
            Assert.That(Inside(layout.Safe, layout.CentrePanel(1728f, 612f)), Is.True, "settings");
        }

        /// <summary>The safe area of the device becomes the insets; one that makes no sense is ignored.</summary>
        [Test]
        public void SafeAreaOfTheDeviceIsUsed()
        {
            HudLayout phone = HudLayout.FromScreen(2622, 1206, 186f, 63f, 2436f, 1206f);
            Assert.That(phone.Width, Is.EqualTo(1080f * 2622f / 1206f).Within(0.1f));
            Assert.That(phone.Safe.X, Is.EqualTo(186f * 1080f / 1206f).Within(0.1f));
            Assert.That(phone.Safe.Bottom, Is.EqualTo(1080f - 63f * 1080f / 1206f).Within(0.1f));
            AssertRect("no safe area", HudLayout.FromScreen(1920, 1080, 0f, 0f, 0f, 0f).Safe, 0f, 0f, 1920f, 1080f);
            Assert.That(HudLayout.FromScreen(0, 0, 0f, 0f, 0f, 0f).Width, Is.EqualTo(1920f));
        }

        /// <summary>Text and its ground reach the contrast that section 8 asks for.</summary>
        [Test]
        public void TextContrast()
        {
            Assert.That(UiTokens.Contrast(UiTokens.White, 0x000000FF), Is.EqualTo(21.0).Within(0.01));
            uint[,] pairs =
            {
                { UiTokens.Ink, UiTokens.Cream }, { UiTokens.Ink, UiTokens.CreamInset }, { UiTokens.Ink, UiTokens.Amber },
                { UiTokens.Ink, UiTokens.Aqua }, { UiTokens.Cream, UiTokens.Indigo }, { UiTokens.CoralDeep, UiTokens.Cream },
                { UiTokens.AmberDeep, UiTokens.Cream }, { UiTokens.AmberDeep, UiTokens.CreamInset },
                { UiTokens.AquaDeep, UiTokens.CreamInset }, { UiTokens.LockInk, UiTokens.CreamInset }, { UiTokens.LockInk, UiTokens.White },
                { UiTokens.LockInk, UiTokens.Lock }, { UiTokens.Ink, UiTokens.White }
            };
            for (int i = 0; i < pairs.GetLength(0); i++)
            {
                Assert.That(UiTokens.Contrast(pairs[i, 0], pairs[i, 1]), Is.GreaterThanOrEqualTo(4.5), "pair " + i);
            }
        }

        /// <summary>The layout of the wide frame.</summary>
        internal static HudLayout Wide()
        {
            return HudLayout.FromScreen(2400, 1080, 168f, 60f, 2232f, 1080f);
        }

        /// <summary>The layout of the narrow frame.</summary>
        internal static HudLayout Narrow()
        {
            return HudLayout.FromScreen(1920, 1080, 0f, 0f, 1920f, 1080f);
        }

        private static bool Inside(in UiRect outer, in UiRect inner)
        {
            return inner.X >= outer.X && inner.Y >= outer.Y && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;
        }

        private static void AssertRect(string name, in UiRect rect, float x, float y, float w, float h)
        {
            Assert.That(rect.X, Is.EqualTo(x).Within(Tolerance), name + " x");
            Assert.That(rect.Y, Is.EqualTo(y).Within(Tolerance), name + " y");
            Assert.That(rect.W, Is.EqualTo(w).Within(Tolerance), name + " width");
            Assert.That(rect.H, Is.EqualTo(h).Within(Tolerance), name + " height");
        }
    }
}
