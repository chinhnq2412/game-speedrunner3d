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
        private static readonly char[] WordEnds = { ' ', '\n' };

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

        /// <summary>Creates a picture from a file. Without the file it is a plain field.</summary>
        public static RawImage Picture(string name, Transform parent, in UiRect rect, Texture texture, uint without)
        {
            RectTransform item = Node(name, parent, rect);
            RawImage picture = item.gameObject.AddComponent<RawImage>();
            picture.texture = texture;
            picture.color = texture != null ? Color.white : ColourOf(without);
            picture.raycastTarget = false;
            return picture;
        }

        /// <summary>Creates a full layer that is drawn and touched by itself, so that a change in it leaves the others alone.</summary>
        public static RectTransform Sheet(string name, Transform parent, out CanvasGroup group)
        {
            RectTransform sheet = Layer(name, parent);
            sheet.gameObject.AddComponent<Canvas>();
            sheet.gameObject.AddComponent<GraphicRaycaster>();
            group = sheet.gameObject.AddComponent<CanvasGroup>();
            return sheet;
        }

        /// <summary>Gives a text the ink outline of a title and the ink edge below it.</summary>
        public static void Title(Text text, float outline, float drop)
        {
            text.gameObject.AddComponent<InkOutline>().Configure(outline);
            Shadow edge = text.gameObject.AddComponent<Shadow>();
            edge.effectColor = ColourOf(UiTokens.Ink);
            edge.effectDistance = new Vector2(0f, -drop);
        }

        /// <summary>Creates a line of text. It is never cut: a text that is too long shows instead of hiding.</summary>
        public static Text Label(UiContext ui, string name, Transform parent, in UiRect rect, int size, uint colour,
            TextAnchor anchor = TextAnchor.MiddleLeft)
        {
            RectTransform item = Node(name, parent, rect);
            UiText text = item.gameObject.AddComponent<UiText>();
            text.font = ui.Font;
            text.Configure(ui, size);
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

        /// <summary>
        /// Writes a line in the size of the setting "Text size", or in the next smaller step that has room. A line that is still too long gets
        /// smaller in steps of 2, never below 36.
        /// </summary>
        /// <param name="text">The text.</param>
        /// <param name="value">What it says.</param>
        /// <param name="size">Its normal size.</param>
        /// <param name="width">Room from left to right.</param>
        /// <param name="height">Room from top to bottom; 0 when even the largest size has enough.</param>
        /// <returns>The width it takes.</returns>
        public static float Fit(Text text, string value, int size, float width, float height = 0f)
        {
            text.text = value;
            int step = TextSteps.StepFor(size, StepOf(text), height);
            text.fontSize = TextSteps.Size(size, step);
            float used = text.preferredWidth;
            while (used > width && step > 0)
            {
                text.fontSize = TextSteps.Size(size, --step);
                used = text.preferredWidth;
            }

            while (used > width && text.fontSize > UiTokens.Label)
            {
                text.fontSize = Mathf.Max(UiTokens.Label, text.fontSize - FitStep);
                used = text.preferredWidth;
            }

            return used;
        }

        /// <summary>
        /// Writes a text that may break into lines, in the size of the setting "Text size" or in the next smaller step whose lines have room.
        /// It gives the text its width and leaves its place and height alone.
        /// </summary>
        /// <param name="text">A text of <see cref="Paragraph"/>.</param>
        /// <param name="value">What it says.</param>
        /// <param name="size">Its normal size.</param>
        /// <param name="width">Room from left to right.</param>
        /// <param name="height">Room from top to bottom.</param>
        /// <returns>The height it takes.</returns>
        public static float Wrap(Text text, string value, int size, float width, float height)
        {
            text.rectTransform.sizeDelta = new Vector2(width, text.rectTransform.sizeDelta.y);
            int step = TextSteps.StepFor(size, StepOf(text), height);

            // A word that is wider than its place would be cut into two lines.
            while (step > 0 && WidestWord(text, value, TextSteps.Size(size, step)) > width)
            {
                step--;
            }

            text.text = value;
            text.fontSize = TextSteps.Size(size, step);
            float used = text.preferredHeight;
            while (used > height && step > 0)
            {
                text.fontSize = TextSteps.Size(size, --step);
                used = text.preferredHeight;
            }

            return used;
        }

        /// <summary>Measures the widest word of a text. It leaves that word in the text, so write the text afterwards.</summary>
        /// <param name="text">The text whose font is asked.</param>
        /// <param name="value">What it is going to say.</param>
        /// <param name="size">Size of the letters, as it is and without the setting.</param>
        /// <returns>Its width.</returns>
        public static float WidestWord(Text text, string value, int size)
        {
            text.fontSize = size;
            float widest = 0f;
            foreach (string word in value.Split(WordEnds))
            {
                text.text = word;
                widest = Mathf.Max(widest, text.preferredWidth);
            }

            return widest;
        }

        /// <summary>Writes a line beside an icon and centres both together.</summary>
        /// <returns>The width both take.</returns>
        public static float CentreRow(RectTransform icon, float iconWidth, float iconHeight, float gap, Text text, string value, int size,
            in UiRect area)
        {
            float before = icon != null ? iconWidth + gap : 0f;
            float width = Fit(text, value, size, area.W - before, area.H);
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
                parts.Kind = icon;
                parts.Icon = Shape("Icon", face, new UiRect(0f, 0f, IconWidth(icon), ButtonIcon),
                    (mesh, w, h) => IconSet.Draw(mesh, parts.Kind, 0.5f * w, 0.5f * h, h, parts.TextColour));
            }

            parts.Label = Label(ui, "Label", face, new UiRect(0f, 0f, rect.W, rect.H), UiTokens.Button, UiTokens.Ink);
            button.Configure(ui, face, parts.Plate, clicked);
            parts.Enable(true);
            return parts;
        }

        private static int StepOf(Text text)
        {
            return text is UiText own ? own.Step : 0;
        }

        private static float IconWidth(UiIcon icon)
        {
            return icon == UiIcon.Medal ? 1.25f * ButtonIcon : ButtonIcon;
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

            /// <summary>What the icon shows. Change it through Set.</summary>
            public UiIcon Kind { get; set; }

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

            /// <summary>Sets everything at once, for a button whose meaning changes. It needs a button that was made with an icon.</summary>
            public void Set(bool on, UiIcon icon, string value)
            {
                Kind = icon;
                Icon.gameObject.SetActive(icon != UiIcon.None);
                Icon.rectTransform.sizeDelta = new Vector2(IconWidth(icon), ButtonIcon);
                Enable(on);
                Write(value);
            }

            /// <summary>Moves the button and gives it another size. Write the text afterwards.</summary>
            public void Place(in UiRect rect)
            {
                Put(Root, rect);
                Put(_face, new UiRect(0f, 0f, rect.W, rect.H));
                Put(Plate.rectTransform, new UiRect(0f, 0f, rect.W, rect.H));
                Button.FaceMoved();
                Plate.Redraw();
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
