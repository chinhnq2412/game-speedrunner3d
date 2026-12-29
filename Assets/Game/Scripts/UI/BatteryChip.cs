using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The battery of zone 9 (zones-4-9/README.md section 7): on the plate of the Safety bar a battery with three bars, or four with the Safety
    /// bar. The places of lost bars stay visible, and a bar that is lost falls out of it.
    /// </summary>
    internal sealed class BatteryChip
    {
        private const float High = 38f, Wall = 4f, Room = 4f, BarWidth = 24f, BarGap = 6f, Tip = 8f, TipHigh = 16f;
        private const float BarTop = Wall + Room, BarHigh = High - 2f * BarTop;

        // Far enough to leave the plate at its foot.
        private const float FallWay = 56f;

        private readonly UiContext _ui;
        private readonly BatteryHold _hold = new BatteryHold();
        private readonly RectTransform _root;
        private readonly ShapeGraphic _battery;
        private readonly ShapeGraphic _lost;
        private readonly CanvasGroup _lostGroup;
        private Vector2 _rest;
        private float _fallen;

        /// <summary>Creates the chip, hidden.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent, a layer of the whole screen.</param>
        public BatteryChip(UiContext ui, Transform parent)
        {
            _ui = ui;
            UiRect rect = ui.Layout.Safety;
            _root = HudFactory.Node("Battery", parent, rect);
            HudFactory.Shape("Plate", _root, new UiRect(0f, 0f, rect.W, rect.H), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Indigo, 0f, 0f));
            _battery = HudFactory.Shape("Bars", _root, default, DrawBattery);
            _lost = HudFactory.Shape("Lost", _root, default, DrawLost);
            _lostGroup = _lost.gameObject.AddComponent<CanvasGroup>();
            _root.gameObject.SetActive(false);
        }

        /// <summary>True while the chip is on the screen.</summary>
        public bool Visible => _root.gameObject.activeSelf;

        /// <summary>Moves the chip to its place.</summary>
        public void Place()
        {
            HudFactory.Put(_root, _ui.Layout.Safety);
        }

        /// <summary>Shows the battery.</summary>
        /// <param name="bars">Bars that are left.</param>
        /// <param name="full">Bars at the start of the zone; 0 hides the chip.</param>
        /// <param name="seen">The HUD is fully there, so a bar that falls is seen.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(int bars, int full, bool seen, float dt)
        {
            bool changed = _hold.Tick(bars, full, seen, _ui.LessMotion, dt);
            bool shown = _hold.Full > 0;
            if (Visible != shown)
            {
                _root.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            if (changed)
            {
                Draw();
            }

            if (_fallen != _hold.Fall)
            {
                Fall();
            }
        }

        private static float WidthOf(int bars)
        {
            return 2f * BarTop + bars * BarWidth + (bars - 1) * BarGap;
        }

        private void Draw()
        {
            UiRect rect = _ui.Layout.Safety;
            UiRect place = UiRect.Around(0.5f * rect.W, 0.5f * rect.H, WidthOf(_hold.Full) + Tip, High);
            HudFactory.Put(_battery.rectTransform, place);
            HudFactory.Put(_lost.rectTransform, place);
            _rest = _lost.rectTransform.anchoredPosition;
            _lost.gameObject.SetActive(_hold.Falling > 0);
            _battery.Redraw();
            _lost.Redraw();
            Fall();
        }

        // It gets faster on its way down, and it is gone when it has left the plate.
        private void Fall()
        {
            _fallen = _hold.Fall;
            float way = _fallen * _fallen;
            _lost.rectTransform.anchoredPosition = _rest - new Vector2(0f, FallWay * way);
            _lostGroup.alpha = 1f - way;
        }

        private void DrawBattery(ShapeMesh mesh, float w, float h)
        {
            float body = w - Tip;
            mesh.Box(body - Wall, 0.5f * (h - TipHigh), Tip + Wall, TipHigh, Wall, UiTokens.Cream);
            mesh.Box(0f, 0f, body, h, 2f * Wall, UiTokens.Cream);
            mesh.Box(Wall, Wall, body - 2f * Wall, h - 2f * Wall, Wall, UiTokens.Indigo);
            for (int i = 0; i < _hold.Full; i++)
            {
                Bar(mesh, i, i < _hold.Left ? UiTokens.Amber : UiTokens.Ink);
            }
        }

        private void DrawLost(ShapeMesh mesh, float w, float h)
        {
            for (int i = _hold.Left; i < _hold.Left + _hold.Falling; i++)
            {
                Bar(mesh, i, UiTokens.Coral);
            }
        }

        private static void Bar(ShapeMesh mesh, int index, uint colour)
        {
            mesh.Box(BarTop + index * (BarWidth + BarGap), BarTop, BarWidth, BarHigh, 2f, colour);
        }
    }
}
