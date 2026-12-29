using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What Klonk does at the end of the road.</summary>
    public enum ChaseStage
    {
        /// <summary>Sits on his portal: Tavi has not left the beacon before the chase yet.</summary>
        Waiting,

        /// <summary>Runs after him.</summary>
        Running,

        /// <summary>Tavi is over the line. Klonk stands where he was then and does nothing any more.</summary>
        Over
    }

    /// <summary>A packed snowball on its way.</summary>
    public struct Snowball
    {
        /// <summary>One is in the air.</summary>
        public bool Flies;

        /// <summary>Share of its way, 0 in his glove to 1 on the road.</summary>
        public float Share;

        /// <summary>World points: where it is, where it left the glove, and the middle of its ring on the road.</summary>
        public V3 At, From, To;
    }

    /// <summary>
    /// Klonk runs after Tavi over the last stretch of the road. LEVEL_DESIGN.md 4.9, GDD.md 7. His place moves up the middle of the road from the
    /// very moment in which Tavi passes the last beacon, as fast for every level; the jump off his portal is only how that looks. Whom he reaches
    /// he has caught. On the way he throws packed snowballs to where Tavi will be: a ball hits everybody in its ring as it lands and leaves nothing.
    /// </summary>
    public sealed class ChaseClock : DangerClock
    {
        // Metres behind and before his place in which he has somebody: more than anybody comes nearer in a step.
        private const float Touch = 1.5f;

        // The hit of him who is caught comes from so far behind him.
        private const float BehindHim = 1f;

        private const double Tolerance = 1e-4;

        private readonly ChaseData _chase;
        private readonly CourseMap _road;
        private readonly AreaId _zone;
        private readonly List<MarkArea> _marks = new List<MarkArea>(MostMarks);
        private double _time;
        private double _flown;
        private Snowball _ball;
        private float _ringM;
        private float _ringU;
        private bool _ballHits;

        /// <summary>Creates the clock.</summary>
        /// <param name="road">Data of a zone with a chase.</param>
        /// <param name="course">The course with that zone on it.</param>
        public ChaseClock(AreaData road, CourseMap course)
            : base(road, course)
        {
            _chase = road.chase != null && road.chase.throws != null ? road.chase : throw new ArgumentException("the zone has no chase", nameof(road));
            _road = course;
            _zone = Road.Zone(Zone);
            Settle(_chase.from, road.length, zone => zone.chase != null && zone.chase.speed > 0f);
            Restart();
        }

        /// <summary>
        /// Gets what the runner was hit by for whom <see cref="Hits"/> was asked last: he was caught, or a ball came down on him. Both have a name
        /// of their own and not that of the boot, because the way out is another one: run faster, or step aside.
        /// </summary>
        public override HitCause Cause => _ballHits ? HitCause.Snowball : HitCause.Caught;

        /// <inheritdoc/>
        public override bool BeginsAnew => true;

        /// <summary>Gets what he does.</summary>
        public ChaseStage Stage { get; private set; }

        /// <summary>Gets the seconds since Tavi passed the beacon in his own time: fewer than Tavi's with calm dangers.</summary>
        public double Time => _time;

        /// <summary>Gets the m of his place. It is the place that counts, also while he still jumps.</summary>
        public float BodyM => _chase.from - _chase.behind + (float)(_time * _chase.speed);

        /// <summary>Gets the world point of his place, on the middle of the road.</summary>
        public V3 Body => Course.ToWorld(_zone, BodyM, _road.CentreU(_zone, BodyM));

        /// <summary>Gets the number of his steps since the start.</summary>
        public int Steps { get; private set; }

        /// <summary>Gets whether a foot of his comes down in this very step: sound and touch start here. Like the next two it stays while the clock is not ticked.</summary>
        public bool SteppedNow { get; private set; }

        /// <summary>Gets whether a ball left his glove in this very step, and whether one landed.</summary>
        public bool ThrewNow { get; private set; }

        /// <summary>Gets whether a ball landed in this very step: powder, sound and a wave of keys start here.</summary>
        public bool LandedNow { get; private set; }

        /// <summary>Gets the number of balls that he has thrown since the start.</summary>
        public int Thrown { get; private set; }

        /// <summary>Gets the ball in the air. After it has landed the points stay those of the last one.</summary>
        public Snowball Ball => _ball;

        /// <summary>Tells how far behind Tavi he is, for the marker.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="metres">Metres along the road from Tavi back to him; 0 when he has him.</param>
        /// <returns>True as long as he runs.</returns>
        public bool TryBehind(in RunnerState tavi, out float metres)
        {
            bool runs = Stage == ChaseStage.Running && tavi.Area == _zone;
            metres = runs ? Math.Max(0f, tavi.M - BodyM) : 0f;
            return runs;
        }

        /// <summary>Tells when the next ball leaves his glove, so that his arm can begin before it.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="seconds">Seconds of the game from now, if Tavi keeps his speed.</param>
        /// <returns>False when he has none left, or while one flies, or when Tavi does not run on.</returns>
        public bool TryNextThrow(in RunnerState tavi, out float seconds)
        {
            bool comes = Stage == ChaseStage.Running && !_ball.Flies && Thrown < _chase.throws.Length && tavi.Area == _zone && tavi.Velocity.Z > 0f;
            seconds = comes ? Math.Max(0f, _chase.throws[Thrown] - tavi.M) / tavi.Velocity.Z : 0f;
            return comes;
        }

        /// <summary>True behind the last beacon, from the step on in which he passes it.</summary>
        /// <inheritdoc/>
        public override bool ComesBehind(in RunnerState tavi)
        {
            return tavi.Area == _zone && tavi.M >= StartsAt;
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            Stage = ChaseStage.Waiting;
            _time = 0.0;
            _flown = 0.0;
            _ball = default;
            Steps = 0;
            Thrown = 0;
            SteppedNow = false;
            ThrewNow = false;
            LandedNow = false;
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            SteppedNow = false;
            ThrewNow = false;
            LandedNow = false;
            if (Stage == ChaseStage.Waiting)
            {
                if (Starts(tavi))
                {
                    // To the very moment: a level more or less decides by less than a tenth of a second.
                    Stage = ChaseStage.Running;
                    float since = tavi.Velocity.Z > 0f ? (tavi.M - StartsAt) / tavi.Velocity.Z : 0f;
                    _time = Math.Max(0f, Math.Min(dt, since)) * (double)Pace;
                    Run(dt);
                }

                return;
            }

            if (Stage == ChaseStage.Running && tavi.Area > _zone)
            {
                Stage = ChaseStage.Over;
                _ball.Flies = false;
            }

            if (_ball.Flies)
            {
                Fly(dt);
            }

            // He stands beside a Tavi who lies there, as he does under the panel. A ball that is in the air comes down.
            if (Stage == ChaseStage.Running && tavi.Mode != RunnerMode.KnockedOut && tavi.Mode != RunnerMode.Scripted)
            {
                Run(dt);
                if (!_ball.Flies && Thrown < _chase.throws.Length && tavi.Area == _zone && tavi.M >= _chase.throws[Thrown])
                {
                    Throw(tavi, (_chase.flight / Pace) + dt);
                }
            }
        }

        /// <summary>Whomever he has reached, on whichever side of the road; and in the step in which a ball lands everybody in its ring, at any height.</summary>
        /// <param name="runner">Tavi or a co-player, after this step's move.</param>
        /// <returns>True when he is hit.</returns>
        public override bool Hits(in RunnerState runner)
        {
            _ballHits = false;
            if (Stage != ChaseStage.Running || runner.Area != _zone || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted)
            {
                return false;
            }

            float ahead = runner.M - BodyM;
            if (ahead <= 0f && ahead > -Touch)
            {
                return true;
            }

            float dm = runner.M - _ringM;
            float du = runner.U - _ringU;
            _ballHits = LandedNow && (dm * dm) + (du * du) <= _chase.ring * _chase.ring;
            return _ballHits;
        }

        /// <summary>He throws him on along the road; a ball throws him out of its ring.</summary>
        /// <param name="runner">A runner that is hit in this step.</param>
        /// <returns>World point.</returns>
        public override V3 CauseOf(in RunnerState runner)
        {
            return _ballHits ? Course.ToWorld(_zone, _ringM, _ringU) : Course.ToWorld(_zone, runner.M - BehindHim, runner.U);
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            TakeMarks(ref view, _marks);
            if (_ball.Flies)
            {
                _marks.Add(new MarkArea { Area = _zone, M = _ringM, U = _ringU, Radius = _chase.ring, TimeLeft = (float)Math.Max(0.0, _chase.flight - _flown) });
            }

            view.Pace = Pace;
        }

        private void Run(float dt)
        {
            _time += (double)dt * Pace;
            int steps = (int)(_time * _chase.speed / _chase.stride);
            SteppedNow = steps > Steps;
            Steps = steps;
        }

        private void Fly(float dt)
        {
            _flown += (double)dt * Pace;
            LandedNow = _flown + Tolerance >= _chase.flight;
            _ball.Flies = !LandedNow;
            _ball.Share = LandedNow ? 1f : (float)(_flown / _chase.flight);
            float t = _ball.Share;
            _ball.At = new V3(
                _ball.From.X + ((_ball.To.X - _ball.From.X) * t),
                _ball.From.Y + ((_ball.To.Y - _ball.From.Y) * t) + (4f * _chase.arc * t * (1f - t)),
                _ball.From.Z + ((_ball.To.Z - _ball.From.Z) * t));
        }

        // The ring lies where Tavi will be on his way: so far on as his speed carries him, and as far beside the middle of the road as he is now.
        // It never reaches over the edge: whoever hugs one wall has room at the other.
        private void Throw(in RunnerState tavi, float ahead)
        {
            _road.TryWidth(_zone, tavi.M, out _, out float half);
            float beside = tavi.U - _road.CentreU(_zone, tavi.M);
            float most = Math.Max(0f, half - _chase.ring);
            _ringM = Math.Min(Area.length - _chase.ring, tavi.M + (Math.Max(0f, tavi.Velocity.Z) * ahead));
            _ringU = _road.CentreU(_zone, _ringM) + Math.Max(-most, Math.Min(most, beside));
            V3 feet = Body;
            _ball.Flies = true;
            _ball.Share = 0f;
            _ball.From = new V3(feet.X, feet.Y + _chase.glove, feet.Z);
            _ball.At = _ball.From;
            _ball.To = Course.ToWorld(_zone, _ringM, _ringU);
            _flown = 0.0;
            Thrown++;
            ThrewNow = true;
        }
    }
}
