using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What happened in one step of a timeline.</summary>
    [Flags]
    public enum TimelineEvents
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>The runner dropped into the powder or into the drift.</summary>
        Poof = 1,

        /// <summary>The mound or the drift bursts and throws the runner out.</summary>
        Burst = 2,

        /// <summary>The runner stands on the key.</summary>
        Lands = 4,

        /// <summary>The stick works again.</summary>
        ControlBack = 8,

        /// <summary>The picture cuts to the hall.</summary>
        Cut = 16,

        /// <summary>The tumble of a knock-out starts.</summary>
        Tumble = 32,

        /// <summary>The result panel is due.</summary>
        PanelDue = 64,

        /// <summary>The buttons of the panel work.</summary>
        ButtonsLive = 128,

        /// <summary>The timeline is over.</summary>
        Done = 256
    }

    /// <summary>
    /// A fall in zone 1, counted from the moment the runner lands in the powder: 0 poof, 0.3 sunk to the waist, 0.6 a mound throws
    /// it up, 1.4 it lands on the return key, 1.5 control. The same class moves Tavi and the co-players. UI_DESIGN.md section 7.
    /// </summary>
    public sealed class ReturnTimeline
    {
        /// <summary>Moments in seconds: sunk to the waist, thrown out, landed.</summary>
        public const float Sunk = 0.3f, Burst = 0.6f, Lands = 1.4f;

        private const float SinkDepth = 0.9f;
        private const float ArcHeight = 4f;
        private const float RiseShare = 0.32f;

        private readonly float _control;
        private V3 _from;
        private V3 _to;
        private float _yaw;
        private double _time;

        /// <summary>Creates the timeline.</summary>
        /// <param name="controlAt">Seconds from the powder to control again, returnTime of the area file.</param>
        public ReturnTimeline(float controlAt)
        {
            _control = controlAt;
        }

        /// <summary>Gets whether a return is running.</summary>
        public bool Active { get; private set; }

        /// <summary>Gets the seconds since the runner landed in the powder.</summary>
        public float Elapsed => (float)_time;

        /// <summary>Gets the point where the runner will stand again.</summary>
        public V3 Target => _to;

        /// <summary>Gets how high the mound over the runner is, 0 to 1.</summary>
        public float Mound01 => Active && _time > Sunk && _time < Burst ? (float)((_time - Sunk) / (Burst - Sunk)) : 0f;

        /// <summary>Tells whether a runner that fell has reached the powder.</summary>
        /// <param name="runner">The runner.</param>
        /// <param name="deckY">Height of the deck.</param>
        /// <param name="basinDepth">Depth of the powder under it.</param>
        /// <returns>True when the return may begin.</returns>
        public static bool InPowder(in RunnerState runner, float deckY, float basinDepth)
        {
            return runner.Mode == RunnerMode.Fallen && runner.Feet.Y <= deckY - basinDepth;
        }

        /// <summary>Starts the return.</summary>
        /// <param name="from">Point where the runner touches the powder.</param>
        /// <param name="to">Point where it stands again.</param>
        /// <param name="yaw">Heading on the key, degrees.</param>
        public void Begin(V3 from, V3 to, float yaw)
        {
            _from = from;
            _to = to;
            _yaw = yaw;
            _time = 0.0;
            Active = true;
        }

        /// <summary>Stops without giving the runner back, for a run that ends.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves the runner by one fixed step of the script and gives it back at the end.</summary>
        /// <param name="runner">The runner.</param>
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
            TimelineEvents events = before <= 0.0 ? TimelineEvents.Poof : TimelineEvents.None;
            events |= Timeline.Passed(before, _time, Burst) ? TimelineEvents.Burst : TimelineEvents.None;
            events |= Timeline.Passed(before, _time, Lands) ? TimelineEvents.Lands : TimelineEvents.None;
            if (Timeline.Passed(before, _time, _control))
            {
                runner.Place(_to, _yaw);
                Active = false;
                return events | TimelineEvents.ControlBack | TimelineEvents.Done;
            }

            runner.Script(Feet(), _yaw, RunnerMode.Scripted, dt);
            return events;
        }

        private V3 Feet()
        {
            if (_time < Burst)
            {
                float sunk = SinkDepth * Timeline.Ease(Timeline.Share(_time, 0.0, Sunk));
                return new V3(_from.X, _from.Y - sunk, _from.Z);
            }

            // Straight up out of the gap first, then over the edge, so the arc never cuts the corner of the island.
            float t = Timeline.Share(_time, Burst, Lands);
            float across = Timeline.Ease(Math.Max(0f, (t - RiseShare) / (1f - RiseShare)));
            float low = _from.Y - SinkDepth;
            float y = low + (_to.Y - low) * t + 4f * ArcHeight * t * (1f - t);
            return new V3(_from.X + (_to.X - _from.X) * across, t >= 1f ? _to.Y : y, _from.Z + (_to.Z - _from.Z) * across);
        }
    }
}
