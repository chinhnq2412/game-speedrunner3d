using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Finds the way through the wind of a zone for the automatic player, in one of the two ways the zone is made for: it waits in each pocket for
    /// the pause, or it keeps running and leans into the wind. Whoever waits leans as well when a gust catches him. It only steers.
    /// </summary>
    public sealed class WindPilot
    {
        /// <summary>From this level on it leans, below it waits.</summary>
        public const int LeansFrom = 10;

        // Seconds that his legs need to begin to lean.
        private const float LeanTime = 0.08f;

        // Where he waits: metres before a column. Seconds of a crossing that may lie in the next gust, and seconds into the pause up to which
        // one goes who is too slow for it.
        private const float StopsBefore = 0.5f, GustAtEnd = 0.08f, StillEarly = 0.1f;

        // How fast he goes over to his line, for each metre beside it, and at most as a share of his speed.
        private const float ToLine = 5f, MostAside = 0.6f;
        private const float Brakes = 60f;

        private readonly WindData _wind;
        private readonly WindClock _clock;
        private int _goesInto = -1;

        /// <summary>Creates the pilot.</summary>
        /// <param name="course">The course of the game, with the zone of the clock on it.</param>
        /// <param name="clock">The clock of the wind.</param>
        public WindPilot(CourseMap course, WindClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _wind = (course ?? throw new ArgumentNullException(nameof(course))).Data(Road.Zone(clock.Zone)).wind;
        }

        /// <summary>Gets or sets whether it waits for the pauses. Null, as at first, leaves that to his speed: <see cref="LeansFrom"/>.</summary>
        public bool? Waits { get; set; }

        /// <summary>Gets or sets how far beside the middle of the road it runs, metres to the side from which the wind comes.</summary>
        public float Upwind { get; set; } = 0.8f;

        /// <summary>Forgets the last run. Call it when a run starts.</summary>
        public void Begin()
        {
            _goesInto = -1;
        }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">Tavi after the last step, in the zone of the wind.</param>
        /// <param name="topSpeed">His top speed.</param>
        /// <returns>Stick in world axes.</returns>
        public RunnerInput Next(in RunnerState tavi, float topSpeed)
        {
            int here = _clock.ColumnAt(tavi.M);
            int next = here >= 0 ? here : NextColumn(tavi.M);
            float share = 1f;
            if (here < 0 && next >= 0 && (Waits ?? topSpeed < SpeedLadder.TopSpeed(LeansFrom)))
            {
                float way = WindClock.StartOf(_wind, next) - tavi.M;
                _goesInto = Goes(tavi.Velocity.Z, way, topSpeed) ? next : _goesInto;
                share = _goesInto == next ? 1f : Math.Min(1f, (float)Math.Sqrt(2f * Brakes * Math.Max(0f, way - StopsBefore)) / topSpeed);
            }

            float line = next >= 0 ? -_wind.push[next] * Upwind : 0f;
            float aside = Math.Max(-MostAside, Math.Min(MostAside, (tavi.U - line) * ToLine / topSpeed));
            var wish = new RunnerInput { MoveX = aside, MoveZ = share * (float)Math.Sqrt(1f - (aside * aside)) };
            return Lean(wish, tavi, topSpeed);
        }

        /// <summary>Leans a way that somebody else has found into the wind, so that it stays the same way.</summary>
        /// <param name="wish">The stick for calm air.</param>
        /// <param name="tavi">Tavi after the last step, in the zone of the wind.</param>
        /// <param name="speed">His full speed on this ground.</param>
        /// <returns>Stick in world axes.</returns>
        public RunnerInput Lean(in RunnerInput wish, in RunnerState tavi, float speed)
        {
            var danger = new DangerView { Wind = _clock.Phase, Pace = _clock.Pace };
            return WindLean.Against(wish, WindLean.Drift(_wind, danger, tavi.M, tavi.Velocity.Z, LeanTime), speed);
        }

        // Whether he is at the column when the gust is over, and through it before the next one.
        private bool Goes(float speed, float way, float topSpeed)
        {
            WindPhase wind = _clock.Phase;
            float pause = (_wind.calm + _wind.spin) / _clock.Pace;
            float calmFrom = wind.Blows ? wind.EndsIn / _clock.Pace : (wind.NextIn / _clock.Pace) - pause;
            float there = PressWay.SecondsFor(way, speed, topSpeed);
            float left = calmFrom + pause - there;
            return there >= calmFrom && (left >= (_wind.length / topSpeed) - GustAtEnd || pause - left < StillEarly);
        }

        private int NextColumn(float m)
        {
            int column = 0;
            while (column < _wind.push.Length && WindClock.StartOf(_wind, column) <= m)
            {
                column++;
            }

            return column < _wind.push.Length ? column : -1;
        }
    }
}
