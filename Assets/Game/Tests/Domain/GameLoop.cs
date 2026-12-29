using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The whole game without pictures: Tavi, dangers, crew, rules and the saved game in the fixed-step order of UNITY_PLAN.md 3.3.
    /// The tests and the crew report play with it.
    /// </summary>
    public sealed class GameLoop
    {
        /// <summary>Length of a fixed step in seconds.</summary>
        public const float Step = 1f / 60f;

        private readonly CameraRules _camera = new CameraRules();
        private readonly List<DangerClock> _dangers = new List<DangerClock>();
        private DangerView _danger;

        /// <summary>Creates a game in the hall.</summary>
        /// <param name="progress">The saved game; it is used, not copied.</param>
        /// <param name="course">The course; null for the one of this build.</param>
        public GameLoop(ProgressData progress, CourseMap course = null)
        {
            // A road that falls away is asked for by one game only.
            Progress = progress;
            Course = course?.Copy() ?? new CourseMap(AreaReader.AllAreas());
            Tavi = new RunnerMotion(RunnerMotion.MakeNumbers(), Course, () => Progress.level) { Bodies = _dangers };
            Tavi.Stepped += CountStep;
            Klonk = new KlonkClock(Course.Data(AreaId.Zone2), Course);
            _dangers.Add(Klonk);
            Tyres = new TyreClock(Course.Data(AreaId.Zone3), Course);
            _dangers.Add(Tyres);
            if (Course.Data(AreaId.Zone4) != null)
            {
                Wind = new WindClock(Course.Data(AreaId.Zone4), Course);
                _dangers.Add(Wind);
            }

            if (Course.Data(AreaId.Zone5) != null)
            {
                Press = new PressClock(Course.Data(AreaId.Zone5), Course);
                _dangers.Add(Press);
            }

            if (Course.Data(AreaId.Zone6) != null)
            {
                Belts = new BeltClock(Course.Data(AreaId.Zone6), Course);
                _dangers.Add(Belts);
            }

            if (Course.Data(AreaId.Zone7) != null)
            {
                Fade = new FadeClock(Course.Data(AreaId.Zone7), Course);
                _dangers.Add(Fade);
            }

            if (Course.Data(AreaId.Zone8) != null)
            {
                Swing = new SwingClock(Course.Data(AreaId.Zone8), Course);
                _dangers.Add(Swing);
            }

            if (Course.Data(AreaId.Zone9) != null)
            {
                _dangers.AddRange(DangerClocks.OfZone(Course, Road.ZoneCount));
            }

            Rules = new RunRules(Course);
            Crew = new CrewDirector(AreaReader.ReadFile<CrewData>("Crew/crew.json"), Course, () => Progress, _dangers);
            Crew.Placed += placement => Placements.Add(placement);
        }

        /// <summary>Gets the saved game.</summary>
        public ProgressData Progress { get; }

        /// <summary>Gets the course.</summary>
        public CourseMap Course { get; }

        /// <summary>Gets Tavi.</summary>
        public RunnerMotion Tavi { get; }

        /// <summary>Gets Klonk.</summary>
        public KlonkClock Klonk { get; }

        /// <summary>Gets the tyres.</summary>
        public TyreClock Tyres { get; }

        /// <summary>Gets the wind; null on a road that ends before zone 4.</summary>
        public WindClock Wind { get; }

        /// <summary>Gets the presses; null on a road that ends before zone 5.</summary>
        public PressClock Press { get; }

        /// <summary>Gets the belts; null on a road that ends before zone 6.</summary>
        public BeltClock Belts { get; }

        /// <summary>Gets the clock of the bridge; null on a road that ends before zone 7.</summary>
        public FadeClock Fade { get; }

        /// <summary>Gets the bolsters; null on a road that ends before zone 8.</summary>
        public SwingClock Swing { get; }

        /// <summary>Gets the rules.</summary>
        public RunRules Rules { get; }

        /// <summary>Gets the crew.</summary>
        public CrewDirector Crew { get; }

        /// <summary>Gets the placements of the last step.</summary>
        public List<CrewPlacement> Placements { get; } = new List<CrewPlacement>();

        /// <summary>Gets the clocks of all dangers.</summary>
        public IReadOnlyList<DangerClock> Dangers => _dangers;

        /// <summary>Gets the dangers as everybody sees them.</summary>
        public DangerView Danger => _danger;

        /// <summary>Gets the steps Tavi has made.</summary>
        public long TaviSteps { get; private set; }

        /// <summary>Gets the seconds since the hall opened.</summary>
        public double Time { get; private set; }

        /// <summary>Gets the heading of the camera.</summary>
        public float ViewYaw => _camera.Yaw;

        /// <summary>Gets where the camera stands after the last step and what it looks at: the picture the player gets.</summary>
        public CameraPose Camera { get; private set; }

        /// <summary>Opens the hall as the bootstrap does.</summary>
        /// <param name="spawn">"S0", "S1" or "S2".</param>
        /// <param name="arrive">Plays the arrival after a knock-out instead of standing there.</param>
        public void OpenHall(string spawn, bool arrive = false)
        {
            SpotData spot = Array.Find(Course.Data(AreaId.Hall).spawns, item => item.id == spawn);
            var at = new V3(spot.at[0], 0f, spot.at[1]);
            Placements.Clear();
            Time = 0.0;
            RestartDangers();
            Tavi.Place(at, 0f);
            Tavi.BackStopZ = float.NegativeInfinity;
            _camera.Snap(Tavi.State);
            Camera = _camera.Tick(Tavi.State, default, 0f);
            if (arrive)
            {
                Rules.Arrive(at, 0f, false);
            }
            else
            {
                Rules.OpenHall();
            }

            Progress.runNumber = Math.Max(0, Progress.runNumber);
            Crew.ViewYaw = _camera.Yaw;
            Crew.OpenHall(spawn, Progress.runNumber + 1);
        }

        /// <summary>Begins a run with a head start, as the button of the map does.</summary>
        /// <param name="zone">Zone 2 to the last one of the course.</param>
        /// <returns>False when the zone is not open or its fee cannot be paid; then nothing changes.</returns>
        public bool StartAt(int zone)
        {
            if (!ProgressRules.MayStartAt(Progress, zone) || !ProgressRules.StartRun(Progress, GearTable.HeadStartFee(zone)))
            {
                return false;
            }

            Placements.Clear();
            Time = 0.0;
            Tavi.Place(Rules.StartAt(zone), 0f);
            Tavi.BackStopZ = Rules.BackStopZ;
            RestartDangers();
            _camera.Snap(Tavi.State);
            Camera = _camera.Tick(Tavi.State, default, 0f);
            Crew.ViewYaw = _camera.Yaw;
            Crew.BeginRunAt(zone, Progress.runNumber, Tavi.State);
            return true;
        }

        /// <summary>Runs one fixed step.</summary>
        /// <param name="input">Stick and button of Tavi, in the world.</param>
        /// <param name="crew">False leaves the crew out of the step.</param>
        public void Tick(in RunnerInput input, bool crew = true)
        {
            Time += Step;
            Placements.Clear();
            foreach (DangerClock danger in _dangers)
            {
                danger.Tick(Tavi.State, Step);
                danger.Fill(ref _danger);
            }

            bool control = Rules.Phase == RunPhase.Hall || Rules.Phase == RunPhase.Zone || Rules.Phase == RunPhase.Plaza || Rules.Phase == RunPhase.Result;
            if (control)
            {
                RunnerInput used = Rules.Phase == RunPhase.Result ? default : input;
                Tavi.Tick(used, Step);
            }

            if (crew)
            {
                Crew.ViewYaw = _camera.Yaw;
                Crew.TaviReturns = Rules.Returns;
                Crew.Tick(Tavi.State, _danger, Step);
            }

            HitCause hit = HitCause.None;
            foreach (DangerClock danger in _dangers)
            {
                if (hit == HitCause.None && danger.Hits(Tavi.State))
                {
                    hit = danger.Cause;
                    Rules.DangerPoint = danger.CauseOf(Tavi.State);
                }
            }

            Rules.SafetyBar = Progress.safetyBar;
            Rules.StillReturn = Progress.lessMotion || Progress.calmCamera;
            Rules.Tick(Tavi.State, hit, Step);
            Rules.Drive(Tavi, Step);
            Answer(crew);
            if ((Rules.Events & RunEvents.FreeReturn) != 0)
            {
                Tyres.RollOn();
                if (Tavi.State.Area == AreaId.Zone2)
                {
                    Klonk.Restart();
                    Klonk.Fill(ref _danger);
                }

                foreach (DangerClock danger in _dangers)
                {
                    if (danger.BeginsAnew && danger.Zone == Rules.NextZone)
                    {
                        // The shutter is down again, and the belts wait for him. The bolsters wait for nobody: the crew runs under them.
                        danger.Restart();
                        danger.Fill(ref _danger);
                    }
                }

                // Above the drift the camera stands as if he were on the ground already.
                RunnerState seen = Tavi.State;
                seen.Feet = Course.ToWorld(seen.Area, seen.M, seen.U);
                _camera.Snap(seen);
                if (crew)
                {
                    Crew.TaviIsBack(Tavi.State);
                }
            }

            AreaData plaza = Course.Data(AreaId.Plaza1);
            var cues = new CameraCues
            {
                OnPlaza = Rules.Phase == RunPhase.Plaza,
                PlazaMiddleU = 0.5f * (plaza.bank.u + plaza.go.u),
                Overhead = Klonk.Overhead(Tavi.State),
                FromBehind = FromBehind(),
                CarriedAside = CarriedAside()
            };
            Camera = _camera.Tick(Tavi.State, cues, Step);
        }

        /// <summary>Tells whether a danger carries Tavi to the side in this step, as the session tells its camera.</summary>
        /// <returns>True in a gust.</returns>
        public bool CarriedAside()
        {
            foreach (DangerClock danger in _dangers)
            {
                danger.Drift(Tavi.State, out float vx, out _);
                if (vx != 0f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Tells whether a danger comes after Tavi, as the session tells its camera.</summary>
        /// <returns>True on a road that falls away.</returns>
        public bool FromBehind()
        {
            foreach (DangerClock danger in _dangers)
            {
                if (danger.ComesBehind(Tavi.State))
                {
                    return true;
                }
            }

            return false;
        }

        private void RestartDangers()
        {
            foreach (DangerClock danger in _dangers)
            {
                danger.Calm = Progress.calmDangers;
                danger.Restart();
            }
        }

        // As the session does it: whoever changes the help option on the way gets it with the next zone, and those behind him keep their pace.
        private void TakeCalm(int zone)
        {
            foreach (DangerClock danger in _dangers)
            {
                if (danger.Calm != Progress.calmDangers && danger.Zone >= zone)
                {
                    danger.Calm = Progress.calmDangers;
                    danger.TakeCalm();
                    danger.Fill(ref _danger);
                }
            }
        }

        private void Answer(bool crew)
        {
            RunEvents events = Rules.Events;
            if ((events & RunEvents.RunStarted) != 0)
            {
                ProgressRules.StartRun(Progress, 0);
                ProgressRules.EnterZone(Progress, 1);
                if (crew)
                {
                    Crew.BeginRun(Progress.runNumber);
                }
            }
            else if ((events & RunEvents.ZoneEntered) != 0)
            {
                ProgressRules.EnterZone(Progress, Rules.NextZone);
                if (crew)
                {
                    Crew.EnterArea(Tavi.State.Area);
                }
            }

            // Presses with a shutter begin at the Go gate already. A new start behind it would let the shutter down on him.
            PressData press = Course.Data(Road.Zone(Rules.NextZone))?.press;
            bool atGate = press != null && press.shutter;
            if ((events & (atGate ? RunEvents.WentOn : RunEvents.RunStarted | RunEvents.ZoneEntered)) != 0)
            {
                TakeCalm(Rules.NextZone);
            }

            if ((events & (RunEvents.ArchCrossed | RunEvents.RunEnded)) == RunEvents.ArchCrossed)
            {
                ProgressRules.ClearZones(Progress, Rules.ClearedZone, Rules.ZoneTimes);
            }

            if ((events & RunEvents.RunEnded) != 0)
            {
                ProgressRules.EndRun(Progress, Rules.Payout, Rules.ClearedZone, Rules.ZoneTimes);
                if (crew)
                {
                    Crew.EndRun(Rules.WasBanked);
                }
            }
        }

        private void CountStep()
        {
            TaviSteps++;
            AreaData area = Course.Data(Tavi.State.Area);
            ProgressRules.AddStep(Progress, ProgressRules.SparksPerStep(Progress, area.keyFactor));
        }
    }

    /// <summary>How the machine plays Tavi.</summary>
    public enum TaviStyle
    {
        /// <summary>On the centre line, no pause, no mistake.</summary>
        Clean,

        /// <summary>
        /// Like a person, as in AI_CO_PLAYERS.md section 13: a short look at each gap, one fall, and another line on each island.
        /// </summary>
        Typical,

        /// <summary>Stops for some seconds on every second island.</summary>
        Resting,

        /// <summary>As typical, but anywhere on the width of each island instead of near the middle of the road.</summary>
        Wandering
    }

    /// <summary>Plays Tavi with a stick and a button, the same way for the same seed.</summary>
    public sealed class TaviBot
    {
        private const float Look = 1.1f;

        // On the hill: the time to find a way after a look, how far it goes on for a quiet place, and its way to a stand.
        private const float LookSpare = 1.2f;
        private const float LookWay = 16f;
        private const float LookRoom = 2.2f;

        private readonly GameLoop _game;
        private readonly TaviStyle _style;
        private readonly Random _random;
        private readonly float[] _line = new float[8];
        private readonly float[] _pause = new float[8];
        private readonly float[] _off = new float[8];
        private readonly bool[] _fall = new bool[8];
        private readonly float _plazaWait;
        private readonly int[] _rounds = new int[4];
        private bool _caught;
        private readonly HillPilot _hill;
        private readonly WindPilot _alley;
        private readonly PressPilot _presses;

        // How much later than he could he goes at each pair of Press Hall, or how long he rests in the rest before it.
        private readonly float[] _rests;
        private int _pair;

        // How long he rests before each block of Belt Town, and for how long he keeps the lane on which he comes onto it, right or wrong.
        private readonly BeltPilot _town;
        private readonly BeltRoad _lanes;
        private readonly float[] _breaks;
        private readonly float[] _keeps;
        private int _block;

        // How far beside the middle of Fade Bridge he runs, and how long he rests on its island.
        private readonly float _aside, _breath;
        private bool _breathed;

        // How long he looks round in each pocket of Gust Alley: behind a column by its number, the entry first.
        private readonly float[] _pockets;
        private int _pocket;

        // How long he rests before each group of bolsters, and how far beside the middle of the road he runs there.
        private readonly SwingPilot _yard;
        private readonly float[] _halts;
        private readonly float _beside;
        private int _group = -1;

        // Together 5.1 s, so that a typical run up the hill takes the 28 s of the design instead of the 22.9 s of a clean one.
        private readonly float[] _looks = new float[3];
        private float _look;
        private int _leg;
        private int _deck = -1;
        private float _wait;
        private float _held;
        private int _round;
        private int _box;
        private bool _wasLocked;
        private float _dodge;
        private int _dodgeSide = 1;

        /// <summary>Creates the bot for one run.</summary>
        /// <param name="game">The game.</param>
        /// <param name="style">The style.</param>
        /// <param name="seed">Seed of its choices.</param>
        /// <param name="hallWait">Seconds it stands in the hall before it goes.</param>
        public TaviBot(GameLoop game, TaviStyle style, int seed, float hallWait = 0f)
        {
            _game = game;
            _style = style;
            _random = new Random(seed * 7907 + (int)style);
            _wait = hallWait;
            _hill = new HillPilot(game.Course, game.Tyres);
            IslandData[] islands = game.Course.Data(AreaId.Zone1).islands;
            int fall = style == TaviStyle.Typical || style == TaviStyle.Wandering ? _random.Next(2, 5) : -1;
            for (int i = 0; i < islands.Length; i++)
            {
                bool person = style != TaviStyle.Clean;
                _line[i] = !person ? 0f : style == TaviStyle.Wandering
                    ? islands[i].u + (Share() * 2f - 1f) * (islands[i].width * 0.5f - 1.4f)
                    : islands[i].u * Share() * 0.8f + Share() * 0.8f - 0.4f;
                _pause[i] = style == TaviStyle.Typical || style == TaviStyle.Wandering ? 0.15f + Share() * 0.6f : style == TaviStyle.Resting && i % 2 == 1 ? 7f : 0f;
                _off[i] = person ? 0.3f + Share() * 1.2f : 0.5f;
                _fall[i] = i + 1 == fall;
            }

            _plazaWait = style == TaviStyle.Clean ? 0f : style == TaviStyle.Typical ? Share() * 4f : 8f;
            _rounds[1] = style == TaviStyle.Clean ? 0 : 1 + _random.Next(0, 3);
            _caught = (style == TaviStyle.Typical || style == TaviStyle.Wandering) && Share() < 0.2f;
            _rounds[2] = style == TaviStyle.Clean ? 0 : _random.Next(0, 2);
            _rounds[3] = style == TaviStyle.Clean ? 0 : _random.Next(0, 2);
            var looks = new Random(seed * 104729 + (int)style);
            for (int i = 0; i < _looks.Length; i++)
            {
                _looks[i] = style == TaviStyle.Clean ? 0f : style == TaviStyle.Resting ? 7f : 1f + (float)looks.NextDouble() * 1.4f;
            }

            if (game.Wind != null)
            {
                // A person hesitates in some pockets, and has a line of his own. One who rests does so in every third pocket.
                var winds = new Random(seed * 15485863 + (int)style);
                _alley = new WindPilot(game.Course, game.Wind);
                _alley.Upwind = style == TaviStyle.Clean ? _alley.Upwind : (float)winds.NextDouble() * 1.6f - 0.3f;
                _pockets = new float[game.Course.Data(AreaId.Zone4).wind.push.Length + 1];
                for (int i = 1; i < _pockets.Length; i++)
                {
                    float look = Math.Max(0f, (float)winds.NextDouble() * 1.5f - 0.7f);
                    _pockets[i] = style == TaviStyle.Clean ? 0f : style == TaviStyle.Resting ? i % 3 == 0 ? 7f : 0f : look;
                }
            }

            if (game.Press != null)
            {
                // A person is some tenths of a second late, on a line of his own, and at every third pair he looks at it for a while first.
                var halls = new Random(seed * 32452843 + (int)style);
                _presses = new PressPilot(game.Course, game.Press);
                _presses.Line = style == TaviStyle.Clean ? 0f : (float)halls.NextDouble() * 2.4f - 1.2f;
                _rests = new float[game.Course.Data(AreaId.Zone5).press.count];
                for (int i = 0; i < _rests.Length; i++)
                {
                    float late = (float)halls.NextDouble() * 0.4f;
                    bool watches = halls.NextDouble() < 1.0 / 3.0;
                    _rests[i] = style == TaviStyle.Clean ? 0f : style == TaviStyle.Resting ? i % 2 == 1 ? 7f : 0f : watches ? 1f + late * 4f : late;
                }
            }

            if (game.Belts != null)
            {
                // A person sees the lamps some tenths of a second late, runs on a line of his own, and on one block in three he takes the belt
                // on which he comes and stays there for a while before he goes over.
                var towns = new Random(seed * 49979687 + (int)style);
                int blocks = game.Course.Data(AreaId.Zone6).belts.blocks.Length;
                _town = new BeltPilot(game.Course, game.Belts);
                _lanes = new BeltRoad(game.Course.Data(AreaId.Zone6));
                _town.Line = style == TaviStyle.Clean ? 0f : (float)towns.NextDouble() * 2f - 1f;
                _town.Late = style == TaviStyle.Clean ? 0f : 0.1f + (float)towns.NextDouble() * 0.4f;
                _breaks = new float[blocks];
                _keeps = new float[blocks];
                for (int i = 0; i < blocks; i++)
                {
                    float stop = Math.Max(0f, (float)towns.NextDouble() * 2f - 1f);
                    float keeps = Math.Max(0f, (float)towns.NextDouble() * 3f - 2f) * 1.5f;
                    _breaks[i] = style == TaviStyle.Clean ? 0f : style == TaviStyle.Resting ? i % 2 == 1 ? 7f : 0f : stop;
                    _keeps[i] = style == TaviStyle.Clean ? 0f : keeps;
                }
            }

            if (game.Fade != null)
            {
                // A person does not stop on the bridge. He runs a little beside its middle, and on the island he looks round, or runs through.
                var bridges = new Random(seed * 67867967 + (int)style);
                float aside = (float)bridges.NextDouble() * 1.2f - 0.6f;
                float breath = Math.Max(0f, (float)bridges.NextDouble() * 5f - 1.5f);
                _aside = style == TaviStyle.Clean ? 0f : aside;
                _breath = style == TaviStyle.Clean ? 0f : style == TaviStyle.Resting ? 7f : breath;
            }

            if (game.Swing != null)
            {
                // A person hesitates for some tenths of a second before each group, on a line of his own, and at every third one he looks at it first.
                var yards = new Random(seed * 86028121 + (int)style);
                SwingData swing = game.Course.Data(AreaId.Zone8).swing;
                _yard = new SwingPilot(swing, game.Swing);
                _beside = style == TaviStyle.Clean ? 0f : (float)yards.NextDouble() * 2f - 1f;
                _halts = new float[swing.groups.Length];
                for (int i = 0; i < _halts.Length; i++)
                {
                    float late = (float)yards.NextDouble() * 0.4f;
                    bool watches = yards.NextDouble() < 1.0 / 3.0;
                    _halts[i] = style == TaviStyle.Clean ? 0f : style == TaviStyle.Resting ? i % 2 == 1 ? 7f : 0f : watches ? 1f + late * 4f : late;
                }
            }
        }

        /// <summary>Gets or sets whether it takes the prize instead of the Go gate, from the plaza <see cref="BanksFrom"/> on.</summary>
        public bool Banks { get; set; }

        /// <summary>Gets or sets the first plaza at which it takes the prize when it <see cref="Banks"/>.</summary>
        public AreaId BanksFrom { get; set; } = AreaId.Plaza1;

        /// <summary>Gets or sets the seconds it still looks round before it does anything, after a head start.</summary>
        public float LooksRound { get; set; }

        /// <summary>Gives the input of the next step.</summary>
        /// <returns>Stick in the world, and the button.</returns>
        public RunnerInput Next()
        {
            if (LooksRound > 0f)
            {
                LooksRound -= GameLoop.Step;
                return default;
            }

            RunnerState tavi = _game.Tavi.State;
            _held -= GameLoop.Step;
            switch (tavi.Area)
            {
                case AreaId.Hall:
                    return InHall(tavi);
                case AreaId.Zone1:
                    return OnIslands(tavi);
                case AreaId.Plaza1:
                case AreaId.Plaza2:
                case AreaId.Plaza3:
                case AreaId.Plaza4:
                case AreaId.Plaza5:
                case AreaId.Plaza6:
                case AreaId.Plaza7:
                case AreaId.Plaza8:
                    return _presses != null && _presses.Leads(tavi) ? InHallOfPresses(tavi) : OnPlaza(tavi);
                case AreaId.Zone3:
                    return OnHill(tavi);
                case AreaId.Zone4:
                    return InAlley(tavi);
                case AreaId.Zone5:
                    return InHallOfPresses(tavi);
                case AreaId.Zone6:
                    return OnBelts(tavi);
                case AreaId.Zone7:
                    return OnBridge(tavi);
                case AreaId.Zone8:
                    return UnderBolsters(tavi);
                default:
                    return InYard(tavi);
            }
        }

        // The seconds that he is late or rests count from the moment in which he comes into a rest, and before the shutter from its lift.
        private RunnerInput InHallOfPresses(in RunnerState tavi)
        {
            PressData press = _game.Course.Data(AreaId.Zone5).press;
            float m = tavi.Area == AreaId.Zone5 ? tavi.M : -1f;
            int pair = PressClock.PairAt(press, m) >= 0 ? -1 : PressClock.NextPair(press, m);
            if (pair != _pair)
            {
                _pair = pair;
                _wait = pair >= 0 && _rests[pair] >= 1f ? _rests[pair] : 0f;
                _presses.Late = pair >= 0 && _rests[pair] < 1f ? _rests[pair] : 0f;
            }

            bool shut = pair == 0 && _game.Press.Shut;
            _wait -= pair >= 0 && !shut ? GameLoop.Step : 0f;
            bool stands = _wait > 0f && !shut && tavi.Area == AreaId.Zone5 && tavi.M > PressClock.StartOf(press, pair) - press.every + press.length + 4f;
            return stands ? default : _presses.Next(tavi, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        private RunnerInput OnBelts(in RunnerState tavi)
        {
            BeltData belts = _game.Course.Data(AreaId.Zone6).belts;
            int on = BeltClock.BlockAt(belts, tavi.M);
            int next = on >= 0 ? -1 : BeltClock.NextBlock(belts, tavi.M);
            int block = on >= 0 ? on : next;
            if (block != _block)
            {
                _block = block;
                _wait = next >= 0 ? _breaks[next] : 0f;
                _town.Keeps = 0;
            }

            // He stands a little behind the last belts, clear of the roller before him.
            bool stands = next >= 0 && _wait > 0f && tavi.M > belts.blocks[next].m - 6f;
            if (stands)
            {
                _wait -= GameLoop.Step;
                return default;
            }

            if (on >= 0 && tavi.Grounded && _keeps[on] > 0f)
            {
                _town.Keeps = _town.Keeps > 0 ? _town.Keeps : _lanes.LaneAt(on, tavi.U);
                _keeps[on] -= GameLoop.Step;
            }
            else
            {
                _town.Keeps = 0;
            }

            return _town.Next(tavi, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        // Along the middle of the road that winds, a little beside it where there is a whole deck.
        private RunnerInput OnBridge(in RunnerState tavi)
        {
            FadeSectionData[] sections = _game.Course.Data(AreaId.Zone7).fade.sections;
            _breathed &= tavi.M > sections[0].to;
            if (!_breathed && tavi.M > sections[0].to + 7f)
            {
                _breathed = true;
                _wait = _breath;
            }

            _wait -= GameLoop.Step;
            if (_breathed && _wait > 0f && tavi.M < sections[1].from)
            {
                return default;
            }

            float ahead = tavi.M + 0.5f + (0.15f * Math.Max(0f, tavi.Velocity.Z));
            float u = _game.Course.CentreU(AreaId.Zone7, ahead) + (ahead < sections[0].to ? _aside : 0f);
            V3 goal = _game.Course.ToWorld(AreaId.Zone7, ahead, u);
            return To(tavi, goal.X, goal.Z);
        }

        private RunnerInput InAlley(in RunnerState tavi)
        {
            WindData wind = _game.Course.Data(AreaId.Zone4).wind;
            int behind = (int)((tavi.M - wind.from - wind.length) / wind.every) + 1;
            _pocket = tavi.M < wind.from ? 0 : _pocket;
            if (_game.Wind.ColumnAt(tavi.M) < 0 && tavi.M > wind.from && _pocket < behind)
            {
                _pocket = behind;
                _wait = _pockets[behind];
            }

            _wait -= GameLoop.Step;
            return _wait > 0f && _pocket == behind ? default : _alley.Next(tavi, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        // He stands a few metres behind the last bolsters. The pilot must not have made up its mind before that.
        private RunnerInput UnderBolsters(in RunnerState tavi)
        {
            SwingData swing = _game.Course.Data(AreaId.Zone8).swing;
            int next = SwingClock.GroupAt(swing, tavi.M) >= 0 ? -1 : SwingClock.NextGroup(swing, tavi.M);
            if (next != _group)
            {
                _group = next;
                _wait = next >= 0 ? _halts[next] : 0f;
            }

            if (next >= 0 && _wait > 0f && tavi.M > (next == 0 ? 2f : swing.groups[next - 1].to + 4f))
            {
                _wait -= GameLoop.Step;
                _yard.Begin();
                return default;
            }

            RunnerState beside = tavi;
            beside.U -= _beside;
            return _yard.Next(beside, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        // A person looks at the rows before each leg, where no tyre comes meanwhile. Without such a place it runs on.
        private RunnerInput OnHill(in RunnerState tavi)
        {
            float[] reads = _game.Course.Data(AreaId.Zone3).crew.readM;
            _leg = tavi.M < reads[0] ? 0 : _leg;
            _look -= GameLoop.Step;
            if (_look > 0f)
            {
                return default;
            }

            float stops = tavi.Velocity.Z * tavi.Velocity.Z / (2f * KitDefaults.GroundDeceleration);
            if (_leg < reads.Length && tavi.M + stops >= reads[_leg])
            {
                float pause = _looks[_leg];
                bool quiet = pause > 0f && Quiet(tavi, pause + LookSpare);
                _leg += quiet || pause <= 0f || tavi.M > reads[_leg] + LookWay ? 1 : 0;
                if (quiet)
                {
                    _look = pause;
                    _hill.Begin();
                    return default;
                }
            }

            return _hill.Next(tavi, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        private bool Quiet(in RunnerState tavi, float seconds)
        {
            AreaData hill = _game.Course.Data(AreaId.Zone3);
            float reach = hill.tyres.diameter * 0.5f + LookRoom;
            foreach (ShelterData shelter in hill.shelters)
            {
                // The pilot finds no way on from right before a wall.
                bool level = tavi.M > shelter.m - 2f * LookRoom - 1f && tavi.M < shelter.m + shelter.length + 1f;
                if (level && Math.Abs(HillShelter.LaneU(hill, shelter.lane) - tavi.U) < hill.lanes.width)
                {
                    return false;
                }
            }

            for (int row = 0; _game.Tyres.PlaceOf(row) < tavi.M + hill.tyres.speed * _game.Tyres.Pace * seconds + reach; row++)
            {
                foreach (int lane in _game.Tyres.LanesOf(row))
                {
                    bool beside = Math.Abs(HillShelter.LaneU(hill, lane) - tavi.U) < hill.lanes.width * 0.5f + CourseMap.RunnerRadius + 0.3f;
                    if (beside && _game.Tyres.PlaceOf(row) > tavi.M - reach)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        private RunnerInput InHall(in RunnerState tavi)
        {
            _wait -= GameLoop.Step;
            if (_wait > 0f || tavi.Mode != RunnerMode.Run)
            {
                return default;
            }

            return To(tavi, _line[0] == 0f ? 0f : -_line[0], tavi.Feet.Z + 4f);
        }

        private RunnerInput OnIslands(in RunnerState tavi)
        {
            IslandData[] islands = _game.Course.Data(AreaId.Zone1).islands;
            if (!tavi.Grounded)
            {
                // At high speed no step ends right at the lip.
                _fall[Math.Max(0, tavi.Deck)] = false;
                RunnerInput air = To(tavi, -LineAt(islands, tavi.Deck + 1), tavi.Feet.Z + 4f);
                air.JumpHeld = _held > 0f;
                return air;
            }

            if (_deck != tavi.Deck)
            {
                _deck = tavi.Deck;
                _wait = _pause[_deck];
            }

            IslandData island = islands[_deck];
            float toLip = island.m[1] - tavi.M;
            bool last = _deck == islands.Length - 1;
            if (!last && toLip < 4f && _wait > 0f && !(_fall[_deck]))
            {
                _wait -= GameLoop.Step;
                return default;
            }

            RunnerInput input = To(tavi, -_line[_deck], tavi.Feet.Z + 4f);
            if (last)
            {
                return input;
            }

            if (_fall[_deck])
            {
                // Forgets to jump, once.
                if (toLip < 5f)
                {
                    input.MoveX *= 0.6f;
                    input.MoveZ *= 0.6f;
                }

                if (toLip < 0.15f)
                {
                    _fall[_deck] = false;
                }

                return input;
            }

            float speed = (float)Math.Sqrt(tavi.Velocity.X * tavi.Velocity.X + tavi.Velocity.Z * tavi.Velocity.Z);
            if (toLip < _off[_deck] + speed * GameLoop.Step)
            {
                input.JumpPressed = true;
                input.JumpHeld = true;
                _held = 0.3f;
            }

            return input;
        }

        private float LineAt(IslandData[] islands, int deck)
        {
            return _line[Math.Min(deck, islands.Length - 1)];
        }

        private RunnerInput OnPlaza(in RunnerState tavi)
        {
            AreaData plaza = _game.Course.Data(tavi.Area);

            // Below the lowest level of the hall nobody gets through under its heads, nor over the belts of the town: then he takes what he has.
            int goesTo = tavi.Area == AreaId.Plaza4 && _presses != null ? 5 : tavi.Area == AreaId.Plaza5 && _town != null ? 6 : 0;
            bool slow = goesTo > 0 && _game.Tavi.Level < SpeedLadder.FloorLevel(goesTo);
            if ((Banks && tavi.Area >= BanksFrom) || slow || _game.Course.IsShut(tavi.Area))
            {
                return To(tavi, -plaza.bank.u, _game.Course.ToWorld(tavi.Area, plaza.bank.m, 0f).Z, true);
            }

            if (_deck != 100)
            {
                _deck = 100;
                _wait = _plazaWait;
            }

            if (tavi.M > 6f && _wait > 0f)
            {
                _wait -= GameLoop.Step;
                return default;
            }

            return To(tavi, -plaza.go.u, tavi.Feet.Z + 4f);
        }

        // Straight through box A. In every other box: stops behind the line, dodges some landings beside the ring, then goes out through
        // the mouth when a ring has locked.
        private RunnerInput InYard(in RunnerState tavi)
        {
            AreaData yard = _game.Course.Data(AreaId.Zone2);
            if (_box > 0 && tavi.M < yard.boxes[_box - 1].fence - 1f)
            {
                // The free return of the Safety bar has put him to the start. He has learned from the hit.
                _caught = false;
                _box = 0;
                _round = 0;
                _dodge = 0f;
            }

            while (_box < yard.boxes.Length - 1 && tavi.M >= yard.boxes[_box].fence + 1f)
            {
                _box++;
                _round = 0;
                _dodge = 0f;
            }

            BoxData box = yard.boxes[_box];
            DangerView danger = _game.Danger;
            bool locked = danger.RingLocked && danger.Marks.Count > 0;
            if (locked && !_wasLocked && _box > 0 && tavi.M > box.line && tavi.M < box.fence)
            {
                _round++;
                _dodge = _caught && _round > 1 ? 0f : 0.9f;
                _dodgeSide = tavi.U > 1.5f ? -1 : 1;
            }

            _wasLocked = locked;
            float x = -tavi.U;
            float goalU = (box.mouth[0] + box.mouth[1]) * 0.5f;
            if (_style == TaviStyle.Clean || _box == 0 || tavi.M < box.line + 5f || _round > _rounds[_box])
            {
                bool blocked = _round > 0 && danger.BootDown && Math.Abs(danger.Boot.X - x) < 3f && danger.Boot.Z > tavi.Feet.Z;
                return To(tavi, blocked ? -goalU + 3.4f : -goalU, tavi.Feet.Z + 4f);
            }

            if (_dodge > 0f)
            {
                _dodge -= GameLoop.Step;
                return new RunnerInput { MoveX = -_dodgeSide };
            }

            return default;
        }

        private static RunnerInput To(in RunnerState tavi, float x, float z, bool stop = false)
        {
            float dx = x - tavi.Feet.X;
            float dz = z - tavi.Feet.Z;
            if (!stop)
            {
                dx = Math.Max(-Math.Abs(dz) * Look, Math.Min(Math.Abs(dz) * Look, dx * 1.5f));
            }

            float length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 0.15f)
            {
                return default;
            }

            float share = stop ? Math.Min(1f, length) : 1f;
            return new RunnerInput { MoveX = dx / length * share, MoveZ = dz / length * share };
        }

        private float Share()
        {
            return (float)_random.NextDouble();
        }
    }
}
