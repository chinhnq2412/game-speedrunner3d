using System;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Keeps the picture even on a phone that is too slow for it, and lets a fast one use its screen. It watches how long the pictures take
    /// and decides two things: how finely the world is drawn, and how many pictures a second the game asks for. The rules of the game
    /// run in fixed steps and never notice either.
    /// </summary>
    /// <remarks>
    /// A phone can only show a whole part of the rate of its screen: who asks for 60 on a screen with 90 gets 45. A slow phone is best off with
    /// these even 45. A fast one is asked for all 90, but only after its graphics chip has shown for some seconds that it has the time.
    /// </remarks>
    public sealed class PictureRules
    {
        /// <summary>Pictures a second that the game asks for (GDD.md, "60 fps").</summary>
        public const int UsualRate = 60;

        /// <summary>Steps of the fineness; 0 is the finest.</summary>
        public const int Steps = 4;

        // A part counts as even from here on: a screen with 60, 120 or 240 needs nothing else.
        private const double LeastUsual = 57.0;
        private const double UnknownScreen = 60.0;

        // Seconds that are judged together, and those after a change or a hidden world that are not judged at all.
        private const float Window = 1f, Settling = 0.5f;

        // A picture this long is loading or a question of the phone, not a slow picture.
        private const float Hitch = 0.25f;

        // A picture is late when it takes so many intervals; the next possible length is 1.5 or 2 of them. A second with the first share of late
        // ones counts when another one follows, a second with the other share at once.
        private const double LateFrom = 1.35, SomeLate = 0.10, ManyLate = 0.25;

        // Shares of an interval: the graphics chip is what holds the picture up; it needs two steps at once; it has room for a finer picture.
        private const double ChipBusy = 0.8, ChipOver = 1.1, ChipFree = 0.85;

        // With so many late ones and a chip that would be in time, the phone itself holds the rate down, for example to save its battery.
        private const double AllLate = 0.9;

        // Seconds without a slow one before a finer picture is tried, and the most after tries that failed within the third number.
        private const float Patience = 45f, MostPatience = 600f, TooSoon = 45f;

        // The fast rate: share of its interval that chip and processor may need, seconds in which that holds, and how often it may fail.
        private const double Easy = 0.7;
        private const float EasyFor = 4f, EasyAgain = 30f;
        private const int MostFalls = 2;

        // Of the width and the height that the project has chosen: 0.8 of the screen becomes 0.72, 0.65 and 0.58.
        private static readonly float[] Shares = { 1f, 0.9f, 0.81f, 0.73f };

        private double _hertz = UnknownScreen;
        private float _settles = Settling;
        private float _seconds;
        private int _pictures;
        private int _late;
        private double _chip;
        private int _chipSeen;
        private double _processor;
        private bool _slowBefore;
        private float _calm;
        private float _patience = Patience;
        private float _sinceFiner = float.PositiveInfinity;
        private float _easy;
        private int _falls;

        /// <summary>Gets the step of the fineness, 0 for the finest.</summary>
        public int Step { get; private set; }

        /// <summary>Gets the share of the usual width and height in which the world is drawn.</summary>
        public float Fineness => Shares[Step];

        /// <summary>Gets whether the fast rate is asked for.</summary>
        public bool IsFast { get; private set; }

        /// <summary>Gets the pictures a second to ask for.</summary>
        public int Rate => IsFast ? FastRate(_hertz) : UsualRate;

        /// <summary>Gets the seconds between two pictures that the screen makes of <see cref="Rate"/>.</summary>
        public double Interval => Parts(_hertz, Rate) / _hertz;

        /// <summary>Gives the rate that a fast phone may use where the usual one is cut down by its screen.</summary>
        /// <param name="hertz">Rate of the screen.</param>
        /// <returns>The rate, or <see cref="UsualRate"/> on a screen that shows that one as it is.</returns>
        public static int FastRate(double hertz)
        {
            int parts = Parts(hertz, UsualRate);
            return parts > 1 && hertz / parts < LeastUsual ? (int)Math.Ceiling(hertz / (parts - 1) - 0.05) : UsualRate;
        }

        /// <summary>Takes the rate of the screen. A phone changes it by itself, for example to save power.</summary>
        /// <param name="hertz">Pictures a second; 0 when nobody knows.</param>
        public void SetScreen(double hertz)
        {
            hertz = hertz > 1.0 ? hertz : UnknownScreen;
            if (Math.Abs(hertz - _hertz) < 0.5)
            {
                return;
            }

            _hertz = hertz;
            IsFast = false;
            Settle();
        }

        /// <summary>Takes one picture.</summary>
        /// <param name="seconds">Time since the picture before it.</param>
        /// <param name="chipMs">Milliseconds of the graphics chip; 0 when the phone does not tell.</param>
        /// <param name="processorMs">Milliseconds of the busier of the two threads that make the picture.</param>
        /// <param name="shown">The world is in the picture. Behind the title and the map there is nothing to judge.</param>
        /// <param name="quiet">Nothing rushes by, in the hall and on a plaza: the place to try a finer picture.</param>
        /// <returns>True when <see cref="Fineness"/> or <see cref="Rate"/> has changed.</returns>
        public bool Look(float seconds, float chipMs, float processorMs, bool shown, bool quiet)
        {
            if (!shown)
            {
                Settle();
                return false;
            }

            if (seconds > Hitch)
            {
                // The pictures right behind it are late as well.
                Settle();
                return false;
            }

            if (_settles > 0f)
            {
                _settles -= seconds;
                return false;
            }

            _seconds += seconds;
            _pictures++;
            _late += seconds > LateFrom * Interval ? 1 : 0;
            _processor += processorMs;
            if (chipMs > 0f)
            {
                _chip += chipMs;
                _chipSeen++;
            }

            return _seconds >= Window && Judge(quiet);
        }

        private static int Parts(double hertz, int rate)
        {
            // A hundredth less: a screen with 60.002 shows 60.
            return Math.Max(1, (int)Math.Ceiling(hertz / rate - 0.01));
        }

        private bool Judge(bool quiet)
        {
            double late = (double)_late / _pictures;
            double chip = _chipSeen > 0 ? _chip / _chipSeen : 0.0;
            double processor = _processor / _pictures;
            float seconds = _seconds;
            Clear();

            // Seconds in the hall prove nothing about a picture that is too fine for the road.
            _sinceFiner += quiet ? 0f : seconds;
            if (late >= SomeLate)
            {
                _easy = 0f;
                bool chipHolds = ChipHolds(late, chip, processor);
                if (!chipHolds && !IsFast)
                {
                    _slowBefore = false;
                    return false;
                }

                bool slow = _slowBefore || late >= ManyLate;
                _slowBefore = !slow;
                _calm = 0f;
                return slow && GiveWay(chip);
            }

            _slowBefore = false;
            _calm += seconds;
            return TryFast(chip, processor, seconds) || (quiet && TryFiner(chip));
        }

        // Fewer pixels help only when the chip is what holds the picture up. For anything else they would only blur it.
        private bool ChipHolds(double late, double chip, double processor)
        {
            double interval = 1000.0 * Interval;
            if (processor > interval && processor > chip)
            {
                return false;
            }

            return chip <= 0.0 || (chip >= ChipBusy * interval && (late < AllLate || chip >= interval));
        }

        private bool GiveWay(double chip)
        {
            if (IsFast)
            {
                IsFast = false;
                _falls++;
                Settle();
                return true;
            }

            if (Step == Steps - 1)
            {
                return false;
            }

            _patience = _sinceFiner < TooSoon ? Math.Min(2f * _patience, MostPatience) : _patience;
            Step = Math.Min(Steps - 1, Step + (chip > ChipOver * 1000.0 * Interval ? 2 : 1));
            Settle();
            return true;
        }

        private bool TryFiner(double chip)
        {
            if (Step == 0 || _calm < _patience || chip > ChipFree * 1000.0 * Interval)
            {
                return false;
            }

            Step--;
            _calm = 0f;
            _sinceFiner = 0f;
            Settle();
            return true;
        }

        private bool TryFast(double chip, double processor, float seconds)
        {
            int rate = FastRate(_hertz);
            double most = Easy * 1000.0 * Parts(_hertz, rate) / _hertz;
            bool easy = !IsFast && rate != UsualRate && Step == 0 && _falls < MostFalls && chip > 0.0 && chip < most && processor < most;
            _easy = easy ? _easy + seconds : 0f;
            if (_easy < (_falls > 0 ? EasyAgain : EasyFor))
            {
                return false;
            }

            _easy = 0f;
            IsFast = true;
            Settle();
            return true;
        }

        private void Settle()
        {
            _settles = Settling;
            _slowBefore = false;
            Clear();
        }

        private void Clear()
        {
            _seconds = 0f;
            _pictures = 0;
            _late = 0;
            _chip = 0.0;
            _chipSeen = 0;
            _processor = 0.0;
        }
    }
}
