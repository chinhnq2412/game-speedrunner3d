using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// One line with an icon under the Speedo, for 2.4 s (UI_DESIGN.md section 5) or, when it counts, for a time of its own. There is one at a
    /// time: a new one takes the place of the old one. It covers the line of the spark count and lies outside the HUD, so it is read beside a result panel as well.
    /// </summary>
    internal sealed class Toast
    {
        private const float Shown = 2.4f;
        private const float IconSize = 48f, IconInset = 24f, TextLeft = 88f, TextRight = 28f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly ShapeGraphic _plate;
        private readonly ShapeGraphic _icon;
        private readonly Text _text;
        private readonly KitPop _pop;
        private UiIcon _kind = UiIcon.Replay;
        private bool _onHome;
        private string _id;
        private int _number;
        private int _of;
        private UiRect _box;
        private float _left;

        public Toast(UiContext ui, Transform parent)
        {
            _ui = ui;
            _box = ui.Layout.Toast;
            _root = HudFactory.Node("Toast", parent, _box);
            _plate = HudFactory.Shape("Plate", _root, default, (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo, UiTokens.Drop, 0f));
            _icon = HudFactory.Shape("Icon", _root, new UiRect(IconInset, 0.5f * (_box.H - IconSize), IconSize, IconSize),
                (mesh, w, h) => IconSet.Draw(mesh, _kind, 0.5f * w, 0.5f * h, h, UiTokens.Amber));
            _text = HudFactory.Label(ui, "Text", _root, default, UiTokens.Label, UiTokens.Cream);
            _pop = _root.gameObject.AddComponent<KitPop>();
            _root.gameObject.SetActive(false);
        }

        /// <summary>Gets whether a line is on the screen.</summary>
        public bool Visible => _left > 0f;

        /// <summary>Gets the plate on the canvas. It gets wider when its text has no room even in the smallest size.</summary>
        public UiRect Box => _box;

        /// <summary>Puts the plate on its place and writes its text again, after the screen or the language has changed.</summary>
        public void Place()
        {
            UiRect least = _onHome ? _ui.Layout.Menu.HomeToast : _ui.Layout.Toast;
            string line = _id == null ? string.Empty : _of > 0 ? _ui.Text.Format(_id, _number, _of) : _ui.Text.Get(_id);
            float text = HudFactory.Fit(_text, line, UiTokens.Label, least.W - TextLeft - TextRight, least.H);
            _box = new UiRect(least.X, least.Y, Mathf.Max(least.W, TextLeft + text + TextRight), least.H);
            HudFactory.Put(_root, _box);
            HudFactory.Put(_plate.rectTransform, new UiRect(0f, 0f, _box.W, _box.H));
            HudFactory.Put(_text.rectTransform, new UiRect(TextLeft, 0f, text, _box.H));
            _plate.Redraw();
        }

        /// <summary>Tells the line whether the title screen is on, where it stands below the city lights.</summary>
        /// <param name="onHome">True on the title screen.</param>
        public void SetOnHome(bool onHome)
        {
            if (_onHome != onHome)
            {
                _onHome = onHome;
                Place();
            }
        }

        /// <summary>Shows a line.</summary>
        /// <param name="id">Id of its text.</param>
        /// <param name="icon">The icon before it.</param>
        public void Open(string id, UiIcon icon = UiIcon.Replay)
        {
            Open(id, icon, 0, 0, Shown);
        }

        /// <summary>Shows a line that counts.</summary>
        /// <param name="id">Id of its text, with a place for both numbers.</param>
        /// <param name="icon">The icon before it.</param>
        /// <param name="number">Which one.</param>
        /// <param name="of">How many there are; 0 for a line without numbers.</param>
        /// <param name="seconds">How long it stays.</param>
        public void Open(string id, UiIcon icon, int number, int of, float seconds)
        {
            _id = id;
            _number = number;
            _of = of;
            _kind = icon;
            _icon.Redraw();
            _left = seconds;
            Place();
            _pop.Configure(_ui.LessMotion ? 1f : 0.6f, _ui.LessMotion ? 0f : UiTokens.PopSeconds);
            _root.gameObject.SetActive(true);
        }

        /// <summary>Lets time pass.</summary>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Tick(float dt)
        {
            if (_left <= 0f)
            {
                return;
            }

            _left -= dt;
            if (_left <= 0f)
            {
                _root.gameObject.SetActive(false);
            }
        }
    }
}
