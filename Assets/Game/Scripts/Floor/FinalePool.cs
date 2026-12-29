using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>What a piece of the finish effects looks like.</summary>
    public enum FinaleForm : byte
    {
        /// <summary>A star that flies out of a beacon.</summary>
        Spark,

        /// <summary>Two rays of a firework, from tip to tip through its middle, each a row of lights.</summary>
        Ray,

        /// <summary>A soft light that grows and fades.</summary>
        Glow,

        /// <summary>A ring that spreads round a beacon.</summary>
        Ring,

        /// <summary>A piece of coloured paper that sails down.</summary>
        Paper,

        /// <summary>A rocket on its way up. Where its life ends a firework opens.</summary>
        Rocket
    }

    /// <summary>One piece in the air.</summary>
    public struct FinaleBit
    {
        /// <summary>World place, velocity in m/s, and for a ray its direction, 1 long: its place is the middle of the firework.</summary>
        public Vector3 Position, Velocity, Way;

        /// <summary>Size, or length of a ray, at the start and at the end in metres, age and life in seconds, opacity at the start.</summary>
        public float Start, End, Age, Life, Opacity;

        /// <summary>Pull in m/s², share of the speed that the air takes in a second, turn in radians and radians in a second.</summary>
        public float Gravity, Drag, Turn, TurnRate;

        /// <summary>Colour (sRGB).</summary>
        public Color32 Colour;

        /// <summary>Look.</summary>
        public FinaleForm Form;

        /// <summary>Part of its life that is over, 0 to 1.</summary>
        public readonly float Share => Life <= 0f ? 1f : Math.Min(1f, Math.Max(0f, Age / Life));

        /// <summary>Size now, in metres. A firework opens fast and comes to rest, as if the air held its lights.</summary>
        public readonly float Size
        {
            get
            {
                float left = 1f - Share;
                return Start + ((End - Start) * (Form == FinaleForm.Ray ? 1f - (left * left * left * left) : Share));
            }
        }

        /// <summary>Opacity now: full over the first half of its life, then it goes. A light and a ring go from the start.</summary>
        public readonly float Alpha
        {
            get
            {
                float fade = Form == FinaleForm.Glow || Form == FinaleForm.Ring ? Share : Math.Max(0f, (2f * Share) - 1f);
                return Opacity * (1f - fade);
            }
        }
    }

    /// <summary>
    /// A fixed number of pieces, moved by plain arithmetic. Nothing is allocated after construction, and no call reaches the engine. A full
    /// pool refuses a new piece: a firework with fewer sparks is still one.
    /// </summary>
    public sealed class FinalePool
    {
        // Metres to each side by which a piece of paper sways while it turns once.
        private const float Sways = 0.25f;

        private readonly FinaleBit[] _bits;

        /// <summary>Creates an empty pool.</summary>
        /// <param name="capacity">Most pieces at once.</param>
        public FinalePool(int capacity)
        {
            _bits = new FinaleBit[capacity];
        }

        /// <summary>Pieces that live now; they stand at 0 to Count - 1 in no order.</summary>
        public int Count { get; private set; }

        /// <summary>Most pieces at once.</summary>
        public int Capacity => _bits.Length;

        /// <summary>A piece.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>The piece, by reference, for reading.</returns>
        public ref readonly FinaleBit At(int i)
        {
            return ref _bits[i];
        }

        /// <summary>Removes everything.</summary>
        public void Clear()
        {
            Count = 0;
        }

        /// <summary>Adds a piece.</summary>
        /// <param name="bit">The piece.</param>
        /// <returns>False when there is no room.</returns>
        public bool Add(in FinaleBit bit)
        {
            if (Count == _bits.Length)
            {
                return false;
            }

            _bits[Count++] = bit;
            return true;
        }

        /// <summary>Moves all pieces and removes those whose life is over.</summary>
        /// <param name="dt">Seconds.</param>
        /// <param name="arrived">Rockets that have arrived in this step are written here.</param>
        /// <returns>How many have. More than the array holds are left out.</returns>
        public int Tick(float dt, FinaleBit[] arrived)
        {
            int tops = 0;
            for (int i = Count - 1; i >= 0; i--)
            {
                ref FinaleBit bit = ref _bits[i];
                bit.Age += dt;
                if (bit.Age >= bit.Life)
                {
                    if (bit.Form == FinaleForm.Rocket && tops < arrived.Length)
                    {
                        arrived[tops++] = bit;
                    }

                    _bits[i] = _bits[--Count];
                    continue;
                }

                bit.Velocity *= Math.Max(0f, 1f - (bit.Drag * dt));
                bit.Velocity.y -= bit.Gravity * dt;
                bit.Position += bit.Velocity * dt;
                if (bit.TurnRate != 0f)
                {
                    bit.Turn += bit.TurnRate * dt;
                    bit.Position.x += Sways * bit.TurnRate * dt * (float)Math.Cos(bit.Turn);
                }
            }

            return tops;
        }
    }
}
