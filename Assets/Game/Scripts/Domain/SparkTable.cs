using System;

namespace SpeedRunner.Domain
{
    /// <summary>Sparks: what a level costs and what a step gives. GDD.md section 4.</summary>
    public static class SparkTable
    {
        private const double FirstCost = 20.0;
        private const double Growth = 1.21;

        // Adding 0.45 a few times must not leave a level just below its price.
        private const double Tolerance = 1e-6;

        private static readonly long[] Costs = MakeCosts();

        /// <summary>Gives the sparks that lead from a level to the next one.</summary>
        /// <param name="level">Speed level from 0.</param>
        /// <returns>Whole sparks.</returns>
        public static long Cost(int level)
        {
            return level >= 0 && level < Costs.Length ? Costs[level] : Compute(level);
        }

        /// <summary>Gives all sparks from level 0 up to a level.</summary>
        /// <param name="level">Speed level from 0.</param>
        /// <returns>Whole sparks.</returns>
        public static long Total(int level)
        {
            long sum = 0;
            for (int i = 0; i < level; i++)
            {
                sum += Cost(i);
            }

            return sum;
        }

        /// <summary>Gives the sparks of one step.</summary>
        /// <param name="sneakers">Number of the worn pair, from 1.</param>
        /// <param name="trail">Worn trail, 0 for none.</param>
        /// <param name="overdrive">Overdrive tier, 0 for none.</param>
        /// <param name="keyFactor">Factor of the floor: 1 in the hall and on plazas, 2 in a zone.</param>
        /// <returns>Sparks.</returns>
        public static double PerStep(int sneakers, int trail, int overdrive, int keyFactor)
        {
            return GearTable.SneakerSparks(sneakers) * GearTable.TrailFactor(trail) * GearTable.OverdriveFactor(overdrive) * keyFactor;
        }

        /// <summary>Adds sparks to a level and carries what is left over.</summary>
        /// <param name="level">Speed level, raised in place, at most the last level.</param>
        /// <param name="sparks">Sparks towards the next level, changed in place.</param>
        /// <param name="gain">Sparks to add; a negative or broken number adds nothing.</param>
        /// <returns>Levels gained.</returns>
        public static int Add(ref int level, ref double sparks, double gain)
        {
            if (!(gain > 0.0) || double.IsInfinity(gain) || level >= SpeedLadder.MaxLevel)
            {
                return 0;
            }

            int gained = 0;
            sparks += gain;
            while (level < SpeedLadder.MaxLevel && sparks + Tolerance >= Cost(level))
            {
                sparks = Math.Max(0.0, sparks - Cost(level));
                level++;
                gained++;
            }

            if (level >= SpeedLadder.MaxLevel)
            {
                sparks = 0.0;
            }

            return gained;
        }

        private static long[] MakeCosts()
        {
            var costs = new long[SpeedLadder.MaxLevel + 1];
            for (int i = 0; i < costs.Length; i++)
            {
                costs[i] = Compute(i);
            }

            return costs;
        }

        private static long Compute(int level)
        {
            return (long)Math.Round(FirstCost * Math.Pow(Growth, level));
        }
    }
}
