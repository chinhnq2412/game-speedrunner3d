using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The plate at the top centre. In the hall it names the next zone with its hint; in a zone it names the zone and its
    /// danger and shows the way to the Bank key on its lower edge.
    /// </summary>
    internal sealed class GoalPlate
    {
        private const float LineLeft = 40f;
        private const float LineWidth = 696f;
        private const float LineY = 107f;
        private const float TextLeft = 144f;
        private const float TextWidth = 432f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly Text _number;
        private readonly Text _name;
        private readonly RectTransform _hintIcon;
        private readonly ShapeGraphic _hintShape;
        private readonly Text _hintText;
        private readonly Text _prize;
        private readonly ShapeGraphic _prizeChip;
        private readonly RectTransform _prizeMedal;
        private readonly GameObject _line;
        private readonly RectTransform _fill;
        private readonly RectTransform _marker;
        private bool _inZone;
        private int _zone = -1;
        private int _hint = -1;
        private int _needKmH = -1;
        private int _prizeShown = -1;

        public GoalPlate(UiContext ui, Transform parent)
        {
            _ui = ui;
            UiRect rect = ui.Layout.TopPlate;
            _root = HudFactory.Node("GoalPlate", parent, rect);
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            HudFactory.Shape("Plate", _root, new UiRect(0f, 0f, rect.W, rect.H),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo));
            HudFactory.Icon("Hexagon", _root, new UiRect(40f, 12f, 84f, 84f), UiIcon.Hexagon, UiTokens.Ink);
            _number = HudFactory.Label(ui, "Number", _root, new UiRect(38f, 12f, 84f, 84f), UiTokens.Button, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            _name = HudFactory.Label(ui, "Name", _root, new UiRect(TextLeft, 5f, TextWidth, 54f), UiTokens.Body, UiTokens.Cream);
            _hintShape = HudFactory.Shape("HintIcon", _root, new UiRect(TextLeft, 60f, 34f, 34f),
                (mesh, w, h) => DrawHint(mesh, h));
            _hintIcon = _hintShape.rectTransform;
            _hintText = HudFactory.Label(ui, "Hint", _root, default, UiTokens.Label, UiTokens.Cream);
            _prizeChip = HudFactory.Shape("PrizeChip", _root, default,
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Amber, 0f, 0f, 4f));
            _prizeMedal = HudFactory.Icon("Medal", _root, default, UiIcon.Medal, UiTokens.Ink).rectTransform;
            _prize = HudFactory.Label(ui, "Prize", _root, default, 48, UiTokens.Ink, TextAnchor.MiddleCenter);
            _prize.fontStyle = FontStyle.BoldAndItalic;
            _line = HudFactory.Node("Way", _root, new UiRect(0f, 0f, rect.W, rect.H)).gameObject;
            HudFactory.Shape("Track", _line.transform, new UiRect(LineLeft - 2f, LineY - 6f, LineWidth + 4f, 12f), DrawTrack);
            _fill = HudFactory.Shape("Fill", _line.transform, new UiRect(LineLeft, LineY - 3f, LineWidth, 6f),
                (mesh, w, h) => mesh.Box(0f, 0f, w, h, 0f, UiTokens.Amber)).rectTransform;
            HudFactory.Icon("Bank", _line.transform, UiRect.Around(LineLeft + LineWidth, LineY, 34f, 34f), UiIcon.Hexagon, UiTokens.Ink);
            _marker = HudFactory.Shape("Runner", _line.transform, UiRect.Around(LineLeft, LineY, 24f, 24f), DrawMarker).rectTransform;
        }

        public void Place()
        {
            HudFactory.Put(_root, _ui.Layout.TopPlate);
        }

        public void Translate()
        {
            _zone = -1;
            _prizeShown = -1;
        }

        public void SetVisible(bool visible)
        {
            _root.gameObject.SetActive(visible);
        }

        /// <summary>Fades out while something in the world needs the place, and comes back after it.</summary>
        /// <param name="away">Something is there.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void GiveWay(bool away, float dt)
        {
            float goal = away ? 0f : 1f;
            if (_group.alpha != goal)
            {
                _group.alpha = Mathf.MoveTowards(_group.alpha, goal, dt / UiTokens.FadeSeconds);
            }
        }

        /// <summary>Shows the next zone, its hint and the speed that goes with it. The Speedo has Tavi's own speed.</summary>
        public void ShowGoal(int zone, int hint, int needKmH, int prize)
        {
            if (_inZone || zone != _zone || hint != _hint || needKmH != _needKmH)
            {
                _hint = HintArt.Clamp(hint);
                _needKmH = needKmH;
                string need = needKmH > 0 ? " · " + _ui.Text.Format(TextIds.HintSpeed, needKmH) : string.Empty;
                Write(false, zone, _ui.Text.Format(TextIds.Next, NameOf(zone)), _ui.Text.Get(TextIds.Hint[_hint]), HintArt.WidthOf(_hint), need);
                _hint = hint;
            }

            ShowPrize(prize);
        }

        /// <summary>Shows the zone Tavi is in, its danger and the way through it.</summary>
        public void ShowZone(int zone, int prize, float progress)
        {
            if (!_inZone || zone != _zone)
            {
                _hint = 1;
                Write(true, zone, NameOf(zone), DangerOf(zone), 34f);
            }

            ShowPrize(prize);
            float way = Mathf.Clamp01(progress);
            _fill.localScale = new Vector3(way, 1f, 1f);
            _fill.anchoredPosition = new Vector2(LineLeft + 0.5f * LineWidth * way, -LineY);
            _marker.anchoredPosition = new Vector2(LineLeft + LineWidth * way, -LineY);
        }

        // more: the end of the line, left out when it would run into the prize.
        private void Write(bool inZone, int zone, string name, string line, float iconWidth, string more = "")
        {
            _inZone = inZone;
            _zone = zone;
            _line.SetActive(inZone);
            _number.text = zone > 0 ? NumberText.Whole(zone, false) : string.Empty;

            // In the hall both lines have room for the next larger size. In a zone the way stands below them, and the hexagon at its end.
            float nameRoom = inZone ? 50f : 57f;
            float lineRoom = inZone ? 44f : 48f;
            HudFactory.Fit(_name, name, UiTokens.Body, TextWidth, nameRoom);
            HudFactory.Put(_name.rectTransform, new UiRect(TextLeft, inZone ? 1f : 5f, TextWidth, 50f));
            float y = inZone ? 50f : 56f;
            HudFactory.Put(_hintIcon, new UiRect(TextLeft, y + 5f, iconWidth, 34f));
            float room = TextWidth - iconWidth - 8f;
            if (HudFactory.Fit(_hintText, line + more, UiTokens.Label, room, lineRoom) > room)
            {
                HudFactory.Fit(_hintText, line, UiTokens.Label, room, lineRoom);
            }

            HudFactory.Put(_hintText.rectTransform, new UiRect(TextLeft + iconWidth + 8f, y, room, 44f));
            _hintShape.Redraw();
        }

        private void ShowPrize(int prize)
        {
            if (prize != _prizeShown)
            {
                _prizeShown = prize;

                // The chip keeps its right edge and grows to the left for a long number.
                const float Right = 744f;
                const float Beside = 86f;
                float text = HudFactory.Fit(_prize, "+" + _ui.Amount(prize), 48, 72f);
                float width = Mathf.Max(156f, text + Beside);
                float x = Right - width;
                HudFactory.Put(_prizeChip.rectTransform, new UiRect(x, 16f, width, 72f));
                HudFactory.Put(_prizeMedal, new UiRect(x + 10f, 29f, 58f, 46f));
                HudFactory.Put(_prize.rectTransform, new UiRect(x + 68f, 16f, width - 80f, 72f));
                _prizeChip.Redraw();
            }
        }

        private string NameOf(int zone)
        {
            return zone >= 1 && zone <= TextIds.ZoneName.Length ? _ui.Text.Get(TextIds.ZoneName[zone - 1]) : string.Empty;
        }

        private string DangerOf(int zone)
        {
            return zone >= 1 && zone <= TextIds.ZoneDanger.Length ? _ui.Text.Get(TextIds.ZoneDanger[zone - 1]) : string.Empty;
        }

        private void DrawHint(ShapeMesh mesh, float h)
        {
            if (_inZone)
            {
                IconSet.Draw(mesh, UiIcon.Chevron, 0.5f * h, 0.5f * h, h, UiTokens.Coral);
                return;
            }

            int hint = HintArt.Clamp(_hint);
            HintArt.Draw(mesh, hint, h, HintArt.OnIndigo(hint));
        }

        private static void DrawTrack(ShapeMesh mesh, float w, float h)
        {
            mesh.Box(0f, 0f, w, h, 0.5f * h, UiTokens.Ink);
            mesh.Box(2f, 2f, w - 4f, h - 4f, 0.5f * h - 2f, UiTokens.Cream);
        }

        private static void DrawMarker(ShapeMesh mesh, float w, float h)
        {
            mesh.Disc(0.5f * w, 0.5f * h, 12f, UiTokens.Ink);
            mesh.Disc(0.5f * w, 0.5f * h, 7.5f, UiTokens.Cream);
        }
    }
}
