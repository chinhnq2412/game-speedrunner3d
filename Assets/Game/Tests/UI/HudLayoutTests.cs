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
            Assert.That(Inside(layout.Safe, layout.CentrePanel(900f, 792f)), Is.True, "pause");
            Assert.That(Inside(layout.Safe, layout.CentrePanel(1728f, 912f)), Is.True, "settings");
        }

        /// <summary>
        /// Section 8: with Large the controls have 120% of their size and the jump button moves outwards. The numbers are those that ThumbTests
        /// holds the fingers to: a jump button that is drawn beside its touch place fails in one of the two.
        /// </summary>
        /// <param name="jumpLeft">Jump side Left.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void LargeControlsHaveTheirPlaces(bool jumpLeft)
        {
            var layout = new HudLayout(2064f, bottom: 60f, large: true, jumpLeft: jumpLeft);
            AssertRound("stick", layout.Stick, jumpLeft ? 1800f : 264f, 772f, 365f);
            AssertRound("jump", layout.Jump, jumpLeft ? 178f : 1886f, 792f, 283f);
            AssertRound("ring", layout.Ring, jumpLeft ? 436f : 1628f, 883f, 202f);
            AssertRound("pause", layout.PauseTouch, 1966f, 86f, 168f);
            AssertRound("the drawing of pause", layout.Pause, 1966f, 86f, 124f);
            var normal = new HudLayout(2064f, bottom: 60f, jumpLeft: jumpLeft);
            AssertRound("normal stick", normal.Stick, jumpLeft ? 1800f : 264f, 772f, 304f);
            AssertRound("normal jump", normal.Jump, jumpLeft ? 230f : 1834f, 792f, 236f);
            AssertRound("normal pause", normal.PauseTouch, 1966f, 86f, 144f);
        }

        /// <summary>Jump side Left mirrors what the thumbs touch and leaves everything else where it is; the text sizes do not count here.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        /// <param name="large">Button size Large.</param>
        [TestCase(true, false)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        public void JumpSideLeftMirrorsTheThumbs(bool wide, bool large)
        {
            HudLayout right = Of(wide, large, false), left = Of(wide, large, true);
            float axis = right.Safe.X + right.Safe.Right;
            UiRect[] before = { right.Stick, right.Jump, right.Ring }, after = { left.Stick, left.Jump, left.Ring };
            for (int i = 0; i < before.Length; i++)
            {
                AssertRect("part " + i, after[i], axis - before[i].Right, before[i].Y, before[i].W, before[i].H);
            }

            AssertRect("speedo", left.Speedo, right.Speedo.X, right.Speedo.Y, right.Speedo.W, right.Speedo.H);
            AssertRect("medals", left.Medals, right.Medals.X, right.Medals.Y, right.Medals.W, right.Medals.H);
            AssertRect("pause", left.PauseTouch, right.PauseTouch.X, right.PauseTouch.Y, right.PauseTouch.W, right.PauseTouch.H);
        }

        /// <summary>Also with other settings no control covers another part of the HUD, and all stay inside the safe area.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        /// <param name="large">Button size Large.</param>
        /// <param name="jumpLeft">Jump side Left.</param>
        [TestCase(true, true, false)]
        [TestCase(true, false, true)]
        [TestCase(true, true, true)]
        [TestCase(false, true, false)]
        [TestCase(false, false, true)]
        [TestCase(false, true, true)]
        public void NoSettingPutsOnePartOnAnother(bool wide, bool large, bool jumpLeft)
        {
            HudLayout layout = Of(wide, large, jumpLeft);
            UiRect[] parts =
            {
                layout.Speedo, layout.TopPlate, layout.Medals, layout.PauseTouch, layout.Multiplier, layout.SparkCount, layout.Stick, layout.Jump, layout.Ring
            };
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(Inside(layout.Safe, parts[i]), Is.True, "part " + i + " at " + parts[i]);
                for (int k = i + 1; k < parts.Length; k++)
                {
                    // Two circles may stand nearer than their squares.
                    bool round = i >= parts.Length - 3;
                    Assert.That(round ? Touch(parts[i], parts[k]) : parts[i].Overlaps(parts[k]), Is.False, i + " and " + k);
                }
            }

            Assert.That(layout.RingNote.Overlaps(layout.Jump) || layout.RingNote.Overlaps(layout.Ring), Is.False, "the reason of the locked ring");
        }

        /// <summary>The picture for a sound stands beside the plate at the top, equally far on both sides, and covers neither the dial nor Pause.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void CaptionsStandBesideThePlate(bool wide)
        {
            HudLayout layout = wide ? Wide() : Narrow();
            UiRect left = layout.Caption(-1), right = layout.Caption(1);
            Assert.That(left.Right, Is.LessThanOrEqualTo(layout.TopPlate.X));
            Assert.That(right.X, Is.GreaterThanOrEqualTo(layout.TopPlate.Right));
            Assert.That(layout.TopPlate.CentreX - left.CentreX, Is.EqualTo(right.CentreX - layout.TopPlate.CentreX).Within(0.01f));
            Assert.That(right.Overlaps(layout.PauseTouch), Is.False, "the Medals show in the hall only, Pause everywhere");

            // At 16:9 the picture stands over the empty corner of the Speedo's box; the dial itself is a circle around 252, 252.
            float x = left.X - layout.Speedo.X - 252f, y = layout.Speedo.Y + 252f - left.Bottom;
            Assert.That(x * x + y * y, Is.GreaterThan(252f * 252f), "the dial");
        }

        /// <summary>
        /// The marker of a danger behind Tavi is 240 x 84 at the bottom centre, 24 above the safe area. It is the one part of the HUD inside the
        /// corridor, and also at the top of its beat it touches no control, no line, no slot and no panel, whatever the settings.
        /// </summary>
        /// <param name="width">Width of the canvas: 20:9, 16:9, and a phone with a cut-out.</param>
        /// <param name="side">Unsafe pixels at the left and at the right.</param>
        /// <param name="foot">Unsafe pixels at the bottom.</param>
        [TestCase(2400f, 168f, 60f)]
        [TestCase(1920f, 0f, 0f)]
        [TestCase(2348f, 166.6f, 56.4f)]
        public void TheMarkerBehindTaviStandsFree(float width, float side, float foot)
        {
            for (int setting = 0; setting < 4; setting++)
            {
                var layout = new HudLayout(width, side, side, bottom: foot, large: setting % 2 > 0, jumpLeft: setting > 1);
                UiRect marker = layout.Chase;
                AssertRect("marker", marker, 0.5f * width - 120f, HudLayout.Height - foot - 108f, 240f, 84f);
                UiRect beat = UiRect.Around(marker.CentreX, marker.CentreY, 1.06f * marker.W, 1.06f * marker.H + 2f * UiTokens.Drop);
                Assert.That(Inside(layout.Safe, beat), Is.True, "in the safe area");
                Assert.That(Inside(layout.Corridor, beat), Is.True, "between the thumbs");
                UiRect[] parts =
                {
                    layout.Stick.Grow(UiTokens.Stroke), layout.Jump, layout.Ring, layout.PauseTouch, layout.Speedo, layout.TopPlate, layout.Medals,
                    layout.Safety, layout.SparkCount, layout.Toast, layout.Caption(-1), layout.Caption(1), layout.CoachLeft, layout.CoachLeftHigh,
                    layout.CoachLeftMenu, layout.CoachRight, layout.CoachRightLow, layout.RingNote, layout.Gear, layout.Menu.Grid
                };
                for (int i = 0; i < parts.Length; i++)
                {
                    Assert.That(beat.Overlaps(parts[i]), Is.False, "setting " + setting + ", part " + i + " at " + parts[i]);
                }
            }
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
                { UiTokens.LockInk, UiTokens.Lock }, { UiTokens.Ink, UiTokens.White }, { UiTokens.Ink, UiTokens.Coral }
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

        private static HudLayout Of(bool wide, bool large, bool jumpLeft)
        {
            return wide ? HudLayout.FromScreen(2400, 1080, 168f, 60f, 2232f, 1080f, large, jumpLeft)
                : HudLayout.FromScreen(1920, 1080, 0f, 0f, 1920f, 1080f, large, jumpLeft);
        }

        private static bool Touch(in UiRect one, in UiRect other)
        {
            float x = one.CentreX - other.CentreX, y = one.CentreY - other.CentreY, reach = 0.5f * (one.W + other.W);
            return x * x + y * y < reach * reach;
        }

        private static void AssertRound(string name, in UiRect rect, float x, float y, float size)
        {
            Assert.That(rect.CentreX, Is.EqualTo(x).Within(1f), name + " centre x");
            Assert.That(rect.CentreY, Is.EqualTo(y).Within(1f), name + " centre y");
            Assert.That(rect.W, Is.EqualTo(size).Within(1f), name + " size");
            Assert.That(rect.H, Is.EqualTo(size).Within(1f), name + " height");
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
