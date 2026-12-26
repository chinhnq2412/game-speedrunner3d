using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// What may happen to the saved game, as pure changes of a ProgressData. The service of Gameplay calls them on its own copy and
    /// writes the result in one piece. No method of this class takes a value of the crew.
    /// </summary>
    public static class ProgressRules
    {
        /// <summary>Adds the sparks of one step.</summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="sparks">Sparks, not negative.</param>
        /// <returns>Levels gained.</returns>
        public static int AddStep(ProgressData data, double sparks)
        {
            return SparkTable.Add(ref data.level, ref data.sparks, sparks);
        }

        /// <summary>Gives the sparks of Tavi's next step.</summary>
        /// <param name="data">The saved game.</param>
        /// <param name="keyFactor">Factor of the floor.</param>
        /// <returns>Sparks.</returns>
        public static double SparksPerStep(ProgressData data, int keyFactor)
        {
            return SparkTable.PerStep(data.sneakers, data.trailWorn, data.overdrive, keyFactor);
        }

        /// <summary>Buys a pair of sneakers when it is the next one and there are enough Medals. It is worn at once.</summary>
        /// <param name="data">The saved game, changed in place only when it was bought.</param>
        /// <param name="index">Number of the pair; the first one to buy is 2.</param>
        /// <returns>True when it was bought.</returns>
        public static bool TryBuySneakers(ProgressData data, int index)
        {
            if (index != data.sneakers + 1 || index > GearTable.SneakerCount || data.medals < GearTable.SneakerPrice(index))
            {
                return false;
            }

            data.medals -= GearTable.SneakerPrice(index);
            data.sneakers = index;
            return true;
        }

        /// <summary>Gives the Medals that are missing for the next pair.</summary>
        /// <param name="data">The saved game.</param>
        /// <returns>Medals; 0 when the next pair can be bought, -1 when all pairs are owned.</returns>
        public static int NextPairMissing(ProgressData data)
        {
            return data.sneakers >= GearTable.SneakerCount ? -1 : Math.Max(0, GearTable.SneakerPrice(data.sneakers + 1) - data.medals);
        }

        /// <summary>Opens a run and takes its fee.</summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="fee">Medals, 0 for a free start.</param>
        /// <returns>False when a run is open already or the fee cannot be paid; then nothing changes.</returns>
        public static bool StartRun(ProgressData data, int fee)
        {
            if (data.openRun || fee < 0 || data.medals < fee)
            {
                return false;
            }

            data.medals -= fee;
            data.openRunFee = fee;
            data.openRun = true;
            data.runNumber++;
            return true;
        }

        /// <summary>Counts that Tavi entered a zone.</summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="zone">Zone 1 to 3.</param>
        public static void EnterZone(ProgressData data, int zone)
        {
            data.zones[zone - 1].visits++;
        }

        /// <summary>
        /// Ends the open run: Medals, records and the closed run in one change. Without an open run nothing happens, so a prize is
        /// never paid twice.
        /// </summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="prize">Medals won, 0 after a knock-out.</param>
        /// <param name="lastClearedZone">1 to 3, or 0.</param>
        /// <param name="zoneTimes">Seconds of the zones cleared in this run, zone 1 first; 0 for a zone that was not cleared. May be null.</param>
        /// <returns>True when a run was open and is closed now.</returns>
        public static bool EndRun(ProgressData data, int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes = null)
        {
            if (!data.openRun)
            {
                return false;
            }

            data.openRun = false;
            data.openRunFee = 0;
            data.medals += Math.Max(0, prize);
            for (int i = 0; i < data.zones.Length && i < lastClearedZone; i++)
            {
                ZoneRecord record = data.zones[i];
                record.cleared = true;
                float time = zoneTimes != null && i < zoneTimes.Count ? zoneTimes[i] : 0f;
                if (time > 0f && (record.bestTime <= 0f || time < record.bestTime))
                {
                    record.bestTime = time;
                }
            }

            return true;
        }

        /// <summary>Closes a run that was open when the app was killed, and gives its fee back.</summary>
        /// <param name="data">The loaded game, changed in place.</param>
        /// <returns>True when there was one.</returns>
        public static bool CloseLostRun(ProgressData data)
        {
            if (!data.openRun)
            {
                return false;
            }

            data.medals += Math.Max(0, data.openRunFee);
            data.openRun = false;
            data.openRunFee = 0;
            return true;
        }

        /// <summary>Brings a loaded game back into its limits, so that a damaged or older file cannot break a table.</summary>
        /// <param name="data">The loaded game, changed in place.</param>
        public static void Repair(ProgressData data)
        {
            data.level = Limit(data.level, 0, SpeedLadder.MaxLevel);
            data.medals = Math.Max(0, data.medals);
            data.sneakers = Limit(data.sneakers, 1, GearTable.SneakerCount);
            data.trails = Limit(data.trails, 0, GearTable.TrailCount);
            data.trailWorn = Limit(data.trailWorn, 0, data.trails);
            data.overdrive = Limit(data.overdrive, 0, GearTable.OverdriveCount);
            data.runNumber = Math.Max(0, data.runNumber);
            data.hallVisits = Math.Max(0, data.hallVisits);
            data.openRunFee = Math.Max(0, data.openRunFee);
            data.crew = Limit(data.crew, 0, 2);
            data.sparks = data.sparks > 0.0 && !double.IsInfinity(data.sparks) ? data.sparks : 0.0;
            data.sound = Share(data.sound, 1f);
            data.music = Share(data.music, 1f);
            data.cameraSpeed = data.cameraSpeed >= 0.25f && data.cameraSpeed <= 4f ? data.cameraSpeed : 1f;
            data.language = data.language == "vi" ? "vi" : "en";
            var zones = new ZoneRecord[3];
            for (int i = 0; i < zones.Length; i++)
            {
                zones[i] = data.zones != null && i < data.zones.Length && data.zones[i] != null ? data.zones[i] : new ZoneRecord();
            }

            data.zones = zones;
        }

        private static int Limit(int value, int smallest, int largest)
        {
            return Math.Max(smallest, Math.Min(largest, value));
        }

        private static float Share(float value, float otherwise)
        {
            return value >= 0f && value <= 1f ? value : otherwise;
        }
    }
}
