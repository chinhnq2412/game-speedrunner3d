using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The eight characters and the rules for their level and gear. AI_CO_PLAYERS.md sections 3 and 10. Their number is their place
    /// in crew.json: Bax, Tabbo, Enta, Tilda, Uppa, Altie, Eski, Asti.
    /// </summary>
    public sealed class CrewRoster
    {
        /// <summary>Number of bodies. There is never a ninth.</summary>
        public const int Count = 8;

        /// <summary>Number of starters of a zone with the full crew.</summary>
        public const int Starters = 5;

        /// <summary>Number of pairs.</summary>
        public const int Pairs = 4;

        private readonly CrewData _data;

        /// <summary>Checks the data and keeps it.</summary>
        /// <param name="data">The content of crew.json.</param>
        public CrewRoster(CrewData data)
        {
            _data = data ?? throw new ArgumentNullException(nameof(data));
            if (data.crew == null || data.crew.Length != Count || data.forms == null || data.forms.Length == 0)
            {
                throw new ArgumentException("crew.json needs eight characters and at least one form", nameof(data));
            }

            var members = new int[Pairs];
            foreach (CrewMemberData member in data.crew)
            {
                members[member.pair]++;
            }

            if (!Array.TrueForAll(members, count => count == Count / Pairs))
            {
                throw new ArgumentException("every pair needs two characters", nameof(data));
            }

            // A list that is too short would only be noticed in the zone it does not know.
            foreach (CrewMemberData member in data.crew)
            {
                if (Length(member.pause) != Road.ZoneCount || Length(member.mistakes) != Road.ZoneCount || Length(member.slips) != Road.ZoneCount)
                {
                    throw new ArgumentException(member.name + " needs a pause, a number of mistakes and a slip for each of the nine zones", nameof(data));
                }

                // Written so that a number that is none fails too.
                if (!(member.startsAfter > 0f) || !(member.letOnePass >= 0f && member.letOnePass <= 1f))
                {
                    throw new ArgumentException(member.name + " needs a startsAfter above 0 and a letOnePass from 0 to 1", nameof(data));
                }

                foreach (string slip in member.slips)
                {
                    if (!Enum.TryParse(slip, true, out Slip _))
                    {
                        throw new ArgumentException(member.name + " has an unknown slip '" + slip + "'", nameof(data));
                    }
                }
            }

            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                CrewZoneData places = data.zones != null ? Array.Find(data.zones, item => item.zone == zone) : null;
                if (places == null || Length(places.first) == 0 || Length(places.second) == 0)
                {
                    throw new ArgumentException("crew.json has no places for the mistakes of zone " + zone, nameof(data));
                }
            }
        }

        /// <summary>Gets the whole file.</summary>
        public CrewData Data => _data;

        /// <summary>Gets a character.</summary>
        /// <param name="id">Number, 0 to 7.</param>
        /// <returns>Its data.</returns>
        public CrewMemberData this[int id] => _data.crew[id];

        /// <summary>Finds a character by its name.</summary>
        /// <param name="name">Name as in crew.json.</param>
        /// <returns>Its number, or -1.</returns>
        public int IndexOf(string name)
        {
            return Array.FindIndex(_data.crew, member => member.name == name);
        }

        /// <summary>Gives the level a character trains for while nobody sees it: Tavi's level plus its offset.</summary>
        /// <param name="id">Number of the character.</param>
        /// <param name="taviLevel">Tavi's level now.</param>
        /// <param name="zone">Zone it is about to enter; its floor counts.</param>
        /// <returns>The level.</returns>
        public int TargetLevel(int id, int taviLevel, int zone)
        {
            int level = Math.Max(SpeedLadder.FloorLevel(zone), taviLevel + _data.crew[id].offset);
            return Math.Max(0, Math.Min(SpeedLadder.MaxLevel, level));
        }

        /// <summary>
        /// Gives the pair of sneakers a character wears: Tavi's pair once the Medals it banked since the start of the game pay for
        /// it, before that the pair below. Never a better one.
        /// </summary>
        /// <param name="taviPair">Tavi's pair, from 1.</param>
        /// <param name="medals">Medals the character banked in this session.</param>
        /// <returns>The pair, from 1.</returns>
        public static int SneakersFor(int taviPair, int medals)
        {
            return taviPair > 1 && medals < GearTable.SneakerPrice(taviPair) ? taviPair - 1 : taviPair;
        }

        /// <summary>Gives the zone's row of the mistake places.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <returns>The row.</returns>
        internal CrewZoneData Zone(int zone)
        {
            return Array.Find(_data.zones, item => item.zone == zone) ?? throw new ArgumentOutOfRangeException(nameof(zone));
        }

        private static int Length(Array list)
        {
            return list != null ? list.Length : 0;
        }
    }
}
