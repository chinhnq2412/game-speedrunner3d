using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The pause panel. Its third button goes to the title screen from the hall; in a run it gives the run up and says what that costs.</summary>
    internal sealed class PausePanel : UiPanel
    {
        /// <summary>Size of the panel.</summary>
        public const float Width = 900f, PanelHeight = 792f;

        private const float Inner = 48f;
        private const float ButtonHeight = 144f;
        private const float ButtonGap = 24f;
        private const float FirstButton = 160f;
        private const float NoteLine = 54f, NoteRoom = 128f;

        private Text _title;
        private Text _note;
        private HudFactory.PlateButton _resume;
        private HudFactory.PlateButton _settings;
        private HudFactory.PlateButton _giveUp;
        private HudFactory.PlateButton _home;
        private Action _resumed;
        private Action _settingsOpened;
        private Action _gaveUp;
        private Action _wentHome;
        private bool _inRun;

        /// <summary>Sets what the buttons do. Call it before Build.</summary>
        public void Configure(Action resumed, Action settingsOpened, Action gaveUp, Action wentHome)
        {
            _resumed = resumed;
            _settingsOpened = settingsOpened;
            _gaveUp = gaveUp;
            _wentHome = wentHome;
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
            WriteNote();
            _home.Translate(TextIds.ToHome);
            _giveUp.Root.gameObject.SetActive(_inRun);
            _note.gameObject.SetActive(_inRun);
            _home.Root.gameObject.SetActive(!_inRun);
            PlaceBody(Ui.Layout.CentrePanel(Width, PanelHeight));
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
            _home = Button("Home", new UiRect(Inner, FirstButton + 2f * Next, RowWidth, ButtonHeight), ButtonLook.Secondary, UiIcon.Home,
                () => _wentHome?.Invoke());
            _note = HudFactory.Paragraph(Ui, "Note", Body, new UiRect(Inner, FirstButton + 3f * Next, RowWidth, NoteLine), UiTokens.Body, UiTokens.Ink,
                TextAnchor.MiddleCenter);
        }

        // One line under the button; larger letters may take two, which then stand in the middle of the room down to the edge of the panel.
        private void WriteNote()
        {
            float used = HudFactory.Wrap(_note, Ui.Text.Get(TextIds.GiveUpNote), UiTokens.Body, Width - 2f * Inner, NoteRoom);
            float middle = FirstButton + 3f * (ButtonHeight + ButtonGap) + 0.5f * NoteLine;
            if (used > 1.5f * TextSteps.LineHeight(_note.fontSize))
            {
                middle = PanelHeight - UiTokens.RadiusChip - 0.5f * NoteRoom;
            }

            float height = Mathf.Max(NoteLine, used);
            HudFactory.Put(_note.rectTransform, new UiRect(Inner, middle - 0.5f * height, Width - 2f * Inner, height));
        }
    }
}
