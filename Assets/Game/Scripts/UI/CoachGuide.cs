using SpeedRunner.Contracts;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Decides which coach mark shows and when it is over (UI_DESIGN.md section 6.11). There is one at a time, and a mark that is over
    /// comes back only after "Show tips again". What a mark teaches can also be done before it was seen: then it never shows. The numbers
    /// are those of the design; there is no mark 6.
    /// </summary>
    public sealed class CoachGuide
    {
        /// <summary>The marks: run, what steps do, train in the Spin Ring, jump, bank or go on, look around.</summary>
        public const int None = 0, Run = 1, Steps = 2, Spin = 3, Jump = 4, Bank = 5, Look = 7;

        /// <summary>Highest number of a mark.</summary>
        public const int Last = Look;

        /// <summary>Seconds a mark shows its tick after the player has done what it says.</summary>
        public const float DoneSeconds = 0.9f;

        /// <summary>Seconds after which a mark goes without having been followed. Mark 2 waits for the first level of a new game as long as it takes.</summary>
        public const float SpinSeconds = 10f, LookSeconds = 8f, StepsAgainSeconds = 10f;

        private const int StepsToRun = 3;
        private const int SecondVisit = 2;

        // Marks that were ended here: the saved game may hear of them a little later, or not at all.
        private int _told;
        private bool _started;
        private bool _ringWas;
        private bool _gapNear;
        private int _stepsFrom;
        private int _gapsFrom;
        private int _levelFrom;
        private bool _bankKnown;
        private AreaId _bankArea;
        private int _last;
        private float _seen;
        private float _done;

        /// <summary>The mark that shows, or None.</summary>
        public int Mark { get; private set; }

        /// <summary>The player has just done what the mark says: it shows a tick.</summary>
        public bool Done => _done > 0f;

        /// <summary>Marks that ended in the last tick, bit 0 for mark 1.</summary>
        public int Ended { get; private set; }

        /// <summary>Forgets everything: after "Show tips again" and after a reset of the progress all marks begin anew.</summary>
        public void Restart()
        {
            _told = 0;
            _started = false;
            _last = None;
            _seen = 0f;
            _done = 0f;
            Mark = None;
            Ended = 0;
        }

        /// <summary>Follows the game for one picture.</summary>
        /// <param name="model">State of the game.</param>
        /// <param name="save">The saved game; without it there are no marks.</param>
        /// <param name="free">The game is played and no panel lies over it. Else no mark shows, and its time stands still.</param>
        /// <param name="covered">Something else has the place of the mark, so nobody can read it: its time stands still.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Tick(in HudModel model, ProgressData save, bool free, bool covered, float dt)
        {
            Ended = 0;
            if (save == null)
            {
                Mark = None;
                return;
            }

            if (!_started)
            {
                Start(model);
            }

            _done -= _done > 0f ? dt : 0f;
            bool seen = free && !covered && Mark != None && !Done;
            _seen += seen ? dt : 0f;
            FollowDeeds(model, save, seen);
            FollowTime(save);
            Choose(model, save, free);
        }

        private static bool IsOpen(int over, int mark)
        {
            return (over & (1 << (mark - 1))) == 0;
        }

        private void Start(in HudModel model)
        {
            _started = true;
            _stepsFrom = model.StepsTaken;
            _gapsFrom = model.GapsCleared;
            _ringWas = model.RingOn;
            _levelFrom = -1;
            _gapNear = false;
            _bankKnown = false;
        }

        // What the player does counts at any time, also before the mark was seen.
        private void FollowDeeds(in HudModel model, ProgressData save, bool seen)
        {
            int over = save.tips | _told;
            EndWhen(over, Run, model.StepsTaken - _stepsFrom >= StepsToRun, seen);

            // The level counts from the moment the mark shows: a new game gains its first level a step or two after the third step, and the
            // line about sparks would never be read. After an Overdrive the level begins at 0 again.
            if (_levelFrom >= 0)
            {
                EndWhen(over, Steps, model.Level > _levelFrom, seen);
                _levelFrom = model.Level < _levelFrom ? model.Level : _levelFrom;
            }

            EndWhen(over, Spin, model.RingOn && !_ringWas, seen);
            _ringWas = model.RingOn;
            EndWhen(over, Jump, model.GapsCleared > _gapsFrom, seen);
            _gapsFrom = model.GapsCleared;
            EndWhen(over, Bank, AnsweredAtTheBank(model), seen);
            EndWhen(over, Look, Mark == Look && (model.ViewTurns || save.dragged), seen);
        }

        private void EndWhen(int over, int mark, bool deed, bool seen)
        {
            if (deed && IsOpen(over, mark))
            {
                End(mark);
                if (mark == Mark)
                {
                    _done = seen ? DoneSeconds : 0f;
                }
            }
        }

        // Nobody has to follow a mark. It goes by itself, without a tick, for nothing was done.
        private void FollowTime(ProgressData save)
        {
            float longest = Mark == Spin ? SpinSeconds : Mark == Look ? LookSeconds : Mark == Steps && _levelFrom > 0 ? StepsAgainSeconds : 0f;
            if (longest > 0f && !Done && _seen >= longest && IsOpen(save.tips | _told, Mark))
            {
                End(Mark);
            }
        }

        // The Bank key ends the run on the plaza; behind the line of the gate the way goes on. Whoever steps back into the zone he came
        // from has done neither.
        private bool AnsweredAtTheBank(in HudModel model)
        {
            if (model.Area == AreaId.Hall)
            {
                _bankKnown = false;
            }

            if (!_bankKnown)
            {
                _bankKnown = model.OnPlatform;
                _bankArea = model.Area;
                return false;
            }

            return model.Area > _bankArea || (model.Area == _bankArea && (model.Phase == RunPhase.Result || !model.OnPlatform));
        }

        private void End(int mark)
        {
            int bit = 1 << (mark - 1);
            _told |= bit;
            Ended |= bit;
        }

        private void Choose(in HudModel model, ProgressData save, bool free)
        {
            // While a panel lies over the game no tick is seen, and it does not wait for the panel to go.
            if (!free)
            {
                _done = 0f;
            }

            if (Done)
            {
                return;
            }

            // The runner is in the air over the gap for a moment: the mark stays until he has landed or fallen.
            _gapNear = model.Phase == RunPhase.Zone && Road.IsZone(model.Area) && (_gapNear || model.GapAhead);
            int next = free ? Wanted(model, save) : None;
            if (next == Mark)
            {
                return;
            }

            // A mark that went under a panel has been read for some time already; another one begins anew.
            if (next != None && next != _last)
            {
                _seen = 0f;
                _last = next;
            }

            if (next == Steps && _levelFrom < 0)
            {
                _levelFrom = model.Level;
            }

            Mark = next;
        }

        private int Wanted(in HudModel model, ProgressData save)
        {
            int over = save.tips | _told;
            if (model.Phase == RunPhase.Hall && model.Area == AreaId.Hall)
            {
                for (int mark = Run; mark <= Spin; mark++)
                {
                    if (IsOpen(over, mark))
                    {
                        return mark;
                    }
                }

                return IsOpen(over, Look) && save.hallVisits >= SecondVisit && !save.dragged ? Look : None;
            }

            if (_gapNear && IsOpen(over, Jump))
            {
                return Jump;
            }

            return model.Phase == RunPhase.Plaza && model.OnPlatform && IsOpen(over, Bank) ? Bank : None;
        }
    }
}
