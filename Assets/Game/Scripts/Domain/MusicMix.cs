using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>The two pieces of music. They have the same length, speed and chords, so one can become the other at any moment.</summary>
    public enum MusicTrack
    {
        /// <summary>The calm one of the title screen and the hall.</summary>
        Hall,

        /// <summary>The driving one of the zones and the plazas.</summary>
        Run
    }

    /// <summary>
    /// Which piece of music plays how loud. It changes with the place, steps back behind a knock-out, a result and a pause, and knows
    /// nothing of clips. No engine.
    /// </summary>
    public sealed class MusicMix
    {
        /// <summary>Seconds in which one piece becomes the other, and in which the music steps back.</summary>
        public const float CrossSeconds = 1.2f, DuckSeconds = 0.2f;

        /// <summary>Seconds in which the layer of the chase comes in over the music of a run, and in which it goes.</summary>
        public const float ChaseIn = 0.5f, ChaseOut = 1f;

        /// <summary>Loudness behind a panel, as a share.</summary>
        public const float Behind = 0.4f;

        // Together with the loudest cues at the same moment the sum stays below full scale.
        private const float HallLoudness = 0.4f, RunLoudness = 0.5f;

        private float _run;
        private float _chase;
        private float _front = 1f;
        private bool _started;

        /// <summary>Gets the piece that plays, or that the other one is changing into.</summary>
        public MusicTrack Track { get; private set; }

        /// <summary>Gets or sets whether Klonk hunts Tavi: a faster layer lies over the music of a run.</summary>
        public bool Chase { get; set; }

        /// <summary>Moves on.</summary>
        /// <param name="below">Part of the game; during a pause the part it rests in.</param>
        /// <param name="paused">The game rests.</param>
        /// <param name="dt">Seconds since the last call.</param>
        public void Tick(RunPhase below, bool paused, float dt)
        {
            bool panel = below == RunPhase.KnockOut || below == RunPhase.Result;
            if (!panel)
            {
                Track = below == RunPhase.Zone || below == RunPhase.Plaza || below == RunPhase.PowderReturn ? MusicTrack.Run : MusicTrack.Hall;
            }

            float goal = Track == MusicTrack.Run ? 1f : 0f;
            _run = _started ? Towards(_run, goal, dt / CrossSeconds) : goal;
            _chase = Towards(_chase, Chase ? 1f : 0f, dt / (Chase ? ChaseIn : ChaseOut));
            _front = Towards(_front, panel || paused ? Behind : 1f, dt * (1f - Behind) / DuckSeconds);
            _started = true;
        }

        /// <summary>Loudness of a piece now.</summary>
        /// <param name="track">The piece.</param>
        /// <param name="setting">The player's setting, 0 to 1.</param>
        /// <returns>0 to 1. At 0 the piece need not play at all.</returns>
        public float Volume(MusicTrack track, float setting)
        {
            // Sine and cosine keep the sum of both equally loud during the change.
            double turn = _run * Math.PI / 2.0;
            double share = track == MusicTrack.Run ? Math.Sin(turn) * RunLoudness : Math.Cos(turn) * HallLoudness;
            float volume = (float)share * _front * setting;
            return volume < 0.0005f ? 0f : volume;
        }

        /// <summary>Loudness of the layer of the chase now. It is never heard without the music of a run, with which it steps back behind a panel.</summary>
        /// <param name="setting">The player's setting, 0 to 1.</param>
        /// <returns>0 to 1.</returns>
        public float ChaseVolume(float setting)
        {
            float volume = _chase * Volume(MusicTrack.Run, setting);
            return volume < 0.0005f ? 0f : volume;
        }

        private static float Towards(float from, float to, float step)
        {
            return from < to ? Math.Min(to, from + step) : Math.Max(to, from - step);
        }
    }
}
