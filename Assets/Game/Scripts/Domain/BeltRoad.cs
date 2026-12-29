using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The belts of a zone as somebody meets them who runs over them: their lanes, and how fast the ground of a place moves at a time.
    /// <see cref="BeltClock"/> carries the runners with it, and the heads of the crew look ahead with it.
    /// </summary>
    public sealed class BeltRoad
    {
        // For each block, read once: the crew asks for them thousands of times in a step.
        private readonly float[] _width, _roller, _end;
        private readonly int[] _lanes;

        // For each block where one lane ends and the next one on the right begins.
        private readonly float[][] _seams;

        /// <summary>Reads the belts.</summary>
        /// <param name="zone">Data of a zone with belts.</param>
        public BeltRoad(AreaData zone)
        {
            Belts = zone?.belts ?? throw new ArgumentException("the zone has no belts", nameof(zone));
            _width = new float[Belts.blocks.Length];
            _lanes = new int[Belts.blocks.Length];
            _seams = new float[Belts.blocks.Length][];
            _roller = new float[Belts.blocks.Length];
            _end = new float[Belts.blocks.Length];
            for (int i = 0; i < _lanes.Length; i++)
            {
                float from = Belts.blocks[i].m;
                PartData part = Array.Find(zone.parts, p => p.lanes > 0 && p.m[0] <= from && p.m[1] > from)
                    ?? throw new ArgumentException("no lanes under the belts of block " + (i + 1), nameof(zone));
                _lanes[i] = part.lanes;
                _width[i] = part.width;
                _seams[i] = new float[part.lanes - 1];
                for (int lane = 1; lane < part.lanes; lane++)
                {
                    _seams[i][lane - 1] = (part.width * 0.5f) - (part.width * lane / part.lanes);
                }

                _roller[i] = from + (Belts.slot * 0.5f);
                _end[i] = from + Belts.blocks[i].length;
            }
        }

        /// <summary>Gets the data.</summary>
        public BeltData Belts { get; }

        /// <summary>Reads the belts of every zone of a course.</summary>
        /// <param name="course">The course.</param>
        /// <returns>One place for each number of a zone, null where there are no belts.</returns>
        public static BeltRoad[] Of(CourseMap course)
        {
            var roads = new BeltRoad[Road.ZoneCount + 1];
            for (int zone = 1; zone < roads.Length; zone++)
            {
                AreaData data = course.Data(Road.Zone(zone));
                roads[zone] = data?.belts != null ? new BeltRoad(data) : null;
            }

            return roads;
        }

        /// <summary>Gives the block that somebody is on, or the next one from a rest.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the block from 0; -1 behind the last one.</returns>
        public int BlockFrom(float m)
        {
            int block = 0;
            while (block < _end.Length && _end[block] <= m)
            {
                block++;
            }

            return block < _end.Length ? block : -1;
        }

        /// <summary>Gives the next roller before somebody.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of its block from 0; -1 behind the last one.</returns>
        public int RollerFrom(float m)
        {
            int block = 0;
            while (block < _roller.Length && _roller[block] <= m)
            {
                block++;
            }

            return block < _roller.Length ? block : -1;
        }

        /// <summary>Gives the number of lanes of a block.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>The number.</returns>
        public int LanesOf(int block)
        {
            return _lanes[block];
        }

        /// <summary>Gives the lane of a block at a place across the road.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="u">Metres from the middle, plus on the left.</param>
        /// <returns>Number from 1 on the left.</returns>
        public int LaneAt(int block, float u)
        {
            float[] seams = _seams[block];
            int lane = 0;
            while (lane < seams.Length && u <= seams[lane])
            {
                lane++;
            }

            return lane + 1;
        }

        /// <summary>Gives the middle of a lane of a block.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <param name="lane">Number from 1 on the left.</param>
        /// <returns>Metres from the middle of the road, plus on the left.</returns>
        public float MiddleOf(int block, int lane)
        {
            return BeltClock.MiddleOf(lane, _width[block], _lanes[block]);
        }

        /// <summary>Gives the middle of the slot of a block, where its roller turns.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>Metres along the zone.</returns>
        public float RollerM(int block)
        {
            return _roller[block];
        }

        /// <summary>Gives where the belts of a block begin, behind its slot.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>Metres along the zone.</returns>
        public float BeltsFrom(int block)
        {
            return Belts.blocks[block].m + Belts.slot;
        }

        /// <summary>Gives where a block ends.</summary>
        /// <param name="block">Index of the block from 0.</param>
        /// <returns>Metres along the zone.</returns>
        public float EndOf(int block)
        {
            return _end[block];
        }

        /// <summary>
        /// Gives the block on whose belts a place lies. A belt carries up to where the roller is felt: who is carried back never comes to rest
        /// on the lip between the two.
        /// </summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index of the block from 0; -1 in a rest and in a slot.</returns>
        public int BlockUnder(float m)
        {
            int block = BlockFrom(m);
            return block >= 0 && m >= _roller[block] + BeltClock.Reach ? block : -1;
        }

        /// <summary>Gives how fast the ground moves that somebody stands on.</summary>
        /// <param name="m">Along the zone.</param>
        /// <param name="u">Metres from the middle, plus on the left.</param>
        /// <param name="time">Seconds since the belts began to change, in their own time.</param>
        /// <returns>Metres in a second of the belts, plus along the road; 0 beside the belts.</returns>
        public float SpeedAt(float m, float u, double time)
        {
            int block = BlockUnder(m);
            return block < 0 ? 0f : LaneAt(block, u) == BeltClock.PhaseOf(Belts, time, block).Helps ? Belts.forward : -Belts.back;
        }
    }
}
