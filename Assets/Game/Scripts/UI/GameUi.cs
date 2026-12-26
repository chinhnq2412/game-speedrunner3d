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

        private readonly Projector _world = new Projector();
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
        private WorldLabels _labels;
        private CrewLabels _crewLabels;
        private GearPanel _gear;
        private Countdown _countdown;
        private Image _edge;
        private ShapeGraphic _dim;
        private Fader _dimFader;
        private PausePanel _pause;
        private SettingsPanel _settings;
        private ResultPanel _result;
        private IUIService _service;
        private IProgressService _progress;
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

        /// <inheritdoc/>
        public event Action<UiCommand, int> Command;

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

        private bool PanelOpen => _pause.IsOpen || _settings.IsOpen || _result.IsOpen;

        /// <summary>Builds the interface below an object.</summary>
        /// <param name="parent">Parent of the canvas, or null.</param>
        /// <param name="text">The texts.</param>
        /// <param name="font">Font of all texts; null takes the built-in font.</param>
        /// <param name="offer">What the sneaker stands show; null takes the numbers of the design.</param>
        /// <returns>The interface, hidden until the first call of Show.</returns>
        public static GameUi Create(Transform parent, ITextTable text, Font font = null, GearOffer offer = null)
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
            ui.Build(text, font != null ? font : KitSprites.Font, offer ?? new GearOffer());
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
            if (PanelOpen)
            {
                return true;
            }

            if (!_hud.blocksRaycasts || Screen.height <= 0)
            {
                return false;
            }

            float scale = HudLayout.Height / Screen.height;
            float left = x * scale;
            float top = HudLayout.Height - y * scale;
            HudLayout layout = _ui.Layout;
            return layout.PauseTouch.Contains(left, top) || layout.Ring.Contains(left, top) ||
                (_gear.Visible && _gear.ButtonBox.Contains(left, top));
        }

        /// <inheritdoc/>
        public void Show(in HudModel model)
        {
            float dt = UiClock.Dt;
            RefreshLayout();
            bool first = _lastLevel < 0;
            _model = model;
            if (model.Phase != _phase)
            {
                EnterPhase(model.Phase);
            }

            _phaseAge += dt;
            FollowPause();
            ShowHud(dt);
            ShowTopPlate(dt);
            _speedo.Show(model.Level, model.KmH, model.Sparks, model.SparksNeeded, dt);
            _medals.Show(model.Medals, dt);
            _result.Medals = model.Medals;
            ShowControls(dt);
            ShowSteps(first, dt);
            ShowWorld(dt);
            _flight.Tick(_world.At(model.BankAt, MedalFlight.StartHeight), dt);
            ShowDim(dt);

            // First the time that has passed, then a new line: a long picture before it opens takes nothing from its 2.4 s.
            _toast.Tick(dt);
            if (model.SaveNotice != _saveNotice)
            {
                _saveNotice = model.SaveNotice;
                if (_saveNotice > 0)
                {
                    _toast.Open(TextIds.SaveNotice[_saveNotice - 1]);
                }
            }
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

            if (_note.Visible)
            {
                places.Block(_note.Box);
            }

            if (_toast.Visible)
            {
                places.Block(_toast.Box);
            }

            if (_gear.Visible)
            {
                places.Block(_gear.Box);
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
            _result.Medals = _model.Medals;
            _result.SetModel(model);
            SetDim(true);
            Open(ResultId, _result);
        }

        /// <inheritdoc/>
        public void HideResult()
        {
            Close(_result);
        }

        /// <summary>
        /// What the Back button of the device or Escape does: it pauses, goes on, closes the settings, or takes the left button of
        /// a result. UiModule calls it.
        /// </summary>
        public void Back()
        {
            if (_settings.IsOpen)
            {
                CloseSettings();
            }
            else if (_result.IsOpen)
            {
                _result.AnswerBack();
            }
            else if (_pause.IsOpen)
            {
                Resume();
            }
            else if (_hud.blocksRaycasts)
            {
                PressPause();
            }
        }

        /// <summary>Connects the save and the input of the game. Without them the interface shows its defaults.</summary>
        internal void Connect(IUIService service, IProgressService progress, TouchControls touch, Func<bool> jumpHeld)
        {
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
        }

        /// <summary>Opens the settings over the pause panel, as its button does.</summary>
        internal void OpenSettings()
        {
            if (_pause.IsOpen)
            {
                _pause.Cover(true);
            }

            _settings.Translate();
            Open(SettingsId, _settings);
        }

        /// <summary>Reads the settings of the save. It runs after every change of the save, also after a step, so it is cheap.</summary>
        private void ReadProgress()
        {
            ProgressData data = _progress.Current;
            if (data == null)
            {
                return;
            }

            bool changed = _ui.LessMotion != data.lessMotion || _ui.CalmCamera != data.calmCamera || _ui.Crew != data.crew;
            _ui.LessMotion = data.lessMotion;
            _ui.CalmCamera = data.calmCamera;
            _ui.NameTags = data.nameTags;
            _ui.Crew = data.crew;
            _ui.Text.Language = data.language;
            if (changed && _settings.IsOpen)
            {
                _settings.Translate();
            }
        }

        private void Build(ITextTable text, Font font, GearOffer offer)
        {
            _ui = new UiContext(text, font, ReadLayout());
            _ui.Command += Send;
            _screenLayer = HudFactory.Layer("Screen", transform);
            _popupLayer = HudFactory.Layer("Popups", transform);

            // The labels of the world move every frame: their own canvas keeps the HUD from being batched again with them.
            RectTransform world = HudFactory.Layer("World", _screenLayer);
            world.gameObject.AddComponent<Canvas>();
            _labels = new WorldLabels(_ui, world);
            _crewLabels = new CrewLabels(_ui, world);
            _arrow = new DangerArrow(_ui, world);
            _edge = CreateEdge(_screenLayer);
            RectTransform hud = HudFactory.Layer("Hud", _screenLayer);
            hud.gameObject.AddComponent<Canvas>();
            hud.gameObject.AddComponent<GraphicRaycaster>();
            _hud = hud.gameObject.AddComponent<CanvasGroup>();
            _hud.alpha = 0f;
            _hud.blocksRaycasts = false;
            _controls = new Controls(_ui, hud, PressPause, PressRing);
            _speedo = new Speedo(_ui, hud, () => _sparkLine.Open());
            _sparkLine = new SparkLine(_ui, hud);
            _goal = new GoalPlate(_ui, hud);
            _split = new SplitPlate(_ui, hud);
            _medals = new MedalCounter(_ui, hud);
            _gear = new GearPanel(_ui, hud, offer);
            _note = new RingNote(_ui, hud);
            RectTransform over = HudFactory.Layer("Feedback", _screenLayer);
            over.gameObject.AddComponent<Canvas>();
            _steps = new StepFeedback(_ui, over);
            _countdown = new Countdown(_ui, over);
            _toast = new Toast(_ui, over);
            _flight = new MedalFlight(over);
            _dim = HudFactory.Shape("Dim", _screenLayer, default, DrawDim);
            _dimFader = new Fader(Stretch(_dim.rectTransform));

            _pause = CreatePanel<PausePanel>("Pause");
            _pause.Configure(Resume, OpenSettings, GiveUp);
            _pause.Build(_ui);
            _settings = CreatePanel<SettingsPanel>("Settings");
            _settings.Configure(CloseSettings, value => Apply(data => data.calmCamera = value, () => _ui.CalmCamera = value),
                value => Apply(data => data.lessMotion = value, () => _ui.LessMotion = value));
            _settings.Build(_ui);
            _result = CreatePanel<ResultPanel>("Result");
            _result.Build(_ui);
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
            _pause.Translate();
            _settings.Translate();
            _result.Translate();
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
            _pause.Translate();
            _settings.Translate();
            _result.Translate();
        }

        private HudLayout ReadLayout()
        {
            _screenWidth = Screen.width;
            _screenHeight = Screen.height;
            _safeArea = Screen.safeArea;
            return HudLayout.FromScreen(_screenWidth, _screenHeight, _safeArea.xMin, _safeArea.yMin, _safeArea.xMax, _safeArea.yMax);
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
            _phase = phase;
            _phaseAge = 0f;
            if (phase != RunPhase.Paused)
            {
                _resuming = false;
                _countdown.Stop();
                Close(_settings);
                Close(_pause);
            }

            if (phase == RunPhase.Result && _model.OnPlatform && !_ui.LessMotion)
            {
                _flight.Begin(ResultPanel.MedalPlace(_ui.Layout, _ui.Crew > 0));
            }
            else
            {
                _flight.Stop();
            }
        }

        /// <summary>The pause panel is open exactly while the game is paused, except during the countdown.</summary>
        private void FollowPause()
        {
            if (_phase == RunPhase.Paused && !_pause.IsOpen && !_resuming)
            {
                _pause.SetInRun(_model.Area != AreaId.Hall);
                SetDim(false);
                Open(PauseId, _pause);
            }
        }

        private void ShowHud(float dt)
        {
            bool shown = true;
            float seconds = UiTokens.FadeSeconds;
            switch (_phase)
            {
                case RunPhase.Loading:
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
            _hud.blocksRaycasts = shown && _phase != RunPhase.KnockOut && _phase != RunPhase.Arrival;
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
                _goal.ShowZone(ZoneOf(_model.Area), _model.NextPrize, _model.ZoneProgress);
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
            _sparkLine.Show(_model.Sparks, _model.SparksNeeded, _model.Multiplier, _model.RingOn, inHall, dt);
            int worn = _progress != null && _progress.Current != null ? _progress.Current.sneakers : 0;
            _gear.Show(_phase == RunPhase.Hall && !_model.RingOn && !PanelOpen, _model.Tavi, worn, _model.Medals, dt);
        }

        private void ShowSteps(bool first, float dt)
        {
            bool changed = _model.Sparks != _lastSparks || _model.Level != _lastLevel;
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
            _labels.Show(_model, _world, allowed, CrewLabels.BodyBox(feet), _danger, _crew, dt);
            ShowArrow(allowed && !_model.OnPlatform && _model.Area != AreaId.Hall, dt);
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
            bool open = (PanelOpen && !(_result.IsOpen && _result.IsLeaving) && !(_pause.IsOpen && _pause.IsLeaving)) || _settings.IsOpen;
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

        private void GiveUp()
        {
            if (_resuming || !_pause.IsOpen)
            {
                return;
            }

            _resuming = true;
            Close(_pause);
            _ui.Raise(UiCommand.GiveUp);
        }

        private void CloseSettings()
        {
            Close(_settings);
            _pause.Cover(false);
        }

        /// <summary>Saves a switch that has no command of its own; the game hears of it through IProgressService.Changed.</summary>
        private void Apply(Action<ProgressData> save, Action direct)
        {
            if (_progress != null)
            {
                _progress.ApplySettings(save);
            }
            else
            {
                direct();
            }
        }

        private void Send(UiCommand command, int number)
        {
            // The language and the crew size show at once; the game saves them.
            if (command == UiCommand.SetLanguage && number >= 0 && number < TextTable.Languages.Length)
            {
                _ui.Text.Language = TextTable.Languages[number];
            }
            else if (command == UiCommand.SetCrew)
            {
                _ui.Crew = Mathf.Clamp(number, 0, 2);
                _settings.Translate();
            }

            Command?.Invoke(command, number);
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
