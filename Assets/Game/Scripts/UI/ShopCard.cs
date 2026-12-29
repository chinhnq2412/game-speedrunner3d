using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>How an item of a shop stands.</summary>
    internal enum ItemState
    {
        /// <summary>The one before it is not owned yet.</summary>
        Locked,

        /// <summary>It is the next one, but Medals are missing.</summary>
        Short,

        /// <summary>It is the next one and can be paid.</summary>
        Ready,

        /// <summary>Owned and not in use.</summary>
        Owned,

        /// <summary>In use.</summary>
        Worn
    }

    /// <summary>A card of a shop: picture, name, benefit and one line about its price. A tap only chooses it (UI_DESIGN.md section 6.5).</summary>
    internal sealed class ShopCard
    {
        // A name may come nearer to the edge than the rest: the longest one is 346 wide in the smallest letters.
        private const float NameSide = 10f;
        private const float Side = 18f, Picture = 176f, StripTop = 300f, StripHeight = 60f, Padlock = 84f;
        private const float Rest = 6f, FrameWidth = 12f, FrameEdge = 6f;

        // Between the picture and the strip both lines have room for one larger step, not for two.
        private const float NameRoom = 57f, BenefitRoom = 48f;

        // The ink of a locked card at 16 hundredths over its plate.
        private const uint LockedStrip = 0xB5B3C1FFu;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly RectTransform _face;
        private readonly UiButton _button;
        private readonly ShapeGraphic _plate;
        private readonly Graphic _art;
        private readonly GameObject _padlock;
        private readonly GameObject _ribbon;
        private readonly Text _name;
        private readonly Text _benefit;
        private readonly ShapeGraphic _icon;
        private readonly Text _line;
        private readonly float _width;
        private readonly float _height;
        private ItemState _state = ItemState.Locked;
        private UiIcon _kind;
        private bool _chosen;

        /// <summary>Creates a card.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The list.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="rect">Its place in the list.</param>
        /// <param name="art">Creates the picture in the middle of a place.</param>
        /// <param name="chosen">Called when it is tapped.</param>
        public ShopCard(UiContext ui, Transform parent, string name, in UiRect rect, Func<Transform, UiRect, Graphic> art, Action chosen)
        {
            _ui = ui;
            _width = rect.W;
            _height = rect.H;
            _root = HudFactory.Node(name, parent, rect);
            _root.gameObject.AddComponent<KitHitArea>();
            _button = _root.gameObject.AddComponent<UiButton>();
            _face = HudFactory.Node("Face", _root,new UiRect(0f, 0f, _width, _height));
            _plate = HudFactory.Shape("Plate", _face, new UiRect(0f, 0f, _width, _height), DrawPlate);
            var area = new UiRect(Side, 14f, _width - 2f * Side, 192f);
            _art = art(_face, UiRect.Around(area.CentreX, area.CentreY, Picture, Picture));
            _padlock = HudFactory.Icon("Padlock", _face, UiRect.Around(area.CentreX, area.CentreY, Padlock, Padlock), UiIcon.Lock,
                UiTokens.LockInk).gameObject;
            _name = HudFactory.Label(ui, "Name", _face, new UiRect(NameSide, 206f, _width - 2f * NameSide, 48f), UiTokens.Body, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            _benefit = HudFactory.Label(ui, "Benefit", _face, new UiRect(Side, 253f, _width - 2f * Side, 44f), UiTokens.Label,
                UiTokens.AmberDeep, TextAnchor.MiddleCenter);
            _icon = HudFactory.Shape("Icon", _face, new UiRect(0f, 0f, 50f, 40f),
                (mesh, w, h) => IconSet.Draw(mesh, _kind, 0.5f * w, 0.5f * h, h, UiTokens.Ink));
            _line = HudFactory.Label(ui, "Line", _face, default, UiTokens.Label, UiTokens.Ink);
            _ribbon = HudFactory.Shape("Ribbon", _face, new UiRect(0f, 18f, 72f, 54f), (mesh, w, h) =>
            {
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Aqua, 0f, 0f);
                IconSet.Draw(mesh, UiIcon.Tick, 0.5f * w, 0.5f * h, 36f, UiTokens.Ink);
            }).gameObject;
            _button.Configure(ui, _face, _plate, chosen);
        }

        /// <summary>Moves the card, when a screen of another width has another number of columns. Its size stays.</summary>
        /// <param name="rect">Its place in the list.</param>
        public void Place(in UiRect rect)
        {
            HudFactory.Put(_root, rect);
        }

        /// <summary>Writes the card.</summary>
        /// <param name="state">How the item stands.</param>
        /// <param name="name">Its name.</param>
        /// <param name="benefit">What it does.</param>
        /// <param name="line">The line in its strip.</param>
        public void Write(ItemState state, string name, string benefit, string line)
        {
            _state = state;
            bool locked = state == ItemState.Locked;
            _padlock.SetActive(locked);
            _ribbon.SetActive(state == ItemState.Worn);
            _art.color = locked ? new Color(0f, 0f, 0f, 0.28f) : Color.white;
            _name.color = HudFactory.ColourOf(locked ? UiTokens.LockInk : UiTokens.Ink);
            _benefit.color = HudFactory.ColourOf(locked ? UiTokens.LockInk : UiTokens.AmberDeep);
            _line.color = _name.color;
            HudFactory.Fit(_name, name, UiTokens.Body, _width - 2f * NameSide, NameRoom);
            HudFactory.Fit(_benefit, benefit, UiTokens.Label, _width - 2f * Side, BenefitRoom);
            WriteLine(line);

            // A card that asks for nothing lies flat; one that can be paid or used stands off the ground.
            bool flat = locked || state == ItemState.Short;
            HudFactory.Put(_face, new UiRect(0f, flat ? Rest : 0f, _width, _height));
            _button.FaceMoved();
            _plate.Redraw();
        }

        /// <summary>Puts the frame of the chosen card around it, or takes it away.</summary>
        public void Choose(bool chosen)
        {
            if (_chosen != chosen)
            {
                _chosen = chosen;
                _plate.Redraw();
            }
        }

        private void WriteLine(string line)
        {
            _kind = _state == ItemState.Worn ? UiIcon.Tick : _state == ItemState.Ready || _state == ItemState.Short ? UiIcon.Medal : UiIcon.None;
            _icon.gameObject.SetActive(_kind != UiIcon.None);
            _icon.Redraw();
            _line.fontStyle = _state == ItemState.Ready ? FontStyle.BoldAndItalic : FontStyle.Bold;
            float width = _kind == UiIcon.Medal ? 50f : 40f;
            HudFactory.CentreRow(_kind == UiIcon.None ? null : _icon.rectTransform, width, 40f, 8f, _line, line,
                _state == ItemState.Ready ? UiTokens.Body : UiTokens.Label, new UiRect(Side + 6f, StripTop, _width - 2f * Side - 12f, StripHeight));
        }

        private void DrawPlate(ShapeMesh mesh, float w, float h)
        {
            if (_chosen)
            {
                const float Out = FrameWidth + FrameEdge;
                mesh.Box(-Out, -Out, w + 2f * Out, h + 2f * Out, UiTokens.RadiusPlate + Out, UiTokens.White);
                mesh.Box(-FrameWidth, -FrameWidth, w + 2f * FrameWidth, h + 2f * FrameWidth, UiTokens.RadiusPlate + FrameWidth, UiTokens.Ink);
            }

            bool locked = _state == ItemState.Locked;
            bool flat = locked || _state == ItemState.Short;
            mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, locked ? UiTokens.Lock : UiTokens.Cream, flat ? 0f : _button.Pressed ? 2f : UiTokens.Drop, 0f);
            uint strip = locked ? LockedStrip : _state == ItemState.Ready ? UiTokens.Amber : _state == ItemState.Worn ? UiTokens.Aqua : UiTokens.CreamInset;
            mesh.Box(Side, StripTop, w - 2f * Side, StripHeight, UiTokens.RadiusChip, strip);
        }
    }
}
