using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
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
            Progress = progress;
            Course = course ?? new CourseMap(AreaReader.AllAreas());
            Tavi = new RunnerMotion(RunnerMotion.MakeNumbers(), Course, () => Progress.level) { Bodies = _dangers };
            Tavi.Stepped += CountStep;
            Klonk = new KlonkClock(Course.Data(AreaId.Zone2), Course);
            _dangers.Add(Klonk);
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

        /// <summary>Gets the rules.</summary>
        public RunRules Rules { get; }

        /// <summary>Gets the crew.</summary>
        public CrewDirector Crew { get; }

        /// <summary>Gets the placements of the last step.</summary>
        public List<CrewPlacement> Placements { get; } = new List<CrewPlacement>();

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
            Klonk.Restart();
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
                Crew.Tick(Tavi.State, _danger, Step);
            }

            Rules.DangerPoint = _danger.Boot;
            HitCause hit = Klonk.Hits(Tavi.State) ? HitCause.Boot : HitCause.None;
            Rules.Tick(Tavi.State, hit, Step);
            Rules.Drive(Tavi, Step);
            Answer(crew);
            AreaData plaza = Course.Data(AreaId.Plaza1);
            var cues = new CameraCues
            {
                OnPlaza = Rules.Phase == RunPhase.Plaza,
                PlazaMiddleU = 0.5f * (plaza.bank.u + plaza.go.u),
                Overhead = Klonk.Overhead(Tavi.State)
            };
            Camera = _camera.Tick(Tavi.State, cues, Step);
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

        private readonly GameLoop _game;
        private readonly TaviStyle _style;
        private readonly Random _random;
        private readonly float[] _line = new float[8];
        private readonly float[] _pause = new float[8];
        private readonly float[] _off = new float[8];
        private readonly bool[] _fall = new bool[8];
        private readonly float _plazaWait;
        private readonly int[] _rounds = new int[4];
        private readonly bool _caught;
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
        }

        /// <summary>Gets or sets whether it takes the prize instead of the Go gate.</summary>
        public bool Banks { get; set; }

        /// <summary>Gives the input of the next step.</summary>
        /// <returns>Stick in the world, and the button.</returns>
        public RunnerInput Next()
        {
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
                    return OnPlaza(tavi);
                default:
                    return InYard(tavi);
            }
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
            if (Banks || _game.Course.IsShut(tavi.Area))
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
