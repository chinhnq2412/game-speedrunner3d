namespace SpeedRunner.UI
{
    /// <summary>
    /// What the rim of the Speedo shows (UI_DESIGN.md section 7). A spark needs time to fly to the rim, so the rim follows the
    /// saved sparks a little later; a new level shows at once: the rim is full and white, the number pops, the km/h count up.
    /// </summary>
    public sealed class SparkMeter
    {
        /// <summary>Seconds from the step to the moment its spark reaches the rim.</summary>
        public const float Flight = 0.49f;

        /// <summary>Seconds the rim needs to move on.</summary>
        public const float Advance = 0.12f;

        /// <summary>Seconds the full rim stays white after a new level.</summary>
        public const float Flash = 0.12f;

        /// <summary>Seconds the km/h count up.</summary>
        public const float SpeedCount = 0.3f;

        private const int MaxPending = 8;

        private readonly float[] _pendingAt = new float[MaxPending];
        private readonly float[] _pendingFraction = new float[MaxPending];
        private int _pendingCount;
        private float _time;
        private float _from;
        private float _target;
        private float _advanced = Advance;
        private float _flash;
        private float _count = SpeedCount;
        private int _speedFrom;
        private bool _started;

        /// <summary>Filled part of the rim, 0 to 1.</summary>
        public float Fraction { get; private set; }

        /// <summary>True while the full rim is white.</summary>
        public bool White => _flash > 0f;

        /// <summary>Level that the number shows.</summary>
        public int Level { get; private set; }

        /// <summary>Speed that the plate shows.</summary>
        public int KmH { get; private set; }

        /// <summary>Speed the plate counts to.</summary>
        public int TargetKmH { get; private set; }

        /// <summary>Raises by one when a new level shows; the number pops then.</summary>
        public int Pops { get; private set; }

        /// <summary>Takes the values of a frame.</summary>
        /// <param name="level">Speed level.</param>
        /// <param name="kmH">Top speed of the level.</param>
        /// <param name="fraction">Sparks of the level divided by what it needs.</param>
        /// <param name="calm">Less motion: no flight, the rim moves at once.</param>
        public void Set(int level, int kmH, float fraction, bool calm)
        {
            fraction = fraction < 0f ? 0f : fraction > 1f ? 1f : fraction;
            if (!_started || level < Level)
            {
                Snap(level, kmH, fraction);
                return;
            }

            if (level > Level)
            {
                Level = level;
                Pops++;
                _speedFrom = KmH;
                _count = 0f;
                _flash = Flash;
                _pendingCount = 0;
                Fraction = 1f;
                _from = 0f;
                _target = fraction;
                _advanced = 0f;
            }
            else
            {
                float last = _pendingCount > 0 ? _pendingFraction[_pendingCount - 1] : _target;
                if (fraction != last)
                {
                    if (calm)
                    {
                        _pendingCount = 0;
                        MoveTo(fraction);
                    }
                    else
                    {
                        Queue(fraction);
                    }
                }
            }

            if (kmH != TargetKmH)
            {
                TargetKmH = kmH;
                if (_count >= SpeedCount)
                {
                    _speedFrom = KmH;
                    _count = 0f;
                }
            }
        }

        /// <summary>Lets time pass.</summary>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(float dt)
        {
            _time += dt;
            while (_pendingCount > 0 && _pendingAt[0] <= _time)
            {
                MoveTo(_pendingFraction[0]);
                _pendingCount--;
                for (int i = 0; i < _pendingCount; i++)
                {
                    _pendingAt[i] = _pendingAt[i + 1];
                    _pendingFraction[i] = _pendingFraction[i + 1];
                }
            }

            if (_flash > 0f)
            {
                _flash -= dt;
            }
            else if (_advanced < Advance)
            {
                _advanced += dt;
                float t = _advanced >= Advance ? 1f : _advanced / Advance;
                Fraction = _from + (_target - _from) * t;
            }

            if (_count < SpeedCount)
            {
                _count += dt;
                float t = _count >= SpeedCount ? 1f : _count / SpeedCount;
                KmH = _speedFrom + (int)System.Math.Round((TargetKmH - _speedFrom) * t);
            }
        }

        private void Snap(int level, int kmH, float fraction)
        {
            _started = true;
            _pendingCount = 0;
            _flash = 0f;
            _advanced = Advance;
            _count = SpeedCount;
            _target = fraction;
            Fraction = fraction;
            Level = level;
            KmH = kmH;
            TargetKmH = kmH;
        }

        private void Queue(float fraction)
        {
            if (_pendingCount == MaxPending)
            {
                _pendingFraction[MaxPending - 1] = fraction;
                return;
            }

            _pendingAt[_pendingCount] = _time + Flight;
            _pendingFraction[_pendingCount] = fraction;
            _pendingCount++;
        }

        private void MoveTo(float fraction)
        {
            _from = Fraction;
            _target = fraction;
            _advanced = 0f;
        }
    }
}
