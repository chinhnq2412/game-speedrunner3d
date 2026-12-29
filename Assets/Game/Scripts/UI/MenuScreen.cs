using System;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A screen behind a menu button: Back at the top left, its title beside it and the Medals at the top right. It opens over the title
    /// screen or over the paused hall and leaves in the time of a fade.
    /// </summary>
    internal abstract class MenuScreen
    {
        private readonly CanvasGroup _group;
        private readonly Fader _fader;
        private readonly MenuTile _back;
        private readonly Text _title;
        private readonly string _titleId;
        private readonly MedalCounter _medals;

        /// <summary>Creates the head of the screen; the rest goes into Ground and Front.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="titleId">Id of the title.</param>
        /// <param name="back">What the Back button does.</param>
        protected MenuScreen(UiContext ui, Transform parent, string name, string titleId, Action back)
        {
            Ui = ui;
            _titleId = titleId;
            RectTransform root = HudFactory.Sheet(name, parent, out _group);
            _fader = new Fader(root);
            Ground = HudFactory.Layer("Ground", root);
            Front = HudFactory.Layer("Front", root);
            MenuLayout menu = ui.Layout.Menu;
            _back = new MenuTile(ui, "Back", Front, menu.Back, UiIcon.Back, 78f, 0, false, back);
            _title = HudFactory.Label(ui, "Title", Front, menu.ScreenTitle, UiTokens.Title, UiTokens.Cream);
            HudFactory.Title(_title, 5f, UiTokens.Drop);
            _medals = new MedalCounter(ui, Front, layout => layout.Menu.ScreenMedals);
        }

        /// <summary>True from the tap that opens the screen until the one that leaves it.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>True while the screen hides everything behind it.</summary>
        public virtual bool Covers => false;

        /// <summary>True once the screen has fully come in.</summary>
        protected bool Solid => IsOpen && _group.alpha >= 1f;

        /// <summary>The shared context.</summary>
        protected UiContext Ui { get; }

        /// <summary>The layer behind all parts.</summary>
        protected RectTransform Ground { get; }

        /// <summary>The layer of the parts.</summary>
        protected RectTransform Front { get; }

        /// <summary>Opens the screen.</summary>
        /// <param name="model">The last frame.</param>
        /// <param name="data">The save, or null.</param>
        public void Open(in HudModel model, ProgressData data)
        {
            IsOpen = true;
            Place();
            Translate();
            Choose(model, data);
        }

        /// <summary>Closes the screen.</summary>
        public void Close()
        {
            IsOpen = false;
        }

        /// <summary>Puts every part on its place.</summary>
        public virtual void Place()
        {
            MenuLayout menu = Ui.Layout.Menu;
            _back.Place(menu.Back);
            HudFactory.Put(_title.rectTransform, menu.ScreenTitle);
            _medals.Place();
        }

        /// <summary>Writes all texts again.</summary>
        public virtual void Translate()
        {
            _title.text = Ui.Text.Get(_titleId);
            _medals.Translate();
        }

        /// <summary>Shows the screen as the game stands.</summary>
        /// <param name="model">The frame.</param>
        /// <param name="data">The save, or null.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(in HudModel model, ProgressData data, float dt)
        {
            _fader.Tick(IsOpen, UiTokens.FadeSeconds, dt);
            _group.blocksRaycasts = IsOpen;
            if (IsOpen)
            {
                _medals.Show(model.Medals, dt);
                Refresh(model, data, dt);
            }
        }

        /// <summary>Chooses what the screen shows first.</summary>
        protected abstract void Choose(in HudModel model, ProgressData data);

        /// <summary>Follows the game. It runs each frame while the screen is open, so it writes only what has changed.</summary>
        protected abstract void Refresh(in HudModel model, ProgressData data, float dt);
    }
}
