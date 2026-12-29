using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Runs away from Klonk for the automatic player: along the bends, as far beside the middle of the road as it is, and out of every ring that
    /// lies on its way. It takes the time for that which the design gives a player, 1.2 s for three rings: it steps square aside and then runs
    /// on. It only steers.
    /// </summary>
    public sealed class ChasePilot
    {
        // Metres that it keeps from the edge of a ring, and from the walls.
        private const float FromRing = 0.8f, FromWall = 0.2f;

        // It looks so many seconds ahead along the road. It goes over to its line with so many m/s for each metre beside it, at most with this
        // share of its speed.
        private const float LooksAhead = 0.15f, ToLine = 8f, MostAside = 0.4f;
        private const float There = 0.05f;

        private readonly CourseMap _course;
        private readonly ChaseClock _clock;
        private readonly AreaId _zone;
        private readonly float _ring;
        private int _seen;
        private float _line;
        private int _steps;

        /// <summary>Creates the pilot.</summary>
        /// <param name="course">The course, with the zone of the clock on it.</param>
        /// <param name="clock">Klonk's clock.</param>
        public ChasePilot(CourseMap course, ChaseClock clock)
        {
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _zone = Road.Zone(clock.Zone);
            _ring = course.Data(_zone).chase.ring;
        }

        /// <summary>Gets or sets whether it runs on while it goes aside, which costs next to nothing. For measuring how much the chase has to spare.</summary>
        public bool RunsOn { get; set; }

        /// <summary>
        /// Gets or sets the fixed steps without a way forward at a ring. With 29 it loses 0.4 s there, for it does not stand at once and has to run
        /// up again: level 40 has 1.6 m to spare then, and level 39 is caught.
        /// </summary>
        public int StepsAside { get; set; } = 29;

        /// <summary>Gets or sets whether it stays in the rings. For tests of what happens then.</summary>
        public bool Stays { get; set; }

        /// <summary>Forgets the last run. Call it when a run starts.</summary>
        public void Begin()
        {
            _seen = 0;
            _line = 0f;
            _steps = 0;
        }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">Tavi after the last step, in the zone.</param>
        /// <param name="topSpeed">His top speed.</param>
        /// <returns>Stick in world axes.</returns>
        public RunnerInput Next(in RunnerState tavi, float topSpeed)
        {
            // A return: the balls are counted from the start again.
            _seen = Math.Min(_seen, _clock.Thrown);
            float beside = tavi.U - _course.CentreU(_zone, tavi.M);
            if (_clock.Stage != ChaseStage.Running)
            {
                _line = Stays ? beside : 0f;
                _steps = 0;
            }
            else if (_clock.Thrown > _seen)
            {
                _seen = _clock.Thrown;
                StepOut(beside);
            }

            float off = _line - beside;
            bool square = _steps > 0;
            _steps = Math.Max(0, _steps - 1);
            if (square && Math.Abs(off) <= There)
            {
                return default;
            }

            // The way of the road a moment ahead, and the way square to it.
            float ahead = 0.5f + (LooksAhead * Math.Max(0f, tavi.Velocity.Z));
            float turn = _course.CentreU(_zone, tavi.M + ahead) - _course.CentreU(_zone, tavi.M);
            float length = (float)Math.Sqrt((turn * turn) + (ahead * ahead));
            float dm = ahead / length, du = turn / length;
            float most = square ? 1f : MostAside;
            float side = Math.Max(-most, Math.Min(most, off * ToLine / topSpeed));
            float on = square ? 0f : (float)Math.Sqrt(1f - (side * side));
            return new RunnerInput { MoveX = -((du * on) + (dm * side)), MoveZ = (dm * on) - (du * side) };
        }

        // To the nearer way out of the ring that leaves room to the wall.
        private void StepOut(float beside)
        {
            Snowball ball = _clock.Ball;
            _course.ToRoad(_zone, ball.To.X, ball.To.Z, out float m, out float u);
            _course.TryWidth(_zone, m, out _, out float half);
            float ring = u - _course.CentreU(_zone, m);
            float room = half - CourseMap.RunnerRadius - FromWall, clear = _ring + FromRing;
            float left = ring + clear, right = ring - clear;
            bool toLeft = left <= room && (right < -room || Math.Abs(left - beside) <= Math.Abs(right - beside));
            _line = Stays ? beside : toLeft ? left : right;
            _steps = Stays || RunsOn ? 0 : StepsAside;
        }
    }
}
