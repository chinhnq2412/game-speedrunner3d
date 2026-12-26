using System;
using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The settings of the first version: language and crew size on the left with the fixed sentence about the crew, Calm camera
    /// and Less motion on the right. A choice counts at once.
    /// </summary>
    internal sealed class SettingsPanel : UiPanel
    {
        private const float Width = 1728f;
        private const float Height = 612f;
        private const float Inner = 48f;
        private const float ColumnWidth = 804f;
        private const float Header = 144f;
        private const float RowHeight = 132f;
        private const float RowStep = 144f;
        private const float RowPadding = 24f;
        private const float SegmentHeight = 108f;

        private sealed class Segment
        {
            public UiButton Button;
            public RectTransform Root;
            public ShapeGraphic Plate;
            public ShapeGraphic Tick;
            public Text Text;
            public string Id;
            public bool Chosen;
        }

        private sealed class Row
        {
            public Text Label;
            public string LabelId;
            public Text Note;
            public string NoteId;
            public Segment[] Segments;
            public ShapeGraphic Track;
            public UiButton Toggle;
            public RectTransform Knob;
            public ShapeGraphic KnobShape;
            public Text State;
            public bool On;
        }

        private Text _title;
        private Text _offlineNote;
        private Text _assistNote;
        private Row _language;
        private Row _crew;
        private Row _calmCamera;
        private Row _lessMotion;
        private Action _closed;
        private Action<bool> _calmCameraChanged;
        private Action<bool> _lessMotionChanged;

        /// <summary>Sets what the panel does besides its commands. Call it before Build.</summary>
        public void Configure(Action closed, Action<bool> calmCameraChanged, Action<bool> lessMotionChanged)
        {
            _closed = closed;
            _calmCameraChanged = calmCameraChanged;
            _lessMotionChanged = lessMotionChanged;
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            _title.text = Ui.Text.Get(TextIds.Settings);
            _offlineNote.text = Ui.Text.Get(TextIds.OfflineNote);
            _assistNote.text = Ui.Text.Get(TextIds.AssistNote);
            WriteSegments(_language, Ui.Vietnamese ? 1 : 0);
            WriteSegments(_crew, Mathf.Clamp(Ui.Crew, 0, 2));
            WriteToggle(_calmCamera, Ui.CalmCamera);
            WriteToggle(_lessMotion, Ui.LessMotion);
            PlaceBody(Ui.Layout.CentrePanel(Width, Height));
        }

        /// <inheritdoc/>
        protected override void Create()
        {
            HudFactory.Icon("Gear", Body, new UiRect(Inner, 36f, 72f, 72f), UiIcon.Gear, UiTokens.Ink);
            _title = HudFactory.Label(Ui, "Title", Body, new UiRect(Inner + 90f, 27f, 900f, 90f), UiTokens.Title, UiTokens.Ink);
            CreateClose();
            const float Right = Inner + ColumnWidth + 24f;
            _language = CreateSegments("Language", Header, TextIds.LanguageRow, TextIds.LanguageName, ChooseLanguage);
            _crew = CreateSegments("Crew", Header + RowStep, TextIds.CrewRow, TextIds.CrewSize, ChooseCrew);
            _offlineNote = CreateNote("OfflineNote", new UiRect(Inner, Header + 2f * RowStep, ColumnWidth, RowHeight));
            _calmCamera = CreateToggle("CalmCamera", new UiRect(Right, Header, ColumnWidth, RowHeight), TextIds.CalmCamera,
                TextIds.CalmCameraNote, () => Switch(_calmCamera, _calmCameraChanged));
            _lessMotion = CreateToggle("LessMotion", new UiRect(Right, Header + RowStep, ColumnWidth, RowHeight), TextIds.LessMotion,
                TextIds.LessMotionNote, () => Switch(_lessMotion, _lessMotionChanged));
            _assistNote = CreateNote("AssistNote", new UiRect(Right, Header + 2f * RowStep, ColumnWidth, RowHeight));
        }

        private void ChooseLanguage(int index)
        {
            Ui.Raise(UiCommand.SetLanguage, index);
        }

        private void ChooseCrew(int index)
        {
            Ui.Raise(UiCommand.SetCrew, index);
        }

        private void Switch(Row row, Action<bool> changed)
        {
            WriteToggle(row, !row.On);
            changed?.Invoke(row.On);
        }

        private void CreateClose()
        {
            RectTransform root = HudFactory.Node("Close", Body, new UiRect(Width - 144f, 0f, 144f, 144f));
            root.gameObject.AddComponent<KitHitArea>();
            UiButton button = root.gameObject.AddComponent<UiButton>();
            RectTransform face = HudFactory.Node("Face", root, new UiRect(6f, 18f, 108f, 108f));
            ShapeGraphic plate = HudFactory.Shape("Plate", face, new UiRect(0f, 0f, 108f, 108f), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo, button.Pressed ? 2f : UiTokens.Drop, 0f));
            HudFactory.Icon("Icon", face, new UiRect(24f, 24f, 60f, 60f), UiIcon.Close, UiTokens.Cream);
            button.Configure(Ui, face, plate, () => _closed?.Invoke());
            GuardWithPanel(button);
        }

        private Text CreateNote(string name, in UiRect rect)
        {
            RectTransform well = Well(name, rect);
            return HudFactory.Paragraph(Ui, "Text", well, new UiRect(30f, 6f, rect.W - 60f, rect.H - 12f), UiTokens.Body, UiTokens.Ink);
        }

        private Row CreateSegments(string name, float top, string labelId, string[] ids, Action<int> chosen)
        {
            RectTransform well = Well(name, new UiRect(Inner, top, ColumnWidth, RowHeight));
            var row = new Row
            {
                LabelId = labelId,
                Label = HudFactory.Label(Ui, "Label", well, default, UiTokens.Body, UiTokens.Ink),
                Track = HudFactory.Shape("Track", well, default,
                    (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.White, 0f, 0f)),
                Segments = new Segment[ids.Length]
            };
            for (int i = 0; i < ids.Length; i++)
            {
                int index = i;
                RectTransform root = HudFactory.Node("Choice" + i, well, default);
                root.gameObject.AddComponent<KitHitArea>();
                var segment = new Segment { Root = root, Button = root.gameObject.AddComponent<UiButton>(), Id = ids[i] };
                RectTransform face = HudFactory.Node("Face", root, default);
                segment.Plate = HudFactory.Shape("Plate", face, default, (mesh, w, h) =>
                {
                    if (segment.Chosen)
                    {
                        mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Amber, segment.Button.Pressed ? 2f : UiTokens.Drop, 0f);
                    }
                });
                segment.Tick = HudFactory.Icon("Tick", face, new UiRect(0f, 0f, 32f, 32f), UiIcon.Tick, UiTokens.Ink);
                segment.Text = HudFactory.Label(Ui, "Text", face, default, UiTokens.Label, UiTokens.LockInk);
                segment.Button.Configure(Ui, face, segment.Plate, () => chosen(index));
                GuardWithPanel(segment.Button);
                row.Segments[i] = segment;
            }

            return row;
        }

        /// <summary>Gives every choice the width of its text, and what is left to the label.</summary>
        private void WriteSegments(Row row, int chosen)
        {
            const float Tick = 38f;
            const float Side = 18f;
            float x = ColumnWidth - RowPadding;
            float right = x;
            float top = 0.5f * (RowHeight - SegmentHeight);
            for (int i = row.Segments.Length - 1; i >= 0; i--)
            {
                Segment segment = row.Segments[i];
                segment.Chosen = i == chosen;
                float text = HudFactory.Fit(segment.Text, Ui.Text.Get(segment.Id), UiTokens.Label, 320f);
                float width = Mathf.Max(112f, text + Tick + 2f * Side);
                x -= width;
                HudFactory.Put(segment.Root, new UiRect(x, -6f, width, RowStep));
                var face = new UiRect(0f, top + (segment.Chosen ? 0f : 6f), width, SegmentHeight);
                var faceNode = (RectTransform)segment.Plate.transform.parent;
                HudFactory.Put(faceNode, face);
                segment.Button.FaceMoved();
                HudFactory.Put(segment.Plate.rectTransform, new UiRect(0f, 0f, width, SegmentHeight));
                float shift = segment.Chosen ? Tick : 0f;
                float left = 0.5f * (width - text - shift);
                segment.Tick.gameObject.SetActive(segment.Chosen);
                HudFactory.Put(segment.Tick.rectTransform, new UiRect(left, 0.5f * (SegmentHeight - 32f), 32f, 32f));
                HudFactory.Put(segment.Text.rectTransform, new UiRect(left + shift, 0f, text, SegmentHeight));
                segment.Text.color = HudFactory.ColourOf(segment.Chosen ? UiTokens.Ink : UiTokens.LockInk);
                segment.Plate.Redraw();
            }

            HudFactory.Put(row.Track.rectTransform, new UiRect(x, top, right - x, SegmentHeight));
            float label = x - 2f * RowPadding;
            HudFactory.Fit(row.Label, Ui.Text.Get(row.LabelId), UiTokens.Body, label);
            HudFactory.Put(row.Label.rectTransform, new UiRect(RowPadding, 0f, label, RowHeight));
        }

        private Row CreateToggle(string name, in UiRect rect, string labelId, string noteId, Action clicked)
        {
            RectTransform well = Well(name, rect);
            var row = new Row
            {
                LabelId = labelId,
                NoteId = noteId,
                Label = HudFactory.Label(Ui, "Label", well, new UiRect(RowPadding, 16f, 480f, 54f), UiTokens.Body, UiTokens.Ink),
                Note = HudFactory.Label(Ui, "Note", well, new UiRect(RowPadding, 70f, 480f, 46f), UiTokens.Label, UiTokens.LockInk),
                State = HudFactory.Label(Ui, "State", well, new UiRect(rect.W - RowPadding - 168f - 104f, 0f, 90f, RowHeight), UiTokens.Label,
                    UiTokens.Ink, TextAnchor.MiddleRight)
            };
            RectTransform root = HudFactory.Node("Toggle", well, new UiRect(rect.W - RowPadding - 168f, -6f, 168f, RowStep));
            root.gameObject.AddComponent<KitHitArea>();
            row.Toggle = root.gameObject.AddComponent<UiButton>();
            RectTransform face = HudFactory.Node("Face", root, new UiRect(0f, 24f, 168f, 96f));
            row.Track = HudFactory.Shape("Track", face, new UiRect(0f, 0f, 168f, 96f), (mesh, w, h) =>
                mesh.Plate(0f, 0f, w, h, 0.5f * h, row.On ? UiTokens.Aqua : UiTokens.White, 0f, 0f));
            row.KnobShape = HudFactory.Shape("Knob", face, new UiRect(12f, 12f, 72f, 72f), (mesh, w, h) =>
            {
                mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w, UiTokens.Ink);
                mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w - UiTokens.Stroke, row.On ? UiTokens.Cream : UiTokens.Lock);
                if (row.On)
                {
                    IconSet.Draw(mesh, UiIcon.Tick, 0.5f * w, 0.5f * h, 40f, UiTokens.Ink);
                }
            });
            row.Knob = row.KnobShape.rectTransform;
            row.Toggle.Configure(Ui, face, null, clicked);
            GuardWithPanel(row.Toggle);
            return row;
        }

        private void WriteToggle(Row row, bool on)
        {
            row.On = on;
            HudFactory.Fit(row.Label, Ui.Text.Get(row.LabelId), UiTokens.Body, 470f);
            HudFactory.Fit(row.Note, Ui.Text.Get(row.NoteId), UiTokens.Label, 470f);
            row.State.text = Ui.Text.Get(on ? TextIds.On : TextIds.Off);
            HudFactory.Put(row.Knob, new UiRect(on ? 84f : 12f, 12f, 72f, 72f));
            row.Track.Redraw();
            row.KnobShape.Redraw();
        }
    }
}
