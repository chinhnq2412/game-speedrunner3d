using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Back in the hall after a knock-out, counted from the tap: cut at 0.12, drop into a snow drift to 0.30, hidden to 0.45, hop
    /// onto the spawn key to 0.75, control at 0.75, the snow is shaken off to 1.35. With Less motion or Calm camera Tavi stands on
    /// the spawn key at once and control returns at 0.12. The free return of the Safety bar plays the same at the start of a zone, but
    /// there control always returns at 0.75, because the run goes on meanwhile. UI_DESIGN.md section 7.
    /// </summary>
    public sealed class ArrivalTimeline
    {
        /// <summary>Moments in seconds: cut, end of the drop, start of the hop, control, end of the shake.</summary>
        public const float Cut = 0.12f, Dropped = 0.3f, Hop = 0.45f, Control = 0.75f, Shaken = 1.35f;

        /// <summary>Seconds the snow cap needs to fade when Tavi arrives without a drop.</summary>
        public const float CapFade = 0.6f;

        private const float DropHeight = 1.5f;
        private const float DriftHeight = 0.6f;
        private const float HopHeight = 0.7f;
        private const float DriftOffset = 2f;

        private V3 _spawn;
        private V3 _drift;
        private float _yaw;
        private double _time;
        private float _control;
        private bool _still;
        private bool _inRun;
        private bool _given;

        /// <summary>Gets whether the arrival runs, the shake included.</summary>
        public bool Active { get; private set; }

        /// <summary>Gets the seconds since the tap.</summary>
        public float Elapsed => (float)_time;

        /// <summary>Gets whether only the fin and the scarf show.</summary>
        public bool Hidden => Active && !_still && _time >= Dropped && _time < Hop;

        /// <summary>Gets whether the drift lies on its key.</summary>
        public bool DriftShown => Active && !_still && _time >= Cut && _time < Hop;

        /// <summary>Gets the share of the camera step that is left: 1 from the cut, eased to 0 at the end of the shake.</summary>
        public float Camera01 => Active && !_still ? 1f - Timeline.Ease(Timeline.Share(_time, Control, Shaken)) : 0f;

        /// <summary>Gets how much of the shake is still to come, 1 to 0; 0 before control returns.</summary>
        public float Shake01 => Active && !_still && _time >= Control ? 1f - Timeline.Share(_time, Control, Shaken) : 0f;

        /// <summary>Gets the opacity of the snow cap that takes the place of the drop.</summary>
        public float Cap01 => Active && _still && _time >= Cut ? 1f - Timeline.Share(_time, Cut, Cut + CapFade) : 0f;

        /// <summary>Gets the world point of the drift.</summary>
        public V3 Drift => _drift;

        /// <summary>Gives the key of the drift: the one to the left of the spawn key, seen by a runner who faces the way he will run.</summary>
        /// <param name="spawn">World point of the spawn key.</param>
        /// <param name="yaw">Heading at the spawn, degrees.</param>
        /// <returns>World point. No co-player may stand there.</returns>
        public static V3 DriftOf(V3 spawn, float yaw)
        {
            double angle = yaw * Math.PI / 180.0;
            return new V3(spawn.X - DriftOffset * (float)Math.Cos(angle), spawn.Y, spawn.Z + DriftOffset * (float)Math.Sin(angle));
        }

        /// <summary>Starts at the tap.</summary>
        /// <param name="spawn">World point of the spawn key.</param>
        /// <param name="yaw">Heading at the spawn, degrees.</param>
        /// <param name="still">True with Less motion or Calm camera.</param>
        /// <param name="inRun">
        /// The run goes on meanwhile. Then control returns as late with that setting as without it: no setting may make a run shorter.
        /// </param>
        public void Begin(V3 spawn, float yaw, bool still, bool inRun = false)
        {
            _spawn = spawn;
            _yaw = yaw;
            _still = still;
            _inRun = inRun;
            _control = still && !inRun ? Cut : Control;
            _drift = DriftOf(spawn, yaw);
            _time = 0.0;
            _given = false;
            Active = true;
        }

        /// <summary>Ends it at once: whoever is hit again has no snow left to shake off.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves Tavi by one fixed step and gives control back. The shake goes on while Tavi may already run.</summary>
        /// <param name="runner">Tavi.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <returns>What happened in this step.</returns>
        public TimelineEvents Drive(RunnerMotion runner, float dt)
        {
            if (!Active)
            {
                return TimelineEvents.None;
            }

            double before = _time;
            _time += dt;
            TimelineEvents events = Timeline.Passed(before, _time, Cut) ? TimelineEvents.Cut : TimelineEvents.None;
            if (!_still)
            {
                events |= Timeline.Passed(before, _time, Dropped) ? TimelineEvents.Poof : TimelineEvents.None;
                events |= Timeline.Passed(before, _time, Hop) ? TimelineEvents.Burst : TimelineEvents.None;
            }

            if (Timeline.Passed(before, _time, _control))
            {
                runner.Place(_spawn, _yaw);
                _given = true;
                events |= TimelineEvents.ControlBack | (_still ? TimelineEvents.None : TimelineEvents.Lands);
            }
            else if (!_given && _time >= Cut)
            {
                V3 feet = _still ? _spawn : Feet();
                if (_inRun && (events & TimelineEvents.Cut) != 0)
                {
                    // The dangers and the crew go on around him: the way from the place of the hit must not look like speed to them.
                    runner.Place(feet, _yaw);
                }

                runner.Script(feet, _yaw, RunnerMode.Scripted, dt);
            }

            if (Timeline.Passed(before, _time, _still ? Math.Max(_control, Cut + CapFade) : Shaken))
            {
                Active = false;
                events |= TimelineEvents.Done;
            }

            return events;
        }

        private V3 Feet()
        {
            if (_time < Hop)
            {
                float t = Timeline.Share(_time, Cut, Dropped);
                return new V3(_drift.X, _drift.Y + (DriftHeight + DropHeight) * (1f - t * t), _drift.Z);
            }

            float hop = Timeline.Share(_time, Hop, Control);
            float y = _drift.Y + (_spawn.Y - _drift.Y) * hop + 4f * HopHeight * hop * (1f - hop);
            return new V3(_drift.X + (_spawn.X - _drift.X) * hop, y, _drift.Z + (_spawn.Z - _drift.Z) * hop);
        }
    }
}
