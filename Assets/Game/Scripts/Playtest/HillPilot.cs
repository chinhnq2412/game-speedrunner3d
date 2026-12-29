using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Finds the way up a hill with tyres for the automatic player. It knows the loop of the rows, as a player does who has met it before,
    /// plays the next seconds through in its head from lane to lane, and starts the first move of the best way. It only steers.
    /// </summary>
    public sealed class HillPilot
    {
        private const int StepsPerThought = 12;
        private const float LayerTime = 0.2f;
        private const int ChecksPerLayer = 4;
        private const float CheckTime = LayerTime / ChecksPerLayer;
        private const int Layers = 20;
        private const float Cell = 1f;
        private const float Margin = 0.25f;

        // Below a tyre an upright runner on the slope touches it this much earlier.
        private const float Lean = 0.3f;
        private const float WallMargin = 0.8f;
        private const float ChangeCost = 0.3f;
        private const float LeastOff = 0.6f;

        // He looks for a way with so many seconds to spare first, and only when there is none for one that just fits.
        private const float Spare = 0.06f;
        private const float FastestClimb = 24f;

        // While the grabber lifts a tyre, and while one drops out of the launcher, its place counts as taken.
        private const float LiftWay = 4.5f;

        private readonly TyreClock _tyres;
        private readonly AreaData _hill;
        private readonly LaneData _lanes;
        private readonly ShelterData[] _shelters;
        private readonly float _reach;
        private readonly List<Row> _rows = new List<Row>();
        private readonly float[] _worst;
        private readonly int _cells;
        private float _topSpeed;
        private float _farOff;
        private float _slack;
        private float _wall = WallMargin;
        private float _from;
        private float _best;
        private int _bestLayer;
        private int _step;
        private Move _move;

        /// <summary>Creates the pilot.</summary>
        /// <param name="course">The course of the game.</param>
        /// <param name="tyres">The clock of the tyres.</param>
        public HillPilot(CourseMap course, TyreClock tyres)
        {
            _tyres = tyres ?? throw new ArgumentNullException(nameof(tyres));
            _hill = (course ?? throw new ArgumentNullException(nameof(course))).Data(Road.Zone(tyres.Zone));
            _lanes = tyres.OnLanes;
            _shelters = HillShelter.SheltersOf(_hill);
            _reach = _hill.tyres.diameter * 0.5f + CourseMap.RunnerRadius + Lean + Margin;
            _cells = (int)(FastestClimb * Layers * LayerTime / Cell) + 2;
            _worst = new float[(Layers + 1) * (_lanes.count + 1) * _cells];
        }

        // Metres that the tyres roll in one second of the runner: fewer with calm dangers.
        private float Rolls => _hill.tyres.speed * _tyres.Pace;

        /// <summary>Forgets the last run. Call it when a run starts.</summary>
        public void Begin()
        {
            _step = 0;
            _move = default;
        }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">Tavi after the last step, in the zone of the tyres.</param>
        /// <param name="topSpeed">His top speed on flat ground.</param>
        /// <returns>Stick in world axes.</returns>
        public RunnerInput Next(in RunnerState tavi, float topSpeed)
        {
            if (_step++ % StepsPerThought == 0)
            {
                Think(tavi, topSpeed);
            }

            if (_move.Lane == 0)
            {
                return default;
            }

            Steer(HillShelter.LaneU(_lanes, _move.Lane) - tavi.U, _move.Sideways, out float ahead, out float side);
            return new RunnerInput { MoveX = -side, MoveZ = ahead };
        }

        // The direction to a lane that lies so far to the left.
        private void Steer(float off, bool sideways, out float ahead, out float side)
        {
            side = Math.Max(-1f, Math.Min(1f, off / _farOff));
            ahead = sideways && Math.Abs(off) > _farOff ? 0f : 1f;
            float length = (float)Math.Sqrt(side * side + ahead * ahead);
            side /= length;
            ahead /= length;
        }

        // Every way of the next four seconds: on in the lane, over to another one, or a wait. The farthest one wins, and when none is
        // free to the end, the one that is free for longest.
        private void Think(in RunnerState tavi, float topSpeed)
        {
            _from = tavi.M;
            _topSpeed = topSpeed;

            // A fast runner has to turn back into the lane earlier, or he shoots past its middle.
            float across = topSpeed * _hill.ramp.speedShare * 0.7071f;
            _farOff = Math.Max(LeastOff, across * across / (2f * KitDefaults.GroundAcceleration));
            NoteRows(topSpeed);
            float climb = (float)Math.Sqrt(tavi.Velocity.Y * tavi.Velocity.Y + tavi.Velocity.Z * tavi.Velocity.Z);
            var start = new Node { M = tavi.M, U = tavi.U, SpeedM = tavi.Velocity.Z < 0f ? -climb : climb, SpeedU = -tavi.Velocity.X };
            _slack = Spare * (topSpeed + Rolls);

            // When he already stands nearer to a wall than he likes, he may stay as near on his way out of there.
            _wall = Blocked(tavi.M, tavi.U, WallMargin) ? CourseMap.RunnerRadius : WallMargin;
            Search(start);
            if (_bestLayer < Layers)
            {
                _slack = 0f;
                Search(start);
            }
        }

        private void Search(in Node start)
        {
            for (int i = 0; i < _worst.Length; i++)
            {
                _worst[i] = float.MaxValue;
            }

            _bestLayer = 0;
            _best = float.MinValue;
            _move = default;
            Explore(start, 0);
        }

        // All ways on from a node, the quick ones first: once a way to the end is known, those that cannot be farther are left out.
        private void Explore(in Node node, int layer)
        {
            float worth = node.M - node.Cost;
            if (layer > _bestLayer || (layer == _bestLayer && worth > _best))
            {
                _bestLayer = layer;
                _best = worth;
                _move = node.First;
            }

            if (layer == Layers || (_bestLayer == Layers && worth + _topSpeed * (Layers - layer) * LayerTime <= _best))
            {
                return;
            }

            if (node.Lane > 0)
            {
                Go(node, layer, new Move { Lane = node.Lane });
            }

            for (int pass = 0; pass < 2; pass++)
            {
                for (int lane = 1; lane <= _lanes.count; lane++)
                {
                    if (node.Lane == 0 || Math.Abs(lane - node.Lane) == 1)
                    {
                        Go(node, layer, new Move { Lane = lane, Sideways = pass > 0 });
                    }
                }
            }

            Go(node, layer, default);
        }

        // Plays one move and goes on from its end. A move that meets a tyre or a wall leads nowhere.
        private void Go(in Node node, int layer, Move move)
        {
            bool waits = move.Lane == 0;
            float goal = waits ? node.U : HillShelter.LaneU(_lanes, move.Lane);
            bool changes = !waits && Math.Abs(goal - node.U) > _farOff;
            if (!changes && move.Sideways)
            {
                return;
            }

            // The same steering and the same legs as the runner's: at high speed a turn takes a few tenths of a second.
            float time = layer * LayerTime;
            int layers = 0;
            Node end = node;
            do
            {
                layers++;
                for (int i = 0; i < ChecksPerLayer; i++)
                {
                    float ahead = 0f, side = 0f;
                    if (!waits)
                    {
                        Steer(goal - end.U, move.Sideways, out ahead, out side);
                    }

                    float pace = end.M < _hill.ramp.from || end.M > _hill.ramp.to ? _topSpeed : _topSpeed * _hill.ramp.speedShare;
                    float dm = ahead * pace - end.SpeedM;
                    float du = side * pace - end.SpeedU;
                    float missing = (float)Math.Sqrt(dm * dm + du * du);
                    float most = (waits ? KitDefaults.GroundDeceleration : KitDefaults.GroundAcceleration) * CheckTime;
                    float gain = missing > most ? most / missing : 1f;
                    end.SpeedM += dm * gain;
                    end.SpeedU += du * gain;
                    end.M += end.SpeedM * CheckTime;
                    end.U += end.SpeedU * CheckTime;
                    time += CheckTime;
                    if (Blocked(end.M, end.U, _wall) ||Touched(end.M, end.U, time))
                    {
                        return;
                    }
                }
            }
            while (changes && Math.Abs(goal - end.U) > _farOff && layer + layers < Layers);

            int at = Math.Min(Layers, layer + layers);
            int lane = waits ? node.Lane : move.Lane;
            int cell = Math.Min(_cells - 1, (int)Math.Max(0f, (end.M - _from) / Cell));
            int index = (at * (_lanes.count + 1) + lane) * _cells + cell;
            float cost = node.Cost + (changes ? ChangeCost : 0f);
            if (cost - end.M >= _worst[index])
            {
                return;
            }

            _worst[index] = cost - end.M;
            end.Lane = lane;
            end.Cost = cost;
            end.First = layer == 0 ? move : node.First;
            Explore(end, at);
        }

        // The rows that he can meet within the time of a thought.
        private void NoteRows(float topSpeed)
        {
            _rows.Clear();
            float farthest = _from + (topSpeed + Rolls) * Layers * LayerTime + LiftWay + _reach;
            for (int row = 0; _tyres.PlaceOf(row) < farthest; row++)
            {
                if (_tyres.PlaceOf(row) + _reach > _from)
                {
                    IReadOnlyList<int> lanes = _tyres.LanesOf(row);
                    _rows.Add(new Row
                    {
                        M = _tyres.PlaceOf(row),
                        Left = HillShelter.LaneU(_lanes, lanes[0]),
                        Middle = HillShelter.LaneU(_lanes, lanes[lanes.Count / 2]),
                        Right = HillShelter.LaneU(_lanes, lanes[lanes.Count - 1])
                    });
                }
            }
        }

        private bool Touched(float m, float u, float time)
        {
            float rolled = Rolls * time;
            float grab = _hill.tyres.grabM;
            float top = _hill.tyres.spawnM;
            for (int i = 0; i < _rows.Count; i++)
            {
                float at = _rows[i].M - rolled;
                float middle = at > top && at < top + LiftWay ? top : at;
                float outer = middle < grab && middle > grab - LiftWay ? grab : middle;
                if ((Math.Abs(middle - m) < _reach + _slack && middle > _hill.ramp.from && Beside(_rows[i].Middle, u))
                    || (outer >= grab && Math.Abs(outer - m) < _reach + _slack && (Beside(_rows[i].Left, u) || Beside(_rows[i].Right, u))))
                {
                    return true;
                }
            }

            return false;
        }

        private bool Beside(float lane, float u)
        {
            return Math.Abs(lane - u) < _lanes.width * 0.5f + Margin;
        }

        private bool Blocked(float m, float u, float room)
        {
            foreach (ShelterData shelter in _shelters)
            {
                float side = Math.Abs(u - HillShelter.LaneU(_lanes, shelter.lane));
                if (m > shelter.m - room && m < shelter.m + shelter.length + room && side < _lanes.width * 0.5f + room)
                {
                    return true;
                }
            }

            return false;
        }

        // Lane 0 is a wait. A node that has only waited has no lane yet: from there every lane is open.
        private struct Move
        {
            public int Lane;
            public bool Sideways;
        }

        // Where a row is at the moment of the thought, and the middles of its three lanes; a single tyre is all three.
        private struct Row
        {
            public float M, Left, Middle, Right;
        }

        private struct Node
        {
            public float M, U, SpeedM, SpeedU, Cost;
            public int Lane;
            public Move First;
        }
    }
}
