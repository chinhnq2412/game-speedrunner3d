using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>The next useful thing for Tavi, to which the typed path on the floor leads.</summary>
    public enum GuideTarget
    {
        /// <summary>Nothing: no path.</summary>
        None,

        /// <summary>His training bay in the hall.</summary>
        SpinBay,

        /// <summary>Gate 1.</summary>
        StartGate,

        /// <summary>The Bank pad of the plaza he is on.</summary>
        BankPad
    }

    /// <summary>What the rule of the typed path needs to know in a picture.</summary>
    public struct GuideInput
    {
        /// <summary>Part of the game; Paused while a panel or a menu is open.</summary>
        public RunPhase Phase;

        /// <summary>Tavi is on a plaza, before its Go gate.</summary>
        public bool OnPlaza;

        /// <summary>Hall visits of the saved game, this one included; 1 for the first.</summary>
        public int Visits;

        /// <summary>Hint of the next zone: 0 ready.</summary>
        public int Hint;

        /// <summary>Tavi has banked once in this saved game.</summary>
        public bool Banked;

        /// <summary>The Spin Ring is open.</summary>
        public bool RingOn;

        /// <summary>Tavi is at the target.</summary>
        public bool Arrived;

        /// <summary>The player steers, jumps or turns the view, or Tavi still moves.</summary>
        public bool Active;

        /// <summary>Tavi moves.</summary>
        public bool Moves;
    }

    /// <summary>
    /// When the typed path shows and where it leads (LEVEL_DESIGN.md section 6). In the hall: on the first two visits of a saved game, later
    /// after 6 s without input; it ends at the target, with the Spin Ring or a panel, or when Tavi has moved for 8 s. On a plaza: to the Bank
    /// pad until the first bank of the saved game. Never in a zone. It knows nothing of the co-players.
    /// </summary>
    public sealed class GuideRule
    {
        /// <summary>Hall visits on which the path shows at once.</summary>
        public const int FirstVisits = 2;

        /// <summary>Seconds without input before the path shows again, and seconds on the move after which it is not needed any more.</summary>
        public const float IdleSeconds = 6f, MovingSeconds = 8f;

        private int _visit;
        private bool _shows;
        private float _idle;
        private float _moved;

        /// <summary>Gives the target of a moment, whether or not the path shows.</summary>
        /// <param name="now">The moment.</param>
        /// <returns>The target, None in a zone.</returns>
        public static GuideTarget TargetOf(in GuideInput now)
        {
            if (now.Phase == RunPhase.Hall)
            {
                return now.Hint == 0 ? GuideTarget.StartGate : GuideTarget.SpinBay;
            }

            return now.Phase == RunPhase.Plaza && now.OnPlaza && !now.Banked ? GuideTarget.BankPad : GuideTarget.None;
        }

        /// <summary>Decides for the next picture.</summary>
        /// <param name="now">The moment.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        /// <returns>True when the path shows.</returns>
        public bool Tick(in GuideInput now, float dt)
        {
            if (now.Phase == RunPhase.Plaza)
            {
                return TargetOf(now) == GuideTarget.BankPad && !now.RingOn && !now.Arrived;
            }

            if (now.Phase != RunPhase.Hall)
            {
                // A panel ends the path of this visit; the next visit begins with its number. From the title screen the visits of a new saved
                // game may begin at the same number again.
                Rest();
                _visit = now.Phase == RunPhase.Home ? 0 : _visit;
                return false;
            }

            if (now.Visits != _visit)
            {
                _visit = now.Visits;
                Rest();
                _shows = _visit <= FirstVisits;
            }

            if (now.RingOn || now.Arrived)
            {
                Rest();
                return false;
            }

            _idle = now.Active ? 0f : _idle + dt;
            _moved += now.Moves ? dt : 0f;
            if (_shows && _moved >= MovingSeconds)
            {
                Rest();
            }
            else if (!_shows && _idle >= IdleSeconds)
            {
                _shows = true;
                _moved = 0f;
            }

            return _shows;
        }

        private void Rest()
        {
            _shows = false;
            _idle = 0f;
            _moved = 0f;
        }
    }
}
