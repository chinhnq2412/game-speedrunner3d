using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Follows the battery of zone 9 (zones-4-9/README.md section 7): a lost bar stays in its place until the HUD can be seen again after the
    /// knock-out, and falls out then. A battery that gets fuller belongs to a new run and shows at once.
    /// </summary>
    public sealed class BatteryHold
    {
        /// <summary>Seconds in which a lost bar falls out.</summary>
        public const float FallSeconds = 0.3f;

        private float _age;

        /// <summary>Bars at the start of the zone; 0 when there is no battery.</summary>
        public int Full { get; private set; }

        /// <summary>Bars that are left.</summary>
        public int Left { get; private set; }

        /// <summary>Lost bars that can still be seen, to the right of those that are left.</summary>
        public int Falling { get; private set; }

        /// <summary>How far they have fallen, 0 to 1.</summary>
        public float Fall => _age / FallSeconds;

        /// <summary>Takes the battery of a picture.</summary>
        /// <param name="bars">Bars that are left.</param>
        /// <param name="full">Bars at the start of the zone; 0 outside of it.</param>
        /// <param name="seen">The HUD is fully there. Before that a lost bar waits.</param>
        /// <param name="calm">Less motion: a lost bar is gone at once.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        /// <returns>True when other bars are to be drawn than before.</returns>
        public bool Tick(int bars, int full, bool seen, bool calm, float dt)
        {
            int all = Math.Max(0, full);
            int left = Math.Max(0, Math.Min(all, bars));
            if (all != Full || left > Left)
            {
                Full = all;
                Left = left;
                Drop();
                return true;
            }

            // First the time that has passed, then a new loss: the picture in which the bar is hit takes nothing from its fall.
            bool changed = false;
            if (Falling > 0 && seen)
            {
                _age += dt;
                if (_age >= FallSeconds)
                {
                    Drop();
                    changed = true;
                }
            }

            if (left < Left)
            {
                Falling += Left - left;
                Left = left;
                _age = 0f;
                changed = true;
            }

            if (calm && Falling > 0)
            {
                Drop();
                changed = true;
            }

            return changed;
        }

        private void Drop()
        {
            Falling = 0;
            _age = 0f;
        }
    }
}
