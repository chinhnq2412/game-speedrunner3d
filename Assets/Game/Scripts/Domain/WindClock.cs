using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The wind of a road with fans. LEVEL_DESIGN.md 4.4 and 4.9, GDD.md 7. One clock for all its columns: it begins as Tavi crosses the
    /// gate, in Gust Alley with a full gust, then gust and pause follow one another for ever. While it blows it carries everybody in a
    /// column sideways, on the ground and in the air. The wind itself knocks nobody out; who leaves the deck falls.
    /// </summary>
    public sealed class WindClock : DangerClock
    {
        // A step that ends this near to the end of a gust or of a pause ends it.
        private const double Tolerance = 1e-4;

        private readonly WindData _wind;
        private readonly AreaId _zone;
        private readonly double _gust;
        private readonly double _pause;
        private double _time;
        private bool _rests;

        /// <summary>Creates the clock.</summary>
        /// <param name="alley">Data of a zone with fans.</param>
        /// <param name="course">The course.</param>
        public WindClock(AreaData alley, ICourse course)
            : base(alley, course)
        {
            _wind = alley.wind;
            _gust = _wind.gust;
            _pause = (double)_wind.calm + _wind.spin;
            _zone = Road.Zone(Zone);
            Settle(_wind.from, StartOf(_wind, _wind.push.Length - 1) + _wind.length, zone => zone.wind != null && zone.wind.push != null && zone.wind.push.Length > 0);
            Restart();
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.None;

        /// <summary>Gets whether Tavi has crossed the gate and the wind blows and rests. Before that the air stands still.</summary>
        public bool Started { get; private set; }

        /// <summary>Gets the seconds since Tavi crossed the gate, in the wind's own time: fewer than his with calm dangers.</summary>
        public float Time => (float)_time;

        /// <summary>
        /// Gets what the wind does in this step, for the picture as well as for the runners: they are carried exactly while it blows. Before
        /// the gate was crossed it is calm and the next gust stays as far away as it will be then, or a whole pause where it begins at once.
        /// </summary>
        public WindPhase Phase { get; private set; }

        /// <summary>Gives the fan column at a place. A column begins on its first metre and ends just before its last one.</summary>
        /// <param name="wind">The wind of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the column from 0, -1 in a pocket.</returns>
        public static int ColumnAt(WindData wind, float m)
        {
            int column = (int)Math.Floor(((double)m - wind.from) / wind.every);
            bool inside = column >= 0 && column < wind.push.Length && m < StartOf(wind, column) + wind.length;
            return inside ? column : -1;
        }

        /// <summary>Gives the m at which a column begins.</summary>
        /// <param name="wind">The wind of the zone.</param>
        /// <param name="column">Index of the column from 0.</param>
        /// <returns>Metres along the zone.</returns>
        public static float StartOf(WindData wind, int column)
        {
            return wind.from + wind.every * column;
        }

        /// <summary>Gives the fan column at a place of the zone.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the column from 0, -1 in a pocket.</returns>
        public int ColumnAt(float m)
        {
            return ColumnAt(_wind, m);
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _time = 0.0;
            _rests = false;
            Started = false;
            Read();
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            Follow(tavi);
            if (!Started)
            {
                Started = Starts(tavi);
                Read();
                return;
            }

            // Under the panel it is calm, as Klonk stands still there: a gust that blows ends, for co-players are in it who count on its end,
            // and no other one follows until Tavi runs again.
            _rests = tavi.Mode == RunnerMode.KnockedOut || (_rests && tavi.Mode == RunnerMode.Scripted);
            if (!_rests || Phase.Blows)
            {
                _time += (double)dt * Pace;
                Read();
            }
        }

        /// <summary>The wind itself hits nobody.</summary>
        /// <param name="runner">Tavi or a co-player.</param>
        /// <returns>False.</returns>
        public override bool Hits(in RunnerState runner)
        {
            return false;
        }

        /// <inheritdoc/>
        public override V3 CauseOf(in RunnerState runner)
        {
            return runner.Feet;
        }

        /// <inheritdoc/>
        public override void Drift(in RunnerState runner, out float vx, out float vz)
        {
            vx = 0f;
            vz = 0f;
            int column = Phase.Blows && runner.Area == _zone ? ColumnAt(runner.M) : -1;
            if (column >= 0)
            {
                // A calm wind blows more slowly and for longer: the way of a whole gust stays the same.
                vx = -_wind.push[column] * _wind.speed * Pace;
            }
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            view.Wind = Speaks ? Phase : view.Wind;
            view.Pace = Pace;
        }

        // Everything follows from the time alone, so no error can grow.
        private void Read()
        {
            double first = _wind.first - _time;
            bool waits = first > Tolerance;
            double since = Math.Max(0.0, -first) % (_gust + _pause);
            since = since > _gust + _pause - Tolerance ? 0.0 : since;
            bool blows = Started && !waits && since < _gust - Tolerance;
            double next = waits ? first : Started && !blows ? _gust + _pause - since : _pause;
            Phase = new WindPhase
            {
                Blows = blows,
                EndsIn = blows ? (float)(_gust - since) : 0f,
                NextIn = blows ? 0f : (float)next,
                Spin01 = blows ? 1f : Started ? (float)Math.Max(0.0, Math.Min(1.0, 1.0 - next / _wind.spin)) : 0f
            };
        }
    }
}
