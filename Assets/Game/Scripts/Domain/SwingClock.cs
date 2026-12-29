using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The bolsters that swing across a road. LEVEL_DESIGN.md 4.8, GDD.md 7. They swing from the restart on, wherever Tavi is, so that their
    /// beat can be read from far away; in a zone with beacons from the moment in which he leaves the one before them. All of a group swing as
    /// one, and each group a little later than the one before it. While they cross the road
    /// nobody gets through their group. The pad itself hits, not the whole stretch, and it sweeps a runner off the road to the side to which
    /// it goes.
    /// </summary>
    /// <remarks>
    /// Their way across the road is a sine of the time, not their angle: with that the design's 9.6 m to the side and 4.2 m from the middle give
    /// its 0.6 s. With a sine of the angle they would be 0.53 s.
    /// </remarks>
    public sealed class SwingClock : DangerClock
    {
        /// <summary>Metres before a group from which on its warning is meant for a runner: about as far as he comes while it warns.</summary>
        public const float ThreatWithin = 16f;

        // A step that ends this near to a change belongs to what follows.
        private const double Tolerance = 1e-4;

        // Metres beside a runner from which a bolster throws him.
        private const float Inside = 1f;

        private const double ToRadians = Math.PI / 180.0;

        private readonly SwingData _swing;
        private readonly AreaId _zone;
        private double _time;

        private bool _runs;

        /// <summary>Creates the clock.</summary>
        /// <param name="yard">Data of a zone with bolsters.</param>
        /// <param name="course">The course with that zone on it.</param>
        public SwingClock(AreaData yard, CourseMap course)
            : base(yard, course)
        {
            _swing = yard.swing != null && yard.swing.groups != null && yard.swing.groups.Length > 0
                ? yard.swing
                : throw new ArgumentException("the zone has no bolsters", nameof(yard));
            _zone = Road.Zone(Zone);
            Settle(_swing.groups[0].from, _swing.groups[_swing.groups.Length - 1].to, zone => zone.swing != null && zone.swing.groups != null && zone.swing.groups.Length > 0);
            Restart();
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.Swing;

        /// <summary>Gets the seconds since they began to swing, at the last restart or as Tavi left the beacon, in the bolsters' own time: fewer than Tavi's with calm dangers.</summary>
        public double Time => _time;

        /// <summary>Gives the seconds of a crossing, in which nobody gets through a group.</summary>
        /// <param name="swing">The bolsters of the zone.</param>
        /// <returns>Seconds, to the millisecond.</returns>
        public static double BlockedSeconds(SwingData swing)
        {
            return Math.Round(Exact(swing.period) / Math.PI * Math.Asin(swing.half / ReachOf(swing)), 3);
        }

        /// <summary>Gives the seconds between two crossings, in which the way through a group is open.</summary>
        /// <param name="swing">The bolsters of the zone.</param>
        /// <returns>Seconds.</returns>
        public static double OpenSeconds(SwingData swing)
        {
            return (Exact(swing.period) * 0.5) - BlockedSeconds(swing);
        }

        /// <summary>Gives the group over a place. A swept stretch begins on its first metre and ends just before its last one.</summary>
        /// <param name="swing">The bolsters of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the group from 0, -1 where no bolster comes.</returns>
        public static int GroupAt(SwingData swing, float m)
        {
            for (int i = 0; i < swing.groups.Length; i++)
            {
                if (m >= swing.groups[i].from && m < swing.groups[i].to)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Gives the next group that begins behind a place.</summary>
        /// <param name="swing">The bolsters of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the group from 0, -1 behind the start of the last one.</returns>
        public static int NextGroup(SwingData swing, float m)
        {
            for (int i = 0; i < swing.groups.Length; i++)
            {
                if (swing.groups[i].from > m)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>
        /// Tells what a group does at a time, and where its bolsters are. Everybody who looks at one asks here: the picture, its shadow, the
        /// lamps, the crew and the rules.
        /// </summary>
        /// <param name="swing">The bolsters of the zone.</param>
        /// <param name="time">Seconds since the start, <see cref="Time"/>.</param>
        /// <param name="group">Index of the group from 0.</param>
        /// <returns>The phase.</returns>
        public static SwingPhase PhaseOf(SwingData swing, double time, int group)
        {
            double period = Exact(swing.period);
            double beat = period * 0.5;
            double blocked = BlockedSeconds(swing);
            double open = beat - blocked;
            double sinceFirst = time - Exact(swing.first) - (Exact(swing.lag) * group);
            double since = sinceFirst % beat;
            since = since < 0.0 ? since + beat : since;
            since = since > beat - Tolerance ? 0.0 : since;
            bool passable = since < open - Tolerance;

            // The first crossing goes to the right, off to the open sky. Its middle lies half a crossing before the way opens.
            double reach = ReachOf(swing);
            double turn = 2.0 * Math.PI / period;
            double at = turn * ((sinceFirst + (blocked * 0.5)) % period);
            double u = -reach * Math.Sin(at);
            double speed = -reach * turn * Math.Cos(at);
            double down = Math.Sqrt(((double)swing.arm * swing.arm) - (u * u));
            return new SwingPhase
            {
                Blocked = !passable,
                Warns = passable && open - since <= Exact(swing.warn) + Tolerance,
                OpensIn = passable ? 0f : (float)(beat - since),
                ClosesIn = passable ? (float)(open - since) : 0f,
                OpenFor = passable ? (float)since : 0f,
                Angle = (float)(Math.Asin(u / swing.arm) / ToRadians),
                Turn = (float)(speed / down / ToRadians),
                U = (float)u,
                Height = (float)(swing.pivot - down),
                Speed = (float)speed
            };
        }

        /// <summary>Tells what a group does in this step.</summary>
        /// <param name="group">Index of the group from 0.</param>
        /// <returns>The phase.</returns>
        public SwingPhase PhaseOf(int group)
        {
            return PhaseOf(_swing, _time, group);
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _time = 0.0;
            _runs = !HasBeacons;
        }

        /// <summary>The bolsters swing already as he comes, and he sees them: they go on from where they are.</summary>
        /// <inheritdoc/>
        public override void TakeCalm()
        {
            TakePace();
        }

        /// <summary>The bolsters are a machine: like the presses they go on while Tavi is knocked out. They wait for him at a beacon only.</summary>
        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            Follow(tavi);
            if (_runs)
            {
                _time += (double)dt * Pace;
            }
            else
            {
                _runs = Starts(tavi);
            }
        }

        /// <summary>
        /// Whomever a pad touches while it crosses the road. It clears the deck by less than a runner is high, so nobody passes below it, and its
        /// top is as high as a full jump. Who has left the road falls, whatever flies past him.
        /// </summary>
        /// <param name="runner">Tavi or a co-player, after this step's move.</param>
        /// <returns>True when it sweeps him off.</returns>
        public override bool Hits(in RunnerState runner)
        {
            int group = runner.Area == _zone ? GroupAt(_swing, runner.M) : -1;
            if (group < 0 || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted || runner.Mode == RunnerMode.Fallen)
            {
                return false;
            }

            SwingPhase phase = PhaseOf(group);
            return phase.Blocked && Touches(_swing.groups[group], phase, runner) && Course.TryGround(runner.Feet.X, runner.Feet.Z, out _);
        }

        /// <summary>A bolster takes him along to the side to which it goes, wherever its pad has touched him.</summary>
        /// <param name="runner">A runner that is hit in this step.</param>
        /// <returns>World point beside him, on the side from which it comes.</returns>
        public override V3 CauseOf(in RunnerState runner)
        {
            float speed = PhaseOf(Math.Max(0, GroupAt(_swing, runner.M))).Speed;
            return Course.ToWorld(_zone, runner.M, speed > 0f ? runner.U - Inside : runner.U + Inside);
        }

        /// <summary>
        /// Gives the pad that comes to a runner next: of the group in which he is, or of the next one close before him. It counts from the
        /// warning until the way is open again.
        /// </summary>
        /// <param name="runner">Tavi after this step's move.</param>
        /// <param name="at">World point of the lower edge of that pad.</param>
        /// <returns>False while the way is open for longer, and where no bolster comes to him.</returns>
        public bool TryThreat(in RunnerState runner, out V3 at)
        {
            at = default;
            if (runner.Area != _zone || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted || runner.Mode == RunnerMode.Fallen)
            {
                return false;
            }

            int group = GroupAt(_swing, runner.M);
            group = group < 0 ? NextGroup(_swing, runner.M) : group;
            if (group < 0 || _swing.groups[group].from - runner.M > ThreatWithin)
            {
                return false;
            }

            SwingPhase phase = PhaseOf(group);
            if (!phase.Warns && !phase.Blocked)
            {
                return false;
            }

            float nearest = float.MaxValue;
            foreach (float m in _swing.groups[group].bolsters)
            {
                nearest = Math.Abs(m - runner.M) < Math.Abs(nearest - runner.M) ? m : nearest;
            }

            at = Course.ToWorld(_zone, nearest, phase.U);
            at = new V3(at.X, at.Y + phase.Height - (_swing.thick * 0.5f), at.Z);
            return true;
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            view.SwingTime = Speaks ? _time : view.SwingTime;
            view.Pace = Pace;
        }

        // Numbers as they are written in the data, see PressClock.
        private static double Exact(float value)
        {
            return Math.Round((double)value, 5);
        }

        // Metres to which the middle of a bolster swings out on each side.
        internal static double ReachOf(SwingData swing)
        {
            return swing.arm * Math.Sin(swing.degrees * ToRadians);
        }

        // A pad is a roll that lies along the road, with flat ends; a runner is a capsule that stands on his feet.
        private bool Touches(SwingGroupData group, in SwingPhase phase, in RunnerState runner)
        {
            const float Radius = CourseMap.RunnerRadius;
            float along = float.MaxValue;
            foreach (float m in group.bolsters)
            {
                along = Math.Min(along, Math.Abs(runner.M - m) - (_swing.length * 0.5f));
            }

            float feet = runner.Feet.Y - Course.ToWorld(_zone, runner.M, runner.U).Y;
            float up = Math.Max(0f, Math.Max(feet + Radius - phase.Height, phase.Height - (feet + PressClock.Felt - Radius)));
            float across = runner.U - phase.U;
            float beside = Math.Max(0f, (float)Math.Sqrt((across * across) + (up * up)) - (_swing.thick * 0.5f));
            along = Math.Max(0f, along);
            return (along * along) + (beside * beside) < Radius * Radius;
        }
    }
}
