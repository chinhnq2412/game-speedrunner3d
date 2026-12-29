using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The road of a zone that is made of several beats, as its co-players see it: where the rest before the presses begins, and where their own way
    /// ends. The data of the zone say what lies where; no other class asks for its number.
    /// </summary>
    internal static class BeatRoad
    {
        // Behind the crest of a hill, so many metres on, begins the rest before what follows.
        private const float BehindCrest = 2f;

        /// <summary>Gives where the rest before the first pair of presses begins.</summary>
        /// <param name="zone">Data of a zone with presses.</param>
        /// <returns>Metres along the zone; less than any place when a shutter closes the road before them.</returns>
        public static float RestBeforePresses(AreaData zone)
        {
            if (zone.press.shutter)
            {
                return float.MinValue;
            }

            bool hill = zone.ramp != null && zone.ramp.to > zone.ramp.from && zone.ramp.to < zone.press.from;
            return hill ? zone.ramp.to + BehindCrest : 0f;
        }

        /// <summary>Tells whether a chase waits at the end of a zone.</summary>
        /// <param name="zone">Data of an area, or null.</param>
        /// <returns>True for such a zone.</returns>
        public static bool HasChase(AreaData zone)
        {
            return zone != null && zone.chase != null && zone.chase.speed > 0f;
        }

        /// <summary>Gives where the way of the co-players ends: at the end of a road, or where Tavi alone is chased.</summary>
        /// <param name="zone">Data of a zone.</param>
        /// <returns>Metres along the zone.</returns>
        public static float EndOf(AreaData zone)
        {
            return HasChase(zone) ? zone.chase.from : zone.length;
        }

        /// <summary>Gives where the rest before the first group of bolsters begins, behind the belts of the beat before it.</summary>
        /// <param name="zone">Data of a zone with bolsters.</param>
        /// <returns>Metres along the zone; 0 when nothing comes before them.</returns>
        public static float RestBeforeSwings(AreaData zone)
        {
            float rest = 0f;
            int blocks = zone.belts?.blocks?.Length ?? 0;
            for (int i = 0; i < blocks; i++)
            {
                float end = zone.belts.blocks[i].m + zone.belts.blocks[i].length;
                rest = end <= zone.swing.groups[0].from ? Math.Max(rest, end) : rest;
            }

            return rest;
        }

        /// <summary>Tells between which dangers of its beats a place lies, as far as there is solid ground.</summary>
        /// <param name="zone">Data of a zone with beats.</param>
        /// <param name="m">Metres along the zone.</param>
        /// <param name="from">Where the rest begins.</param>
        /// <param name="to">Where it ends.</param>
        /// <returns>False on or under a danger.</returns>
        public static bool TryRest(AreaData zone, float m, out float from, out float to)
        {
            from = 0f;
            to = EndOf(zone);
            bool free = Leaves(zone.ramp.from, zone.ramp.to, m, ref from, ref to);
            for (int i = 0; zone.press != null && i < zone.press.count; i++)
            {
                float start = PressClock.StartOf(zone.press, i);
                free &= Leaves(start, start + zone.press.length, m, ref from, ref to);
            }

            for (int i = 0; i < (zone.belts?.blocks?.Length ?? 0); i++)
            {
                free &= Leaves(zone.belts.blocks[i].m, zone.belts.blocks[i].m + zone.belts.blocks[i].length, m, ref from, ref to);
            }

            for (int i = 0; i < (zone.fade?.sections?.Length ?? 0); i++)
            {
                free &= Leaves(zone.fade.sections[i].from, zone.fade.sections[i].to, m, ref from, ref to);
            }

            return free;
        }

        // What a danger from one metre to another leaves of a rest round a place; false when the place is on it.
        private static bool Leaves(float start, float end, float m, ref float from, ref float to)
        {
            from = end <= m ? Math.Max(from, end) : from;
            to = start > m ? Math.Min(to, start) : to;
            return end <= m || start > m;
        }

        /// <summary>Gives where the terrace before a chase begins: whoever comes there stays.</summary>
        /// <param name="zone">Data of a zone with a chase.</param>
        /// <returns>Metres along the zone.</returns>
        public static float TerraceFrom(AreaData zone)
        {
            float from = 0f;
            foreach (PartData part in zone.parts)
            {
                from = part.m[0] < zone.chase.from ? part.m[0] : from;
            }

            return from;
        }

        /// <summary>Gives the zone whose rules a beat brings back.</summary>
        /// <param name="beat">Number of the beat from 1.</param>
        /// <returns>Number of the zone.</returns>
        public static int ZoneOfBeat(int beat)
        {
            return beat <= 1 ? 3 : beat == 2 ? 5 : beat == 3 ? 6 : 8;
        }
    }
}
