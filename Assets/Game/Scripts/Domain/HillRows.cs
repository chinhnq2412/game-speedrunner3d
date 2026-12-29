using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The rows of tyres on a hill as a runner sees them: read from the bands on the floor, which show the lane and the time of
    /// every tyre, and rolled on in the head for some seconds. A band tells everything a player can see too, and nothing more.
    /// </summary>
    internal sealed class HillRows
    {
        private const int Most = 10;

        // The upright body of a runner leans towards the tyre above it, so it is touched this much earlier than its feet.
        private const float Lean = 0.3f;

        // While the grabber pulls a tyre up, and while one drops out of the launcher, its place counts as taken.
        private const float LiftWay = 4.5f;

        // Metres for every second ahead: a runner does not count on getting past the launcher at the last moment. Without this one in two
        // thousand set off for the crest, came a step too late and stood right below a tyre, with no time left for another lane.
        private const float Doubt = 6f;
        private const float SameRow = 1f;
        private const float Turned = 0.5f;

        private readonly AreaData _hill;
        private readonly AreaId _area;
        private readonly float[] _m = new float[Most];
        private readonly int[] _lanes = new int[Most];
        private readonly int[] _middle = new int[Most];
        private readonly bool _readsStanding;
        private readonly float _along;
        private readonly float _side;

        /// <summary>Creates the reader of Tumble Hill.</summary>
        /// <param name="hill">Data of zone 3.</param>
        public HillRows(AreaData hill)
            : this(hill, AreaId.Zone3, false)
        {
        }

        /// <summary>Creates the reader of any hill.</summary>
        /// <param name="hill">Data of the hill, with its lanes.</param>
        /// <param name="area">Its zone.</param>
        /// <param name="readsStanding">Whether it also reads the tyres that lie on the hill before Tavi starts them, which have no bands yet.</param>
        public HillRows(AreaData hill, AreaId area, bool readsStanding)
        {
            _area = area;
            _readsStanding = readsStanding;
            _hill = hill ?? throw new ArgumentNullException(nameof(hill));
            _along = hill.tyres.diameter * 0.5f + CourseMap.RunnerRadius + Lean;
            _side = hill.lanes.width * 0.5f;
            Speed = hill.tyres.speed;
        }

        /// <summary>Gets the number of rows on the ramp and in the launcher.</summary>
        public int Count { get; private set; }

        /// <summary>Gets how near a tyre has to be along the road to touch a runner.</summary>
        public float Reach => _along;

        /// <summary>Gets the metres that the rows roll in a second of the runners: fewer with calm dangers.</summary>
        public float Speed { get; private set; }

        /// <summary>Reads the bands of this moment.</summary>
        /// <param name="danger">The dangers as everybody sees them.</param>
        public void Read(in DangerView danger)
        {
            Count = 0;
            Speed = _hill.tyres.speed * DangerClock.PaceOf(danger);
            for (int i = 0; danger.Marks != null && i < danger.Marks.Count; i++)
            {
                MarkArea band = danger.Marks[i];
                if (band.Area != _area)
                {
                    continue;
                }

                // The two parts of a band before and behind a shelter lead to the same tyre. Its time and this speed are the tyres' own.
                float m = band.M + band.HalfM + band.TimeLeft * _hill.tyres.speed;
                int row = 0;
                while (row < Count && Math.Abs(_m[row] - m) > SameRow)
                {
                    row++;
                }

                if (row == Count)
                {
                    if (Count == Most)
                    {
                        continue;
                    }

                    _m[row] = m;
                    _lanes[row] = 0;
                    Count++;
                }

                _lanes[row] |= 1 << LaneAt(band.U);
            }

            for (int row = 0; _readsStanding && Count == row && row < _hill.tyres.startM.Length; row++)
            {
                _m[row] = _hill.tyres.startM[row];
                _lanes[row] = 0;
                foreach (char lane in _hill.tyres.loop[row % _hill.tyres.loop.Length])
                {
                    _lanes[row] |= 1 << (lane - '0');
                }

                Count++;
            }

            for (int row = 0; row < Count; row++)
            {
                _middle[row] = MiddleOf(_lanes[row]);
            }
        }

        /// <summary>Gives the lane of a place.</summary>
        /// <param name="u">Across the road.</param>
        /// <returns>Number of the lane from 1.</returns>
        public int LaneAt(float u)
        {
            int lane = (int)Math.Round((_hill.lanes.firstU - u) / _hill.lanes.width) + 1;
            return Math.Max(1, Math.Min(_hill.lanes.count, lane));
        }

        /// <summary>Gives the lowest row that a runner has not behind it, or the one above that.</summary>
        /// <param name="m">Place of the runner.</param>
        /// <param name="above">0 for the first one, 1 for the next.</param>
        /// <returns>Number of the row, -1 for none.</returns>
        public int Next(float m, int above)
        {
            float from = m - _along;
            int found = -1;
            for (int round = 0; round <= above; round++)
            {
                found = -1;
                for (int row = 0; row < Count; row++)
                {
                    if (_m[row] > from && (found < 0 || _m[row] < _m[found]))
                    {
                        found = row;
                    }
                }

                if (found < 0)
                {
                    return -1;
                }

                from = _m[found];
            }

            return found;
        }

        /// <summary>Gives where a row will be.</summary>
        /// <param name="row">Number of the row.</param>
        /// <param name="time">Seconds from now.</param>
        /// <returns>m along the road.</returns>
        public float PlaceOf(int row, float time)
        {
            return _m[row] - Speed * time;
        }

        /// <summary>Tells whether a row has a tyre in a lane, the ones that the grabber takes out included.</summary>
        /// <param name="row">Number of the row.</param>
        /// <param name="lane">Number of the lane from 1.</param>
        /// <returns>True when a tyre comes down there.</returns>
        public bool Takes(int row, int lane)
        {
            return (_lanes[row] & (1 << lane)) != 0;
        }

        /// <summary>Tells whether the tyre of a row that comes down a lane gets as far as a place, or is pulled up before it.</summary>
        /// <param name="row">Number of the row.</param>
        /// <param name="lane">Number of the lane from 1.</param>
        /// <param name="m">Along the road.</param>
        /// <returns>True when it rolls over that place.</returns>
        public bool Reaches(int row, int lane, float m)
        {
            return Takes(row, lane) && (lane == _middle[row] || m > _hill.tyres.grabM - LiftWay);
        }

        /// <summary>Gives the lane that somebody in a lane needs for a row: his own when it stays free, or the nearest free one.</summary>
        /// <param name="row">Number of the row.</param>
        /// <param name="lane">Number of his lane from 1.</param>
        /// <param name="m">Where he is along the road.</param>
        /// <param name="turns">More than 0 when he moves towards the lanes with higher numbers, less than 0 towards the others.</param>
        /// <returns>Number of the lane from 1.</returns>
        public int FreeLane(int row, int lane, float m, float turns)
        {
            int chosen = lane;
            float way = float.MaxValue;
            for (int other = 1; other <= _hill.lanes.count; other++)
            {
                // Of two that are as near he takes the one he is already moving to.
                float far = Math.Abs(other - lane) - ((other - lane) * turns > 0f ? Turned : 0f);
                if (!Reaches(row, other, m) && far < way)
                {
                    way = far;
                    chosen = other;
                }
            }

            return chosen;
        }

        /// <summary>Gives how deep a runner is in the reach of a tyre at a moment.</summary>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across the road.</param>
        /// <param name="time">Seconds from now.</param>
        /// <param name="along">Metres of room it wants along the road.</param>
        /// <param name="side">Metres of room it wants to the side.</param>
        /// <returns>0 when no tyre is that near, up to 1 where one touches the runner.</returns>
        public float Depth(float m, float u, float time, float along, float side)
        {
            float deepest = 0f;
            for (int row = 0; row < Count; row++)
            {
                float at = PlaceOf(row, time);
                if (at > _hill.tyres.spawnM)
                {
                    if (at > _hill.tyres.spawnM + LiftWay + (Doubt * time))
                    {
                        continue;
                    }

                    at = _hill.tyres.spawnM;
                }

                if (Math.Abs(at - m) > _along + along + LiftWay)
                {
                    continue;
                }

                float outer = at < _hill.tyres.grabM && at > _hill.tyres.grabM - LiftWay ? _hill.tyres.grabM : at;
                for (int lane = 1; lane <= _hill.lanes.count; lane++)
                {
                    if (!Takes(row, lane))
                    {
                        continue;
                    }

                    bool rollsOn = lane == _middle[row];
                    float tyre = rollsOn ? at : outer;
                    if (rollsOn ? tyre <= _hill.ramp.from : tyre < Math.Max(_hill.tyres.grabM, _hill.ramp.from))
                    {
                        continue;
                    }

                    float depth = Math.Min(Share(_along, along, tyre - m), Share(_side, side, HillShelter.LaneU(_hill, lane) - u));
                    deepest = Math.Max(deepest, depth);
                }
            }

            return deepest;
        }

        // 0 outside the room, 1 where the tyre touches.
        private static float Share(float reach, float room, float distance)
        {
            float over = Math.Abs(distance) - reach;
            return over <= 0f ? 1f : over >= room ? 0f : 1f - (over / room);
        }

        /// <summary>Tells whether a place lies in a shelter or against its walls.</summary>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across the road.</param>
        /// <param name="clear">Metres that the middle of a runner keeps from a wall.</param>
        /// <param name="goesIn">True for somebody who takes shelter: for it the room behind the open end is free.</param>
        /// <returns>True where no runner can stand.</returns>
        public bool Walled(float m, float u, float clear, bool goesIn)
        {
            foreach (ShelterData shelter in _hill.shelters)
            {
                float into = m - shelter.m;
                float side = Math.Abs(u - HillShelter.LaneU(_hill, shelter.lane));
                if (into > -clear && into < shelter.length + clear && side < _side + clear)
                {
                    bool room = goesIn && into < HillShelter.Room - clear * 0.5f && side < _side - clear;
                    if (!room)
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // Above the grabber a row has three tyres, and the one in the middle rolls on. Below it only that one is left.
        private static int MiddleOf(int lanes)
        {
            int count = 0;
            for (int bits = lanes; bits != 0; bits &= bits - 1)
            {
                count++;
            }

            int lane = 0;
            for (int left = count / 2 + 1; left > 0;)
            {
                lane++;
                left -= (lanes & (1 << lane)) != 0 ? 1 : 0;
            }

            return lane;
        }
    }
}
