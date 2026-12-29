using System;
using System.Collections.Generic;
using GameFactory.Core.UI;
using GameFactory.Core.Unity.UI;
using GameFactory.GameKit.Domain;
using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The whole interface of the game. It shows what the game tells it once a frame and reports the buttons; it decides nothing
    /// about the game. The pause panel follows the phase, so it also opens when the game pauses by itself.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameUi : MonoBehaviour, IGameUi
    {
        /// <summary>Name of the created object.</summary>
        public const string RootName = "SpeedRunnerUi";

        private const string PauseId = "pause";
        private const string SettingsId = "settings";
        private const string ResultId = "result";
        private const string OverdriveId = "overdrive";
        private const string FinishId = "finish";

        // Whatever can stand in the way of a coach mark: toast, three chips, the note, the menu buttons, the panel of a stand. Safety bar and
        // battery are never there together.
        private const int MostTaken = 7;
        private const float HipHeight = 0.8f;
        private const float CountHeight = 3.4f;
        private const float KnockHold = 0.08f;
        private const float EdgeSeconds = 0.4f;

        // It is an edge around the picture and no veil over it: Tavi's tumble, the danger and the HUD stay readable.
        private const float EdgeStrength = 0.55f;

        // Counted from the tap on Try again: the HUD comes back while Tavi hops out of the drift, UI_DESIGN.md section 7.
        private const float ArrivalWait = 0.45f;
        private const float ArrivalFade = 0.3f;
        private const float DangerHeight = 3.4f;
        private const float DangerHalfWidth = 1.4f;
        private const float DangerEye = 1.5f;
        private const float OutsideMargin = 40f;
        private const float ColumnHeight = 4.2f;
        private const float ColumnHalfWidth = 1f;
        private const float DimFrom = 0.3f;
        private const float DimTo = 0.62f;
        private const float LeaveSeconds = 2f;
        private const float BeaconSeconds = 1.2f;

        private readonly Projector _world = new Projector();
        private readonly ProgressData _unsaved = new ProgressData();
        private UiContext _ui;
        private CanvasGroup _hud;
        private RectTransform _screenLayer;
        private RectTransform _popupLayer;
        private Speedo _speedo;
        private GoalPlate _goal;
        private SplitPlate _split;
        private MedalCounter _medals;
        private Controls _controls;
        private RingNote _note;
        private Toast _toast;
        private MedalFlight _flight;
        private SparkLine _sparkLine;
        private StepFeedback _steps;
        private DangerArrow _arrow;
        private ChaseMarker _chase;
        private WorldLabels _labels;
        private CrewLabels _crewLabels;
        private GearPanel _gear;
        private HallMenu _hallMenu;
        private HomeScreen _home;
        private MenuScreen _map;
        private MenuScreen _sneakers;
        private MenuScreen _trails;
        private readonly MenuNews _news = new MenuNews();
        private Countdown _countdown;
        private Image _edge;
        private ShapeGraphic _dim;
        private Fader _dimFader;
        private PausePanel _pause;
        private SettingsPanel _settings;
        private ResultPanel _result;
        private OverdrivePanel _overdrive;
        private FinishPanel _finish;
        private OverdriveStamp _stamp;
        private readonly OverdriveChange _change = new OverdriveChange();
        private CoachMarks _coach;
        private SafetyChip _safety;
        private BatteryChip _battery;
        private readonly BeaconNews _beacons = new BeaconNews();
        private CaptionChip _captions;
        private readonly UiRect[] _taken = new UiRect[MostTaken];
        private int _takenCount;
        private float _newFactor;
        private int _tierTold;

        // OVERDRIVE was pressed on the finish: its panel opens as soon as the hall is there.
        private bool _overdriveWished;
        private IUIService _service;
        private IProgressService _progress;
        private IPlayTest _playTest;
        private TouchControls _touch;
        private Func<bool> _jumpHeld;
        private HudModel _model;
        private IReadOnlyList<CrewView> _crew;
        private UiRect _danger;
        private int _saveNotice;
        private RunPhase _phase = RunPhase.Loading;
        private double _lastSparks = -1.0;
        private int _lastLevel = -1;
        private float _phaseAge;
        private int _screenWidth;
        private int _screenHeight;
        private Rect _safeArea;
        private bool _resuming;
        private bool _dimOnSide;
        private bool _ringLocked;
        private MenuId _menu;
        private float _leaving;

        // Seconds in which the HUD answers no finger yet, and the button that has just been pressed: a second tap on it falls through to nothing.
        private float _guard;
        private UiRect _guardBox;

        /// <inheritdoc/>
        public event Action<UiCommand, int> Command;

        /// <inheritdoc/>
        public event Action Tapped;

        /// <inheritdoc/>
        public bool CoversWorld { get; private set; }

        /// <summary>The layer of the HUD, for the navigation root.</summary>
        internal RectTransform ScreenLayer => _screenLayer;

        /// <summary>The layer of the panels, for the navigation root.</summary>
        internal RectTransform PopupLayer => _popupLayer;

        /// <summary>The places for the present screen.</summary>
        internal HudLayout Layout => _ui.Layout;

        /// <summary>The labels of the crew in the last frame.</summary>
        internal CrewLabelPlacer CrewPlaces => _crewLabels.Places;

        /// <summary>The labels of the world in the last frame.</summary>
        internal WorldLabelPlacer LabelPlaces => _labels.Places;

        /// <summary>The menu screen that is open.</summary>
        internal MenuId Menu => _menu;

        /// <summary>Ends the program after the second Back on the title screen. Tests put their own answer here.</summary>
        internal Action Leave { get; set; } = Application.Quit;

        /// <summary>
        /// How much of the district that an Overdrive lights up is lit: 0 to 1 between 0.8 and 1.6 s of its change, and 1 at any other time. The
        /// game hands it to the city.
        /// </summary>
        public float OverdriveShare => _change.LightShare;

        /// <summary>The coach mark of the last frame.</summary>
        internal CoachMarks Coach => _coach;

        private bool PanelOpen => _pause.IsOpen || _settings.IsOpen || _result.IsOpen || _overdrive.IsOpen || _finish.IsOpen;

        // Tavi has control, and nothing lies over the game.
        private bool Playing => (_phase == RunPhase.Hall || _phase == RunPhase.Zone || _phase == RunPhase.Plaza || _phase == RunPhase.PowderReturn) &&
            !PanelOpen && _menu == MenuId.None && !_change.Running;

        private ProgressData Saved => _progress?.Current;

        /// <summary>The settings of the save, or those of this session as long as there is none.</summary>
        private ProgressData Settings => Saved ?? _unsaved;

        /// <summary>Builds the interface below an object.</summary>
        /// <param name="parent">Parent of the canvas, or null.</param>
        /// <param name="text">The texts.</param>
        /// <param name="font">Font of all texts; null takes the built-in font.</param>
        /// <param name="offer">What the sneaker stands and the shops show; null takes the numbers of the design.</param>
        /// <param name="pictures">The pictures of the menu screens; null leaves plain fields.</param>
        /// <returns>The interface, hidden until the first call of Show.</returns>
        public static GameUi Create(Transform parent, ITextTable text, Font font = null, GearOffer offer = null, UiPictures pictures = null)
        {
            if (text == null)
            {
                throw new ArgumentNullException(nameof(text));
            }

            var root = new GameObject(RootName, typeof(RectTransform));
            int layer = LayerMask.NameToLayer("UI");
            root.layer = layer < 0 ? 0 : layer;
            root.transform.SetParent(parent, false);
            Canvas canvas = root.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 10;
            canvas.additionalShaderChannels = AdditionalCanvasShaderChannels.None;
            CanvasScaler scaler = root.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, HudLayout.Height);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 1f;
            root.AddComponent<GraphicRaycaster>();
            GameUi ui = root.AddComponent<GameUi>();
            ui.Build(text, font != null ? font : KitSprites.Font, offer ?? new GearOffer(), pictures ?? new UiPictures());
            return ui;
        }

        /// <inheritdoc/>
        public void Bind(IScreenMap screen)
        {
            _world.Screen = screen;
        }

        /// <inheritdoc/>
        public bool OwnsTouch(float x, float y)
        {
            if (PanelOpen || _change.Running || _menu != MenuId.None || _phase == RunPhase.Home)
            {
                return true;
            }

            bool guarded = _guard > 0f;
            if ((!_hud.blocksRaycasts && !guarded) || Screen.height <= 0)
            {
                return false;
            }

            float scale = HudLayout.Height / Screen.height;
            float left = x * scale;
            float top = HudLayout.Height - y * scale;
            HudLayout layout = _ui.Layout;
            if (guarded && _guardBox.Contains(left, top))
            {
                return true;
            }

            return layout.PauseTouch.Contains(left, top) || layout.Ring.Contains(left, top) || _hallMenu.Holds(left, top) ||
                (_gear.Visible && _gear.ButtonBox.Contains(left, top));
        }

        /// <inheritdoc/>
        public void Show(in HudModel model)
        {
            float dt = UiClock.Dt;
            RefreshLayout();
            bool first = _lastLevel < 0;
            _model = model;
            _guard -= dt;
            if (model.Phase != _phase)
            {
                EnterPhase(model.Phase);
            }

            _phaseAge += dt;
            _leaving -= dt;
            FollowOverdrive(dt);
            FollowPause();
            ShowMenus(dt);
            ShowHud(dt);
            ShowTopPlate(dt);
            if (_change.Running)
            {
                _speedo.Show(_change.Level, _change.KmH(model.KmH), _change.Fraction, 1.0, dt);
            }
            else
            {
                _speedo.Show(model.Level, model.KmH, model.Sparks, model.SparksNeeded, dt);
            }

            _medals.Show(model.Medals, dt);
            _result.Medals = model.Medals;
            ShowControls(dt);
            ShowSteps(first, dt);
            ShowWorld(dt);
            _flight.Tick(_world.At(model.BankAt, MedalFlight.StartHeight), dt);
            ShowDim(dt);

            // First the time that has passed, then a new line: a long picture before it opens takes nothing from its 2.4 s.
            _toast.Tick(dt);
            if (_beacons.Tick(model.Beacon, model.Phase == RunPhase.Loading))
            {
                _toast.Open(TextIds.BeaconLit, UiIcon.Bulb, model.Beacon, model.Beacons, BeaconSeconds);
            }

            if (model.SaveNotice != _saveNotice)
            {
                _saveNotice = model.SaveNotice;
                if (_saveNotice > 0)
                {
                    _toast.Open(TextIds.SaveNotice[_saveNotice - 1]);
                }
            }

            FollowWish();
            TellOverdrive();
        }

        /// <inheritdoc/>
        public void ShowCrew(IReadOnlyList<CrewView> crew)
        {
            _crewLabels.Begin(_model.Area == AreaId.Hall);
            CrewLabelPlacer places = _crewLabels.Places;
            HudLayout layout = _ui.Layout;
            Block(places, CrewLabels.BodyBox(_world.At(_model.Tavi)));
            Block(places, _danger);
            if (_arrow.Visible)
            {
                places.Block(_arrow.Box);
            }

            if (_chase.Visible)
            {
                places.Block(_chase.Box);
            }

            if (_note.Visible)
            {
                places.Block(_note.Box);
            }

            if (_coach.Visible)
            {
                places.Block(_coach.Box);
            }

            if (_toast.Visible)
            {
                places.Block(_toast.Box);
            }

            if (_gear.Visible)
            {
                places.Block(_gear.Box);
            }

            if (_hallMenu.Visible)
            {
                places.Block(layout.Menu.Grid);
            }

            if (_sparkLine.CountVisible)
            {
                places.Block(layout.SparkCount);
            }

            BlockWorldLabels(places);
            bool knockedOut = _phase == RunPhase.KnockOut;
            bool allowed = knockedOut || (_hud.alpha > 0f && _phase != RunPhase.Result);
            _crew = _ui.Crew > 0 ? crew : null;
            _crewLabels.Show(_crew, _model, _world, allowed, knockedOut, UiClock.Dt);
        }

        /// <inheritdoc/>
        public void ShowResult(in ResultModel model)
        {
            _countdown.Stop();
            if (model.Finished)
            {
                ShowFinish(model);
                return;
            }

            _result.Medals = _model.Medals;
            _result.SetModel(model);
            SetDim(true);
            Open(ResultId, _result);
        }

        /// <inheritdoc/>
        public void HideResult()
        {
            Close(_result);
            Close(_finish);
        }

        /// <summary>
        /// What the Back button of the device or Escape does: it pauses, goes on, closes the settings or a menu screen, takes the left
        /// button of a result, skips the credits, or leaves the program from the title screen when it is pressed twice. UiModule calls it.
        /// </summary>
        public void Back()
        {
            if (_settings.IsOpen)
            {
                if (!_settings.KeepProgress())
                {
                    CloseSettings();
                }
            }
            else if (_result.IsOpen)
            {
                _result.AnswerBack();
            }
            else if (_finish.IsOpen)
            {
                _finish.AnswerBack();
            }
            else if (_menu != MenuId.None)
            {
                CloseMenu();
            }
            else if (_change.Running)
            {
                _change.Skip();
            }
            else if (_overdrive.IsOpen)
            {
                LeaveOverdrive();
            }
            else if (_pause.IsOpen)
            {
                Resume();
            }
            else if (_phase == RunPhase.Home)
            {
                AskToLeave();
            }
            else if (_hud.blocksRaycasts)
            {
                PressPause();
            }
        }

        /// <summary>Connects the save and the input of the game. Without them the interface shows its defaults, and without a play test no row for it.</summary>
        internal void Connect(IUIService service, IProgressService progress, TouchControls touch, Func<bool> jumpHeld, IPlayTest playTest = null)
        {
            if (playTest != null)
            {
                _playTest = playTest;
                _settings.OfferPlayTest(playTest);
            }

            _service = service;
            _touch = touch;
            _jumpHeld = jumpHeld;
            if (_progress != null)
            {
                _progress.Changed -= ReadProgress;
            }

            _progress = progress;
            if (_progress != null)
            {
                _progress.Changed += ReadProgress;
                ReadProgress();
            }
        }

        /// <summary>Registers the panels with the navigation root.</summary>
        internal void RegisterPopups(UIRoot root)
        {
            // Back is routed by this class, because a panel first has to report its answer to the game.
            root.RegisterPopup(PauseId, _pause, true, false);
            root.RegisterPopup(SettingsId, _settings, true, false);
            root.RegisterPopup(ResultId, _result, true, false);
            root.RegisterPopup(OverdriveId, _overdrive, true, false);
            root.RegisterPopup(FinishId, _finish, true, false);
        }

        /// <summary>Opens the settings over the pause panel or over the title screen, as the buttons there do.</summary>
        internal void OpenSettings()
        {
            // While they fade out they cannot open again, and a pause panel that is covered now would stay covered.
            if (_settings.IsOpen)
            {
                return;
            }

            if (_pause.IsOpen)
            {
                _pause.Cover(true);
            }
            else
            {
                SetDim(false);
            }

            _settings.Begin(_phase == RunPhase.Home);
            Open(SettingsId, _settings);
        }

        /// <summary>Opens a menu screen, as the buttons of the title screen and of the hall do. The hall rests behind it.</summary>
        /// <param name="menu">Which one.</param>
        internal void OpenMenu(MenuId menu)
        {
            if (_menu != MenuId.None || PanelOpen || (_phase != RunPhase.Hall && _phase != RunPhase.Home))
            {
                return;
            }

            _menu = menu;
            _leaving = 0f;
            _news.Look(menu, Saved);
            ScreenOf(menu).Open(_model, Saved);
            if (_phase == RunPhase.Hall)
            {
                _ui.Raise(UiCommand.Pause);
            }
        }

        /// <summary>Opens the Overdrive panel, as its button in the hall and the dynamo do. The hall rests behind it.</summary>
        internal void OpenOverdrive()
        {
            if (_menu != MenuId.None || PanelOpen || _phase != RunPhase.Hall)
            {
                return;
            }

            _news.LookAtOverdrive(_model, Saved);
            _overdrive.SetModel(_model);
            SetDim(false);
            Open(OverdriveId, _overdrive);
            _ui.Raise(UiCommand.Pause);
        }

        /// <summary>Opens the finish. It brings no veil, for the lit city behind it is the picture, and no Medal flies to it.</summary>
        private void ShowFinish(in ResultModel model)
        {
            // The level of the result is the newest one: the last steps of the run may have brought it.
            HudModel now = _model;
            now.Level = Mathf.Max(now.Level, model.Level);
            _flight.Stop();
            _overdriveWished = false;
            _finish.SetModel(model, MenuNews.OverdriveReady(now));
            Open(FinishId, _finish);
        }

        /// <summary>
        /// Opens the Overdrive panel that was asked for on the finish, once Tavi stands in the hall. If the game goes elsewhere, the wish is over.
        /// </summary>
        private void FollowWish()
        {
            if (!_overdriveWished || _phase == RunPhase.Result || _phase == RunPhase.Loading || _phase == RunPhase.Arrival)
            {
                return;
            }

            if (_phase == RunPhase.Hall && PanelOpen)
            {
                return;
            }

            _overdriveWished = false;
            OpenOverdrive();
        }

        /// <summary>NOT YET and Back: nothing has changed, and the hall goes on.</summary>
        private void LeaveOverdrive()
        {
            if (!_overdrive.IsOpen || _overdrive.IsLeaving)
            {
                return;
            }

            Close(_overdrive);
            Guard(_overdrive.LaterBox);
            GoOnInTheHall();
        }

        /// <summary>
        /// The second confirmation: the game makes the trade at once, in one write, and the interface shows it in the next 2.4 s while the hall
        /// still rests. The panel and its veil go first, for the Speedo and the city behind them are what changes.
        /// </summary>
        private void TakeOverdrive()
        {
            if (!_overdrive.IsOpen || _overdrive.IsLeaving)
            {
                return;
            }

            HudModel before = _model;
            ProgressData saved = Saved;
            int tier = saved != null ? saved.overdrive : -1;
            _ui.Raise(UiCommand.TakeOverdrive);
            Close(_overdrive);
            saved = Saved;
            if (saved != null && saved.overdrive <= tier)
            {
                // The game has refused it, so there is nothing to show.
                GoOnInTheHall();
                return;
            }

            _newFactor = before.OverdriveThen;
            float fraction = before.SparksNeeded > 0.0 ? (float)(before.Sparks / before.SparksNeeded) : 1f;
            _change.Begin(before.Level, before.KmH, fraction, before.Multiplier, _ui.LessMotion);
        }

        /// <summary>Lets the change of an Overdrive go on; at its end the hall does so too.</summary>
        private void FollowOverdrive(float dt)
        {
            if (_change.Tick(dt))
            {
                GoOnInTheHall();
            }

            _stamp.Show(_change, _newFactor);
        }

        // The game rests from the step after the tap on: whoever closes a panel before it never sees a pause that has to end.
        private void GoOnInTheHall()
        {
            _resuming = _phase == RunPhase.Paused;
            _ui.Raise(UiCommand.Resume);
        }

        /// <summary>
        /// Says once for each tier that Overdrive can be taken. It waits until Tavi is in the hall and nothing else is open (UI_DESIGN.md
        /// section 7).
        /// </summary>
        private void TellOverdrive()
        {
            ProgressData saved = Saved;
            if (saved == null || !saved.firstBank || !Playing || _phase != RunPhase.Hall || _toast.Visible || !MenuNews.OverdriveReady(_model))
            {
                return;
            }

            int tier = saved.overdrive + 1;
            if (tier > saved.overdriveNotice && tier > _tierTold)
            {
                _tierTold = tier;
                _toast.Open(TextIds.OverdriveReady, UiIcon.Bolt);
                _ui.Raise(UiCommand.NoticeSeen, tier);
            }
        }

        /// <summary>Reads the settings of the save. It runs after every change of the save, also after a step, so it is cheap.</summary>
        private void ReadProgress()
        {
            ProgressData data = Settings;
            bool changed = _ui.LessMotion != data.lessMotion || _ui.CalmCamera != data.calmCamera || _ui.Crew != data.crew;
            _ui.LessMotion = data.lessMotion;
            _ui.CalmCamera = data.calmCamera;
            _ui.NameTags = data.nameTags;
            _ui.Crew = data.crew;
            _ui.Text.Language = data.language;
            if (!FollowSizes(data) && changed && _settings.IsOpen)
            {
                _settings.Translate();
            }
        }

        /// <summary>Follows the settings Text size, Button size and Jump side: everything is placed and written again when one has changed.</summary>
        /// <returns>True when one has changed.</returns>
        private bool FollowSizes(ProgressData data)
        {
            int step = Mathf.Clamp(data.textSize, 0, TextSteps.Count - 1);
            bool letters = step != _ui.TextStep;
            if (!letters && IsLarge(data) == _ui.Layout.Large && IsJumpLeft(data) == _ui.Layout.JumpLeft)
            {
                return false;
            }

            _ui.Layout = ReadLayout();
            if (letters)
            {
                _ui.TextStep = step;
                foreach (UiText text in GetComponentsInChildren<UiText>(true))
                {
                    text.Rescale();
                }

                Translate();
            }

            Place();
            return true;
        }

        private static bool IsLarge(ProgressData data)
        {
            return data.buttonSize > 0;
        }

        private static bool IsJumpLeft(ProgressData data)
        {
            return data.jumpSide > 0;
        }

        private void Build(ITextTable text, Font font, GearOffer offer, UiPictures pictures)
        {
            _ui = new UiContext(text, font, ReadLayout());
            _unsaved.language = text.Language;
            _ui.Command += Send;
            _ui.Tapped += () => Tapped?.Invoke();
            _screenLayer = HudFactory.Layer("Screen", transform);
            _popupLayer = HudFactory.Layer("Popups", transform);

            // The labels of the world move every frame: their own canvas keeps the HUD from being batched again with them.
            RectTransform world = HudFactory.Layer("World", _screenLayer);
            world.gameObject.AddComponent<Canvas>();
            _labels = new WorldLabels(_ui, world);
            _crewLabels = new CrewLabels(_ui, world);
            _arrow = new DangerArrow(_ui, world);
            _chase = new ChaseMarker(_ui, world);
            _edge = CreateEdge(_screenLayer);
            RectTransform hud = HudFactory.Sheet("Hud", _screenLayer, out _hud);
            _hud.alpha = 0f;
            _hud.blocksRaycasts = false;
            _controls = new Controls(_ui, hud, PressPause, PressRing);
            _speedo = new Speedo(_ui, hud, () => _sparkLine.Open());
            _sparkLine = new SparkLine(_ui, hud);
            _goal = new GoalPlate(_ui, hud);
            _split = new SplitPlate(_ui, hud);
            _medals = new MedalCounter(_ui, hud, layout => layout.Medals);
            _hallMenu = new HallMenu(_ui, hud, offer, OpenMenu, OpenOverdrive);
            _gear = new GearPanel(_ui, hud, offer);
            _note = new RingNote(_ui, hud);
            _safety = new SafetyChip(_ui, hud);
            _battery = new BatteryChip(_ui, hud);
            _captions = new CaptionChip(_ui, hud);
            _coach = new CoachMarks(_ui, hud);
            _home = new HomeScreen(_ui, _screenLayer, pictures, offer, OpenMenu, OpenSettings);
            _map = new MapScreen(_ui, _screenLayer, pictures, CloseMenu);
            _sneakers = new ShopScreen(_ui, _screenLayer, pictures, offer, false, CloseMenu);
            _trails = new ShopScreen(_ui, _screenLayer, pictures, offer, true, CloseMenu);
            RectTransform over = HudFactory.Layer("Feedback", _screenLayer);
            over.gameObject.AddComponent<Canvas>();
            _steps = new StepFeedback(_ui, over);
            _countdown = new Countdown(_ui, over);
            _toast = new Toast(_ui, over);
            _flight = new MedalFlight(over);
            _dim = HudFactory.Shape("Dim", _screenLayer, default, DrawDim);
            _dimFader = new Fader(Stretch(_dim.rectTransform));

            _pause = CreatePanel<PausePanel>("Pause");
            _pause.Configure(Resume, OpenSettings, () => LeavePause(UiCommand.GiveUp), () => LeavePause(UiCommand.ToHome));
            _pause.Build(_ui);
            _settings = CreatePanel<SettingsPanel>("Settings");
            _settings.Configure(() => Settings, Apply, CloseSettings, EraseProgress);
            _settings.CanVibrate = SystemInfo.supportsVibration;
            _settings.Build(_ui);
            _result = CreatePanel<ResultPanel>("Result");
            _result.Build(_ui);
            _overdrive = CreatePanel<OverdrivePanel>("Overdrive");
            _overdrive.Configure(LeaveOverdrive, TakeOverdrive);
            _overdrive.Build(_ui);
            _finish = CreatePanel<FinishPanel>("Finish");
            _finish.Configure(() => _overdriveWished = true);
            _finish.Build(_ui);
            _stamp = new OverdriveStamp(_ui, _popupLayer, _change.Skip);
            text.Changed += Translate;
            Translate();
        }

        private T CreatePanel<T>(string name) where T : UiPanel
        {
            RectTransform layer = HudFactory.Layer(name, _popupLayer);
            layer.gameObject.AddComponent<CanvasGroup>();
            layer.gameObject.SetActive(false);
            return layer.gameObject.AddComponent<T>();
        }

        private static Image CreateEdge(Transform parent)
        {
            RectTransform item = HudFactory.Layer("CoralEdge", parent);
            Image edge = item.gameObject.AddComponent<Image>();
            edge.sprite = KitSprites.Vignette;
            edge.color = HudFactory.ColourOf(UiTokens.Coral);
            edge.raycastTarget = false;
            item.gameObject.SetActive(false);
            return edge;
        }

        private static RectTransform Stretch(RectTransform item)
        {
            item.anchorMin = Vector2.zero;
            item.anchorMax = Vector2.one;
            item.offsetMin = Vector2.zero;
            item.offsetMax = Vector2.zero;
            return item;
        }

        private void Translate()
        {
            _speedo.Translate();
            _goal.Translate();
            _split.Translate();
            _medals.Translate();
            _controls.Translate();
            _note.Translate();
            _toast.Place();
            _sparkLine.Translate();
            _labels.Translate();
            _crewLabels.Translate();
            _gear.Translate();
            _hallMenu.Translate();
            _home.Translate();
            _map.Translate();
            _sneakers.Translate();
            _trails.Translate();
            _pause.Translate();
            _settings.Translate();
            _result.Translate();
            _overdrive.Translate();
            _finish.Translate();
            _safety.Translate();
            _chase.Translate();
            _coach.Translate();
        }

        private void Place()
        {
            _speedo.Place();
            _goal.Place();
            _split.Place();
            _medals.Place();
            _controls.Place();
            _note.Place();
            _toast.Place();
            _sparkLine.Place();
            _gear.Place();
            _hallMenu.Place();
            _home.Place();
            _map.Place();
            _sneakers.Place();
            _trails.Place();
            _sneakers.Translate();
            _trails.Translate();
            _pause.Translate();
            _settings.Translate();
            _result.Translate();
            _overdrive.Translate();
            _finish.Translate();
            _safety.Place();
            _battery.Place();
            _captions.Place();
            _chase.Place();
            _coach.Translate();
        }

        private HudLayout ReadLayout()
        {
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            _safeArea = Screen.safeArea;
            return HudLayout.FromScreen(_screenWidth, _screenHeight, _safeArea.xMin, _safeArea.yMin, _safeArea.xMax, _safeArea.yMax, IsLarge(Settings),
                IsJumpLeft(Settings));
        }

        private void RefreshLayout()
        {
            if (Screen.width != _screenWidth || Screen.height != _screenHeight || Screen.safeArea != _safeArea)
            {
                _ui.Layout = ReadLayout();
                Place();
            }
        }

        private void EnterPhase(RunPhase phase)
        {
            if (phase != RunPhase.Paused && phase != RunPhase.Home && (_phase == RunPhase.Home || _menu == MenuId.Map))
            {
                Guard(_menu == MenuId.Map ? _ui.Layout.Menu.MapCard : _ui.Layout.Menu.Run);
            }

            _phase = phase;
            _phaseAge = 0f;
            if (phase != RunPhase.Paused)
            {
                _resuming = false;
                _countdown.Stop();
                Close(_settings);
                Close(_pause);
                Close(_overdrive);
                _change.Stop();
            }

            // A run that starts from the map ends the map; the game has moved on by itself.
            if (_menu != MenuId.None && phase != RunPhase.Paused && phase != RunPhase.Home)
            {
                ScreenOf(_menu).Close();
                _menu = MenuId.None;
            }

            _toast.SetOnHome(phase == RunPhase.Home);
            if (phase == RunPhase.Result && _model.OnPlatform && _model.Area != AreaId.Crown && !_ui.LessMotion)
            {
                _flight.Begin(ResultPanel.MedalPlace(_ui.Layout, _ui.Crew > 0));
            }
            else
            {
                _flight.Stop();
            }
        }

        // Behind RUN lies the jump button and behind Back the pause button, so whoever taps twice would jump off or stop at once.
        private void Guard(in UiRect pressed)
        {
            _guard = UiTokens.GuardSeconds;
            _guardBox = pressed;
        }

        /// <summary>
        /// The pause panel is open exactly while the game is paused, except during the countdown, behind a menu screen and as long as an
        /// Overdrive is asked for or shown.
        /// </summary>
        private void FollowPause()
        {
            if (_phase == RunPhase.Paused && !_pause.IsOpen && !_resuming && _menu == MenuId.None && !_overdrive.IsOpen && !_change.Running)
            {
                _pause.SetInRun(_model.Area != AreaId.Hall);
                SetDim(false);
                Open(PauseId, _pause);
            }
        }

        /// <summary>
        /// A new player gets the map, the shoes and the trails with his first bank. A tester has them at once: through the map he goes to every zone.
        /// </summary>
        private bool HasMenus(ProgressData saved)
        {
            return saved != null && (saved.firstBank || (_playTest != null && _playTest.On));
        }

        /// <summary>Shows the title screen and the menu screens, and tells whether the world can be seen behind them.</summary>
        private void ShowMenus(float dt)
        {
            ProgressData saved = Saved;
            _home.Show(_phase == RunPhase.Home, _menu != MenuId.None, PanelOpen, HasMenus(saved), _model, saved, _news, dt);
            _map.Show(_model, saved, dt);
            _sneakers.Show(_model, saved, dt);
            _trails.Show(_model, saved, dt);
            CoversWorld = _home.Covers || _map.Covers;
        }

        private void ShowHud(float dt)
        {
            bool shown = _menu == MenuId.None;
            float seconds = UiTokens.FadeSeconds;
            switch (_phase)
            {
                case RunPhase.Loading:
                case RunPhase.Home:
                case RunPhase.Result:
                    shown = false;
                    break;
                case RunPhase.KnockOut:
                    shown = _phaseAge < KnockHold;
                    break;
                case RunPhase.Arrival:
                    shown = _ui.LessMotion || _ui.CalmCamera || _phaseAge >= ArrivalWait;
                    seconds = ArrivalFade;
                    break;
            }

            _hud.alpha = Mathf.MoveTowards(_hud.alpha, shown ? 1f : 0f, dt / seconds);

            // Without alpha it may still be drawn, and a shop lies over the fullest picture of the hall. Only a menu screen takes the HUD
            // away as a whole: its shapes are made anew when it comes back, which nobody sees in the hall that has just stood still.
            bool there = _menu == MenuId.None || _hud.alpha > 0f;
            if (_hud.gameObject.activeSelf != there)
            {
                _hud.gameObject.SetActive(there);
            }

            _hud.blocksRaycasts = shown && _guard <= 0f && _phase != RunPhase.KnockOut && _phase != RunPhase.Arrival && !_change.Running;
            bool edge = _phase == RunPhase.KnockOut && _phaseAge >= KnockHold && _phaseAge < KnockHold + EdgeSeconds;
            if (_edge.gameObject.activeSelf != edge)
            {
                _edge.gameObject.SetActive(edge);
            }

            if (edge)
            {
                Color colour = _edge.color;
                colour.a = EdgeStrength * (1f - (_phaseAge - KnockHold) / EdgeSeconds);
                _edge.color = colour;
            }
        }

        private void ShowTopPlate(float dt)
        {
            // Behind the end of zone 9 there is nothing to bank and nowhere to go on: the plate stays as it is while the HUD leaves.
            if (_model.Area == AreaId.Crown)
            {
                return;
            }

            bool inHall = _model.Area == AreaId.Hall;
            _goal.GiveWay(_model.ClearTop, dt);
            _goal.SetVisible(inHall || !_model.OnPlatform);
            _split.SetVisible(!inHall && _model.OnPlatform);
            _medals.SetVisible(inHall);
            if (inHall)
            {
                _goal.ShowGoal(_model.NextZone, _model.Hint, _model.NeedKmH, _model.NextPrize);
            }
            else if (_model.OnPlatform)
            {
                _split.Show(_model.Prize, _model.NextPrize);
            }
            else
            {
                // Behind a Go gate the plaza goes on for some metres, and before the shutter of zone 5 Tavi waits there: the plate names what comes.
                _goal.ShowZone(Road.IsPlaza(_model.Area) ? _model.NextZone : ZoneOf(_model.Area), _model.NextPrize, _model.ZoneProgress);
            }
        }

        private void ShowControls(float dt)
        {
            bool inHall = _model.Area == AreaId.Hall;
            bool playing = _phase == RunPhase.Hall || _phase == RunPhase.Zone || _phase == RunPhase.Plaza || _phase == RunPhase.PowderReturn;

            // In the hall and on a plaza the ring may be forbidden for a moment, in the air for example. The padlock belongs to zones.
            _ringLocked = !_model.RingAllowed && !inHall && !_model.OnPlatform;
            _controls.ShowRing(_model.RingOn, _ringLocked);
            _controls.ShowInput(_touch, _model.StickX, _model.StickY, _model.StickOn, _jumpHeld != null && _jumpHeld(), dt);
            _note.Tick(playing && _ringLocked, dt);
            _sparkLine.Show(_model.Sparks, _model.SparksNeeded, _change.Multiplier(_model.Multiplier), _model.RingOn, inHall, dt);
            ProgressData saved = Saved;

            // In zone 9 the battery has the place of the Safety bar, which is its fourth bar there. A bar that is lost falls when the HUD is back.
            int bars = inHall ? 0 : _model.BarsFull;
            _safety.Show(bars > 0 ? 0 : _model.Safety, !inHall);
            _battery.Show(_model.Bars, bars, _hud.alpha >= 1f && _phase != RunPhase.KnockOut, dt);
            bool captions = saved == null || saved.soundCaptions;
            bool leaving = !PanelOpen && (_phase == RunPhase.KnockOut || _phase == RunPhase.Arrival || _phase == RunPhase.Result);
            _captions.Show(_model.Caption, _model.CaptionSide, captions && Playing, captions && leaving, dt);
            bool free = _phase == RunPhase.Hall && !PanelOpen && _menu == MenuId.None;
            _gear.Show(free && !_model.RingOn, _model.Tavi, saved != null ? saved.sneakers : 0, _model.Medals, dt);
            _hallMenu.Show(free && !_gear.Visible && HasMenus(saved), _model, saved, _news, dt);
            ShowCoach(saved, dt);
        }

        private void ShowCoach(ProgressData saved, float dt)
        {
            _takenCount = 0;
            Take(_toast.Visible, _toast.Box);
            Take(_sparkLine.CountVisible, _ui.Layout.SparkCount);
            Take(_sparkLine.FactorVisible, _ui.Layout.Multiplier);
            Take(_safety.Visible || _battery.Visible, _ui.Layout.Safety);
            Take(_note.Visible, _note.Box);
            Take(_hallMenu.Visible, _ui.Layout.Menu.Grid);
            Take(_gear.Visible, _gear.Box);
            _coach.Show(_model, saved, Playing, _taken, _takenCount, dt);
            for (int mark = 1; _coach.Ended != 0 && mark <= CoachGuide.Last; mark++)
            {
                if ((_coach.Ended & (1 << (mark - 1))) != 0)
                {
                    _ui.Raise(UiCommand.TipSeen, mark);
                }
            }
        }

        private void Take(bool there, in UiRect area)
        {
            if (there)
            {
                _taken[_takenCount++] = area;
            }
        }

        private void ShowSteps(bool first, float dt)
        {
            // A level that goes down is an Overdrive or a new game, and no step.
            bool changed = (_model.Sparks != _lastSparks || _model.Level != _lastLevel) && _model.Level >= _lastLevel;
            _lastSparks = _model.Sparks;
            _lastLevel = _model.Level;
            if (changed && !first && _model.LastStep > 0.0 && _phase != RunPhase.Loading)
            {
                ScreenPoint hip = _world.At(_model.Tavi, HipHeight);
                if (hip.Visible)
                {
                    _steps.Step(_model.LastStep, new Vector2(hip.X, hip.Y));
                }
            }

            _steps.Tick(_speedo.RimPoint, _hud.alpha, dt);
            if (_countdown.Running)
            {
                ScreenPoint above = _world.At(_model.Tavi, CountHeight);
                _countdown.Tick(above.Visible ? new Vector2(above.X, Mathf.Max(260f, above.Y))
                    : new Vector2(0.5f * _ui.Layout.Width, 400f), dt);
            }
        }

        private void ShowWorld(float dt)
        {
            ScreenPoint feet = _world.At(_model.Tavi);
            ScreenPoint danger = _model.DangerNear ? _world.At(_model.DangerAt) : default;
            _danger = danger.Visible
                ? UiRect.FromEdges(danger.X - DangerHalfWidth * danger.Scale, danger.Y - DangerHeight * danger.Scale,
                    danger.X + DangerHalfWidth * danger.Scale, danger.Y + 0.3f * danger.Scale)
                : default;
            bool allowed = _hud.alpha > 0f && _phase != RunPhase.KnockOut && _phase != RunPhase.Result && _phase != RunPhase.Loading;
            UiRect menu = _hallMenu.Visible ? _ui.Layout.Menu.Grid : default;
            _labels.Show(_model, _world, allowed, CrewLabels.BodyBox(feet), _danger, menu, _crew, dt, _coach.Visible ? _coach.Box : default);
            ShowArrow(allowed && !_model.OnPlatform && _model.Area != AreaId.Hall, dt);
            _chase.Show(_model.Behind, _model.BehindMetres, allowed, dt);
        }

        /// <summary>Points at a near danger that the picture does not show.</summary>
        private void ShowArrow(bool allowed, float dt)
        {
            if (!allowed || !_model.DangerNear || _model.DangerPassed)
            {
                _arrow.Hide();
                return;
            }

            ScreenPoint point = _world.At(_model.DangerAt, DangerEye);
            float dx = _model.DangerAt.X - _model.Tavi.X;
            float dz = _model.DangerAt.Z - _model.Tavi.Z;
            float distance = Mathf.Sqrt(dx * dx + dz * dz);
            bool seen = point.Visible && point.X > -OutsideMargin && point.X < _ui.Layout.Width + OutsideMargin && point.Y > 0f &&
                point.Y < HudLayout.Height + OutsideMargin;
            if (seen || distance < 0.01f)
            {
                _arrow.Hide();
                return;
            }

            // A point behind the camera has no place in the picture, but Tavi has: one metre from Tavi towards the danger shows the way.
            ScreenPoint from = _world.At(_model.Tavi);
            ScreenPoint to = _world.At(new V3(_model.Tavi.X + dx / distance, _model.Tavi.Y, _model.Tavi.Z + dz / distance));
            if (from.Visible && to.Visible)
            {
                _arrow.Show(new Vector2(to.X - from.X, to.Y - from.Y), distance, dt);
            }
        }

        private void ShowDim(float dt)
        {
            bool open = (PanelOpen && !_finish.IsOpen && !(_result.IsOpen && _result.IsLeaving) && !(_pause.IsOpen && _pause.IsLeaving) &&
                !(_overdrive.IsOpen && _overdrive.IsLeaving)) || _settings.IsOpen;
            _dimFader.Tick(open, open && !_ui.LessMotion ? UiTokens.PanelSeconds : UiTokens.FadeSeconds, dt);
        }

        private void SetDim(bool onSide)
        {
            _dimOnSide = onSide;
            _dim.Redraw();
        }

        /// <summary>Behind a result the scene stays clear on the left, where Tavi is.</summary>
        private void DrawDim(ShapeMesh mesh, float w, float h)
        {
            if (!_dimOnSide)
            {
                mesh.Blend(0f, 0f, w, h, UiTokens.Dim, UiTokens.Dim);
                return;
            }

            mesh.Blend(DimFrom * w, 0f, (DimTo - DimFrom) * w, h, UiTokens.WithAlpha(UiTokens.Ink, 0f), UiTokens.Dim);
            mesh.Blend(DimTo * w, 0f, (1f - DimTo) * w, h, UiTokens.Dim, UiTokens.Dim);
        }

        private void BlockWorldLabels(CrewLabelPlacer places)
        {
            WorldLabelPlacer labels = _labels.Places;
            float clear = _model.Area == AreaId.Hall ? 6f : 10f;
            if (labels.HasBank)
            {
                places.Block(labels.Bank.Grow(clear));
            }

            if (labels.HasGo)
            {
                places.Block(labels.Go.Grow(clear));
            }

            if (labels.HasSign)
            {
                places.Block(labels.Sign.Grow(clear));
            }

            if (_model.OnPlatform)
            {
                ScreenPoint key = _world.At(_model.BankAt);
                if (key.Visible)
                {
                    places.Block(UiRect.FromEdges(key.X - ColumnHalfWidth * key.Scale, key.Y - ColumnHeight * key.Scale,
                        key.X + ColumnHalfWidth * key.Scale, key.Y));
                }
            }
        }

        private static void Block(CrewLabelPlacer places, in UiRect area)
        {
            if (area.W > 0f)
            {
                places.Block(area);
            }
        }

        private void PressPause()
        {
            if (!StopCount())
            {
                _ui.Raise(UiCommand.Pause);
            }
        }

        /// <summary>Ends a running 3-2-1. The game is still paused, so the panel comes back.</summary>
        private bool StopCount()
        {
            if (!_countdown.Running)
            {
                return false;
            }

            _countdown.Stop();
            _resuming = false;
            return true;
        }

        // Whoever comes back to the game finds the panel, not a run that goes on without a look at it.
        private void OnApplicationPause(bool paused)
        {
            if (paused && _countdown != null)
            {
                StopCount();
            }
        }

        private void PressRing()
        {
            if (_ringLocked)
            {
                _note.Open();
            }
            else if (_model.RingAllowed || _model.RingOn)
            {
                _ui.Raise(UiCommand.RingToggle);
            }
        }

        private void Resume()
        {
            if (_resuming || !_pause.IsOpen)
            {
                return;
            }

            _resuming = true;
            Close(_pause);
            if (_model.Area == AreaId.Hall)
            {
                _ui.Raise(UiCommand.Resume);
            }
            else
            {
                _countdown.Start(() => _ui.Raise(UiCommand.Resume));
            }
        }

        /// <summary>Gives the run up or goes to the title screen, as the third button of the pause panel says.</summary>
        private void LeavePause(UiCommand answer)
        {
            if (_resuming || !_pause.IsOpen)
            {
                return;
            }

            _resuming = true;
            Close(_pause);
            _ui.Raise(answer);
        }

        /// <summary>Goes back from a menu screen: to the title screen, or into the hall, which then goes on.</summary>
        private void CloseMenu()
        {
            if (_menu == MenuId.None)
            {
                return;
            }

            ScreenOf(_menu).Close();
            _menu = MenuId.None;
            if (_phase != RunPhase.Home)
            {
                // The game rests from the step after the tap on: whoever closes the screen before it never sees a pause that has to end.
                _resuming = _phase == RunPhase.Paused;
                Guard(_ui.Layout.Menu.Back);
                _ui.Raise(UiCommand.Resume);
            }
        }

        private MenuScreen ScreenOf(MenuId menu)
        {
            return menu == MenuId.Map ? _map : menu == MenuId.Sneakers ? _sneakers : _trails;
        }

        private void AskToLeave()
        {
            if (_leaving > 0f)
            {
                Leave();
                return;
            }

            _leaving = LeaveSeconds;
            _toast.Open(TextIds.LeaveAgain, UiIcon.Back);
        }

        private void CloseSettings()
        {
            Close(_settings);
            _pause.Cover(false);
        }

        /// <summary>Both questions of the settings were answered with yes. The game forgets everything but the settings and shows the title screen.</summary>
        private void EraseProgress()
        {
            if (_phase != RunPhase.Home || !_settings.IsOpen || _settings.IsLeaving)
            {
                return;
            }

            CloseSettings();
            _ui.Raise(UiCommand.ResetProgress);

            // A save that must not be written stays on the phone, and with it the old game: then the player hears that nothing is saved.
            if (_model.SaveNotice == TextIds.SaveNotice.Length)
            {
                _toast.Open(TextIds.SaveNotice[_model.SaveNotice - 1]);
            }
            else
            {
                _toast.Open(TextIds.ResetDone, UiIcon.Tick);
            }
        }

        /// <summary>Saves a setting that has no command of its own; the game hears of it through IProgressService.Changed.</summary>
        private void Apply(Action<ProgressData> save)
        {
            if (_progress != null)
            {
                _progress.ApplySettings(save);
            }
            else
            {
                save(_unsaved);
                ReadProgress();
            }
        }

        private void Send(UiCommand command, int number)
        {
            // The language and the crew size show at once; the game saves them.
            if (command == UiCommand.SetLanguage && number >= 0 && number < TextTable.Languages.Length)
            {
                _unsaved.language = TextTable.Languages[number];
                _ui.Text.Language = _unsaved.language;
            }
            else if (command == UiCommand.SetCrew)
            {
                _unsaved.crew = Mathf.Clamp(number, 0, 2);
                _ui.Crew = _unsaved.crew;
                _settings.Translate();
            }

            Command?.Invoke(command, number);

            // The saved game has forgotten them by now, so the interface does so too.
            if (command == UiCommand.ShowTips || command == UiCommand.ResetProgress)
            {
                _coach.Restart();
            }

            if (command == UiCommand.ResetProgress)
            {
                _tierTold = 0;
                _news.Forget();
            }
        }

        private void Open(string id, UiPanel panel)
        {
            if (panel.IsOpen)
            {
                return;
            }

            if (_service != null)
            {
                _service.OpenPopup(id);
            }
            else
            {
                panel.OpenDirectly();
            }
        }

        private void Close(UiPanel panel)
        {
            panel.Leave(() =>
            {
                if (_service != null)
                {
                    _service.ClosePopup();
                }
                else
                {
                    panel.gameObject.SetActive(false);
                    panel.CloseDirectly();
                }
            });
        }

        private static int ZoneOf(AreaId area)
        {
            return ((int)area + 1) / 2;
        }

        private void OnDestroy()
        {
            if (_ui != null)
            {
                _ui.Text.Changed -= Translate;
            }

            if (_progress != null)
            {
                _progress.Changed -= ReadProgress;
            }
        }
    }
}
