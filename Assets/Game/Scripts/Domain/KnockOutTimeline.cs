using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// A knock-out, counted from the hit: everything holds to 0.08, the tumble lasts to 0.6, the HUD is gone by 0.2, colours are at
    /// 60% and the camera has moved by 0.4, the panel is due at 0.6 and its buttons work at 1.0. UI_DESIGN.md section 7.
    /// It has a second form for a runner who fell off the deck: nothing hit him, so nothing holds and nothing throws him. He falls on,
    /// turning slowly, until the cloud has him at 0.45. HUD, colours, camera, panel and buttons keep their times.
    /// The third form joins the two, for a runner whom a bolster sweeps off the deck: everything holds to 0.08 as after every hit, then he
    /// flies over the edge and falls, and the cloud has him as the panel is due.
    /// </summary>
    public sealed class KnockOutTimeline
    {
        /// <summary>Moments in seconds: end of the hold, HUD gone, camera and colours done, panel, buttons.</summary>
        public const float Hold = 0.08f, HudGone = 0.2f, CameraDone = 0.4f, Panel = 0.6f, Buttons = 1f;

        /// <summary>Seconds after which a runner who fell is gone in the cloud: from then on nobody sees him.</summary>
        public const float Gone = 0.45f;

        /// <summary>Metres below the deck at which a fall is a knock-out, for Tavi and for a co-player.</summary>
        public const float FallDepth = 1.5f;

        /// <summary>Colour strength of the world after a knock-out.</summary>
        public const float SoftColours = 0.6f;

        // How fast somebody turns who falls, and who is swept off, in degrees per second.
        private const float FallTurn = 100f, SweptTurn = 300f;

        // How fast somebody flies off the deck who is swept: at least as fast as any bolster, so that it does not run through him, and so fast
        // that he is over the edge after the second number at the latest, in seconds from the end of the hold.
        private const float SweptSpeed = 14.5f, SweptFor = 0.25f;

        private const float ThrowLength = 1.8f;
        private const float ThrowHeight = 0.9f;

        // Radius of the boot, 0.8 m, with its round toe and the runner beside it, who lies on his back or his front soon.
        private const float BesideCause = 1.7f;

        private V3 _from;
        private V3 _speed;
        private float _awayX;
        private float _awayZ;
        private float _yaw;
        private float _sweptIn;
        private double _time;

        /// <summary>Gets whether a knock-out is shown; it stays true under the panel until it is cancelled.</summary>
        public bool Active { get; private set; }

        /// <summary>
        /// Gets whether he ends in the cloud: the form after a fall, and the one after a bolster. It stays as it is until the next knock-out begins.
        /// </summary>
        public bool Falling { get; private set; }

        /// <summary>Gets whether this is the form after a bolster. It stays as it is until the next knock-out begins.</summary>
        public bool Swept { get; private set; }

        /// <summary>Gets the point beside the deck over which a bolster sweeps him, as given to <see cref="BeginSwept"/>.</summary>
        public V3 Over { get; private set; }

        /// <summary>Gets the seconds after which the cloud has him who falls: from then on nobody sees him.</summary>
        public float GoneAt => Swept ? Panel : Gone;

        /// <summary>
        /// Gets the metres he is thrown, as given to <see cref="Begin"/>: to the wall by a press, back over the lip by a roller, 0 for the usual
        /// way. Whoever plays the same knock-out again gives the same.
        /// </summary>
        public float Way { get; private set; }

        /// <summary>Gets the seconds since the hit, or since the fall became a knock-out.</summary>
        public float Elapsed => (float)_time;

        /// <summary>Gets whether Tavi, the danger and the co-players hold still. After a fall that nothing caused they never do.</summary>
        public bool Holding => Active && (!Falling || Swept) && _time < Hold;

        /// <summary>Gets how far the tumble is, 0 to 1; for him who falls how far the way into the cloud is.</summary>
        public float Tumble01 => !Active ? 0f : Falling && !Swept ? Timeline.Share(_time, 0.0, Gone) : Timeline.Share(_time, Hold, Panel);

        /// <summary>Gets the opacity of the HUD, 1 before the hit and 0 from 0.2 s.</summary>
        public float Hud01 => Active ? 1f - Timeline.Share(_time, Hold, HudGone) : 1f;

        /// <summary>Gets the strength of the world's colours, 1 to 0.6.</summary>
        public float Colours => Active ? 1f - (1f - SoftColours) * Timeline.Share(_time, 0.0, CameraDone) : 1f;

        /// <summary>Gets how far the camera step is, 0 to 1 with a soft start and end.</summary>
        public float Camera01 => Active ? Timeline.Ease(Timeline.Share(_time, 0.0, CameraDone)) : 0f;

        /// <summary>Gets whether the buttons of the panel work.</summary>
        public bool ButtonsLive => Active && _time + 1e-4 >= Buttons;

        /// <summary>Tells whether a runner is so far below his deck that he is out of the run. In zone 1 the powder is there first.</summary>
        /// <param name="runner">The runner.</param>
        /// <param name="deckY">Height of the deck where he stood last.</param>
        /// <returns>True when the form after a fall may begin.</returns>
        public static bool HasFallen(in RunnerState runner, float deckY)
        {
            return runner.Mode == RunnerMode.Fallen && runner.Feet.Y <= deckY - FallDepth;
        }

        /// <summary>Starts the knock-out by a danger that hit.</summary>
        /// <param name="runner">The runner at the hit.</param>
        /// <param name="cause">World point of the danger; the runner is thrown away from it.</param>
        /// <param name="way">Metres he is thrown, from where he is; 0 for the way out from under a boot or a tyre.</param>
        public void Begin(in RunnerState runner, V3 cause, float way = 0f)
        {
            _yaw = runner.Yaw;
            _time = 0.0;
            Way = way;
            Active = true;
            Falling = false;
            Swept = false;
            _awayX = runner.Feet.X - cause.X;
            _awayZ = runner.Feet.Z - cause.Z;
            float away = (float)Math.Sqrt(_awayX * _awayX + _awayZ * _awayZ);
            if (away < 0.05f)
            {
                // Hit on the very middle: back the way the runner came from.
                double yaw = runner.Yaw * Math.PI / 180.0;
                _awayX = -(float)Math.Sin(yaw);
                _awayZ = -(float)Math.Cos(yaw);
            }
            else
            {
                _awayX /= away;
                _awayZ /= away;
            }

            // The snow of the stomp hides this step: without it he would tumble inside the boot.
            float push = way > 0f ? 0f : Math.Max(0f, BesideCause - away);
            _from = new V3(runner.Feet.X + push * _awayX, runner.Feet.Y, runner.Feet.Z + push * _awayZ);
        }

        /// <summary>Starts the form after a fall, with the speed that the runner has.</summary>
        /// <param name="runner">The runner, below the deck.</param>
        public void BeginFall(in RunnerState runner)
        {
            _from = runner.Feet;
            _speed = runner.Velocity;
            _yaw = runner.Yaw;
            _time = 0.0;
            Active = true;
            Falling = true;
            Swept = false;
        }

        /// <summary>Starts the form after a bolster, for Tavi and for a co-player.</summary>
        /// <param name="runner">The runner at the hit, on the deck or above it.</param>
        /// <param name="over">World point beside the deck over which he flies off, see <see cref="CourseMap.BesideRoad"/>.</param>
        public void BeginSwept(in RunnerState runner, V3 over)
        {
            _from = runner.Feet;
            _yaw = runner.Yaw;
            _time = 0.0;
            _sweptIn = Math.Max(1e-3f, Math.Min(SweptFor, Math.Abs(over.X - runner.Feet.X) / SweptSpeed));
            Over = over;
            Active = true;
            Falling = true;
            Swept = true;
        }

        /// <summary>Ends it, when the panel closes.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves the runner by one fixed step of the tumble or of the fall.</summary>
        /// <param name="runner">The runner.</param>
        /// <param name="course">Keeps the tumble out of fences and posts.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <returns>What happened in this step.</returns>
        public TimelineEvents Drive(RunnerMotion runner, ICourse course, float dt)
        {
            if (!Active)
            {
                return TimelineEvents.None;
            }

            double before = _time;
            _time += dt;
            TimelineEvents events = Swept ? Sweep(runner, before, dt) : Falling ? Fall(runner, course, before, dt) : Tumble(runner, course, before, dt);
            events |= Timeline.Passed(before, _time, Panel) ? TimelineEvents.PanelDue : TimelineEvents.None;
            events |= Timeline.Passed(before, _time, Buttons) ? TimelineEvents.ButtonsLive : TimelineEvents.None;
            return events;
        }

        private TimelineEvents Tumble(RunnerMotion runner, ICourse course, double before, float dt)
        {
            float t = Tumble01;
            float length = Way > 0f ? Way : ThrowLength;
            float x = _from.X + _awayX * length * t;
            float z = _from.Z + _awayZ * length * t;
            float vx = _awayX;
            float vz = _awayZ;
            course.PushOut(ref x, ref z, ref vx, ref vz, _from.Y, CourseMap.RunnerRadius);
            float ground = course.TryGround(x, z, out GroundHit hit) ? hit.Y : _from.Y;
            float height = Math.Max(0f, _from.Y - ground) * (1f - t) + 4f * ThrowHeight * t * (1f - t);
            runner.Script(new V3(x, ground + height, z), _yaw, RunnerMode.KnockedOut, dt);
            return Timeline.Passed(before, _time, Hold) ? TimelineEvents.Tumble : TimelineEvents.None;
        }

        // One throw from the deck into the cloud. He comes down to the height of the deck where he has left it, so he never dips into it. Along
        // the road he only goes as far as the end of a wall asks for, and is past it on half of his way to the edge.
        private TimelineEvents Sweep(RunnerMotion runner, double before, float dt)
        {
            float t = (float)Math.Max(0.0, Math.Min(_time, GoneAt) - Hold);
            float out01 = t / _sweptIn;
            float x = _from.X + ((Over.X - _from.X) * out01);
            float y = _from.Y + (0.5f * KitDefaults.Gravity * t * (_sweptIn - t));
            float z = _from.Z + ((Over.Z - _from.Z) * Math.Min(1f, 2f * out01));
            runner.Script(new V3(x, y, z), _yaw + (SweptTurn * t), RunnerMode.KnockedOut, dt);
            TimelineEvents events = Timeline.Passed(before, _time, Hold) ? TimelineEvents.Tumble : TimelineEvents.None;
            return events | (Timeline.Passed(before, _time, GoneAt) ? TimelineEvents.Poof : TimelineEvents.None);
        }

        // He falls as the motor lets him sink, never in under the deck. In the cloud he stops: the camera has his place there.
        private TimelineEvents Fall(RunnerMotion runner, ICourse course, double before, float dt)
        {
            if (before < Gone - 0.5f * dt)
            {
                float vx = _speed.X;
                float vy = _speed.Y;
                float vz = _speed.Z;
                MotorMath.Approach(ref vx, ref vz, 0f, 0f, KitDefaults.AirAcceleration * dt);
                float x = _from.X + vx * dt;
                float y = _from.Y + MotorMath.StepVertical(ref vy, KitDefaults.Gravity, KitDefaults.TerminalFallSpeed, dt);
                float z = _from.Z + vz * dt;
                course.PushOut(ref x, ref z, ref vx, ref vz, y, CourseMap.RunnerRadius);
                bool under = course.TryGround(x, z, out _);
                _from = under ? new V3(_from.X, y, _from.Z) : new V3(x, y, z);
                _speed = under ? new V3(0f, vy, 0f) : new V3(vx, vy, vz);
                _yaw += FallTurn * dt;
            }

            runner.Script(_from, _yaw, RunnerMode.KnockedOut, dt);
            return Timeline.Passed(before, _time, Gone) ? TimelineEvents.Poof : TimelineEvents.None;
        }
    }
}
