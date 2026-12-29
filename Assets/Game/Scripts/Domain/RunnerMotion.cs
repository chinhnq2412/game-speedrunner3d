using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The one motor for Tavi and for every co-player. It takes a stick and a button and nothing else; level, map and numbers are
    /// the same for all nine. Built on the kit's MotorMath and JumpGate. UNITY_PLAN.md section 3.3.
    /// </summary>
    public sealed class RunnerMotion : IRunner
    {
        /// <summary>A runner further below the deck than this has fallen and cannot land on it.</summary>
        public const float FallenBelow = 0.5f;

        /// <summary>Slower than this share of the level's speed is standing: no steps, no sparks.</summary>
        public const float SteppingShare = 0.2f;

        /// <summary>Seconds the Spin Ring needs to unfold; steps begin afterwards.</summary>
        public const float RingUnfold = 0.5f;

        /// <summary>A push to the side of more than half the stick for this time leaves the Spin Ring.</summary>
        public const float RingExitTime = 0.2f;

        private const float RingExitPush = 0.5f;
        private const float FullJumpAbove = 1.4f;
        private const float LongestPiece = 0.2f;
        private const float Tolerance = 1e-4f;

        private readonly MovementNumbers _numbers;
        private readonly ICourse _course;
        private readonly Func<int> _level;
        private readonly JumpGate _gate;
        private readonly StepClock _steps = new StepClock();
        private float _x;
        private float _y;
        private float _z;
        private float _vx;
        private float _vy;
        private float _vz;
        private float _yaw;
        private float _deckY;
        private float _peakY;
        private float _lift;
        private float _mostLift;
        private float _airTime;
        private float _ringTime;
        private float _ringPush;
        private float _rideX;
        private float _rideZ;
        private bool _grounded;
        private bool _jumped;
        private bool _released;
        private bool _cutDone;
        private int _deck;
        private AreaId _area;
        private RunnerMode _mode;
        private RunnerState _state;

        /// <summary>Creates a runner.</summary>
        /// <param name="own">Movement numbers. Each runner gets a copy of its own; the radius must be 0.40 m.</param>
        /// <param name="course">Ground and fixed obstacles.</param>
        /// <param name="level">Gives the present speed level.</param>
        public RunnerMotion(MovementNumbers own, ICourse course, Func<int> level)
        {
            _numbers = own ?? throw new ArgumentNullException(nameof(own));
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _level = level ?? throw new ArgumentNullException(nameof(level));
            _gate = new JumpGate(own.CoyoteTime, own.JumpBuffer);
            _grounded = true;
            Publish();
        }

        /// <inheritdoc/>
        public event Action Stepped;

        /// <summary>Raised in the fixed step in which the runner jumps.</summary>
        public event Action TookOff;

        /// <summary>Raised in the fixed step in which the runner lands; true after a full jump, false after a short hop or a drop.</summary>
        public event Action<bool> Landed;

        /// <inheritdoc/>
        public RunnerState State => _state;

        /// <inheritdoc/>
        public int Level => _level();

        /// <summary>Gets the m at which the runner last stood on a deck before it jumped or ran over an edge. A return point depends on it.</summary>
        public float LeftDeckM { get; private set; }

        /// <summary>
        /// Gets or sets the world Z behind which this runner cannot go back. It is set for Tavi when a run begins, so that the
        /// open run cannot be carried back into the hall. The barriers of the plazas are part of the course and hold for everybody.
        /// </summary>
        public float BackStopZ { get; set; } = float.NegativeInfinity;

        /// <summary>Gets or sets the dangers that push this runner aside or carry him along. The same list for Tavi and for every co-player.</summary>
        public IReadOnlyList<DangerClock> Bodies { get; set; } = Array.Empty<DangerClock>();

        /// <summary>Gets the seconds since the Spin Ring began to unfold, 0 outside it.</summary>
        public float RingTime => _mode == RunnerMode.Ring ? _ringTime : 0f;

        /// <summary>Gets how far the present step is, 0 to 1.</summary>
        public float StepFraction => _steps.Fraction;

        /// <summary>Makes the numbers of a runner: the kit's defaults with the capsule of this game.</summary>
        /// <returns>A new copy.</returns>
        public static MovementNumbers MakeNumbers()
        {
            return new MovementNumbers { Radius = CourseMap.RunnerRadius };
        }

        /// <summary>Tells whether the Spin Ring may be used at a place: on the flat ground of the hall and of a plaza.</summary>
        /// <param name="state">The runner.</param>
        /// <returns>True when the ring may unfold.</returns>
        public static bool RingAllowed(in RunnerState state)
        {
            bool place = state.Area == AreaId.Hall || Road.IsPlaza(state.Area);
            return place && state.Grounded && state.Mode == RunnerMode.Run;
        }

        /// <inheritdoc/>
        public void Tick(in RunnerInput input, float dt)
        {
            if (dt <= 0f)
            {
                return;
            }

            bool stepping = false;
            switch (_mode)
            {
                case RunnerMode.Ring:
                    stepping = TickRing(input, dt);
                    break;
                case RunnerMode.Fallen:
                    Sink(dt);
                    break;
                case RunnerMode.Run:
                case RunnerMode.Air:
                    stepping = Move(input, dt);
                    break;
                default:
                    return;
            }

            Publish();
            if (_steps.Tick(stepping, dt))
            {
                Stepped?.Invoke();
            }
        }

        /// <inheritdoc/>
        public void Place(V3 feet, float yaw)
        {
            _x = feet.X;
            _y = feet.Y;
            _z = feet.Z;
            _yaw = yaw;
            Stop();
            _mode = RunnerMode.Run;
            _grounded = true;
            _deckY = feet.Y;
            if (_course.TryGround(_x, _z, out GroundHit hit))
            {
                _deck = hit.Deck;
            }

            _gate.Discard();
            _steps.Restart();
            Publish();
            LeftDeckM = _state.M;
        }

        /// <summary>Unfolds the Spin Ring around the runner, for Tavi's button and for a co-player in a bay alike.</summary>
        /// <returns>False where the ring is not allowed.</returns>
        public bool EnterRing()
        {
            if (!RingAllowed(_state))
            {
                return false;
            }

            Stop();
            _mode = RunnerMode.Ring;
            _ringTime = 0f;
            _ringPush = 0f;
            _gate.Discard();
            Publish();
            return true;
        }

        /// <summary>Folds the Spin Ring. The runner stands where it was.</summary>
        public void LeaveRing()
        {
            if (_mode == RunnerMode.Ring)
            {
                _mode = RunnerMode.Run;
                Publish();
            }
        }

        /// <summary>
        /// Moves the runner on a script: a return from the powder, a knock-out or an arrival. The stick has no effect until
        /// <see cref="Release"/>. Only the timelines of this assembly call it.
        /// </summary>
        /// <param name="feet">World point of the feet in this step.</param>
        /// <param name="yaw">Heading in degrees.</param>
        /// <param name="mode">Scripted or KnockedOut.</param>
        /// <param name="dt">Length of the step in seconds; the velocity of the state is worked out from it.</param>
        internal void Script(V3 feet, float yaw, RunnerMode mode, float dt)
        {
            float rate = dt > 0f ? 1f / dt : 0f;
            _vx = (feet.X - _x) * rate;
            _vy = (feet.Y - _y) * rate;
            _vz = (feet.Z - _z) * rate;
            _x = feet.X;
            _y = feet.Y;
            _z = feet.Z;
            _yaw = yaw;
            _mode = mode;
            _grounded = false;
            Publish();
        }

        /// <summary>Gives the runner back to its stick at the place where the script left it.</summary>
        internal void Release()
        {
            Place(new V3(_x, _y, _z), _yaw);
        }

        private void Stop()
        {
            _vx = 0f;
            _vy = 0f;
            _vz = 0f;
            _rideX = 0f;
            _rideZ = 0f;
            _airTime = 0f;
            _jumped = false;
        }

        private bool TickRing(in RunnerInput input, float dt)
        {
            _ringTime += dt;
            double yaw = _yaw * Math.PI / 180.0;
            float side = (float)(input.MoveX * Math.Cos(yaw) - input.MoveZ * Math.Sin(yaw));
            _ringPush = Math.Abs(side) > RingExitPush ? _ringPush + dt : 0f;
            if (input.JumpPressed)
            {
                _mode = RunnerMode.Run;
                return Move(input, dt);
            }

            if (_ringPush >= RingExitTime - Tolerance)
            {
                _mode = RunnerMode.Run;
                return false;
            }

            return _ringTime > RingUnfold;
        }

        // One step of the kit's motor, in the order of the kit: jump, speed, way, ground.
        private bool Move(in RunnerInput input, float dt)
        {
            float top = SpeedLadder.TopSpeed(_level());
            if (input.JumpPressed)
            {
                _gate.Press();
            }

            if (_gate.TryConsume(_grounded))
            {
                _vy = _numbers.JumpSpeed;
                LeaveDeck(true);
                _released = false;
                _cutDone = false;
                TookOff?.Invoke();
            }

            bool onGround = _grounded;
            Aim(input, top, onGround, out float targetX, out float targetZ);
            float beforeX = _vx;
            float beforeZ = _vz;
            float acceleration = MotorMath.SelectAcceleration(_numbers, onGround, _vx, _vz, targetX, targetZ);
            MotorMath.Approach(ref _vx, ref _vz, targetX, targetZ, acceleration * dt);

            // The mean of the old and the new speed is the exact way under a constant acceleration.
            float wayX = 0.5f * (beforeX + _vx) * dt;
            float wayZ = 0.5f * (beforeZ + _vz) * dt;
            CarryAlong(onGround, ref wayX, ref wayZ, dt);
            if (!onGround)
            {
                Rise(input.JumpHeld, dt);
            }

            Travel(wayX, wayZ, top * dt);
            _gate.Advance(dt);
            Settle(onGround);
            if (input.MoveX * input.MoveX + input.MoveZ * input.MoveZ > Tolerance)
            {
                _yaw = MotorMath.TurnToward(_yaw, MotorMath.YawOf(input.MoveX, input.MoveZ), _numbers.TurnSpeedDegrees * dt);
            }

            return _grounded && _vx * _vx + _vz * _vz > SteppingShare * top * SteppingShare * top;
        }

        // Wind and moving ground carry a runner; his legs know nothing of it. Where nothing carries him the way stays as it is, to the last bit.
        private void CarryAlong(bool onGround, ref float wayX, ref float wayZ, float dt)
        {
            if (onGround)
            {
                FeelGround();
            }

            if (_rideX != 0f || _rideZ != 0f)
            {
                wayX += _rideX * dt;
                wayZ += _rideZ * dt;
            }

            for (int i = 0; i < Bodies.Count; i++)
            {
                Bodies[i].Drift(_state, out float vx, out float vz);
                if (vx != 0f || vz != 0f)
                {
                    wayX += vx * dt;
                    wayZ += vz * dt;
                }
            }
        }

        // In a jump he keeps what the ground gave him last.
        private void FeelGround()
        {
            _rideX = 0f;
            _rideZ = 0f;
            for (int i = 0; i < Bodies.Count; i++)
            {
                Bodies[i].Ride(_state, out float vx, out float vz);
                _rideX += vx;
                _rideZ += vz;
            }
        }

        // The wished speed on the map. Uphill a runner makes only a share of its speed, and a slope is longer than its map.
        private void Aim(in RunnerInput input, float top, bool onGround, out float targetX, out float targetZ)
        {
            targetX = input.MoveX * top;
            targetZ = input.MoveZ * top;
            float length = (float)Math.Sqrt(input.MoveX * input.MoveX + input.MoveZ * input.MoveZ);
            if (length > 1f)
            {
                targetX /= length;
                targetZ /= length;
                length = 1f;
            }

            if (!onGround || length <= 0f || !_course.TryGround(_x, _z, out GroundHit hit) || hit.Rise == 0f)
            {
                return;
            }

            float flat = 1f / (float)Math.Sqrt(1f + hit.Rise * hit.Rise);
            float climb = targetZ * Math.Sign(hit.Rise) / (length * top);
            float share = climb > 0f ? 1f - (1f - hit.SpeedShare * flat) * climb : 1f + (1f - flat) * climb;
            targetX *= share;
            targetZ *= share;
        }

        private void Rise(bool held, float dt)
        {
            if (!_jumped)
            {
                _y += MotorMath.StepVertical(ref _vy, _numbers.Gravity, _numbers.TerminalFallSpeed, dt);
                return;
            }

            _released |= !held;
            float step = MotorMath.StepJump(ref _vy, _numbers, dt, _airTime, _released, ref _cutDone);
            _y += step;
            _peakY = Math.Max(_peakY, _y);
            _lift += step;
            _mostLift = Math.Max(_mostLift, _lift);
            _airTime += dt;
        }

        private void Travel(float wayX, float wayZ, float fastest)
        {
            float length = (float)Math.Sqrt(wayX * wayX + wayZ * wayZ);
            int pieces = Math.Max(1, (int)Math.Ceiling(length / LongestPiece));
            wayX /= pieces;
            wayZ /= pieces;
            float piece = length / pieces;
            for (int i = 0; i < pieces; i++)
            {
                float fromX = _x;
                float fromZ = _z;
                float vx = _vx;
                float vz = _vz;
                _x += wayX;
                _z += wayZ;
                _course.PushOut(ref _x, ref _z, ref _vx, ref _vz, _y, _numbers.Radius);
                if (PushedAside())
                {
                    // Out of the body and not into a fence beside it. The body moves, but it carries nobody faster than he can run.
                    _course.PushOut(ref _x, ref _z, ref _vx, ref _vz, _y, _numbers.Radius);
                    float moved = (float)Math.Sqrt((_x - fromX) * (_x - fromX) + (_z - fromZ) * (_z - fromZ));
                    float share = Math.Max(piece, fastest / pieces) / Math.Max(moved, 1e-6f);
                    if (share < 1f)
                    {
                        _x = fromX + (_x - fromX) * share;
                        _z = fromZ + (_z - fromZ) * share;
                    }
                }

                if (_z < BackStopZ && _vz < 0f)
                {
                    _z = Math.Min(BackStopZ, fromZ);
                    _vz = 0f;
                }

                if (_vx != vx || _vz != vz)
                {
                    LoseInto(vx - _vx, vz - _vz, ref wayX, ref wayZ);
                }

                KeepPace(fromX, fromZ, piece);

                if (!_grounded && _y < _deckY - FallenBelow && _course.TryGround(_x, _z, out _))
                {
                    // The side of the next island: a runner below its top stays in the gap.
                    _x = fromX;
                    _z = fromZ;
                    _vx = 0f;
                    _vz = 0f;
                    return;
                }
            }
        }

        private bool PushedAside()
        {
            bool pushed = false;
            for (int i = 0; i < Bodies.Count; i++)
            {
                pushed |= Bodies[i].PushAside(ref _x, ref _z, ref _vx, ref _vz, _numbers.Radius);
            }

            return pushed;
        }

        // A push along a post never carries farther than the runner's own speed; the rest of the push comes with the next step.
        private void KeepPace(float fromX, float fromZ, float most)
        {
            float dx = _x - fromX;
            float dz = _z - fromZ;
            float moved = (float)Math.Sqrt(dx * dx + dz * dz);
            if (moved > most * 1.0001f && moved < most * 1.5f)
            {
                _x = fromX + dx * most / moved;
                _z = fromZ + dz * most / moved;
            }
        }

        // The rest of the way loses the same direction that the speed lost.
        private static void LoseInto(float lostX, float lostZ, ref float wayX, ref float wayZ)
        {
            float length = (float)Math.Sqrt(lostX * lostX + lostZ * lostZ);
            if (length < 1e-6f)
            {
                return;
            }

            float nx = lostX / length;
            float nz = lostZ / length;
            float into = wayX * nx + wayZ * nz;
            if (into > 0f)
            {
                wayX -= into * nx;
                wayZ -= into * nz;
            }
        }

        private void Settle(bool wasOnGround)
        {
            bool over = _course.TryGround(_x, _z, out GroundHit hit);
            if (_grounded)
            {
                if (over)
                {
                    _y = hit.Y;
                    _deckY = hit.Y;
                    _deck = hit.Deck;
                    return;
                }

                _vy = 0f;
                LeaveDeck(false);
                return;
            }

            if (!wasOnGround && over && _vy <= 0f && _y <= hit.Y && _y >= hit.Y - FallenBelow)
            {
                // Uphill he lands higher than he left; the way his jump carried him up counts there, and the drop everywhere.
                bool full = Math.Max(_mostLift, _peakY - hit.Y) > FullJumpAbove;
                _y = hit.Y;
                _vy = 0f;
                _deckY = hit.Y;
                _deck = hit.Deck;
                _grounded = true;
                _jumped = false;
                _mode = RunnerMode.Run;
                _gate.Landed();
                Landed?.Invoke(full);
                return;
            }

            if (over && hit.Y > _deckY && _y < hit.Y && _y >= hit.Y - FallenBelow)
            {
                // Uphill at a high level the ground rises faster than a jump: he skims over it until the jump is over.
                _y = hit.Y;
            }

            if (over && _y >= hit.Y)
            {
                // On the hill the ground sinks or rises under a jump. As long as he is above ground, that ground is his deck.
                _deckY = hit.Y;
            }

            if (_y < _deckY - FallenBelow)
            {
                _mode = RunnerMode.Fallen;
                _gate.Discard();
            }
        }

        private void LeaveDeck(bool byJump)
        {
            LeftDeckM = _state.M;
            _grounded = false;
            _jumped = byJump;
            _airTime = 0f;
            _lift = 0f;
            _mostLift = 0f;
            _peakY = _y;
            _mode = RunnerMode.Air;
            _gate.LeftGround(byJump);
        }

        // A runner who fell drops into the powder. The timeline of the return takes over when it is there.
        private void Sink(float dt)
        {
            float beforeX = _vx;
            float beforeZ = _vz;
            MotorMath.Approach(ref _vx, ref _vz, 0f, 0f, _numbers.AirAcceleration * dt);
            _y += MotorMath.StepVertical(ref _vy, _numbers.Gravity, _numbers.TerminalFallSpeed, dt);
            Travel(0.5f * (beforeX + _vx) * dt, 0.5f * (beforeZ + _vz) * dt, SpeedLadder.TopSpeed(_level()) * dt);
        }

        private void Publish()
        {
            _course.TryGround(_x, _z, out GroundHit hit);
            _area = hit.Area;
            _course.ToRoad(_area, _x, _z, out float m, out float u);
            _state.Feet = new V3(_x, _y, _z);
            _state.Velocity = new V3(_vx, _grounded ? 0f : _vy, _vz);
            _state.Yaw = _yaw;
            _state.M = m;
            _state.U = u;
            _state.Grounded = _grounded;
            _state.Mode = _mode;
            _state.Area = _area;
            _state.Deck = _deck;
        }
    }
}
