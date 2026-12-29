using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The places where the co-players are going to stand. They run together every day and leave each other a place of their own, so
    /// everybody writes here what it has chosen and nobody chooses a place next to it. Tavi's place is not in it.
    /// </summary>
    internal sealed class CrewPlans
    {
        /// <summary>Two who stand keep this distance along the road, or that one across it. AI_CO_PLAYERS.md section 7.</summary>
        public const float Along = 2.5f, Side = 1.5f;

        private readonly bool[] _set = new bool[CrewRoster.Count];
        private readonly V3[] _at = new V3[CrewRoster.Count];
        private readonly int[] _side = new int[CrewRoster.Count];
        private readonly bool[] _onDeck = new bool[CrewRoster.Count];
        private readonly float[] _outwards = new float[CrewRoster.Count];

        /// <summary>Notes a place.</summary>
        /// <param name="id">Number of the co-player.</param>
        /// <param name="at">World point.</param>
        public void Set(int id, V3 at)
        {
            _set[id] = true;
            _at[id] = at;
        }

        /// <summary>Gives a place back.</summary>
        /// <param name="id">Number of the co-player.</param>
        public void Clear(int id)
        {
            _set[id] = false;
        }

        /// <summary>Gives the place of a co-player.</summary>
        /// <param name="id">Number of the co-player.</param>
        /// <param name="at">World point.</param>
        /// <returns>False when it has none.</returns>
        public bool TryGet(int id, out V3 at)
        {
            at = _at[id];
            return _set[id];
        }

        /// <summary>
        /// Lines up beside the last mouth, in the order in which they are there: a newcomer stands next to the mouth and the others
        /// move one place on, so that nobody has to squeeze past anybody.
        /// </summary>
        /// <param name="id">Number of the co-player.</param>
        /// <param name="side">1 = the side with the greater u, -1 = the other one.</param>
        /// <param name="outwards">How far out it is now, in metres.</param>
        public void LineUp(int id, int side, float outwards)
        {
            _side[id] = side;
            _outwards[id] = outwards;
        }

        /// <summary>Tells on which side a co-player stands in line.</summary>
        /// <param name="id">Number of the co-player.</param>
        /// <returns>1, -1, or 0 for one who stands in no line.</returns>
        public int LineOf(int id)
        {
            return _side[id];
        }

        /// <summary>Counts the others in the line on one side.</summary>
        /// <param name="id">Number of the co-player who asks.</param>
        /// <param name="side">The side.</param>
        /// <returns>The number of them.</returns>
        public int CountOthers(int id, int side)
        {
            int count = 0;
            for (int i = 0; i < _side.Length; i++)
            {
                count += i != id && _side[i] == side ? 1 : 0;
            }

            return count;
        }

        /// <summary>Gives the place of a co-player in its line: the number of those between it and the mouth.</summary>
        /// <param name="id">Number of the co-player.</param>
        /// <returns>0 for the one next to the mouth.</returns>
        public int PlaceOf(int id)
        {
            int count = 0;
            for (int i = 0; i < _side.Length; i++)
            {
                bool nearer = _outwards[i] < _outwards[id] || (_outwards[i] == _outwards[id] && i < id);
                count += i != id && _side[i] == _side[id] && nearer ? 1 : 0;
            }

            return count;
        }

        /// <summary>Notes that a co-player is on a road with bolsters, drawn or not. It counts there until it leaves the road.</summary>
        /// <param name="id">Number of the co-player.</param>
        public void RunsOnDeck(int id)
        {
            _onDeck[id] = true;
        }

        /// <summary>Tells whether a co-player has come to a road with bolsters.</summary>
        /// <param name="id">Number of the co-player.</param>
        /// <returns>False also for one who is not in the world.</returns>
        public bool IsOnDeck(int id)
        {
            return _onDeck[id];
        }

        /// <summary>Takes a co-player out of everything, when it leaves the road.</summary>
        /// <param name="id">Number of the co-player.</param>
        public void Forget(int id)
        {
            _set[id] = false;
            _side[id] = 0;
            _onDeck[id] = false;
        }

        /// <summary>Tells whether a place has room to the places of all others.</summary>
        /// <param name="id">Number of the co-player who asks.</param>
        /// <param name="at">World point.</param>
        /// <param name="spare">Metres to be left besides, because who stands has stopped a little beside its place.</param>
        /// <returns>True when nobody has chosen a place next to it.</returns>
        public bool IsFree(int id, V3 at, float spare = 0f)
        {
            for (int i = 0; i < _set.Length; i++)
            {
                if (i != id && _set[i] && Math.Abs(_at[i].X - at.X) < Side + spare - 0.001f && Math.Abs(_at[i].Z - at.Z) < Along + spare - 0.001f)
                {
                    return false;
                }
            }

            return true;
        }
    }
}
