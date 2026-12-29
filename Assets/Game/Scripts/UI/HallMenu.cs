using System;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The menu buttons of the hall (UI_DESIGN.md section 6.2): sneakers, trails, Overdrive and the map. When Tavi stands at the zone
    /// board, the head-start gate, the trail kiosk or the dynamo, one large button for that place stands there instead: the places open the same
    /// screens.
    /// </summary>
    internal sealed class HallMenu
    {
        private const int Sneakers = 0, Trails = 1, Overdrive = 2, Map = 3;
        private const float Leaving = 1.2f;

        private readonly UiContext _ui;
        private readonly GearOffer _offer;
        private readonly Action<MenuId> _open;
        private readonly Action _openOverdrive;
        private readonly RectTransform _root;
        private readonly Fader _fader;
        private readonly MenuTile[] _tiles = new MenuTile[MenuLayout.GridTiles];
        private readonly MenuTile _place;
        private int _at = -1;
        private int _written = -1;

        // Of the next Overdrive tier: the level it asks for as it was written last, and whether it can be taken.
        private int _level = -1;
        private bool _ready;
        private bool _shown;

        /// <summary>Creates the buttons.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent.</param>
        /// <param name="offer">Prices and places.</param>
        /// <param name="open">Opens a menu screen.</param>
        /// <param name="openOverdrive">Opens the Overdrive panel.</param>
        public HallMenu(UiContext ui, Transform parent, GearOffer offer, Action<MenuId> open, Action openOverdrive)
        {
            _ui = ui;
            _offer = offer;
            _open = open;
            _openOverdrive = openOverdrive;
            _root = HudFactory.Node("HallMenu", parent, default);
            _fader = new Fader(_root);
            _tiles[Sneakers] = Tile("Sneakers", Sneakers, UiIcon.Sneaker, () => open(MenuId.Sneakers));
            _tiles[Trails] = Tile("Trails", Trails, UiIcon.Trail, () => open(MenuId.Trails));
            _tiles[Overdrive] = Tile("Overdrive", Overdrive, UiIcon.Lock, openOverdrive);
            _tiles[Map] = Tile("Map", Map, UiIcon.Map, () => open(MenuId.Map));
            _place = new MenuTile(ui, "Place", _root, default, UiIcon.Map, 132f, UiTokens.Button, true, OpenPlace);
            Place();
        }

        /// <summary>True while the buttons are on the screen.</summary>
        public bool Visible => _shown;

        /// <summary>Puts the buttons on their places.</summary>
        public void Place()
        {
            UiRect grid = _ui.Layout.Menu.Grid;
            HudFactory.Put(_root, grid);
            for (int i = 0; i < _tiles.Length; i++)
            {
                UiRect tile = _ui.Layout.Menu.GridTile(i);
                _tiles[i].Place(new UiRect(tile.X - grid.X, tile.Y - grid.Y, tile.W, tile.H));
            }

            _place.Place(new UiRect(0f, 0f, grid.W, grid.H));
        }

        /// <summary>Writes all texts again.</summary>
        public void Translate()
        {
            _tiles[Sneakers].Write(_ui.Text.Get(TextIds.Sneakers));
            _tiles[Trails].Write(_ui.Text.Get(TextIds.Trails));
            _tiles[Map].Write(_ui.Text.Get(TextIds.Map));
            _written = -1;
            _level = -1;
        }

        /// <summary>Tells whether a finger at a point belongs to a button.</summary>
        public bool Holds(float x, float y)
        {
            return _shown && _ui.Layout.Menu.Grid.Contains(x, y);
        }

        /// <summary>Shows the buttons.</summary>
        /// <param name="shown">Whether the hall is played, the player has the menus already and nothing else needs the place.</param>
        /// <param name="model">State of the game: where Tavi is, his level and the level of the next Overdrive tier.</param>
        /// <param name="data">The save. It may be null while <paramref name="shown"/> is false.</param>
        /// <param name="seen">What the player has looked at.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(bool shown, in HudModel model, ProgressData data, MenuNews seen, float dt)
        {
            _shown = shown;
            _fader.Tick(_shown, UiTokens.FadeSeconds, dt);
            if (!_shown)
            {
                return;
            }

            int at = PlaceAt(model.Tavi);
            if (at != _at)
            {
                _at = at;
                _place.Button.Guard(at >= 0 ? UiTokens.GuardSeconds : 0f);
            }

            WriteOverdrive(model);
            foreach (MenuTile tile in _tiles)
            {
                tile.SetVisible(at < 0);
            }

            _place.SetVisible(at >= 0);
            bool calls = _ready && seen.OverdriveCalls(data);
            if (at >= 0)
            {
                WritePlace(at);
                _place.ShowBadge(at == GearOffer.DynamoPlace && _ready, calls, dt);
                return;
            }

            _tiles[Sneakers].ShowBadge(MenuNews.PairReady(_offer, data), seen.PairCalls(data), dt);
            _tiles[Trails].ShowBadge(MenuNews.TrailReady(_offer, data), seen.TrailCalls(data), dt);
            _tiles[Overdrive].ShowBadge(_ready, calls, dt);
        }

        // Three states: ready, the level that is still missing behind a padlock, and a tick when every tier has been taken. The
        // button always answers: the panel behind it says what is missing.
        private void WriteOverdrive(in HudModel model)
        {
            bool ready = MenuNews.OverdriveReady(model);
            if (model.OverdriveLevel == _level && ready == _ready)
            {
                return;
            }

            _level = model.OverdriveLevel;
            _ready = ready;
            _written = -1;
            NameOverdrive(_tiles[Overdrive]);
        }

        private void NameOverdrive(MenuTile tile)
        {
            tile.Set(_ready ? UiIcon.Bolt : _level > 0 ? UiIcon.Lock : UiIcon.Tick, !_ready, true);
            tile.Write(_ready || _level <= 0 ? _ui.Text.Get(TextIds.Overdrive) : _ui.Text.Format(TextIds.FromLevel, _level));
        }

        // A place keeps its button until Tavi is a step further away than where it came up, so that it does not flicker at the edge.
        private int PlaceAt(in V3 tavi)
        {
            if (_at >= 0 && _offer.Nearness(_at, tavi.X, tavi.Z) < Leaving)
            {
                return _at;
            }

            for (int place = GearOffer.BoardPlace; place <= GearOffer.DynamoPlace; place++)
            {
                if (_offer.Nearness(place, tavi.X, tavi.Z) < 1f)
                {
                    return place;
                }
            }

            return -1;
        }

        private void WritePlace(int place)
        {
            if (place == _written)
            {
                return;
            }

            _written = place;
            if (place == GearOffer.DynamoPlace)
            {
                NameOverdrive(_place);
                return;
            }

            bool kiosk = place == GearOffer.KioskPlace;
            _place.Set(kiosk ? UiIcon.Trail : UiIcon.Map, false);
            _place.Write(_ui.Text.Get(kiosk ? TextIds.Trails : TextIds.Map));
        }

        private void OpenPlace()
        {
            if (_at == GearOffer.DynamoPlace)
            {
                _openOverdrive();
            }
            else if (_at >= 0)
            {
                _open(_at == GearOffer.KioskPlace ? MenuId.Trails : MenuId.Map);
            }
        }

        private MenuTile Tile(string name, int index, UiIcon icon, Action clicked)
        {
            return new MenuTile(_ui, name, _root, _ui.Layout.Menu.GridTile(index), icon, 60f, UiTokens.Label, false, clicked);
        }
    }
}
