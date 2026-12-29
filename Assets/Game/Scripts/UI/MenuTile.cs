using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A button with an icon over its name, or with an icon alone (UI_DESIGN.md section 3). A badge at its corner says that something
    /// can be had behind it.
    /// </summary>
    internal sealed class MenuTile
    {
        // "Overdrive" is 168 px long in the smallest size and has to stay inside a plate of 192.
        private const float BadgeSize = 48f, BadgePause = 2f, SideRoom = 8f;
        private const float IconMiddle = 0.385f, LabelMiddle = 0.735f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly RectTransform _face;
        private readonly UiButton _button;
        private readonly ShapeGraphic _plate;
        private readonly ShapeGraphic _icon;
        private readonly Text _label;
        private readonly RectTransform _badge;
        private readonly KitPop _pop;
        private readonly uint _fill;
        private readonly float _iconSize;
        private readonly int _labelSize;
        private UiIcon _kind;
        private UiRect _rect;
        private float _untilPop;
        private bool _locked;
        private bool _answers;

        /// <summary>Creates the button.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="parent">Its parent.</param>
        /// <param name="rect">Its place.</param>
        /// <param name="icon">The icon.</param>
        /// <param name="iconSize">Size of the icon.</param>
        /// <param name="labelSize">Size of the name, 0 for an icon alone.</param>
        /// <param name="primary">True for the amber plate of the one main button.</param>
        /// <param name="clicked">What it does.</param>
        public MenuTile(UiContext ui, string name, Transform parent, in UiRect rect, UiIcon icon, float iconSize, int labelSize, bool primary,
            Action clicked)
        {
            _ui = ui;
            _kind = icon;
            _iconSize = iconSize;
            _labelSize = labelSize;
            _fill = primary ? UiTokens.Amber : UiTokens.Indigo;
            _root = HudFactory.Node(name, parent, rect);
            _root.gameObject.AddComponent<KitHitArea>();
            _button = _root.gameObject.AddComponent<UiButton>();
            _face = HudFactory.Node("Face", _root, default);
            _plate = HudFactory.Shape("Plate", _face, default, DrawPlate);
            _icon = HudFactory.Shape("Icon", _face, default, (mesh, w, h) => IconSet.Draw(mesh, _kind, 0.5f * w, 0.5f * h, h, Colour));
            if (labelSize > 0)
            {
                _label = HudFactory.Label(ui, "Label", _face, default, labelSize, UiTokens.Cream, TextAnchor.MiddleCenter);
            }

            _badge = HudFactory.Shape("Badge", _face, default, DrawBadge).rectTransform;
            _pop = _badge.gameObject.AddComponent<KitPop>();
            _pop.Configure(0.6f, UiTokens.PopSeconds);
            _badge.gameObject.SetActive(false);
            _button.Configure(ui, _face, _plate, clicked);
            Place(rect);
            Paint();
        }

        /// <summary>The button on the canvas or in its parent.</summary>
        public UiRect Rect => _rect;

        /// <summary>The object that takes the touches.</summary>
        public UiButton Button => _button;

        private uint Colour => _locked ? UiTokens.LockInk : _fill == UiTokens.Amber ? UiTokens.Ink : UiTokens.Cream;

        /// <summary>Shows or hides the button.</summary>
        public void SetVisible(bool visible)
        {
            if (_root.gameObject.activeSelf != visible)
            {
                _root.gameObject.SetActive(visible);
            }
        }

        /// <summary>Moves the button.</summary>
        public void Place(in UiRect rect)
        {
            _rect = rect;
            var whole = new UiRect(0f, 0f, rect.W, rect.H);
            HudFactory.Put(_root, rect);
            HudFactory.Put(_face, whole);
            HudFactory.Put(_plate.rectTransform, whole);
            float middle = _labelSize > 0 ? IconMiddle * rect.H : 0.5f * rect.H;
            HudFactory.Put(_icon.rectTransform, UiRect.Around(0.5f * rect.W, middle, 1.25f * _iconSize, _iconSize));
            HudFactory.Put(_badge, new UiRect(rect.W - 0.7f * BadgeSize, -0.3f * BadgeSize, BadgeSize, BadgeSize));
            if (_label != null)
            {
                HudFactory.Put(_label.rectTransform, UiRect.Around(0.5f * rect.W, LabelMiddle * rect.H, rect.W - 2f * SideRoom, _labelSize + 10f));
            }

            _button.FaceMoved();
            _plate.Redraw();
        }

        /// <summary>Writes the name, already in the language of the player.</summary>
        public void Write(string text)
        {
            // As far as the ink frame below the name, and as much above it.
            float room = 2f * ((1f - LabelMiddle) * _rect.H - UiTokens.Stroke);
            HudFactory.Fit(_label, text, _labelSize, _rect.W - 2f * SideRoom, room);
        }

        /// <summary>Gives the button another meaning.</summary>
        /// <param name="icon">The icon.</param>
        /// <param name="locked">True: it looks locked and does nothing.</param>
        /// <param name="answers">True: it does something also while it looks locked, for a panel behind it says what is missing.</param>
        public void Set(UiIcon icon, bool locked, bool answers = false)
        {
            if (_kind != icon || _locked != locked || _answers != answers)
            {
                _kind = icon;
                _locked = locked;
                _answers = answers;
                Paint();
            }
        }

        /// <summary>Shows the badge. It pops every two seconds as long as it calls.</summary>
        /// <param name="shown">Whether something can be had.</param>
        /// <param name="calls">Whether the player has not looked yet.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void ShowBadge(bool shown, bool calls, float dt)
        {
            if (_badge.gameObject.activeSelf != shown)
            {
                _badge.gameObject.SetActive(shown);
                _untilPop = BadgePause;
            }

            if (!shown || !calls || _ui.LessMotion)
            {
                return;
            }

            _untilPop -= dt;
            if (_untilPop <= 0f)
            {
                _untilPop = BadgePause;
                _pop.enabled = false;
                _pop.enabled = true;
            }
        }

        private void Paint()
        {
            _button.Interactable = !_locked || _answers;
            if (_label != null)
            {
                _label.color = HudFactory.ColourOf(Colour);
            }

            _plate.Redraw();
            _icon.Redraw();
        }

        private void DrawPlate(ShapeMesh mesh, float w, float h)
        {
            mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, _locked ? UiTokens.Lock : _fill, _locked ? 0f : _button.Pressed ? 2f : UiTokens.Drop, 0f);
        }

        private static void DrawBadge(ShapeMesh mesh, float w, float h)
        {
            IconSet.DrawHexagon(mesh, 0.5f * w, 0.5f * h, h, UiTokens.Amber, UiTokens.Ink, UiTokens.Stroke);
        }
    }
}
