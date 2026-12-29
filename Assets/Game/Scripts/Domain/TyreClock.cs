using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What a tyre does.</summary>
    public enum TyreStage
    {
        /// <summary>Hangs in the launcher over the crest and drops to the ramp at the end.</summary>
        Hanging,

        /// <summary>Rolls down its lane.</summary>
        Rolling,

        /// <summary>One of the two outer tyres of a row: the grabber pulls it up.</summary>
        Lifted,

        /// <summary>Sinks into the snow at the foot of the ramp.</summary>
        Sinking
    }

    /// <summary>One tyre in this step.</summary>
    public struct TyreBody
    {
        /// <summary>Number of its row since the gate, from 0, and its lane, from 1.</summary>
        public int Row, Lane;

        /// <summary>What it does.</summary>
        public TyreStage Stage;

        /// <summary>Middle of the place where it stands on the ramp, and how high it is above that place; below 0 it sinks.</summary>
        public float M, U, Lift;

        /// <summary>How far it has turned since the launcher, in radians.</summary>
        public float Rolled;
    }

    /// <summary>
    /// The rolling tyres of a hill. LEVEL_DESIGN.md 4.3 and 4.9, GDD.md 7. A row of three starts every 3.4 s and rolls down at 9 m/s, two
    /// lanes stay free; the order of the rows is a loop that starts at the gate, when Tavi crosses it. From the grabber on, where the hill
    /// has one, only the middle tyre of a row rolls on. The body of a tyre knocks out; the band in front of it only warns.
    /// </summary>
    public sealed class TyreClock : DangerClock
    {
        /// <summary>Metres that a tyre hangs above the ramp in the launcher, and that the grabber pulls one up.</summary>
        public const float HangHeight = 4.6f;

        /// <summary>Most tyres at one time; the picture has room for so many.</summary>
        public const int MostTyres = 18;

        // Seconds of the drop out of the launcher and of the pull of the grabber.
        private const float DropTime = 0.45f;
        private const float LiftTime = 0.5f;

        // The way on which a tyre sinks. It ends where the front of the tyre would come onto the flat apron, which is a safe place.
        private const float SinkWay = 2.9f;

        // The body of a runner: a line upright from here to there above the feet, and the radius of the course around it.
        private const float BodyFrom = 0.4f;
        private const float BodyTo = 1.3f;

        private const float ShortestBand = 0.5f;
        private const float CauseHalf = 1.2f;

        private readonly TyreData _tyres;
        private readonly LaneData _lanes;
        private readonly AreaId _zone;
        private readonly int[][] _loop;
        private readonly float _radius;
        private readonly float _reach;
        private readonly float _reachDown;
        private readonly float _reachSide;
        private readonly float _bandTime;
        private readonly float _cos;
        private readonly float _sin;
        private readonly List<TyreBody> _bodies = new List<TyreBody>(MostTyres);
        private readonly List<MarkArea> _bands = new List<MarkArea>(MostTyres);
        private readonly List<MarkArea> _shown = new List<MarkArea>(MostMarks);
        private readonly List<V3> _middles = new List<V3>(MostTyres);
        private double _time;
        private bool _stands;
        private int _firstRow;

        /// <summary>Creates the clock.</summary>
        /// <param name="hill">Data of a zone with tyres.</param>
        /// <param name="course">The course.</param>
        public TyreClock(AreaData hill, ICourse course)
            : base(hill, course)
        {
            _tyres = hill.tyres;
            _lanes = HillShelter.LanesOf(hill);
            _zone = Road.Zone(Zone);
            _loop = Array.ConvertAll(_tyres.loop, row => Lanes(row, _lanes.count));
            _radius = _tyres.diameter * 0.5f;
            _reach = _radius + CourseMap.RunnerRadius;

            // Whose middle is beside the band is safe: the band is a promise, and it fills the lane.
            _reachSide = Math.Min(_tyres.width * 0.5f + CourseMap.RunnerRadius, _lanes.width * 0.5f);
            _bandTime = _tyres.bandLength / _tyres.speed;
            double angle = hill.ramp.degrees * Math.PI / 180.0;
            _cos = (float)Math.Cos(angle);
            _sin = (float)Math.Sin(angle);

            // Below a tyre it is the head that is touched first: so far down the hill from the middle of the tyre.
            float below = _radius - BodyTo * _cos;
            _reachDown = BodyTo * _sin + (float)Math.Sqrt(_reach * _reach - below * below);
            Settle(hill.ramp.from, _tyres.spawnM, zone => zone.tyres != null && zone.tyres.loop != null && zone.tyres.loop.Length > 0);
            Restart();
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.Tyre;

        /// <summary>Gets the lanes in which they roll.</summary>
        public LaneData OnLanes => _lanes;

        /// <summary>Gets whether Tavi has crossed the gate and the tyres roll. Before that they stand where the design starts them.</summary>
        public bool Started { get; private set; }

        /// <summary>Gets the seconds since Tavi crossed the gate, in the tyres' own time: fewer than his with calm dangers.</summary>
        public float Time => (float)_time;

        /// <summary>Gets all tyres that can be seen in this step, the lowest row first.</summary>
        public IReadOnlyList<TyreBody> Bodies => _bodies;

        /// <summary>Gives where a row is now. Before it starts it counts as on its way to the launcher, above the crest.</summary>
        /// <param name="row">Number of the row since the gate, from 0.</param>
        /// <returns>m along the road; it falls by 9 m in every second.</returns>
        public float PlaceOf(int row)
        {
            return (float)(_tyres.spawnM - _tyres.speed * (_time - StartOf(row)));
        }

        /// <summary>Gives the lanes of a row, from left to right. The middle one of them is the tyre that rolls past the grabber.</summary>
        /// <param name="row">Number of the row since the gate, from 0.</param>
        /// <returns>Numbers of the lanes, from 1.</returns>
        public IReadOnlyList<int> LanesOf(int row)
        {
            return _loop[row % _loop.Length];
        }

        /// <summary>Gives the world point of the middle of a tyre. It stands square on the ramp, so it leans downhill.</summary>
        /// <param name="tyre">The tyre.</param>
        /// <returns>The point.</returns>
        public V3 MiddleOf(in TyreBody tyre)
        {
            V3 ground = Course.ToWorld(_zone, tyre.M, tyre.U);
            float height = _radius + tyre.Lift;
            return new V3(ground.X, ground.Y + height * _cos, ground.Z - height * _sin);
        }

        /// <summary>Gives how strongly a tyre of this hill is drawn once Tavi has passed it, as Klonk is: full at 1.5 m behind Tavi, 30% from 3 m.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="tyre">The tyre.</param>
        /// <returns>0.3 to 1. Its band never fades.</returns>
        public float OpacityOf(in RunnerState tavi, in TyreBody tyre)
        {
            return Behind(tavi.Area == _zone ? tavi.M - tyre.M : tavi.Area > _zone ? float.MaxValue : 0f);
        }

        /// <summary>The same for a tyre of zone 3, for whoever has no clock at hand.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="tyre">The tyre.</param>
        /// <returns>0.3 to 1. Its band never fades.</returns>
        public static float Opacity(in RunnerState tavi, in TyreBody tyre)
        {
            return tavi.Area == AreaId.Plaza3 ? Behind(float.MaxValue) : Behind(tavi.Area == AreaId.Zone3 ? tavi.M - tyre.M : 0f);
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _time = 0.0;
            _stands = false;
            _firstRow = 0;
            Started = false;
            Place();
        }

        /// <summary>
        /// Lets the tyres roll again after a hit: Tavi no longer lies in front of one, he drops in at the start of the zone (free return of
        /// the Safety bar), and the run goes on.
        /// </summary>
        public void RollOn()
        {
            _stands = false;
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            Follow(tavi);
            if (!Started)
            {
                Started = Starts(tavi);
                return;
            }

            // From the hit on they stand, as Klonk does under the panel: the one that hit Tavi would roll over him, for he lies in front
            // of it. Between the tap on the panel and the cut to the hall the hill is still in the picture, and they stand on.
            _stands = tavi.Mode == RunnerMode.KnockedOut || (_stands && tavi.Mode == RunnerMode.Scripted);
            if (!_stands)
            {
                _time += dt * Pace;
                Place();
            }
        }

        /// <inheritdoc/>
        public override bool Hits(in RunnerState runner)
        {
            return Toucher(runner) >= 0;
        }

        /// <summary>
        /// Gives the point on the axle of the tyre that touches a runner: who is hit in front of it is thrown straight down the hill.
        /// </summary>
        /// <param name="runner">The runner.</param>
        /// <returns>World point; the feet of the runner when no tyre touches it.</returns>
        public override V3 CauseOf(in RunnerState runner)
        {
            int tyre = Toucher(runner);
            if (tyre < 0)
            {
                return runner.Feet;
            }

            float side = Math.Max(-CauseHalf, Math.Min(CauseHalf, runner.U - _bodies[tyre].U));
            return Course.ToWorld(_zone, _bodies[tyre].M, _bodies[tyre].U + side);
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            // Marks of another danger stay; what this clock wrote in the step before goes.
            TakeMarks(ref view, _shown);
            for (int i = 0; Started && i < _bands.Count; i++)
            {
                _shown.Add(_bands[i]);
            }

            _middles.Clear();
            for (int i = 0; Started && i < _bodies.Count; i++)
            {
                if (_bodies[i].Stage == TyreStage.Rolling)
                {
                    _middles.Add(MiddleOf(_bodies[i]));
                }
            }

            view.Tyres = Speaks ? _middles : view.Tyres;
            view.Pace = Pace;
        }

        // The tyre that touches a runner, or -1. A tyre stands square on the ramp and a runner upright, so they are compared in the side
        // view of the ramp: below a tyre the runner's head comes near it first, above it there is more room. Under a tyre that jumps off
        // a roof somebody can stand.
        private int Toucher(in RunnerState runner)
        {
            // The two aprons are safe, and so is the room under a roof.
            if (!Started || runner.Area != _zone || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted
                || runner.M < Area.ramp.from || runner.M > _tyres.spawnM || HillShelter.Covers(Area, runner.M, runner.U))
            {
                return -1;
            }

            float feet = runner.Feet.Y - Course.ToWorld(_zone, runner.M, runner.U).Y;
            for (int i = 0; i < _bodies.Count; i++)
            {
                TyreBody tyre = _bodies[i];
                float along = tyre.M - runner.M;
                float middle = _radius + tyre.Lift;
                float nearest = Math.Max(feet + BodyFrom, Math.Min(feet + BodyTo, along * _sin + middle * _cos));
                float ahead = along - nearest * _sin;
                float above = middle - nearest * _cos;
                if (Math.Abs(tyre.U - runner.U) <= _reachSide && middle > 0f && ahead * ahead + above * above < _reach * _reach)
                {
                    return i;
                }
            }

            return -1;
        }

        // All tyres and bands of this moment. Their places follow from the time alone, so no error can grow.
        private void Place()
        {
            _bodies.Clear();
            _bands.Clear();
            float foot = Area.ramp.from + _radius;
            for (int row = _firstRow; StartOf(row) - _bandTime <= _time; row++)
            {
                float m = PlaceOf(row);
                if (m <= foot)
                {
                    _firstRow = row + 1;
                    continue;
                }

                int[] lanes = _loop[row % _loop.Length];
                for (int i = 0; i < lanes.Length; i++)
                {
                    bool rollsOn = i == lanes.Length / 2;
                    float seconds = rollsOn ? 0f : (_tyres.grabM - m) / _tyres.speed;
                    if (seconds < LiftTime)
                    {
                        _bodies.Add(BodyAt(row, lanes[i], m, foot, Math.Max(0f, seconds)));
                        AddBands(lanes[i], m, rollsOn ? Area.ramp.from : Math.Max(Area.ramp.from, _tyres.grabM - _reachDown));
                    }
                }
            }
        }

        // m is where a tyre is that has always rolled: above the launcher while it still hangs there.
        private TyreBody BodyAt(int row, int lane, float m, float foot, float lifted)
        {
            var tyre = new TyreBody { Row = row, Lane = lane, Stage = TyreStage.Rolling, M = Math.Min(m, _tyres.spawnM), U = HillShelter.LaneU(_lanes, lane) };
            if (m > _tyres.spawnM)
            {
                float drop = Math.Max(0f, 1f - (m - _tyres.spawnM) / _tyres.speed / DropTime);
                tyre.Stage = TyreStage.Hanging;
                tyre.Lift = HangHeight * (1f - drop * drop);
            }
            else if (lifted > 0f)
            {
                tyre.Stage = TyreStage.Lifted;
                tyre.M = _tyres.grabM;
                tyre.Lift = HangHeight * Timeline.Ease(lifted / LiftTime);
            }
            else if (m < foot + SinkWay)
            {
                float share = (foot + SinkWay - m) / SinkWay;
                tyre.Stage = TyreStage.Sinking;
                tyre.Lift = -_tyres.diameter * share * share;
            }
            else
            {
                tyre.Lift = HillShelter.RideOver(Area, lane, m);
            }

            tyre.Rolled = (_tyres.spawnM - tyre.M) / _radius;
            return tyre;
        }

        // The band runs 13.5 m down the lane from the tyre, never over a shelter and never where the tyre does not come.
        private void AddBands(int lane, float m, float last)
        {
            float from = Math.Max(last, m - _tyres.bandLength);
            float to = Math.Min(m, _tyres.spawnM);
            foreach (ShelterData shelter in HillShelter.SheltersOf(Area))
            {
                if (shelter.lane == lane && shelter.m < to && shelter.m + shelter.length > from)
                {
                    AddBand(lane, m, from, shelter.m);
                    from = shelter.m + shelter.length;
                }
            }

            AddBand(lane, m, from, to);
        }

        private void AddBand(int lane, float m, float from, float to)
        {
            if (to - from >= ShortestBand)
            {
                _bands.Add(new MarkArea
                {
                    Area = _zone,
                    M = (from + to) * 0.5f,
                    U = HillShelter.LaneU(_lanes, lane),
                    HalfM = (to - from) * 0.5f,
                    HalfU = _lanes.width * 0.5f,
                    TimeLeft = (m - to) / _tyres.speed
                });
            }
        }

        // Seconds after the gate at which a row leaves the launcher; below 0 for the rows that are on the ramp already.
        private double StartOf(int row)
        {
            int rolling = _tyres.startM.Length;
            return row < rolling ? ((double)_tyres.startM[row] - _tyres.spawnM) / _tyres.speed : _tyres.firstSpawn + (row - rolling) * (double)_tyres.period;
        }

        private static int[] Lanes(string row, int count)
        {
            var lanes = new int[row.Length];
            for (int i = 0; i < lanes.Length; i++)
            {
                lanes[i] = row[i] - '0';
                if (lanes[i] < 1 || lanes[i] > count || (i > 0 && lanes[i] <= lanes[i - 1]))
                {
                    throw new ArgumentException("the lanes of a row of tyres must rise from 1 to " + count + ", not '" + row + "'", nameof(row));
                }
            }

            return lanes;
        }
    }
}
