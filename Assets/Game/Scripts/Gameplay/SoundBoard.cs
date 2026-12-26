using System;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Names the moments that will sound, with the ids of the asset list in ART_DIRECTION.md. There are no recordings yet: the audio
    /// service of the kit keeps the request and stays silent, and a test can read it there.
    /// </summary>
    public sealed class SoundBoard
    {
        /// <summary>Cues of the runner.</summary>
        public const string Step = "sfx-spark-step", SnowStep = "sfx-snow-step", Jump = KitCues.Jump, Land = KitCues.Land,
            SnowLand = "sfx-snow-land", SnowFall = "sfx-snow-fall", KnockOut = "sfx-knockout", Arrive = KitCues.Respawn;

        /// <summary>Cues of the progress and of the machines.</summary>
        public const string Level = "sfx-level", Bank = "sfx-bank", Go = "sfx-go", Equip = "sfx-equip", Ring = "sfx-spin-ring";

        /// <summary>Cues of Klonk and of the crew.</summary>
        public const string KlonkKey = "sfx-klonk-key", KlonkLift = "sfx-klonk-lift", KlonkStomp = "sfx-klonk-stomp", Cheer = "sfx-crew-cheer";

        private readonly IAudioService _audio;
        private readonly Func<ProgressData> _settings;

        /// <summary>Creates the board.</summary>
        /// <param name="audio">Audio service of the kit.</param>
        /// <param name="settings">Gives the saved game with the loudness.</param>
        public SoundBoard(IAudioService audio, Func<ProgressData> settings)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Gets the last cue that was asked for, also while the sound is off.</summary>
        public string Last { get; private set; } = string.Empty;

        /// <summary>Asks for a cue.</summary>
        /// <param name="cue">One of the ids above.</param>
        /// <param name="volume">0 to 1, on top of the setting.</param>
        /// <param name="pitch">1 is the recorded pitch.</param>
        public void Play(string cue, float volume = 1f, float pitch = 1f)
        {
            Last = cue;
            float loudness = volume * _settings().sound;
            if (loudness > 0f)
            {
                _audio.Play(cue, pitch, loudness);
            }
        }
    }
}
