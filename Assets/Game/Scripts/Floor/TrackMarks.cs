using System;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The track of the runners: around a key that was stepped on the snow stays cleared for a while. A ring buffer of 48 keys,
    /// 18 for Tavi (6 s) and 30 for the crew (3.3 s). The key shader lowers and darkens the seam of these keys, so the track
    /// needs no mesh and no draw call of its own.
    /// </summary>
    public sealed class TrackMarks
    {
        /// <summary>Marks of Tavi and of all co-players together.</summary>
        public const int OwnMarks = 18, CrewMarks = 30;

        /// <summary>Seconds until a mark is gone.</summary>
        public const float OwnLife = 6f, CrewLife = 3.3f;

        private const float FadeFrom = 0.6f;
        private const int None = -1;

        private readonly int[] _key = new int[OwnMarks + CrewMarks];
        private readonly float[] _age = new float[OwnMarks + CrewMarks];
        private int _nextOwn;
        private int _nextCrew;

        /// <summary>Creates an empty track.</summary>
        public TrackMarks()
        {
            Clear();
        }

        /// <summary>Number of places; ask <see cref="KeyAt"/> for each.</summary>
        public int Count => _key.Length;

        /// <summary>Forgets all marks.</summary>
        public void Clear()
        {
            for (int i = 0; i < _key.Length; i++)
            {
                _key[i] = None;
            }

            _nextOwn = 0;
            _nextCrew = 0;
        }

        /// <summary>Key of a place.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>Key number, or -1.</returns>
        public int KeyAt(int i)
        {
            return _key[i];
        }

        /// <summary>Marks a key.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="own">True for Tavi.</param>
        /// <returns>The key whose mark had to go for this one, or -1.</returns>
        public int Add(int key, bool own)
        {
            int from = own ? 0 : OwnMarks;
            int count = own ? OwnMarks : CrewMarks;
            for (int i = from; i < from + count; i++)
            {
                if (_key[i] == key)
                {
                    _age[i] = 0f;
                    return None;
                }
            }

            int next = from + (own ? _nextOwn : _nextCrew);
            int gone = _key[next];
            _key[next] = key;
            _age[next] = 0f;
            _nextOwn = own ? (_nextOwn + 1) % count : _nextOwn;
            _nextCrew = own ? _nextCrew : (_nextCrew + 1) % count;
            return gone;
        }

        /// <summary>How clear the seam of a key is.</summary>
        /// <param name="key">Key number.</param>
        /// <returns>1 after the step, 0 when the snow has closed it.</returns>
        public float Strength(int key)
        {
            float best = 0f;
            for (int i = 0; i < _key.Length; i++)
            {
                if (_key[i] == key)
                {
                    float life = i < OwnMarks ? OwnLife : CrewLife;
                    best = Math.Max(best, Math.Min(1f, Math.Max(0f, (life - _age[i]) / (life * (1f - FadeFrom)))));
                }
            }

            return best;
        }

        /// <summary>Lets the marks grow older.</summary>
        /// <param name="dt">Seconds.</param>
        public void Tick(float dt)
        {
            for (int i = 0; i < _key.Length; i++)
            {
                if (_key[i] != None)
                {
                    _age[i] += dt;
                }
            }
        }

        /// <summary>Forgets marks that have run off. Call it after their last state was shown.</summary>
        public void Sweep()
        {
            for (int i = 0; i < _key.Length; i++)
            {
                if (_key[i] != None && _age[i] >= (i < OwnMarks ? OwnLife : CrewLife))
                {
                    _key[i] = None;
                }
            }
        }
    }
}
