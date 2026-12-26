namespace SpeedRunner.Domain
{
    /// <summary>
    /// Counts the steps of one runner: 20 fixed steps of the simulation are one step of the foot, 3.0 a second at every level.
    /// It counts whole ticks, so it never drifts, and an animation never raises a step.
    /// </summary>
    public sealed class StepClock
    {
        /// <summary>Fixed steps of 1/60 s that make one step.</summary>
        public const int TicksPerStep = 20;

        private int _ticks;

        /// <summary>Gets how far the present step is, 0 to 1.</summary>
        public float Fraction => (float)_ticks / TicksPerStep;

        /// <summary>Counts one fixed step.</summary>
        /// <param name="stepping">True when the runner is on the ground and moves, or is in the Spin Ring.</param>
        /// <param name="dt">Length of the fixed step in seconds. The count does not use it; a paused game passes 0.</param>
        /// <returns>True in the fixed step in which the foot lands.</returns>
        public bool Tick(bool stepping, float dt)
        {
            if (!stepping || dt <= 0f)
            {
                return false;
            }

            _ticks++;
            if (_ticks < TicksPerStep)
            {
                return false;
            }

            _ticks = 0;
            return true;
        }

        /// <summary>Starts the count again, for a runner who was put somewhere.</summary>
        public void Restart()
        {
            _ticks = 0;
        }
    }
}
