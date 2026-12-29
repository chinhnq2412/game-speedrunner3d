using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Finds the way through Press Hall for the automatic player: it waits before each pair, in the rest or at the shutter, and starts so
    /// that it runs in as the heads lift. Whoever is too slow for a pair goes at the first moment and is caught. It only steers.
    /// </summary>
    public sealed class PressPilot
    {
        // Where he waits: metres before a pair. Seconds of a crossing that may lie in the drop, for a head is felt at the height of his cap
        // only; and seconds after the opening up to which one goes who is too slow for it.
        private const float StopsBefore = 1.2f, DropAtEnd = 0.08f, StillEarly = 0.1f;

        // How fast he goes back to the middle, for each metre beside it, and at most as a share of his speed.
        private const float ToMiddle = 3f, MostAside = 0.4f;
        private const float Brakes = 60f;

        private readonly PressData _press;
        private readonly PressClock _clock;
        private int _goesInto = -1;

        /// <summary>Creates the pilot.</summary>
        /// <param name="press">The presses of the zone.</param>
        /// <param name="clock">Their clock.</param>
        public PressPilot(PressData press, PressClock clock)
        {
            _press = press ?? throw new ArgumentNullException(nameof(press));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>Gets or sets the pair before which he stands still for ever, -1 for none. For tests of what happens around him.</summary>
        public int StaysBefore { get; set; } = -1;

        /// <summary>Forgets the last run. Call it when a run starts.</summary>
        public void Begin()
        {
            _goesInto = -1;
        }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">Tavi after the last step, in the zone.</param>
        /// <param name="topSpeed">His top speed.</param>
        /// <returns>Stick in world axes.</returns>
        public RunnerInput Next(in RunnerState tavi, float topSpeed)
        {
            int next = PressClock.PairAt(_press, tavi.M) >= 0 ? -1 : PressClock.NextPair(_press, tavi.M);
            float share = 1f;
            if (next >= 0)
            {
                float way = PressClock.StartOf(_press, next) - tavi.M;
                _goesInto = next != StaysBefore && Goes(next, tavi.Velocity.Z, way, topSpeed) ? next : _goesInto;
                share = _goesInto == next ? 1f : Math.Min(1f, (float)Math.Sqrt(2f * Brakes * Math.Max(0f, way - StopsBefore)) / topSpeed);
            }

            float aside = Math.Max(-MostAside, Math.Min(MostAside, tavi.U * ToMiddle / topSpeed));
            return new RunnerInput { MoveX = aside, MoveZ = share * (float)Math.Sqrt(1f - (aside * aside)) };
        }

        // Whether he reaches the pair while it is open and is out behind it before its heads come down to him.
        private bool Goes(int pair, float speed, float way, float topSpeed)
        {
            if (!_clock.Started)
            {
                return false;
            }

            double then = _clock.Time + (PressWay.SecondsFor(way, speed, topSpeed) * _clock.Pace);
            PressPhase phase = PressClock.PhaseOf(_press, then, pair);
            if (phase.OpensIn > 0f || (pair == 0 && PressClock.IsShut(_press, then)))
            {
                return false;
            }

            float left = phase.ClosesIn / _clock.Pace;
            float whole = (_press.open + _press.shake) / _clock.Pace;
            return left >= (_press.length / topSpeed) - DropAtEnd || whole - left < StillEarly;
        }
    }
}
