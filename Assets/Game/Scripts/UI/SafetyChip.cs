using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The Safety bar of a run (UI_DESIGN.md sections 4 and 5): a battery with one bar and "1" while the free return is there, an empty
    /// battery and "0" after it was used. It stands in the place of the multiplier, which only the hall shows.
    /// </summary>
    internal sealed class SafetyChip
    {
        private const float IconSize = 40f, Gap = 12f, Padding = 12f;
        private const int Used = 2;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly ShapeGraphic _plate;
        private readonly ShapeGraphic _icon;
        private readonly Text _text;
        private int _state = -1;

        /// <summary>Creates the chip, hidden.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent, a layer of the whole screen.</param>
        public SafetyChip(UiContext ui, Transform parent)
        {
            _ui = ui;
            UiRect rect = ui.Layout.Safety;
            _root = HudFactory.Node("Safety", parent, rect);
            _plate = HudFactory.Shape("Plate", _root, new UiRect(0f, 0f, rect.W, rect.H), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, _state == Used ? UiTokens.Lock : UiTokens.Indigo, 0f, 0f));
            _icon = HudFactory.Shape("Battery", _root, new UiRect(0f, 0f, IconSize, IconSize), (mesh, w, h) =>
                IconSet.Draw(mesh, _state == Used ? UiIcon.BatteryEmpty : UiIcon.Battery, 0.5f * w, 0.5f * h, h, Colour));
            _text = HudFactory.Label(ui, "Text", _root, default, UiTokens.Label, UiTokens.Cream);
            _root.gameObject.SetActive(false);
        }

        /// <summary>True while the chip is on the screen.</summary>
        public bool Visible => _root.gameObject.activeSelf;

        private uint Colour => _state == Used ? UiTokens.LockInk : UiTokens.Cream;

        /// <summary>Moves the chip to its place.</summary>
        public void Place()
        {
            HudFactory.Put(_root, _ui.Layout.Safety);
        }

        /// <summary>Writes the number again.</summary>
        public void Translate()
        {
            _state = -1;
        }

        /// <summary>Shows the state of the Safety bar.</summary>
        /// <param name="state">0 the option is off, 1 the free return is there, 2 it was used.</param>
        /// <param name="inRun">Whether Tavi is on his way; in the hall there is nothing to be saved from.</param>
        public void Show(int state, bool inRun)
        {
            bool shown = state != 0 && inRun;
            if (Visible != shown)
            {
                _root.gameObject.SetActive(shown);
            }

            if (!shown || state == _state)
            {
                return;
            }

            _state = state;
            UiRect rect = _ui.Layout.Safety;
            _text.color = HudFactory.ColourOf(Colour);
            HudFactory.CentreRow(_icon.rectTransform, IconSize, IconSize, Gap, _text, NumberText.Whole(state == Used ? 0 : 1, _ui.Vietnamese),
                UiTokens.Label, new UiRect(Padding, 0f, rect.W - 2f * Padding, rect.H));
            _plate.Redraw();
            _icon.Redraw();
        }
    }
}
