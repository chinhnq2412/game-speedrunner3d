using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// V14 for the title screen, the shops, the map and the menu buttons of the hall: the places of UI_DESIGN.md sections 6.1, 6.2, 6.5 and
    /// 6.6 in both frames of section 4, within 4 px.
    /// </summary>
    public sealed class MenuLayoutTests
    {
        /// <summary>Most pixels that the title of the map may be long; the pins begin behind it.</summary>
        internal const float MapTitle = 400f;

        private const float Tolerance = 4f;

        // The Crown in the picture of the map, 2400 x 1080, and the head of the co-player at the left in that of the title screen.
        private static readonly UiRect Crown = new UiRect(924f, 115f, 76f, 125f);
        private const float HeadLeft = 812f;

        /// <summary>The title screen at 2400 x 1080 and at 1920 x 1080.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void TheTitleScreenStandsWhereTheDesignPutsIt(bool wide)
        {
            HudLayout layout = LayoutOf(wide);
            MenuLayout menu = layout.Menu;
            float left = wide ? 168f : 0f;
            float right = wide ? 2232f : 1920f;
            float foot = wide ? 1020f : 1080f;
            AssertRect("title", menu.Title, left + 36f, 36f, 900f, 264f);

            // At 16 : 9 the plate of the design would lie on the cheek of a co-player.
            AssertRect("lights", menu.Lamps, left + 36f, 324f, wide ? 600f : 480f, 96f);
            Assert.That(menu.Lamps.Right, Is.LessThanOrEqualTo((0.5f * layout.Width) - 1200f + HeadLeft), "the head beside the lights");
            AssertRect("settings", menu.Settings, right - 180f, 36f, 144f, 144f);
            AssertRect("medals", menu.HomeMedals, right - 492f, 60f, 288f, 96f);
            AssertRect("progress", menu.Progress, right - 636f, foot - 372f, 600f, 120f);
            AssertRect("run", menu.Run, right - 636f, foot - 228f, 600f, 192f);
            for (int i = 0; i < MenuLayout.HomeTiles; i++)
            {
                AssertRect("button " + i, menu.HomeTile(i), left + 36f + i * 264f, foot - 204f, 240f, 168f);
            }

            AssertApart(layout, menu.Title, menu.Lamps, menu.HomeToast, menu.Settings, menu.HomeMedals, menu.Progress, menu.Run, menu.HomeTile(0),
                menu.HomeTile(1), menu.HomeTile(2));
        }

        /// <summary>Both shops at 2400 x 1080 and at 1920 x 1080; the large picture takes the room that a wide screen has more.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void TheShopsStandWhereTheDesignPutsThem(bool wide)
        {
            HudLayout layout = LayoutOf(wide);
            MenuLayout menu = layout.Menu;
            float left = (wide ? 168f : 0f) + 36f;
            float right = (wide ? 2232f : 1920f) - 36f;
            float shop = wide ? 764f : 620f;
            AssertRect("back", menu.Back, left, 36f, 144f, 144f);
            AssertRect("medals", menu.ScreenMedals, right - 288f, 60f, 288f, 96f);
            AssertRect("preview", menu.Preview, left, 204f, shop, 444f);
            AssertRect("name", menu.ShopText, left, 672f, shop, 120f);
            AssertRect("button", menu.ShopButton, left, 840f, shop, 144f);
            AssertRect("cards", menu.Cards, right - 1176f, 204f, 1176f, 780f);
            AssertApart(layout, menu.Back, menu.ScreenTitle, menu.ScreenMedals, menu.Preview, menu.ShopText, menu.ShopReason, menu.ShopButton, menu.Cards,
                menu.ScrollBar);
        }

        /// <summary>Three cards stand beside each other in the window of a shop, 24 px apart, two on a tablet, and the list ends with the last row.</summary>
        /// <param name="width">Width of the screen; it is 1080 high.</param>
        /// <param name="columns">Cards beside each other.</param>
        [TestCase(2400, 3)]
        [TestCase(1920, 3)]
        [TestCase(1440, 2)]
        public void TheCardsStandInRows(int width, int columns)
        {
            MenuLayout menu = HudLayout.FromScreen(width, 1080, 0f, 0f, width, 1080f).Menu;
            Assert.That(menu.Columns, Is.EqualTo(columns));
            for (int i = 0; i < 8; i++)
            {
                UiRect card = menu.Card(i);
                Assert.That(card.W, Is.EqualTo((1176f - 48f) / 3f).Within(0.01f), "width of card " + i);
                Assert.That(card.Right, Is.LessThanOrEqualTo(menu.Cards.W + 0.01f), "right of card " + i);
                Assert.That(card.Bottom, Is.LessThanOrEqualTo(menu.CardsHeight(8) + 0.01f), "foot of card " + i);
                for (int k = 0; k < i; k++)
                {
                    Assert.That(card.Grow(23.9f).Overlaps(menu.Card(k)), Is.False, i + " and " + k + " stand 24 px apart");
                }
            }

            Assert.That(menu.Card(7).Bottom, Is.EqualTo(menu.CardsHeight(8)).Within(0.01f), "the list ends with its last row");
        }

        /// <summary>
        /// On a tablet (4 : 3, 1440 x 1080) no part of a menu screen lies on another one. The design has no picture for it; the buttons keep their
        /// size, the shops show two cards in a row, and the pins of the map stand beside its card.
        /// </summary>
        [Test]
        public void NothingOverlapsOnATablet()
        {
            HudLayout layout = HudLayout.FromScreen(2048, 1536, 0f, 40f, 2048f, 1536f);
            MenuLayout menu = layout.Menu;
            AssertApart(layout, menu.Title, menu.Lamps, menu.HomeToast, menu.Settings, menu.HomeMedals, menu.Progress, menu.Run, menu.HomeTile(0),
                menu.HomeTile(1), menu.HomeTile(2));
            var title = new UiRect(menu.ScreenTitle.X, menu.ScreenTitle.Y, 600f, menu.ScreenTitle.H);
            AssertApart(layout, menu.Back, title, menu.ScreenMedals, menu.Preview, menu.ShopText, menu.ShopReason, menu.ShopButton, menu.Cards, menu.ScrollBar);
            AssertPins(layout, 210f);
        }

        /// <summary>
        /// The map: the card at the right, and nine pins that a finger can tell apart. Each keeps clear of the card and of the head of the screen
        /// and stands so near to its place on the hill that its line stays short.
        /// </summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void EveryPinCanBeTapped(bool wide)
        {
            HudLayout layout = LayoutOf(wide);
            MenuLayout menu = layout.Menu;
            float right = (wide ? 2232f : 1920f) - 36f;
            AssertRect("card", menu.MapCard, right - 600f, 204f, 600f, 780f);
            AssertPins(layout, 110f);
        }

        private static void AssertPins(HudLayout layout, float farthest)
        {
            MenuLayout menu = layout.Menu;

            // The word "Map" is short in both languages; MenuBuildTests measures it.
            var title = new UiRect(menu.ScreenTitle.X, menu.ScreenTitle.Y, MapTitle, menu.ScreenTitle.H);
            for (int zone = 1; zone <= MenuLayout.Zones; zone++)
            {
                UiRect pin = menu.Pin(zone);
                Assert.That(Inside(layout.Safe, pin), Is.True, "pin " + zone + " at " + pin);
                Assert.That(pin.Overlaps(menu.MapCard) || pin.Overlaps(menu.Back) || pin.Overlaps(title) || pin.Overlaps(menu.ScreenMedals), Is.False,
                    "pin " + zone + " at " + pin);
                menu.Anchor(zone, out float x, out float y);
                Assert.That(Distance(pin.CentreX, pin.CentreY, x, y), Is.LessThan(farthest), "way of pin " + zone);
                Assert.That(pin.Overlaps(CrownOf(menu)), Is.False, "pin " + zone + " at " + pin + " on the Crown");

                // A finger may miss a pin that has room around it. It never meets another one there, nor the card.
                UiRect touch = menu.PinTouch(zone);
                Assert.That(touch.W, Is.InRange(MenuLayout.PinSize, 168f), "touch of pin " + zone);
                Assert.That(touch.Overlaps(menu.MapCard) || touch.Overlaps(menu.Back), Is.False, "touch of pin " + zone + " at " + touch);
                for (int other = 1; other < zone; other++)
                {
                    UiRect next = menu.Pin(other);
                    if (touch.W > MenuLayout.PinSize)
                    {
                        Assert.That(touch.Grow(-0.1f).Overlaps(menu.PinTouch(other)), Is.False, "touch of " + zone + " and " + other);
                    }

                    Assert.That(Distance(pin.CentreX, pin.CentreY, next.CentreX, next.CentreY), Is.GreaterThanOrEqualTo(MenuLayout.PinSize), zone + " and " + other);
                }
            }

            Assert.That(menu.MapPicture.X <= 0f && menu.MapPicture.Right >= layout.Width - 0.01f, Is.True, "the picture reaches both sides: " + menu.MapPicture);
            Assert.That(menu.MapPicture.Bottom, Is.GreaterThanOrEqualTo(HudLayout.Height), "the picture reaches the foot");
        }

        /// <summary>The menu buttons of the hall keep clear of the corridor in front of Tavi and of all other parts of the HUD.</summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void TheMenuOfTheHallLeavesTheCorridorFree(bool wide)
        {
            HudLayout layout = LayoutOf(wide);
            UiRect grid = layout.Menu.Grid;
            Assert.That(Inside(layout.Safe, grid), Is.True, "inside the safe part");

            // The note of the Spin Ring is not among them: it shows only in a zone, and these buttons only in the hall.
            foreach (UiRect part in new[]
            {
                layout.Corridor, layout.Speedo, layout.TopPlate, layout.Medals, layout.PauseTouch, layout.Stick, layout.Jump, layout.Ring, layout.Multiplier,
                layout.SparkCount
            })
            {
                Assert.That(grid.Overlaps(part), Is.False, "the buttons and " + part);
            }

            for (int i = 0; i < MenuLayout.GridTiles; i++)
            {
                UiRect tile = layout.Menu.GridTile(i);
                Assert.That(tile.W, Is.GreaterThanOrEqualTo(120f));
                Assert.That(tile.H, Is.GreaterThanOrEqualTo(120f));
                Assert.That(Inside(grid, tile), Is.True, "button " + i);
                for (int k = 0; k < i; k++)
                {
                    Assert.That(tile.Overlaps(layout.Menu.GridTile(k)), Is.False, i + " and " + k);
                }
            }
        }

        // Where the Crown is on this screen.
        private static UiRect CrownOf(MenuLayout menu)
        {
            float scale = menu.MapPicture.W / 2400f;
            return new UiRect(menu.MapPicture.X + (scale * Crown.X), menu.MapPicture.Y + (scale * Crown.Y), scale * Crown.W, scale * Crown.H);
        }

        private static HudLayout LayoutOf(bool wide)
        {
            return wide ? HudLayoutTests.Wide() : HudLayoutTests.Narrow();
        }

        private static void AssertRect(string name, in UiRect rect, float x, float y, float w, float h)
        {
            Assert.That(rect.X, Is.EqualTo(x).Within(Tolerance), name + " x of " + rect);
            Assert.That(rect.Y, Is.EqualTo(y).Within(Tolerance), name + " y of " + rect);
            Assert.That(rect.W, Is.EqualTo(w).Within(Tolerance), name + " width of " + rect);
            Assert.That(rect.H, Is.EqualTo(h).Within(Tolerance), name + " height of " + rect);
        }

        private static void AssertApart(HudLayout layout, params UiRect[] parts)
        {
            for (int i = 0; i < parts.Length; i++)
            {
                Assert.That(Inside(layout.Safe, parts[i]), Is.True, "part " + i + " at " + parts[i]);
                for (int k = 0; k < i; k++)
                {
                    Assert.That(parts[i].Overlaps(parts[k]), Is.False, i + " and " + k);
                }
            }
        }

        private static bool Inside(in UiRect outer, in UiRect inner)
        {
            return inner.X >= outer.X - 0.01f && inner.Y >= outer.Y - 0.01f && inner.Right <= outer.Right + 0.01f && inner.Bottom <= outer.Bottom + 0.01f;
        }

        private static float Distance(float ax, float ay, float bx, float by)
        {
            return (float)System.Math.Sqrt((ax - bx) * (ax - bx) + (ay - by) * (ay - by));
        }
    }
}
