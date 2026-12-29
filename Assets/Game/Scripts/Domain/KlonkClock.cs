using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What Klonk does.</summary>
    public enum KlonkStage
    {
        /// <summary>Stands on his keeper spot with his back turned; nobody is in the yard yet.</summary>
        Waiting,

        /// <summary>Hops to the practice mark.</summary>
        Demo,

        /// <summary>Walks at Tavi, or stands and looks while Tavi is outside his box.</summary>
        Walking,

        /// <summary>The ring is locked and the boot is on its way.</summary>
        Stomping,

        /// <summary>The boot is on the ground and stuck.</summary>
        Stuck,

        /// <summary>Flies to the keeper spot of the next box.</summary>
        SpringBack
    }

    /// <summary>
    /// Klonk in his yard. LEVEL_DESIGN.md 4.2, GDD.md 7. The landing hits everybody within the ring in that one step, at any height;
    /// while the boot is stuck only the boot hits. Before the landing nothing does. A locked ring always lands.
    /// </summary>
    public sealed class KlonkClock : DangerClock
    {
        /// <summary>Metres Klonk keeps from Tavi while he walks (value of the browser prototype).</summary>
        public const float WalkDistance = 7f;

        /// <summary>
        /// Metres his boots are up in the middle of a stomp: just over the heads of the runners. His face, 5.4 m above them, is as low as that
        /// allows, because the picture ends a little above it. At the beginning and at the end of a hop the boots are lower than a head.
        /// </summary>
        public const float StompHeight = 1.9f;

        private const double Tolerance = 1e-4;
        private const float BodyInset = 1.5f;

        // A hop over a fence of 2.6 m.
        private const float FenceHeight = 3.2f;

        // Radius of his two legs on the map, and the share of a hop from which on nobody runs into them any more.
        private const float BodyRadius = 1.2f;
        private const float LegsUp = 0.3125f;

        // Metres of road around Tavi in which a hop takes his head out of a near picture, and how long that lasts after the landing.
        private const float OverheadBehind = 2f, OverheadAhead = 24f, LandedFor = 0.5f;

        private readonly KlonkData _klonk;
        private readonly BoxData[] _boxes;
        private readonly MarkArea[] _marks = new MarkArea[1];
        private readonly List<MarkArea> _shown = new List<MarkArea>(1);
        private double _time;
        private int _box;
        private int _nextBox;
        private bool _demo;
        private bool _landed;
        private bool _follows;
        private bool _ringLocked;
        private bool _ringShown;
        private float _ringM;
        private float _ringU;
        private float _left;
        private float _walk;
        private float _bodyM;
        private float _bodyU;
        private float _fromM;
        private float _fromU;
        private float _height;

        /// <summary>Creates the clock for the boxes that this build opens.</summary>
        /// <param name="yard">Data of zone 2.</param>
        /// <param name="course">The course.</param>
        public KlonkClock(AreaData yard, ICourse course)
            : base(yard, course)
        {
            _klonk = yard.klonk;
            _boxes = yard.closedAt > 0f ? Array.FindAll(yard.boxes, box => box.fence < yard.closedAt) : yard.boxes;
            Restart();
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.Boot;

        /// <summary>Gets what Klonk does now.</summary>
        public KlonkStage Stage { get; private set; }

        /// <summary>Gets the seconds since the stage began.</summary>
        public float StageTime => (float)_time;

        /// <summary>Gets the index of the box he guards, 0 for box A.</summary>
        public int Box => _box;

        /// <summary>Gets how high he is above the ground.</summary>
        public float Lift { get; private set; }

        /// <summary>Gets the m of his body.</summary>
        public float BodyM => _bodyM;

        /// <summary>Gets the u of his body.</summary>
        public float BodyU => _bodyU;

        /// <summary>Gets the world point under his body.</summary>
        public V3 Body => Course.ToWorld(AreaId.Zone2, _bodyM, _bodyU);

        /// <summary>Gets whether a boot landed in this very step: snow, sound and a wave of keys start here.</summary>
        public bool LandedNow => _landed;

        /// <summary>Gives how strongly Klonk is drawn once Tavi has passed him: full at 1.5 m behind Tavi, 30% from 3 m.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <returns>0.3 to 1. The ring and its warning never fade.</returns>
        public float Opacity(in RunnerState tavi)
        {
            return Behind(tavi.Area == AreaId.Zone2 ? tavi.M - _bodyM : 0f);
        }

        /// <summary>
        /// Tells whether he hops, or is about to, so near in front of Tavi that he is higher than the picture of a slow runner: 6 m and
        /// the hop. The camera steps back for it, from the moment his ring shows until half a second after the landing.
        /// </summary>
        /// <param name="tavi">Tavi.</param>
        /// <returns>True then.</returns>
        public bool Overhead(in RunnerState tavi)
        {
            float ahead = _bodyM - tavi.M;
            if (tavi.Area != AreaId.Zone2 || ahead < -OverheadBehind || ahead > OverheadAhead)
            {
                return false;
            }

            return _ringShown || Stage == KlonkStage.Demo || (Stage == KlonkStage.Stuck && _time < LandedFor);
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _box = 0;
            _nextBox = 0;
            _time = 0.0;
            _demo = false;
            _landed = false;
            _ringLocked = false;
            _ringShown = false;
            _bodyM = _boxes[0].spot[0];
            _bodyU = _boxes[0].spot[1];
            Lift = 0f;
            Stage = KlonkStage.Waiting;
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            _landed = false;
            if (Stage == KlonkStage.Waiting)
            {
                if (tavi.Area != AreaId.Zone2 || tavi.M < 0f)
                {
                    return;
                }

                Enter(KlonkStage.Demo);
                SetRing(Area.practice[0], Area.practice[1]);
                return;
            }

            // From here on every time in this class is his own. Only where he looks ahead at Tavi it is made Tavi's again.
            _time += dt * Pace;
            if (tavi.Area == AreaId.Zone2)
            {
                _nextBox = Math.Max(_nextBox, BoxOf(tavi.M));
            }

            switch (Stage)
            {
                case KlonkStage.Demo:
                    TickDemo();
                    break;
                case KlonkStage.Walking:
                    TickWalk(tavi, dt);
                    break;
                case KlonkStage.Stomping:
                    Fly(_klonk.lockTime);
                    if (_time + Tolerance >= _klonk.lockTime)
                    {
                        Land(KlonkStage.Stuck);
                    }

                    break;
                case KlonkStage.Stuck:
                    _left = StuckTime() - (float)_time;
                    if (_time + Tolerance >= StuckTime())
                    {
                        _demo = false;
                        Guard();
                    }

                    break;
                default:
                    Fly(_klonk.springBack);
                    if (_time + Tolerance >= _klonk.springBack)
                    {
                        // He lands on his feet: the ring counts, but no boot gets stuck.
                        Land(KlonkStage.Walking);
                    }

                    break;
            }
        }

        /// <inheritdoc/>
        public override bool Hits(in RunnerState runner)
        {
            if (runner.Area != AreaId.Zone2 || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted)
            {
                return false;
            }

            float reach = _landed ? _klonk.ring : Stage == KlonkStage.Stuck ? _klonk.bootRadius + CourseMap.RunnerRadius : 0f;
            float dm = runner.M - _ringM;
            float du = runner.U - _ringU;
            return reach > 0f && dm * dm + du * du <= reach * reach;
        }

        /// <summary>Finds Klonk's ring among the marks of all dangers. He writes first, so it is the first mark or there is none.</summary>
        /// <param name="view">The dangers of a step.</param>
        /// <param name="ring">The ring; empty when there is none.</param>
        /// <returns>True while a ring is shown.</returns>
        public static bool TryRing(in DangerView view, out MarkArea ring)
        {
            bool shown = view.Marks != null && view.Marks.Count > 0 && view.Marks[0].Area == AreaId.Zone2;
            ring = shown ? view.Marks[0] : default;
            return shown;
        }

        /// <inheritdoc/>
        public override V3 CauseOf(in RunnerState runner)
        {
            return Course.ToWorld(AreaId.Zone2, _ringM, _ringU);
        }

        /// <summary>
        /// While he stands or walks his legs push everybody aside, as LEVEL_DESIGN.md 4.2 says, also as he takes off. Higher up a runner
        /// passes below him. When he comes down the ring decides, and while the boot is stuck a touch of it is a knock-out.
        /// </summary>
        /// <param name="x">World X of the runner, corrected in place.</param>
        /// <param name="z">World Z, corrected in place.</param>
        /// <param name="vx">Speed along X, corrected in place.</param>
        /// <param name="vz">Speed along Z, corrected in place.</param>
        /// <param name="radius">Radius of the runner.</param>
        /// <returns>True when the runner touched him.</returns>
        public override bool PushAside(ref float x, ref float z, ref float vx, ref float vz, float radius)
        {
            bool onHisFeet = Stage == KlonkStage.Waiting || Stage == KlonkStage.Walking;
            if (Stage == KlonkStage.Stuck || (!onHisFeet && (Lift > LegsUp * _height || _left < _time)))
            {
                return false;
            }

            V3 body = Body;
            return new Obstacle(body.X, body.Z, BodyRadius, BodyRadius, BodyRadius, float.MaxValue).PushOut(ref x, ref z, ref vx, ref vz, 0f, radius);
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            _shown.Clear();
            if (_ringShown)
            {
                _marks[0].Area = AreaId.Zone2;
                _marks[0].M = _ringM;
                _marks[0].U = _ringU;
                _marks[0].Radius = _klonk.ring;
                _marks[0].TimeLeft = Math.Max(0f, _left);
                _shown.Add(_marks[0]);
            }

            bool down = Stage == KlonkStage.Stuck;
            V3 boot = _ringShown || down ? Course.ToWorld(AreaId.Zone2, _ringM, _ringU) : Body;
            view.Marks = _shown;
            view.Boot = new V3(boot.X, boot.Y + (down ? 0f : Lift), boot.Z);
            view.BootDown = down;
            view.RingLocked = _ringLocked;
            view.FreeIn = down ? Math.Max(0f, _left) : 0f;
            view.Pace = Pace;
        }

        private float StuckTime()
        {
            return _demo ? _klonk.demoFree - _klonk.demoLand : _klonk.stuck;
        }

        private void TickDemo()
        {
            _demo = true;
            _ringLocked = _time + Tolerance >= _klonk.demoLock;
            _ringShown = _ringLocked;
            _left = _klonk.demoLand - (float)_time;
            Fly(_klonk.demoLand);
            if (_time + Tolerance >= _klonk.demoLand)
            {
                Land(KlonkStage.Stuck);
            }
        }

        private void TickWalk(in RunnerState tavi, float dt)
        {
            if (_nextBox > _box)
            {
                Guard();
                return;
            }

            BoxData box = _boxes[_box];
            if (tavi.Area != AreaId.Zone2 || tavi.M < box.line || tavi.M >= box.fence)
            {
                // Outside his box Tavi is no target. He stands and looks, and begins again when Tavi comes in.
                _time = 0.0;
                _walk = _klonk.walk;
                _ringShown = false;
                return;
            }

            float dm = tavi.M - _bodyM;
            float du = tavi.U - _bodyU;
            float distance = (float)Math.Sqrt(dm * dm + du * du);
            float step = Math.Min(_klonk.walkSpeed * dt * Pace, distance - WalkDistance);
            if (step > 0f)
            {
                MoveBody(_bodyM + dm / distance * step, _bodyU + du / distance * step, box);
            }

            // A fast runner would be through the next fence before the ring locks, and no landing would ever be meant for him. In the first
            // walk after a hop to a new box Klonk aims at him at once: the ring still follows for its full time and lies still for the
            // full lock. The owner chose this on 2026-12-26.
            if (_follows && tavi.Velocity.Z * (_walk - (float)_time) / Pace > box.fence - tavi.M)
            {
                _walk = Math.Min(_walk, (float)_time + _klonk.follow);
            }

            if (_time + Tolerance >= _walk - _klonk.follow)
            {
                AimAt(tavi, _klonk.lockTime / Pace + dt);
                _ringShown = true;
                _left = _walk - (float)_time + _klonk.lockTime;
            }

            if (_time + Tolerance >= _walk)
            {
                Enter(KlonkStage.Stomping);
                _ringLocked = true;
                _left = _klonk.lockTime;
            }
        }

        // The ring lies where Tavi will be when the boot lands. Tavi's state is one step old, because the clock ticks before he moves.
        private void AimAt(in RunnerState tavi, float ahead)
        {
            float m = tavi.M + tavi.Velocity.Z * ahead;
            float u = tavi.U - tavi.Velocity.X * ahead;
            float last = Area.length - _klonk.ringFromArch;
            if (Area.closedAt > 0f)
            {
                last = Math.Min(last, Area.closedAt - _klonk.bootRadius);
            }

            _ringM = Math.Max(_klonk.bootRadius, Math.Min(last, m));
            _ringU = Math.Max(-_klonk.clampU, Math.Min(_klonk.clampU, u));
        }

        private void SetRing(float m, float u)
        {
            _ringM = m;
            _ringU = u;
        }

        // Free again: to the box Tavi has reached, else the next walk.
        private void Guard()
        {
            _ringLocked = false;
            _ringShown = false;
            if (_nextBox > _box)
            {
                _box = _nextBox;
                Enter(KlonkStage.SpringBack);
                SetRing(_boxes[_box].spot[0], _boxes[_box].spot[1]);
                _ringLocked = true;
                _ringShown = true;
                _left = _klonk.springBack;
                return;
            }

            Enter(KlonkStage.Walking);
        }

        private void Fly(float duration)
        {
            float t = Math.Min(1f, (float)_time / duration);
            _bodyM = _fromM + (_ringM - _fromM) * t;
            _bodyU = _fromU + (_ringU - _fromU) * t;

            // Only a hop that crosses a fence has to be higher than one.
            _height = Stage == KlonkStage.SpringBack || CrossesFence() ? FenceHeight : StompHeight;
            Lift = 4f * _height * t * (1f - t);
            _left = duration - (float)_time;
        }

        // Forwards or backwards: Tavi may have run back through a mouth.
        private bool CrossesFence()
        {
            float near = Math.Min(_fromM, _ringM);
            float far = Math.Max(_fromM, _ringM);
            bool crosses = false;
            for (int i = 0; i < _boxes.Length; i++)
            {
                crosses |= near < _boxes[i].fence && far > _boxes[i].fence;
            }

            return crosses;
        }

        private void Land(KlonkStage next)
        {
            _landed = true;
            _ringShown = false;
            _ringLocked = false;
            Enter(next);
            Lift = 0f;
            _bodyM = _ringM;
            _bodyU = _ringU;
            _left = StuckTime();
        }

        private void Enter(KlonkStage stage)
        {
            _follows = Stage == KlonkStage.SpringBack && stage == KlonkStage.Walking;
            Stage = stage;
            _time = 0.0;
            _walk = _klonk.walk;
            _fromM = _bodyM;
            _fromU = _bodyU;
        }

        private void MoveBody(float m, float u, BoxData box)
        {
            float last = Math.Min(box.fence - BodyInset, Area.length - _klonk.keepFromArch);
            _bodyM = Math.Max(box.line, Math.Min(last, m));
            _bodyU = Math.Max(-_klonk.clampU, Math.Min(_klonk.clampU, u));
        }

        // The box whose fence Tavi has not crossed yet; the last one for good behind its fence.
        private int BoxOf(float m)
        {
            int box = 0;
            while (box < _boxes.Length - 1 && m >= _boxes[box].fence)
            {
                box++;
            }

            return box;
        }
    }
}
