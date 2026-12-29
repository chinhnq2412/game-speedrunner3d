using System;
using System.Collections.Generic;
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

        // The numbers of a road that falls away and of Klonk in HudModel.Behind.
        private const int FallingRoad = 1, KlonkBehind = 2;

        // Metres Klonk is up when the plate at the top gives way to his head.
        private const float HighFrom = 0.6f;

        private readonly SessionParts _parts;
        private readonly RunRules _rules;
        private readonly RunnerMotion _tavi;
        private readonly SoundCaption _caption;
        private readonly V3 _gate;
        private readonly float _lastFence;
        private readonly ZoneCard[] _zones = new ZoneCard[Road.ZoneCount];
        private HudModel _model;
        private ResultModel _result;

        /// <summary>Creates the presenter.</summary>
        /// <param name="parts">The session's parts.</param>
        /// <param name="rules">The rules.</param>
        /// <param name="tavi">Tavi's motor.</param>
        /// <param name="caption">The picture of the warning sounds.</param>
        public HudPresenter(SessionParts parts, RunRules rules, RunnerMotion tavi, SoundCaption caption)
        {
            _caption = caption ?? throw new ArgumentNullException(nameof(caption));
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _tavi = tavi ?? throw new ArgumentNullException(nameof(tavi));
            Deeds = new Deeds(parts.Course.Data(AreaId.Zone1));
            OverdriveTiers = DistrictLight.TiersUpTo(parts.Course.LastZone);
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

        /// <summary>Gets or sets whether the last finish was the first one ever. The rules say so in one step only, and the panel comes later.</summary>
        public bool FirstFinish { get; set; }

        /// <summary>Gets what the player has done so far, for the coach marks. The session tells it.</summary>
        public Deeds Deeds { get; }

        /// <summary>Gets how many tiers of Overdrive this version offers: the next one would open zones that are not there yet.</summary>
        public int OverdriveTiers { get; }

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
            _model.OverdriveLevel = ProgressRules.NextOverdriveLevel(progress, OverdriveTiers);
            _model.OverdriveNow = (float)GearTable.OverdriveFactor(progress.overdrive);
            _model.OverdriveThen = (float)GearTable.OverdriveFactor(progress.overdrive + 1);
            _model.Safety = _rules.Safety;
            _model.Bars = _rules.Battery.Bars;
            _model.BarsFull = _rules.Battery.AtStart;
            _model.Beacon = _rules.Battery.Lit;
            _model.Beacons = _rules.Battery.Beacons;
            _model.Caption = progress.soundCaptions ? _caption.Kind : SoundCaption.None;
            _model.CaptionSide = _caption.Side;
            _model.StepsTaken = Deeds.StepsTaken;
            _model.GapsCleared = Deeds.GapsCleared;
            _model.GapAhead = Deeds.GapAhead;
            _model.ViewTurns = Deeds.ViewTurns;
            FillZones(progress);
            Place(state, danger);
            PlaceBehind(state);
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
                Zone = _rules.NextZone,
                Prize = _rules.Payout,
                NextPairMissing = ProgressRules.NextPairMissing(_parts.Progress.Current),
                First = _rules.ClearedZone > 0 ? _parts.Crew.FirstAtArch(Road.Zone(_rules.ClearedZone)) : NobodyYet,
                RanWith = ranWith,
                Finished = _rules.Finished,
                FirstFinish = _rules.Finished && FirstFinish,
                Seconds = _rules.Finished ? _rules.ZoneTimes[_rules.ClearedZone - 1] : 0f,
                Level = _parts.Progress.Current.level
            };
            _parts.Interface.ShowResult(_result);
        }

        /// <summary>Tells whether a zone of the map is part of this version.</summary>
        /// <param name="course">The road.</param>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>True when it can be played.</returns>
        public static bool InThisVersion(CourseMap course, int zone)
        {
            return zone >= 1 && zone <= course.LastZone;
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
            return Road.IsPlaza(state.Area) && state.M < course.Data(state.Area).go.lineM;
        }

        private void FillZones(ProgressData progress)
        {
            _model.Zones = _zones;
            bool playTest = _parts.Progress.PlayTest;
            for (int i = 0; i < _zones.Length; i++)
            {
                int zone = i + 1;
                bool built = InThisVersion(_parts.Course, zone);
                _zones[i] = new ZoneCard
                {
                    Prize = GearTable.Prize(zone),
                    Fee = StartRules.Fee(zone, playTest),
                    NeedKmH = SpeedLadder.KmH(SpeedLadder.RecommendedLevel(zone)),
                    Hint = SpeedLadder.Hint(progress.level, zone),
                    Built = built,
                    Open = built && StartRules.MayStartAt(progress, zone, playTest),
                    Cleared = built && i < progress.zones.Length && progress.zones[i].cleared
                };
            }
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

            if (!Road.IsZone(state.Area))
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
            // follows there (LEVEL_DESIGN.md 4.2); a ring that he locked before still keeps its place free of labels. In zone 9 he sits on a
            // portal first and then comes from behind: this arrow, which leads round a boot, never speaks of him there.
            bool active = KlonkClock.TryRing(danger, out _) || danger.BootDown;
            float dx = danger.Boot.X - state.Feet.X;
            float dz = danger.Boot.Z - state.Feet.Z;
            _model.DangerAt = danger.Boot;
            _model.DangerNear = active && state.Area == AreaId.Zone2 && dx * dx + dz * dz < DangerWithin * DangerWithin;
            _model.DangerPassed = state.Area == AreaId.Zone2 && state.M >= _lastFence;
            _model.ClearTop = _parts.Klonk.Lift > HighFrom && _parts.Klonk.Overhead(state);
            TyreClock tyres = _parts.TyresAt(state.Area);
            if (tyres != null)
            {
                PlaceTyre(state, tyres);
            }

            foreach (DangerClock clock in _parts.Dangers)
            {
                if (clock is SwingClock swing && swing.TryThreat(state, out V3 pad))
                {
                    _model.DangerNear = true;
                    _model.DangerAt = pad;
                }
            }
        }

        // What comes from behind is told in metres. Who is knocked out has nothing left to run from.
        private void PlaceBehind(in RunnerState state)
        {
            _model.Behind = 0;
            _model.BehindMetres = 0f;
            if (_rules.Phase == RunPhase.KnockOut || _rules.Phase == RunPhase.Result)
            {
                return;
            }

            foreach (DangerClock danger in _parts.Dangers)
            {
                if (danger is FadeClock fade && fade.TryBehind(state, out float metres))
                {
                    _model.Behind = FallingRoad;
                    _model.BehindMetres = metres;
                }
                else if (danger is ChaseClock chase && chase.TryBehind(state, out metres))
                {
                    _model.Behind = KlonkBehind;
                    _model.BehindMetres = metres;
                }
            }
        }

        // The nearest tyre that still comes down to Tavi. One that is past him goes away and warns no more.
        private void PlaceTyre(in RunnerState state, TyreClock clock)
        {
            _model.DangerNear = false;
            float nearest = DangerWithin * DangerWithin;
            IReadOnlyList<TyreBody> tyres = clock.Bodies;
            for (int i = 0; clock.Started && i < tyres.Count; i++)
            {
                TyreBody tyre = tyres[i];
                float dm = tyre.M - state.M;
                float du = tyre.U - state.U;
                float away = dm * dm + du * du;
                if (tyre.Stage == TyreStage.Rolling && dm > 0f && away < nearest)
                {
                    nearest = away;
                    _model.DangerNear = true;
                    _model.DangerAt = _parts.Course.ToWorld(state.Area, tyre.M, tyre.U);
                }
            }
        }
    }
}
