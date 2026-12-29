using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The panel after a bank and after a knock-out (UI_DESIGN.md 6.8). After a knock-out it names no price and no loss: it says
    /// what is kept, gives one tip and offers to try again.
    /// </summary>
    internal sealed class ResultPanel : UiPanel
    {
        private const float Width = 960f;
        private const float Inner = 54f;
        private const float InnerWidth = Width - 2f * Inner;
        private const float ButtonHeight = 144f;
        private const float CrewRowHeight = 96f;
        private const float BankedHeight = 780f;
        private const float GainTop = 168f;
        private const float PairTop = 378f;
        private const float CrewTop = 566f;
        private const float EndLines = 88f, EndRoom = 96f;
        private const float MedalLeft = 30f;
        private const float MedalDown = 25f;
        private const float FailHeight = 600f;
        private const float BodyLine = 54f;

        // Room for larger letters: a single line on its plate, the tip above the buttons, and one of the two lines about the crew.
        private const float LineRoom = 66f, TipRoom = 112f, CrewLineRoom = 48f;
        private const float CountFrom = 0.28f;

        /// <summary>Size of the Medal in the panel, and of the one that flies to it.</summary>
        internal const float MedalWidth = 170f, MedalHeight = 136f;

        private const int NamesShown = 3;
        private const int CrewCount = 8;

        private GameObject _bankedPart;
        private GameObject _failPart;
        private Text _bankedTitle;
        private Text _prize;
        private Text _total;
        private Text _end;
        private RectTransform _pair;
        private Text _pairLine;
        private ShapeGraphic _bar;
        private Text _failTitle;
        private RectTransform _failWell;
        private ShapeGraphic _failWellFill;
        private Text _keep;
        private Text _tip;
        private RectTransform _crewRow;
        private Text _ranWith;
        private Text _first;
        private HudFactory.PlateButton _toHall;
        private HudFactory.PlateButton _runAgain;
        private HudFactory.PlateButton _trainMore;
        private HudFactory.PlateButton _tryAgain;
        private ResultModel _model;
        private int _totalShown = -1;
        private float _barFraction;
        private bool _answered;

        /// <summary>Medals Tavi owns now.</summary>
        public int Medals { get; set; }

        /// <inheritdoc/>
        protected override bool FromSide => true;

        /// <summary>Sets what the panel shows. Call it before the panel opens.</summary>
        public void SetModel(in ResultModel model)
        {
            _model = model;
            _answered = false;
            Translate();
        }

        /// <inheritdoc/>
        public override void Translate()
        {
            bool banked = _model.Banked;
            _bankedPart.SetActive(banked);
            _failPart.SetActive(!banked);
            float crewTop = banked ? WriteBanked() : WriteFail();
            float extra = WriteCrew(crewTop) + (banked ? crewTop - CrewTop : 0f);
            float height = (banked ? BankedHeight : FailHeight) + extra;
            PlaceBody(Ui.Layout.SidePanel(Width, height));
            PlaceButton(_toHall, banked, false, height, TextIds.ToHall);
            PlaceButton(_runAgain, banked, true, height, TextIds.RunAgain);
            PlaceButton(_trainMore, !banked, false, height, TextIds.TrainMore);
            PlaceButton(_tryAgain, !banked, true, height, TextIds.TryAgain);
        }

        /// <inheritdoc/>
        protected override void Create()
        {
            var part = new UiRect(0f, 0f, Width, BankedHeight);
            RectTransform banked = HudFactory.Node("Banked", Body, part);
            _bankedPart = banked.gameObject;
            HudFactory.Shape("Tick", banked, new UiRect(Inner, 57f, 84f, 84f), (mesh, w, h) =>
            {
                mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w, UiTokens.Ink);
                mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w - UiTokens.Stroke, UiTokens.Aqua);
                IconSet.Draw(mesh, UiIcon.Tick, 0.5f * w, 0.5f * h, 44f, UiTokens.Ink);
            });
            _bankedTitle = HudFactory.Label(Ui, "Title", banked, new UiRect(Inner + 102f, 54f, 700f, 90f), UiTokens.Title, UiTokens.Ink);
            RectTransform gain = Well("Gain", new UiRect(Inner, GainTop, InnerWidth, 186f));
            gain.SetParent(banked, false);
            RectTransform medal = HudFactory.Icon("Medal", gain, new UiRect(MedalLeft, MedalDown, MedalWidth, MedalHeight), UiIcon.Medal, UiTokens.Ink)
                .rectTransform;
            medal.gameObject.AddComponent<KitPop>().Configure(0.6f, UiTokens.PopSeconds);
            _prize = HudFactory.Label(Ui, "Prize", gain, new UiRect(224f, 34f, 600f, 76f), UiTokens.Value, UiTokens.AmberDeep);
            _total = HudFactory.Label(Ui, "Total", gain, new UiRect(224f, 110f, 600f, 46f), UiTokens.Label, UiTokens.Ink);
            _end = HudFactory.Paragraph(Ui, "End", banked, new UiRect(Inner, PairTop - 16f, InnerWidth, EndRoom), UiTokens.Label, UiTokens.Ink);
            _pair = Well("NextPair", new UiRect(Inner, PairTop, InnerWidth, 168f));
            RectTransform pair = _pair;
            pair.SetParent(banked, false);
            HudFactory.Icon("Sneaker", pair, new UiRect(42f, 30f, 108f, 108f), UiIcon.Sneaker, UiTokens.Indigo);
            _pairLine = HudFactory.Label(Ui, "Line", pair, new UiRect(186f, 34f, 640f, 54f), UiTokens.Body, UiTokens.Ink);
            _bar = HudFactory.Shape("Bar", pair, new UiRect(186f, 100f, 636f, 30f), (mesh, w, h) =>
            {
                mesh.Box(0f, 0f, w, h, 0.5f * h, UiTokens.Ink);
                mesh.Box(5f, 5f, w - 10f, h - 10f, 0.5f * h - 5f, UiTokens.White);
                if (_barFraction > 0.02f)
                {
                    mesh.Box(5f, 5f, (w - 10f) * _barFraction, h - 10f, 0.5f * h - 5f, UiTokens.Amber);
                }
            });

            RectTransform fail = HudFactory.Node("KnockedOut", Body, part);
            _failPart = fail.gameObject;
            HudFactory.Icon("Chevron", fail, new UiRect(Inner, 61f, 76f, 76f), UiIcon.Chevron, UiTokens.CoralDeep);
            _failTitle = HudFactory.Label(Ui, "Title", fail, new UiRect(Inner + 94f, 54f, 700f, 90f), UiTokens.Title, UiTokens.CoralDeep);
            _failWell = Well("Kept", new UiRect(Inner, 164f, InnerWidth, 146f));
            _failWell.SetParent(fail, false);
            _failWellFill = _failWell.GetChild(0).GetComponent<ShapeGraphic>();
            HudFactory.Icon("Spark", _failWell, new UiRect(26f, 18f, 50f, 50f), UiIcon.Spark, UiTokens.Ink);
            _keep = HudFactory.Label(Ui, "Keep", _failWell, new UiRect(90f, 16f, 736f, BodyLine), UiTokens.Body, UiTokens.Ink);
            HudFactory.Icon("Bulb", _failWell, new UiRect(26f, 78f, 50f, 50f), UiIcon.Bulb, UiTokens.AquaDeep);
            _tip = HudFactory.Paragraph(Ui, "Tip", _failWell, new UiRect(90f, 76f, 736f, BodyLine), UiTokens.Body, UiTokens.Ink,
                TextAnchor.UpperLeft);

            _crewRow = Well("Crew", new UiRect(Inner, CrewTop, InnerWidth, CrewRowHeight));
            _ranWith = HudFactory.Label(Ui, "RanWith", _crewRow, default, UiTokens.Label, UiTokens.Ink);
            _first = HudFactory.Label(Ui, "First", _crewRow, default, UiTokens.Label, UiTokens.Ink);

            _toHall = Button("ToHall", new UiRect(0f, 0f, 384f, ButtonHeight), ButtonLook.Secondary, UiIcon.None, () => Answer(UiCommand.ToHall));
            _runAgain = Button("RunAgain", new UiRect(0f, 0f, 456f, ButtonHeight), ButtonLook.Primary, UiIcon.Play, () => Answer(UiCommand.RunAgain));
            _trainMore = Button("TrainMore", new UiRect(0f, 0f, 384f, ButtonHeight), ButtonLook.Secondary, UiIcon.None, () => Answer(UiCommand.TrainMore));
            _tryAgain = Button("TryAgain", new UiRect(0f, 0f, 456f, ButtonHeight), ButtonLook.Primary, UiIcon.Replay, () => Answer(UiCommand.TryAgain));
        }

        /// <summary>The command of the left button, which is also what Back does.</summary>
        public void AnswerBack()
        {
            Answer(_model.Banked ? UiCommand.ToHall : UiCommand.TrainMore);
        }

        /// <inheritdoc/>
        protected override void Tick(float age, float dt)
        {
            if (_model.Banked)
            {
                WriteTotal(Ui.LessMotion ? 1f : (age - CountFrom) / UiTokens.CountSeconds);
            }
        }

        private void Answer(UiCommand command)
        {
            // One answer for each panel: the game needs up to 120 ms to close it.
            if (_answered || !IsOpen || IsLeaving)
            {
                return;
            }

            _answered = true;
            Ui.Raise(command);
        }

        private float WriteBanked()
        {
            HudFactory.Fit(_bankedTitle, Ui.Text.Get(TextIds.Banked), UiTokens.Title, 700f);
            string prize = _model.Prize == 1 ? Ui.Text.Get(TextIds.MedalOne) : Ui.Text.Format(TextIds.Medals, Ui.Amount(_model.Prize));
            HudFactory.Fit(_prize, prize, UiTokens.Value, 600f);
            _totalShown = int.MinValue;
            WriteTotal(IsOpen || Ui.LessMotion ? 1f : 0f);
            int missing = _model.NextPairMissing;
            string line = missing > 0 ? Ui.Text.Format(TextIds.NextPair, Ui.Amount(missing))
                : Ui.Text.Get(missing == 0 ? TextIds.NextPairReady : TextIds.GearAll);
            HudFactory.Fit(_pairLine, line, UiTokens.Body, 636f, LineRoom);
            _bar.gameObject.SetActive(missing >= 0);
            HudFactory.Put(_pairLine.rectTransform, new UiRect(186f, missing >= 0 ? 34f : 57f, 640f, 54f));

            // At the closed fence two lines say why the prize of this zone is not paid; what is below moves down for them.
            _end.gameObject.SetActive(_model.AtFence);
            float down = _model.AtFence ? EndLines : 0f;
            HudFactory.Wrap(_end, Ui.Text.Get(TextIds.WayEnds), UiTokens.Label, InnerWidth, EndRoom);
            HudFactory.Put(_pair, new UiRect(Inner, PairTop + down, InnerWidth, 168f));
            return CrewTop + down;
        }

        /// <summary>Gives the place of the Medal in the panel of a bank, before the panel is there.</summary>
        /// <param name="layout">The places for the present screen.</param>
        /// <param name="crew">The panel will name co-players.</param>
        /// <returns>The place on the canvas.</returns>
        internal static UiRect MedalPlace(HudLayout layout, bool crew)
        {
            UiRect panel = layout.SidePanel(Width, BankedHeight + (crew ? CrewRowHeight : 0f));
            return new UiRect(panel.X + Inner + MedalLeft, panel.Y + GainTop + MedalDown, MedalWidth, MedalHeight);
        }

        private void WriteTotal(float t)
        {
            float eased = 1f - (1f - Mathf.Clamp01(t)) * (1f - Mathf.Clamp01(t));
            int value = Medals - Mathf.RoundToInt(_model.Prize * (1f - eased));
            if (value != _totalShown)
            {
                _totalShown = value;
                HudFactory.Fit(_total, Ui.Text.Format(TextIds.MedalTotal, Ui.Amount(Mathf.Max(0, value))), UiTokens.Label, 600f, LineRoom);

                // The bar to the next pair grows with the number: the prize arrives a picture after the panel.
                int missing = _model.NextPairMissing;
                _barFraction = missing <= 0 ? 1f : Mathf.Clamp01(value / (float)(Medals + missing));
                _bar.Redraw();
            }
        }

        private float WriteFail()
        {
            int cause = Mathf.Clamp((int)_model.Cause, 0, TextIds.FailTitle.Length - 1);
            HudFactory.Fit(_failTitle, Ui.Text.Get(TextIds.FailTitle[cause]), UiTokens.Title, 700f);
            HudFactory.Fit(_keep, Ui.Text.Get(TextIds.KeepSparks), UiTokens.Body, 736f, LineRoom);
            string advice = _model.Cause == HitCause.Fall ? TextIds.FallTip[Mathf.Clamp(_model.Zone, 1, TextIds.FallTip.Length) - 1] : TextIds.FailTip[cause];
            float tip = Mathf.Max(BodyLine, HudFactory.Wrap(_tip, Ui.Text.Get(advice), UiTokens.Body, 736f, TipRoom));
            HudFactory.Put(_tip.rectTransform, new UiRect(90f, 79f, 736f, tip));
            float well = 92f + tip;
            HudFactory.Put(_failWell, new UiRect(Inner, 164f, InnerWidth, well));
            HudFactory.Put(_failWellFill.rectTransform, new UiRect(0f, 0f, InnerWidth, well));
            return 164f + well + 20f;
        }

        /// <summary>Writes the lines about the crew.</summary>
        /// <returns>The height they add to the panel.</returns>
        private float WriteCrew(float top)
        {
            string names = Ui.Crew > 0 ? Names(_model.RanWith) : string.Empty;
            bool ran = names.Length > 0;
            bool first = Ui.Crew > 0 && _model.First >= -1 && _model.First < CrewCount && ran;
            _crewRow.gameObject.SetActive(ran);
            if (ran)
            {
                HudFactory.Put(_crewRow, new UiRect(Inner, top, InnerWidth, CrewRowHeight));
                HudFactory.Fit(_ranWith, Ui.Text.Format(TextIds.RanWith, names), UiTokens.Label, InnerWidth - 60f, first ? CrewLineRoom : LineRoom);
                HudFactory.Put(_ranWith.rectTransform, new UiRect(30f, first ? 6f : 27f, InnerWidth - 60f, 42f));
            }

            _first.gameObject.SetActive(first);
            if (first)
            {
                string line = _model.First == -1 ? Ui.Text.Get(TextIds.FirstYou)
                    : Ui.Text.Format(TextIds.FirstCrew, Ui.Text.Get(TextIds.CrewName[_model.First]));
                HudFactory.Fit(_first, line, UiTokens.Label, InnerWidth - 60f, CrewLineRoom);
                HudFactory.Put(_first.rectTransform, new UiRect(30f, 48f, InnerWidth - 60f, 42f));
            }

            return ran ? CrewRowHeight : 0f;
        }

        /// <summary>The nearest three, written in the order of the roster.</summary>
        private string Names(int[] ranWith)
        {
            if (ranWith == null)
            {
                return string.Empty;
            }

            int chosen = 0;
            int count = 0;
            foreach (int id in ranWith)
            {
                if (count < NamesShown && id >= 0 && id < CrewCount && (chosen & (1 << id)) == 0)
                {
                    chosen |= 1 << id;
                    count++;
                }
            }

            string names = string.Empty;
            for (int id = 0; id < CrewCount; id++)
            {
                if ((chosen & (1 << id)) != 0)
                {
                    names += (names.Length > 0 ? ", " : string.Empty) + Ui.Text.Get(TextIds.CrewName[id]);
                }
            }

            return names;
        }

        private void PlaceButton(HudFactory.PlateButton button, bool shown, bool right, float height, string id)
        {
            button.Root.gameObject.SetActive(shown);
            float width = right ? 456f : 384f;
            HudFactory.Put(button.Root, new UiRect(right ? Width - Inner - 456f : Inner, height - Inner - ButtonHeight, width, ButtonHeight));
            button.Translate(id);
        }
    }
}
