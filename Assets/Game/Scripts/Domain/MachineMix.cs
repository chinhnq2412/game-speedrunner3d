using System;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// How loud the machines are that sound without an end: the hum of the Spin Ring that Tavi runs in, the tyre that is nearest to him on the
    /// hill, and the belts of the town. No engine.
    /// </summary>
    public sealed class MachineMix
    {
        /// <summary>Metres from which on a tyre is heard. The cue of its row comes at 20.</summary>
        public const float TyreReach = 24f;

        /// <summary>Metres from which on a belt is heard. In a rest there is always one as near as half of that.</summary>
        public const float BeltReach = 12f;

        // The ring unfolds with a zip of its own; the hum comes up below its end. Seconds in the ring.
        private const float HumFrom = 0.25f;

        // Seconds from silence to full loudness and back.
        private const float FadeSeconds = 0.35f;

        // The hum stays under the steps, the tyre under its own warning, the belts under the ticks of their lamps.
        private const float HumLoudness = 0.35f, TyreLoudness = 0.45f, BeltLoudness = 0.4f;

        /// <summary>Gets the loudness of the ring, 0 to 1.</summary>
        public float Hum { get; private set; }

        /// <summary>Gets the loudness of the nearest tyre, 0 to 1.</summary>
        public float Tyre { get; private set; }

        /// <summary>Gets the side from which that tyre is heard, -1 left to 1 right.</summary>
        public float Side { get; private set; }

        /// <summary>Gets the loudness of the belts, 0 to 1.</summary>
        public float Belt { get; private set; }

        /// <summary>Moves on.</summary>
        /// <param name="rests">The game is paused, or a panel has ended the run: the machines are silent.</param>
        /// <param name="ringTime">Seconds since Tavi went into the ring; 0 outside.</param>
        /// <param name="tyreAway">Metres to the nearest tyre that rolls; infinite without one.</param>
        /// <param name="tyreSide">Where it is, -1 left to 1 right.</param>
        /// <param name="beltAway">Metres to the nearest belt, 0 on one; infinite without one.</param>
        /// <param name="dt">Seconds since the last call.</param>
        public void Tick(bool rests, float ringTime, float tyreAway, float tyreSide, float beltAway, float dt)
        {
            float near = Math.Max(0f, 1f - tyreAway / TyreReach);
            Hum = Towards(Hum, !rests && ringTime > HumFrom ? HumLoudness : 0f, HumLoudness * dt / FadeSeconds);
            Tyre = Towards(Tyre, rests ? 0f : near * near * TyreLoudness, TyreLoudness * dt / FadeSeconds);
            float belt = Math.Max(0f, 1f - beltAway / BeltReach);
            Belt = Towards(Belt, rests ? 0f : belt * BeltLoudness, BeltLoudness * dt / FadeSeconds);
            if (near > 0f)
            {
                Side = Towards(Side, Math.Max(-1f, Math.Min(1f, tyreSide)), 2f * dt / FadeSeconds);
            }
        }

        private static float Towards(float from, float to, float step)
        {
            return from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);
        }
    }
}
