using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>A row with a button. Where the button cannot be used, the row is grey and the reason stands in its place.</summary>
    internal sealed class ActionRow : SettingRow
    {
        private const float ButtonWidth = 380f, ButtonHeight = 108f, LabelBesideReason = 300f;

        private readonly string _buttonId;
        private readonly UiIcon _icon;
        private readonly HudFactory.PlateButton _button;
        private readonly Text _reason;

        /// <summary>Creates the row.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The page.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="x">Left edge on the page.</param>
        /// <param name="y">Top edge on the page.</param>
        /// <param name="labelId">Id of the name.</param>
        /// <param name="buttonId">Id of the text on the button.</param>
        /// <param name="look">Look of the button.</param>
        /// <param name="icon">Icon of the button, or None.</param>
        /// <param name="clicked">What it does.</param>
        public ActionRow(UiContext ui, Transform parent, string name, float x, float y, string labelId, string buttonId, ButtonLook look,
            UiIcon icon, Action clicked)
            : base(ui, parent, name, x, y, labelId)
        {
            _buttonId = buttonId;
            _icon = icon;
            _button = HudFactory.Button(ui, "Button", Root,
                new UiRect(Width - Padding - ButtonWidth, 0.5f * (Height - ButtonHeight) - 0.5f * UiTokens.Drop, ButtonWidth, ButtonHeight), look, icon, clicked);

            // The plate is lower than a finger needs; the place that answers reaches beyond it.
            float beyond = 0.5f * (ButtonHeight - TouchHeight);
            _button.Root.GetComponent<KitHitArea>().raycastPadding = new Vector4(0f, beyond, 0f, beyond);
            _reason = HudFactory.Paragraph(ui, "Reason", Root, default, UiTokens.Label, UiTokens.LockInk, TextAnchor.MiddleRight);
        }

        /// <summary>Id of the reason why the button cannot be used, or null.</summary>
        public string Reason { get; set; }

        /// <summary>The button has done its work: it rests and shows a tick. It needs an icon for that.</summary>
        public bool Done { get; set; }

        /// <inheritdoc/>
        public override void Write()
        {
            bool usable = Reason == null;
            Disable(!usable);
            _button.Root.gameObject.SetActive(usable);
            _reason.gameObject.SetActive(!usable);
            if (!usable)
            {
                const float Room = Width - 2f * Padding - LabelBesideReason - Gap;
                WriteLabel(LabelBesideReason);
                HudFactory.Wrap(_reason, Ui.Text.Get(Reason), UiTokens.Label, Room, TextRoom);
                HudFactory.Put(_reason.rectTransform, new UiRect(Width - Padding - Room, 0.5f * (Height - TextRoom), Room, TextRoom));
                return;
            }

            WriteLabel(Width - 2f * Padding - ButtonWidth - Gap);
            if (_icon == UiIcon.None)
            {
                _button.Translate(_buttonId);
            }
            else
            {
                _button.Set(!Done, Done ? UiIcon.Tick : _icon, Ui.Text.Get(_buttonId));
            }
        }

        /// <inheritdoc/>
        public override void Guard(float seconds)
        {
            _button.Button.Guard(seconds);
        }
    }
}
