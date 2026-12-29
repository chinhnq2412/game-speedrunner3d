using System;
using System.Collections.Generic;
using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The settings (UI_DESIGN.md section 6.10): three tabs with their rows. A choice counts at once. The progress can be erased from here too,
    /// but only when the panel was opened from the title screen, where no run is open that would still belong to it.
    /// </summary>
    internal sealed class SettingsPanel : UiPanel
    {
        /// <summary>Size of the panel.</summary>
        public const float Width = 1728f, PanelHeight = 912f;

        /// <summary>The tabs by their number.</summary>
        public const int GameTab = 0, WorldTab = 1, AssistTab = 2;

        private const float Inner = 48f, Header = 144f, RowStep = 144f;
        private const float Right = Inner + SettingRow.Width + 24f;
        private const float TabWidth = 300f, TabHeight = 96f, TabGap = 12f, TabsLeft = Width - Header - 3f * (TabWidth + TabGap) - TabGap;
        private const float TabSide = 20f, TickSize = 32f, TickGap = 8f;
        private const float NoteSide = 30f, NoteRoom = 128f;
        private const int TipsLine = 3;
        private const float LoudnessStep = 0.05f;
        private const float LeastSpeed = 0.5f, MostSpeed = 2f, SpeedStep = 0.1f;

        private readonly List<SettingRow> _rows = new List<SettingRow>();
        private readonly Tab[] _tabs = new Tab[3];
        private Text _title;
        private Text _offlineNote;
        private Text _assistNote;
        private SwitchRow _vibration;
        private ActionRow _tips;
        private ActionRow _resetRow;
        private SwitchRow _playTest;
        private ResetView _reset;
        private Func<ProgressData> _saved;
        private Action<Action<ProgressData>> _save;
        private Action _closed;
        private Action _erased;
        private bool _atHome;

        /// <summary>The tab that is open.</summary>
        public int OpenTab { get; private set; }

        /// <summary>Whether the device can vibrate. It is asked outside, so that a test can say both.</summary>
        public bool CanVibrate { get; set; }

        /// <summary>Sets where the values come from and what the panel does besides its commands. Call it before Build.</summary>
        /// <param name="saved">Gives the settings.</param>
        /// <param name="save">Changes the settings.</param>
        /// <param name="closed">Closes the panel.</param>
        /// <param name="erased">Erases the progress, after both questions.</param>
        public void Configure(Func<ProgressData> saved, Action<Action<ProgressData>> save, Action closed, Action erased)
        {
            _saved = saved;
            _save = save;
            _closed = closed;
            _erased = erased;
        }

        /// <summary>
        /// Adds the switch of a play test. Only a build that is made for one calls this. The switch shows when the panel is opened from the title
        /// screen: the scene is loaded again behind it, and no run may be open then.
        /// </summary>
        /// <param name="playTest">The play test.</param>
        public void OfferPlayTest(IPlayTest playTest)
        {
            if (_playTest == null)
            {
                _playTest = new SwitchRow(Ui, _tabs[GameTab].Page, "PlayTest", Right, RowTop(TipsLine), TextIds.PlayTestRow, null, () => playTest.On,
                    playTest.Turn);
                Add(_playTest);
                PlacePlayTest();
            }
        }

        /// <summary>Begins with the first tab. Call it before the panel opens.</summary>
        /// <param name="atHome">It is opened from the title screen, so the progress may be erased.</param>
        public void Begin(bool atHome)
        {
            _atHome = atHome;
            _tips.Done = false;
            _reset.Show(ResetView.Closed);
            PlacePlayTest();
            OpenTab = GameTab;
            ShowTab();
            Translate();
        }

        /// <summary>Goes back from a question about the progress to the rows. Nothing is erased.</summary>
        /// <returns>True when a question was open.</returns>
        public bool KeepProgress()
        {
            if (_reset.Step == ResetView.Closed)
            {
                return false;
            }

            Ask(ResetView.Closed);
            return true;
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            _title.text = Ui.Text.Get(TextIds.Settings);
            _vibration.Reason = CanVibrate ? null : TextIds.NoVibration;
            _resetRow.Reason = _atHome ? null : TextIds.ResetAtHome;
            for (int i = 0; i < _tabs.Length; i++)
            {
                WriteTab(i);
            }

            foreach (SettingRow row in _rows)
            {
                row.Write();
            }

            WriteNote(_offlineNote, TextIds.OfflineNote);
            WriteNote(_assistNote, TextIds.AssistNote);
            _reset.Write();
            PlaceBody(Ui.Layout.CentrePanel(Width, PanelHeight));
        }

        /// <inheritdoc/>
        protected override void Create()
        {
            HudFactory.Icon("Gear", Body, new UiRect(Inner, 36f, 72f, 72f), UiIcon.Gear, UiTokens.Ink);
            _title = HudFactory.Label(Ui, "Title", Body, new UiRect(Inner + 90f, 27f, 480f, 90f), UiTokens.Title, UiTokens.Ink);
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i] = CreateTab(i);
            }

            CreateClose();
            CreateGame(_tabs[GameTab].Page);
            CreateWorld(_tabs[WorldTab].Page);
            CreateAssist(_tabs[AssistTab].Page);
            _reset = new ResetView(Ui, Body, new UiRect(Inner, Header, Width - 2f * Inner, 5f * RowStep), () => Ask(ResetView.Second),
                () => Ask(ResetView.Closed), () => _erased?.Invoke());
            ShowTab();
        }

        /// <inheritdoc/>
        protected override void GuardParts()
        {
            base.GuardParts();
            foreach (SettingRow row in _rows)
            {
                // The time of a row that does not show stands still: it would ignore the first tap after its tab was opened.
                if (row.Shown)
                {
                    row.Guard(UiTokens.GuardSeconds);
                }
            }

            _reset.Guard(UiTokens.GuardSeconds);
        }

        private void CreateGame(Transform page)
        {
            Add(new SliderRow(Ui, page, "Music", Inner, RowTop(0), TextIds.MusicRow, null, 0f, 1f, LoudnessStep, () => _saved().music,
                value => _save(data => data.music = value)));
            Add(new SliderRow(Ui, page, "Sound", Inner, RowTop(1), TextIds.SoundRow, null, 0f, 1f, LoudnessStep, () => _saved().sound,
                value => _save(data => data.sound = value)));
            _vibration = Switch(page, "Vibration", Inner, 2, TextIds.VibrationRow, null, () => _saved().vibration, (data, on) => data.vibration = on);

            // The game saves the language and the crew size; the interface shows them at once.
            Add(new ChoiceRow(Ui, page, "Language", Inner, RowTop(3), TextIds.LanguageRow, TextIds.LanguageName, 2, () => Ui.Vietnamese ? 1 : 0,
                number => Ui.Raise(UiCommand.SetLanguage, number)));
            Choice(page, "TextSize", Inner, 4, TextIds.TextSizeRow, TextIds.SizeName, 3, () => _saved().textSize, (data, number) => data.textSize = number);
            Choice(page, "ButtonSize", Right, 0, TextIds.ButtonSizeRow, TextIds.SizeName, 2, () => _saved().buttonSize,
                (data, number) => data.buttonSize = number);
            Choice(page, "JumpSide", Right, 1, TextIds.JumpSideRow, TextIds.SideName, 2, () => _saved().jumpSide, (data, number) => data.jumpSide = number);
            Add(new SliderRow(Ui, page, "CameraSpeed", Right, RowTop(2), TextIds.CameraSpeedRow, TextIds.Percent, LeastSpeed, MostSpeed, SpeedStep,
                () => _saved().cameraSpeed, value => _save(data => data.cameraSpeed = value)));
            _tips = new ActionRow(Ui, page, "Tips", Right, RowTop(TipsLine), TextIds.TipsRow, TextIds.TipsButton, ButtonLook.Secondary, UiIcon.Replay, ShowTips);
            _resetRow = new ActionRow(Ui, page, "ResetProgress", Right, RowTop(4), TextIds.ResetRow, TextIds.ResetButton, ButtonLook.Danger, UiIcon.None,
                () => Ask(ResetView.First));
            Add(_tips);
            Add(_resetRow);
        }

        // The rows "Name tags" and "Meet the crew" of the design are left out: no label hangs over the crew since 2026-12-24 (owner), and the
        // page about the crew does not exist yet.
        private void CreateWorld(Transform page)
        {
            Add(new ChoiceRow(Ui, page, "Crew", Inner, RowTop(0), TextIds.CrewRow, TextIds.CrewSize, 3, () => Mathf.Clamp(Ui.Crew, 0, 2),
                number => Ui.Raise(UiCommand.SetCrew, number)));
            Switch(page, "SoftSnow", Inner, 1, TextIds.SoftSnowRow, null, () => _saved().softSnow, (data, on) => data.softSnow = on);
            _offlineNote = CreateNote(page, "OfflineNote", Right, 0);
        }

        private void CreateAssist(Transform page)
        {
            Switch(page, "AutoRun", Inner, 0, TextIds.AutoRun, TextIds.AutoRunNote, () => _saved().autoRun, (data, on) => data.autoRun = on);
            Switch(page, "SafetyBar", Inner, 1, TextIds.SafetyBar, TextIds.SafetyBarNote, () => _saved().safetyBar, (data, on) => data.safetyBar = on);
            Switch(page, "CalmDangers", Inner, 2, TextIds.CalmDangers, TextIds.CalmDangersNote, () => _saved().calmDangers,
                (data, on) => data.calmDangers = on);
            Switch(page, "ClearDangers", Inner, 3, TextIds.ClearDangers, TextIds.ClearDangersNote, () => _saved().clearDangers,
                (data, on) => data.clearDangers = on);
            Switch(page, "SoundCaptions", Inner, 4, TextIds.SoundCaptions, TextIds.SoundCaptionsNote, () => _saved().soundCaptions,
                (data, on) => data.soundCaptions = on);
            Switch(page, "CalmCamera", Right, 0, TextIds.CalmCamera, TextIds.CalmCameraNote, () => _saved().calmCamera, (data, on) => data.calmCamera = on);
            Switch(page, "LessMotion", Right, 1, TextIds.LessMotion, TextIds.LessMotionNote, () => _saved().lessMotion, (data, on) => data.lessMotion = on);
            _assistNote = CreateNote(page, "AssistNote", Right, 2);
        }

        // The tab Game is full: while the switch of a play test shows, it has the place of the tips, and they stand in the tab World.
        private void PlacePlayTest()
        {
            if (_playTest != null)
            {
                _playTest.Show(_atHome);
                _tips.Move(_tabs[_atHome ? WorldTab : GameTab].Page, Right, RowTop(_atHome ? 1 : TipsLine));
            }
        }

        private static float RowTop(int line)
        {
            return Header + line * RowStep;
        }

        private void Add(SettingRow row)
        {
            _rows.Add(row);
        }

        private SwitchRow Switch(Transform page, string name, float x, int line, string labelId, string noteId, Func<bool> read,
            Action<ProgressData, bool> write)
        {
            var row = new SwitchRow(Ui, page, name, x, RowTop(line), labelId, noteId, read, on => _save(data => write(data, on)));
            Add(row);
            return row;
        }

        private void Choice(Transform page, string name, float x, int line, string labelId, string[] ids, int count, Func<int> read,
            Action<ProgressData, int> write)
        {
            Add(new ChoiceRow(Ui, page, name, x, RowTop(line), labelId, ids, count, read, number => _save(data => write(data, number))));
        }

        private void ShowTips()
        {
            Ui.Raise(UiCommand.ShowTips);
            _tips.Done = true;
            _tips.Write();
        }

        /// <summary>Asks a question about the progress in the place of the rows, or shows the rows again.</summary>
        private void Ask(int step)
        {
            _reset.Show(step);
            ShowTab();
            GuardParts();
        }

        private void ShowTab()
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Page.gameObject.SetActive(i == OpenTab && _reset.Step == ResetView.Closed);
            }
        }

        // Whoever leaves a question by a tab has not answered it, so nothing is erased.
        private void PressTab(int number)
        {
            _reset.Show(ResetView.Closed);
            OpenTab = number;
            ShowTab();
            for (int i = 0; i < _tabs.Length; i++)
            {
                WriteTab(i);
            }
        }

        private Tab CreateTab(int number)
        {
            string name = NumberText.Whole(number, false);
            RectTransform root = HudFactory.Node("Tab" + name, Body, new UiRect(TabsLeft + number * (TabWidth + TabGap), 0f, TabWidth, Header));
            root.gameObject.AddComponent<KitHitArea>();
            var tab = new Tab { Button = root.gameObject.AddComponent<UiButton>() };
            RectTransform face = HudFactory.Node("Face", root, new UiRect(0f, 0.5f * (Header - TabHeight), TabWidth, TabHeight));
            tab.Plate = HudFactory.Shape("Plate", face, new UiRect(0f, 0f, TabWidth, TabHeight), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, number == OpenTab ? UiTokens.Cream : UiTokens.Indigo,
                    tab.Button.Pressed ? 2f : UiTokens.Drop, 0f));
            tab.Tick = HudFactory.Icon("Tick", face, new UiRect(0f, 0f, TickSize, TickSize), UiIcon.Tick, UiTokens.Ink).rectTransform;
            tab.Name = HudFactory.Label(Ui, "Name", face, default, UiTokens.Label, UiTokens.Cream);
            tab.Page = HudFactory.Node("Page" + name, Body, new UiRect(0f, 0f, Width, PanelHeight));
            tab.Button.Configure(Ui, face, tab.Plate, () => PressTab(number));
            GuardWithPanel(tab.Button);
            return tab;
        }

        private void WriteTab(int number)
        {
            Tab tab = _tabs[number];
            bool open = number == OpenTab;
            tab.Tick.gameObject.SetActive(open);
            tab.Name.color = HudFactory.ColourOf(open ? UiTokens.Ink : UiTokens.Cream);
            HudFactory.CentreRow(open ? tab.Tick : null, TickSize, TickSize, TickGap, tab.Name, Ui.Text.Get(TextIds.SettingsTab[number]), UiTokens.Label,
                new UiRect(TabSide, 0f, TabWidth - 2f * TabSide, TabHeight));
            tab.Plate.Redraw();
        }

        private void CreateClose()
        {
            RectTransform root = HudFactory.Node("Close", Body, new UiRect(Width - Header, 0f, Header, Header));
            root.gameObject.AddComponent<KitHitArea>();
            UiButton button = root.gameObject.AddComponent<UiButton>();
            RectTransform face = HudFactory.Node("Face", root, new UiRect(6f, 18f, 108f, 108f));
            ShapeGraphic plate = HudFactory.Shape("Plate", face, new UiRect(0f, 0f, 108f, 108f), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo, button.Pressed ? 2f : UiTokens.Drop, 0f));
            HudFactory.Icon("Icon", face, new UiRect(24f, 24f, 60f, 60f), UiIcon.Close, UiTokens.Cream);
            button.Configure(Ui, face, plate, () => _closed?.Invoke());
            GuardWithPanel(button);
        }

        private Text CreateNote(Transform page, string name, float x, int line)
        {
            RectTransform well = Well(name, new UiRect(x, RowTop(line), SettingRow.Width, SettingRow.Height));
            well.SetParent(page, false);
            return HudFactory.Paragraph(Ui, "Text", well,
                new UiRect(NoteSide, 0.5f * (SettingRow.Height - NoteRoom), SettingRow.Width - 2f * NoteSide, NoteRoom), UiTokens.Body, UiTokens.Ink);
        }

        private void WriteNote(Text note, string id)
        {
            HudFactory.Wrap(note, Ui.Text.Get(id), UiTokens.Body, SettingRow.Width - 2f * NoteSide, NoteRoom);
        }

        private sealed class Tab
        {
            public UiButton Button;
            public ShapeGraphic Plate;
            public RectTransform Tick;
            public Text Name;
            public Transform Page;
        }
    }
}
