using System;
using GameFactory.Core;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The switch between the real game and a play test. A build offers it only when a text file with this name lies in a Resources folder. The
    /// file is no part of the project: only the copy from which a play-test build is made gets it.
    /// </summary>
    public sealed class PlayTestMode : IPlayTest, IDisposable
    {
        /// <summary>Name of the text file, and of the choice that is remembered between two starts of the app.</summary>
        public const string Name = "speedrunner-playtest";

        private readonly ProgressService _progress;
        private bool _turning;
        private bool _over;

        /// <summary>Creates the switch of one session.</summary>
        /// <param name="progress">The saved game of this session.</param>
        public PlayTestMode(ProgressService progress)
        {
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
        }

        /// <summary>Gets or sets whether the play test is offered, whatever the build holds. For tests; null looks for the file.</summary>
        public static bool? Offer { get; set; }

        /// <summary>Gets whether this build offers the play test.</summary>
        public static bool Offered => Offer ?? (Resources.Load<TextAsset>(Name) != null);

        /// <summary>Gets whether the next session is a play test. A choice that another build has left behind counts for nothing.</summary>
        public static bool Chosen => Offered && PlayerPrefs.GetInt(Name, 0) != 0;

        /// <inheritdoc/>
        public bool On => _progress.PlayTest;

        /// <inheritdoc/>
        public async void Turn(bool on)
        {
            if (_turning || _over || on == On)
            {
                return;
            }

            _turning = true;
            try
            {
                // Everything of this game is on disk before the other one is read, also what a finger changes in the meantime.
                do
                {
                    await _progress.FlushAsync();
                }
                while (_progress.IsDirty);
            }
            catch (SaveException)
            {
                // The service has told it and tries again. Nobody leaves a game that is not saved.
                _turning = false;
                return;
            }

            // The scene may have gone while the disk was busy.
            if (_over)
            {
                return;
            }

            PlayerPrefs.SetInt(Name, on ? 1 : 0);
            PlayerPrefs.Save();
            SceneManager.LoadScene(SceneManager.GetActiveScene().path);
        }

        /// <summary>Ends the switch with its scene.</summary>
        public void Dispose()
        {
            _over = true;
        }
    }
}
