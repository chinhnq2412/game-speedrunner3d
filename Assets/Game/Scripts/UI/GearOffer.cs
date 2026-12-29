using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// What the sneaker stands, the shops and the places of the hall show: price and use of each pair and trail, and where the places
    /// are. The game's own table decides about a sale; these numbers are only written on the panels.
    /// </summary>
    [Serializable]
    public sealed class GearOffer
    {
        /// <summary>Places of the hall that open a menu screen.</summary>
        public const int BoardPlace = 0, GatePlace = 1, KioskPlace = 2, DynamoPlace = 3;

        /// <summary>Price of each pair in Medals; index 0 is the pair Tavi starts with (GDD.md section 5).</summary>
        public int[] prices = { 0, 4, 30, 110, 320, 800, 1400, 2400 };

        /// <summary>Sparks a step of each pair.</summary>
        public int[] sparks = { 1, 2, 3, 4, 6, 8, 11, 15 };

        /// <summary>Number of the last pair that this version sells.</summary>
        public int lastPair = 8;

        /// <summary>Price of each trail in Medals; index 0 is running without one.</summary>
        public int[] trailPrices = { 0, 12, 60, 200, 500, 1000, 1900 };

        /// <summary>Factor of the sparks with each trail; index 0 is running without one.</summary>
        public float[] trailFactors = { 1f, 1.1f, 1.2f, 1.3f, 1.45f, 1.6f, 1.8f };

        /// <summary>Level that opens the first Overdrive.</summary>
        public int overdriveLevel = 21;

        /// <summary>World X and Z of stand 1 and stand 2 (Data/Areas/hall.json).</summary>
        public float[] stands = { 8.4f, 4.2f, 8.4f, 8.8f };

        /// <summary>World X and Z of the zone board, the head-start gate, the trail kiosk and the dynamo (Data/Areas/hall.json).</summary>
        public float[] places = { -8.5f, 28.5f, 8.5f, 28.5f, 17.3f, 24.5f, -17.3f, 24.5f };

        /// <summary>Metres from the middle of each of these places within which it answers: its body and one step around it.</summary>
        public float[] reach = { 2.6f, 2.6f, 3.3f, 3.3f };

        /// <summary>Number of trails, without the choice of none.</summary>
        public int TrailCount => Math.Min(trailPrices.Length, trailFactors.Length) - 1;

        /// <summary>Price of a trail in Medals.</summary>
        /// <param name="trail">Number of the trail, 0 for none.</param>
        /// <returns>The price, 0 for an unknown trail.</returns>
        public int TrailPrice(int trail)
        {
            return trail >= 0 && trail < trailPrices.Length ? trailPrices[trail] : 0;
        }

        /// <summary>Factor of the sparks with a trail.</summary>
        /// <param name="trail">Number of the trail, 0 for none.</param>
        /// <returns>The factor, 1 for an unknown trail.</returns>
        public float TrailFactor(int trail)
        {
            return trail >= 0 && trail < trailFactors.Length ? trailFactors[trail] : 1f;
        }

        /// <summary>Tells how far a point is from a place of the hall, as a share of the reach of that place.</summary>
        /// <param name="place">BoardPlace, GatePlace, KioskPlace or DynamoPlace.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>Below 1 the place answers.</returns>
        public float Nearness(int place, float x, float z)
        {
            if (2 * place + 1 >= places.Length || place >= reach.Length)
            {
                return float.MaxValue;
            }

            float dx = x - places[2 * place];
            float dz = z - places[2 * place + 1];
            return (float)Math.Sqrt(dx * dx + dz * dz) / reach[place];
        }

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
