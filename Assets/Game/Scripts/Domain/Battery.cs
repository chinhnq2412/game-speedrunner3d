using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Tavi's battery in a zone with beacons, GDD.md section 7: full at his first step into the zone, a bar less with every hit, and the run is
    /// over with the last one. It counts and says where he comes back; the rules do the rest.
    /// </summary>
    public sealed class Battery
    {
        private BeaconData _beacons;
        private bool _spare;

        /// <summary>Gets whether hits take bars now. Everywhere else a hit ends the run, or the Safety bar catches it.</summary>
        public bool Runs => _beacons != null;

        /// <summary>Gets the bars that are left, and how many there were at the first step into the zone; 0 outside of such a zone.</summary>
        public int Bars { get; private set; }

        /// <summary>Gets the bars at the first step into the zone: 3, and 4 with the Safety bar.</summary>
        public int AtStart { get; private set; }

        /// <summary>Gets the number of the last beacon that is lit, from 1; 0 before the first one.</summary>
        public int Lit { get; private set; }

        /// <summary>Gets the number of beacons in the zone, 0 outside of such a zone.</summary>
        public int Beacons => Runs ? _beacons.m.Length : 0;

        /// <summary>Gets whether the only bar that is left is the one that the help option has given: it is used last.</summary>
        public bool OnSpare => _spare && Bars == 1;

        /// <summary>Gets the m on the middle of the road at which Tavi hops out of the snow beside the last beacon that is lit.</summary>
        public float BackM => _beacons.back[Math.Max(0, Lit - 1)];

        /// <summary>Takes it away: a new run, or another zone.</summary>
        public void Clear()
        {
            _beacons = null;
            _spare = false;
            Bars = 0;
            AtStart = 0;
            Lit = 0;
        }

        /// <summary>Fills it at the first step into a zone.</summary>
        /// <param name="zone">Data of the zone; without beacons it stays off.</param>
        /// <param name="spare">The Safety bar is on and was not used yet: one bar more.</param>
        public void Fill(AreaData zone, bool spare)
        {
            Clear();
            if (SpeedRunner.Domain.Beacons.Has(zone))
            {
                _beacons = zone.beacons;
                _spare = spare;
                AtStart = _beacons.bars + (spare ? 1 : 0);
                Bars = AtStart;
            }
        }

        /// <summary>Lights the beacons that Tavi has passed. They stay lit, also when he runs back.</summary>
        /// <param name="m">Where he is in the zone.</param>
        /// <returns>True when one more is lit.</returns>
        public bool Pass(float m)
        {
            int passed = Runs ? SpeedRunner.Domain.Beacons.Before(_beacons, m) + 1 : 0;
            bool more = passed > Lit;
            Lit = Math.Max(Lit, passed);
            return more;
        }

        /// <summary>Takes a bar.</summary>
        /// <returns>True while there is still one: he goes on from <see cref="BackM"/>.</returns>
        public bool Lose()
        {
            Bars = Math.Max(0, Bars - 1);
            return Bars > 0;
        }
    }
}
