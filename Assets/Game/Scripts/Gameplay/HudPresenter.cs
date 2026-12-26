using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>Fills the models of the interface from the rules, the saved game and the crew. It keeps no state of the game itself.</summary>
    public sealed class HudPresenter
    {
        private const int NobodyYet = -2;
        private const float DangerWithin = 40f;

        // Metres Klonk is up when the plate at the top gives way to his head.
        private const float HighFrom = 0.6f;

        private readonly SessionParts _parts;
        private readonly RunRules _rules;
        private readonly RunnerMotion _tavi;
        private readonly V3 _gate;
        private readonly float _lastFence;
        private HudModel _model;
        private ResultModel _result;

        /// <summary>Creates the presenter.</summary>
        /// <param name="parts">The session's parts.</param>
        /// <param name="rules">The rules.</param>
        /// <param name="tavi">Tavi's motor.</param>
        public HudPresenter(SessionParts parts, RunRules rules, RunnerMotion tavi)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _tavi = tavi ?? throw new ArgumentNullException(nameof(tavi));
            GateData gate = parts.Course.Data(AreaId.Hall).gate;
            _gate = new V3(gate.at[0], 0f, gate.at[1]);
            foreach (BoxData box in parts.Course.Data(AreaId.Zone2)?.boxes ?? Array.Empty<BoxData>())
            {
                _lastFence = Math.Max(_lastFence, box.fence);
            }
        }

        /// <summary>Gets the last model of the running game.</summary>
        public HudModel Model => _model;

        /// <summary>Gets the model of the last result panel.</summary>
        public ResultModel Result => _result;

        /// <summary>Gets or sets the sparks of Tavi's last step.</summary>
        public double LastStep { get; set; }

        /// <summary>Shows the state of the game in a picture.</summary>
        /// <param name="feet">World point of Tavi in the picture.</param>
        /// <param name="danger">The dangers after the last step.</param>
        public void Show(Vector3 feet, in DangerView danger)
        {
            RunnerState state = _tavi.State;
            ProgressData progress = _parts.Progress.Current;
            Vector2 stick = _parts.Input.Move;
            _model.Phase = _rules.Phase;
            _model.Area = state.Area;
            _model.Level = progress.level;
            _model.Medals = progress.medals;
            _model.KmH = SpeedLadder.KmH(progress.level);
            _model.NextZone = _rules.NextZone;
            _model.NeedKmH = SpeedLadder.KmH(SpeedLadder.RecommendedLevel(_rules.NextZone));
            _model.Hint = SpeedLadder.Hint(progress.level, _rules.NextZone);
            _model.Prize = _rules.Prize;
            _model.NextPrize = _rules.NextZone > _rules.ClearedZone && !_rules.GateShut ? GearTable.Prize(_rules.NextZone) : 0;
            _model.Sparks = progress.sparks;
            _model.SparksNeeded = SparkTable.Cost(progress.level);
            _model.LastStep = LastStep;
            _model.ZoneProgress = WayThrough(state);
            _model.Dwell = _rules.Dwell01;
            _model.Multiplier = (float)(GearTable.TrailFactor(progress.trailWorn) * GearTable.OverdriveFactor(progress.overdrive));
            _model.RingOn = state.Mode == RunnerMode.Ring;
            _model.RingAllowed = MayTrain(_rules.Phase) && RunnerMotion.RingAllowed(state);
            _model.StickX = stick.x;
            _model.StickY = stick.y;
            _model.StickOn = _parts.Touch.StickActive;
            _model.Tavi = new V3(feet.x, feet.y, feet.z);
            _model.OnPlatform = OnPlatform(_parts.Course, state);
            _model.SaveNotice = _parts.Progress.Notice;
            Place(state, danger);
            _parts.Interface.Show(_model);
            _parts.Interface.ShowCrew(_parts.CrewView.Shown);
        }

        /// <summary>Opens the panel of a run that has just ended.</summary>
        public void ShowResult()
        {
            var ranWith = new int[_parts.Crew.RanWith.Count];
            for (int i = 0; i < ranWith.Length; i++)
            {
                ranWith[i] = _parts.Crew.RanWith[i];
            }

            _result = new ResultModel
            {
                Banked = _rules.WasBanked,
                AtFence = _rules.AtFence,
                Cause = _rules.Cause,
                Prize = _rules.Payout,
                NextPairMissing = ProgressRules.NextPairMissing(_parts.Progress.Current),
                First = _rules.ClearedZone > 0 ? _parts.Crew.FirstAtArch((AreaId)(2 * _rules.ClearedZone - 1)) : NobodyYet,
                RanWith = ranWith
            };
            _parts.Interface.ShowResult(_result);
        }

        /// <summary>Tells whether the Spin Ring may be used in a part of the game.</summary>
        /// <param name="phase">The part.</param>
        /// <returns>True in the hall and on a plaza.</returns>
        public static bool MayTrain(RunPhase phase)
        {
            return phase == RunPhase.Hall || phase == RunPhase.Plaza;
        }

        /// <summary>Tells whether a runner is on a plaza and has not gone through its Go gate.</summary>
        /// <param name="course">The road.</param>
        /// <param name="state">The runner.</param>
        /// <returns>True there.</returns>
        public static bool OnPlatform(CourseMap course, in RunnerState state)
        {
            bool plaza = state.Area == AreaId.Plaza1 || state.Area == AreaId.Plaza2 || state.Area == AreaId.Plaza3;
            return plaza && state.M < course.Data(state.Area).go.lineM;
        }

        // The way ends at the arch, or at the fence that closes this build.
        private float WayThrough(in RunnerState state)
        {
            if (state.Area == AreaId.Hall)
            {
                return 0f;
            }

            if (_model.OnPlatform)
            {
                return 1f;
            }

            if (state.Area != AreaId.Zone1 && state.Area != AreaId.Zone2 && state.Area != AreaId.Zone3)
            {
                return 0f;
            }

            float closed = _parts.Course.ClosedTouchM(state.Area);
            return Mathf.Clamp01(state.M / (closed > 0f ? closed : _parts.Course.LengthOf(state.Area)));
        }

        // The anchors of the labels. A gate at (0, 0, 0) counts as none.
        private void Place(in RunnerState state, in DangerView danger)
        {
            _model.BankAt = default;
            _model.GoAt = state.Area == AreaId.Hall ? _gate : default;
            if (_model.OnPlatform)
            {
                AreaData plaza = _parts.Course.Data(state.Area);
                _model.BankAt = _parts.Course.ToWorld(state.Area, plaza.bank.m, plaza.bank.u);
                _model.GoAt = _parts.Course.ToWorld(state.Area, plaza.go.lineM, plaza.go.u);
            }

            // Klonk counts from the first moment of his ring until the boot is free. Past the last fence the arrow ends, for he never
            // follows there (LEVEL_DESIGN.md 4.2); a ring that he locked before still keeps its place free of labels.
            bool active = (danger.Marks != null && danger.Marks.Count > 0) || danger.BootDown;
            float dx = danger.Boot.X - state.Feet.X;
            float dz = danger.Boot.Z - state.Feet.Z;
            _model.DangerAt = danger.Boot;
            _model.DangerNear = active && state.Area == AreaId.Zone2 && dx * dx + dz * dz < DangerWithin * DangerWithin;
            _model.DangerPassed = state.Area == AreaId.Zone2 && state.M >= _lastFence;
            _model.ClearTop = _parts.Klonk.Lift > HighFrom && _parts.Klonk.Overhead(state);
        }
    }
}
