using System;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Names the moments that sound, with the ids of the asset list in ART_DIRECTION.md: each id is the name of a file in Art/Audio. It asks
    /// the audio service of the kit, which plays the clip of its library, and a test can read there what was asked for.
    /// </summary>
    public sealed class SoundBoard
    {
        /// <summary>Cues of the runner.</summary>
        public const string Step = "sfx-spark-step", SnowStep = "sfx-snow-step", Jump = KitCues.Jump, Land = KitCues.Land,
            SnowLand = "sfx-snow-land", SnowFall = "sfx-snow-fall", KnockOut = "sfx-knockout", Arrive = KitCues.Respawn;

        /// <summary>Cues of the progress and of the machines.</summary>
        public const string Level = "sfx-level", Bank = "sfx-bank", Go = "sfx-go", Equip = "sfx-equip", Ring = "sfx-spin-ring",
            ZoneCleared = "sfx-zone-cleared", Overdrive = "sfx-overdrive", Click = "sfx-ui-click";

        /// <summary>A tyre comes near. The list has it with the loop of the machines.</summary>
        public const string TyreRoll = "sfx-machines";

        /// <summary>Cues of Klonk and of the crew.</summary>
        public const string KlonkKey = "sfx-klonk-key", KlonkLift = "sfx-klonk-lift", KlonkStomp = "sfx-klonk-stomp", Cheer = "sfx-crew-cheer";

        /// <summary>The fans of Gust Alley: they spin up before each gust, and then it blows.</summary>
        public const string FanSpin = "sfx-fan-spin", WindGust = "sfx-wind-gust";

        /// <summary>The presses: they shake before they fall, land, and lift again.</summary>
        public const string PressShake = "sfx-press-shake", PressLand = "sfx-press-land", PressLift = "sfx-press-lift";

        /// <summary>The lamps over the belts, before another belt helps, and the roller that throws a runner back.</summary>
        public const string BeltTick = "sfx-belt-tick", BeltRoller = "sfx-belt-roller";

        /// <summary>A road that falls away behind Tavi: some rows of it, and the tick when it has come nearer.</summary>
        public const string FadeCrackle = "sfx-fade-crackle", FadeTick = "sfx-fade-tick";

        /// <summary>The bolsters of a group as they cross the road.</summary>
        public const string SwingPass = "sfx-swing-pass";

        /// <summary>Zone 9: a beacon lights up, a bar of the battery is gone, Klonk's steps and his snowball, and the fanfare on the line.</summary>
        public const string Beacon = "sfx-beacon", BarLost = "sfx-bar-lost", KlonkRun = "sfx-klonk-run", BallThrow = "sfx-snowball-throw", BallBurst = "sfx-snowball-burst",
            Finish = "sfx-finish";

        // Three steps a second for minutes: the same sound again and again would turn into a machine gun. The order never plays one twice.
        private static readonly string[] Ends = { string.Empty, "-2", "-3", "-4" };
        private static readonly int[] Order = { 0, 2, 1, 3, 1, 0, 3, 2 };
        private static readonly string[] Steps = Array.ConvertAll(Ends, end => Step + end);
        private static readonly string[] SnowSteps = Array.ConvertAll(Ends, end => SnowStep + end);

        private readonly IAudioService _audio;
        private readonly Func<ProgressData> _settings;
        private int _step;
        private int _crewStep;
        private bool _tapped;
        private float _heard = float.NaN;

        /// <summary>Creates the board.</summary>
        /// <param name="audio">Audio service of the kit.</param>
        /// <param name="settings">Gives the saved game with the loudness.</param>
        public SoundBoard(IAudioService audio, Func<ProgressData> settings)
        {
            _audio = audio ?? throw new ArgumentNullException(nameof(audio));
            _settings = settings ?? throw new ArgumentNullException(nameof(settings));
        }

        /// <summary>Gets the last cue that was asked for, also while the sound is off. Steps and the co-players are left out: they never stop.</summary>
        public string Last { get; private set; } = string.Empty;

        /// <summary>Asks for a cue.</summary>
        /// <param name="cue">One of the ids above.</param>
        /// <param name="volume">0 to 1, on top of the setting.</param>
        /// <param name="pitch">1 is the recorded pitch. A lower one also makes the cue longer.</param>
        public void Play(string cue, float volume = 1f, float pitch = 1f)
        {
            Last = cue;
            _tapped = false;
            Ask(cue, volume, pitch);
        }

        /// <summary>A step of Tavi: a tick over a crunch of snow.</summary>
        /// <param name="volume">0 to 1, on top of the setting.</param>
        /// <param name="rim">How full the rim of the Speedo is, 0 to 1. The tick rises with it in the notes of the music; the snow does not.</param>
        public void TaviStep(float volume, float rim)
        {
            int variant = Order[_step++ % Order.Length];
            Ask(Steps[variant], volume, PitchOf(rim));
            Ask(SnowSteps[variant], volume, 1f);
        }

        /// <summary>A step of a co-player: snow alone.</summary>
        /// <param name="volume">0 to 1, on top of the setting.</param>
        public void CrewStep(float volume)
        {
            Ask(SnowSteps[Order[_crewStep++ % Order.Length]], volume, 1f);
        }

        /// <summary>Two co-players call out: a cheer, or a greeting when it is quiet.</summary>
        /// <param name="volume">0 to 1, on top of the setting.</param>
        public void CrewCall(float volume)
        {
            Ask(Cheer, volume, 1f);
        }

        /// <summary>A button was tapped. It clicks with the next picture, unless what it did has a sound of its own: one event, one cue.</summary>
        public void Tap()
        {
            _tapped = true;
        }

        /// <summary>
        /// Plays the click of a button that nothing else has answered. Whoever moves the slider of the loudness hears a click as loud as the
        /// game will be. Call it once a picture.
        /// </summary>
        public void Present()
        {
            float loudness = _settings().sound;
            bool moved = !float.IsNaN(_heard) && loudness != _heard;
            _heard = loudness;
            if (_tapped || moved)
            {
                Play(Click);
            }
        }

        /// <summary>Gives the pitch of a step: the first, second, third and fifth note of the scale, one for each quarter of the rim.</summary>
        /// <param name="rim">0 to 1.</param>
        /// <returns>Factor on the recorded pitch.</returns>
        public static float PitchOf(float rim)
        {
            return rim < 0.25f ? 1f : rim < 0.5f ? 1.125f : rim < 0.75f ? 1.25f : 1.5f;
        }

        private void Ask(string cue, float volume, float pitch)
        {
            float loudness = volume * _settings().sound;
            if (loudness > 0f)
            {
                _audio.Play(cue, pitch, loudness);
            }
        }
    }
}
