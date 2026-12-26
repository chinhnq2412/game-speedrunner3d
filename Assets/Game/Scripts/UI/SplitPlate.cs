using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Takes the place of the zone plate on a plaza: BANK in amber on the left, GO FOR in aqua on the right. It is not a
    /// button; the choice is made by running.
    /// </summary>
    internal sealed class SplitPlate
    {
        private const float Padding = 44f;
        private const float Gap = 10f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly RectTransform _bank;
        private readonly RectTransform _go;
        private readonly RectTransform _bankIcon;
        private readonly RectTransform _goIcon;
        private readonly Text _bankText;
        private readonly Text _goText;
        private int _prize = -1;
        private int _next = -1;

        public SplitPlate(UiContext ui, Transform parent)
        {
            _ui = ui;
            _root = HudFactory.Layer("SplitPlate", parent);
            _bank = Half("Bank", ui.Layout.BankPlate, UiTokens.Amber, UiIcon.Medal, new Vector2(70f, 56f), out _bankIcon, out _bankText);
            _go = Half("Go", ui.Layout.GoPlate, UiTokens.Aqua, UiIcon.Go, new Vector2(52f, 52f), out _goIcon, out _goText);
        }

        public void Place()
        {
            HudFactory.Put(_bank, _ui.Layout.BankPlate);
            HudFactory.Put(_go, _ui.Layout.GoPlate);
        }

        public void Translate()
        {
            _prize = -1;
            _next = -1;
        }

        public void SetVisible(bool visible)
        {
            _root.gameObject.SetActive(visible);
        }

        /// <summary>Shows both prizes. Without a next zone only BANK is left.</summary>
        public void Show(int prize, int next)
        {
            if (prize != _prize)
            {
                _prize = prize;
                Write(_bankIcon, _bankText, TextIds.Bank, prize, _ui.Layout.BankPlate);
            }

            if (next != _next)
            {
                _next = next;
                _go.gameObject.SetActive(next > 0);
                Write(_goIcon, _goText, TextIds.GoFor, next, _ui.Layout.GoPlate);
            }
        }

        private void Write(RectTransform icon, Text text, string id, int prize, in UiRect plate)
        {
            Vector2 size = icon.sizeDelta;
            HudFactory.CentreRow(icon, size.x, size.y, Gap, text, _ui.Text.Format(id, _ui.Amount(prize)), UiTokens.Button,
                new UiRect(Padding, 0f, plate.W - 2f * Padding, plate.H));
        }

        private RectTransform Half(string name, in UiRect rect, uint fill, UiIcon icon, Vector2 iconSize, out RectTransform picture,
            out Text text)
        {
            RectTransform half = HudFactory.Node(name, _root, rect);
            HudFactory.Shape("Plate", half, new UiRect(0f, 0f, rect.W, rect.H),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, fill));
            picture = HudFactory.Icon("Icon", half, new UiRect(0f, 0f, iconSize.x, iconSize.y), icon, UiTokens.Ink).rectTransform;
            text = HudFactory.Label(_ui, "Text", half, default, UiTokens.Button, UiTokens.Ink);
            return half;
        }
    }
}
