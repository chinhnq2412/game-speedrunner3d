using System;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// Moves pressed keys: down in 50 ms, held 100 ms, up in 150 ms, amber light gone after 0.4 s. A new press starts from the
    /// present depth, so nothing jumps. At most 128 keys move at once in fixed arrays; a step always finds a place, a wave does not.
    /// </summary>
    public sealed class KeyPressSim
    {
        /// <summary>Keys that can move at the same time.</summary>
        public const int Capacity = 128;

        /// <summary>Ends of the four phases, seconds after the press.</summary>
        public const float DownEnd = 0.05f, HoldEnd = 0.15f, UpEnd = 0.30f, GlowEnd = 0.40f;

        /// <summary>Amber light that is left when the key is up again.</summary>
        public const float LastGlow = (GlowEnd - UpEnd) / (GlowEnd - HoldEnd);

        private const short Free = -1;

        private readonly int[] _key = new int[Capacity];
        private readonly float[] _age = new float[Capacity];
        private readonly float[] _from = new float[Capacity];
        private readonly float[] _depth = new float[Capacity];
        private readonly bool[] _glow = new bool[Capacity];
        private readonly bool[] _step = new bool[Capacity];
        private readonly short[] _entryOf;
        private readonly int[] _ended = new int[Capacity];

        /// <summary>Creates the simulation.</summary>
        /// <param name="keySpace">Highest key number plus one.</param>
        public KeyPressSim(int keySpace)
        {
            _entryOf = new short[keySpace];
            Clear();
        }

        /// <summary>Number of moving keys; they stand at 0 to Count - 1.</summary>
        public int Count { get; private set; }

        /// <summary>Number of keys that came to rest in the last <see cref="Tick"/>.</summary>
        public int EndedCount { get; private set; }

        /// <summary>Lets every key rest.</summary>
        public void Clear()
        {
            Count = 0;
            EndedCount = 0;
            for (int i = 0; i < _entryOf.Length; i++)
            {
                _entryOf[i] = Free;
            }
        }

        /// <summary>A moving key.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>Key number.</returns>
        public int KeyAt(int i)
        {
            return _key[i];
        }

        /// <summary>A key that came to rest in the last tick.</summary>
        /// <param name="i">0 to EndedCount - 1.</param>
        /// <returns>Key number.</returns>
        public int EndedAt(int i)
        {
            return _ended[i];
        }

        /// <summary>Presses a key now.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="depth">Depth in metres.</param>
        /// <param name="glow">True for the amber light of a step.</param>
        /// <returns>The key that had to give up its place and rests now, or -1. The table is never that full in the game.</returns>
        public int Press(int key, float depth, bool glow)
        {
            if (key < 0 || key >= _entryOf.Length)
            {
                return Free;
            }

            int i = _entryOf[key];
            float from = i == Free ? 0f : DepthOf(i);
            int gaveWay = Free;
            if (i == Free && Count < Capacity)
            {
                i = Count++;
            }
            else if (i == Free)
            {
                i = Weakest();
                gaveWay = _key[i];
                _entryOf[gaveWay] = Free;
            }

            Put(i, key, from, depth, 0f, glow, true);
            return gaveWay;
        }

        /// <summary>Presses a key later and lightly, as a wave does. A key that already moves, and a full table, ignore it.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="depth">Depth in metres.</param>
        /// <param name="delay">Seconds until it starts.</param>
        public void Ripple(int key, float depth, float delay)
        {
            if (key < 0 || key >= _entryOf.Length || _entryOf[key] != Free || Count >= Capacity)
            {
                return;
            }

            Put(Count++, key, 0f, depth, -delay, false, false);
        }

        /// <summary>Present depth of a key.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>Metres, 0 at rest.</returns>
        public float Depth(int key)
        {
            int i = key < 0 || key >= _entryOf.Length ? Free : _entryOf[key];
            return i == Free ? 0f : DepthOf(i);
        }

        /// <summary>Amber light of a step on a key.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>1 from the touch until the key rises, then falling to 0.</returns>
        public float Glow(int key)
        {
            int i = key < 0 || key >= _entryOf.Length ? Free : _entryOf[key];
            if (i == Free || !_glow[i])
            {
                return 0f;
            }

            return Math.Min(1f, Math.Max(0f, (GlowEnd - _age[i]) / (GlowEnd - HoldEnd)));
        }

        /// <summary>Moves all keys on.</summary>
        /// <param name="dt">Seconds.</param>
        public void Tick(float dt)
        {
            EndedCount = 0;
            for (int i = Count - 1; i >= 0; i--)
            {
                _age[i] += dt;
                if (_age[i] >= (_glow[i] ? GlowEnd : UpEnd))
                {
                    _ended[EndedCount++] = _key[i];
                    Remove(i);
                }
            }
        }

        private void Put(int i, int key, float from, float depth, float age, bool glow, bool step)
        {
            _key[i] = key;
            _from[i] = from;
            _depth[i] = depth;
            _age[i] = age;
            _glow[i] = glow;
            _step[i] = step;
            _entryOf[key] = (short)i;
        }

        private float DepthOf(int i)
        {
            float age = _age[i];
            if (age <= 0f)
            {
                return _from[i];
            }

            if (age < DownEnd)
            {
                return _from[i] + ((_depth[i] - _from[i]) * (age / DownEnd));
            }

            if (age <= HoldEnd)
            {
                return _depth[i];
            }

            return age >= UpEnd ? 0f : _depth[i] * (UpEnd - age) / (UpEnd - HoldEnd);
        }

        // A wave gives way before a step does, and an old press before a new one.
        private int Weakest()
        {
            int weakest = 0;
            for (int i = 1; i < Count; i++)
            {
                if (_step[i] == _step[weakest] ? _age[i] > _age[weakest] : !_step[i])
                {
                    weakest = i;
                }
            }

            return weakest;
        }

        private void Remove(int i)
        {
            _entryOf[_key[i]] = Free;
            int last = --Count;
            if (i == last)
            {
                return;
            }

            Put(i, _key[last], _from[last], _depth[last], _age[last], _glow[last], _step[last]);
        }
    }
}
