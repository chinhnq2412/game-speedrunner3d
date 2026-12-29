using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Plays what has no end: the two pieces of music and the layer of the chase as <see cref="MusicMix"/> says, the hum of the Spin Ring, the nearest tyre and the belts
    /// as <see cref="MachineMix"/> says. Both pieces have the same length and the same chords at the same moment. They start together and run
    /// side by side, one of them silent, so that their beats fit at every change; the engine does not decode what is silent. The layer of the
    /// chase is as long as they are and runs with them from the same sample on, also while nobody hears it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LoopPlayer : MonoBehaviour
    {
        // The music and the machines are never the voice that has to give way when many cues play. 0 is the most important one.
        private const int MusicPriority = 0, MachinePriority = 32;

        // Seconds until both pieces begin: long enough for both to be ready, so that they begin with the same sample.
        private const double StartsIn = 0.1;

        // Full to one side would sound broken on headphones.
        private const float WidestSide = 0.7f;

        [SerializeField] private AudioClip _hall;
        [SerializeField] private AudioClip _run;
        [SerializeField] private AudioClip _ring;
        [SerializeField] private AudioClip _tyre;
        [SerializeField] private AudioClip _belt;
        [Tooltip("Layer over the music of a run. Only a build with zone 9 has it.")]
        [SerializeField] private AudioClip _chase;

        private readonly MusicMix _music = new MusicMix();
        private readonly MachineMix _machines = new MachineMix();
        private AudioSource _hallSource;
        private AudioSource _runSource;
        private AudioSource _ringSource;
        private AudioSource _tyreSource;
        private AudioSource _beltSource;
        private AudioSource _chaseSource;

        /// <summary>Gets the piece of music that plays, or that the other one is changing into.</summary>
        public MusicTrack Track => _music.Track;

        /// <summary>Gets the source of the layer of the chase; null before the first picture and in a build without one.</summary>
        public AudioSource ChaseSource => _chaseSource;

        /// <summary>Gets the source of the hum of the Spin Ring; null before the first picture.</summary>
        public AudioSource RingSource => _ringSource;

        /// <summary>Gets the source of the nearest tyre; null before the first picture.</summary>
        public AudioSource TyreSource => _tyreSource;

        /// <summary>Gets the source of the belts; null before the first picture.</summary>
        public AudioSource BeltSource => _beltSource;

        /// <summary>Sets the clips. For the builder of the scene.</summary>
        /// <param name="hall">Music of the title screen and the hall.</param>
        /// <param name="run">Music of a run.</param>
        /// <param name="ring">Hum of the Spin Ring.</param>
        /// <param name="tyre">A tyre that rolls.</param>
        /// <param name="belt">Belts that run.</param>
        /// <param name="chase">Layer over the music of a run while Klonk hunts Tavi, or null in a build without zone 9.</param>
        public void Configure(AudioClip hall, AudioClip run, AudioClip ring, AudioClip tyre, AudioClip belt, AudioClip chase = null)
        {
            _hall = hall;
            _run = run;
            _ring = ring;
            _tyre = tyre;
            _belt = belt;
            _chase = chase;
        }

        /// <summary>Lets the layer of the chase come in or go. It fades by itself with <see cref="PlayMusic"/>.</summary>
        /// <param name="on">Klonk hunts Tavi.</param>
        public void SetChase(bool on)
        {
            _music.Chase = on;
        }

        /// <summary>Gets the source of a piece of music.</summary>
        /// <param name="track">The piece.</param>
        /// <returns>Its source; null before the first picture.</returns>
        public AudioSource SourceOf(MusicTrack track)
        {
            return track == MusicTrack.Hall ? _hallSource : _runSource;
        }

        /// <summary>Moves the music on. Call it once a picture, also while the game rests.</summary>
        /// <param name="below">Part of the game; during a pause the part it rests in.</param>
        /// <param name="paused">The game rests.</param>
        /// <param name="setting">The player's loudness of the music, 0 to 1.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void PlayMusic(RunPhase below, bool paused, float setting, float dt)
        {
            Prepare();
            _music.Tick(below, paused, dt);
            _hallSource.volume = _music.Volume(MusicTrack.Hall, setting);
            _runSource.volume = _music.Volume(MusicTrack.Run, setting);
            if (_chaseSource != null)
            {
                _chaseSource.volume = _music.ChaseVolume(setting);
            }

            bool heard = setting > 0f;
            if (heard != (_hallSource.isPlaying && _runSource.isPlaying))
            {
                _hallSource.Stop();
                _runSource.Stop();
                if (_chaseSource != null)
                {
                    _chaseSource.Stop();
                }

                if (heard)
                {
                    double start = AudioSettings.dspTime + StartsIn;
                    _hallSource.PlayScheduled(start);
                    _runSource.PlayScheduled(start);
                    if (_chaseSource != null)
                    {
                        _chaseSource.PlayScheduled(start);
                    }
                }
            }
        }

        /// <summary>Moves the machines on. Call it once a picture, also while the game rests.</summary>
        /// <param name="rests">The machines are silent.</param>
        /// <param name="ringTime">Seconds since Tavi went into the ring; 0 outside.</param>
        /// <param name="tyreAway">Metres to the nearest tyre that rolls; infinite without one.</param>
        /// <param name="tyreSide">Where it is, -1 left to 1 right.</param>
        /// <param name="beltAway">Metres to the nearest belt, 0 on one; infinite without one.</param>
        /// <param name="setting">The player's loudness of the sounds, 0 to 1.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void PlayMachines(bool rests, float ringTime, float tyreAway, float tyreSide, float beltAway, float setting, float dt)
        {
            Prepare();
            _machines.Tick(rests, ringTime, tyreAway, tyreSide, beltAway, dt);
            Follow(_ringSource, _machines.Hum * setting);
            _tyreSource.panStereo = WidestSide * _machines.Side;
            Follow(_tyreSource, _machines.Tyre * setting);
            Follow(_beltSource, _machines.Belt * setting);
        }

        private void Prepare()
        {
            if (_hallSource == null)
            {
                _hallSource = Make(_hall, MusicPriority);
                _runSource = Make(_run, MusicPriority);
                _ringSource = Make(_ring, MachinePriority);
                _tyreSource = Make(_tyre, MachinePriority);
                _beltSource = Make(_belt, MachinePriority);
                _chaseSource = _chase != null ? Make(_chase, MusicPriority) : null;
            }
        }

        private AudioSource Make(AudioClip clip, int priority)
        {
            var source = gameObject.AddComponent<AudioSource>();
            source.clip = clip;
            source.loop = true;
            source.playOnAwake = false;
            source.spatialBlend = 0f;
            source.priority = priority;
            source.volume = 0f;
            return source;
        }

        private static void Follow(AudioSource source, float volume)
        {
            source.volume = volume;
            if (volume > 0f && !source.isPlaying)
            {
                source.Play();
            }
            else if (volume <= 0f && source.isPlaying)
            {
                source.Stop();
            }
        }
    }
}
