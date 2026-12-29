using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The end of zone 9 (UI_DESIGN.md section 6.8): title, three numbers and the buttons over the lit city, and the credits. It fills the screen
    /// and has neither a plate nor a veil, because the city and the crew behind it are the picture. FinishStages says what shows when.
    /// </summary>
    internal sealed class FinishPanel : UiPanel
    {
        private const float StatInner = 30f, LabelTop = 7f, LabelRoom = 49f, ValueTop = 54f, ValueRoom = 64f, ValueHigh = 60f;
        private const float TitleOutline = 11f, TitleDrop = 10f;

        // The first line of the credits begins a little above the foot of the screen, so that something moves from the first moment on.
        private const float RollFrom = HudLayout.Height - 80f;

        private readonly FinishStages _stages = new FinishStages();
        private readonly CreditPages _pages = new CreditPages();
        private readonly List<Text> _lines = new List<Text>();
        private List<CreditLine> _credits;
        private Fader _front;
        private Fader _back;
        private Text _title;
        private Stat _time;
        private Stat _level;
        private Stat _medals;
        private HudFactory.PlateButton _toHall;
        private HudFactory.PlateButton _toHallFirst;
        private HudFactory.PlateButton _openCredits;
        private HudFactory.PlateButton _overdrive;
        private HudFactory.PlateButton _skip;
        private RectTransform _roll;
        private Action _wished;
        private ResultModel _model;
        private float _seconds = FinishStages.MostSeconds;
        private bool _further;
        private bool _still;
        private bool _answered;
        private int _page;

        /// <summary>What shows now.</summary>
        public FinishStage Stage => _stages.Stage;

        /// <inheritdoc/>
        protected override bool HasPlate => false;

        /// <summary>Sets what OVERDRIVE does before it leads to the hall like the other button. Call it before Build.</summary>
        /// <param name="wished">Remembers the wish until the hall is there.</param>
        public void Configure(Action wished)
        {
            _wished = wished;
        }

        /// <summary>Sets what the finish shows and begins it. Call it before the panel opens.</summary>
        /// <param name="model">The result.</param>
        /// <param name="further">An Overdrive can be taken now.</param>
        public void SetModel(in ResultModel model, bool further)
        {
            _model = model;
            _further = further;
            _answered = false;
            _stages.Begin(model.FirstFinish);
            Translate();
            _front.Tick(Stage == FinishStage.Panel, 0f, 0f);
            _back.Tick(false, 0f, 0f);
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            FinishLayout places = Ui.Layout.Finish;
            PlaceBody(new UiRect(0f, 0f, Ui.Layout.Width, HudLayout.Height));
            HudFactory.Put(_title.rectTransform, places.Title);
            HudFactory.Fit(_title, Ui.Text.Get(TextIds.FinishTitle), UiTokens.Display, places.Title.W);
            _time.Write(places.Stat(0), Ui.Text.Get(TextIds.FinishTime), NumberText.Clock(_model.Seconds));
            _level.Write(places.Stat(1), Ui.Text.Get(TextIds.FinishLevel), NumberText.Whole(_model.Level, Ui.Vietnamese));
            _medals.Write(places.Stat(2), Ui.Text.Get(TextIds.FinishMedals), "+" + Ui.Amount(_model.Prize));

            // The primary button stands at the right end. Without an Overdrive that is the way to the hall, in its other look.
            int count = _further ? FinishLayout.MostButtons : FinishLayout.MostButtons - 1;
            PlaceButton(_toHall, _further, places.Button(0, count), TextIds.ToHall);
            PlaceButton(_openCredits, true, places.Button(_further ? 1 : 0, count), TextIds.FinishCredits);
            PlaceButton(_overdrive, _further, places.Button(count - 1, count), TextIds.FinishOverdrive);
            PlaceButton(_toHallFirst, !_further, places.Button(count - 1, count), TextIds.ToHall);
            PlaceButton(_skip, true, places.Skip, TextIds.FinishSkip);
            WriteCredits();
        }

        /// <summary>What the Back button of the device does: it skips the credits as soon as SKIP does, and leads from the panel to the hall.</summary>
        public void AnswerBack()
        {
            if (_stages.CanAnswer)
            {
                Answer(false);
            }
            else
            {
                Skip();
            }
        }

        /// <inheritdoc/>
        protected override void Create()
        {
            RectTransform front = HudFactory.Layer("Front", Body);
            _front = new Fader(front);
            _time = new Stat(Ui, front, "Time");
            _level = new Stat(Ui, front, "Level");
            _medals = new Stat(Ui, front, "Medals");
            _title = HudFactory.Label(Ui, "Title", front, default, UiTokens.Display, UiTokens.Cream, TextAnchor.MiddleCenter);
            HudFactory.Title(_title, TitleOutline, TitleDrop);
            _toHall = Button("ToHall", front, ButtonLook.Secondary, UiIcon.None, () => Answer(false));
            _toHallFirst = Button("ToHallFirst", front, ButtonLook.Primary, UiIcon.None, () => Answer(false));
            _openCredits = Button("OpenCredits", front, ButtonLook.Secondary, UiIcon.None, OpenCredits);
            _overdrive = Button("Overdrive", front, ButtonLook.Primary, UiIcon.Bolt, () => Answer(true));

            RectTransform back = HudFactory.Layer("Credits", Body);
            _back = new Fader(back);
            _roll = HudFactory.Node("Roll", back, default);

            // It moves in every frame: on a canvas of its own nothing else is batched again with it.
            _roll.gameObject.AddComponent<Canvas>();
            _credits = CreditLines.All();
            foreach (CreditLine line in _credits)
            {
                Text text = HudFactory.Label(Ui, "Line" + _lines.Count, _roll, default, line.Size, UiTokens.Cream, TextAnchor.MiddleCenter);
                bool large = line.Size >= UiTokens.Display;
                HudFactory.Title(text, large ? TitleOutline : line.Size >= UiTokens.Title ? 7f : 5f, large ? TitleDrop : 3f);
                _lines.Add(text);
            }

            _skip = Button("Skip", back, ButtonLook.Secondary, UiIcon.None, Skip);
        }

        /// <inheritdoc/>
        protected override void Tick(float age, float dt)
        {
            if (_stages.Tick(dt, _seconds))
            {
                Enter();
            }

            bool panel = Stage == FinishStage.Panel;
            bool credits = Stage == FinishStage.Credits;
            _front.Tick(panel, panel ? UiTokens.PanelSeconds : UiTokens.FadeSeconds, dt);
            _back.Tick(credits, UiTokens.FadeSeconds, dt);
            if (credits)
            {
                if (_skip.Button.Interactable != _stages.CanSkip)
                {
                    _skip.Enable(_stages.CanSkip);
                }

                MoveCredits();
            }
        }

        private HudFactory.PlateButton Button(string name, Transform parent, ButtonLook look, UiIcon icon, Action clicked)
        {
            HudFactory.PlateButton button = HudFactory.Button(Ui, name, parent, default, look, icon, clicked);
            GuardWithPanel(button.Button);
            return button;
        }

        private static void PlaceButton(HudFactory.PlateButton button, bool shown, in UiRect place, string id)
        {
            button.Root.gameObject.SetActive(shown);
            button.Place(place);
            button.Translate(id);
        }

        private void Answer(bool overdrive)
        {
            // One answer for each panel: the game needs up to 120 ms to close it.
            if (_answered || !IsOpen || IsLeaving || Stage != FinishStage.Panel)
            {
                return;
            }

            _answered = true;
            if (overdrive)
            {
                _wished?.Invoke();
            }

            Ui.Raise(UiCommand.ToHall);
        }

        private void OpenCredits()
        {
            if (!_answered && IsOpen && !IsLeaving && _stages.OpenCredits())
            {
                Enter();
            }
        }

        private void Skip()
        {
            if (IsOpen && !IsLeaving && _stages.Skip())
            {
                Enter();
            }
        }

        // Other parts come under the finger, so all of them ignore it for a moment.
        private void Enter()
        {
            GuardParts();
            if (Stage == FinishStage.Credits)
            {
                WriteCredits();
                _skip.Enable(false);
                MoveCredits();
            }
        }

        private void WriteCredits()
        {
            UiRect place = Ui.Layout.Finish.Credits;
            _still = Ui.LessMotion;
            _pages.Clear();
            for (int i = 0; i < _lines.Count; i++)
            {
                CreditLine line = _credits[i];
                HudFactory.Fit(_lines[i], line.Name ?? Ui.Text.Get(line.Id), line.Size, place.W);
                _pages.Add(line.Before, TextSteps.LineHeight(_lines[i].fontSize), _still ? place.H : 0f);
            }

            HudFactory.Put(_roll, new UiRect(place.X, place.Y, place.W, _pages.Height));
            for (int i = 0; i < _lines.Count; i++)
            {
                HudFactory.Put(_lines[i].rectTransform, new UiRect(0f, _pages.TopOf(i), place.W, TextSteps.LineHeight(_lines[i].fontSize)));
            }

            _seconds = _still ? FinishStages.SecondsOfPages(_pages.Count) : FinishStages.SecondsOfRoll(RollFrom + _pages.Height);
            _page = -1;
        }

        private void MoveCredits()
        {
            float share = Mathf.Clamp01(_stages.Age / _seconds);
            int page = Mathf.Min((int)(share * _pages.Count), _pages.Count - 1);
            if (page != _page)
            {
                _page = page;
                for (int i = 0; i < _lines.Count; i++)
                {
                    _lines[i].gameObject.SetActive(_pages.PageOf(i) == page);
                }
            }

            if (!_still)
            {
                float top = RollFrom - share * (RollFrom + _pages.Height);
                _roll.anchoredPosition = new Vector2(_roll.anchoredPosition.x, -(top + 0.5f * _pages.Height));
            }
        }

        /// <summary>A plate with a word and its value.</summary>
        private sealed class Stat
        {
            private readonly RectTransform _root;
            private readonly ShapeGraphic _plate;
            private readonly Text _label;
            private readonly Text _value;

            public Stat(UiContext ui, Transform parent, string name)
            {
                _root = HudFactory.Node(name, parent, default);
                _plate = HudFactory.Shape("Plate", _root, default, (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo));
                _label = HudFactory.Label(ui, "Label", _root, default, UiTokens.Label, UiTokens.Cream, TextAnchor.MiddleCenter);
                _value = HudFactory.Label(ui, "Value", _root, default, UiTokens.Button, UiTokens.Amber, TextAnchor.MiddleCenter);
            }

            public void Write(in UiRect place, string label, string value)
            {
                float room = place.W - 2f * StatInner;
                HudFactory.Put(_root, place);
                HudFactory.Put(_plate.rectTransform, new UiRect(0f, 0f, place.W, place.H));
                HudFactory.Put(_label.rectTransform, new UiRect(StatInner, LabelTop, room, LabelRoom));
                HudFactory.Put(_value.rectTransform, new UiRect(StatInner, ValueTop, room, ValueHigh));
                HudFactory.Fit(_label, label, UiTokens.Label, room, LabelRoom);
                HudFactory.Fit(_value, value, UiTokens.Button, room, ValueRoom);
                _plate.Redraw();
            }
        }
    }
}
