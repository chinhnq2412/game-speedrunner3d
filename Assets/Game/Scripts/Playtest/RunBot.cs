using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using GameFactory.Core;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// The automatic player of UNITY_PLAN.md section 9.3. It takes the place of the fingers in the input hub, presses the same buttons as
    /// the interface, and plays the whole build once: train, fall on purpose, be knocked out, bank four times, buy a pair of
    /// sneakers, pass all four boxes of the yard, climb Tumble Hill between the tyres, pass Gust Alley and bank behind it, save and load. It
    /// never moves the runner itself. It writes down what it saw.
    /// </summary>
    /// <remarks>
    /// One object, kept over the reload of the scene. The script needs the game clock only: with Time.captureFramerate = 60 it plays as
    /// fast as the computer draws, and always the same.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class RunBot : MonoBehaviour, IStepProgram
    {
        /// <summary>Most seconds until the first level in the Spin Ring (test V1).</summary>
        public const float FirstLevelWithin = 8f;

        private const int RowEvery = 30, PressEvery = 6;
        private const float LoadLimit = 60f, StandstillLimit = 60f;
        private const float WalkLimit = 12f;
        private const float PanelLimit = 3f;
        private const float RingRadius = 3f;

        // The last run goes through nine zones with every wait on the way, about four minutes.
        private const float RunLimit = 320f;

        // A result has slid in and counted up its medals 0.9 s after it opens.
        private const float PanelAtRest = 1f;
        private const int Pair = 2;
        private const int Banks = 4;

        // Eleven rows come towards a runner of level 8 on his way up; a quicker one meets fewer.
        private const int FewestRows = 6;

        private readonly ScriptedInputSource _input = new ScriptedInputSource();
        private RunSession _session;
        private PlayerInputHub _hub;
        private RunPilot _pilot;
        private bool _steers;
        private RunEvents _seen;
        private bool _landed;
        private int _landedIn;
        private readonly HashSet<int> _rowsPassed = new HashSet<int>();
        private float _closestLanding = float.MaxValue;
        private float _before;
        private float _steppedAt;
        private int _panels;

        /// <summary>One moment of a run at which a picture is taken.</summary>
        private sealed class Moment
        {
            public string Name;
            public Func<bool> When;
        }

        /// <summary>Raised at a marked moment, between two frames of the game. The name is that of the picture.</summary>
        public event Action<string> Marked;

        /// <summary>What it saw.</summary>
        public BotTimeline Timeline { get; } = new BotTimeline();

        /// <summary>Whether the script has ended, well or not.</summary>
        public bool Done { get; private set; }

        /// <summary>The session of the loaded scene.</summary>
        public RunSession Session => _session;

        // Seconds of play over both sessions: the second one counts its steps from 0 again.
        private float Now => _before + (_session != null ? _session.Step * Time.fixedDeltaTime : 0f);

        private float Speed => Mathf.Sqrt(_session.Tavi.Velocity.X * _session.Tavi.Velocity.X + _session.Tavi.Velocity.Z * _session.Tavi.Velocity.Z);

        /// <summary>Starts a script. The scene has to be loaded, best with an empty save.</summary>
        /// <param name="whole">True for the whole script; false for its first minute only: hall, zone 1 without a fault, bank.</param>
        /// <returns>The bot; ask <see cref="Done"/> each frame.</returns>
        public static RunBot Play(bool whole = true)
        {
            var host = new GameObject("Automatic Player");
            DontDestroyOnLoad(host);
            var bot = host.AddComponent<RunBot>();
            bot.StartCoroutine(SafeRoutine.Of(whole ? bot.Script() : bot.FirstMinute(), bot.Finish));
            return bot;
        }

        /// <inheritdoc/>
        public void BeforeStep(ScriptedInputSource input, int step)
        {
            if (!_steers || _session == null || !_session.IsRunning)
            {
                input.Move = Vector2.zero;
                input.JumpHeld = false;
                return;
            }

            RunnerInput wish = _pilot.Next(_session.Tavi, _session.Danger, Time.fixedDeltaTime);
            RunPilot.ToStick(wish.MoveX, wish.MoveZ, _session.ViewYaw, out float x, out float y);
            input.Move = new Vector2(x, y);
            if (wish.JumpPressed)
            {
                input.PressJump();
            }
            else
            {
                input.JumpHeld = wish.JumpHeld;
            }
        }

        private IEnumerator Script()
        {
            yield return Train();
            yield return FirstRun();
            for (int i = 1; i <= Banks; i++)
            {
                int before = _session.Progress.Current.medals;
                yield return Press(i == 1 ? ScreenFinger.TryAgain : ScreenFinger.RunAgain, () => _session.Phase != RunPhase.Result);
                if (i == 1)
                {
                    yield return Wait(0.32f);
                    Mark("arrival");
                }

                yield return Until(() => _session.Phase == RunPhase.Hall, PanelLimit, "arrival " + i);
                yield return Bank(i, before);
            }

            yield return Buy();
            yield return LastRun();
            yield return Reload();
        }

        private IEnumerator FirstMinute()
        {
            yield return Train();
            yield return Bank(1, _session.Progress.Current.medals);
        }

        // The hall as it is found, then the first level in the Spin Ring.
        private IEnumerator Train()
        {
            yield return Attach();
            Timeline.stepsPerSecond = 1f / Time.fixedDeltaTime;
            yield return Wait(2f);
            Mark("hall-s0");
            float from = Now;
            yield return Press(ScreenFinger.SpinRing, () => _session.Tavi.Mode == RunnerMode.Ring);
            yield return Until(() => _session.Progress.Current.level >= 1, 2f * FirstLevelWithin, "the first level in the Spin Ring");
            Check("level 1 in under 8 s in the Spin Ring", Now - from < FirstLevelWithin, Number(Now - from) + " s");
            Mark("ring");
            yield return Press(ScreenFinger.SpinRing, () => _session.Tavi.Mode == RunnerMode.Run);
        }

        // Falls at gap 2, goes on at the plaza, and is hit in box B because it runs straight ahead.
        private IEnumerator FirstRun()
        {
            Plan(2, false, YardPlan.Straight);
            float knockedAt = -1f;
            yield return Run("first run",
                When("zone1-run-up", () => In(AreaId.Zone1) && _session.Tavi.M >= 23f),
                When("zone1-gap1", () => In(AreaId.Zone1) && _session.Tavi.Mode == RunnerMode.Air && _session.Tavi.M > 30f),
                When("fall", () => _session.Phase == RunPhase.PowderReturn && _session.Tavi.Feet.Y < -1.2f),
                When("fall-return", () => (_seen & RunEvents.BackOnDeck) != 0),
                When("zone1-islands", () => In(AreaId.Zone1) && _session.Tavi.M >= 100f),
                When("plaza-choice", () => In(AreaId.Plaza1) && _session.Tavi.M >= 7f),
                When("yard-demo-ring", () => In(AreaId.Zone2) && LandsWithin(0.4f)),
                When("yard-demo-landing", () => In(AreaId.Zone2) && _session.Danger.BootDown),
                When("yard-ring", () => In(AreaId.Zone2) && _session.Tavi.M > 34f && LandsWithin(0.4f)),
                When("knock-out-500ms", () =>
                {
                    knockedAt = knockedAt < 0f && _session.Tavi.Mode == RunnerMode.KnockedOut ? Now : knockedAt;
                    return knockedAt >= 0f && Now - knockedAt >= 0.5f;
                }));
            Check("fell once at gap 2", Timeline.falls == 1, Timeline.falls + " falls");
            Check("knocked out by the boot in box B", Timeline.knockOuts == 1 && _session.Rules.Cause == HitCause.Boot && _session.Tavi.Area == AreaId.Zone2 && _session.Tavi.M > 40f,
                Timeline.knockOuts + " knock-outs, cause " + _session.Rules.Cause + ", m " + Number(_session.Tavi.M));
            yield return Wait(PanelAtRest);
            Mark("fail-panel");
        }

        // Runs zone 1 without a fault and takes the prize.
        private IEnumerator Bank(int number, int before)
        {
            Plan(0, true, YardPlan.Straight);
            yield return number == 1
                ? Run("bank 1", When("plaza-arch", () => In(AreaId.Plaza1) && _session.Tavi.M >= 1f), When("plaza-bank", () => In(AreaId.Plaza1) && _session.Rules.Dwell01 > 0.5f))
                : Run("bank " + number);
            int won = _session.Progress.Current.medals - before;
            Check("bank " + number + " pays 1 Medal", won == 1, won + " Medals");
            if (number == 1)
            {
                yield return Wait(PanelAtRest);
                Mark("bank-panel");
            }
        }

        private IEnumerator Buy()
        {
            yield return Press(ScreenFinger.ToHall, () => _session.Phase == RunPhase.Hall);
            SpotData stand = _session.Course.Data(AreaId.Hall).stands[Pair - 1];
            _pilot.Goal = new V3(stand.at[0] - 1.7f, 0f, stand.at[1]);
            _steers = true;
            yield return Until(() => Distance(_session.Tavi.Feet, _pilot.Goal.Value) < 0.3f, WalkLimit, "the walk to stand " + Pair);
            _steers = false;
            yield return Wait(0.4f);
            Mark("gear-panel");
            int before = _session.Progress.Current.medals;
            yield return Press(ScreenFinger.Get, () => _session.Progress.Current.sneakers == Pair);
            yield return Wait(0.2f);
            ProgressData now = _session.Progress.Current;
            Check("pair 2 bought for 4 Medals", now.sneakers == Pair && before - now.medals == Banks, "pair " + now.sneakers + ", paid " + (before - now.medals));
            _pilot.Goal = null;
        }

        private bool PressIs(int pair, PressStep step)
        {
            return PressClock.PhaseOf(_session.Course.Data(AreaId.Zone5).press, _session.Danger.PressTime, pair).Step == step;
        }

        // Stops in the boxes B, C and D until the ring has locked and runs out through each mouth, goes on up Tumble Hill between the tyres,
        // passes Gust Alley, Press Hall, Belt Town, Fade Bridge and Swing Yard, and banks before the shut gate behind the last zone.
        private IEnumerator LastRun()
        {
            // The last zone of all needs a higher level than he has by then: the plaza before it is the end of this run.
            int zone = Mathf.Min(_session.Course.LastZone, Road.ZoneCount - 1);
            AreaId end = Road.Behind(zone);
            BoxData[] boxes = _session.Course.Data(AreaId.Zone2).boxes;
            ShelterData shelter = _session.Course.Data(AreaId.Zone3).shelters[1];
            int before = _session.Progress.Current.medals;
            _closestLanding = float.MaxValue;
            _landedIn = 0;
            _rowsPassed.Clear();
            Plan(0, true, YardPlan.StopAndPass);
            _pilot.BanksFrom = end;
            yield return Run("last run",
                When("yard-stop", () => WaitsIn(boxes[1])),
                When("yard-spring", () => In(AreaId.Zone2) && _session.Tavi.M > boxes[1].fence && _session.Klonk.Stage == KlonkStage.SpringBack && LandsWithin(0.6f)),
                When("yard-box-c", () => WaitsIn(boxes[2])),
                When("yard-box-d", () => WaitsIn(boxes[3])),
                When("yard-arch", () => In(AreaId.Zone2) && _session.Tavi.M > boxes[3].fence + 1f),
                When("plaza2-choice", () => In(AreaId.Plaza2) && _session.Tavi.M >= 3f),
                When("hill-foot", () => In(AreaId.Zone3) && _session.Tavi.M >= 3f),
                When("hill-tyre", TyreBeside),
                When("hill-shelter", () => In(AreaId.Zone3) && _session.Tavi.M >= shelter.m - 10f),
                When("hill-crest", () => In(AreaId.Zone3) && _session.Tavi.M >= 130f),
                When("plaza3-choice", () => In(AreaId.Plaza3) && _session.Tavi.M >= 3f),
                When("alley-start", () => In(AreaId.Zone4) && _session.Tavi.M >= 1f),
                When("alley-gust", () => In(AreaId.Zone4) && _session.Tavi.M > 34f && _session.Danger.Wind.Blows && _session.Danger.Wind.EndsIn < 0.8f),
                When("alley-calm", () => In(AreaId.Zone4) && _session.Tavi.M > 60f && !_session.Danger.Wind.Blows && _session.Danger.Wind.NextIn < 1.3f),
                When("alley-end", () => In(AreaId.Zone4) && _session.Tavi.M >= 170f),
                When("hall-shutter", () => _session.Danger.Presses && PressIs(0, PressStep.Shake) && _session.Danger.PressTime < 3.0),
                When("hall-warns", () => In(AreaId.Zone5) && _session.Tavi.M > 24f && _session.Tavi.M < 36f && PressIs(1, PressStep.Shake)),
                When("hall-down", () => In(AreaId.Zone5) && _session.Tavi.M > 24f && _session.Tavi.M < 36f && PressIs(1, PressStep.Down)),
                When("hall-under", () => In(AreaId.Zone5) && _session.Tavi.M > 45f),
                When("hall-end", () => In(AreaId.Zone5) && _session.Tavi.M >= 190f),
                When("town-start", () => In(AreaId.Zone6) && _session.Tavi.M >= 1f),
                When("town-hop", () => In(AreaId.Zone6) && _session.Tavi.M > 62f && _session.Tavi.Mode == RunnerMode.Air),
                When("town-belts", () => In(AreaId.Zone6) && _session.Tavi.M > 84f),
                When("town-end", () => In(AreaId.Zone6) && _session.Tavi.M >= 212f),
                When("bridge-start", () => In(AreaId.Zone7) && _session.Tavi.M >= 13f),
                When("bridge-bend", () => In(AreaId.Zone7) && _session.Tavi.M >= 58f),
                When("bridge-island", () => In(AreaId.Zone7) && _session.Tavi.M >= 134f),
                When("bridge-hole", () => In(AreaId.Zone7) && _session.Tavi.M >= 206f),
                When("swing-start", () => In(AreaId.Zone8) && _session.Tavi.M >= 2f),
                When("swing-rest", () => In(AreaId.Zone8) && _session.Tavi.M >= 42f),
                When("swing-through", () => In(AreaId.Zone8) && _session.Tavi.M >= 60f),
                When("swing-end", () => In(AreaId.Zone8) && _session.Tavi.M >= 204f),
                When("last-shut-gate", () => In(end) && _session.Tavi.M >= 3f),
                When("last-bank", () => In(end) && _session.Rules.Dwell01 > 0.5f));
            Check("Klonk landed in the boxes B, C and D", (_landedIn & 0b1110) == 0b1110, "boxes " + Convert.ToString(_landedIn, 2));
            Check("outside the ring at every landing", _closestLanding > RingRadius && Timeline.knockOuts == 1, Number(_closestLanding) + " m from the nearest boot");
            Check("rows of tyres rolled past Tavi", _rowsPassed.Count >= FewestRows, _rowsPassed.Count + " rows");
            int won = _session.Progress.Current.medals - before;
            Check("the last plaza pays the prize of zone " + zone, In(end) && won == GearTable.Prize(zone) && _session.Result.Banked && !_session.Result.AtFence, won + " Medals in " + _session.Tavi.Area);
            yield return Wait(PanelAtRest);
            Mark("last-panel");
        }

        // A tyre comes down the lane beside him, a few metres ahead, as in picture 08.
        private bool TyreBeside()
        {
            RunnerState tavi = _session.Tavi;
            if (!In(AreaId.Zone3) || tavi.M < 15f)
            {
                return false;
            }

            foreach (TyreBody tyre in _session.Tyres.Bodies)
            {
                float ahead = tyre.M - tavi.M;
                float beside = Mathf.Abs(tyre.U - tavi.U);
                if (tyre.Stage == TyreStage.Rolling && ahead > 6f && ahead < 10f && beside > 3f && beside < 7f)
                {
                    return true;
                }
            }

            return false;
        }

        private IEnumerator Reload()
        {
            yield return Press(ScreenFinger.ToHall, () => _session.Phase == RunPhase.Hall);
            Task written = _session.Progress.FlushAsync();
            yield return Until(() => written.IsCompleted, PanelLimit, "writing the save");
            ProgressData before = _session.Progress.Current;
            Detach();
            string scene = SceneManager.GetActiveScene().path;
            AsyncOperation load = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Single);
            while (load != null && !load.isDone)
            {
                yield return null;
            }

            yield return Attach();
            ProgressData after = _session.Progress.Current;
            Check("saved and loaded the same", after.level == before.level && Math.Abs(after.sparks - before.sparks) < 1e-6 && after.medals == before.medals && after.sneakers == before.sneakers,
                "level " + before.level + " " + after.level + ", sparks " + Number((float)before.sparks) + " " + Number((float)after.sparks) + ", Medals " + before.medals + " " + after.medals +
                ", pair " + before.sneakers + " " + after.sneakers);
        }

        private IEnumerator Attach()
        {
            float limit = Time.realtimeSinceStartup + LoadLimit;
            while (true)
            {
                ServiceRegistry services = KitBootstrapper.CurrentServices;
                if (services != null && services.TryResolve(out _session) && services.TryResolve(out _hub) && _session.IsRunning)
                {
                    break;
                }

                if (Time.realtimeSinceStartup > limit)
                {
                    Fail("the game did not start within " + LoadLimit + " s");
                }

                yield return null;
            }

            _pilot = new RunPilot(_session.Course, _session.Clocks, () => _session.Motion.Level);
            _input.Program = this;
            _input.Drop();
            _hub.SetOverride(_input);
            _session.Stepped += OnStepped;
            _steppedAt = Time.realtimeSinceStartup;
            _panels = _session.Panels;

            // The game opens with the title screen, on which no step runs.
            yield return Press(ScreenFinger.Run, () => _session.Phase != RunPhase.Home);
        }

        private void Detach()
        {
            _steers = false;
            if (_session != null)
            {
                _session.Stepped -= OnStepped;
                _before = Now;
            }

            _session = null;
        }

        private void Plan(int fallAtGap, bool banks, YardPlan yard)
        {
            _pilot.Goal = null;
            _pilot.FallAtGap = fallAtGap;
            _pilot.Banks = banks;
            _pilot.Yard = yard;
            _pilot.Begin();
        }

        private IEnumerator Run(string title, params Moment[] moments)
        {
            Note(title, null);
            _seen = RunEvents.None;
            _panels = _session.Panels;
            _steers = true;
            var taken = new bool[moments.Length];
            float limit = Now + RunLimit;
            while (_session.Panels == _panels)
            {
                for (int next = 0; next < moments.Length; next++)
                {
                    if (!taken[next] && moments[next].When())
                    {
                        taken[next] = true;
                        Mark(moments[next].Name);
                    }
                }

                if (Now > limit)
                {
                    Fail(title + " did not end within " + RunLimit + " s: " + Place());
                }

                StillSteps();
                yield return null;
            }

            _steers = false;
            for (int i = 0; i < moments.Length; i++)
            {
                if (!taken[i])
                {
                    Check("moment " + moments[i].Name + " came", false, "never in the " + title);
                }
            }
        }

        private IEnumerator Wait(float seconds)
        {
            float until = Now + seconds;
            while (Now < until)
            {
                StillSteps();
                yield return null;
            }
        }

        private IEnumerator Until(Func<bool> holds, float seconds, string what)
        {
            float limit = Now + seconds;
            while (!holds())
            {
                if (Now > limit)
                {
                    Fail(what + " did not come within " + Number(seconds) + " s: " + Place());
                }

                StillSteps();
                yield return null;
            }
        }

        // All limits above count steps of the game; only a clock on the wall catches a game that stands still.
        private void StillSteps()
        {
            if (Time.realtimeSinceStartup - _steppedAt > StandstillLimit)
            {
                Fail("the game made no step for " + StandstillLimit + " s: " + Place());
            }
        }

        private void OnStepped()
        {
            RunEvents events = _session.Events;
            _steppedAt = Time.realtimeSinceStartup;
            _seen |= events;
            // While a knock-out holds the picture the boot lands in every step; it is one landing.
            bool lands = _session.Klonk.LandedNow;
            if (lands && !_landed)
            {
                float away = Distance(_session.Tavi.Feet, _session.Danger.Boot);
                _closestLanding = Mathf.Min(_closestLanding, away);
                _landedIn |= 1 << _session.Klonk.Box;
                Note("boot lands", null).fromBoot = away;
            }

            _landed = lands;
            if (In(AreaId.Zone3))
            {
                foreach (TyreBody tyre in _session.Tyres.Bodies)
                {
                    if (tyre.Stage == TyreStage.Rolling && tyre.M < _session.Tavi.M)
                    {
                        _rowsPassed.Add(tyre.Row);
                    }
                }
            }

            if ((events & RunEvents.ZoneEntered) != 0)
            {
                TrainFor(_session.Rules.NextZone);
            }

            if (events != RunEvents.None)
            {
                bool hit = (events & RunEvents.KnockedOut) != 0;
                Timeline.knockOuts += hit ? 1 : 0;
                Timeline.falls += (events & RunEvents.Fell) != 0 ? 1 : 0;
                Timeline.medalsWon += (events & RunEvents.RunEnded) != 0 ? _session.Rules.Payout : 0;
                Note(events.ToString(), hit ? _session.Rules.Cause.ToString() : null);
            }

            if (_session.Step % RowEvery == 0)
            {
                AddRow();
            }
        }

        // By the later zones a player has trained for many runs. This one plays a single run through all of them, so it gets the level that
        // the zone is made for as it enters it, when its own is below the floor of the zone.
        private void TrainFor(int zone)
        {
            if (_session.Progress.Current.level < SpeedLadder.FloorLevel(zone))
            {
                ((ProgressService)_session.Progress).SetLevel(SpeedLadder.RecommendedLevel(zone));
                Note("trained for zone " + zone, null);
            }
        }

        private void AddRow()
        {
            RunnerState tavi = _session.Tavi;
            var row = new BotRow { t = Now, m = tavi.M, u = tavi.U, speed = Speed, area = tavi.Area.ToString(), mode = tavi.Mode.ToString(), level = _session.Progress.Current.level };
            foreach (CrewView mate in _session.Crew.Crew)
            {
                if (mate.Drawn)
                {
                    RunnerState state = mate.State;
                    row.crew.Add(new BotMate
                    {
                        id = mate.Id, area = state.Area.ToString(), mode = state.Mode.ToString(), m = state.M, u = state.U,
                        speed = Mathf.Sqrt(state.Velocity.X * state.Velocity.X + state.Velocity.Z * state.Velocity.Z)
                    });
                }
            }

            Timeline.rows.Add(row);
        }

        private BotEvent Note(string name, string cause)
        {
            RunnerState tavi = _session.Tavi;
            ProgressData progress = _session.Progress.Current;
            var note = new BotEvent { t = Now, name = name, cause = cause ?? string.Empty, area = tavi.Area.ToString(), m = tavi.M, u = tavi.U, speed = Speed, level = progress.level, medals = progress.medals };
            Timeline.events.Add(note);
            return note;
        }

        private void Mark(string name)
        {
            Note("picture " + name, null);
            Marked?.Invoke(name);
        }

        // Presses a button of the interface until the game has answered: for the first 0.4 s of a panel it takes no taps.
        private IEnumerator Press(string button, Func<bool> answered)
        {
            string name = button.Substring(button.LastIndexOf('/') + 1);
            float limit = Now + PanelLimit;
            for (int frame = 0; !answered(); frame++)
            {
                if (Now > limit)
                {
                    Fail("the button " + name + " did nothing within " + Number(PanelLimit) + " s: " + Place());
                }

                if (frame % PressEvery == 0 && ScreenFinger.Press(button) && answered())
                {
                    break;
                }

                StillSteps();
                yield return null;
            }

            Note("button " + name, null);
        }

        private void Check(string name, bool holds, string found)
        {
            Timeline.Check(name, holds, found);
        }

        private static void Fail(string why)
        {
            throw new InvalidOperationException(why);
        }

        private void Finish(Exception error)
        {
            Timeline.fault = error != null ? error.Message : string.Empty;
            Timeline.seconds = Now;
            Timeline.passed = error == null && Timeline.checks.Count > 0 && Timeline.checks.TrueForAll(check => check.holds);
            Detach();
            Done = true;
        }

        private bool In(AreaId area)
        {
            return _session.Tavi.Area == area;
        }

        private bool LandsWithin(float seconds)
        {
            DangerView danger = _session.Danger;
            return danger.RingLocked && danger.Marks != null && danger.Marks.Count > 0 && danger.Marks[0].TimeLeft < seconds * DangerClock.PaceOf(danger);
        }

        // Where the pilot waits in a box, and the boot is on its way to him.
        private bool WaitsIn(BoxData box)
        {
            return In(AreaId.Zone2) && _session.Tavi.M > box.line + RunPilot.StopPastLine - 1f && _session.Tavi.M < box.fence && LandsWithin(0.7f) && InTheRing();
        }

        // The ring of an aimed hop has locked around him, not one of Klonk's own landings.
        private bool InTheRing()
        {
            MarkArea ring = _session.Danger.Marks[0];
            return Distance(_session.Tavi.Feet, _session.Course.ToWorld(ring.Area, ring.M, ring.U)) < RingRadius;
        }

        private string Place()
        {
            return _session == null ? "no session" : _session.Phase + " in " + _session.Tavi.Area + " m " + Number(_session.Tavi.M) + " u " + Number(_session.Tavi.U) + " " + _session.Tavi.Mode;
        }

        private static Moment When(string name, Func<bool> when)
        {
            return new Moment { Name = name, When = when };
        }

        private static float Distance(V3 a, V3 b)
        {
            return Mathf.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
        }

        private static string Number(float value)
        {
            return value.ToString("0.00", CultureInfo.InvariantCulture);
        }

        private void OnDestroy()
        {
            Detach();
        }
    }
}
