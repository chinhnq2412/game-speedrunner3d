using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Lets the phone answer at the few moments that count. Steps never do. Two pulses that come close together become one, the stronger,
    /// because a motor that is asked twice only hums.
    /// </summary>
    public sealed class Haptics
    {
        private const float Apart = 0.15f;

        // Levels that come within a second are one event for the eye as well.
        private const float LevelsApart = 1f;

        private readonly Action<HapticPulse> _motor;
        private readonly Func<ProgressData> _settings;
        private readonly int[] _played = new int[4];
        private HapticPulse _last;
        private HapticPulse _later;
        private float _since = float.PositiveInfinity;
        private float _laterIn = float.PositiveInfinity;

        /// <summary>Creates the class.</summary>
        /// <param name="motor">Moves the motor of the phone; null where there is none.</param>
        /// <param name="settings">Gives the saved game with the setting.</param>
        public Haptics(Action<HapticPulse> motor, Func<ProgressData> settings)
        {
            _motor = motor;
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Gives how often a pulse was played since the start, also on a device without a motor.</summary>
        /// <param name="pulse">The pulse.</param>
        /// <returns>The number.</returns>
        public int Played(HapticPulse pulse)
        {
            return _played[(int)pulse];
        }

        /// <summary>Plays a pulse, unless the setting is off or a pulse as strong has only just been played.</summary>
        /// <param name="pulse">The pulse.</param>
        public void Play(HapticPulse pulse)
        {
            float apart = pulse == HapticPulse.Light && _last == HapticPulse.Light ? LevelsApart : Apart;
            if (!_settings().vibration || (_since < apart && pulse <= _last))
            {
                return;
            }

            _last = pulse;
            _since = 0f;
            _played[(int)pulse]++;
            _motor?.Invoke(pulse);
        }

        /// <summary>Plays a pulse after a time. Only one can wait.</summary>
        /// <param name="pulse">The pulse.</param>
        /// <param name="seconds">Seconds of the picture's clock.</param>
        public void PlayLater(HapticPulse pulse, float seconds)
        {
            _later = pulse;
            _laterIn = seconds;
        }

        /// <summary>Counts the time. Call it once a picture, also while the game rests.</summary>
        /// <param name="dt">Seconds since the last call.</param>
        public void Tick(float dt)
        {
            _since += dt;
            _laterIn -= dt;
            if (_laterIn <= 0f)
            {
                _laterIn = float.PositiveInfinity;
                Play(_later);
            }
        }
    }
}
