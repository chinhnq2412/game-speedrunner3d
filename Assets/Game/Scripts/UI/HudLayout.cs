using System;
using GameFactory.Core.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Places every fixed part of the interface (UI_DESIGN.md section 4). The canvas is 1080 high. Offsets run from the safe
    /// rectangle; what stands at the top centre uses the middle of the screen, so that it stays in line with the runner. The settings
    /// Button size and Jump side (section 8) change the controls under the thumbs and the slots beside them, and nothing else.
    /// </summary>
    /// <remarks>
    /// The sizes and centres of stick, jump button and Spin Ring are the ones that <c>ThumbControls</c> gives to the fingers. The two
    /// assemblies do not know each other: a number that changes here changes there too.
    /// </remarks>
    public sealed class HudLayout
    {
        /// <summary>Height of the canvas.</summary>
        public const float Height = 1080f;

        /// <summary>Most entries that CopyBlocks writes.</summary>
        public const int BlockCount = 5;

        private const float Edge = 36f;
        private const float PlateTop = 24f;
        private const float SlotWidth = 504f, SlotHeight = 132f;
        private const float ChaseWidth = 240f, ChaseHeight = 84f, ChaseFoot = 24f;

        // The stick has an ink ring of 6 outside its base; a slot keeps clear of it.
        private const float StickRing = 6f;

        /// <summary>Places everything for one screen.</summary>
        /// <param name="width">Width of the canvas.</param>
        /// <param name="left">Unsafe pixels at the left.</param>
        /// <param name="right">Unsafe pixels at the right.</param>
        /// <param name="top">Unsafe pixels at the top.</param>
        /// <param name="bottom">Unsafe pixels at the bottom.</param>
        /// <param name="large">Setting "Button size": Large, 120%.</param>
        /// <param name="jumpLeft">Setting "Jump side": Left. Stick, jump button, Spin Ring and the slots beside them change sides.</param>
        public HudLayout(float width, float left = 0f, float right = 0f, float top = 0f, float bottom = 0f, bool large = false,
            bool jumpLeft = false)
        {
            Width = width;
            Large = large;
            JumpLeft = jumpLeft;
            Safe = UiRect.FromEdges(left, top, width - right, Height - bottom);
            float centre = 0.5f * width;
            Speedo = new UiRect(Safe.X + Edge, Safe.Y + PlateTop, 504f, 336f);
            TopPlate = new UiRect(centre - 390f, Safe.Y + PlateTop, 780f, 108f);
            BankPlate = new UiRect(TopPlate.X, TopPlate.Y, 378f, 108f);
            GoPlate = new UiRect(centre + 12f, TopPlate.Y, 378f, 108f);
            Medals = new UiRect(Safe.Right - 204f - 288f, Safe.Y + 48f, 288f, 96f);
            Pause = new UiRect(Safe.Right - Edge - 124f, Safe.Y + PlateTop, 124f, 124f);
            PauseTouch = Pause.Grow(large ? 22f : 10f);
            float stick = large ? 365f : 304f, jump = large ? 283f : 236f, ring = large ? 202f : 168f;
            Stick = UiRect.Around(FromStickSide(264f), Safe.Bottom - 248f, stick, stick);
            Jump = UiRect.Around(FromJumpSide(large ? 178f : 230f), Safe.Bottom - 228f, jump, jump);
            Ring = UiRect.Around(FromJumpSide(large ? 436f : 456f), Safe.Bottom - (large ? 137f : 120f), ring, ring);
            Multiplier = new UiRect(Safe.X + Edge, Safe.Y + 372f, 180f, 60f);
            Safety = Multiplier;
            SparkCount = new UiRect(Safe.X + 228f, Safe.Y + 372f, 312f, 60f);
            Toast = new UiRect(Safe.X + Edge, Safe.Y + 372f, 504f, 84f);
            CoachRight = JumpSlot(Safe.Bottom - 432f - SlotHeight);
            CoachRightLow = JumpSlot(Safe.Bottom - (large ? 376f : 366f) - SlotHeight);
            CoachLeftHigh = StickSlot(Safe.Y + 372f);

            // Under the Speedo there is a toast, and the larger stick reaches higher: on a phone the slot has just the room between them.
            float lowest = Stick.Y - StickRing - SlotHeight;
            float highest = jumpLeft ? CoachLeftHigh.Y : Toast.Bottom;
            CoachLeft = StickSlot(Math.Min(Safe.Y + 468f, Math.Max(highest, lowest)));
            RingNote = CoachRight;
            Gear = new UiRect(Safe.Right - Edge - 504f, Safe.Y + 172f, 504f, 456f);
            Corridor = UiRect.FromEdges(centre - 420f, 132f, centre + 420f, Height);
            Chase = new UiRect(centre - 0.5f * ChaseWidth, Safe.Bottom - ChaseFoot - ChaseHeight, ChaseWidth, ChaseHeight);
            Menu = new MenuLayout(width, Safe);
            Finish = new FinishLayout(width, Safe);
            CoachLeftMenu = jumpLeft ? StickSlot(Menu.Grid.Bottom + 6f) : CoachLeft;
        }

        /// <summary>Width of the canvas.</summary>
        public float Width { get; }

        /// <summary>The controls have 120% of their size.</summary>
        public bool Large { get; }

        /// <summary>The jump button is at the left and the stick at the right.</summary>
        public bool JumpLeft { get; }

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

        /// <summary>The chip of the Safety bar in a zone, in the place of the multiplier. In zone 9 the battery has it.</summary>
        public UiRect Safety { get; }

        /// <summary>The spark count under the Speedo.</summary>
        public UiRect SparkCount { get; }

        /// <summary>A line that shows for a moment, at its least width.</summary>
        public UiRect Toast { get; }

        /// <summary>
        /// The slot of a coach mark on the side of the stick, below the line under the Speedo and above the stick. With the jump button at the
        /// left it is at the right, like everything named after the side "left" here.
        /// </summary>
        public UiRect CoachLeft { get; }

        /// <summary>The higher slot on the side of the stick, for the hall: free while neither a toast nor the line under the Speedo shows.</summary>
        public UiRect CoachLeftHigh { get; }

        /// <summary>
        /// The slot on the side of the stick while the menu buttons of the hall show. With the jump button at the left they stand in the way of
        /// the other two; else it is CoachLeft. On a phone it lies over the upper rim of the stick at rest, because there is no more room.
        /// </summary>
        public UiRect CoachLeftMenu { get; }

        /// <summary>The slot of a coach mark on the side of the jump button.</summary>
        public UiRect CoachRight { get; }

        /// <summary>The lower slot on the side of the jump button, for the hall: free of the menu buttons.</summary>
        public UiRect CoachRightLow { get; }

        /// <summary>The reason why the Spin Ring is locked: the slot on the side of the jump button.</summary>
        public UiRect RingNote { get; }

        /// <summary>The panel of a sneaker stand.</summary>
        public UiRect Gear { get; }

        /// <summary>The middle of the picture, which only labels of the world, the edge arrow and the marker of a danger behind Tavi may enter.</summary>
        public UiRect Corridor { get; }

        /// <summary>The marker of a danger behind Tavi: at the bottom centre, below his feet (zones-4-9/README.md section 7).</summary>
        public UiRect Chase { get; }

        /// <summary>The places of the title screen, the menu screens and the menu buttons of the hall.</summary>
        public MenuLayout Menu { get; }

        /// <summary>The places of the finish and its credits.</summary>
        public FinishLayout Finish { get; }

        /// <summary>Makes the layout for a screen.</summary>
        /// <param name="screenWidth">Width of the screen in pixels.</param>
        /// <param name="screenHeight">Height of the screen in pixels.</param>
        /// <param name="minX">Left edge of the safe area, from the bottom left of the screen.</param>
        /// <param name="minY">Bottom edge of the safe area.</param>
        /// <param name="maxX">Right edge of the safe area.</param>
        /// <param name="maxY">Top edge of the safe area.</param>
        /// <param name="large">Setting "Button size": Large.</param>
        /// <param name="jumpLeft">Setting "Jump side": Left.</param>
        /// <returns>The layout; without a usable safe area the whole screen counts as safe.</returns>
        public static HudLayout FromScreen(int screenWidth, int screenHeight, float minX, float minY, float maxX, float maxY, bool large = false,
            bool jumpLeft = false)
        {
            if (screenWidth <= 0 || screenHeight <= 0)
            {
                return new HudLayout(1920f, large: large, jumpLeft: jumpLeft);
            }

            float width = Height * screenWidth / screenHeight;
            if (!SafeAreaLayout.TryCalculate(screenWidth, screenHeight, minX, minY, maxX, maxY, out SafeAreaAnchors safe))
            {
                return new HudLayout(width, large: large, jumpLeft: jumpLeft);
            }

            return new HudLayout(width, safe.MinX * width, (1f - safe.MaxX) * width, (1f - safe.MaxY) * Height, safe.MinY * Height, large, jumpLeft);
        }

        /// <summary>Places the picture for a sound beside the plate at the top. A sound from ahead shows on both sides.</summary>
        /// <param name="side">Below 0 for the left end of the plate, else the right end.</param>
        /// <returns>The place.</returns>
        public UiRect Caption(int side)
        {
            return new UiRect(TopPlate.CentreX + (side < 0 ? -450f : 450f) - 54f, TopPlate.Y, 108f, 60f);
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
            blocks[2] = Side(FromStickSide(560f), !JumpLeft, Large ? 431f : 400f);
            blocks[3] = Side(FromJumpSide(452f), JumpLeft, hall ? 420f : 460f);
            blocks[4] = Side(FromJumpSide(552f), JumpLeft, Large ? 254f : 220f);
            return BlockCount;
        }

        // Everything from an x to the edge of the screen, down to its foot.
        private UiRect Side(float x, bool atLeft, float high)
        {
            return UiRect.FromEdges(atLeft ? 0f : x, Safe.Bottom - high, atLeft ? x : Width, Height);
        }

        private UiRect StickSlot(float y)
        {
            return Slot(JumpLeft, y);
        }

        private UiRect JumpSlot(float y)
        {
            return Slot(!JumpLeft, y);
        }

        private UiRect Slot(bool atRight, float y)
        {
            return new UiRect(atRight ? Safe.Right - Edge - SlotWidth : Safe.X + Edge, y, SlotWidth, SlotHeight);
        }

        private float FromStickSide(float distance)
        {
            return JumpLeft ? Safe.Right - distance : Safe.X + distance;
        }

        private float FromJumpSide(float distance)
        {
            return JumpLeft ? Safe.X + distance : Safe.Right - distance;
        }
    }
}
