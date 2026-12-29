using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// What the player has done since the start of the app, as far as the coach marks ask for it: UI_DESIGN.md 6.11. It only counts, and
    /// a new game does not set it back; the interface compares with what it saw before.
    /// </summary>
    public sealed class Deeds
    {
        /// <summary>
        /// Metres before the edge of an island from which on the gap is near: 3 s at the lowest speed, time enough to read a line and to find
        /// the button. The value of the browser prototype.
        /// </summary>
        public const float GapFrom = 18f;

        private const int Nowhere = -1;

        private readonly IslandData[] _islands;
        private int _from = Nowhere;
        private bool _flew;

        /// <summary>Creates the count.</summary>
        /// <param name="islands">Data of zone 1.</param>
        public Deeds(AreaData islands)
        {
            _islands = islands?.islands ?? throw new ArgumentNullException(nameof(islands));
        }

        /// <summary>Gets Tavi's steps on keys. The steps in a Spin Ring are none: nobody has learned there to run.</summary>
        public int StepsTaken { get; private set; }

        /// <summary>Gets the gaps of zone 1 that he crossed in the air. A fall counts for nothing.</summary>
        public int GapsCleared { get; private set; }

        /// <summary>Gets whether he runs up to a gap that is near, or is in the air over it.</summary>
        public bool GapAhead { get; private set; }

        /// <summary>Gets whether the player turns the camera in this step.</summary>
        public bool ViewTurns { get; private set; }

        /// <summary>Counts a step of Tavi.</summary>
        /// <param name="tavi">Tavi at that step.</param>
        public void NoteStep(in RunnerState tavi)
        {
            StepsTaken += tavi.Mode == RunnerMode.Ring ? 0 : 1;
        }

        /// <summary>Follows Tavi. Call it once in every fixed step, after he has moved.</summary>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="viewTurns">The player turned the camera in this step.</param>
        public void Follow(in RunnerState tavi, bool viewTurns)
        {
            ViewTurns = viewTurns;
            bool there = tavi.Area == AreaId.Zone1;
            if (there && tavi.Mode == RunnerMode.Air)
            {
                _flew = true;
                return;
            }

            if (!there || tavi.Mode != RunnerMode.Run || !tavi.Grounded)
            {
                // Away, or in the powder and on the way back out of it: the next island he stands on is one he was put on.
                _from = Nowhere;
                _flew = false;
                GapAhead = false;
                return;
            }

            GapsCleared += _flew && _from != Nowhere && tavi.Deck > _from ? 1 : 0;
            _from = tavi.Deck;
            _flew = false;
            GapAhead = tavi.Deck >= 0 && tavi.Deck < _islands.Length - 1 && _islands[tavi.Deck].m[1] - tavi.M <= GapFrom;
        }
    }
}
