using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// A knock-out, counted from the hit: everything holds to 0.08, the tumble lasts to 0.6, the HUD is gone by 0.2, colours are at
    /// 60% and the camera has moved by 0.4, the panel is due at 0.6 and its buttons work at 1.0. UI_DESIGN.md section 7.
    /// </summary>
    public sealed class KnockOutTimeline
    {
        /// <summary>Moments in seconds: end of the hold, HUD gone, camera and colours done, panel, buttons.</summary>
        public const float Hold = 0.08f, HudGone = 0.2f, CameraDone = 0.4f, Panel = 0.6f, Buttons = 1f;

        /// <summary>Colour strength of the world after a knock-out.</summary>
        public const float SoftColours = 0.6f;

        private const float ThrowLength = 1.8f;
        private const float ThrowHeight = 0.9f;

        // Radius of the boot, 0.8 m, with the runner beside it.
        private const float BesideCause = 1.25f;

        private V3 _from;
        private float _awayX;
        private float _awayZ;
        private float _yaw;
        private double _time;

        /// <summary>Gets whether a knock-out is shown; it stays true under the panel until it is cancelled.</summary>
        public bool Active { get; private set; }

        /// <summary>Gets the seconds since the hit.</summary>
        public float Elapsed => (float)_time;

        /// <summary>Gets whether Tavi, the danger and the co-players hold still.</summary>
        public bool Holding => Active && _time < Hold;

        /// <summary>Gets how far the tumble is, 0 to 1.</summary>
        public float Tumble01 => Active ? Timeline.Share(_time, Hold, Panel) : 0f;

        /// <summary>Gets the opacity of the HUD, 1 before the hit and 0 from 0.2 s.</summary>
        public float Hud01 => Active ? 1f - Timeline.Share(_time, Hold, HudGone) : 1f;

        /// <summary>Gets the strength of the world's colours, 1 to 0.6.</summary>
        public float Colours => Active ? 1f - (1f - SoftColours) * Timeline.Share(_time, 0.0, CameraDone) : 1f;

        /// <summary>Gets how far the camera step is, 0 to 1 with a soft start and end.</summary>
        public float Camera01 => Active ? Timeline.Ease(Timeline.Share(_time, 0.0, CameraDone)) : 0f;

        /// <summary>Gets whether the buttons of the panel work.</summary>
        public bool ButtonsLive => Active && _time + 1e-4 >= Buttons;

        /// <summary>Starts the knock-out.</summary>
        /// <param name="runner">The runner at the hit.</param>
        /// <param name="cause">World point of the danger; the runner is thrown away from it.</param>
        public void Begin(in RunnerState runner, V3 cause)
        {
            _yaw = runner.Yaw;
            _time = 0.0;
            Active = true;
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
            float push = Math.Max(0f, BesideCause - away);
            _from = new V3(runner.Feet.X + push * _awayX, runner.Feet.Y, runner.Feet.Z + push * _awayZ);
        }

        /// <summary>Ends it, when the panel closes.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves the runner by one fixed step of the tumble.</summary>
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
            float t = Tumble01;
            float x = _from.X + _awayX * ThrowLength * t;
            float z = _from.Z + _awayZ * ThrowLength * t;
            float vx = _awayX;
            float vz = _awayZ;
            course.PushOut(ref x, ref z, ref vx, ref vz, _from.Y, CourseMap.RunnerRadius);
            float ground = course.TryGround(x, z, out GroundHit hit) ? hit.Y : _from.Y;
            float height = Math.Max(0f, _from.Y - ground) * (1f - t) + 4f * ThrowHeight * t * (1f - t);
            runner.Script(new V3(x, ground + height, z), _yaw, RunnerMode.KnockedOut, dt);
            TimelineEvents events = Timeline.Passed(before, _time, Hold) ? TimelineEvents.Tumble : TimelineEvents.None;
            events |= Timeline.Passed(before, _time, Panel) ? TimelineEvents.PanelDue : TimelineEvents.None;
            events |= Timeline.Passed(before, _time, Buttons) ? TimelineEvents.ButtonsLive : TimelineEvents.None;
            return events;
        }
    }
}
