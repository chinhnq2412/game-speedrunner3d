using System;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The map (UI_DESIGN.md section 6.6): the city on its hill with the nine pins, and the card of the chosen zone.</summary>
    internal sealed class MapScreen : MenuScreen
    {
        private const uint Sky = 0xB9DBF7FFu;
        private const float LeastLeader = 10f, LeaderWidth = 6f;

        private readonly ShapeGraphic _sky;
        private readonly RawImage _picture;
        private readonly Text _hall;
        private readonly Text _crown;
        private readonly ShapeGraphic _leaders;
        private readonly MapPin[] _pins = new MapPin[MenuLayout.Zones];
        private readonly ZonePanel _panel;
        private int _chosen = 1;
        private int _medals = -1;
        private int _kmH = -1;
        private int _signature = -1;
        private ZoneCard[] _zones;

        /// <summary>Creates the map.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent.</param>
        /// <param name="pictures">The pictures.</param>
        /// <param name="back">What the Back button does.</param>
        public MapScreen(UiContext ui, Transform parent, UiPictures pictures, Action back)
            : base(ui, parent, "Map", TextIds.Map, back)
        {
            _sky = HudFactory.Shape("Sky", Ground, default, (mesh, w, h) => mesh.Blend(0f, 0f, w, h, Sky, Sky));
            _picture = HudFactory.Picture("Picture", Ground, default, pictures.map, Sky);
            _hall = Tag("Hall");
            _crown = Tag("Crown");
            _leaders = HudFactory.Shape("Leaders", Ground, default, DrawLeaders);
            for (int i = 0; i < _pins.Length; i++)
            {
                int zone = i + 1;
                _pins[i] = new MapPin(ui, Front, zone, () => Choose(zone));
            }

            _panel = new ZonePanel(ui, Front, pictures);
        }

        /// <inheritdoc/>
        public override bool Covers => Solid;

        /// <inheritdoc/>
        public override void Place()
        {
            base.Place();
            HudLayout layout = Ui.Layout;
            var screen = new UiRect(0f, 0f, layout.Width, HudLayout.Height);
            HudFactory.Put(_sky.rectTransform, screen);
            HudFactory.Put(_leaders.rectTransform, screen);
            HudFactory.Put(_picture.rectTransform, layout.Menu.MapPicture);
            PutTag(_hall, layout.Menu.MapTag(false));
            PutTag(_crown, layout.Menu.MapTag(true));
            _sky.Redraw();
            _leaders.Redraw();
            for (int i = 0; i < _pins.Length; i++)
            {
                _pins[i].Place(layout.Menu.PinTouch(i + 1));
            }

            _panel.Place();
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            base.Translate();
            _signature = -1;
            HudFactory.Fit(_hall, Ui.Text.Get(TextIds.HallName), UiTokens.Label, Ui.Layout.Menu.MapTag(false).W);
            HudFactory.Fit(_crown, Ui.Text.Get(TextIds.CrownName), UiTokens.Label, Ui.Layout.Menu.MapTag(true).W);
        }

        /// <inheritdoc/>
        protected override void Choose(in HudModel model, ProgressData data)
        {
            Read(model);
            _panel.Guard();
            int zone = 1;
            for (int i = 0; _zones != null && i < _zones.Length; i++)
            {
                zone = _zones[i].Open ? i + 1 : zone;
            }

            Choose(zone);
        }

        /// <inheritdoc/>
        protected override void Refresh(in HudModel model, ProgressData data, float dt)
        {
            if (Read(model))
            {
                Write();
            }
        }

        private bool Read(in HudModel model)
        {
            _zones = model.Zones;
            int signature = 0;
            for (int i = 0; _zones != null && i < _zones.Length; i++)
            {
                signature = signature * 4 + (_zones[i].Open ? 1 : 0) + (_zones[i].Cleared ? 2 : 0);
            }

            if (signature == _signature && model.Medals == _medals && model.KmH == _kmH)
            {
                return false;
            }

            _signature = signature;
            _medals = model.Medals;
            _kmH = model.KmH;
            return true;
        }

        private void Choose(int zone)
        {
            _chosen = zone;
            Write();
        }

        private void Write()
        {
            if (_zones == null)
            {
                return;
            }

            for (int i = 0; i < _pins.Length && i < _zones.Length; i++)
            {
                _pins[i].Write(_zones[i].Open, _zones[i].Cleared, i + 1 == _chosen);
            }

            _panel.Write(_chosen, _zones[_chosen - 1], _medals, _kmH);
        }

        private Text Tag(string name)
        {
            Text tag = HudFactory.Label(Ui, name, Ground, default, UiTokens.Label, UiTokens.Cream, TextAnchor.MiddleCenter);
            tag.gameObject.AddComponent<InkOutline>().Configure(4f);
            return tag;
        }

        // On a tablet the hall lies beyond the left edge of the screen; its name goes with it, so that no half of it stays.
        private void PutTag(Text tag, in UiRect place)
        {
            HudFactory.Put(tag.rectTransform, place);
            tag.gameObject.SetActive(place.X >= 0f && place.Right <= Ui.Layout.Width);
        }

        // A pin that had to move aside keeps a line to its place on the hill.
        private void DrawLeaders(ShapeMesh mesh, float w, float h)
        {
            MenuLayout menu = Ui.Layout.Menu;
            for (int zone = 1; zone <= MenuLayout.Zones; zone++)
            {
                menu.Anchor(zone, out float x, out float y);
                UiRect pin = menu.Pin(zone);
                float dx = pin.CentreX - x;
                float dy = pin.CentreY - y;
                if (dx * dx + dy * dy > LeastLeader * LeastLeader)
                {
                    mesh.Begin();
                    mesh.To(x, y);
                    mesh.To(pin.CentreX, pin.CentreY);
                    mesh.Stroke(LeaderWidth, UiTokens.Ink);
                }
            }
        }
    }
}
