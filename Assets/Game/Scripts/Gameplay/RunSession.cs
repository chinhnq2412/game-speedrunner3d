using System;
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

        private static readonly string[] Languages = { "en", "vi" };

        private readonly KnockOutTimeline _ghostFall = new KnockOutTimeline();
        private SessionParts _parts;
        private RunnerMotion _motion;
        private RunnerMotion _ghost;
        private RunRules _rules;
        private SessionEffects _effects;
        private HudPresenter _hud;
        private RunnerTrack _track;
        private DangerView _danger;
        private string _spawn = StartSpawn;
        private float _softness;
        private float _plazaMiddleU;
        private bool _klonkRests;
        private bool _waitsForCut;
        private bool _lessMotion;
        private bool _softSnow;

        /// <summary>Raised at the end of every fixed step, after everything has moved.</summary>
        public event Action Stepped;

        /// <summary>Gets or sets whether a test calls <see cref="Advance"/> and <see cref="Present"/> instead of the engine.</summary>
        public bool Manual { get; set; }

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
            _hud = new HudPresenter(parts, _rules, _motion);
            AreaData plaza = parts.Course.Data(AreaId.Plaza1);
            _plazaMiddleU = 0.5f * (plaza.bank.u + plaza.go.u);
            parts.Interface.Command += Command;
            _motion.Place(PlaceOf(StartSpawn, out float yaw), yaw);
            FillDanger();
            CutViews();
        }

        /// <summary>Begins to play, when the saved game is there.</summary>
        public void Begin()
        {
            FollowSettings(true);
            IsRunning = true;
            OpenHall(StartSpawn);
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
            }
        }

        /// <summary>Runs one fixed step. The engine calls it unless <see cref="Manual"/> is set.</summary>
        public void Advance()
        {
            if (!IsRunning || _rules.Paused)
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
                _parts.Crew.Tick(_motion.State, _danger, Dt);
            }

            RunnerState judged = _motion.State;
            _rules.DangerPoint = _danger.Boot;
            _rules.Tick(judged, HitOf(judged), Dt);
            _rules.Drive(_motion, Dt);
            Answer(judged);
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
            float share = Manual || _rules.Paused ? 1f : Mathf.Clamp01((Time.time - Time.fixedTime) / Dt);
            float moving = _rules.Paused || _rules.KnockOut.Holding ? 0f : dt;
            RunnerLook look = _track.Look(share, SpeedLadder.TopSpeed(_motion.Level));
            Vector3 feet = look.Feet;
            _parts.Shades.Begin();
            _parts.TaviView.Present(look, _rules, _parts.View.Eye, moving);
            if (!_rules.Arrival.DriftShown)
            {
                look.AddShade(_parts.Shades, _parts.Course);
            }

            _parts.View.Present(share, feet, moving);
            V3 eye = _parts.View.Eye;
            _parts.CrewView.Present(_parts.Crew, share, eye, _parts.Shades, _parts.Course, moving);
            _parts.Shades.Show();
            _parts.KlonkView.Present(share, moving, eye);
            _parts.Areas.Present(feet.z, eye.Z, _softness);
            _parts.View.SeeUntil(_parts.Areas.FogEnd);
            _parts.Floor.Present(new V3(feet.x, feet.y, feet.z), look.Speed);
            _parts.Snow.Present(eye, moving);
            if (IsRunning)
            {
                // The interface stays hidden until it is shown once: no number of a new game flashes up before the saved one.
                _hud.Show(feet, _danger);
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
            if (_softSnow && _parts.SnowNumbers != null)
            {
                // The asset is shared: it keeps the set of the design.
                _parts.SnowNumbers.ActiveSet = SnowTuning.DefaultSet;
            }
        }

        // Fingers count only while Tavi has control. What was pressed before is forgotten, so nothing happens later by surprise.
        private RunnerInput ReadInput(RunPhase phase, ProgressData settings)
        {
            _parts.Input.BeforeStep(Step);
            Vector2 turned = _parts.Input.ConsumeLookDelta();
            bool jump = _parts.Input.ConsumeJumpPressed();
            bool free = phase == RunPhase.Hall || phase == RunPhase.Zone || phase == RunPhase.Plaza;
            if (turned != Vector2.zero && (free || phase == RunPhase.PowderReturn))
            {
                _parts.View.Drag(turned, settings.cameraSpeed);
            }

            if (!free)
            {
                return default;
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
            if (phase != RunPhase.KnockOut && (phase != RunPhase.Result || _rules.WasBanked))
            {
                return false;
            }

            KlonkStage stage = _parts.Klonk.Stage;
            return stage == KlonkStage.Waiting || stage == KlonkStage.Walking || (stage == KlonkStage.Stuck && _danger.FreeIn <= 1.5f * Dt);
        }

        private HitCause HitOf(in RunnerState tavi)
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                if (danger.Hits(tavi))
                {
                    return danger is KlonkClock ? HitCause.Boot : HitCause.Tyre;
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

            if ((events & RunEvents.KnockedOut) != 0)
            {
                _parts.View.KnockOut(judged.Feet, RestingPlace(judged), _rules.DangerPoint);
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

            if ((_rules.TimelineEvents & TimelineEvents.Cut) != 0)
            {
                _waitsForCut = false;
                EnterHall();
            }
        }

        // Plays the tumble once on a runner that nobody sees, so that the camera knows from the start where Tavi will lie.
        private V3 RestingPlace(in RunnerState hit)
        {
            _ghost.Place(hit.Feet, hit.Yaw);
            _ghostFall.Begin(hit, _rules.DangerPoint);
            while (_ghostFall.Tumble01 < 1f)
            {
                _ghostFall.Drive(_ghost, _parts.Course, Dt);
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
            }

            _track.Record(_motion.State, _effects.Steps, _motion.StepFraction, _motion.RingTime, Dt);
            if (holding)
            {
                _parts.CrewView.Hold();
                _parts.KlonkView.Hold();
                return;
            }

            _parts.CrewView.Record(_parts.Crew, Dt);
            _parts.KlonkView.Record(_parts.Klonk, _danger, _motion.State, _klonkRests, lessMotion, Dt);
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
                KnockOut01 = _rules.KnockOut.Camera01,
                Arrival01 = _rules.Arrival.Camera01,
                Prize01 = _rules.Prize01,
                CalmCamera = settings.calmCamera,
                LessMotion = settings.lessMotion
            };
        }

        // Tavi is in the hall already, on the key or above the drift: the crew takes its places and everything cuts to it.
        private void EnterHall()
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                danger.Restart();
            }

            FillDanger();
            _parts.Progress.VisitHall();
            CutCamera();
            _parts.Crew.ViewYaw = _parts.View.Yaw;
            _parts.Crew.OpenHall(_spawn, _parts.Progress.Current.runNumber + 1);
            CutViews();
        }

        private void CutViews()
        {
            CutCamera();
            _softness = 0f;
            _track.Cut(_motion.State);
            _parts.CrewView.Cut(_parts.Crew);
            _parts.KlonkView.Cut(_parts.Klonk);
            _effects.Cut();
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
        }

        // What a thumb did during 3-2-1 is over: at "go" only fingers that are still down count.
        private void Resume()
        {
            _rules.Paused = false;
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
            }
        }

        // After a knock-out Tavi comes back through the snow; after a prize he simply stands in the hall.
        private void LeaveResult(string spawn, bool retry)
        {
            if (_rules.Phase != RunPhase.Result)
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

            if (always || settings.softSnow != _softSnow)
            {
                _softSnow = settings.softSnow;
                _parts.SnowNumbers.ActiveSet = _softSnow ? SnowTuning.SoftSet : SnowTuning.DefaultSet;
                _parts.Snow.Restart();
            }
        }
    }
}
