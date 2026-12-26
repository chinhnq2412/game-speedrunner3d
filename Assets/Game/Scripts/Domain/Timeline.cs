using System;

namespace SpeedRunner.Domain
{
    /// <summary>Small sums that the three timelines share.</summary>
    internal static class Timeline
    {
        private const double Tolerance = 1e-5;

        /// <summary>Tells whether a moment lies in the step that just ended.</summary>
        /// <param name="before">Time before the step.</param>
        /// <param name="after">Time after the step.</param>
        /// <param name="moment">The moment.</param>
        /// <returns>True in exactly one step.</returns>
        public static bool Passed(double before, double after, double moment)
        {
            return before + Tolerance < moment && after + Tolerance >= moment;
        }

        /// <summary>Gives the share of a span that is over.</summary>
        /// <param name="time">Time now.</param>
        /// <param name="from">Start of the span.</param>
        /// <param name="to">End of the span.</param>
        /// <returns>0 to 1.</returns>
        public static float Share(double time, double from, double to)
        {
            return (float)Math.Max(0.0, Math.Min(1.0, (time - from) / (to - from)));
        }

        /// <summary>Gives a share a soft start and a soft end.</summary>
        /// <param name="share">0 to 1.</param>
        /// <returns>0 to 1.</returns>
        public static float Ease(float share)
        {
            return share * share * (3f - 2f * share);
        }
    }
}
