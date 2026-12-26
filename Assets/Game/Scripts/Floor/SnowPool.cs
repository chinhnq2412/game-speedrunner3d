using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>Who caused a piece of snow. When the pool is full, a lower number has to give way to a higher one.</summary>
    public enum SnowRank : byte
    {
        /// <summary>A co-player farther away.</summary>
        CrewFar,

        /// <summary>One of the nearest co-players.</summary>
        CrewNear,

        /// <summary>A danger: Klonk, a tyre.</summary>
        Danger,

        /// <summary>The player. Never refused.</summary>
        Tavi
    }

    /// <summary>What a piece looks like.</summary>
    public enum SnowForm : byte
    {
        /// <summary>A soft ball that grows and fades.</summary>
        Puff,

        /// <summary>A solid lump that flies and falls.</summary>
        Clod,

        /// <summary>Fine powder that a fast heel draws out behind itself. Its size is its length.</summary>
        Streak
    }

    /// <summary>One piece of snow in the air.</summary>
    public struct SnowBit
    {
        /// <summary>World place, and velocity in m/s.</summary>
        public Vector3 Position, Velocity;

        /// <summary>Diameter at the start and at the end (0: keeps its size), age and life in seconds, opacity at the start, pull in m/s².</summary>
        public float Start, End, Age, Life, Opacity, Gravity;

        /// <summary>World height below which it does not fall, and a random number from 0 to 1.</summary>
        public float Floor, Seed;

        /// <summary>Look and cause.</summary>
        public SnowForm Form;

        /// <summary>Cause.</summary>
        public SnowRank Rank;

        /// <summary>Diameter now, in metres.</summary>
        public readonly float Size
        {
            get
            {
                if (End <= 0f)
                {
                    return Start * Math.Min(1f, Math.Max(0f, (Life - Age) / ShrinkTime));
                }

                float left = 1f - Share;
                return End + ((Start - End) * left * left);
            }
        }

        /// <summary>Opacity now. A clod stays solid, a puff thins out over the second half of its life.</summary>
        public readonly float Alpha
        {
            get
            {
                if (Form == SnowForm.Clod || Age < 0f)
                {
                    return Age < 0f ? 0f : Opacity;
                }

                float fade = Math.Max(0f, (Share - FadeFrom) / (1f - FadeFrom));
                return Opacity * (1f - (fade * fade));
            }
        }

        /// <summary>Part of its life that is over, 0 to 1.</summary>
        public readonly float Share => Life <= 0f ? 1f : Math.Min(1f, Math.Max(0f, Age / Life));

        private const float ShrinkTime = 0.1f;
        private const float FadeFrom = 0.35f;
    }

    /// <summary>A fixed number of pieces of snow. Nothing is allocated after construction, and no call reaches the engine.</summary>
    public sealed class SnowPool
    {
        private const float PuffFoot = 0.42f;

        private readonly SnowBit[] _bits;

        /// <summary>Creates an empty pool.</summary>
        /// <param name="capacity">Most pieces at once.</param>
        public SnowPool(int capacity)
        {
            _bits = new SnowBit[capacity];
        }

        /// <summary>Pieces that live now; they stand at 0 to Count - 1 in no order.</summary>
        public int Count { get; private set; }

        /// <summary>Most pieces at once.</summary>
        public int Capacity => _bits.Length;

        /// <summary>A piece.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>The piece, by reference, for reading.</returns>
        public ref readonly SnowBit At(int i)
        {
            return ref _bits[i];
        }

        /// <summary>Removes everything.</summary>
        public void Clear()
        {
            Count = 0;
        }

        /// <summary>
        /// Adds a piece. In a full pool the oldest piece of the lowest rank gives way, but only to a higher rank or, for the
        /// player's own snow, to a newer piece of the same rank.
        /// </summary>
        /// <param name="bit">The piece.</param>
        /// <returns>False when it was refused.</returns>
        public bool Add(in SnowBit bit)
        {
            if (Count < _bits.Length)
            {
                _bits[Count++] = bit;
                return true;
            }

            int weakest = 0;
            for (int i = 1; i < Count; i++)
            {
                if (_bits[i].Rank < _bits[weakest].Rank || (_bits[i].Rank == _bits[weakest].Rank && _bits[i].Age > _bits[weakest].Age))
                {
                    weakest = i;
                }
            }

            if (_bits[weakest].Rank < bit.Rank || bit.Rank == SnowRank.Tavi)
            {
                _bits[weakest] = bit;
                return true;
            }

            return false;
        }

        /// <summary>Moves all pieces and removes those whose life is over.</summary>
        /// <param name="dt">Seconds.</param>
        public void Tick(float dt)
        {
            for (int i = Count - 1; i >= 0; i--)
            {
                ref SnowBit bit = ref _bits[i];
                bit.Age += dt;
                if (bit.Age >= bit.Life)
                {
                    _bits[i] = _bits[--Count];
                    continue;
                }

                if (bit.Age <= 0f)
                {
                    continue;
                }

                bit.Velocity.y -= bit.Gravity * dt;
                bit.Position += bit.Velocity * dt;
                float lowest = bit.Floor + (bit.Size * (bit.Form == SnowForm.Puff ? PuffFoot : 0.3f));
                if (bit.Form != SnowForm.Streak && bit.Position.y < lowest)
                {
                    // A lump that comes down stays where it hits; it is snow on snow. A puff grows upwards from the ground, or the
                    // ground would cut its card in two.
                    bit.Position.y = lowest;
                    bit.Velocity = bit.Gravity > 0f ? Vector3.zero : bit.Velocity;
                }
            }
        }
    }

    /// <summary>Small repeatable random numbers, so a capture looks the same every time.</summary>
    public struct SnowRandom
    {
        private uint _state;

        /// <summary>Starts a row of numbers.</summary>
        /// <param name="seed">Any number.</param>
        public SnowRandom(uint seed)
        {
            _state = seed == 0 ? 1u : seed;
        }

        /// <summary>Next number.</summary>
        /// <returns>0 to 1.</returns>
        public float Next()
        {
            _state ^= _state << 13;
            _state ^= _state >> 17;
            _state ^= _state << 5;
            return (_state & 0xFFFFFF) / (float)0x1000000;
        }

        /// <summary>Next number in a range.</summary>
        /// <param name="from">Lowest.</param>
        /// <param name="to">Highest.</param>
        /// <returns>A number between them.</returns>
        public float Range(float from, float to)
        {
            return from + ((to - from) * Next());
        }
    }
}
