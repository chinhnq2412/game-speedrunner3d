using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The beacons of a zone, GDD.md section 7. A pair of pillars stands before each beat. Whoever loses a bar of his battery hops out of the
    /// snow beside the last pair he has passed, and the dangers of the beat behind it wait until he leaves it.
    /// </summary>
    public static class Beacons
    {
        // Metres from the place where he hops out of the snow to where he has left it, at least; and how exactly he is put there.
        private const float Leaves = 0.5f, Exactly = 0.05f;

        /// <summary>Tells whether a zone has beacons. Then a hit takes a bar there and does not end the run.</summary>
        /// <param name="zone">Data of an area, or null.</param>
        /// <returns>True for such a zone.</returns>
        public static bool Has(AreaData zone)
        {
            return zone != null && zone.beacons != null && zone.beacons.m != null && zone.beacons.m.Length > 0;
        }

        /// <summary>Gives the last beacon before a place.</summary>
        /// <param name="beacons">The beacons of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index from 0; -1 before the first one.</returns>
        public static int Before(BeaconData beacons, float m)
        {
            int last = -1;
            while (last + 1 < beacons.m.Length && m >= beacons.m[last + 1])
            {
                last++;
            }

            return last;
        }

        /// <summary>Gives the beacon at which somebody is after a return, a little before its pillars.</summary>
        /// <param name="beacons">The beacons of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index from 0.</returns>
        public static int At(BeaconData beacons, float m)
        {
            int last = 0;
            while (last + 1 < beacons.back.Length && m >= beacons.back[last + 1] - Exactly)
            {
                last++;
            }

            return last;
        }

        /// <summary>Gives the place at which Tavi leaves a beacon: between its pillars, and always a little before him after a return.</summary>
        /// <param name="beacons">The beacons of the zone.</param>
        /// <param name="beacon">Index from 0.</param>
        /// <returns>Metres along the zone.</returns>
        public static float LeftAt(BeaconData beacons, int beacon)
        {
            return Math.Max(beacons.m[beacon], beacons.back[beacon] + Leaves);
        }

        /// <summary>Tells whether somebody is between the place of a return and the pillars that he has not left yet.</summary>
        /// <param name="beacons">The beacons of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>True on such a run-up. No clock of the zone begins there.</returns>
        public static bool IsAtOne(BeaconData beacons, float m)
        {
            bool at = false;
            for (int i = 0; i < beacons.m.Length; i++)
            {
                at |= m >= beacons.back[i] - Exactly && m < LeftAt(beacons, i);
            }

            return at;
        }
    }
}
