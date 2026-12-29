using System;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Explains the trade of an Overdrive and asks twice before it is made, because nothing brings the level back (UI_DESIGN.md section 6.7).
    /// It also opens before the level is reached and shows how far it is; and when every tier has been taken it says so.
    /// </summary>
    internal sealed class OverdrivePanel : UiPanel
    {
        /// <summary>Size of the panel.</summary>
        public const float Width = 1560f, PanelHeight = 876f;

        private const float Inner = 48f, Row = Width - 2f * Inner, Half = 708f;
        private const float TitleIcon = 76f, TitleGap = 16f;
        private const float WellTop = 162f, WellHeight = 336f, WellInner = 30f;
        private const float ValueMiddle = 104f, ValueHeight = 120f, ValueGap = 28f, Arrow = 84f;
        private const float LineTop = 186f, LineHeight = 136f;
        private const float KeepTop = 558f, KeepTopWithBar = 516f, KeepHeight = 66f;
        private const float BarTop = 594f, BarHeight = 60f, BarThick = 36f, BarGap = 24f;
        private const float ButtonTop = 684f, ButtonHeight = 144f;

        private Trade _level;
        private Trade _factor;
        private RectTransform _full;
        private Text _fullValue;
        private Text _fullLine;
        private RectTransform _fullTick;
        private Text _title;
        private Text _keep;
        private RectTransform _progress;
        private ShapeGraphic _bar;
        private Text _progressText;
        private HudFactory.PlateButton _later;
        private HudFactory.PlateButton _go;
        private Action _left;
        private Action _taken;
        private int _now;
        private int _needed;
        private float _factorNow = 1f;
        private float _factorThen = 1f;

        /// <summary>The second step is asked: the next tap on the right button makes the trade.</summary>
        public bool Sure { get; private set; }

        /// <summary>NOT YET on the canvas. Behind it lies the stick, so a second tap there must fall through to nothing.</summary>
        public UiRect LaterBox
        {
            get
            {
                UiRect place = Ui.Layout.CentrePanel(Width, PanelHeight);
                return new UiRect(place.X + Inner, place.Y + ButtonTop, Half, ButtonHeight);
            }
        }

        private bool Ready => _needed > 0 && _now >= _needed;

        /// <summary>Sets what the buttons do. Call it before Build.</summary>
        /// <param name="left">NOT YET.</param>
        /// <param name="taken">The second confirmation.</param>
        public void Configure(Action left, Action taken)
        {
            _left = left;
            _taken = taken;
        }

        /// <summary>Takes the values of the trade and begins with the first question. Call it before the panel opens.</summary>
        /// <param name="model">State of the game.</param>
        public void SetModel(in HudModel model)
        {
            _now = model.Level;
            _needed = model.OverdriveLevel;
            _factorNow = model.OverdriveNow;
            _factorThen = model.OverdriveThen;
            Sure = false;
            Translate();
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            ITextTable text = Ui.Text;
            bool further = _needed > 0;
            _title.text = text.Get(TextIds.Overdrive);
            _level.Root.gameObject.SetActive(further);
            _factor.Root.gameObject.SetActive(further);
            _full.gameObject.SetActive(!further);
            _keep.gameObject.SetActive(further);
            _progress.gameObject.SetActive(further && !Ready);
            if (further)
            {
                // Before the level is reached the panel tells about the trade at that level.
                int from = Ready ? _now : _needed;
                string before = NumberText.Decimal(_factorNow, 2, Ui.Vietnamese);
                string after = NumberText.Decimal(_factorThen, 2, Ui.Vietnamese);
                _level.Write(NumberText.Whole(from, Ui.Vietnamese), NumberText.Whole(0, Ui.Vietnamese), text.Format(TextIds.OverdriveLevel, from));
                _factor.Write(text.Format(TextIds.Multiplier, before), text.Format(TextIds.Multiplier, after),
                    text.Format(TextIds.OverdriveFactor, before, after));
                HudFactory.Fit(_keep, text.Get(TextIds.OverdriveKeep), UiTokens.Body, Row, KeepHeight);
                HudFactory.Put(_keep.rectTransform, new UiRect(Inner, Ready ? KeepTop : KeepTopWithBar, Row, KeepHeight));
                WriteProgress();
            }
            else
            {
                WriteFull();
            }

            _later.Translate(TextIds.OverdriveLater);
            _go.Set(Ready, Sure ? UiIcon.None : UiIcon.Bolt, text.Get(Sure ? TextIds.OverdriveSure : TextIds.OverdriveGo));
            PlaceBody(Ui.Layout.CentrePanel(Width, PanelHeight));
        }

        /// <inheritdoc/>
        protected override void Create()
        {
            // All shapes come before the texts on them, and no text lies between two shapes: the panel costs the hall few batches.
            HudFactory.Icon("TitleIcon", Body, new UiRect(Inner, 55f, TitleIcon, TitleIcon), UiIcon.Bolt, UiTokens.AmberDeep);
            _level = new Trade(Ui, Well("Level", new UiRect(Inner, WellTop, Half, WellHeight)), UiTokens.CoralDeep);
            _factor = new Trade(Ui, Well("Factor", new UiRect(Width - Inner - Half, WellTop, Half, WellHeight)), UiTokens.AmberDeep);
            _full = Well("Full", new UiRect(Inner, WellTop, Row, WellHeight));
            _fullTick = HudFactory.Icon("Tick", _full, new UiRect(0f, 0f, Arrow, Arrow), UiIcon.Tick, UiTokens.AmberDeep).rectTransform;
            _fullValue = HudFactory.Label(Ui, "Value", _full, default, UiTokens.Level, UiTokens.Ink);
            _fullLine = HudFactory.Label(Ui, "Line", _full, new UiRect(WellInner, LineTop, Row - 2f * WellInner, LineHeight), UiTokens.Body,
                UiTokens.Ink, TextAnchor.UpperCenter);
            _progress = HudFactory.Node("Progress", Body, new UiRect(Inner, BarTop, Row, BarHeight));
            _bar = HudFactory.Shape("Bar", _progress, default, DrawBar);
            _progressText = HudFactory.Label(Ui, "Text", _progress, default, UiTokens.Label, UiTokens.Ink);
            _title = HudFactory.Label(Ui, "Title", Body, new UiRect(Inner + TitleIcon + TitleGap, 48f, Row - TitleIcon - TitleGap, 90f), UiTokens.Title,
                UiTokens.Ink);
            _keep = HudFactory.Label(Ui, "Keep", Body, default, UiTokens.Body, UiTokens.Ink, TextAnchor.MiddleCenter);
            _later = Button("Later", new UiRect(Inner, ButtonTop, Half, ButtonHeight), ButtonLook.Secondary, UiIcon.None, () => _left?.Invoke());
            _go = Button("Go", new UiRect(Width - Inner - Half, ButtonTop, Half, ButtonHeight), ButtonLook.Primary, UiIcon.Bolt, Press);
        }

        // Both questions stand in the same place, so whoever taps twice by habit must not give both answers.
        private void Press()
        {
            if (Sure)
            {
                _taken?.Invoke();
                return;
            }

            Sure = true;
            Translate();
            _go.Button.Guard(UiTokens.GuardSeconds);
        }

        private void WriteProgress()
        {
            float text = HudFactory.Fit(_progressText, Ui.Text.Format(TextIds.OverdriveProgress, _now, _needed), UiTokens.Label, 0.5f * Row, BarHeight);
            HudFactory.Put(_progressText.rectTransform, new UiRect(Row - text, 0f, text, BarHeight));
            HudFactory.Put(_bar.rectTransform, new UiRect(0f, 0.5f * (BarHeight - BarThick), Row - text - BarGap, BarThick));
            _bar.Redraw();
        }

        // What Tavi has for good, a tick beside it, and that nothing is left to take.
        private void WriteFull()
        {
            _fullValue.text = Ui.Text.Format(TextIds.Multiplier, NumberText.Decimal(_factorNow, 2, Ui.Vietnamese));
            float value = _fullValue.preferredWidth;
            float left = 0.5f * (Row - value - ValueGap - Arrow);
            HudFactory.Put(_fullValue.rectTransform, new UiRect(left, ValueMiddle - 0.5f * ValueHeight, value, ValueHeight));
            HudFactory.Put(_fullTick, new UiRect(left + value + ValueGap, ValueMiddle - 0.5f * Arrow, Arrow, Arrow));
            HudFactory.Fit(_fullLine, Ui.Text.Get(TextIds.OverdriveAll), UiTokens.Body, Row - 2f * WellInner);
        }

        private void DrawBar(ShapeMesh mesh, float w, float h)
        {
            float share = _needed > 0 ? Mathf.Clamp01((float)_now / _needed) : 0f;
            float inner = h - 2f * UiTokens.Stroke;
            mesh.Box(0f, 0f, w, h, 0.5f * h, UiTokens.Ink);
            mesh.Box(UiTokens.Stroke, UiTokens.Stroke, w - 2f * UiTokens.Stroke, inner, 0.5f * inner, UiTokens.CreamInset);
            if (share > 0f)
            {
                // Never narrower than its round ends.
                mesh.Box(UiTokens.Stroke, UiTokens.Stroke, Mathf.Max(inner, share * (w - 2f * UiTokens.Stroke)), inner, 0.5f * inner, UiTokens.Amber);
            }
        }

        /// <summary>One half of the trade: a value, an arrow, the value after it, and a sentence about both.</summary>
        private sealed class Trade
        {
            private readonly RectTransform _arrow;
            private readonly Text _before;
            private readonly Text _after;
            private readonly Text _line;

            public Trade(UiContext ui, RectTransform well, uint after)
            {
                Root = well;
                _arrow = HudFactory.Icon("Arrow", well, new UiRect(0f, 0f, Arrow, Arrow), UiIcon.Play, UiTokens.AmberDeep).rectTransform;
                _before = HudFactory.Label(ui, "Before", well, default, UiTokens.Level, UiTokens.Ink);
                _after = HudFactory.Label(ui, "After", well, default, UiTokens.Level, after);
                _line = HudFactory.Paragraph(ui, "Line", well, new UiRect(WellInner, LineTop, Half - 2f * WellInner, LineHeight), UiTokens.Body,
                    UiTokens.Ink, TextAnchor.UpperCenter);
            }

            public RectTransform Root { get; }

            public void Write(string before, string after, string line)
            {
                _before.text = before;
                _after.text = after;
                float first = _before.preferredWidth, second = _after.preferredWidth;
                float x = 0.5f * (Half - first - second - Arrow - 2f * ValueGap);
                HudFactory.Put(_before.rectTransform, new UiRect(x, ValueMiddle - 0.5f * ValueHeight, first, ValueHeight));
                HudFactory.Put(_arrow, new UiRect(x + first + ValueGap, ValueMiddle - 0.5f * Arrow, Arrow, Arrow));
                HudFactory.Put(_after.rectTransform, new UiRect(x + first + Arrow + 2f * ValueGap, ValueMiddle - 0.5f * ValueHeight, second, ValueHeight));
                HudFactory.Wrap(_line, line, UiTokens.Body, Half - 2f * WellInner, LineHeight);
            }
        }
    }
}
