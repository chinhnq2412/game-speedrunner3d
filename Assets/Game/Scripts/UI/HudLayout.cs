using GameFactory.Core.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Places every fixed part of the interface (UI_DESIGN.md section 4). The canvas is 1080 high. Offsets run from the safe
    /// rectangle; what stands at the top centre uses the middle of the screen, so that it stays in line with the runner.
    /// </summary>
    public sealed class HudLayout
    {
        /// <summary>Height of the canvas.</summary>
        public const float Height = 1080f;

        /// <summary>Most entries that CopyBlocks writes.</summary>
        public const int BlockCount = 5;

        private const float Edge = 36f;
        private const float PlateTop = 24f;

        /// <summary>Places everything for one screen.</summary>
        /// <param name="width">Width of the canvas.</param>
        /// <param name="left">Unsafe pixels at the left.</param>
        /// <param name="right">Unsafe pixels at the right.</param>
        /// <param name="top">Unsafe pixels at the top.</param>
        /// <param name="bottom">Unsafe pixels at the bottom.</param>
        public HudLayout(float width, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f)
        {
            Width = width;
            Safe = UiRect.FromEdges(left, top, width - right, Height - bottom);
            float centre = 0.5f * width;
            Speedo = new UiRect(Safe.X + Edge, Safe.Y + PlateTop, 504f, 336f);
            TopPlate = new UiRect(centre - 390f, Safe.Y + PlateTop, 780f, 108f);
            BankPlate = new UiRect(TopPlate.X, TopPlate.Y, 378f, 108f);
            GoPlate = new UiRect(centre + 12f, TopPlate.Y, 378f, 108f);
            Medals = new UiRect(Safe.Right - 204f - 288f, Safe.Y + 48f, 288f, 96f);
            Pause = new UiRect(Safe.Right - Edge - 124f, Safe.Y + PlateTop, 124f, 124f);
            PauseTouch = Pause.Grow(10f);
            Stick = UiRect.Around(Safe.X + 264f, Safe.Bottom - 248f, 304f, 304f);
            Jump = UiRect.Around(Safe.Right - 230f, Safe.Bottom - 228f, 236f, 236f);
            Ring = UiRect.Around(Safe.Right - 456f, Safe.Bottom - 120f, 168f, 168f);
            Multiplier = new UiRect(Safe.X + Edge, Safe.Y + 372f, 180f, 60f);
            SparkCount = new UiRect(Safe.X + 228f, Safe.Y + 372f, 312f, 60f);
            Toast = new UiRect(Safe.X + Edge, Safe.Y + 372f, 504f, 84f);
            RingNote = new UiRect(Safe.Right - Edge - 504f, Safe.Bottom - 432f - 132f, 504f, 132f);
            Gear = new UiRect(Safe.Right - Edge - 504f, Safe.Y + 172f, 504f, 456f);
            Corridor = UiRect.FromEdges(centre - 420f, 132f, centre + 420f, Height);
        }

        /// <summary>Width of the canvas.</summary>
        public float Width { get; }

        /// <summary>The part of the canvas without cut-out and home bar.</summary>
        public UiRect Safe { get; }

        /// <summary>The Speedo.</summary>
        public UiRect Speedo { get; }

        /// <summary>The goal plate in the hall, the zone plate in a zone.</summary>
        public UiRect TopPlate { get; }

        /// <summary>Left half of the split plate.</summary>
        public UiRect BankPlate { get; }

        /// <summary>Right half of the split plate.</summary>
        public UiRect GoPlate { get; }

        /// <summary>The Medals.</summary>
        public UiRect Medals { get; }

        /// <summary>The pause button as it is drawn.</summary>
        public UiRect Pause { get; }

        /// <summary>The pause button as it is touched.</summary>
        public UiRect PauseTouch { get; }

        /// <summary>The base of the stick at rest.</summary>
        public UiRect Stick { get; }

        /// <summary>The jump button as it is drawn.</summary>
        public UiRect Jump { get; }

        /// <summary>The Spin Ring button.</summary>
        public UiRect Ring { get; }

        /// <summary>The multiplier chip.</summary>
        public UiRect Multiplier { get; }

        /// <summary>The spark count under the Speedo.</summary>
        public UiRect SparkCount { get; }

        /// <summary>A line that shows for a moment, at its least width.</summary>
        public UiRect Toast { get; }

        /// <summary>The reason why the Spin Ring is locked.</summary>
        public UiRect RingNote { get; }

        /// <summary>The panel of a sneaker stand.</summary>
        public UiRect Gear { get; }

        /// <summary>The middle of the picture, which only labels of the world may enter.</summary>
        public UiRect Corridor { get; }

        /// <summary>Makes the layout for a screen.</summary>
        /// <param name="screenWidth">Width of the screen in pixels.</param>
        /// <param name="screenHeight">Height of the screen in pixels.</param>
        /// <param name="minX">Left edge of the safe area, from the bottom left of the screen.</param>
        /// <param name="minY">Bottom edge of the safe area.</param>
        /// <param name="maxX">Right edge of the safe area.</param>
        /// <param name="maxY">Top edge of the safe area.</param>
        /// <returns>The layout; without a usable safe area the whole screen counts as safe.</returns>
        public static HudLayout FromScreen(int screenWidth, int screenHeight, float minX, float minY, float maxX, float maxY)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return new HudLayout(1920f);
            }

            float width = Height * screenWidth / screenHeight;
            if (!SafeAreaLayout.TryCalculate(screenWidth, screenHeight, minX, minY, maxX, maxY, out SafeAreaAnchors safe))
            {
                return new HudLayout(width);
            }

            return new HudLayout(width, safe.MinX * width, (1f - safe.MaxX) * width, (1f - safe.MaxY) * Height, safe.MinY * Height);
        }

        /// <summary>Places a result panel: at the right edge, in the middle from top to bottom.</summary>
        /// <param name="width">Width of the panel.</param>
        /// <param name="height">Height of the panel.</param>
        /// <returns>The place.</returns>
        public UiRect SidePanel(float width, float height)
        {
            return new UiRect(Safe.Right - Edge - width, Safe.CentreY - 0.5f * height, width, height);
        }

        /// <summary>Places a panel in the middle of the screen.</summary>
        /// <param name="width">Width of the panel.</param>
        /// <param name="height">Height of the panel.</param>
        /// <returns>The place.</returns>
        public UiRect CentrePanel(float width, float height)
        {
            return UiRect.Around(0.5f * Width, Safe.CentreY, width, height);
        }

        /// <summary>
        /// Writes the regions of the HUD that no label of the world may enter: the top band, the Speedo, the side of the stick
        /// and the side of the buttons.
        /// </summary>
        /// <param name="blocks">Receives the regions; needs room for BlockCount entries.</param>
        /// <param name="hall">True in the hall, where a name plate may come 40 px nearer to the buttons.</param>
        /// <returns>Number of entries written.</returns>
        public int CopyBlocks(UiRect[] blocks, bool hall = false)
        {
            blocks[0] = UiRect.FromEdges(0f, 0f, Width, Safe.Y + 176f);
            blocks[1] = UiRect.FromEdges(Speedo.X - 6f, 0f, Speedo.Right + 6f, Speedo.Bottom + 6f);
            blocks[2] = UiRect.FromEdges(0f, Safe.Bottom - 400f, Safe.X + 560f, Height);
            blocks[3] = UiRect.FromEdges(Safe.Right - 452f, Safe.Bottom - (hall ? 420f : 460f), Width, Height);
            blocks[4] = UiRect.FromEdges(Safe.Right - 552f, Safe.Bottom - 220f, Width, Height);
            return BlockCount;
        }
    }
}
