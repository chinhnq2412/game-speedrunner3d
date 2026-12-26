using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// What the sneaker stands show: price and sparks of each pair and where the two live stands are. The game's own table
    /// decides about a sale; these numbers are only written on the panel.
    /// </summary>
    [Serializable]
    public sealed class GearOffer
    {
        /// <summary>Price of each pair in Medals; index 0 is the pair Tavi starts with (GDD.md section 5).</summary>
        public int[] prices = { 0, 4, 30, 110, 320, 800, 1400, 2400 };

        /// <summary>Sparks a step of each pair.</summary>
        public int[] sparks = { 1, 2, 3, 4, 6, 8, 11, 15 };

        /// <summary>Number of the last pair that this version sells.</summary>
        public int lastPair = 2;

        /// <summary>World X and Z of stand 1 and stand 2 (Data/Areas/hall.json).</summary>
        public float[] stands = { 8.4f, 4.2f, 8.4f, 8.8f };

        /// <summary>Tells whether this version has a pair.</summary>
        /// <param name="pair">Number of the pair, from 1.</param>
        /// <returns>True when it can be worn or bought.</returns>
        public bool Has(int pair)
        {
            return pair >= 1 && pair <= lastPair && pair <= prices.Length && pair <= sparks.Length && pair <= TextIds.PairName.Length;
        }

        /// <summary>Price of a pair in Medals.</summary>
        /// <param name="pair">Number of the pair, from 1.</param>
        /// <returns>The price, 0 for an unknown pair.</returns>
        public int Price(int pair)
        {
            return pair >= 1 && pair <= prices.Length ? prices[pair - 1] : 0;
        }

        /// <summary>Sparks a step of a pair.</summary>
        /// <param name="pair">Number of the pair, from 1.</param>
        /// <returns>The sparks, 0 for an unknown pair.</returns>
        public int Sparks(int pair)
        {
            return pair >= 1 && pair <= sparks.Length ? sparks[pair - 1] : 0;
        }

        /// <summary>Returns where a stand is.</summary>
        /// <param name="stand">1 or 2.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        public void Stand(int stand, out float x, out float z)
        {
            int index = 2 * (stand - 1);
            bool known = index >= 0 && index + 1 < stands.Length;
            x = known ? stands[index] : float.MaxValue;
            z = known ? stands[index + 1] : float.MaxValue;
        }
    }
}
