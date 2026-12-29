using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Places the title screen, the shops, the map and the menu buttons of the hall (UI_DESIGN.md sections 6.1, 6.2, 6.5 and 6.6). The
    /// canvas is 1080 high; offsets run from the safe rectangle.
    /// </summary>
    public sealed class MenuLayout
    {
        /// <summary>Zones on the map.</summary>
        public const int Zones = 9;

        /// <summary>Menu buttons on the title screen and in the hall.</summary>
        public const int HomeTiles = 3, GridTiles = 4;

        /// <summary>Size of a pin on the map.</summary>
        public const float PinSize = 108f;

        private const float Edge = 36f, Gap = 24f, BodyTop = 204f;
        private const float CardColumn = 400f, CardRow = 402f, LeastShop = 420f, ShopGaps = 124f, TilesAndGaps = 864f, ButtonWidth = 600f;
        private const float LargestPinTouch = 168f;
        private const float MapScale = 1.2f, MapWidth = 2400f * MapScale, MapHeight = 1080f * MapScale, MapFoot = 950f, MapCardWidth = 600f;
        private const float PinDistance = 122f, PinPull = 0.06f;
        private const int PinRounds = 80;

        // The road of zone 5 runs behind the top of the hill, where the picture does not show it: measured there its pin would lie on the Crown.
        // Its point is the rim over the beginning of that road, and its pin stands so far aside, clear of the Crown and of its name.
        private const int HiddenZone = 5;
        private const float HiddenPinRight = 90f, HiddenPinDown = -48f;

        // The head of the co-player at the left of the title picture begins this far from its middle. Where the plate of the lights would lie on
        // it, at 16 : 9, the plate is only as long as its row of lights. On a tablet that does not help, and it keeps its size.
        private const float HeadLeft = 396f, LampsWide = 600f, LampsShort = 480f;

        // Places of the zones in the picture of the map, as shares of its width and height: x and y of zone 1, of zone 2 and so on
        // (preview/assets/map.json, measured in the render; but see HiddenZone).
        private static readonly float[] Anchors =
        {
            0.4869f, 0.845f, 0.6132f, 0.7466f, 0.6665f, 0.5699f, 0.6295f, 0.3687f, 0.5562f, 0.2432f, 0.3884f, 0.3403f, 0.448f, 0.538f,
            0.5987f, 0.3546f, 0.4364f, 0.346f
        };

        private readonly float[] _pinX = new float[Zones];
        private readonly float[] _pinY = new float[Zones];
        private readonly UiRect _homeTile;

        /// <summary>Places everything for one screen.</summary>
        /// <param name="width">Width of the canvas.</param>
        /// <param name="safe">The part of the canvas without cut-out and home bar.</param>
        public MenuLayout(float width, in UiRect safe)
        {
            float left = safe.X + Edge;
            float right = safe.Right - Edge;
            float foot = safe.Bottom - Edge;
            Title = new UiRect(left, safe.Y + 36f, 900f, 264f);
            float free = 0.5f * width - HeadLeft - left;
            Lamps = new UiRect(left, safe.Y + 324f, free >= LampsShort && free < LampsWide ? LampsShort : LampsWide, 96f);
            HomeToast = new UiRect(left, safe.Y + 444f, 504f, 84f);
            Settings = new UiRect(right - 144f, safe.Y + 36f, 144f, 144f);
            HomeMedals = new UiRect(safe.Right - 204f - 288f, safe.Y + 60f, 288f, 96f);

            // On a tablet the three buttons at the left leave RUN a little less than its 600.
            float run = Math.Min(ButtonWidth, safe.W - TilesAndGaps);
            Progress = new UiRect(right - run, safe.Bottom - 252f - 120f, run, 120f);
            Run = new UiRect(right - run, foot - 192f, run, 192f);
            _homeTile = new UiRect(left, foot - 168f, 240f, 168f);
            Grid = new UiRect(right - 408f, safe.Y + 192f, 408f, 312f);
            Back = new UiRect(left, safe.Y + 36f, 144f, 144f);
            ScreenTitle = new UiRect(safe.X + 204f, safe.Y + 63f, 900f, 90f);
            ScreenMedals = new UiRect(right - 288f, safe.Y + 60f, 288f, 96f);
            Columns = safe.W - CardsOf(3) - ShopGaps >= LeastShop ? 3 : 2;
            float cards = CardsOf(Columns);
            float shop = Math.Max(LeastShop, safe.W - cards - ShopGaps);
            Preview = new UiRect(left, safe.Y + BodyTop, shop, 444f);
            ShopText = new UiRect(left, safe.Y + 672f, shop, 120f);
            ShopReason = new UiRect(left, safe.Y + 792f, shop, 46f);
            ShopButton = new UiRect(left, safe.Y + 840f, shop, 144f);
            Cards = new UiRect(right - cards, safe.Y + BodyTop, cards, 780f);
            ScrollBar = new UiRect(safe.Right - 18f, safe.Y + BodyTop, 12f, 780f);
            MapCard = new UiRect(right - MapCardWidth, safe.Y + BodyTop, MapCardWidth, 780f);
            MapPicture = PlaceMap(width, safe);
            SpreadPins(safe);
        }

        /// <summary>Cards beside each other in a shop: three, and two on a screen as narrow as a tablet's.</summary>
        public int Columns { get; }

        /// <summary>The two lines of the title.</summary>
        public UiRect Title { get; }

        /// <summary>The plate with the nine city lights.</summary>
        public UiRect Lamps { get; }

        /// <summary>A line that shows for a moment on the title screen, below the lights.</summary>
        public UiRect HomeToast { get; }

        /// <summary>The settings button of the title screen.</summary>
        public UiRect Settings { get; }

        /// <summary>The Medals on the title screen.</summary>
        public UiRect HomeMedals { get; }

        /// <summary>The plate with level and speed.</summary>
        public UiRect Progress { get; }

        /// <summary>RUN.</summary>
        public UiRect Run { get; }

        /// <summary>The menu buttons in the hall, all together.</summary>
        public UiRect Grid { get; }

        /// <summary>The Back button of a menu screen.</summary>
        public UiRect Back { get; }

        /// <summary>The title of a menu screen.</summary>
        public UiRect ScreenTitle { get; }

        /// <summary>The Medals on a menu screen.</summary>
        public UiRect ScreenMedals { get; }

        /// <summary>The large picture of a shop.</summary>
        public UiRect Preview { get; }

        /// <summary>Name and benefit under the large picture.</summary>
        public UiRect ShopText { get; }

        /// <summary>The line over the button of a shop.</summary>
        public UiRect ShopReason { get; }

        /// <summary>The one button of a shop that spends or changes.</summary>
        public UiRect ShopButton { get; }

        /// <summary>The window to the cards of a shop.</summary>
        public UiRect Cards { get; }

        /// <summary>The bar beside the cards.</summary>
        public UiRect ScrollBar { get; }

        /// <summary>The card of the chosen zone.</summary>
        public UiRect MapCard { get; }

        /// <summary>The picture of the map; it is larger than the screen.</summary>
        public UiRect MapPicture { get; }

        /// <summary>Returns a menu button of the title screen.</summary>
        /// <param name="index">0 map, 1 sneakers, 2 trails.</param>
        /// <returns>Its place.</returns>
        public UiRect HomeTile(int index)
        {
            return new UiRect(_homeTile.X + index * (_homeTile.W + Gap), _homeTile.Y, _homeTile.W, _homeTile.H);
        }

        /// <summary>Returns a menu button of the hall.</summary>
        /// <param name="index">0 and 1 in the upper row, 2 and 3 in the lower one.</param>
        /// <returns>Its place on the canvas.</returns>
        public UiRect GridTile(int index)
        {
            return new UiRect(Grid.X + index % 2 * (192f + Gap), Grid.Y + index / 2 * (144f + Gap), 192f, 144f);
        }

        /// <summary>Returns the card of an item inside the list of a shop.</summary>
        /// <param name="index">Number of the card from 0.</param>
        /// <returns>Its place from the top left of the list.</returns>
        public UiRect Card(int index)
        {
            return new UiRect(index % Columns * CardColumn, index / Columns * CardRow, CardColumn - Gap, CardRow - Gap);
        }

        /// <summary>Returns the height of a list of cards.</summary>
        /// <param name="count">Number of cards.</param>
        /// <returns>Pixels.</returns>
        public float CardsHeight(int count)
        {
            return (count + Columns - 1) / Columns * CardRow - Gap;
        }

        /// <summary>Returns the pin of a zone. Pins keep a finger's width from each other.</summary>
        /// <param name="zone">1 to 9.</param>
        /// <returns>Its place.</returns>
        public UiRect Pin(int zone)
        {
            return UiRect.Around(_pinX[zone - 1], _pinY[zone - 1], PinSize, PinSize);
        }

        /// <summary>Returns the place in which a finger meets a pin: larger than the pin as far as the others and the card leave room.</summary>
        /// <param name="zone">1 to 9.</param>
        /// <returns>A square around the pin.</returns>
        public UiRect PinTouch(int zone)
        {
            float x = _pinX[zone - 1];
            float y = _pinY[zone - 1];
            float size = Math.Min(LargestPinTouch, 2f * (MapCard.X - x));
            for (int i = 0; i < Zones; i++)
            {
                if (i != zone - 1)
                {
                    size = Math.Min(size, Math.Max(Math.Abs(_pinX[i] - x), Math.Abs(_pinY[i] - y)));
                }
            }

            size = Math.Max(PinSize, size);
            return UiRect.Around(x, y, size, size);
        }

        /// <summary>Returns the point of the picture that a pin belongs to.</summary>
        /// <param name="zone">1 to 9.</param>
        /// <param name="x">Pixels from the left.</param>
        /// <param name="y">Pixels from the top.</param>
        public void Anchor(int zone, out float x, out float y)
        {
            OnMap(Anchors[2 * zone - 2], Anchors[2 * zone - 1], out x, out y);
        }

        /// <summary>Returns the name tag of the hall or of the Crown.</summary>
        /// <param name="crown">True for the Crown.</param>
        /// <returns>Its place.</returns>
        public UiRect MapTag(bool crown)
        {
            OnMap(crown ? 0.5f : 0.3921f, crown ? 0.2115f : 0.8267f, out float x, out float y);
            return UiRect.Around(crown ? x : x - 70f, crown ? y - 66f : y + 62f, 420f, 46f);
        }

        // Zone 1 stands at the foot of the screen, and the hill in the middle of what the card leaves free.
        private static UiRect PlaceMap(float width, in UiRect safe)
        {
            float free = safe.X + Edge + 0.5f * (safe.W - 2f * Edge - MapCardWidth - Gap);
            float middle = Math.Max(free, width - 0.5f * MapWidth);
            return new UiRect(middle - 0.5f * MapWidth, MapFoot - Anchors[1] * MapHeight, MapWidth, MapHeight);
        }

        private void OnMap(float shareX, float shareY, out float x, out float y)
        {
            x = MapPicture.X + shareX * MapPicture.W;
            y = MapPicture.Y + shareY * MapPicture.H;
        }

        private static float CardsOf(int columns)
        {
            return columns * CardColumn - Gap;
        }

        // Where a pin wants to stand: at its point, and that of the hidden zone beside it. Below the head of a narrow screen it has no room there.
        private void Home(int zone, out float x, out float y)
        {
            Anchor(zone, out x, out y);
            if (zone == HiddenZone && Columns == 3)
            {
                x += HiddenPinRight;
                y += HiddenPinDown;
            }
        }

        // Pins that stand too near push each other away, and each is pulled back a little to its own place. On a narrow screen the card covers
        // a part of the hill; its pins stand beside the card then, and below the head of the screen.
        private void SpreadPins(in UiRect safe)
        {
            const float half = 0.5f * PinSize;
            float left = safe.X + Edge + half;
            float right = MapCard.X - Gap - half;
            float top = Columns < 3 ? safe.Y + BodyTop + half : 0f;
            for (int i = 0; i < Zones; i++)
            {
                Home(i + 1, out _pinX[i], out _pinY[i]);
            }

            for (int round = 0; round < PinRounds; round++)
            {
                for (int i = 0; i < Zones; i++)
                {
                    for (int j = i + 1; j < Zones; j++)
                    {
                        Part(i, j);
                    }
                }

                for (int i = 0; i < Zones; i++)
                {
                    Home(i + 1, out float x, out float y);
                    _pinX[i] = Math.Min(right, Math.Max(left, _pinX[i] + (x - _pinX[i]) * PinPull));
                    _pinY[i] = Math.Max(top, _pinY[i] + (y - _pinY[i]) * PinPull);
                }
            }
        }

        private void Part(int i, int j)
        {
            float dx = _pinX[j] - _pinX[i];
            float dy = _pinY[j] - _pinY[i];
            float distance = Math.Max(1f, (float)Math.Sqrt(dx * dx + dy * dy));
            if (distance >= PinDistance)
            {
                return;
            }

            float push = 0.5f * (PinDistance - distance) / distance;
            _pinX[i] -= dx * push;
            _pinY[i] -= dy * push;
            _pinX[j] += dx * push;
            _pinY[j] += dy * push;
        }
    }
}
