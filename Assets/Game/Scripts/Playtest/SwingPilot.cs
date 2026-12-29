using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Finds the way through the bolsters of a zone for the automatic player: dead centre, and into each group so that he comes to it as its
    /// way opens. He waits before it, far enough back to run in at full speed. It counts with the time in which the way is open, as the lamps
    /// show it, not with the pads. Whoever is too slow for a group goes at the first moment. It only steers.
    /// </summary>
    public sealed class SwingPilot
    {
        // Where he waits: metres before the place from which he reaches his full speed. Seconds of a crossing that may lie in the next one, for
        // no pad is near the middle of the road as it begins: a step more than the floor of the zone has to spare. And seconds after the opening
        // up to which one goes who is too slow for it.
        private const float StopsBefore = 0.3f, CrossingAtEnd = 0.015f, StillEarly = 0.1f;

        // How fast he goes back to the middle, for each metre beside it, and at most as a share of his speed.
        private const float ToMiddle = 3f, MostAside = 0.4f;
        private const float Brakes = 60f;

        private readonly SwingData _swing;
        private readonly SwingClock _clock;
        private int _goesInto = -1;

        /// <summary>Creates the pilot.</summary>
        /// <param name="swing">The bolsters of the zone.</param>
        /// <param name="clock">Their clock.</param>
        public SwingPilot(SwingData swing, SwingClock clock)
        {
            _swing = swing ?? throw new ArgumentNullException(nameof(swing));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
        }

        /// <summary>Gets or sets the group before which he stands still for ever, -1 for none. For tests of what happens around him.</summary>
        public int StaysBefore { get; set; } = -1;

        /// <summary>Gets or sets the metre at which solid ground ends before the first group: he waits there, because the deck behind it falls.</summary>
        public float GroundEnds { get; set; } = float.PositiveInfinity;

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
            int next = SwingClock.GroupAt(_swing, tavi.M) >= 0 ? -1 : SwingClock.NextGroup(_swing, tavi.M);
            float share = 1f;
            if (next >= 0)
            {
                float way = _swing.groups[next].from - tavi.M;
                float runUp = (topSpeed * topSpeed / (2f * KitDefaults.GroundAcceleration)) + StopsBefore;
                _goesInto = next != StaysBefore && Goes(next, tavi.Velocity.Z, way, topSpeed) && GetsOver(tavi, topSpeed) ? next : _goesInto;
                float left = next == 0 ? Math.Min(way - runUp, GroundEnds - StopsBefore - tavi.M) : way - runUp;
                share = _goesInto == next ? 1f : Math.Min(1f, (float)Math.Sqrt(2f * Brakes * Math.Max(0f, left)) / topSpeed);
            }

            float aside = Math.Max(-MostAside, Math.Min(MostAside, tavi.U * ToMiddle / topSpeed));
            return new RunnerInput { MoveX = aside, MoveZ = share * (float)Math.Sqrt(1f - (aside * aside)) };
        }

        // Before a deck that falls: whether he gets through all groups without a stop, because a key that he stands on falls soon.
        private bool GetsOver(in RunnerState tavi, float topSpeed)
        {
            bool gets = true;
            for (int i = 1; tavi.M < GroundEnds && !float.IsInfinity(GroundEnds) && i < _swing.groups.Length; i++)
            {
                gets &= Goes(i, tavi.Velocity.Z, _swing.groups[i].from - tavi.M, topSpeed);
            }

            return gets;
        }

        // Whether he reaches the group while its way is open and is out behind it before the bolsters come again.
        private bool Goes(int group, float speed, float way, float topSpeed)
        {
            double then = _clock.Time + (PressWay.SecondsFor(way, speed, topSpeed) * _clock.Pace);
            SwingPhase phase = SwingClock.PhaseOf(_swing, then, group);
            if (phase.Blocked)
            {
                return false;
            }

            float length = _swing.groups[group].to - _swing.groups[group].from;
            return (phase.ClosesIn / _clock.Pace) >= (length / topSpeed) - CrossingAtEnd || phase.OpenFor / _clock.Pace < StillEarly;
        }
    }
}
