using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The friendly race to each arch: Tavi and the five starters. It changes nothing in the game; the result panel names who came
    /// first. AI_CO_PLAYERS.md 9.2.
    /// </summary>
    public sealed class ArchRace
    {
        /// <summary>Tavi in the crossing log.</summary>
        public const int Tavi = -1;

        /// <summary>Nobody has crossed yet.</summary>
        public const int Nobody = -2;

        private const int Zones = 3;

        private readonly List<int>[] _order = new List<int>[Zones];
        private readonly bool[] _starts = new bool[CrewRoster.Count];
        private int _zone;

        /// <summary>Creates the race.</summary>
        public ArchRace()
        {
            for (int i = 0; i < Zones; i++)
            {
                _order[i] = new List<int>(CrewRoster.Starters + 1);
            }
        }

        /// <summary>Forgets all crossings, for a new run.</summary>
        public void Reset()
        {
            _zone = 0;
            foreach (List<int> order in _order)
            {
                order.Clear();
            }
        }

        /// <summary>Starts the race of a zone.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="starters">The starters. Whoever comes in later does not race.</param>
        public void Begin(int zone, IReadOnlyList<int> starters)
        {
            _zone = zone;
            _order[zone - 1].Clear();
            Array.Clear(_starts, 0, _starts.Length);
            for (int i = 0; i < starters.Count; i++)
            {
                _starts[starters[i]] = true;
            }
        }

        /// <summary>Notes a crossing. In a step with several, Tavi is noted first, so a tie is Tavi's.</summary>
        /// <param name="zone">Zone whose arch was crossed.</param>
        /// <param name="who">Number of the co-player, or Tavi.</param>
        /// <returns>True when it counts.</returns>
        public bool Cross(int zone, int who)
        {
            if (zone != _zone || (who >= 0 && !_starts[who]) || _order[zone - 1].Contains(who))
            {
                return false;
            }

            _order[zone - 1].Add(who);
            return true;
        }

        /// <summary>Gives the order of the crossings of a zone.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <returns>Numbers of co-players, and -1 for Tavi.</returns>
        public IReadOnlyList<int> Order(int zone)
        {
            return _order[zone - 1];
        }

        /// <summary>Gives who came first.</summary>
        /// <param name="area">Area of the zone.</param>
        /// <returns>-1 for Tavi, -2 for nobody, else the number of the co-player.</returns>
        public int First(AreaId area)
        {
            int zone = area == AreaId.Zone1 ? 1 : area == AreaId.Zone2 ? 2 : area == AreaId.Zone3 ? 3 : 0;
            return zone == 0 || _order[zone - 1].Count == 0 ? Nobody : _order[zone - 1][0];
        }
    }
}
