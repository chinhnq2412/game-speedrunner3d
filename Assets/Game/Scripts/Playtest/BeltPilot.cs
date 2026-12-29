using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Finds the way over the belts of a zone for the automatic player: it hops over every roller onto the belt that will help when it lands, and
    /// goes over to the next helper when the lamps change in the middle of a block. It only steers and jumps.
    /// </summary>
    public sealed class BeltPilot
    {
        /// <summary>Seconds that a short hop lasts. GDD.md 3.</summary>
        public const float HopTime = 0.48f;

        // A belt that helps for a shorter time than this after the landing is not worth the way.
        private const float WorthIt = 0.35f;

        // How fast it goes over to its line, for each metre beside it, and at most as a share of its speed: on a belt that runs back at once, and
        // in a rest so that the way to the next lane ends with the hop, for whoever runs across is slow over the roller.
        private const float ToLine = 6f, MostOnBelt = 0.85f, MostInRest = 0.4f;

        // On a road that climbs the ground comes up under a short hop, and the roller would take him: there it holds the button for so many
        // steps. It climbs when the belts behind the roller lie so many metres higher than he.
        private const int HeldUphill = 7;
        private const float Uphill = 0.1f;

        private readonly CourseMap _course;
        private readonly AreaId _zone;
        private readonly BeltClock _clock;
        private readonly BeltRoad _road;
        private readonly float _zeroZ;
        private int _holds;

        /// <summary>Creates the pilot.</summary>
        /// <param name="course">The course, with the zone of the clock on it.</param>
        /// <param name="clock">The clock of the belts.</param>
        public BeltPilot(CourseMap course, BeltClock clock)
        {
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _zone = Road.Zone(clock.Zone);
            _road = new BeltRoad(course.Data(_zone));

            // Where the metres of the zone are those of the map: behind its ramp, if it has one.
            float from = course.Data(_zone).ramp?.to ?? 0f;
            _zeroZ = course.ToWorld(_zone, from, 0f).Z - from;
        }

        /// <summary>Gets or sets a lane that it keeps whatever the lamps say; 0 for the one that helps.</summary>
        public int Keeps { get; set; }

        /// <summary>Gets or sets how far beside the middle of a lane it runs, plus on the left.</summary>
        public float Line { get; set; }

        /// <summary>Gets or sets the seconds by which it sees the lamps too late.</summary>
        public float Late { get; set; }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">The runner after the last step.</param>
        /// <param name="topSpeed">His top speed.</param>
        /// <returns>Stick in world axes, and the jump button.</returns>
        public RunnerInput Next(in RunnerState tavi, float topSpeed)
        {
            float m = tavi.Feet.Z - _zeroZ;
            int block = BeltClock.BlockAt(_road.Belts, m);
            int next = BeltClock.NextBlock(_road.Belts, m);
            float line = _road.MiddleOf(Math.Max(0, block >= 0 ? block : next), LaneFor(m, block, next, topSpeed)) + Line;
            float most = block < 0 ? MostInRest : MostOnBelt;
            float aside = Math.Max(-most, Math.Min(most, (tavi.U - line) * ToLine / topSpeed));
            float middle = next >= 0 ? _road.RollerM(next) - m : float.MaxValue;
            bool hops = tavi.Grounded && block < 0 && middle <= HopTime * 0.5f * tavi.Velocity.Z;
            bool climbs = hops && _course.ToWorld(_zone, _road.BeltsFrom(next), 0f).Y - tavi.Feet.Y > Uphill;
            _holds = climbs ? HeldUphill : Math.Max(0, _holds - 1);
            return new RunnerInput { MoveX = aside, MoveZ = (float)Math.Sqrt(1f - (aside * aside)), JumpPressed = hops, JumpHeld = _holds > 0 };
        }

        private int LaneFor(float m, int block, int next, float topSpeed)
        {
            if (Keeps > 0)
            {
                return Keeps;
            }

            // It goes over in the rest, not before: the last metres on the belt that helps are worth more than an early turn.
            bool ahead = next >= 0 && block < 0;
            if (!ahead && block < 0)
            {
                return (_road.LanesOf(0) + 1) / 2;
            }

            // The helper of the moment in which it stands on the belt.
            double lands = ahead && _clock.Started ? Math.Max(0f, _road.BeltsFrom(next) - m) / topSpeed * _clock.Pace : 0.0;
            BeltPhase phase = BeltClock.PhaseOf(_road.Belts, Math.Max(0.0, _clock.Time + lands - Late), ahead ? next : block);
            return phase.ChangesIn < WorthIt ? phase.Next : phase.Helps;
        }
    }
}
