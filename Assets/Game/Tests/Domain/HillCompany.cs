using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// A session of two runs from the hall to the third plaza, the second one after the first as a retry. It counts how long somebody of
    /// the crew is around Tavi on the hill: by the rule of the design, and in the picture of the real camera.
    /// </summary>
    public sealed class HillCompany
    {
        /// <summary>Runs over the hill in a session.</summary>
        public const int Runs = 2;

        private const int MostTries = 8;
        private const float LongestRun = 320f;

        private readonly GameLoop _game;
        private readonly CrewEye _eye;
        private readonly int _level;
        private int _run;
        private float _alone;

        private HillCompany(int level, int first)
        {
            _level = level;
            _game = new GameLoop(new ProgressData { level = level, runNumber = first * MostTries, crew = 2 });
            _eye = new CrewEye(_game.Course);
        }

        /// <summary>Gets Tavi's seconds on the hill in each run.</summary>
        public float[] Time { get; } = new float[Runs];

        /// <summary>Gets the seconds of these with somebody in view: from 0.5 m behind Tavi to 30 m ahead, in a frame of 16:9.</summary>
        public float[] InView { get; } = new float[Runs];

        /// <summary>Gets the seconds of these with somebody in the real picture whom neither a wall nor the interface covers.</summary>
        public float[] InPicture { get; } = new float[Runs];

        /// <summary>Gets the longest time without anybody in view in each run.</summary>
        public float[] LongestAlone { get; } = new float[Runs];

        /// <summary>Plays a session. A run that ends before the hill does not count.</summary>
        /// <param name="level">Tavi's level, held during the session.</param>
        /// <param name="first">Number of the session from 0.</param>
        /// <returns>What it showed.</returns>
        public static HillCompany Play(int level, int first)
        {
            var session = new HillCompany(level, first);
            for (int i = 0; i < MostTries && session._run < Runs; i++)
            {
                int seed = (first * MostTries) + i + 1;
                session.Run("S" + ((first + i) % 3), () => new TaviBot(session._game, TaviStyle.Typical, seed) { Banks = true, BanksFrom = AreaId.Plaza3 }.Next);
            }

            return session;
        }

        /// <summary>Plays a session with the automatic player of the game, who looks at nothing on the way and never slows down.</summary>
        /// <param name="level">Tavi's level, held during the session.</param>
        /// <param name="first">Number of the session from 0.</param>
        /// <param name="rest">Seconds for which he stands on each plaza.</param>
        /// <returns>What it showed.</returns>
        public static HillCompany PlayWithPilot(int level, int first, float rest)
        {
            var session = new HillCompany(level, first);
            for (int i = 0; i < MostTries && session._run < Runs; i++)
            {
                session.Run("S" + ((first + i) % 3), () =>
                {
                    GameLoop game = session._game;
                    var clocks = new DangerClock[] { game.Tyres };
                    var pilot = new RunPilot(game.Course, clocks, () => level) { Yard = YardPlan.StopAndPass, RestOnPlaza = rest, Banks = true, BanksFrom = AreaId.Plaza3 };
                    pilot.Begin();
                    return () => pilot.Next(game.Tavi.State, game.Danger, GameLoop.Step);
                });
            }

            return session;
        }

        // The player is made when the hall is open, because he looks at the game that he starts in.
        private void Run(string spawn, Func<Func<RunnerInput>> player)
        {
            _game.Progress.level = _level;
            _game.OpenHall(spawn);
            Func<RunnerInput> next = player();
            _alone = 0f;
            while (_game.Time < LongestRun && _game.Rules.Phase != RunPhase.Result && _game.Rules.Phase != RunPhase.KnockOut)
            {
                _game.Progress.level = _level;
                _game.Tick(next());
                Look();
            }

            _run += Time[_run] > 0f ? 1 : 0;
        }

        private void Look()
        {
            RunnerState tavi = _game.Tavi.State;
            if (tavi.Area != AreaId.Zone3 || (tavi.Mode != RunnerMode.Run && tavi.Mode != RunnerMode.Air))
            {
                return;
            }

            bool view = false;
            bool picture = false;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewView mate = _game.Crew.Crew[id];
                view |= mate.Drawn && CrewSight.InView(tavi, _game.ViewYaw, mate.State);
                picture |= mate.Drawn && _eye.SeesWell(_game.Camera, mate.State.Feet);
            }

            Time[_run] += GameLoop.Step;
            InView[_run] += view ? GameLoop.Step : 0f;
            InPicture[_run] += picture ? GameLoop.Step : 0f;
            _alone = view ? 0f : _alone + GameLoop.Step;
            LongestAlone[_run] = Math.Max(LongestAlone[_run], _alone);
        }
    }
}
