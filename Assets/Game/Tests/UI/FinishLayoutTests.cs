using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>The places of the finish and its credits by UI_DESIGN.md section 6.8, on narrow and wide screens. Needs no engine.</summary>
    public sealed class FinishLayoutTests
    {
        private const float Tolerance = 0.01f;

        /// <summary>The measures of the design at 2400 x 1080 with both insets and at 1920 x 1080 without.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void EverythingStandsWhereTheDesignPutsIt(bool wide)
        {
            float width = wide ? 2400f : 1920f, right = wide ? 2232f : 1920f, foot = wide ? 1020f : 1080f, centre = 0.5f * width;
            FinishLayout finish = LayoutOf(width, wide ? 168f : 0f, wide ? 168f : 0f, wide ? 60f : 0f);
            Assert.That(finish.Title.CentreX, Is.EqualTo(centre).Within(Tolerance));
            Assert.That(finish.Title.Y, Is.EqualTo(72f).Within(Tolerance));
            Assert.That(finish.Title.H, Is.EqualTo(180f).Within(Tolerance));
            AssertRect("skip", finish.Skip, right - 276f, 36f, 240f, 144f);
            AssertRect("time", finish.Stat(0), centre - 654f, foot - 348f, 420f, 120f);
            AssertRect("level", finish.Stat(1), centre - 210f, foot - 348f, 420f, 120f);
            AssertRect("medals", finish.Stat(2), centre + 234f, foot - 348f, 420f, 120f);
            AssertRect("to the hall", finish.Button(0, 3), centre - 708f, foot - 180f, 456f, 144f);
            AssertRect("credits", finish.Button(1, 3), centre - 228f, foot - 180f, 456f, 144f);
            AssertRect("overdrive", finish.Button(2, 3), centre + 252f, foot - 180f, 456f, 144f);
            AssertRect("credits of two", finish.Button(0, 2), centre - 468f, foot - 180f, 456f, 144f);
            AssertRect("to the hall of two", finish.Button(1, 2), centre + 12f, foot - 180f, 456f, 144f);
        }

        /// <summary>Nothing lies over another part or leaves the safe rectangle: narrow and wide phones, a cut-out on one side only, a tablet.</summary>
        /// <param name="width">Width of the canvas; it is 1080 high.</param>
        /// <param name="left">Inset at the left.</param>
        /// <param name="right">Inset at the right.</param>
        /// <param name="bottom">Inset at the bottom.</param>
        [TestCase(2400f, 168f, 168f, 60f)]
        [TestCase(2348f, 166.6f, 166.6f, 56.4f)]
        [TestCase(2400f, 168f, 0f, 0f)]
        [TestCase(2400f, 0f, 168f, 0f)]
        [TestCase(1920f, 0f, 0f, 0f)]
        [TestCase(1440f, 0f, 0f, 40f)]
        public void NothingLiesOverAnything(float width, float left, float right, float bottom)
        {
            FinishLayout finish = LayoutOf(width, left, right, bottom);
            UiRect safe = UiRect.FromEdges(left, 0f, width - right, 1080f - bottom);
            for (int buttons = 2; buttons <= FinishLayout.MostButtons; buttons++)
            {
                var panel = new List<UiRect> { finish.Title, finish.Stat(0), finish.Stat(1), finish.Stat(2) };
                for (int i = 0; i < buttons; i++)
                {
                    panel.Add(finish.Button(i, buttons));
                }

                AssertApart(safe, panel);
            }

            AssertApart(safe, new List<UiRect> { finish.Skip, finish.Credits });
            Assert.That(finish.Credits.CentreX, Is.EqualTo(0.5f * width).Within(Tolerance), "the credits stand in the middle");
            Assert.That(finish.Credits.W, Is.GreaterThanOrEqualTo(800f), "room for a line");
        }

        /// <summary>The colours of the finish: words, values and the outlined letters by 4.5:1, the bars of the battery as shapes by 3:1.</summary>
        [Test]
        public void TheColoursStandOut()
        {
            Assert.That(UiTokens.Contrast(UiTokens.Cream, UiTokens.Indigo), Is.GreaterThanOrEqualTo(4.5), "words on a plate");
            Assert.That(UiTokens.Contrast(UiTokens.Amber, UiTokens.Indigo), Is.GreaterThanOrEqualTo(4.5), "values on a plate, bars that are left");
            Assert.That(UiTokens.Contrast(UiTokens.Cream, UiTokens.Ink), Is.GreaterThanOrEqualTo(4.5), "title and credits in their outline");
            Assert.That(UiTokens.Contrast(UiTokens.Coral, UiTokens.Indigo), Is.GreaterThanOrEqualTo(3.0), "a bar that falls");
            Assert.That(UiTokens.Contrast(UiTokens.Amber, UiTokens.Ink), Is.GreaterThanOrEqualTo(3.0), "a bar beside an empty place");
        }

        private static FinishLayout LayoutOf(float width, float left, float right, float bottom)
        {
            return new FinishLayout(width, UiRect.FromEdges(left, 0f, width - right, 1080f - bottom));
        }

        private static void AssertApart(in UiRect safe, List<UiRect> parts)
        {
            for (int i = 0; i < parts.Count; i++)
            {
                UiRect part = parts[i];
                bool inside = part.X >= safe.X && part.Y >= safe.Y && part.Right <= safe.Right && part.Bottom <= safe.Bottom;
                Assert.That(inside, Is.True, "part " + i + " at " + part + " in " + safe);
                for (int k = 0; k < i; k++)
                {
                    Assert.That(part.Overlaps(parts[k]), Is.False, k + " and " + i);
                }
            }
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
