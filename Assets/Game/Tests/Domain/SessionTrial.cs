using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The answers of RunSession to the buttons of the interface, played without the engine on top of <see cref="GameLoop"/>: retry
    /// through the snow, back to the hall after a prize, and Give up. Gameplay itself cannot be reached from this assembly, so the
    /// order of the calls is written here once more; when RunSession changes it, this file changes with it.
    /// </summary>
    internal sealed class SessionTrial
    {
        private readonly CameraRules _camera = new CameraRules();
        private string _spawn = "S0";
        private bool _waitsForCut;

        /// <summary>Creates a session in the hall.</summary>
        /// <param name="progress">The saved game.</param>
        public SessionTrial(ProgressData progress)
        {
            Game = new GameLoop(progress);
            OpenHall("S0");
        }

        /// <summary>Gets the game below the session.</summary>
        public GameLoop Game { get; }

        /// <summary>Gets the picture of the last step, with the cues the session gives.</summary>
        public CameraPose Pose { get; private set; }

        /// <summary>Gets whether the last step cut to another place.</summary>
        public bool WasCut { get; private set; }

        /// <summary>Gets the events of all steps that had one, in order.</summary>
        public List<RunEvents> Log { get; } = new List<RunEvents>();

        /// <summary>Gives a place in the hall with the heading of the session: from S2 towards Tavi's own bay.</summary>
        /// <param name="course">The course.</param>
        /// <param name="spawn">"S0", "S1" or "S2".</param>
        /// <param name="yaw">Heading in degrees.</param>
        /// <returns>World point.</returns>
        public static V3 PlaceOf(CourseMap course, string spawn, out float yaw)
        {
            AreaData hall = course.Data(AreaId.Hall);
            SpotData spot = Array.Find(hall.spawns, item => item.id == spawn);
            SpotData bay = Array.Find(hall.bays, item => item.owner == "tavi");
            yaw = spawn == "S2" ? (float)(Math.Atan2(bay.at[0] - spot.at[0], bay.at[1] - spot.at[1]) * 180.0 / Math.PI) : 0f;
            return new V3(spot.at[0], 0f, spot.at[1]);
        }

        /// <summary>Runs one fixed step.</summary>
        /// <param name="input">Stick and button.</param>
        public void Tick(in RunnerInput input)
        {
            WasCut = false;
            Game.Tick(input);
            if (Game.Rules.Events != RunEvents.None)
            {
                Log.Add(Game.Rules.Events);
            }

            if ((Game.Rules.Events & RunEvents.FreeReturn) != 0)
            {
                CutViews();
            }
            else if ((Game.Rules.TimelineEvents & TimelineEvents.Cut) != 0)
            {
                _waitsForCut = false;
                EnterHall();
            }

            if (!_waitsForCut)
            {
                Pose = _camera.Tick(Game.Tavi.State, Cues(), GameLoop.Step);
            }
        }

        /// <summary>Runs steps until something is true.</summary>
        /// <param name="input">Gives stick and button.</param>
        /// <param name="done">Asked after each step.</param>
        /// <param name="seconds">Longest time.</param>
        /// <returns>True when it became true in time.</returns>
        public bool Until(Func<RunnerInput> input, Func<bool> done, float seconds)
        {
            for (int i = 0; i < seconds / GameLoop.Step; i++)
            {
                Tick(input());
                if (done())
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Carries Tavi to a place of zone 2 through all parts of a run, without the way. A step at each place is enough.</summary>
        /// <param name="m">Place along zone 2.</param>
        /// <param name="u">Place across.</param>
        public void JumpToYard(float m, float u)
        {
            foreach (V3 at in new[]
            {
                Game.Course.ToWorld(AreaId.Zone1, 2f, 0f), Game.Course.ToWorld(AreaId.Plaza1, 2f, 0f),
                Game.Course.ToWorld(AreaId.Plaza1, 22.5f, -2f), Game.Course.ToWorld(AreaId.Zone2, m, u)
            })
            {
                Game.Tavi.Place(at, 0f);
                Tick(default);
            }
        }

        /// <summary>Try again or Train more after a knock-out: the tap. The cut comes 0.12 s later.</summary>
        /// <param name="spawn">"S1" or "S2".</param>
        /// <param name="still">With Less motion or Calm camera.</param>
        public void Retry(string spawn, bool still = false)
        {
            _spawn = spawn;
            _waitsForCut = true;
            Game.Rules.Arrive(PlaceOf(Game.Course, spawn, out float yaw), yaw, still);
        }

        /// <summary>Run again or To the hall after a prize, and the start of the game.</summary>
        /// <param name="spawn">"S0", "S1" or "S2".</param>
        public void OpenHall(string spawn)
        {
            _spawn = spawn;
            Game.Rules.Paused = false;
            Game.Tavi.Place(PlaceOf(Game.Course, spawn, out float yaw), yaw);
            Game.Tavi.BackStopZ = float.NegativeInfinity;
            Game.Rules.OpenHall();
            EnterHall();
        }

        /// <summary>Give up in the pause panel.</summary>
        /// <returns>True when a run was open.</returns>
        public bool GiveUp()
        {
            Game.Rules.Paused = false;
            if (!Game.Rules.GiveUp())
            {
                return false;
            }

            ProgressRules.EndRun(Game.Progress, 0, Game.Rules.ClearedZone, Game.Rules.ZoneTimes);
            Game.Crew.EndRun(false);
            OpenHall("S0");
            return true;
        }

        private void EnterHall()
        {
            Game.Klonk.Calm = Game.Progress.calmDangers;
            Game.Klonk.Restart();
            CutViews();
            Game.Crew.ViewYaw = _camera.Yaw;
            Game.Crew.OpenHall(_spawn, Game.Progress.runNumber + 1);
        }

        private void CutViews()
        {
            WasCut = true;
            RunnerState seen = Game.Tavi.State;
            seen.Feet = Game.Course.ToWorld(seen.Area, seen.M, seen.U);
            _camera.Snap(seen);
            Pose = _camera.Tick(seen, Cues(), 0f);
        }

        private CameraCues Cues()
        {
            RunRules rules = Game.Rules;
            AreaData plaza = Game.Course.Data(AreaId.Plaza1);
            RunnerState tavi = Game.Tavi.State;
            bool onPlaza = CourseMap.IsPlaza(tavi.Area) && tavi.M < plaza.go.lineM;
            return new CameraCues
            {
                PlazaMiddleU = 0.5f * (plaza.bank.u + plaza.go.u),
                OnPlaza = rules.Phase == RunPhase.Plaza || (rules.Phase == RunPhase.Result && onPlaza),
                Overhead = Game.Klonk.Overhead(tavi),
                FromBehind = Game.FromBehind(),
                CarriedAside = Game.CarriedAside(),
                KnockOut01 = rules.KnockOut.Camera01,
                Arrival01 = rules.Arrival.Camera01
            };
        }
    }
}
