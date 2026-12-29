using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>A runner as one picture shows it.</summary>
    public struct RunnerLook
    {
        /// <summary>State after the last fixed step.</summary>
        public RunnerState State;

        /// <summary>World point of the feet between the last two steps.</summary>
        public Vector3 Feet;

        /// <summary>Heading in degrees, speed along the ground in m/s, and top speed of the level.</summary>
        public float Yaw, Speed, TopSpeed;

        /// <summary>Place in the loop of two steps, 0 to 1; at 0 the left foot lands. -1 leans to the left, 1 to the right.</summary>
        public float Stride, Lean;

        /// <summary>Seconds in the air, since the last landing, and in the Spin Ring.</summary>
        public float AirTime, LandTime, RingTime;

        /// <summary>Emote that plays, 0 for none.</summary>
        public int Emote;

        /// <summary>True for a co-player, and for one that sits for a breath.</summary>
        public bool Crew, Sits;

        /// <summary>Adds the soft shade on the ground below the hips, also while the runner jumps. Over a gap there is none.</summary>
        /// <param name="shades">The shades of this picture.</param>
        /// <param name="course">The ground.</param>
        public readonly void AddShade(FootShades shades, ICourse course)
        {
            if (!course.TryGround(Feet.x, Feet.z, out GroundHit ground))
            {
                return;
            }

            // A foot is down right after a step; halfway to the next one it is in the air.
            float step = Mathf.Repeat(2f * Stride, 1f);
            float down = State.Grounded ? Mathf.Abs(2f * step - 1f) : 0f;
            shades.Add(new Vector3(Feet.x, ground.Y, Feet.z), Mathf.Atan(ground.Rise) * Mathf.Rad2Deg, Feet.y - ground.Y, down);
        }
    }

    /// <summary>
    /// Remembers the last two fixed steps of a runner, so that a picture between them moves smoothly at any frame rate. Tavi and the
    /// eight co-players use the same class. A runner that was put somewhere does not glide there.
    /// </summary>
    public sealed class RunnerTrack
    {
        private const float LongestWay = 1.2f;
        private const float FullLean = 420f;
        private const float LeanFrom = 6f;
        private const float LeanTime = 0.1f;
        private const float LongAgo = 10f;
        private const float StepTime = StepClock.TicksPerStep / 60f;

        private RunnerState _before;
        private RunnerState _now;
        private float _phaseBefore;
        private float _phaseNow;
        private float _lean;
        private float _air;
        private float _landed = LongAgo;
        private float _ring;

        /// <summary>Gets the state after the last fixed step.</summary>
        public RunnerState Now => _now;

        /// <summary>Starts at a place without a way to it.</summary>
        /// <param name="state">The runner.</param>
        public void Cut(in RunnerState state)
        {
            _before = state;
            _now = state;
            _phaseBefore = _phaseNow;
            _lean = 0f;
            _air = 0f;
            _landed = LongAgo;
        }

        /// <summary>Lets a fixed step pass in which the runner holds still.</summary>
        public void Hold()
        {
            _before = _now;
            _phaseBefore = _phaseNow;
        }

        /// <summary>Takes the runner after a fixed step.</summary>
        /// <param name="state">The runner.</param>
        /// <param name="steps">Steps it has made.</param>
        /// <param name="fraction">Part of the next step, 0 to 1.</param>
        /// <param name="ringTime">Seconds in the Spin Ring.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <param name="apart">Steps by which the legs are ahead in a Spin Ring, so that two who began together do not run alike. No key goes down there.</param>
        public void Record(in RunnerState state, long steps, float fraction, float ringTime, float dt, float apart = 0f)
        {
            bool flew = _now.Mode == RunnerMode.Air;
            _before = _now;
            _now = state;
            _phaseBefore = _phaseNow;

            // The foot that has just landed is the one before the count: after an odd number of steps the left foot is down.
            _phaseNow = (steps + 1) % 2 + fraction;
            if (state.Mode == RunnerMode.Ring)
            {
                _phaseNow = Mathf.Repeat(_phaseNow + apart, 2f);
            }
            else if (RunnerPoses.Led(state))
            {
                // No key goes down, so nothing counts his steps: the legs go on at their one pace.
                _phaseNow = Mathf.Repeat(_phaseBefore + (dt / StepTime), 2f);
            }

            _ring = ringTime;
            _air = state.Mode == RunnerMode.Air ? _air + dt : 0f;
            _landed = flew && state.Grounded ? 0f : Mathf.Min(LongAgo, _landed + dt);
            float dx = _now.Feet.X - _before.Feet.X;
            float dy = _now.Feet.Y - _before.Feet.Y;
            float dz = _now.Feet.Z - _before.Feet.Z;
            if (dx * dx + dy * dy + dz * dz > LongestWay * LongestWay)
            {
                Cut(state);
                return;
            }

            float turn = dt > 0f ? Mathf.DeltaAngle(_before.Yaw, _now.Yaw) / dt : 0f;
            float share = Mathf.Clamp01(SpeedOf(_now) / LeanFrom);
            float goal = _now.Mode == RunnerMode.Run ? Mathf.Clamp(turn / FullLean, -1f, 1f) * share : 0f;
            _lean += (goal - _lean) * (1f - Mathf.Exp(-dt / LeanTime));
        }

        /// <summary>Gives the runner of a picture.</summary>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="topSpeed">Top speed of its level.</param>
        /// <returns>The look; emote and kind are left to the caller.</returns>
        public RunnerLook Look(float share, float topSpeed)
        {
            // The loop starts again after two steps; the way to its start goes forwards.
            float phase = _phaseNow < _phaseBefore ? _phaseNow + 2f : _phaseNow;
            phase = Mathf.Lerp(_phaseBefore, phase, share) % 2f;
            return new RunnerLook
            {
                State = _now,
                Feet = Vector3.Lerp(Point(_before.Feet), Point(_now.Feet), share),
                Yaw = Mathf.LerpAngle(_before.Yaw, _now.Yaw, share),
                Speed = Mathf.Lerp(SpeedOf(_before), SpeedOf(_now), share),
                TopSpeed = topSpeed,
                Stride = 0.5f * phase,
                Lean = _lean,
                AirTime = _air,
                LandTime = _landed,
                RingTime = _ring
            };
        }

        /// <summary>Gives the speed along the ground.</summary>
        /// <param name="state">A runner.</param>
        /// <returns>m/s.</returns>
        public static float SpeedOf(in RunnerState state)
        {
            return (float)Math.Sqrt(state.Velocity.X * state.Velocity.X + state.Velocity.Z * state.Velocity.Z);
        }

        private static Vector3 Point(V3 value)
        {
            return new Vector3(value.X, value.Y, value.Z);
        }
    }
}
