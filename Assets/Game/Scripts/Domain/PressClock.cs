using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The presses over a road. LEVEL_DESIGN.md 4.5, GDD.md 7. One clock for all pairs, each a little later than the one before it: open, a
    /// shake in which one may still pass, the drop, and closed. It begins as Tavi crosses the gate; a shutter before the first pair lifts
    /// after one full cycle, as that pair opens. A head that lands knocks out whoever is under it; one that is down is a wall.
    /// </summary>
    public sealed class PressClock : DangerClock
    {
        /// <summary>Metres between the floor and a head that is up, and the height below which it is felt: a runner with his cap.</summary>
        public const float HeadUp = 5.2f, Felt = 1.9f;

        /// <summary>Seconds in which a head rises.</summary>
        public const float Rises = 0.45f;

        // The rise begins so early that a head is as high as a runner when its pair opens: at the lowest level for these presses the way
        // through takes the whole opening. A moment more, so that rounding cannot decide.
        private const double Early = (Rises * Felt / HeadUp) + 0.001;

        // A step that ends this near to a change belongs to what follows.
        private const double Tolerance = 1e-4;

        // A runner gets no deeper than this into a head that is down before it pushes him out again.
        private const float Deepest = 1.2f;

        // Metres beside a runner from which the head throws him: far enough to have a direction on the middle of the road too.
        private const float Inside = 1f;

        private readonly PressData _press;
        private readonly AreaId _zone;
        private readonly float _zeroZ;
        private readonly float _length;
        private readonly float _gateM;
        private readonly float _middleU;
        private readonly float _halfU;

        // Its own bands behind the marks of the other dangers. The list never grows while the game runs.
        private readonly List<MarkArea> _marks;
        private double _time;

        // Tavi is not farther than the plaza behind the presses: he can still see the floor under them.
        private bool _near;

        /// <summary>Creates the clock.</summary>
        /// <param name="hall">Data of a zone with presses.</param>
        /// <param name="course">The course with that zone and the plaza before it on it.</param>
        public PressClock(AreaData hall, CourseMap course)
            : base(hall, course)
        {
            _press = hall.press ?? throw new ArgumentException("the zone has no presses", nameof(hall));
            _zone = Road.Zone(Zone);

            // Where the metres of the zone are those of the map: behind a ramp that is not so from its start.
            _zeroZ = course.ToWorld(_zone, _press.from, 0f).Z - _press.from;
            _length = course.LengthOf(_zone);
            _gateM = course.Data(Road.Behind(Zone - 1)).go.lineM;
            course.TryWidth(_zone, _press.from, out _middleU, out _halfU);
            _marks = new List<MarkArea>(_press.count + MostMarks);
            Settle(_press.from, StartOf(_press, _press.count - 1) + _press.length, zone => zone.press != null && zone.press.count > 0);
            Restart();
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.Press;

        /// <inheritdoc/>
        public override bool BeginsAnew => true;

        /// <summary>Gets whether Tavi has crossed the gate and the presses run.</summary>
        public bool Started { get; private set; }

        /// <summary>Gets the seconds since then in the presses' own time: fewer than his with calm dangers.</summary>
        public double Time => _time;

        /// <summary>Gets whether the shutter before the first pair is down. Nobody comes in then.</summary>
        public bool Shut => IsShut(_press, _time);

        /// <summary>Gives the seconds of a whole cycle.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <returns>Seconds.</returns>
        public static double CycleOf(PressData press)
        {
            return Exact(press.open) + Exact(press.shake) + Exact(press.drop) + Exact(press.down);
        }

        /// <summary>Tells whether the shutter is down at a time.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="time">Seconds since the start, <see cref="Time"/>.</param>
        /// <returns>False from the end of the first cycle on, and on a road without a shutter.</returns>
        public static bool IsShut(PressData press, double time)
        {
            return press.shutter && time < CycleOf(press) - Tolerance;
        }

        /// <summary>Gives the m at which a pair begins.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="pair">Index of the pair from 0.</param>
        /// <returns>Metres along the zone.</returns>
        public static float StartOf(PressData press, int pair)
        {
            return press.from + (press.every * pair);
        }

        /// <summary>Gives the pair over a place. A pair begins on its first metre and ends just before its last one.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the pair from 0, -1 in a rest.</returns>
        public static int PairAt(PressData press, float m)
        {
            int pair = (int)Math.Floor(((double)m - press.from) / press.every);
            return pair >= 0 && pair < press.count && m < StartOf(press, pair) + press.length ? pair : -1;
        }

        /// <summary>Gives the next pair that begins behind a place.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the pair from 0, -1 behind the start of the last one.</returns>
        public static int NextPair(PressData press, float m)
        {
            int pair = Math.Max(0, (int)Math.Floor(((double)m - press.from) / press.every) + 1);
            return pair < press.count ? pair : -1;
        }

        /// <summary>Tells what a pair does at a time. Everybody who looks at a press asks here: the picture, the crew and the rules.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="time">Seconds since the start, <see cref="Time"/>.</param>
        /// <param name="pair">Index of the pair from 0.</param>
        /// <returns>The phase. It tells nothing of the shutter.</returns>
        public static PressPhase PhaseOf(PressData press, double time, int pair)
        {
            double cycle = CycleOf(press);
            double since = (time - (Exact(press.lag) * pair)) % cycle;
            since = since < 0.0 ? since + cycle : since;
            since = since > cycle - Tolerance ? 0.0 : since;
            double shakes = Exact(press.open);
            double drops = shakes + Exact(press.shake);
            double lands = drops + Exact(press.drop);
            PressStep step = since < shakes - Tolerance ? PressStep.Open : since < drops - Tolerance ? PressStep.Shake : since < lands - Tolerance ? PressStep.Drop : PressStep.Down;
            double end = step == PressStep.Open ? shakes : step == PressStep.Shake ? drops : step == PressStep.Drop ? lands : cycle;
            bool passable = step == PressStep.Open || step == PressStep.Shake;
            return new PressPhase
            {
                Step = step,
                EndsIn = (float)(end - since),
                OpensIn = passable ? 0f : (float)(cycle - since),
                ClosesIn = passable ? (float)(drops - since) : 0f,
                Height = HeightAt(since, drops, lands, cycle)
            };
        }

        /// <summary>Tells whether the heads of a pair stop a runner: from the height of his cap in the drop until the pair opens.</summary>
        /// <param name="phase">What the pair does.</param>
        /// <returns>True while nobody can run in.</returns>
        public static bool Stops(in PressPhase phase)
        {
            return phase.Step == PressStep.Down || (phase.Step == PressStep.Drop && phase.Height < Felt);
        }

        /// <summary>Tells what a pair does in this step.</summary>
        /// <param name="pair">Index of the pair from 0.</param>
        /// <returns>The phase. Before the gate was crossed all pairs stand as at its start.</returns>
        public PressPhase PhaseOf(int pair)
        {
            return PhaseOf(_press, _time, pair);
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _time = 0.0;
            Started = false;
            _near = false;
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            Follow(tavi);
            if (!Started)
            {
                Started = HasBeacons ? Starts(tavi) : tavi.Area == _zone || (tavi.Area == Road.Behind(Zone - 1) && tavi.M >= _gateM);
                _near = Started;
                return;
            }

            _near = tavi.Area <= Road.Behind(Zone);
            // The heads are a machine: unlike Klonk and the wind they go on while Tavi is knocked out.
            _time += (double)dt * Pace;
        }

        /// <summary>
        /// Whoever is under a head as it lands. While the shutter is down nobody is in there by the rules: only co-players from before a free
        /// return, after which the presses begin anew, and they get away.
        /// </summary>
        /// <param name="runner">Tavi or a co-player, after this step's move.</param>
        /// <returns>True when the head knocks him out.</returns>
        public override bool Hits(in RunnerState runner)
        {
            if (runner.Area != _zone || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted || !Started || Shut)
            {
                return false;
            }

            int pair = PairAt(_press, runner.M);
            PressPhase phase = pair >= 0 ? PhaseOf(pair) : default;
            return phase.Step == PressStep.Drop && phase.Height < Felt;
        }

        /// <summary>A head throws him out sideways, to the wall that is nearer.</summary>
        /// <param name="runner">A runner that is hit in this step.</param>
        /// <returns>World point beside him, on the side of the other wall.</returns>
        public override V3 CauseOf(in RunnerState runner)
        {
            return Course.ToWorld(_zone, runner.M, runner.U >= 0f ? runner.U - Inside : runner.U + Inside);
        }

        /// <summary>The shutter while it is down, and heads that are down: nobody runs in, and who leans on them stands.</summary>
        /// <inheritdoc/>
        public override bool PushAside(ref float x, ref float z, ref float vx, ref float vz, float radius)
        {
            float m = z - _zeroZ;
            if (m <= -radius || m >= _length + radius)
            {
                return false;
            }

            if (m < Deepest && Shut)
            {
                return Stop(-radius, -1, ref z, ref vz);
            }

            for (int pair = 0; pair < _press.count; pair++)
            {
                float from = StartOf(_press, pair);
                float to = from + _press.length;
                if (m <= from - radius || m >= to + radius)
                {
                    continue;
                }

                // Whoever is under it as it falls is hit, not pushed.
                PressPhase phase = PhaseOf(pair);
                bool under = m >= from && m < to;
                if (!Stops(phase) || (under && phase.Step == PressStep.Drop))
                {
                    return false;
                }

                bool front = m - from < Deepest;
                return (front || to - m < Deepest) && Stop(front ? from - radius : to + radius, front ? -1 : 1, ref z, ref vz);
            }

            return false;
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            // One list for all dangers: the marks of the others stay, whoever wrote them last, and only those of these presses are written anew.
            TakeMarks(ref view, _marks);
            for (int pair = 0; _near && pair < _press.count; pair++)
            {
                PressPhase phase = PhaseOf(pair);
                if (phase.Step != PressStep.Open)
                {
                    _marks.Add(MarkOf(pair, phase));
                }
            }

            view.Presses = Speaks ? Started : view.Presses;
            view.PressTime = Speaks ? _time : view.PressTime;
            view.Pace = Pace;
        }

        // The threat keys under a pair, from the shake until its heads lift: a band over its whole length and the whole width of the floor.
        private MarkArea MarkOf(int pair, in PressPhase phase)
        {
            float half = _press.length * 0.5f;
            float middle = StartOf(_press, pair) + half;
            float lands = phase.Step == PressStep.Shake ? phase.ClosesIn + _press.drop : phase.Step == PressStep.Drop ? phase.EndsIn : 0f;
            return new MarkArea { Area = _zone, M = middle, U = _middleU, HalfM = half, HalfU = _halfU, TimeLeft = lands };
        }

        // Seconds as they are written in the data: a float of 1.7 is a little more, and after hours the pairs would be a step late.
        private static double Exact(float seconds)
        {
            return Math.Round((double)seconds, 5);
        }

        private bool Stop(float m, int side, ref float z, ref float vz)
        {
            z = _zeroZ + m;
            vz = side < 0 ? Math.Min(0f, vz) : Math.Max(0f, vz);
            return true;
        }

        // Falls faster and faster, lies still, and rises evenly. The rise begins in the closed time, see Early.
        private static float HeightAt(double since, double drops, double lands, double cycle)
        {
            double rising = since < drops ? since + Early : since - (cycle - Early);
            if (rising >= 0.0)
            {
                return (float)(HeadUp * Math.Min(1.0, rising / Rises));
            }

            double fall = Math.Min(1.0, (since - drops) / (lands - drops));
            return (float)(HeadUp * (1.0 - (fall * fall)));
        }
    }
}
