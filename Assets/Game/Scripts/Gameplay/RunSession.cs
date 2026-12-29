using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The only driver of the game. One fixed step runs input, dangers, Tavi, crew, rules and answers in the order of UNITY_PLAN.md
    /// section 3.2; one picture shows the place between the last two steps. A pause stops the steps, never the clock of the engine.
    /// </summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(100)]
    public sealed class RunSession : MonoBehaviour
    {
        /// <summary>Length of a fixed step in seconds.</summary>
        public const float Dt = 1f / 60f;

        /// <summary>Spawns of the hall: start and To the hall, Run again and Try again, Train more.</summary>
        public const string StartSpawn = "S0", RunSpawn = "S1", TrainSpawn = "S2";

        // Seconds from the second confirmation of an Overdrive to the moment its new factor is stamped into the picture.
        private const float OverdriveStamp = 1.6f;

        private static readonly string[] Languages = { "en", "vi" };

        private readonly KnockOutTimeline _ghostFall = new KnockOutTimeline();
        private SessionParts _parts;
        private RunnerMotion _motion;
        private RunnerMotion _ghost;
        private RunRules _rules;
        private SessionEffects _effects;
        private TrailFollower _trails;
        private PathGuide _guide;
        private LoopFollower _loops;
        private HudPresenter _hud;
        private RunnerTrack _track;
        private DangerView _danger;
        private string _spawn = StartSpawn;
        private float _softness;
        private float _plazaMiddleU;
        private bool _klonkRests;
        private bool _waitsForCut;
        private bool _pauseWaits;
        private bool _viewTurns;
        private bool _lessMotion;
        private bool _softSnow;

        /// <summary>Raised at the end of every fixed step, after everything has moved.</summary>
        public event Action Stepped;

        /// <summary>Gets or sets whether a test calls <see cref="Advance"/> and <see cref="Present"/> instead of the engine.</summary>
        public bool Manual { get; set; }

        /// <summary>Gets or sets what is still to be drawn once behind the title screen, or null. It goes by itself when it is done.</summary>
        public PictureWarmUp WarmUp { get; set; }

        /// <summary>Gets whether the saved game is loaded and the steps run.</summary>
        public bool IsRunning { get; private set; }

        /// <summary>Gets the number of the last fixed step. It stands still during a pause.</summary>
        public int Step { get; private set; }

        /// <summary>Gets the part of the game, Paused included.</summary>
        public RunPhase Phase => _rules != null ? _rules.Phase : RunPhase.Loading;

        /// <summary>Gets Tavi after the last step.</summary>
        public RunnerState Tavi => _motion.State;

        /// <summary>Gets Tavi's motor. The automatic player reads it and never moves it.</summary>
        public RunnerMotion Motion => _motion;

        /// <summary>Gets the rules of the run.</summary>
        public RunRules Rules => _rules;

        /// <summary>Gets Klonk's clock.</summary>
        public KlonkClock Klonk => _parts.Klonk;

        /// <summary>Gets the clock of the tyres.</summary>
        public TyreClock Tyres => _parts.Tyres;

        /// <summary>Gets the clocks of all dangers. The automatic player reads them.</summary>
        public IReadOnlyList<DangerClock> Clocks => _parts.Dangers;

        /// <summary>Gets the place where Tavi's last tumble or fall ends, as the camera was told at its start.</summary>
        public V3 RestsAt { get; private set; }

        /// <summary>Gets the dangers of the last step.</summary>
        public DangerView Danger => _danger;

        /// <summary>Gets the road.</summary>
        public CourseMap Course => _parts.Course;

        /// <summary>Gets the co-players.</summary>
        public CrewDirector Crew => _parts.Crew;

        /// <summary>Gets the saved game.</summary>
        public IProgressService Progress => _parts.Progress;

        /// <summary>Gets the cues.</summary>
        public SoundBoard Sounds => _parts.Sounds;

        /// <summary>Gets the answers in the hand.</summary>
        public Haptics Haptics => _parts.Haptics;

        /// <summary>Gets the yaw of the camera that the stick is read against, in degrees.</summary>
        public float ViewYaw => _parts.View.Yaw;

        /// <summary>Gets what happened to the run in the last step.</summary>
        public RunEvents Events => _rules.Events;

        /// <summary>Gets what happened on the timelines in the last step.</summary>
        public TimelineEvents Timeline => _rules.TimelineEvents;

        /// <summary>Gets the last model of the interface.</summary>
        public HudModel Hud => _hud.Model;

        /// <summary>Gets the model of the last result panel.</summary>
        public ResultModel Result => _hud.Result;

        /// <summary>Gets the number of result panels since the start.</summary>
        public int Panels { get; private set; }

        /// <summary>Gets the steps of Tavi's feet since the start.</summary>
        public long Steps => _effects.Steps;

        /// <summary>Gets the key under Tavi's last footfall, -1 before the first one.</summary>
        public int LastKey => _effects.LastKey;

        /// <summary>Gets the world point of Tavi's last footfall.</summary>
        public V3 LastFoot => _effects.LastFoot;

        /// <summary>Takes the parts and shows Tavi at the first spawn. The steps begin with <see cref="Begin"/>.</summary>
        /// <param name="parts">All parts.</param>
        public void Connect(SessionParts parts)
        {
            if (_parts != null)
            {
                throw new InvalidOperationException("The session has its parts already.");
            }

            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _motion = new RunnerMotion(RunnerMotion.MakeNumbers(), parts.Course, () => _parts.Progress.Current.level) { Bodies = parts.Dangers };
            _ghost = new RunnerMotion(RunnerMotion.MakeNumbers(), parts.Course, () => 0);
            _motion.Stepped += OnTaviStepped;
            _rules = new RunRules(parts.Course);
            _track = new RunnerTrack();
            _effects = new SessionEffects(parts, _motion);
            _trails = new TrailFollower(parts);
            _guide = new PathGuide(parts, _rules);
            _loops = new LoopFollower(parts, _rules, _motion);
            _hud = new HudPresenter(parts, _rules, _motion, _effects.Caption);
            AreaData plaza = parts.Course.Data(AreaId.Plaza1);
            _plazaMiddleU = 0.5f * (plaza.bank.u + plaza.go.u);
            parts.Interface.Command += Command;
            parts.Interface.Tapped += parts.Sounds.Tap;
            _motion.Place(PlaceOf(StartSpawn, out float yaw), yaw);
            FillDanger();
            CutViews();
        }

        /// <summary>Begins to play, when the saved game is there.</summary>
        public void Begin()
        {
            FollowSettings(true);
            IsRunning = true;
            OpenHome();
        }

        /// <summary>Shows the title screen. Tavi waits in the hall behind it, and no step runs until RUN.</summary>
        public void OpenHome()
        {
            _spawn = StartSpawn;
            _rules.Paused = false;
            _motion.Place(PlaceOf(StartSpawn, out float yaw), yaw);
            _motion.BackStopZ = float.NegativeInfinity;
            _rules.OpenHome();
            _parts.Devices.Drop();
            CutViews();
        }

        /// <summary>Puts Tavi into the hall at once, with control: at the start, after a bank and after Give up.</summary>
        /// <param name="spawn">"S0", "S1" or "S2".</param>
        public void OpenHall(string spawn)
        {
            _spawn = spawn;
            _rules.Paused = false;
            _motion.Place(PlaceOf(spawn, out float yaw), yaw);
            _motion.BackStopZ = float.NegativeInfinity;
            _rules.OpenHall();
            EnterHall();
        }

        /// <summary>Does what a button of the interface asks for. What does not fit the moment is left out.</summary>
        /// <param name="command">The button.</param>
        /// <param name="number">Index of a pair, a language or a crew size.</param>
        public void Command(UiCommand command, int number)
        {
            if (!IsRunning)
            {
                return;
            }

            switch (command)
            {
                case UiCommand.Pause:
                    Pause();
                    break;
                case UiCommand.Resume:
                    Resume();
                    break;
                case UiCommand.RingToggle:
                    ToggleRing();
                    break;
                case UiCommand.TryAgain:
                    LeaveResult(RunSpawn, true);
                    break;
                case UiCommand.TrainMore:
                    LeaveResult(TrainSpawn, true);
                    break;
                case UiCommand.RunAgain:
                    LeaveResult(RunSpawn, false);
                    break;
                case UiCommand.ToHall:
                    LeaveResult(StartSpawn, false);
                    break;
                case UiCommand.GiveUp:
                    GiveUp();
                    break;
                case UiCommand.BuySneakers:
                    if (_parts.Progress.TryBuySneakers(number))
                    {
                        _parts.Haptics.Play(HapticPulse.Light);
                        _parts.Sounds.Play(SoundBoard.Equip);
                    }

                    break;
                case UiCommand.SetLanguage:
                    if (number >= 0 && number < Languages.Length)
                    {
                        _parts.Progress.ApplySettings(data => data.language = Languages[number]);
                    }

                    break;
                case UiCommand.SetCrew:
                    _parts.Progress.ApplySettings(data => data.crew = number);
                    break;
                case UiCommand.LeaveHome:
                    LeaveHome();
                    break;
                case UiCommand.ToHome:
                    ToHome();
                    break;
                case UiCommand.BuyTrail:
                    if (_parts.Progress.TryBuyTrail(number))
                    {
                        _parts.Haptics.Play(HapticPulse.Light);
                        _parts.Sounds.Play(SoundBoard.Equip);
                    }

                    break;
                case UiCommand.WearTrail:
                    if (_parts.Progress.WearTrail(number))
                    {
                        _parts.Sounds.Play(SoundBoard.Equip);
                    }

                    break;
                case UiCommand.StartAtZone:
                    StartAtZone(number);
                    break;
                case UiCommand.TakeOverdrive:
                    TakeOverdrive();
                    break;
                case UiCommand.NoticeSeen:
                    _parts.Progress.SeeNotice(number);
                    _parts.Sounds.Play(SoundBoard.Level);
                    _parts.Haptics.Play(HapticPulse.Light);
                    break;
                case UiCommand.TipSeen:
                    _parts.Progress.SeeTip(number);
                    break;
                case UiCommand.ShowTips:
                    _parts.Progress.ShowTips();
                    break;
                case UiCommand.ResetProgress:
                    ResetProgress();
                    break;
            }
        }

        // Only in the hall: the panel is open there, and the hall rests behind it.
        private void TakeOverdrive()
        {
            if (_motion.State.Area == AreaId.Hall && _rules.Phase != RunPhase.Home && _parts.Progress.TryOverdrive(_hud.OverdriveTiers))
            {
                _parts.Crew.BeginAnew(false);

                _parts.Sounds.Play(SoundBoard.Overdrive);

                // The second pulse comes with the new factor in the picture.
                _parts.Haptics.Play(HapticPulse.Heavy);
                _parts.Haptics.PlayLater(HapticPulse.Light, OverdriveStamp);
            }
        }

        // Only on the title screen: nothing runs there that would still belong to the old game.
        private void ResetProgress()
        {
            if (_rules.Phase == RunPhase.Home)
            {
                _parts.Progress.Reset();
                _parts.Crew.BeginAnew(true);
                OpenHome();
            }
        }

        /// <summary>Runs one fixed step. The engine calls it unless <see cref="Manual"/> is set.</summary>
        public void Advance()
        {
            if (!IsRunning || Rests)
            {
                return;
            }

            Step++;
            FollowSettings(false);
            ProgressData settings = _parts.Progress.Current;
            RunPhase phase = _rules.Phase;
            RunnerInput input = ReadInput(phase, settings);

            // For 0.08 s after a hit Tavi, the danger and the co-players hold still.
            bool holding = _rules.KnockOut.Holding;
            _klonkRests = KlonkRests(phase);
            if (!holding)
            {
                foreach (DangerClock danger in _parts.Dangers)
                {
                    if (!_klonkRests || danger != _parts.Klonk)
                    {
                        danger.Tick(_motion.State, Dt);
                    }
                }
            }

            FillDanger();
            if (phase == RunPhase.Hall || phase == RunPhase.Zone || phase == RunPhase.Plaza || phase == RunPhase.Result)
            {
                _motion.Tick(input, Dt);
            }

            if (!holding)
            {
                _parts.Crew.ViewYaw = _parts.View.Yaw;
                _parts.Crew.TaviReturns = _rules.Returns;
                _parts.Crew.Tick(_motion.State, _danger, Dt);
            }

            RunnerState judged = _motion.State;
            _rules.SafetyBar = settings.safetyBar;
            _rules.StillReturn = settings.lessMotion || settings.calmCamera;
            _rules.FinishedBefore = settings.zones.Length >= Road.ZoneCount && settings.zones[Road.ZoneCount - 1].cleared;
            _hud.Deeds.Follow(judged, _viewTurns);
            _rules.Tick(judged, HitOf(judged), Dt);
            _rules.Drive(_motion, Dt);
            Answer(judged);
            if (_pauseWaits && !_rules.Returns)
            {
                Pause();
            }

            _effects.Step(_rules, _danger, !holding && _parts.Klonk.LandedNow, !settings.calmCamera && !settings.lessMotion, Dt);
            Record(holding, settings.lessMotion);
            Stepped?.Invoke();
        }

        /// <summary>Shows one picture. The engine calls it unless <see cref="Manual"/> is set.</summary>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(float dt)
        {
            if (_parts == null)
            {
                return;
            }

            _parts.Progress.Tick(dt);
            _parts.Haptics.Tick(dt);

            // After half an hour the clocks of the engine in floats are off by enough to make the picture jerk.
            float share = Manual || Rests ? 1f : Mathf.Clamp01((float)((Time.timeAsDouble - Time.fixedTimeAsDouble) / Dt));
            float moving = Rests || _rules.KnockOut.Holding ? 0f : dt;
            RunnerLook look = _track.Look(share, SpeedLadder.TopSpeed(_motion.Level));
            Vector3 feet = look.Feet;
            _parts.Shades.Begin();
            _parts.TaviView.Shoes.Wear(_parts.Progress.Current.sneakers);
            _parts.TaviView.Present(look, _rules, _parts.View.Eye, moving);
            if (!_rules.Arrival.DriftShown)
            {
                look.AddShade(_parts.Shades, _parts.Course);
            }

            _parts.View.Present(share, feet, moving);
            V3 eye = _parts.View.Eye;
            _parts.CrewView.Present(_parts.Crew, share, eye, _parts.Shades, _parts.Course, moving);
            foreach (ZoneView zone in _parts.ZoneViews)
            {
                zone.AddShades(_parts.Shades, share);
            }

            _parts.Shades.Show();
            _parts.KlonkView.Present(share, moving, eye);
            _parts.TyreView.Present(share, eye, _parts.View.Yaw + _parts.View.Turn, new V3(feet.x, feet.y, feet.z), dt);
            foreach (ZoneView zone in _parts.ZoneViews)
            {
                zone.Present(share, eye);
            }

            if (_parts.Finish != null)
            {
                _parts.RampView.Present(share, eye, _parts.View.Yaw + _parts.View.Turn, new V3(feet.x, feet.y, feet.z), dt);
                _parts.Finish.Present(_rules, feet, eye, _lessMotion, moving);
                _parts.Areas.Overdrive.Festive01 = _parts.Finish.City01;
                if (!_waitsForCut)
                {
                    // The battery forgets its beacons with the tap, the town keeps their light in the old picture.
                    _parts.Areas.Overdrive.Beacons = _motion.State.Area >= AreaId.Zone9 ? _rules.Battery.Lit : 0;
                }
            }

            _parts.Areas.Present(feet.z, eye.Z, _softness);
            _parts.View.SeeUntil(_parts.Areas.FogEnd);
            _guide.Present(_motion.State, dt);
            _parts.Floor.Present(new V3(feet.x, feet.y, feet.z), look.Speed);
            _parts.Snow.Present(eye, moving);
            _trails.Present(look, eye, moving);
            if (IsRunning)
            {
                // The interface stays hidden until it is shown once: no number of a new game flashes up before the saved one.
                _hud.Show(feet, _danger);
                _parts.Areas.Overdrive.Present(_parts.Progress.Current, dt);

                // Before that the loudness of the player is not known.
                _loops.Present(dt);
                _parts.Sounds.Present();
            }

            // After the interface, which decides it for this very picture: else one picture stays empty when the title screen goes. While the
            // saved game is still read nobody knows what will be shown, and the hall would flash up.
            _parts.View.Covered = !IsRunning || _parts.Interface.CoversWorld;
            if (WarmUp != null && _rules.Phase == RunPhase.Home && _parts.Interface.CoversWorld)
            {
                WarmUp.Present();
                WarmUp = WarmUp.IsDone ? null : WarmUp;
            }
        }

        private void FixedUpdate()
        {
            if (!Manual)
            {
                Advance();
            }
        }

        private void Update()
        {
            if (!Manual)
            {
                Present(Time.deltaTime);
            }
        }

        private void OnApplicationPause(bool paused)
        {
            if (paused && IsRunning)
            {
                // The write goes on while the app sleeps; the service reports its errors.
                Pause();
                _parts.Progress.FlushAsync();
            }
        }

        // A notification shade or a system question may lie over the game without a pause. In the Editor a window that loses the focus
        // changes nothing, or no test could run beside other work.
        private void OnApplicationFocus(bool focused)
        {
            if (!focused && IsRunning && Application.isMobilePlatform)
            {
                Pause();
            }
        }

        private void OnApplicationQuit()
        {
            if (IsRunning)
            {
                _parts.Progress.FlushAndWait();
            }
        }

        private void OnDestroy()
        {
            if (_parts == null)
            {
                return;
            }

            _parts.Interface.Command -= Command;
            _parts.Interface.Tapped -= _parts.Sounds.Tap;
            if (_softSnow && _parts.SnowNumbers != null)
            {
                // The asset is shared: it keeps the set of the design.
                _parts.SnowNumbers.ActiveSet = SnowTuning.DefaultSet;
            }
        }

        // Nothing in the world moves during a pause and behind the title screen.
        private bool Rests => _rules.Paused || _rules.Phase == RunPhase.Home;

        // Fingers count only while Tavi has control. What was pressed before is forgotten, so nothing happens later by surprise.
        private RunnerInput ReadInput(RunPhase phase, ProgressData settings)
        {
            _parts.Input.BeforeStep(Step);
            Vector2 turned = _parts.Input.ConsumeLookDelta();
            bool jump = _parts.Input.ConsumeJumpPressed();
            bool free = phase == RunPhase.Hall || phase == RunPhase.Zone || phase == RunPhase.Plaza;
            _viewTurns = turned != Vector2.zero && (free || phase == RunPhase.PowderReturn);
            if (_viewTurns)
            {
                _parts.View.Drag(turned, settings.cameraSpeed);
                _parts.Progress.NoteDrag();
            }

            if (!free)
            {
                // Over the line he runs on by himself, up to the steps of the Crown.
                return phase == RunPhase.Result && _rules.Finished ? FinishWalk.Steer(_motion.State, _parts.Course, SpeedLadder.TopSpeed(_motion.Level)) : default;
            }

            Vector2 stick = _parts.Input.Move;
            bool held = _parts.Input.JumpHeld;
            return settings.autoRun && phase == RunPhase.Zone
                ? RunIntent.AutoRun(stick.x, stick.y, jump, held, 0f)
                : RunIntent.FromStick(stick.x, stick.y, jump, held, _parts.View.Yaw);
        }

        // After a knock-out Klonk ends the movement he is in; from then on he stands until the player has chosen in the panel. A boot that
        // comes free would send him to his next walk or hop, so his clock stops in the step before. Stamping, snow or a shake under the
        // panel would take the eyes from it.
        private bool KlonkRests(RunPhase phase)
        {
            // The step in which the boot lands has to pass: a clock that stops in it would land again in every step.
            if ((phase != RunPhase.KnockOut && (phase != RunPhase.Result || _rules.WasBanked)) || _parts.Klonk.LandedNow)
            {
                return false;
            }

            KlonkStage stage = _parts.Klonk.Stage;
            return stage == KlonkStage.Waiting || stage == KlonkStage.Walking || (stage == KlonkStage.Stuck && _danger.FreeIn <= 1.5f * Dt * _parts.Klonk.Pace);
        }

        private HitCause HitOf(in RunnerState tavi)
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                if (danger.Hits(tavi))
                {
                    _rules.DangerPoint = danger.CauseOf(tavi);
                    return danger.Cause;
                }
            }

            return HitCause.None;
        }

        private void FillDanger()
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                danger.Fill(ref _danger);
            }
        }

        private void OnTaviStepped()
        {
            _effects.TaviStepped();
            ProgressService progress = _parts.Progress;
            double sparks = ProgressRules.SparksPerStep(progress.Current, _parts.Course.Data(_motion.State.Area).keyFactor);
            _hud.LastStep = sparks;
            _hud.Deeds.NoteStep(_motion.State);
            if (progress.AddStep(sparks) > 0)
            {
                _effects.LevelUp();
            }
        }

        // The one place where the rules reach the saved game, the crew and the panels.
        private void Answer(in RunnerState judged)
        {
            RunEvents events = _rules.Events;
            ProgressService progress = _parts.Progress;
            if ((events & RunEvents.RunStarted) != 0)
            {
                progress.StartRun(0);
                progress.EnterZone(1);
                _parts.Crew.BeginRun(progress.Current.runNumber);
            }
            else if ((events & RunEvents.ZoneEntered) != 0)
            {
                progress.EnterZone(_rules.NextZone);
                _parts.Crew.EnterArea(_motion.State.Area);
            }

            // Presses with a shutter begin at the Go gate already. A new start behind it would let the shutter down on him.
            PressData press = _parts.Course.Data(Road.Zone(_rules.NextZone))?.press;
            bool atGate = press != null && press.shutter;
            if ((events & (atGate ? RunEvents.WentOn : RunEvents.RunStarted | RunEvents.ZoneEntered)) != 0)
            {
                TakeCalm(_rules.NextZone);
            }

            if ((events & (RunEvents.ArchCrossed | RunEvents.RunEnded)) == RunEvents.ArchCrossed)
            {
                // Whoever closes the app on the plaza finds this zone cleared and the next one open.
                progress.ClearZones(_rules.ClearedZone, _rules.ZoneTimes);
            }

            if ((events & RunEvents.KnockedOut) != 0)
            {
                RestsAt = RestingPlace(judged);
                _parts.View.KnockOut(judged.Feet, RestsAt, _rules.DangerPoint, _rules.KnockOut.Falling);
            }

            if ((events & RunEvents.Finished) != 0)
            {
                // The panel comes later, and by then the saved game says that he has done it.
                _hud.FirstFinish = (events & RunEvents.FirstFinish) != 0;
            }

            if ((events & RunEvents.RunEnded) != 0)
            {
                progress.EndRun(_rules.Payout, _rules.ClearedZone, _rules.ZoneTimes, true, _rules.WasBanked);
                _parts.Crew.EndRun(_rules.WasBanked);

                // Who banks inside the Spin Ring steps out of it first: the panel shows a runner, no hoop that spins on.
                _motion.LeaveRing();
            }

            if ((events & RunEvents.PanelDue) != 0)
            {
                Panels++;
                _hud.ShowResult();
            }

            if ((events & RunEvents.FreeReturn) != 0)
            {
                // The run goes on, and so do the crew and the tyres. But Klonk never goes back to a box: without a new start he would wait in
                // the last one, and Tavi would run through empty boxes to him.
                _parts.Tyres.RollOn();
                if (_motion.State.Area == AreaId.Zone2)
                {
                    _parts.Klonk.Restart();
                    FillDanger();
                }

                // The shutter is down again, and he sees the whole cycle; the belts wait for his first step, and a road that has
                // fallen away is there again.
                foreach (DangerClock danger in _parts.Dangers)
                {
                    if (danger.BeginsAnew && danger.Zone == _rules.NextZone)
                    {
                        danger.Restart();
                        FillDanger();
                    }
                }

                _parts.Crew.TaviIsBack(_motion.State);
                CutViews();
            }
            else if ((_rules.TimelineEvents & TimelineEvents.Cut) != 0)
            {
                _waitsForCut = false;
                EnterHall();
            }
        }

        // Plays the tumble or the fall once on a runner that nobody sees, so that the camera knows from the start where Tavi will be.
        private V3 RestingPlace(in RunnerState hit)
        {
            _ghost.Place(hit.Feet, hit.Yaw);
            if (_rules.KnockOut.Swept)
            {
                _ghostFall.BeginSwept(hit, _rules.KnockOut.Over);
            }
            else if (_rules.KnockOut.Falling)
            {
                _ghostFall.BeginFall(hit);
            }
            else
            {
                _ghostFall.Begin(hit, _rules.DangerPoint, _rules.KnockOut.Way);
            }

            // Where the road falls away it goes on falling under him.
            FadeClock fade = null;
            foreach (DangerClock danger in _parts.Dangers)
            {
                fade = Road.Zone(danger.Zone) == hit.Area && danger is FadeClock clock ? clock : fade;
            }

            float ahead = 0f;
            while (_ghostFall.Tumble01 < 1f)
            {
                if (fade != null)
                {
                    ahead += Dt * fade.Pace;
                    fade.Ahead = ahead;
                }

                _ghostFall.Drive(_ghost, _parts.Course, Dt);
            }

            if (fade != null)
            {
                fade.Ahead = 0f;
            }

            _ghostFall.Cancel();
            return _ghost.State.Feet;
        }

        // Between the tap and the cut the old picture stays as it is, under the panel that fades.
        private void Record(bool holding, bool lessMotion)
        {
            CameraCues cues = Cues();
            if (_waitsForCut)
            {
                _parts.View.Hold();
            }
            else
            {
                _parts.View.Step(_motion.State, cues, Dt);
                _softness = 1f - _rules.KnockOut.Colours;
                if (_rules.Finished)
                {
                    _parts.View.StandAt(FinishWalk.Stand(_parts.Course), FinishWalk.Camera01(_rules.SincePrize, cues.CalmCamera || cues.LessMotion));
                }
            }

            _track.Record(_motion.State, _effects.Steps, _motion.StepFraction, _motion.RingTime, Dt);
            if (holding)
            {
                _parts.CrewView.Hold();
                _parts.KlonkView.Hold();
                _parts.TyreView.Hold();
                if (_parts.RampView != null)
                {
                    _parts.RampView.Hold();
                }

                foreach (ZoneView zone in _parts.ZoneViews)
                {
                    zone.Hold();
                }

                return;
            }

            _parts.CrewView.Record(_parts.Crew, Dt);
            _parts.KlonkView.Record(_parts.Klonk, _danger, _motion.State, _klonkRests, lessMotion, Dt);
            _parts.TyreView.Record(_parts.Tyres, _danger, _motion.State, lessMotion, Dt);
            if (_parts.RampView != null)
            {
                _parts.RampView.Record(_parts.RampTyres, _danger, _motion.State, lessMotion, Dt);
            }

            _parts.CrewView.Guests?.Follow(_rules.Finished, _rules.SincePrize, _motion.State, _parts.Crew, _parts.Progress.Current.crew, lessMotion);
            foreach (ZoneView zone in _parts.ZoneViews)
            {
                zone.See(_parts.Crew);
                zone.See(_rules);
                zone.Record(_motion.State, lessMotion, Dt);
            }
        }

        private CameraCues Cues()
        {
            ProgressData settings = _parts.Progress.Current;
            bool plaza = _rules.Phase == RunPhase.Plaza || (_rules.Phase == RunPhase.Result && HudPresenter.OnPlatform(_parts.Course, _motion.State));
            return new CameraCues
            {
                PlazaMiddleU = _plazaMiddleU,
                OnPlaza = plaza,
                Overhead = _parts.Klonk.Overhead(_motion.State),
                FromBehind = FromBehind(),
                CarriedAside = CarriedAside(),
                KnockOut01 = _rules.KnockOut.Camera01,
                Arrival01 = _rules.Arrival.Camera01,
                Prize01 = _rules.Finished ? 0f : _rules.Prize01,
                CalmCamera = settings.calmCamera,
                LessMotion = settings.lessMotion
            };
        }

        private bool FromBehind()
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                if (danger.ComesBehind(_motion.State))
                {
                    return true;
                }
            }

            return false;
        }

        private bool CarriedAside()
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                danger.Drift(_motion.State, out float vx, out _);
                if (vx != 0f)
                {
                    return true;
                }
            }

            return false;
        }

        // Tavi is in the hall already, on the key or above the drift: the crew takes its places and everything cuts to it.
        private void EnterHall()
        {
            RestartDangers();
            _parts.Progress.VisitHall();
            CutCamera();
            _parts.Crew.ViewYaw = _parts.View.Yaw;
            _parts.Crew.OpenHall(_spawn, _parts.Progress.Current.runNumber + 1);
            CutViews();
        }

        // Whoever changes the help option on the way gets it with the next zone. Those behind him keep their pace: they would stop where the
        // co-players still run, and wait for him for ever.
        private void TakeCalm(int zone)
        {
            bool calm = _parts.Progress.Current.calmDangers;
            bool changed = false;
            foreach (DangerClock danger in _parts.Dangers)
            {
                if (danger.Calm != calm && danger.Zone >= zone)
                {
                    danger.Calm = calm;
                    danger.TakeCalm();
                    changed = true;
                }
            }

            if (changed)
            {
                FillDanger();
            }
        }

        private void RestartDangers()
        {
            // The help option counts from here on, never in the middle of a zone.
            bool calm = _parts.Progress.Current.calmDangers;
            foreach (DangerClock danger in _parts.Dangers)
            {
                danger.Calm = calm;
                danger.Restart();
            }

            FillDanger();
        }

        private void CutViews()
        {
            CutCamera();
            _softness = 0f;
            _track.Cut(_motion.State);
            _parts.CrewView.Cut(_parts.Crew);
            _parts.KlonkView.Cut(_parts.Klonk);
            _parts.TyreView.Cut(_parts.Tyres, _motion.State);
            if (_parts.Finish != null)
            {
                _parts.RampView.Cut(_parts.RampTyres, _motion.State);
                _parts.Finish.Cut();
                _parts.CrewView.Guests.Cut();
            }

            foreach (ZoneView zone in _parts.ZoneViews)
            {
                zone.See(_parts.Crew);
                zone.See(_rules);
                zone.Cut(_motion.State);
            }

            _effects.Cut();
            _trails.Cut();
        }

        // Above the snow drift the camera stands as if Tavi were on the ground already; it does not drop with him.
        private void CutCamera()
        {
            RunnerState seen = _motion.State;
            if (_parts.Course.TryGround(seen.Feet.X, seen.Feet.Z, out GroundHit ground))
            {
                seen.Feet = new V3(seen.Feet.X, ground.Y, seen.Feet.Z);
            }

            _parts.View.Cut(seen, Cues());
        }

        private V3 PlaceOf(string spawn, out float yaw)
        {
            AreaData hall = _parts.Course.Data(AreaId.Hall);
            SpotData spot = Array.Find(hall.spawns, item => item.id == spawn);
            if (spot == null)
            {
                throw new ArgumentException("the hall has no spawn " + spawn, nameof(spawn));
            }

            // From S2 Tavi looks at his own training bay, from the others along the road.
            yaw = 0f;
            if (spawn == TrainSpawn)
            {
                SpotData bay = Array.Find(hall.bays, item => item.owner == "tavi");
                yaw = Mathf.Atan2(bay.at[0] - spot.at[0], bay.at[1] - spot.at[1]) * Mathf.Rad2Deg;
            }

            return new V3(spot.at[0], 0f, spot.at[1]);
        }

        private void Pause()
        {
            RunPhase phase = _rules.Phase;
            if (phase == RunPhase.Hall || phase == RunPhase.Zone || phase == RunPhase.Plaza || phase == RunPhase.PowderReturn)
            {
                _rules.Paused = true;
                _parts.Devices.Drop();
            }

            // On the free return of the Safety bar the run goes on by itself: whoever was called away finds it paused when he can run again.
            _pauseWaits = _rules.Returns;
        }

        private void Resume()
        {
            _rules.Paused = false;
            ForgetInput();
        }

        private void LeaveHome()
        {
            if (_rules.Phase == RunPhase.Home)
            {
                OpenHall(StartSpawn);
                ForgetInput();
            }
        }

        // HOME stands in the pause menu of the hall only: on the road the way out is Give up run.
        private void ToHome()
        {
            if (_rules.PhaseBelow == RunPhase.Hall)
            {
                OpenHome();
                _parts.Progress.FlushAsync();
            }
        }

        // The start button of the map. Zone 1 is free and begins in front of Gate 1 as Run again does; for another zone Tavi stands behind
        // the Go gate before it, and the fee is gone also when he is knocked out.
        private void StartAtZone(int zone)
        {
            if (_rules.PhaseBelow != RunPhase.Hall && _rules.PhaseBelow != RunPhase.Home)
            {
                return;
            }

            ProgressService progress = _parts.Progress;
            if (zone == 1)
            {
                TakeLevelOf(zone);
                OpenHall(RunSpawn);
                ForgetInput();
                return;
            }

            if (!HudPresenter.InThisVersion(_parts.Course, zone) || !StartRules.MayStartAt(progress.Current, zone, progress.PlayTest) ||
                !progress.StartRun(StartRules.Fee(zone, progress.PlayTest)))
            {
                return;
            }

            TakeLevelOf(zone);
            _spawn = RunSpawn;
            _rules.Paused = false;
            _motion.Place(_rules.StartAt(zone), 0f);
            _motion.BackStopZ = _rules.BackStopZ;
            RestartDangers();
            CutCamera();
            _parts.Crew.ViewYaw = _parts.View.Yaw;
            _parts.Crew.BeginRunAt(zone, progress.Current.runNumber, _motion.State);
            CutViews();
            ForgetInput();
        }

        // A play test meets every zone at the level that it is made for. In the real game the level is Tavi's own.
        private void TakeLevelOf(int zone)
        {
            if (_parts.Progress.PlayTest)
            {
                _parts.Progress.SetLevel(SpeedLadder.RecommendedLevel(zone));
            }
        }

        // What a thumb did during 3-2-1 or on a screen is over: at "go" only fingers that are still down count.
        private void ForgetInput()
        {
            _parts.Input.ConsumeLookDelta();
            if (!_parts.Input.JumpHeld)
            {
                _parts.Input.ConsumeJumpPressed();
            }
        }

        private void ToggleRing()
        {
            if (!HudPresenter.MayTrain(_rules.Phase))
            {
                return;
            }

            if (_motion.State.Mode == RunnerMode.Ring)
            {
                _motion.LeaveRing();
            }
            else if (_motion.EnterRing())
            {
                _parts.Sounds.Play(SoundBoard.Ring);
                _parts.Haptics.Play(HapticPulse.Light);
            }
        }

        // After a knock-out Tavi comes back through the snow; after a prize he simply stands in the hall.
        private void LeaveResult(string spawn, bool retry)
        {
            // After the finish of the game there is one way only, to the hall.
            if (_rules.Phase != RunPhase.Result || (_rules.Finished && spawn != StartSpawn))
            {
                return;
            }

            _parts.Interface.HideResult();
            if (!retry || _rules.WasBanked)
            {
                OpenHall(spawn);
                return;
            }

            ProgressData settings = _parts.Progress.Current;
            _spawn = spawn;
            _waitsForCut = true;
            _rules.Arrive(PlaceOf(spawn, out float yaw), yaw, settings.lessMotion || settings.calmCamera);
        }

        private void GiveUp()
        {
            _rules.Paused = false;
            if (!_rules.GiveUp())
            {
                return;
            }

            _parts.Progress.EndRun(0, _rules.ClearedZone, _rules.ZoneTimes);
            _parts.Crew.EndRun(false);
            OpenHall(StartSpawn);
        }

        private void FollowSettings(bool always)
        {
            ProgressData settings = _parts.Progress.Current;
            if (always || settings.lessMotion != _lessMotion)
            {
                _lessMotion = settings.lessMotion;
                _parts.Floor.LessMotion = _lessMotion;
                _parts.Snow.LessMotion = _lessMotion;
            }

            if (always || settings.clearDangers != _parts.Floor.ClearDangers)
            {
                _parts.Floor.ClearDangers = settings.clearDangers;
                _parts.KlonkView.ClearDangers = settings.clearDangers;
                _parts.TyreView.Marks.ClearDangers = settings.clearDangers;
                if (_parts.RampView != null)
                {
                    _parts.RampView.Marks.ClearDangers = settings.clearDangers;
                }

                foreach (ZoneView zone in _parts.ZoneViews)
                {
                    zone.ClearDangers = settings.clearDangers;
                }
            }

            if (always || settings.softSnow != _softSnow)
            {
                _softSnow = settings.softSnow;
                _parts.SnowNumbers.ActiveSet = _softSnow ? SnowTuning.SoftSet : SnowTuning.DefaultSet;
                _parts.Snow.Restart();
            }
        }
    }
}
