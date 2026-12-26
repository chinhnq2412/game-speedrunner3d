using System;

namespace SpeedRunner.Domain
{
    /// <summary>Sneakers, trails, Overdrive tiers, prizes and fees. GDD.md section 5. Prices and prizes are Medals.</summary>
    public static class GearTable
    {
        private static readonly string[] SneakerNames =
        {
            "Doorstep Daps", "Parcel Hoppers", "Zigzag Soles", "Popcorn Treads", "Lantern Lo-Tops", "Thunder Socks", "Comet Clogs", "Grand Glowsoles"
        };

        private static readonly int[] Sparks = { 1, 2, 3, 4, 6, 8, 11, 15 };
        private static readonly int[] SneakerPrices = { 0, 4, 30, 110, 320, 800, 1400, 2400 };
        private static readonly double[] TrailFactors = { 1.0, 1.1, 1.2, 1.3, 1.45, 1.6, 1.8 };
        private static readonly int[] TrailPrices = { 0, 12, 60, 200, 500, 1000, 1900 };
        private static readonly double[] OverdriveFactors = { 1.0, 1.3, 1.7, 2.2, 2.8, 3.5 };
        private static readonly int[] OverdriveLevels = { 0, 21, 28, 35, 42, 49 };
        private static readonly int[] Prizes = { 0, 1, 3, 8, 16, 30, 55, 90, 140, 300 };
        private static readonly int[] Fees = { 0, 0, 1, 2, 4, 6, 11, 18, 28, 60 };

        /// <summary>Gets the number of pairs of sneakers.</summary>
        public static int SneakerCount => Sparks.Length;

        /// <summary>Gets the number of trails; number 0 is "no trail" and does not count.</summary>
        public static int TrailCount => TrailFactors.Length - 1;

        /// <summary>Gets the number of Overdrive tiers.</summary>
        public static int OverdriveCount => OverdriveFactors.Length - 1;

        /// <summary>Gives the name of a pair. It is the same in every language.</summary>
        /// <param name="pair">Number of the pair, from 1.</param>
        /// <returns>The name.</returns>
        public static string SneakerName(int pair)
        {
            return SneakerNames[Pair(pair)];
        }

        /// <summary>Gives the sparks a pair makes with one step.</summary>
        /// <param name="pair">Number of the pair, from 1.</param>
        /// <returns>Sparks.</returns>
        public static int SneakerSparks(int pair)
        {
            return Sparks[Pair(pair)];
        }

        /// <summary>Gives the price of a pair.</summary>
        /// <param name="pair">Number of the pair, from 1.</param>
        /// <returns>Medals; 0 for the pair Tavi starts with.</returns>
        public static int SneakerPrice(int pair)
        {
            return SneakerPrices[Pair(pair)];
        }

        /// <summary>Gives the factor of a trail.</summary>
        /// <param name="trail">Number of the trail, 0 for none.</param>
        /// <returns>The factor.</returns>
        public static double TrailFactor(int trail)
        {
            return TrailFactors[Clamp(trail, TrailFactors.Length)];
        }

        /// <summary>Gives the price of a trail.</summary>
        /// <param name="trail">Number of the trail, from 1.</param>
        /// <returns>Medals.</returns>
        public static int TrailPrice(int trail)
        {
            return TrailPrices[Clamp(trail, TrailPrices.Length)];
        }

        /// <summary>Gives the factor of an Overdrive tier.</summary>
        /// <param name="tier">Tier, 0 for none.</param>
        /// <returns>The factor.</returns>
        public static double OverdriveFactor(int tier)
        {
            return OverdriveFactors[Clamp(tier, OverdriveFactors.Length)];
        }

        /// <summary>Gives the level a tier asks for.</summary>
        /// <param name="tier">Tier from 1.</param>
        /// <returns>The level.</returns>
        public static int OverdriveLevel(int tier)
        {
            return OverdriveLevels[Clamp(tier, OverdriveLevels.Length)];
        }

        /// <summary>Gives the prize of a zone.</summary>
        /// <param name="zone">Zone 1 to 9; 0 gives 0.</param>
        /// <returns>Medals.</returns>
        public static int Prize(int zone)
        {
            return Prizes[Clamp(zone, Prizes.Length)];
        }

        /// <summary>Gives the fee of a head start at a zone.</summary>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>Medals; zone 1 is free.</returns>
        public static int HeadStartFee(int zone)
        {
            return Fees[Clamp(zone, Fees.Length)];
        }

        private static int Pair(int pair)
        {
            return Clamp(pair - 1, Sparks.Length);
        }

        private static int Clamp(int index, int length)
        {
            return Math.Max(0, Math.Min(length - 1, index));
        }
    }
}
