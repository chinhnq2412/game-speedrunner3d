using System;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The card of the chosen zone beside the map: its view, name and prize, what to look out for, whether Tavi is fast enough, and the
    /// button that starts a run there (UI_DESIGN.md section 6.6).
    /// </summary>
    internal sealed class ZonePanel
    {
        private const float Inner = 48f, Row = 504f, ViewHeight = 240f, StripHeight = 84f, Edge = 6f;
        private const float ViewRight = Inner + Row, ViewBottom = Inner + ViewHeight;
        private const float NumberSize = 64f, IconSize = 130f, PrizeSide = 86f;
        private const float DangerRoom = 58f, SpeedTop = 418f, SpeedHeight = 84f, CostTop = 490f, CostHeight = 92f;

        private readonly UiContext _ui;
        private readonly UiPictures _pictures;
        private readonly RectTransform _root;
        private readonly RawImage _view;
        private readonly ShapeGraphic _field;
        private readonly Text _number;
        private readonly Text _name;
        private readonly RectTransform _prizeChip;
        private readonly Text _prize;
        private readonly Text _danger;
        private readonly HintChip _hint;
        private readonly Text _speed;
        private readonly Text _cost;
        private readonly HudFactory.PlateButton _start;
        private int _zone = 1;
        private bool _open;

        public ZonePanel(UiContext ui, Transform parent, UiPictures pictures)
        {
            _ui = ui;
            _pictures = pictures;
            _root = HudFactory.Node("Zone", parent, default);
            UiRect place = ui.Layout.Menu.MapCard;
            HudFactory.Shape("Panel", _root, new UiRect(0f, 0f, place.W, place.H),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPanel, UiTokens.Cream, UiTokens.PanelDrop, 0f));
            _view = HudFactory.Picture("View", _root, new UiRect(Inner + Edge, Inner + Edge, Row - 2f * Edge, ViewHeight - 2f * Edge), null,
                UiTokens.Indigo);
            _field = HudFactory.Shape("Field", _root, new UiRect(Inner, Inner, Row, ViewHeight), DrawField);
            _number = HudFactory.Label(ui, "Number", _root, new UiRect(Inner + 18f, ViewBottom - Edge - StripHeight, NumberSize, StripHeight), 40,
                UiTokens.Ink, TextAnchor.MiddleCenter);
            _number.fontStyle = FontStyle.BoldAndItalic;
            _name = HudFactory.Label(ui, "Name", _root, new UiRect(Inner + 96f, ViewBottom - Edge - StripHeight, 392f, StripHeight), 48,
                UiTokens.Cream);
            _name.fontStyle = FontStyle.BoldAndItalic;
            _prizeChip = HudFactory.Shape("PrizeChip", _root, default,
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Amber, 0f, 0f, 4f)).rectTransform;
            HudFactory.Icon("Medal", _prizeChip, new UiRect(10f, 13f, 58f, 46f), UiIcon.Medal, UiTokens.Ink);
            _prize = HudFactory.Label(ui, "Prize", _prizeChip, default, 48, UiTokens.Ink);
            _prize.fontStyle = FontStyle.BoldAndItalic;
            HudFactory.Icon("Danger", _root, new UiRect(Inner, 304f, 38f, 38f), UiIcon.Chevron, UiTokens.CoralDeep);
            _danger = HudFactory.Label(ui, "DangerText", _root, new UiRect(Inner + 48f, 298f, Row - 48f, 50f), UiTokens.Body, UiTokens.Ink);
            _hint = new HintChip(ui, _root);
            _speed = HudFactory.Paragraph(ui, "Speed", _root, new UiRect(Inner, SpeedTop, Row, SpeedHeight), UiTokens.Label, UiTokens.Ink,
                TextAnchor.UpperLeft);
            _cost = HudFactory.Paragraph(ui, "Cost", _root, new UiRect(Inner, CostTop, Row, CostHeight), UiTokens.Label, UiTokens.Ink,
                TextAnchor.LowerCenter);
            _start = HudFactory.Button(ui, "Start", _root, new UiRect(Inner, 588f, Row, 144f), ButtonLook.Primary, UiIcon.Medal,
                () => ui.Raise(UiCommand.StartAtZone, _zone));
            Place();
        }

        /// <summary>Puts the panel on its place.</summary>
        public void Place()
        {
            HudFactory.Put(_root, _ui.Layout.Menu.MapCard);
        }

        /// <summary>Ignores the first taps on the button after the map opened.</summary>
        public void Guard()
        {
            _start.Button.Guard(UiTokens.GuardSeconds);
        }

        /// <summary>Writes the card of a zone.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="card">What the game says about it.</param>
        /// <param name="medals">Medals Tavi owns.</param>
        /// <param name="kmH">Tavi's speed.</param>
        public void Write(int zone, in ZoneCard card, int medals, int kmH)
        {
            _zone = zone;
            _open = card.Open;
            Texture2D view = _open ? _pictures.Zone(zone) : null;
            _view.texture = view;
            _view.color = Color.white;
            _view.gameObject.SetActive(view != null);
            _field.Redraw();
            _number.text = NumberText.Whole(zone, false);
            _number.color = HudFactory.ColourOf(_open ? UiTokens.Ink : UiTokens.LockInk);
            HudFactory.Fit(_name, _ui.Text.Get(TextIds.ZoneName[zone - 1]), 48, 392f);
            WritePrize(card.Prize);
            HudFactory.Fit(_danger, _ui.Text.Get(TextIds.ZoneDanger[zone - 1]), UiTokens.Body, Row - 48f, DangerRoom);
            float chip = _hint.Write(card.Hint, 400f);
            HudFactory.Put(_hint.Root, new UiRect(Inner, 352f, chip, HintChip.Height));
            WriteStart(card, medals);
            WriteSpeed(_ui.Text.Format(TextIds.SignYou, kmH), _ui.Text.Format(TextIds.SignNeed, card.NeedKmH));
        }

        // Both speeds in one line, or each in its own when the language or larger letters need more room. They have what the line about the
        // price leaves them, which stands at the foot of the same field.
        private void WriteSpeed(string you, string need)
        {
            float cost = _cost.text.Length > 0 ? _cost.preferredHeight : 0f;
            float room = Mathf.Max(SpeedHeight, CostTop + CostHeight - SpeedTop - cost);
            HudFactory.Put(_speed.rectTransform, new UiRect(Inner, SpeedTop, Row, room));
            HudFactory.Wrap(_speed, you + "\n" + need, UiTokens.Label, Row, room);
            int two = _speed.fontSize;
            if (HudFactory.Fit(_speed, you + " · " + need, UiTokens.Label, Row, room) > Row || _speed.fontSize < two)
            {
                HudFactory.Wrap(_speed, you + "\n" + need, UiTokens.Label, Row, room);
            }
        }

        private void WriteCost(string value)
        {
            HudFactory.Wrap(_cost, value, UiTokens.Label, Row, CostHeight);
        }

        private void WritePrize(int prize)
        {
            float text = HudFactory.Fit(_prize, "+" + _ui.Amount(prize), 48, 140f);
            float width = Mathf.Max(156f, text + PrizeSide);
            HudFactory.Put(_prizeChip, new UiRect(ViewRight - 12f - width, Inner + 12f, width, 72f));
            HudFactory.Put(_prize.rectTransform, new UiRect(74f, 0f, text, 72f));
            _prizeChip.GetComponent<ShapeGraphic>().Redraw();
        }

        private void WriteStart(in ZoneCard card, int medals)
        {
            _cost.color = HudFactory.ColourOf(UiTokens.Ink);
            if (!card.Open)
            {
                WriteCost(_ui.Text.Get(card.Built ? TextIds.ReachFirst : TextIds.FenceClosed));
                _start.Set(false, UiIcon.Lock, _ui.Text.Get(TextIds.ShopLocked));
                return;
            }

            if (card.Fee == 0)
            {
                _cost.text = string.Empty;
                _start.Set(true, UiIcon.None, _ui.Text.Get(TextIds.StartFree));
                return;
            }

            int left = medals - card.Fee;
            string start = _ui.Text.Format(TextIds.StartHere, _ui.Amount(card.Fee));
            _start.Set(left >= 0, UiIcon.Medal, start);
            if (left >= 0)
            {
                WriteCost(card.Fee == 1
                    ? _ui.Text.Format(TextIds.StartUsesOne, _ui.Amount(left))
                    : _ui.Text.Format(TextIds.StartUses, _ui.Amount(card.Fee), _ui.Amount(left)));
                return;
            }

            WriteCost(left == -1 ? _ui.Text.Get(TextIds.GearMoreOne) : _ui.Text.Format(TextIds.GearMore, _ui.Amount(-left)));
            _cost.color = HudFactory.ColourOf(UiTokens.CoralDeep);
        }

        // The field lies over the picture: the strip with the name, the frame, and the corners of the panel that round the picture off.
        private void DrawField(ShapeMesh mesh, float w, float h)
        {
            if (!_view.gameObject.activeSelf)
            {
                mesh.Box(1f, 1f, w - 2f, h - 2f, UiTokens.RadiusPlate, _open ? UiTokens.Indigo : UiTokens.Lock);
                IconSet.Draw(mesh, _open ? IconSet.Danger(_zone) : UiIcon.Lock, 0.5f * w, 22f + 0.5f * IconSize, IconSize,
                    _open ? UiTokens.Cream : UiTokens.LockInk);
            }

            float strip = h - Edge - StripHeight;
            uint fill = _open ? UiTokens.Indigo : UiTokens.LockInk;
            mesh.Blend(Edge, strip, w - 2f * Edge, StripHeight, fill, fill);
            IconSet.DrawHexagon(mesh, 18f + 0.5f * NumberSize, strip + 0.5f * StripHeight, NumberSize, _open ? UiTokens.Amber : UiTokens.Lock,
                UiTokens.Ink, 5f);
            Corner(mesh, 0f, 0f, 1f, 1f);
            Corner(mesh, w, 0f, -1f, 1f);
            Corner(mesh, w, h, -1f, -1f);
            Corner(mesh, 0f, h, 1f, -1f);
            const float Half = 0.5f * Edge;
            const float Round = UiTokens.RadiusPlate - Half;
            mesh.Begin();
            mesh.Arc(Half + Round, Half + Round, Round, Round, 180f, 270f);
            mesh.Arc(w - Half - Round, Half + Round, Round, Round, 270f, 360f);
            mesh.Arc(w - Half - Round, h - Half - Round, Round, Round, 0f, 90f);
            mesh.Arc(Half + Round, h - Half - Round, Round, Round, 90f, 180f);
            mesh.Stroke(Edge, UiTokens.Ink, true);
        }

        private static void Corner(ShapeMesh mesh, float x, float y, float right, float down)
        {
            const float Round = UiTokens.RadiusPlate;
            mesh.Frame(x, y, right, down);
            mesh.Begin();
            mesh.To(0f, 0f);
            mesh.To(Round, 0f);
            mesh.Arc(Round, Round, Round, Round, 270f, 180f);
            mesh.Fill(UiTokens.Cream);
            mesh.Frame(0f, 0f, 1f, 1f);
        }
    }
}
