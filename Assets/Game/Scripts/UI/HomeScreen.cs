using System;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The title screen (UI_DESIGN.md section 6.1): the snow way under the lit clouds, the nine city lights, level and speed, RUN and the
    /// ways to the map and the shops. Before the first bank it has only the title, RUN and the settings.
    /// </summary>
    internal sealed class HomeScreen
    {
        private const float PictureWidth = 2400f;
        private const float LampSize = 32f, LampGap = 10f, PlateRoom = 60f, PlateEnd = 20f;
        private const float RunText = 102f, RunIcon = 96f;

        // A light that is off: cream at 16 and at 55 hundredths over the indigo of the plate.
        private const uint DarkLamp = 0x574B99FFu, DarkEdge = 0xA59AB9FFu;
        private const int Flakes = 14;
        private const float FlakeFall = 46f, FlakeSway = 26f, FlakeRoom = 30f;

        private readonly UiContext _ui;
        private readonly GearOffer _offer;
        private readonly CanvasGroup _group;
        private readonly Fader _fader;
        private readonly RawImage _picture;
        private readonly RectTransform[] _flakes = new RectTransform[Flakes];
        private readonly RectTransform _front;
        private readonly Text _first;
        private readonly Text _second;
        private readonly RectTransform _lamps;
        private readonly RectTransform _lampPlate;
        private readonly ShapeGraphic _lampRow;
        private readonly Text _lampText;
        private readonly RectTransform _progress;
        private readonly Text _progressText;
        private readonly MedalCounter _medals;
        private readonly MenuTile _settings;
        private readonly MenuTile _map;
        private readonly MenuTile _sneakers;
        private readonly MenuTile _trails;
        private readonly HudFactory.PlateButton _run;
        private int _lit = -1;
        private int _level = -1;
        private int _kmH = -1;
        private float _clock;
        private bool _shown;

        /// <summary>Creates the screen.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent.</param>
        /// <param name="pictures">The pictures.</param>
        /// <param name="offer">Prices, for the badges.</param>
        /// <param name="open">Opens a menu screen.</param>
        /// <param name="settings">Opens the settings.</param>
        public HomeScreen(UiContext ui, Transform parent, UiPictures pictures, GearOffer offer, Action<MenuId> open, Action settings)
        {
            _ui = ui;
            _offer = offer;
            RectTransform root = HudFactory.Sheet("Home", parent, out _group);
            _fader = new Fader(root);
            _picture = HudFactory.Picture("Picture", root, default, pictures.home, UiTokens.Indigo);
            BuildFlakes(root);
            _front = HudFactory.Layer("Front", root);
            _first = HudFactory.Label(ui, "TitleFirst", _front, default, UiTokens.Display, UiTokens.Cream);
            _second = HudFactory.Label(ui, "TitleSecond", _front, default, UiTokens.Display, UiTokens.Amber);
            HudFactory.Title(_first, 11f, 10f);
            HudFactory.Title(_second, 11f, 10f);
            _lamps = HudFactory.Node("Lamps", _front, default);
            _lampPlate = HudFactory.Shape("Plate", _lamps, default, (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo))
                .rectTransform;
            _lampRow = HudFactory.Shape("Row", _lamps, new UiRect(PlateRoom, 9f, 480f, LampSize), DrawLamps);
            _lampText = HudFactory.Label(ui, "Text", _lamps, new UiRect(PlateRoom, 43f, 480f, 44f), UiTokens.Label, UiTokens.Cream);
            _progress = HudFactory.Node("Progress", _front, default);
            HudFactory.Shape("Plate", _progress, new UiRect(0f, 0f, 600f, 120f),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo));
            _progressText = HudFactory.Label(ui, "Text", _progress, new UiRect(50f, 0f, 500f, 120f), UiTokens.Button, UiTokens.Cream,
                TextAnchor.MiddleCenter);
            _medals = new MedalCounter(ui, _front, layout => layout.Menu.HomeMedals);
            MenuLayout menu = ui.Layout.Menu;
            _settings = new MenuTile(ui, "Settings", _front, menu.Settings, UiIcon.Gear, 78f, 0, false, settings);
            _map = Tile("Map", 0, UiIcon.Map, () => open(MenuId.Map));
            _sneakers = Tile("Sneakers", 1, UiIcon.Sneaker, () => open(MenuId.Sneakers));
            _trails = Tile("Trails", 2, UiIcon.Trail, () => open(MenuId.Trails));
            _run = HudFactory.Button(ui, "Run", _front, menu.Run, ButtonLook.Primary, UiIcon.Play, () => ui.Raise(UiCommand.LeaveHome));
            Place();
        }

        /// <summary>True while the screen hides the world completely.</summary>
        public bool Covers => _shown && _group.alpha >= 1f;

        /// <summary>True from the first picture of the screen until the last one.</summary>
        public bool Visible => _fader.Visible;

        /// <summary>Puts every part on its place.</summary>
        public void Place()
        {
            HudLayout layout = _ui.Layout;
            MenuLayout menu = layout.Menu;
            float scale = Mathf.Max(1f, layout.Width / PictureWidth);
            HudFactory.Put(_picture.rectTransform,
                UiRect.Around(0.5f * layout.Width, 0.5f * HudLayout.Height, scale * PictureWidth, scale * HudLayout.Height));
            HudFactory.Put(_first.rectTransform, new UiRect(menu.Title.X, menu.Title.Y, menu.Title.W, 132f));
            HudFactory.Put(_second.rectTransform, new UiRect(menu.Title.X + 44f, menu.Title.Y + 132f, menu.Title.W, 132f));
            HudFactory.Put(_lamps, menu.Lamps);
            HudFactory.Put(_lampPlate, new UiRect(0f, 0f, menu.Lamps.W, menu.Lamps.H));
            HudFactory.Put(_progress, menu.Progress);
            _medals.Place();
            _settings.Place(menu.Settings);
            _map.Place(menu.HomeTile(0));
            _sneakers.Place(menu.HomeTile(1));
            _trails.Place(menu.HomeTile(2));
            _run.Place(menu.Run);
            _lit = -1;
            WriteRun();
        }

        /// <summary>Writes all texts again.</summary>
        public void Translate()
        {
            _lit = -1;
            _level = -1;
            _first.text = _ui.Text.Get(TextIds.TitleFirst);
            _second.text = _ui.Text.Get(TextIds.TitleSecond);
            _map.Write(_ui.Text.Get(TextIds.Map));
            _sneakers.Write(_ui.Text.Get(TextIds.Sneakers));
            _trails.Write(_ui.Text.Get(TextIds.Trails));
            _medals.Translate();
            WriteRun();
        }

        /// <summary>Shows the screen as the game stands.</summary>
        /// <param name="shown">Whether the title screen is on.</param>
        /// <param name="covered">Whether a menu screen lies over it; then only its picture stays.</param>
        /// <param name="locked">Whether a panel lies over it; then its buttons rest.</param>
        /// <param name="menus">Whether the player has the map, the shoes and the trails already.</param>
        /// <param name="model">The frame.</param>
        /// <param name="data">The save. It may be null while <paramref name="menus"/> is false.</param>
        /// <param name="seen">What the player has looked at.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(bool shown, bool covered, bool locked, bool menus, in HudModel model, ProgressData data, MenuNews seen, float dt)
        {
            if (shown && !_shown)
            {
                _run.Button.Guard(UiTokens.GuardSeconds);
            }

            // It is there at once, because the game starts with it, and leaves softly.
            _shown = shown;
            _fader.Tick(shown, shown ? 0f : UiTokens.FadeSeconds, dt);
            _group.blocksRaycasts = shown && !covered && !locked;
            if (!shown)
            {
                return;
            }

            Drift(dt);
            if (_front.gameObject.activeSelf == covered)
            {
                _front.gameObject.SetActive(!covered);
            }

            if (covered)
            {
                return;
            }

            SetActive(_lamps, menus);
            SetActive(_progress, menus);
            _medals.SetVisible(menus);
            _map.SetVisible(menus);
            _sneakers.SetVisible(menus);
            _trails.SetVisible(menus);
            if (!menus)
            {
                return;
            }

            _medals.Show(model.Medals, dt);
            Write(model);
            _sneakers.ShowBadge(MenuNews.PairReady(_offer, data), seen.PairCalls(data), dt);
            _trails.ShowBadge(MenuNews.TrailReady(_offer, data), seen.TrailCalls(data), dt);
        }

        private void Write(in HudModel model)
        {
            int lit = 0;
            if (model.Zones != null)
            {
                foreach (ZoneCard zone in model.Zones)
                {
                    lit += zone.Cleared ? 1 : 0;
                }
            }

            if (lit != _lit)
            {
                _lit = lit;
                HudFactory.Fit(_lampText, _ui.Text.Format(TextIds.ZonesLit, lit, MenuLayout.Zones), UiTokens.Label,
                    _ui.Layout.Menu.Lamps.W - PlateRoom - PlateEnd, 48f);
                _lampRow.Redraw();
            }

            if (model.Level != _level || model.KmH != _kmH)
            {
                _level = model.Level;
                _kmH = model.KmH;
                HudFactory.Fit(_progressText, _ui.Text.Format(TextIds.Progress, _level, _kmH), UiTokens.Button, 490f);
            }
        }

        private void WriteRun()
        {
            UiRect area = _ui.Layout.Menu.Run;
            _run.Label.fontStyle = FontStyle.BoldAndItalic;
            HudFactory.CentreRow(null, 0f, 0f, 0f, _run.Label, _ui.Text.Get(TextIds.Run), (int)RunText,
                new UiRect(30f, 0f, area.W - 60f - RunIcon - 24f, area.H));
            float text = _run.Label.preferredWidth;
            float x = 0.5f * (area.W - text - 24f - RunIcon);
            HudFactory.Put(_run.Label.rectTransform, new UiRect(x, 0f, text, area.H));
            HudFactory.Put(_run.Icon.rectTransform, new UiRect(x + text + 24f, 0.5f * (area.H - RunIcon), RunIcon, RunIcon));
            _run.Icon.Redraw();
        }

        private void DrawLamps(ShapeMesh mesh, float w, float h)
        {
            for (int i = 0; i < MenuLayout.Zones; i++)
            {
                bool on = i < _lit;
                IconSet.DrawHexagon(mesh, 0.5f * LampSize + i * (LampSize + LampGap), 0.5f * h, LampSize, on ? UiTokens.Amber : DarkLamp,
                    on ? UiTokens.Cream : DarkEdge, 2.7f);
            }
        }

        // The flakes of the live game drift through the still picture, so that it does not stand still.
        private void BuildFlakes(Transform root)
        {
            for (int i = 0; i < Flakes; i++)
            {
                float size = 8f + 3f * (i % 4);
                _flakes[i] = HudFactory.Shape("Flake", root, new UiRect(0f, 0f, size, size),
                    (mesh, w, h) => mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w, UiTokens.WithAlpha(UiTokens.White, 0.8f))).rectTransform;
            }
        }

        private void Drift(float dt)
        {
            _clock += dt;
            float width = _ui.Layout.Width;
            for (int i = 0; i < Flakes; i++)
            {
                if (_flakes[i].gameObject.activeSelf == _ui.LessMotion)
                {
                    _flakes[i].gameObject.SetActive(!_ui.LessMotion);
                }

                if (_ui.LessMotion)
                {
                    continue;
                }

                float speed = FlakeFall * (0.7f + 0.15f * (i % 5));
                float fall = Mathf.Repeat(_clock * speed + i * 211f, HudLayout.Height + 2f * FlakeRoom) - FlakeRoom;
                float sway = FlakeSway * Mathf.Sin(0.6f * _clock + 1.7f * i);
                _flakes[i].anchoredPosition = new Vector2(Mathf.Repeat(i * 0.383f, 1f) * width + sway, -fall);
            }
        }

        private MenuTile Tile(string name, int index, UiIcon icon, Action clicked)
        {
            return new MenuTile(_ui, name, _front, _ui.Layout.Menu.HomeTile(index), icon, 72f, UiTokens.Label, false, clicked);
        }

        private static void SetActive(RectTransform item, bool active)
        {
            if (item.gameObject.activeSelf != active)
            {
                item.gameObject.SetActive(active);
            }
        }
    }
}
