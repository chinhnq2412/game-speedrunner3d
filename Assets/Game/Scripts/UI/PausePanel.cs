using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The pause panel. In the hall it has two buttons; in a run a third one gives the run up and says what that costs.</summary>
    internal sealed class PausePanel : UiPanel
    {
        private const float Width = 900f;
        private const float Inner = 48f;
        private const float ButtonHeight = 144f;
        private const float ButtonGap = 24f;
        private const float FirstButton = 160f;

        private Text _title;
        private Text _note;
        private HudFactory.PlateButton _resume;
        private HudFactory.PlateButton _settings;
        private HudFactory.PlateButton _giveUp;
        private Action _resumed;
        private Action _settingsOpened;
        private Action _gaveUp;
        private bool _inRun;

        /// <summary>Sets what the buttons do. Call it before Build.</summary>
        public void Configure(Action resumed, Action settingsOpened, Action gaveUp)
        {
            _resumed = resumed;
            _settingsOpened = settingsOpened;
            _gaveUp = gaveUp;
        }

        /// <summary>Tells whether a run is open. Call it before the panel opens.</summary>
        public void SetInRun(bool inRun)
        {
            _inRun = inRun;
            Translate();
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            _title.text = Ui.Text.Get(TextIds.Paused);
            _resume.Translate(TextIds.Resume);
            _settings.Translate(TextIds.SettingsButton);
            _giveUp.Translate(TextIds.GiveUp);
            HudFactory.Fit(_note, Ui.Text.Get(TextIds.GiveUpNote), UiTokens.Body, Width - 2f * Inner);
            _giveUp.Root.gameObject.SetActive(_inRun);
            _note.gameObject.SetActive(_inRun);
            PlaceBody(Ui.Layout.CentrePanel(Width, _inRun ? 780f : 526f));
        }

        /// <inheritdoc/>
        protected override void Create()
        {
            const float RowWidth = Width - 2f * Inner;
            const float Next = ButtonHeight + ButtonGap;
            _title = HudFactory.Label(Ui, "Title", Body, new UiRect(Inner, 48f, RowWidth, 90f), UiTokens.Title, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            _resume = Button("Resume", new UiRect(Inner, FirstButton, RowWidth, ButtonHeight), ButtonLook.Primary, UiIcon.Play,
                () => _resumed?.Invoke());
            _settings = Button("Settings", new UiRect(Inner, FirstButton + Next, RowWidth, ButtonHeight), ButtonLook.Secondary, UiIcon.Gear,
                () => _settingsOpened?.Invoke());
            _giveUp = Button("GiveUp", new UiRect(Inner, FirstButton + 2f * Next, RowWidth, ButtonHeight), ButtonLook.Danger, UiIcon.Chevron,
                () => _gaveUp?.Invoke());
            _note = HudFactory.Label(Ui, "Note", Body, new UiRect(Inner, FirstButton + 3f * Next, RowWidth, 54f), UiTokens.Body, UiTokens.Ink,
                TextAnchor.MiddleCenter);
        }
    }
}
