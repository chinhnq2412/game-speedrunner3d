using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The pin of a zone on the map: amber when cleared, cream when open, grey with a padlock when locked.</summary>
    internal sealed class MapPin
    {
        private const float Mini = 48f, Ring = 14f, RingWidth = 8f, RingEdge = 4f;

        private readonly RectTransform _root;
        private readonly RectTransform _face;
        private readonly UiButton _button;
        private readonly ShapeGraphic _shape;
        private readonly Text _number;
        private bool _open;
        private bool _cleared;
        private bool _chosen;

        public MapPin(UiContext ui, Transform parent, int zone, Action chosen)
        {
            var place = new UiRect(0f, 0f, MenuLayout.PinSize, MenuLayout.PinSize);
            _root = HudFactory.Node("Pin" + NumberText.Whole(zone, false), parent, place);
            _root.gameObject.AddComponent<KitHitArea>();
            _button = _root.gameObject.AddComponent<UiButton>();
            _face = HudFactory.Node("Face", _root, place);
            _shape = HudFactory.Shape("Shape", _face, place, Draw);
            _number = HudFactory.Label(ui, "Number", _face, new UiRect(-3f, 0f, place.W, place.H), UiTokens.Button, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            _number.text = NumberText.Whole(zone, false);
            _button.Configure(ui, _face, _shape, chosen);
        }

        /// <summary>Puts the pin into the middle of the place in which a finger meets it.</summary>
        /// <param name="touch">That place.</param>
        public void Place(in UiRect touch)
        {
            HudFactory.Put(_root, touch);
            HudFactory.Put(_face, UiRect.Around(0.5f * touch.W, 0.5f * touch.H, MenuLayout.PinSize, MenuLayout.PinSize));
            _button.FaceMoved();
        }

        public void Write(bool open, bool cleared, bool chosen)
        {
            if (_open == open && _cleared == cleared && _chosen == chosen)
            {
                return;
            }

            _open = open;
            _cleared = cleared;
            _chosen = chosen;
            _number.color = HudFactory.ColourOf(open ? UiTokens.Ink : UiTokens.LockInk);
            _shape.Redraw();
        }

        private void Draw(ShapeMesh mesh, float w, float h)
        {
            float x = 0.5f * w;
            float y = 0.5f * h;
            if (_chosen)
            {
                mesh.ArcBand(x, y, x + Ring - 0.5f * RingWidth, RingWidth + 2f * RingEdge, 0f, 360f, UiTokens.Ink);
                mesh.ArcBand(x, y, x + Ring - 0.5f * RingWidth, RingWidth, 0f, 360f, UiTokens.White);
            }

            if (!_button.Pressed)
            {
                IconSet.DrawHexagon(mesh, x, y + UiTokens.Drop, h, UiTokens.Ink, UiTokens.Ink, 6.75f);
            }

            IconSet.DrawHexagon(mesh, x, y, h, _cleared ? UiTokens.Amber : _open ? UiTokens.Cream : UiTokens.Lock, UiTokens.Ink, 6.75f);
            float miniX = w + 10f - 0.5f * Mini;
            float miniY = -12f + 0.5f * Mini;
            if (_cleared)
            {
                IconSet.DrawHexagon(mesh, miniX, miniY, Mini, UiTokens.Aqua, UiTokens.Ink, 4f);
                IconSet.Draw(mesh, UiIcon.Tick, miniX, miniY, 26f, UiTokens.Ink);
            }
            else if (!_open)
            {
                IconSet.Draw(mesh, UiIcon.Lock, miniX, miniY, Mini, UiTokens.LockInk);
            }
        }
    }
}
