using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A row of the settings: a darker field, its name at the left and a control at the right (UI_DESIGN.md section 6.10). A row reads its
    /// value where the game reads it, so it always shows what is saved.
    /// </summary>
    internal abstract class SettingRow
    {
        /// <summary>Size of a row.</summary>
        public const float Width = 804f, Height = 132f;

        /// <summary>From the edge of the row to its parts, and between two parts.</summary>
        protected const float Padding = 24f, Gap = 16f;

        /// <summary>Height in which a finger meets a control: it reaches a little beyond the row.</summary>
        protected const float TouchHeight = 144f;

        /// <summary>Room for the lines of a text from top to bottom.</summary>
        protected const float TextRoom = 128f;

        private readonly ShapeGraphic _fill;
        private readonly string _labelId;
        private bool _disabled;

        /// <summary>Creates the field and the name.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The page.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="x">Left edge on the page.</param>
        /// <param name="y">Top edge on the page.</param>
        /// <param name="labelId">Id of the name.</param>
        protected SettingRow(UiContext ui, Transform parent, string name, float x, float y, string labelId)
        {
            Ui = ui;
            _labelId = labelId;
            Root = HudFactory.Node(name, parent, new UiRect(x, y, Width, Height));
            _fill = HudFactory.Shape("Fill", Root, new UiRect(0f, 0f, Width, Height),
                (mesh, w, h) => mesh.Box(0f, 0f, w, h, UiTokens.RadiusPlate, _disabled ? UiTokens.Lock : UiTokens.CreamInset));
            Label = HudFactory.Paragraph(ui, "Label", Root, default, UiTokens.Body, UiTokens.Ink);
        }

        /// <summary>True while the page of the row shows.</summary>
        public bool Shown => Root.gameObject.activeInHierarchy;

        /// <summary>The shared context.</summary>
        protected UiContext Ui { get; }

        /// <summary>The row on its page.</summary>
        protected RectTransform Root { get; }

        /// <summary>The name of the setting.</summary>
        protected Text Label { get; }

        /// <summary>The name in the present language.</summary>
        protected string LabelText => Ui.Text.Get(_labelId);

        /// <summary>Colour of the texts of the row.</summary>
        protected Color TextColour => HudFactory.ColourOf(_disabled ? UiTokens.LockInk : UiTokens.Ink);

        /// <summary>Writes all texts and shows the present value.</summary>
        public abstract void Write();

        /// <summary>Lets the control ignore fingers for a moment.</summary>
        /// <param name="seconds">How long.</param>
        public abstract void Guard(float seconds);

        /// <summary>Shows the row on its page, or takes it away.</summary>
        /// <param name="shown">True to show it.</param>
        public void Show(bool shown)
        {
            Root.gameObject.SetActive(shown);
        }

        /// <summary>Puts the row on another place.</summary>
        /// <param name="page">The page.</param>
        /// <param name="x">Left edge on the page.</param>
        /// <param name="y">Top edge on the page.</param>
        public void Move(Transform page, float x, float y)
        {
            Root.SetParent(page, false);
            HudFactory.Put(Root, new UiRect(x, y, Width, Height));
        }

        /// <summary>Gives the row the look of one that can be used or not.</summary>
        protected void Disable(bool disabled)
        {
            if (_disabled != disabled)
            {
                _disabled = disabled;
                _fill.Redraw();
            }

            Label.color = TextColour;
        }

        /// <summary>Writes the name into one or two lines at the left.</summary>
        /// <param name="room">Its width.</param>
        protected void WriteLabel(float room)
        {
            HudFactory.Wrap(Label, LabelText, UiTokens.Body, room, TextRoom);
            HudFactory.Put(Label.rectTransform, new UiRect(Padding, 0.5f * (Height - TextRoom), room, TextRoom));
        }
    }
}
