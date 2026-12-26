using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>Look of a button with a plate.</summary>
    internal enum ButtonLook
    {
        Primary,
        Secondary,
        Danger
    }

    /// <summary>
    /// Builds the objects of the interface. Every object is placed by a rectangle in the pixels of its parent, from the top left
    /// downwards, with its pivot in the middle, so that it scales around its middle.
    /// </summary>
    internal static class HudFactory
    {
        private const float ButtonPadding = 40f;
        private const float ButtonIcon = 60f;
        private const float ButtonGap = 18f;
        private const int FitStep = 2;

        private static readonly Vector2 TopLeft = new Vector2(0f, 1f);
        private static readonly Vector2 Middle = new Vector2(0.5f, 0.5f);

        /// <summary>Turns 0xRRGGBBAA into a colour of the engine.</summary>
        public static Color ColourOf(uint colour)
        {
            return new Color32((byte)(colour >> 24), (byte)(colour >> 16), (byte)(colour >> 8), (byte)colour);
        }

        /// <summary>Creates an empty object.</summary>
        public static RectTransform Node(string name, Transform parent, in UiRect rect)
        {
            var item = new GameObject(name, typeof(RectTransform));
            item.layer = parent.gameObject.layer;
            var transform = (RectTransform)item.transform;
            transform.SetParent(parent, false);
            transform.anchorMin = TopLeft;
            transform.anchorMax = TopLeft;
            transform.pivot = Middle;
            Put(transform, rect);
            return transform;
        }

        /// <summary>Creates an empty object that always fills its parent.</summary>
        public static RectTransform Layer(string name, Transform parent)
        {
            RectTransform layer = Node(name, parent, default);
            layer.anchorMin = Vector2.zero;
            layer.anchorMax = Vector2.one;
            layer.offsetMin = Vector2.zero;
            layer.offsetMax = Vector2.zero;
            return layer;
        }

        /// <summary>Moves an object to a rectangle.</summary>
        public static void Put(RectTransform item, in UiRect rect)
        {
            item.anchoredPosition = new Vector2(rect.CentreX, -rect.CentreY);
            item.sizeDelta = new Vector2(rect.W, rect.H);
        }

        /// <summary>Creates a drawing.</summary>
        public static ShapeGraphic Shape(string name, Transform parent, in UiRect rect, Action<ShapeMesh, float, float> draw)
        {
            RectTransform item = Node(name, parent, rect);
            ShapeGraphic shape = item.gameObject.AddComponent<ShapeGraphic>();
            shape.raycastTarget = false;
            shape.Draw(draw);
            return shape;
        }

        /// <summary>Creates a picture; its colour can be changed later through the colour of the graphic when it is drawn white.</summary>
        public static ShapeGraphic Icon(string name, Transform parent, in UiRect rect, UiIcon icon, uint colour)
        {
            return Shape(name, parent, rect, (mesh, w, h) => IconSet.Draw(mesh, icon, 0.5f * w, 0.5f * h, h, colour));
        }

        /// <summary>Creates a line of text. It is never cut: a text that is too long shows instead of hiding.</summary>
        public static Text Label(UiContext ui, string name, Transform parent, in UiRect rect, int size, uint colour,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            RectTransform item = Node(name, parent, rect);
            Text text = item.gameObject.AddComponent<Text>();
            text.font = ui.Font;
            text.fontSize = size;
            text.fontStyle = StyleOf(size);
            text.color = ColourOf(colour);
            text.alignment = anchor;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            return text;
        }

        /// <summary>Creates a text that breaks into lines at the width of its rectangle.</summary>
        public static Text Paragraph(UiContext ui, string name, Transform parent, in UiRect rect, int size, uint colour,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            Text text = Label(ui, name, parent, rect, size, colour, anchor);
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            return text;
        }

        /// <summary>Writes a line and makes it smaller in steps of 2, never below 36, until it fits.</summary>
        /// <returns>The width it takes.</returns>
        public static float Fit(Text text, string value, int size, float width)
        {
            text.text = value;
            text.fontSize = size;
            float used = text.preferredWidth;
            while (used > width && text.fontSize > UiTokens.Label)
            {
                text.fontSize = Mathf.Max(UiTokens.Label, text.fontSize - FitStep);
                used = text.preferredWidth;
            }

            return used;
        }

        /// <summary>Writes a line beside an icon and centres both together.</summary>
        /// <returns>The width both take.</returns>
        public static float CentreRow(RectTransform icon, float iconWidth, float iconHeight, float gap, Text text, string value, int size,
            in UiRect area)
        {
            float before = icon != null ? iconWidth + gap : 0f;
            float width = Fit(text, value, size, area.W - before);
            float x = area.CentreX - 0.5f * (before + width);
            if (icon != null)
            {
                Put(icon, new UiRect(x, area.CentreY - 0.5f * iconHeight, iconWidth, iconHeight));
            }

            Put(text.rectTransform, new UiRect(x + before, area.Y, width, area.H));
            return before + width;
        }

        /// <summary>Creates a button with a slanted plate, a text and, if wanted, an icon.</summary>
        public static PlateButton Button(UiContext ui, string name, Transform parent, in UiRect rect, ButtonLook look, UiIcon icon,
            Action clicked)
        {
            RectTransform item = Node(name, parent, rect);
            item.gameObject.AddComponent<KitHitArea>();
            UiButton button = item.gameObject.AddComponent<UiButton>();
            RectTransform face = Node("Face", item, new UiRect(0f, 0f, rect.W, rect.H));
            var parts = new PlateButton(ui, item, face, button, look);
            parts.Plate = Shape("Plate", face, new UiRect(0f, 0f, rect.W, rect.H), parts.DrawPlate);
            if (icon != UiIcon.None)
            {
                float width = icon == UiIcon.Medal ? 1.25f * ButtonIcon : ButtonIcon;
                parts.Icon = Shape("Icon", face, new UiRect(0f, 0f, width, ButtonIcon),
                    (mesh, w, h) => IconSet.Draw(mesh, icon, 0.5f * w, 0.5f * h, h, parts.TextColour));
            }

            parts.Label = Label(ui, "Label", face, new UiRect(0f, 0f, rect.W, rect.H), UiTokens.Button, UiTokens.Ink);
            button.Configure(ui, face, parts.Plate, clicked);
            parts.Enable(true);
            return parts;
        }

        private static FontStyle StyleOf(int size)
        {
            // Kanit is not in the project yet. Its weights stand for: 800 italic from 54 up, 500 for sentences, 600 for labels.
            if (size >= UiTokens.Button)
            {
                return FontStyle.BoldAndItalic;
            }

            return size == UiTokens.Body ? FontStyle.Normal : FontStyle.Bold;
        }

        /// <summary>The parts of a button with a plate.</summary>
        internal sealed class PlateButton
        {
            private readonly UiContext _ui;
            private readonly ButtonLook _look;
            private readonly RectTransform _face;

            public PlateButton(UiContext ui, RectTransform root, RectTransform face, UiButton button, ButtonLook look)
            {
                _ui = ui;
                _face = face;
                _look = look;
                Root = root;
                Button = button;
            }

            public RectTransform Root { get; }

            public UiButton Button { get; }

            public ShapeGraphic Plate { get; set; }

            public ShapeGraphic Icon { get; set; }

            public Text Label { get; set; }

            public uint TextColour => !Button.Interactable ? UiTokens.LockInk : _look == ButtonLook.Primary ? UiTokens.Ink : UiTokens.White;

            /// <summary>Turns the button on or off, with its look.</summary>
            public void Enable(bool on)
            {
                Button.Interactable = on;
                Label.color = ColourOf(TextColour);
                Plate.Redraw();
                if (Icon != null)
                {
                    Icon.Redraw();
                }
            }

            /// <summary>Writes the text, already in the language of the player.</summary>
            public void Write(string value)
            {
                Vector2 size = _face.sizeDelta;
                RectTransform icon = Icon != null && Icon.gameObject.activeSelf ? Icon.rectTransform : null;
                float width = icon != null ? icon.sizeDelta.x : 0f;
                CentreRow(icon, width, ButtonIcon, ButtonGap, Label, value, UiTokens.Button,
                    new UiRect(ButtonPadding, 0f, size.x - 2f * ButtonPadding, size.y));
            }

            /// <summary>Writes a text of the table.</summary>
            public void Translate(string id)
            {
                Write(_ui.Text.Get(id));
            }

            public void DrawPlate(ShapeMesh mesh, float w, float h)
            {
                bool on = Button.Interactable;
                uint fill = !on ? UiTokens.Lock
                    : _look == ButtonLook.Primary ? UiTokens.Amber
                    : _look == ButtonLook.Secondary ? UiTokens.Violet
                    : UiTokens.CoralDeep;
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, fill, !on ? 0f : Button.Pressed ? 2f : UiTokens.Drop);
            }
        }
    }
}
