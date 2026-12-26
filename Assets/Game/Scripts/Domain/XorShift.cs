namespace SpeedRunner.Domain
{
    /// <summary>
    /// Marsaglia's 32-bit xorshift. The crew draws everything from it, so the same run number gives the same run on every device.
    /// </summary>
    internal sealed class XorShift
    {
        private uint _state;

        /// <summary>Creates a generator.</summary>
        /// <param name="seed">Any number. Neighbouring seeds give unrelated numbers.</param>
        public XorShift(int seed)
        {
            Restart(seed);
        }

        /// <summary>Begins again as a new generator would, without making one.</summary>
        /// <param name="seed">Any number.</param>
        public void Restart(int seed)
        {
            // Two rounds of a mixer, because neighbouring states of a bare xorshift begin with similar numbers.
            uint mixed = unchecked((uint)seed + 0x9E3779B9u);
            mixed = unchecked((mixed ^ (mixed >> 16)) * 0x85EBCA6Bu);
            mixed = unchecked((mixed ^ (mixed >> 13)) * 0xC2B2AE35u);
            mixed ^= mixed >> 16;
            _state = mixed == 0u ? 1u : mixed;
        }

        /// <summary>Gives a whole number below a limit.</summary>
        /// <param name="limit">Limit, above 0.</param>
        /// <returns>0 to limit - 1.</returns>
        public int Below(int limit)
        {
            return (int)(Next() % (uint)limit);
        }

        /// <summary>Gives a share.</summary>
        /// <returns>0 up to, but not including, 1.</returns>
        public float Share()
        {
            return (Next() >> 8) / 16777216f;
        }

        /// <summary>Puts a list in a random order.</summary>
        /// <typeparam name="T">Kind of the items.</typeparam>
        /// <param name="items">The list, changed in place.</param>
        public void Shuffle<T>(T[] items)
        {
            for (int i = items.Length - 1; i > 0; i--)
            {
                int other = Below(i + 1);
                T item = items[i];
                items[i] = items[other];
                items[other] = item;
            }
        }

        private uint Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return _state;
        }
    }
}
