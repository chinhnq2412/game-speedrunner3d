using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Decides when the marker of a danger behind Tavi shows, what it says and how fast it beats (zones-4-9/README.md section 6). A road that
    /// falls away shows from 15 m on and goes a metre later, so that it does not flicker at the limit. Klonk shows at any distance.
    /// </summary>
    public sealed class ChaseHold
    {
        /// <summary>Metres at which the falling road comes and goes, and those below which any marker beats faster.</summary>
        public const float ComesBelow = 15f, GoesAbove = 16f, HurriesBelow = 6f;

        /// <summary>Seconds of a beat. Even the fast one comes no more than three times in a second.</summary>
        public const float SlowBeat = 0.6f, FastBeat = 1f / 3f;

        // By the number of the danger in HudModel.Behind.
        private const int FallingRoad = 1;

        // Share of the present beat that is over, 0 to 1.
        private float _share;

        /// <summary>What shows: 0 nothing, 1 a road that falls away, 2 Klonk.</summary>
        public int Kind { get; private set; }

        /// <summary>Whole metres back to it. It rounds down, so it never promises more room than there is.</summary>
        public int Metres { get; private set; }

        /// <summary>How far the plate has swollen in its beat, 0 to 1.</summary>
        public float Swell => 0.5f - (0.5f * (float)Math.Cos(2.0 * Math.PI * _share));

        /// <summary>Takes the danger of a picture.</summary>
        /// <param name="kind">0 none, 1 a road that falls away, 2 Klonk.</param>
        /// <param name="metres">Metres from Tavi back to it.</param>
        /// <param name="allowed">False clears it at once: the HUD has gone, or Tavi is knocked out.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(int kind, float metres, bool allowed, float dt)
        {
            bool near = kind != FallingRoad || metres < ComesBelow || (Kind == kind && metres <= GoesAbove);
            if (!allowed || kind == 0 || !near)
            {
                Kind = 0;
                Metres = 0;
                _share = 0f;
                return;
            }

            // A marker that has just come begins at rest.
            _share = Kind == kind ? _share + (dt / (metres < HurriesBelow ? FastBeat : SlowBeat)) : 0f;
            _share -= (float)Math.Floor(_share);
            Kind = kind;
            Metres = Math.Max(0, (int)Math.Floor(metres));
        }
    }
}
