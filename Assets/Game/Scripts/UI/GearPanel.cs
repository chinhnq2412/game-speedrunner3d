using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The small panel at the two live sneaker stands of the hall: the pair Tavi wears at stand 1, the next pair with the one
    /// button that spends Medals at stand 2. It is not modal; Tavi walks away and it closes.
    /// </summary>
    internal sealed class GearPanel
    {
        private const float OpenDistance = 2.2f;
        private const float CloseDistance = 2.7f;
        private const float Side = 30f;
        private const float ButtonHeight = 144f;
        private const float NameWidth = 330f, NameHeight = 96f, Line = 444f, BenefitHeight = 98f, StatusHeight = 48f;

        private readonly UiContext _ui;
        private readonly GearOffer _offer;
        private readonly RectTransform _root;
        private readonly Fader _fader;
        private readonly ShapeGraphic _panel;
        private readonly Text _name;
        private readonly Text _benefit;
        private readonly Text _status;
        private readonly HudFactory.PlateButton _button;
        private int _stand;
        private int _worn = -1;
        private int _medals = -1;
        private int _writtenStand;
        private int _pair;

        public GearPanel(UiContext ui, Transform parent, GearOffer offer)
        {
            _ui = ui;
            _offer = offer;
            UiRect rect = ui.Layout.Gear;
            _root = HudFactory.Node("GearPanel", parent, rect);
            _fader = new Fader(_root);
            _panel = HudFactory.Shape("Panel", _root, new UiRect(0f, 0f, rect.W, rect.H), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPanel, UiTokens.Cream, UiTokens.PanelDrop, 0f));
            HudFactory.Shape("Sneaker", _root, new UiRect(Side, Side, 96f, 96f), (mesh, w, h) =>
            {
                mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w, UiTokens.Ink);
                mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w - UiTokens.Stroke, UiTokens.Amber);
                IconSet.Draw(mesh, UiIcon.Sneaker, 0.5f * w, 0.5f * h - 3f, 54f, UiTokens.Ink);
            });
            _name = HudFactory.Paragraph(ui, "Name", _root, new UiRect(144f, Side, NameWidth, NameHeight), UiTokens.Body, UiTokens.Ink);
            _benefit = HudFactory.Paragraph(ui, "Benefit", _root, new UiRect(Side, 133f, Line, BenefitHeight), UiTokens.Label, UiTokens.AmberDeep,
                TextAnchor.MiddleCenter);
            _status = HudFactory.Label(ui, "Status", _root, new UiRect(Side, 229f, Line, StatusHeight), UiTokens.Label, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            _button = HudFactory.Button(ui, "Get", _root, new UiRect(Side, 282f, 444f, ButtonHeight), ButtonLook.Primary, UiIcon.Medal, Buy);
        }

        /// <summary>True while the panel is on the screen.</summary>
        public bool Visible => _stand > 0;

        /// <summary>The panel on the canvas. Without a pair to show it is only as high as its one line.</summary>
        public UiRect Box
        {
            get
            {
                UiRect rect = _ui.Layout.Gear;
                return new UiRect(rect.X, rect.Y, rect.W, _offer.Has(_pair) ? rect.H : 156f);
            }
        }

        /// <summary>The button on the canvas, for the owner of touches; empty while there is none.</summary>
        public UiRect ButtonBox
        {
            get
            {
                UiRect panel = _ui.Layout.Gear;
                return !_offer.Has(_pair) ? default : new UiRect(panel.X + Side, panel.Y + 282f, 444f, ButtonHeight);
            }
        }

        public void Place()
        {
            HudFactory.Put(_root, Box);
            HudFactory.Put(_panel.rectTransform, new UiRect(0f, 0f, Box.W, Box.H));
            _panel.Redraw();
        }

        public void Translate()
        {
            _writtenStand = 0;
        }

        /// <summary>Opens at a stand and closes when Tavi walks away.</summary>
        /// <param name="allowed">True while the hall is played and no panel is open.</param>
        /// <param name="tavi">Tavi in world axes.</param>
        /// <param name="worn">Number of the pair Tavi wears, 0 while the save is not read yet.</param>
        /// <param name="medals">Medals Tavi owns.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(bool allowed, in V3 tavi, int worn, int medals, float dt)
        {
            int stand = 0;
            if (allowed && worn > 0)
            {
                stand = Near(tavi, 1) ? 1 : Near(tavi, 2) ? 2 : 0;
            }

            if (stand != _stand && stand > 0)
            {
                _button.Button.Guard(UiTokens.GuardSeconds);
            }

            _stand = stand;
            if (stand > 0 && (stand != _writtenStand || worn != _worn || medals != _medals))
            {
                _writtenStand = stand;
                _worn = worn;
                _medals = medals;
                Write();
            }

            _fader.Tick(stand > 0, UiTokens.FadeSeconds, dt);
        }

        private bool Near(in V3 tavi, int stand)
        {
            _offer.Stand(stand, out float x, out float z);
            float dx = tavi.X - x;
            float dz = tavi.Z - z;
            float reach = _stand == stand ? CloseDistance : OpenDistance;
            return dx * dx + dz * dz < reach * reach;
        }

        private void Write()
        {
            _pair = _stand == 1 ? _worn : _worn + 1;
            Place();
            if (!_offer.Has(_pair))
            {
                WriteName(TextIds.GearAll);
                _benefit.text = string.Empty;
                _status.text = string.Empty;
                _button.Root.gameObject.SetActive(false);
                return;
            }

            _button.Root.gameObject.SetActive(true);
            WriteName(TextIds.PairName[_pair - 1]);
            int sparks = _offer.Sparks(_pair);
            if (_stand == 1)
            {
                WriteBenefit(sparks == 1 ? _ui.Text.Get(TextIds.GearStepOne) : _ui.Text.Format(TextIds.GearStep, sparks));
                _status.text = string.Empty;
                SetButton(false, false, _ui.Text.Get(TextIds.GearWearing));
                return;
            }

            WriteBenefit(_ui.Text.Format(TextIds.GearNow, _offer.Sparks(_worn), sparks));
            int left = _medals - _offer.Price(_pair);
            string status = left >= 0 ? _ui.Text.Format(TextIds.GearLeft, _ui.Amount(left))
                : left == -1 ? _ui.Text.Get(TextIds.GearMoreOne)
                : _ui.Text.Format(TextIds.GearMore, _ui.Amount(-left));
            HudFactory.Fit(_status, status, UiTokens.Label, Line, StatusHeight);
            _status.color = HudFactory.ColourOf(left >= 0 ? UiTokens.Ink : UiTokens.CoralDeep);
            SetButton(left >= 0, true, _ui.Text.Format(TextIds.GearGet, _ui.Amount(_offer.Price(_pair))));
        }

        private void WriteName(string id)
        {
            HudFactory.Wrap(_name, _ui.Text.Get(id), UiTokens.Body, NameWidth, NameHeight);
        }

        private void WriteBenefit(string value)
        {
            HudFactory.Wrap(_benefit, value, UiTokens.Label, Line, BenefitHeight);
        }

        private void SetButton(bool on, bool medal, string text)
        {
            _button.Icon.gameObject.SetActive(medal);
            _button.Enable(on);
            _button.Write(text);
        }

        private void Buy()
        {
            if (_stand == 2)
            {
                _ui.Raise(UiCommand.BuySneakers, _pair);
            }
        }
    }
}
