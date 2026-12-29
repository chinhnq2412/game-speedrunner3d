using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// Where a typed path leads: Spin bay 1, the line of Gate 1, or the Bank pad (LEVEL_DESIGN.md section 6). The path ends on the last key
    /// before it. Two goals are equal when their numbers are.
    /// </summary>
    public readonly struct PathGoal : IEquatable<PathGoal>
    {
        // The pad lies in a ring of bare snow; the keys nearest to it are 0.62 to 0.68 m away from its edge.
        private const float PadSnow = 0.8f;

        // The keys of the rim before the gate line are 2.75 m deep: their middles and everything behind them lie in the gateway.
        private const float GateDepth = 2.2f;

        /// <summary>Middle of the goal in metres along the road and across, plus on the left.</summary>
        public readonly float M, U;

        /// <summary>A round goal: distance from its middle to a key at which the path has arrived. A gate: half its clear width.</summary>
        public readonly float Reach;

        /// <summary>The goal is a gate across the way: the path follows its middle column and ends wherever the way goes through.</summary>
        public readonly bool Across;

        private PathGoal(float m, float u, float reach, bool across)
        {
            M = m;
            U = u;
            Reach = reach;
            Across = across;
        }

        /// <summary>The training bay of Tavi.</summary>
        /// <param name="hall">File of the hall.</param>
        /// <returns>The goal: the last key reaches the edge of the bay's stand.</returns>
        /// <exception cref="ArgumentException">The hall has no such bay.</exception>
        public static PathGoal Bay(AreaData hall)
        {
            SpotData bay = Array.Find(hall.bays, item => item.owner == "tavi");
            if (bay == null)
            {
                throw new ArgumentException("the hall has no bay for Tavi", nameof(hall));
            }

            return new PathGoal(bay.at[1], -bay.at[0], hall.bayRadius, false);
        }

        /// <summary>Gate 1.</summary>
        /// <param name="hall">File of the hall.</param>
        /// <returns>The goal: the last key lies before the gate line.</returns>
        public static PathGoal Gate(AreaData hall)
        {
            return new PathGoal(hall.gate.at[1], -hall.gate.at[0], 0.5f * hall.gate.opening, true);
        }

        /// <summary>The Bank pad of a plaza.</summary>
        /// <param name="plaza">File of the plaza.</param>
        /// <returns>The goal: the last key lies at the edge of the snow around the pad.</returns>
        public static PathGoal Pad(AreaData plaza)
        {
            return new PathGoal(plaza.bank.m, plaza.bank.u, (0.5f * plaza.bank.diameter) + PadSnow, false);
        }

        /// <summary>Tells whether a point lies in the gateway. A round goal has none.</summary>
        /// <param name="m">Metres along the road.</param>
        /// <param name="u">Metres across, plus on the left.</param>
        /// <returns>True there.</returns>
        public bool InGateway(float m, float u)
        {
            return Across && m >= M - GateDepth && Math.Abs(u - U) <= Reach;
        }

        /// <inheritdoc/>
        public bool Equals(PathGoal other)
        {
            return M == other.M && U == other.U && Reach == other.Reach && Across == other.Across;
        }

        /// <inheritdoc/>
        public override bool Equals(object other)
        {
            return other is PathGoal goal && Equals(goal);
        }

        /// <inheritdoc/>
        public override int GetHashCode()
        {
            return M.GetHashCode() ^ (U.GetHashCode() << 1);
        }
    }
}
