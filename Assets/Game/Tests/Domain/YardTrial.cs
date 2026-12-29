using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// A session of three runs from the hall to the second plaza, played as the play mode test of the crew plays it (RunPilot of the
    /// Playtest assembly, with the same places to stop): straight on, a stop in box B, C and D until the ring has locked on Tavi, then
    /// out through the mouth, and the prize of the second plaza. It counts who is in the picture of the real camera, with its height, its
    /// turn, and the fences and posts that hide somebody.
    /// </summary>
    public sealed class YardTrial
    {
        /// <summary>Runs in a session.</summary>
        public const int Runs = 3;

        private const float StopPastLine = 8f;
        private const float LongestRun = 120f;
        private static readonly int Areas = Enum.GetValues(typeof(AreaId)).Length;

        private readonly GameLoop _game;
        private readonly CrewEye _eye;
        private readonly int _level;
        private readonly float[] _inWay = new float[CrewRoster.Count];
        private float _alone;
        private bool _practised;
        private bool _aimed;
        private int _box;

        private YardTrial(int level, int first)
        {
            var progress = new ProgressData { level = level, runNumber = first, crew = 2 };
            progress.zones[0].visits = first;
            _level = level;
            _game = new GameLoop(progress);
            _eye = new CrewEye(_game.Course);
        }

        /// <summary>Gets Tavi's seconds in each area.</summary>
        public float[] Time { get; } = new float[Areas];

        /// <summary>Gets the seconds of these with somebody in the picture.</summary>
        public float[] Seen { get; } = new float[Areas];

        /// <summary>Gets the seconds of these with two or more in the picture.</summary>
        public float[] SeenTwo { get; } = new float[Areas];

        /// <summary>Gets the longest time without anybody in the picture, by area.</summary>
        public float[] LongestAlone { get; } = new float[Areas];

        /// <summary>Gets the longest stay of one co-player in Tavi's way.</summary>
        public float LongestInWay { get; private set; }

        /// <summary>Gets the shortest distance of a co-player to the middle of the first ring, the practice one, when the boot lands.</summary>
        public float NearestToPractice { get; private set; } = float.MaxValue;

        /// <summary>Gets the number of runs that ended with the prize of zone 2.</summary>
        public int Ended { get; private set; }

        /// <summary>Plays a session.</summary>
        /// <param name="level">Tavi's level, held during the session.</param>
        /// <param name="first">Runs played before; 0 is a new game with its two first visits.</param>
        /// <returns>What it showed.</returns>
        public static YardTrial Play(int level, int first)
        {
            var trial = new YardTrial(level, first);
            for (int run = 0; run < Runs; run++)
            {
                trial.Run(run == 0 ? "S0" : "S1");
            }

            return trial;
        }

        /// <summary>Gives the share of the time in an area with somebody in the picture.</summary>
        /// <param name="area">The area.</param>
        /// <returns>0 to 1.</returns>
        public float ShareOf(AreaId area)
        {
            return Seen[(int)area] / Math.Max(GameLoop.Step, Time[(int)area]);
        }

        private void Run(string spawn)
        {
            _game.Progress.level = _level;
            _game.OpenHall(spawn);
            var bot = new TaviBot(_game, TaviStyle.Clean, 1) { Banks = true, BanksFrom = AreaId.Plaza2 };
            _alone = 0f;
            _practised = false;
            _aimed = false;
            _box = 0;
            Array.Clear(_inWay, 0, _inWay.Length);
            while (_game.Time < LongestRun)
            {
                _game.Progress.level = _level;
                RunnerState tavi = _game.Tavi.State;
                bool moves = tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air;
                _game.Tick(!moves ? default : tavi.Area == AreaId.Zone2 ? InYard(tavi) : bot.Next());
                Look();
                if (_game.Rules.Phase == RunPhase.Result || _game.Rules.Phase == RunPhase.KnockOut)
                {
                    Ended += _game.Rules.Phase == RunPhase.Result && _game.Rules.ClearedZone == 2 ? 1 : 0;
                    return;
                }
            }
        }

        // Straight through box A. In every other box it runs to the stop, waits there for a ring that is meant for Tavi, and leaves
        // through the middle of the mouth.
        private RunnerInput InYard(in RunnerState tavi)
        {
            BoxData[] boxes = _game.Course.Data(AreaId.Zone2).boxes;
            while (_box < boxes.Length - 1 && tavi.M >= boxes[_box].fence + 1f)
            {
                _box++;
                _aimed = false;
            }

            BoxData box = boxes[_box];
            _aimed |= _box == 0;
            DangerView danger = _game.Danger;
            for (int i = 0; danger.RingLocked && !_aimed && tavi.M > box.line && i < danger.Marks.Count; i++)
            {
                float m = danger.Marks[i].M - tavi.M;
                float u = danger.Marks[i].U - tavi.U;
                _aimed |= m * m + u * u < danger.Marks[i].Radius * danger.Marks[i].Radius;
            }

            float goalM = _aimed ? tavi.M + 4f : box.line + StopPastLine;
            float goalU = _aimed ? (box.mouth[0] + box.mouth[1]) * 0.5f : (boxes[_box - 1].mouth[0] + boxes[_box - 1].mouth[1]) * 0.5f;
            float along = goalM - tavi.M;
            float across = _aimed ? Math.Max(-4.4f, Math.Min(4.4f, 1.5f * (tavi.U - goalU))) : tavi.U - goalU;
            float length = (float)Math.Sqrt(along * along + across * across);
            float share = Math.Min(1f, length);
            return length < 0.15f ? default : new RunnerInput { MoveX = across / length * share, MoveZ = along / length * share };
        }

        private void Look()
        {
            RunnerState tavi = _game.Tavi.State;
            int area = (int)tavi.Area;
            int seen = 0;
            bool lands = !_practised && tavi.Area == AreaId.Zone2 && _game.Klonk.Box == 0 && _game.Klonk.LandedNow;
            _practised |= lands;
            float[] practice = _game.Course.Data(AreaId.Zone2).practice;
            bool runs = tavi.Area != AreaId.Hall && (tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewView mate = _game.Crew.Crew[id];
                seen += mate.Drawn && _eye.SeesWell(_game.Camera, mate.State.Feet) ? 1 : 0;
                bool slips = mate.State.Area == AreaId.Zone2 && _game.Crew.StateOf(id) == CrewState.Slip;
                bool inside = runs && mate.Drawn && !slips && mate.State.Feet.Y > -0.6f && CrewSight.InStrip(tavi, mate.State, _game.Course);
                _inWay[id] = inside ? _inWay[id] + GameLoop.Step : 0f;
                LongestInWay = Math.Max(LongestInWay, _inWay[id]);
                if (lands && mate.Drawn && mate.State.Area == AreaId.Zone2)
                {
                    float m = mate.State.M - practice[0];
                    float u = mate.State.U - practice[1];
                    NearestToPractice = Math.Min(NearestToPractice, (float)Math.Sqrt(m * m + u * u));
                }
            }

            bool company = seen > 0;

            Time[area] += GameLoop.Step;
            Seen[area] += company ? GameLoop.Step : 0f;
            SeenTwo[area] += seen > 1 ? GameLoop.Step : 0f;
            _alone = company ? 0f : _alone + GameLoop.Step;
            LongestAlone[area] = Math.Max(LongestAlone[area], _alone);
        }
    }
}
