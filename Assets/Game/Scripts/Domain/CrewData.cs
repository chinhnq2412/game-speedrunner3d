using System;

namespace SpeedRunner.Domain
{
    /// <summary>One character of the Relay Crew as Data/Crew/crew.json describes it. AI_CO_PLAYERS.md section 3.</summary>
    [Serializable]
    public sealed class CrewMemberData
    {
        /// <summary>Name on plates and lists, and colour of the jacket as #RRGGBB.</summary>
        public string name, jacket;

        /// <summary>Job in a run: 0 front, 1 pace, 2 quick, 3 chase. Target level against Tavi's.</summary>
        public int pair, offset;

        /// <summary>Progress along the road for each metre run (1 = straight), how far past the white line of a box it waits, and its height in metres.</summary>
        public float line, waitPastLine, height;

        /// <summary>
        /// Seconds of a steady day, one number for each zone: before a gap, after a ring has locked, before a leg. Of zones 4 to 9 only
        /// zone 9 has a pause, before the tyre rows of its first beat; <see cref="letOnePass"/> and <see cref="startsAfter"/> say the rest.
        /// </summary>
        public float[] pause;

        /// <summary>
        /// Zones 4, 5 and 8, where a danger opens and closes: the chance to let one opening pass, and the seconds from an opening to its start.
        /// </summary>
        public float letOnePass, startsAfter;

        /// <summary>Mistake cards among ten, one number for each zone.</summary>
        public int[] mistakes;

        /// <summary>What a mistake card does, one name of <see cref="Slip"/> for each zone; capitals do not count.</summary>
        public string[] slips;

        /// <summary>Habits: short hop where it is enough; waits for Tavi far ahead; banks when in doubt; likes the other lane; cheers every level.</summary>
        public bool shortHop, waitsUp, banksInDoubt, otherLane, alwaysCheers;
    }

    /// <summary>Form of the day: factors on the pauses, and the chance to let one ring pass.</summary>
    [Serializable]
    public sealed class CrewFormData
    {
        /// <summary>Name of the form.</summary>
        public string name;

        /// <summary>Factor on the pause before a danger, factor on the pause after a lock, and chance to let one ring pass.</summary>
        public float pause, lockWait, letOnePass;
    }

    /// <summary>
    /// Where the mistakes of a zone may happen, as numbers of its gaps, boxes, legs, columns, pairs, blocks, groups or beats; in zone 7 as
    /// metres. Never at the first one.
    /// </summary>
    [Serializable]
    public sealed class CrewZoneData
    {
        /// <summary>Number of the zone.</summary>
        public int zone;

        /// <summary>Dangers for the first and for the second mistake of a run. The lists are apart, so nobody sees two at once.</summary>
        public int[] first, second;
    }

    /// <summary>The whole file Data/Crew/crew.json.</summary>
    [Serializable]
    public sealed class CrewData
    {
        /// <summary>"speedrunner.crew/1".</summary>
        public string schema;

        /// <summary>The eight characters in roster order; the place in the list is their number.</summary>
        public CrewMemberData[] crew;

        /// <summary>The forms of the day, all equally likely.</summary>
        public CrewFormData[] forms;

        /// <summary>Places of the mistakes.</summary>
        public CrewZoneData[] zones;

        /// <summary>
        /// Cards in a deck; most starters that fail in a run; most co-players banked or out when a zone starts; most runs in a row that
        /// somebody sits out; weight of the one that has waited longer.
        /// </summary>
        public int cards, mostFailures, mostOut, longestSitOut, longerWaitWeight;
    }
}
