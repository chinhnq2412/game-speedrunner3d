namespace SpeedRunner.UI
{
    /// <summary>
    /// Says when a beacon of zone 9 has just lit up: once for each, not for one that was lit already when the game was loaded, and not when Tavi
    /// comes back to it. A number that falls belongs to a new run.
    /// </summary>
    public sealed class BeaconNews
    {
        private const int Unknown = -1;

        private int _last = Unknown;

        /// <summary>Takes the beacons of a picture.</summary>
        /// <param name="beacon">Number of the last lit one, 0 for none.</param>
        /// <param name="loading">The game is still loading: whatever is lit was lit before.</param>
        /// <returns>True when that beacon is news.</returns>
        public bool Tick(int beacon, bool loading)
        {
            bool lit = !loading && _last != Unknown && beacon > _last;
            _last = beacon;
            return lit;
        }
    }
}
