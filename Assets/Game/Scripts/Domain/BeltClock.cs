using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The belts of a road. LEVEL_DESIGN.md 4.6, GDD.md 7. Three lie side by side in each block: one carries a runner on, two carry him back,
    /// and which one helps changes for all blocks at the same moments. The clock begins as Tavi first stands on a belt. A belt never knocks
    /// anybody out; the roller at the entry of a block does.
    /// </summary>
    public sealed class BeltClock : DangerClock
    {
        /// <summary>Metres from the middle of the slot within which a runner touches the roller.</summary>
        public const float Reach = 0.7f;

        // How much lower than its top it is felt: who grazes it has jumped over it.
        private const float Graze = 0.15f;

        // The hit comes from a point so far behind that: also from before somebody whom a belt has carried back onto the roller.
        private const float BehindRoller = 0.5f;

        // Metres before the slot at which somebody comes to a stop whom the roller has thrown back.
        private const float RollsTo = 2f;

        // A step that ends this near to a change belongs to what follows.
        private const double Tolerance = 1e-4;

        private readonly BeltData _belts;
        private readonly BeltRoad _road;
        private readonly AreaId _zone;
        private readonly double[][] _way;
        private double _time;

        /// <summary>Creates the clock.</summary>
        /// <param name="town">Data of a zone with belts.</param>
        /// <param name="course">The course with that zone on it.</param>
        public BeltClock(AreaData town, ICourse course)
            : base(town, course)
        {
            _road = new BeltRoad(town);
            _belts = _road.Belts;
            _zone = Road.Zone(Zone);
            _way = new double[_belts.blocks.Length][];
            for (int i = 0; i < _way.Length; i++)
            {
                _way[i] = new double[_road.LanesOf(i)];
            }

            BeltBlockData last = _belts.blocks[_belts.blocks.Length - 1];
            Settle(_belts.blocks[0].m, last.m + last.length, zone => zone.belts != null && zone.belts.blocks != null && zone.belts.blocks.Length > 0);
            Restart();
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.Roller;

        /// <inheritdoc/>
        public override bool BeginsAnew => true;

        /// <summary>Gets whether Tavi has stood on a belt and the helpers change.</summary>
        public bool Started { get; private set; }

        /// <summary>Gets the seconds since then in the belts' own time: fewer than his with calm dangers.</summary>
        public double Time => _time;

        /// <summary>Gives the block whose slot or belts are at a place.</summary>
        /// <param name="belts">The belts of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the block from 0, -1 in a rest.</returns>
        public static int BlockAt(BeltData belts, float m)
        {
            for (int i = 0; i < belts.blocks.Length; i++)
            {
                if (m >= belts.blocks[i].m && m < belts.blocks[i].m + belts.blocks[i].length)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Gives the next block that begins behind a place.</summary>
        /// <param name="belts">The belts of the zone.</param>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the block from 0, -1 behind the start of the last one.</returns>
        public static int NextBlock(BeltData belts, float m)
        {
            for (int i = 0; i < belts.blocks.Length; i++)
            {
                if (belts.blocks[i].m > m)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Tells what a block does at a time. Everybody who looks at a belt asks here: the picture, the crew and the rules.</summary>
        /// <param name="belts">The belts of the zone.</param>
        /// <param name="time">Seconds since the start, <see cref="Time"/>.</param>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>The phase.</returns>
        public static BeltPhase PhaseOf(BeltData belts, double time, int block)
        {
            int[] order = belts.blocks[block].order;
            double period = Exact(belts.period);
            long now = (long)Math.Floor((time + Tolerance) / period);
            float left = (float)Math.Max(0.0, ((now + 1) * period) - time);
            int helps = order[(int)(now % order.Length)];
            int next = order[(int)((now + 1) % order.Length)];
            return new BeltPhase { Helps = helps, Next = next, ChangesIn = left, Warns = next != helps && left <= Exact(belts.warn) + Tolerance };
        }

        /// <summary>Gives the middle of a lane.</summary>
        /// <param name="lane">Number from 1 on the left.</param>
        /// <param name="width">Width of the road.</param>
        /// <param name="lanes">Number of lanes.</param>
        /// <returns>Metres from the middle of the road, plus on the left.</returns>
        public static float MiddleOf(int lane, float width, int lanes)
        {
            return (width * 0.5f) - ((lane - 0.5f) * width / lanes);
        }

        /// <summary>Tells what a block does in this step.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>The phase. Before the clock began all blocks stand as at its start.</returns>
        public BeltPhase PhaseOf(int block)
        {
            return PhaseOf(_belts, _time, block);
        }

        /// <summary>Gives how far a belt has gone since the last restart. The belts run before the clock begins, too.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="lane">Lane, counted from 1 on the left.</param>
        /// <returns>Metres, plus along the road.</returns>
        public double WayOf(int block, int lane)
        {
            return _way[block][lane - 1];
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _time = 0.0;
            Started = false;
            foreach (double[] lanes in _way)
            {
                Array.Clear(lanes, 0, lanes.Length);
            }
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            Follow(tavi);
            if (!Started)
            {
                Started = tavi.Grounded && tavi.Area == _zone && _road.BlockUnder(tavi.M) >= 0;
            }
            else
            {
                _time += (double)dt * Pace;
            }

            // The way of this step, with the speeds that carry the runners in it.
            for (int block = 0; block < _way.Length; block++)
            {
                int helps = PhaseOf(block).Helps;
                for (int lane = 1; lane <= _way[block].Length; lane++)
                {
                    _way[block][lane - 1] += (double)SpeedOf(lane == helps) * dt;
                }
            }
        }

        /// <inheritdoc/>
        public override void Ride(in RunnerState runner, out float vx, out float vz)
        {
            vx = 0f;
            vz = runner.Area == _zone ? _road.SpeedAt(runner.M, runner.U, _time) * Pace : 0f;
        }

        /// <summary>The roller at the entry of a block, for whoever is not above it.</summary>
        /// <param name="runner">Tavi or a co-player, after this step's move.</param>
        /// <returns>True when he touches it.</returns>
        public override bool Hits(in RunnerState runner)
        {
            if (runner.Area != _zone || runner.Mode == RunnerMode.KnockedOut || runner.Mode == RunnerMode.Scripted)
            {
                return false;
            }

            int block = BlockAt(_belts, runner.M);
            float above = runner.Feet.Y - Course.ToWorld(_zone, runner.M, runner.U).Y;
            return block >= 0 && Math.Abs(runner.M - _road.RollerM(block)) < Reach && above < _belts.roller - Graze;
        }

        /// <summary>The roller throws him back to where he came from.</summary>
        /// <param name="runner">A runner that is hit in this step.</param>
        /// <returns>World point behind the roller, before him.</returns>
        public override V3 CauseOf(in RunnerState runner)
        {
            return Course.ToWorld(_zone, _road.RollerM(Math.Max(0, BlockAt(_belts, runner.M))) + Reach + BehindRoller, runner.U);
        }

        /// <summary>Gives how far the roller throws somebody back: over the lip of its slot, into the rest or onto the apron before it.</summary>
        /// <param name="belts">The belts of the zone.</param>
        /// <param name="m">Where he is hit, along the zone.</param>
        /// <returns>Metres, 0 where there is no roller.</returns>
        public static float ThrowsBack(BeltData belts, float m)
        {
            int block = BlockAt(belts, m);
            return block < 0 ? 0f : m - belts.blocks[block].m + RollsTo;
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            view.BeltTime = Speaks ? _time : view.BeltTime;
            view.Pace = Pace;
        }

        // Seconds as they are written in the data, see PressClock.
        private static double Exact(float seconds)
        {
            return Math.Round((double)seconds, 5);
        }

        // Calm belts run more slowly and for longer: what a runner gains or loses in a period stays the same.
        private float SpeedOf(bool helps)
        {
            return (helps ? _belts.forward : -_belts.back) * Pace;
        }
    }
}
