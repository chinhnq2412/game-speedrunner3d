using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The 2.4 s after an Overdrive was taken (UI_DESIGN.md section 7): the rim drains and the level runs to 0, then one district of the city
    /// lights up, then the new factor stamps in. The saved game has all of it from the first moment; this only shows it.
    /// </summary>
    public sealed class OverdriveChange
    {
        /// <summary>Seconds at which the level is 0, at which the factor stamps in, and at which the hall goes on.</summary>
        public const float DrainSeconds = 0.8f, StampAt = 1.6f, Length = 2.4f;

        private float _age;
        private int _fromLevel;
        private int _fromKmH;
        private float _fromFraction;
        private float _fromMultiplier;
        private bool _calm;

        /// <summary>True from the second confirmation until the hall goes on.</summary>
        public bool Running { get; private set; }

        /// <summary>The factor has stamped in.</summary>
        public bool Stamped => Running && _age >= StampAt;

        /// <summary>A tap may end the change now.</summary>
        public bool MaySkip => Running && _age >= DrainSeconds;

        /// <summary>How much of the new district is lit: 0 to 1 between 0.8 and 1.6 s. Without a running change everything that was won is lit: 1.</summary>
        public float LightShare => !Running ? 1f : Share(_age - DrainSeconds, StampAt - DrainSeconds);

        /// <summary>The level that the Speedo shows.</summary>
        public int Level => (int)Math.Ceiling(_fromLevel * Remaining);

        /// <summary>The filled part of the rim, 0 to 1.</summary>
        public float Fraction => _fromFraction * Remaining;

        // With Less motion nothing runs down: the new values are there at once.
        private float Remaining => _calm ? 0f : 1f - Share(_age, DrainSeconds);

        /// <summary>Starts the change with the values that the HUD has shown until now.</summary>
        /// <param name="level">Speed level.</param>
        /// <param name="kmH">Speed.</param>
        /// <param name="fraction">Filled part of the rim.</param>
        /// <param name="multiplier">Factor of the sparks.</param>
        /// <param name="calm">Less motion.</param>
        public void Begin(int level, int kmH, float fraction, float multiplier, bool calm)
        {
            Running = true;
            _age = 0f;
            _fromLevel = level;
            _fromKmH = kmH;
            _fromFraction = fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
            _fromMultiplier = multiplier;
            _calm = calm;
        }

        /// <summary>The speed that the Speedo shows.</summary>
        /// <param name="kmH">The speed of the new level.</param>
        /// <returns>A speed between the old and the new one.</returns>
        public int KmH(int kmH)
        {
            return kmH + (int)Math.Round((_fromKmH - kmH) * Remaining);
        }

        /// <summary>The factor that the chip under the Speedo shows: the old one until the new one has stamped in.</summary>
        /// <param name="multiplier">The new factor.</param>
        /// <returns>The factor to show.</returns>
        public float Multiplier(float multiplier)
        {
            return Running && !Stamped ? _fromMultiplier : multiplier;
        }

        /// <summary>Ends the change early. In the first 0.8 s it does nothing: a second tap on the button must not take the picture away.</summary>
        public void Skip()
        {
            if (MaySkip)
            {
                _age = Length;
            }
        }

        /// <summary>Ends the change at once, because the game has gone on by itself.</summary>
        public void Stop()
        {
            Running = false;
        }

        /// <summary>Lets time pass.</summary>
        /// <param name="dt">Seconds since the last picture.</param>
        /// <returns>True in the one tick in which the change ends and the hall may go on.</returns>
        public bool Tick(float dt)
        {
            if (!Running)
            {
                return false;
            }

            _age += dt;
            if (_age < Length)
            {
                return false;
            }

            Running = false;
            return true;
        }

        private static float Share(float age, float seconds)
        {
            return age <= 0f ? 0f : age >= seconds ? 1f : age / seconds;
        }
    }
}
