using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The chip that says whether Tavi is fast enough for a zone: ready, risky or too fast.</summary>
    internal sealed class HintChip
    {
        /// <summary>Height of the chip.</summary>
        public const float Height = 60f;

        private readonly UiContext _ui;
        private readonly ShapeGraphic _plate;
        private readonly ShapeGraphic _icon;
        private readonly Text _text;
        private int _hint;

        public HintChip(UiContext ui, Transform parent)
        {
            _ui = ui;
            Root = HudFactory.Node("Hint", parent, default);
            _plate = HudFactory.Shape("Plate", Root, default, (mesh, w, h) => HintArt.DrawChip(mesh, _hint, w, h));
            _icon = HudFactory.Shape("Icon", Root, default, (mesh, w, h) => HintArt.Draw(mesh, _hint, h, HintArt.OnChip(_hint)));
            _text = HudFactory.Label(ui, "Text", Root, default, UiTokens.Label, UiTokens.Ink);
        }

        public RectTransform Root { get; }

        /// <summary>Writes the hint. Put the chip on its place afterwards.</summary>
        /// <param name="hint">0 ready, 1 risky, 2 too fast.</param>
        /// <param name="most">Room for the text.</param>
        /// <returns>Width of the chip.</returns>
        public float Write(int hint, float most)
        {
            _hint = HintArt.Clamp(hint);
            float icon = HintArt.WidthOf(_hint);
            float text = HudFactory.Fit(_text, _ui.Text.Get(TextIds.Hint[_hint]), UiTokens.Label, most);
            float width = 18f + icon + 10f + text + 20f;
            HudFactory.Put(_plate.rectTransform, new UiRect(0f, 0f, width, Height));
            HudFactory.Put(_icon.rectTransform, new UiRect(18f, 12f, icon, 36f));
            HudFactory.Put(_text.rectTransform, new UiRect(28f + icon, 0f, text, Height));
            _plate.Redraw();
            _icon.Redraw();
            return width;
        }
    }
}
