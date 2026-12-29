using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The belts of Belt Town: the keys that travel, the rollers at the entries, and the lamps over the belts with the lines of light along
    /// their edges, and the lids over the hatches out of which co-players come. It shows <see cref="BeltClock"/> and decides nothing. Lamps and lines lie in one mesh and are told apart by a number: a
    /// belt has one, and what its lamp says its lines say too.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BeltView : ZoneView
    {
        /// <summary>Seconds of one blink of the lamp over the belt that helps next, half of them lit: fewer than three in a second.</summary>
        public const float Blink = 0.4f;

        // The lid of a hatch: how far it opens, the seconds for it and for falling shut, and from the hinge to the middle of the hatch. It opens for
        // whoever is below the floor so near to it, and stays open until nobody is within the longer way.
        private const float LidOpen = 105f, LidOpens = 0.12f, LidShuts = 0.35f, HingeToMiddle = 0.64f, ComesUp = 0.9f, IsAway = 1.5f, Below = 0.02f;

        // Metres from Tavi to a block from which its lamps are not heard yet.
        private const float HeardWithin = 40f;

        // Turns of a roller in a second. Its top comes towards the runner: that way throws him back.
        private const float RollerTurns = 0.8f;

        // The keys are written while Tavi is so near before the belts or behind them, metres. Farther away nobody can read a sign on them.
        private const float SeenBefore = 120f, SeenBehind = 60f;

        // No belt goes on so many metres in one step.
        private const double MostOfAStep = 1.0;

        [Tooltip("Mesh with the lamps over the belts and the lines along them, SR_Lamp.")]
        [SerializeField] private LampFaces _lamps;
        [Tooltip("The roller at the entry of each block, in their order.")]
        [SerializeField] private Transform[] _rollers = Array.Empty<Transform>();
        [Tooltip("The lids of the hatches in the rests. The hinge is the pivot.")]
        [SerializeField] private Transform[] _lids = Array.Empty<Transform>();

        private BeltClock _clock;
        private BeltData _belts;
        private CourseMap _course;
        private Quaternion[] _rests = Array.Empty<Quaternion>();
        private double[] _waysBefore = Array.Empty<double>();
        private double[] _ways = Array.Empty<double>();
        private bool[] _warned = Array.Empty<bool>();
        private Quaternion[] _lidRests = Array.Empty<Quaternion>();
        private Vector3[] _hatches = Array.Empty<Vector3>();
        private bool[] _opens = Array.Empty<bool>();
        private float[] _openBefore = Array.Empty<float>();
        private float[] _open = Array.Empty<float>();
        private int _lanes;
        private float _width;
        private double _before;
        private double _now;
        private float _turnBefore;
        private float _turn;
        private float _from;
        private float _to;
        private bool _still;
        private bool _near;

        /// <summary>Gets the lamps. That of a belt has the number of its block times the lanes, plus its lane from 0.</summary>
        public LampFaces Lamps => _lamps;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="lamps">The lamps and the lines.</param>
        /// <param name="rollers">The rollers, in the order of the blocks.</param>
        /// <param name="lids">The lids of the hatches.</param>
        public void Configure(int zone, LampFaces lamps, Transform[] rollers, Transform[] lids)
        {
            SetZone(zone);
            _lamps = lamps;
            _rollers = rollers;
            _lids = lids;
        }

        /// <summary>Tells how far the lid of a hatch is open.</summary>
        /// <param name="hatch">Its number.</param>
        /// <returns>0 shut to 1 open.</returns>
        public float OpenOf(int hatch)
        {
            return _open[hatch];
        }

        /// <summary>Tells how a roller stands in the last picture.</summary>
        /// <param name="block">Its block from 0.</param>
        /// <returns>Its rotation.</returns>
        public Quaternion RollerOf(int block)
        {
            return _rollers[block].localRotation;
        }

        /// <summary>Gives what the lamp over a belt says.</summary>
        /// <param name="phase">What the block does.</param>
        /// <param name="lane">The belt, counted from 1 on the left.</param>
        /// <param name="warn">Seconds from the warning to the change.</param>
        /// <param name="still">With less motion the lamp is lit without blinking.</param>
        /// <returns>The sign.</returns>
        public static LampSign SignOf(in BeltPhase phase, int lane, float warn, bool still)
        {
            if (lane == phase.Helps)
            {
                return LampSign.Helps;
            }

            if (lane != phase.Next || !phase.Warns)
            {
                return LampSign.Dark;
            }

            // The first blink begins with the warning.
            bool lit = still || Mathf.Repeat(warn - phase.ChangesIn, Blink) < Blink * 0.5f;
            return lit ? LampSign.HelpsNext : LampSign.Dark;
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            _clock = Array.Find(dangers, danger => danger is BeltClock && danger.Zone == Road.NumberOf(Area)) as BeltClock;
            _belts = course.Data(Area).belts;
            PartData road = Array.Find(course.Data(Area).parts, part => part.lanes > 0 && part.m[0] <= _belts.blocks[0].m && part.m[1] > _belts.blocks[0].m);
            _lanes = road.lanes;
            _width = road.width;
            int belts = _belts.blocks.Length * _lanes;
            if (_clock == null || _lamps == null || _rollers.Length != _belts.blocks.Length || Array.IndexOf(_rollers, null) >= 0 || Array.IndexOf(_lids, null) >= 0 || belts > LampFaces.Most)
            {
                throw new MissingReferenceException("BeltView needs the clock of the belts, the lamps, one roller for each block, and not more belts than SR/Lamp knows. Build the world again.");
            }

            _course = course;
            BeltBlockData last = _belts.blocks[_belts.blocks.Length - 1];
            _from = course.ToWorld(Area, _belts.blocks[0].m, 0f).Z - SeenBefore;
            _to = course.ToWorld(Area, last.m + last.length, 0f).Z + SeenBehind;
            _ways = new double[belts];
            _waysBefore = new double[belts];
            _warned = new bool[_belts.blocks.Length];
            _rests = Array.ConvertAll(_rollers, roller => roller.localRotation);
            _lidRests = Array.ConvertAll(_lids, lid => lid.localRotation);
            _hatches = Array.ConvertAll(_lids, lid => lid.position + (HingeToMiddle * lid.forward));
            _opens = new bool[_lids.Length];
            _openBefore = new float[_lids.Length];
            _open = new float[_lids.Length];
            _lamps.Prepare();
        }

        /// <inheritdoc/>
        public override void See(CrewDirector crew)
        {
            for (int hatch = 0; hatch < _hatches.Length; hatch++)
            {
                Vector3 at = _hatches[hatch];
                bool stays = false;
                for (int id = 0; id < crew.Crew.Count; id++)
                {
                    RunnerState state = crew.Crew[id].State;
                    float x = state.Feet.X - at.x, z = state.Feet.Z - at.z;
                    float away = (x * x) + (z * z);
                    bool rises = state.Mode == RunnerMode.Scripted && state.Feet.Y < at.y - Below;
                    stays |= crew.Crew[id].Drawn && away < (rises ? ComesUp * ComesUp : _opens[hatch] ? IsAway * IsAway : 0f);
                }

                _opens[hatch] = stays;
            }
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            Record(tavi, _still, 0f);
            for (int hatch = 0; hatch < _open.Length; hatch++)
            {
                _open[hatch] = _opens[hatch] ? 1f : 0f;
            }

            Hold();
            for (int block = 0; block < _warned.Length; block++)
            {
                _warned[block] = _clock.PhaseOf(block).Warns;
            }
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            Hold();
            _now = _clock.Time;
            _still = lessMotion;
            _near = tavi.Feet.Z > _from && tavi.Feet.Z < _to;

            // It turns before the clock begins, too, and as slowly as the belts run.
            _turn += _still ? 0f : RollerTurns * dt * _clock.Pace;
            for (int hatch = 0; hatch < _open.Length; hatch++)
            {
                _open[hatch] = Mathf.Clamp01(_open[hatch] + (_opens[hatch] ? dt / LidOpens : -dt / LidShuts));
            }

            for (int belt = 0; belt < _ways.Length; belt++)
            {
                _ways[belt] = _clock.WayOf(belt / _lanes, 1 + (belt % _lanes));

                // Begun anew, by a return or by "Calm dangers": the picture does not run back all that way.
                if (Math.Abs(_ways[belt] - _waysBefore[belt]) > MostOfAStep)
                {
                    _waysBefore[belt] = _ways[belt];
                }
            }

            // The keys go with the step, so that a foot finds the one that it stands on.
            Carry(1f);
        }

        /// <inheritdoc/>
        public override void Hold()
        {
            _before = _now;
            _turn -= Mathf.Floor(_turn);
            _turnBefore = _turn;
            Array.Copy(_ways, _waysBefore, _ways.Length);
            Array.Copy(_open, _openBefore, _open.Length);
        }

        /// <inheritdoc/>
        public override void Present(float share, V3 eye)
        {
            // Begun anew: there is no way back to the start.
            bool anew = _now < _before;
            double time = anew ? _now : _before + ((_now - _before) * share);
            for (int block = 0; block < _belts.blocks.Length; block++)
            {
                BeltPhase phase = BeltClock.PhaseOf(_belts, time, block);
                for (int lane = 1; lane <= _lanes; lane++)
                {
                    _lamps.Set((block * _lanes) + lane - 1, SignOf(phase, lane, _belts.warn, _still), 0f);
                }

                _rollers[block].localRotation = _rests[block] * Quaternion.Euler(-360f * Mathf.Lerp(_turnBefore, _turn, share), 0f, 0f);
            }

            for (int hatch = 0; hatch < _lids.Length; hatch++)
            {
                _lids[hatch].localRotation = _lidRests[hatch] * Quaternion.Euler(-LidOpen * Mathf.Lerp(_openBefore[hatch], _open[hatch], share), 0f, 0f);
            }

            _lamps.Show();
            Carry(anew ? 1f : share);
        }

        /// <summary>The lamps of the block in which Tavi is, or of the next one before him, tick as the warning begins.</summary>
        /// <inheritdoc/>
        public override bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            cue = default;
            bool found = false;
            bool there = _clock.Started && tavi.Area == Area && tavi.Mode != RunnerMode.KnockedOut && tavi.Mode != RunnerMode.Scripted;
            int his = BeltClock.BlockAt(_belts, tavi.M);
            his = his < 0 ? BeltClock.NextBlock(_belts, tavi.M) : his;
            for (int block = 0; block < _warned.Length; block++)
            {
                BeltPhase phase = _clock.PhaseOf(block);
                bool begins = phase.Warns && !_warned[block];
                _warned[block] = phase.Warns;
                if (!begins || !there || block != his || _belts.blocks[block].m - tavi.M > HeardWithin)
                {
                    continue;
                }

                // It sounds from the belt that helps next.
                float m = Mathf.Max(tavi.M, _belts.blocks[block].m);
                found = true;
                cue = new ZoneCue
                {
                    Sound = SoundBoard.BeltTick,
                    Caption = SoundCaption.Belt,
                    At = _course.ToWorld(Area, m, BeltClock.MiddleOf(phase.Next, _width, _lanes)),
                    Seconds = SoundCaption.BeltTickSounds,
                    Pace = _clock.Pace
                };
            }

            return found;
        }

        // The floor writes its keys for the last step. The picture lies a part of a step behind.
        private void Carry(float share)
        {
            if (Floor == null || !_near)
            {
                return;
            }

            for (int belt = 0; belt < _ways.Length; belt++)
            {
                int block = belt / _lanes;
                int lane = 1 + (belt % _lanes);
                float behind = (float)((_ways[belt] - _waysBefore[belt]) * (1f - share));
                Floor.Carry(Area, block, lane, _ways[belt], _clock.PhaseOf(block).Helps == lane, behind);
            }
        }
    }
}
