using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using GameFactory.Core;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The only owner of the saved game. It changes its own copy through <see cref="ProgressRules"/>, shows others a second one, and
    /// writes through the Core's save manager, which keeps a backup: at once after a bank, a purchase and a paid start, else
    /// every 10 s when something changed. Steps make no garbage; only a write does.
    /// </summary>
    public sealed class ProgressService : IProgressService, IDisposable
    {
        /// <summary>Name of the schema and of the only slot.</summary>
        public const string SchemaId = "speedrunner-progress", Slot = "main";

        /// <summary>Version of the schema.</summary>
        public const int SchemaVersion = 1;

        /// <summary>Longest time in seconds that a change waits for the disk.</summary>
        public const float AutosaveSeconds = 10f;

        // A slider of the settings changes many times a second; it is written when it has come to rest for this time at the latest.
        private const float SettingsSeconds = 0.5f;
        private const int QuitMilliseconds = 2000;

        private readonly SaveManager<ProgressData> _store;
        private readonly ProgressData _own = new ProgressData();
        private ProgressData _shown = new ProgressData();
        private ProgressData _spare = new ProgressData();
        private Task _write = Task.CompletedTask;
        private float _due = float.PositiveInfinity;
        private bool _mayWrite = true;
        private bool _failed;

        /// <summary>Creates the service with a new game. <see cref="LoadAsync"/> brings the saved one.</summary>
        /// <param name="store">The save manager; the service disposes it.</param>
        public ProgressService(SaveManager<ProgressData> store)
        {
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        /// <inheritdoc/>
        public event Action Changed;

        /// <inheritdoc/>
        public ProgressData Current => _shown;

        /// <summary>Gets whether there is something that is not on disk yet.</summary>
        public bool IsDirty => !float.IsPositiveInfinity(_due);

        /// <summary>Gets what the player has to know about the disk: 0 nothing, 1 a write failed and is tried again, 2 this session is not saved.</summary>
        public int Notice => !_mayWrite ? 2 : _failed ? 1 : 0;

        /// <summary>Gets the number of writes since the start.</summary>
        public int Writes { get; private set; }

        /// <summary>
        /// Reads the saved game. A damaged one is set aside by the save manager and a new game begins. A file of a later version or
        /// one that cannot be opened stays as it is: the game runs, but writes nothing over it.
        /// </summary>
        /// <returns>A task that ends when the game may start.</returns>
        public async Task LoadAsync()
        {
            try
            {
                SaveRecord<ProgressData> record = await _store.LoadAsync(Slot);
                ProgressRules.Repair(record.Data);
                Copy(record.Data, _own);
                if (ProgressRules.CloseLostRun(_own))
                {
                    WriteWithin(AutosaveSeconds);
                }
            }
            catch (SaveException error)
            {
                bool fresh = error.Error == SaveError.Missing || error.Error == SaveError.Corrupted;
                _mayWrite = fresh;
                if (error.Error != SaveError.Missing)
                {
                    Debug.LogWarning(fresh ? "The saved game is damaged; a new one begins." : "The saved game cannot be used (" + error.Error + "); this session is not saved.");
                }
            }

            Publish();
        }

        /// <summary>Counts the time to the next write. Call it once a picture, also while the game is paused.</summary>
        /// <param name="dt">Seconds since the last call.</param>
        public void Tick(float dt)
        {
            _due -= dt;
            if (_due <= 0f)
            {
                Write();
            }
        }

        /// <inheritdoc/>
        public int AddStep(double sparks)
        {
            int gained = ProgressRules.AddStep(_own, sparks);
            WriteWithin(AutosaveSeconds);
            Publish();
            return gained;
        }

        /// <inheritdoc/>
        public bool TryBuySneakers(int index)
        {
            if (!ProgressRules.TryBuySneakers(_own, index))
            {
                return false;
            }

            Write();
            Publish();
            return true;
        }

        /// <inheritdoc/>
        public void StartRun(int fee)
        {
            if (!ProgressRules.StartRun(_own, fee))
            {
                return;
            }

            WriteWithin(AutosaveSeconds);
            if (fee > 0)
            {
                Write();
            }

            Publish();
        }

        /// <inheritdoc/>
        public void EnterZone(int zone)
        {
            ProgressRules.EnterZone(_own, zone);
            WriteWithin(AutosaveSeconds);
            Publish();
        }

        /// <inheritdoc/>
        public void EndRun(int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes)
        {
            EndRun(prize, lastClearedZone, zoneTimes, false, false);
        }

        /// <summary>Ends the open run and notes which panel follows, in the same single write.</summary>
        /// <param name="prize">Medals won, 0 after a knock-out.</param>
        /// <param name="lastClearedZone">1 to 3, or 0.</param>
        /// <param name="zoneTimes">Seconds of the zones cleared in this run, zone 1 first.</param>
        /// <param name="panel">A result panel follows.</param>
        /// <param name="banked">It is the panel of a bank.</param>
        public void EndRun(int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes, bool panel, bool banked)
        {
            if (!ProgressRules.EndRun(_own, prize, lastClearedZone, zoneTimes))
            {
                return;
            }

            _own.firstResult |= panel;
            _own.firstBank |= panel && banked;
            Write();
            Publish();
        }

        // Sets the speed level at once, also downwards. Only the automatic player and the tests can ask for it.
        internal void SetLevel(int level)
        {
            if (_own.level != level || _own.sparks != 0.0)
            {
                _own.level = level;
                _own.sparks = 0.0;
                WriteWithin(AutosaveSeconds);
                Publish();
            }
        }

        /// <summary>Counts a visit to the hall.</summary>
        public void VisitHall()
        {
            _own.hallVisits++;
            WriteWithin(AutosaveSeconds);
            Publish();
        }

        /// <inheritdoc/>
        public void ApplySettings(Action<ProgressData> change)
        {
            if (change == null)
            {
                throw new ArgumentNullException(nameof(change));
            }

            // Only the settings come back: a panel can give nobody Medals.
            var copy = new ProgressData();
            Copy(_own, copy);
            change(copy);
            ProgressRules.Repair(copy);
            CopySettings(copy, _own);
            WriteWithin(SettingsSeconds);
            Publish();
        }

        /// <inheritdoc/>
        public Task FlushAsync()
        {
            return IsDirty ? Write() : _write;
        }

        /// <summary>Writes what is left and waits for it a moment, because nothing runs after the app has quit.</summary>
        public void FlushAndWait()
        {
            if (IsDirty)
            {
                Write();
            }

            // On a worker, so that no part of the write waits for the thread that waits here.
            Task.Run(() => _store.WhenIdleAsync()).Wait(QuitMilliseconds);
        }

        /// <summary>Closes the store. Writes that have begun still end.</summary>
        public void Dispose()
        {
            _mayWrite = false;
            _store.Dispose();
        }

        /// <summary>Copies every field into an existing object, without garbage.</summary>
        /// <param name="from">The source.</param>
        /// <param name="to">The target, with three zone records.</param>
        public static void Copy(ProgressData from, ProgressData to)
        {
            to.level = from.level;
            to.medals = from.medals;
            to.sneakers = from.sneakers;
            to.trails = from.trails;
            to.trailWorn = from.trailWorn;
            to.overdrive = from.overdrive;
            to.runNumber = from.runNumber;
            to.hallVisits = from.hallVisits;
            to.openRunFee = from.openRunFee;
            to.sparks = from.sparks;
            to.openRun = from.openRun;
            to.firstBank = from.firstBank;
            to.firstResult = from.firstResult;
            for (int i = 0; i < to.zones.Length && i < from.zones.Length; i++)
            {
                to.zones[i].cleared = from.zones[i].cleared;
                to.zones[i].bestTime = from.zones[i].bestTime;
                to.zones[i].visits = from.zones[i].visits;
            }

            CopySettings(from, to);
        }

        private static void CopySettings(ProgressData from, ProgressData to)
        {
            to.language = from.language;
            to.crew = from.crew;
            to.nameTags = from.nameTags;
            to.lessMotion = from.lessMotion;
            to.calmCamera = from.calmCamera;
            to.softSnow = from.softSnow;
            to.autoRun = from.autoRun;
            to.sound = from.sound;
            to.music = from.music;
            to.cameraSpeed = from.cameraSpeed;
        }

        // Two copies take turns, so that whoever compares with the copy of the last change still can.
        private void Publish()
        {
            Copy(_own, _spare);
            (_shown, _spare) = (_spare, _shown);
            Changed?.Invoke();
        }

        private void WriteWithin(float seconds)
        {
            if (_mayWrite)
            {
                _due = Mathf.Min(_due, seconds);
            }
        }

        private Task Write()
        {
            _due = float.PositiveInfinity;
            if (!_mayWrite)
            {
                return Task.CompletedTask;
            }

            var snapshot = new ProgressData();
            Copy(_own, snapshot);
            Writes++;
            _write = _store.SaveAsync(Slot, snapshot);
            Watch(_write);
            return _write;
        }

        private async void Watch(Task write)
        {
            try
            {
                await write;
                _failed = false;
            }
            catch (SaveException error)
            {
                // The game goes on and tries again; one line is enough until a write has worked.
                WriteWithin(AutosaveSeconds);
                if (!_failed)
                {
                    Debug.LogWarning("The game could not be saved (" + error.Error + "); it is tried again.");
                }

                _failed = true;
            }
        }
    }
}
