using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The sign under a gate. On a plaza: the danger of the next zone, the hint and the speed line that explains it. In the
    /// hall, where Gate 1 always opens zone 1, only the speed line, with the number of the zone that asks for that speed.
    /// </summary>
    internal sealed class GateSign
    {
        private const float LineHeight = 58f;
        private const float ChipHeight = 60f;
        private const float RowGap = 10f;
        private const float BadgeSize = 64f;
        private const float HallBadge = 52f;
        private const float Padding = 26f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly Fader _fader;
        private readonly RectTransform _danger;
        private readonly ShapeGraphic _dangerShape;
        private readonly RectTransform _chip;
        private readonly ShapeGraphic _chipPlate;
        private readonly RectTransform _chipIcon;
        private readonly ShapeGraphic _chipIconShape;
        private readonly Text _chipText;
        private readonly RectTransform _line;
        private readonly ShapeGraphic _linePlate;
        private readonly Text _you;
        private readonly Text _need;
        private readonly RectTransform _badge;
        private readonly Text _badgeText;
        private readonly Text _dot;
        private bool _hall;
        private int _zone = -1;
        private int _hint = -1;
        private int _kmH = -1;
        private int _needKmH = -1;

        public GateSign(UiContext ui, Transform parent)
        {
            _ui = ui;
            _root = HudFactory.Node("GateSign", parent, default);
            _fader = new Fader(_root);
            _dangerShape = HudFactory.Shape("Danger", _root, new UiRect(0f, 0f, BadgeSize, BadgeSize), DrawDanger);
            _danger = _dangerShape.rectTransform;
            _chip = HudFactory.Node("Hint", _root, default);
            _chipPlate = HudFactory.Shape("Plate", _chip, default, (mesh, w, h) => HintArt.DrawChip(mesh, HintArt.Clamp(_hint), w, h));
            _chipIconShape = HudFactory.Shape("Icon", _chip, default, (mesh, w, h) =>
            {
                int hint = HintArt.Clamp(_hint);
                HintArt.Draw(mesh, hint, h, HintArt.OnChip(hint));
            });
            _chipIcon = _chipIconShape.rectTransform;
            _chipText = HudFactory.Label(ui, "Text", _chip, default, UiTokens.Label, UiTokens.Ink);
            _line = HudFactory.Node("SpeedLine", _root, default);
            _linePlate = HudFactory.Shape("Plate", _line, default,
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Cream));
            _you = HudFactory.Label(ui, "You", _line, default, UiTokens.Label, UiTokens.Ink);
            _need = HudFactory.Label(ui, "Needed", _line, default, UiTokens.Label, UiTokens.Ink);
            _dot = HudFactory.Label(ui, "Dot", _line, default, UiTokens.Label, UiTokens.Ink, TextAnchor.MiddleCenter);
            _dot.text = "·";
            _badge = HudFactory.Icon("Zone", _line, new UiRect(0f, 0f, HallBadge, HallBadge), UiIcon.Hexagon, UiTokens.Ink).rectTransform;
            _badgeText = HudFactory.Label(ui, "Number", _badge, new UiRect(-1f, 0f, HallBadge, HallBadge), UiTokens.Label, UiTokens.Ink,
                TextAnchor.MiddleCenter);
        }

        /// <summary>Size of the sign with its present texts.</summary>
        public Vector2 Size { get; private set; }

        public void Translate()
        {
            _zone = -1;
        }

        /// <summary>Writes the texts. Call it before the sign is placed, because its size follows from them.</summary>
        public void Write(bool hall, int zone, int hint, int kmH, int needKmH)
        {
            if (hall == _hall && zone == _zone && hint == _hint && kmH == _kmH && needKmH == _needKmH)
            {
                return;
            }

            _hall = hall;
            _zone = zone;
            _hint = hint;
            _kmH = kmH;
            _needKmH = needKmH;
            float top = 0f;
            float chipRow = 0f;
            _danger.gameObject.SetActive(!hall);
            _chip.gameObject.SetActive(!hall);
            if (!hall)
            {
                chipRow = WriteChip();
                top = ChipHeight + RowGap;
            }

            float line = WriteLine();
            float width = Mathf.Max(line, chipRow);
            Size = new Vector2(width, top + LineHeight);
            _root.sizeDelta = Size;
            if (!hall)
            {
                float x = 0.5f * (width - chipRow);
                HudFactory.Put(_danger, new UiRect(x, -2f, BadgeSize, BadgeSize));
                HudFactory.Put(_chip, new UiRect(x + BadgeSize + 12f, 0f, chipRow - BadgeSize - 12f, ChipHeight));
                _dangerShape.Redraw();
            }

            HudFactory.Put(_line, new UiRect(0.5f * (width - line), top, line, LineHeight));
        }

        /// <summary>Shows or hides the sign.</summary>
        public void Show(bool shown, in UiRect place, float dt)
        {
            if (shown)
            {
                HudFactory.Put(_root, place);
            }

            _fader.Tick(shown, UiTokens.FadeSeconds, dt);
        }

        private float WriteChip()
        {
            int hint = HintArt.Clamp(_hint);
            float icon = HintArt.WidthOf(hint);
            float text = HudFactory.Fit(_chipText, _ui.Text.Get(TextIds.Hint[hint]), UiTokens.Label, 420f);
            float width = 18f + icon + 10f + text + 20f;
            HudFactory.Put(_chipPlate.rectTransform, new UiRect(0f, 0f, width, ChipHeight));
            HudFactory.Put(_chipIcon, new UiRect(18f, 12f, icon, 36f));
            HudFactory.Put(_chipText.rectTransform, new UiRect(28f + icon, 0f, text, ChipHeight));
            _chipPlate.Redraw();
            _chipIconShape.Redraw();
            return BadgeSize + 12f + width;
        }

        private float WriteLine()
        {
            float you = HudFactory.Fit(_you, _ui.Text.Format(TextIds.SignYou, _kmH), UiTokens.Label, 400f);
            float need = HudFactory.Fit(_need, _ui.Text.Format(TextIds.SignNeed, _needKmH), UiTokens.Label, 400f);
            _badge.gameObject.SetActive(_hall);
            _dot.gameObject.SetActive(!_hall);
            float between = _hall ? HallBadge + 20f : 30f;
            float x = Padding;
            HudFactory.Put(_you.rectTransform, new UiRect(x, 0f, you, LineHeight));
            x += you;
            if (_hall)
            {
                _badgeText.text = NumberText.Whole(_zone, false);
                HudFactory.Put(_badge, new UiRect(x + 10f, 0.5f * (LineHeight - HallBadge), HallBadge, HallBadge));
            }
            else
            {
                HudFactory.Put(_dot.rectTransform, new UiRect(x, 0f, between, LineHeight));
            }

            x += between;
            HudFactory.Put(_need.rectTransform, new UiRect(x, 0f, need, LineHeight));
            x += need + Padding;
            HudFactory.Put(_linePlate.rectTransform, new UiRect(0f, 0f, x, LineHeight));
            _linePlate.Redraw();
            return x;
        }

        private void DrawDanger(ShapeMesh mesh, float w, float h)
        {
            mesh.Frame(0f, 0f, w / 48f, h / 48f);
            mesh.Begin();
            mesh.To(13f, 3f);
            mesh.To(35f, 3f);
            mesh.To(47f, 24f);
            mesh.To(35f, 45f);
            mesh.To(13f, 45f);
            mesh.To(1f, 24f);
            mesh.Fill(UiTokens.Cream);
            mesh.Stroke(4f, UiTokens.Ink, true);
            IconSet.Draw(mesh, IconSet.Danger(_zone), 0.5f * w, 0.5f * h, 36f, UiTokens.Ink);
        }
    }
}
