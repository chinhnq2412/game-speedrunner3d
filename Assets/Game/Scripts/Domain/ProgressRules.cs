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
        /// <summary>Number of coach marks.</summary>
        public const int TipCount = 7;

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

        /// <summary>Buys a trail when it is the next one and there are enough Medals. It is worn at once.</summary>
        /// <param name="data">The saved game, changed in place only when it was bought.</param>
        /// <param name="index">Number of the trail; the first one to buy is 1.</param>
        /// <returns>True when it was bought.</returns>
        public static bool TryBuyTrail(ProgressData data, int index)
        {
            if (index != data.trails + 1 || index > GearTable.TrailCount || data.medals < GearTable.TrailPrice(index))
            {
                return false;
            }

            data.medals -= GearTable.TrailPrice(index);
            data.trails = index;
            data.trailWorn = index;
            return true;
        }

        /// <summary>Puts on a trail that is owned.</summary>
        /// <param name="data">The saved game, changed in place only when it is owned.</param>
        /// <param name="index">Number of the trail, 0 for none.</param>
        /// <returns>True when it is worn now.</returns>
        public static bool WearTrail(ProgressData data, int index)
        {
            if (index < 0 || index > data.trails)
            {
                return false;
            }

            data.trailWorn = index;
            return true;
        }

        /// <summary>Gives the level that the next Overdrive tier asks for.</summary>
        /// <param name="data">The saved game.</param>
        /// <param name="tiers">Tiers that this version has.</param>
        /// <returns>The level, or 0 when there is no further tier.</returns>
        public static int NextOverdriveLevel(ProgressData data, int tiers)
        {
            return data.overdrive < Math.Min(tiers, GearTable.OverdriveCount) ? GearTable.OverdriveLevel(data.overdrive + 1) : 0;
        }

        /// <summary>
        /// Takes the next Overdrive tier when Tavi has its level: level and sparks go to 0, and nothing else changes. Not while a run is
        /// open, because its zone asks for the level he came with.
        /// </summary>
        /// <param name="data">The saved game, changed in place only when it was taken.</param>
        /// <param name="tiers">Tiers that this version has.</param>
        /// <returns>True when it was taken.</returns>
        public static bool TryOverdrive(ProgressData data, int tiers)
        {
            int asked = NextOverdriveLevel(data, tiers);
            if (asked == 0 || data.level < asked || data.openRun)
            {
                return false;
            }

            data.overdrive++;
            data.level = 0;
            data.sparks = 0.0;
            return true;
        }

        /// <summary>Notes that a coach mark is over.</summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="mark">Mark 1 to 7.</param>
        /// <returns>True when it was not over before.</returns>
        public static bool SeeTip(ProgressData data, int mark)
        {
            int bit = mark >= 1 && mark <= TipCount ? 1 << (mark - 1) : 0;
            bool fresh = (data.tips | bit) != data.tips;
            data.tips |= bit;
            return fresh;
        }

        /// <summary>Lets all coach marks come again, the one about the camera as well.</summary>
        /// <param name="data">The saved game, changed in place.</param>
        public static void ShowTips(ProgressData data)
        {
            data.tips = 0;
            data.dragged = false;
        }

        /// <summary>Tells whether a run may begin at a zone: at the first one always, at another once the zone before it was cleared.</summary>
        /// <param name="data">The saved game.</param>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>True when it is open. The fee is another question.</returns>
        public static bool MayStartAt(ProgressData data, int zone)
        {
            return zone == 1 || (zone > 1 && zone - 2 < data.zones.Length && data.zones[zone - 2].cleared);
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
        /// <param name="zone">Zone 1 to 9.</param>
        public static void EnterZone(ProgressData data, int zone)
        {
            data.zones[zone - 1].visits++;
        }

        /// <summary>
        /// Notes the zones that were cleared in the open run and their best times. It is done under each arch and once more at the end of the run:
        /// the same zones a second time change nothing. So a zone stays cleared when the app is closed before the run ends.
        /// </summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="lastClearedZone">1 to 9, or 0.</param>
        /// <param name="zoneTimes">Seconds of the zones cleared in this run, zone 1 first; 0 for a zone that was not cleared. May be null.</param>
        /// <returns>True when something is new.</returns>
        public static bool ClearZones(ProgressData data, int lastClearedZone, IReadOnlyList<float> zoneTimes = null)
        {
            bool isNew = false;
            for (int i = 0; data.openRun && i < data.zones.Length && i < lastClearedZone; i++)
            {
                ZoneRecord record = data.zones[i];
                isNew |= !record.cleared;
                record.cleared = true;
                float time = zoneTimes != null && i < zoneTimes.Count ? zoneTimes[i] : 0f;
                if (time > 0f && (record.bestTime <= 0f || time < record.bestTime))
                {
                    record.bestTime = time;
                    isNew = true;
                }
            }

            return isNew;
        }

        /// <summary>
        /// Ends the open run: Medals, records and the closed run in one change. Without an open run nothing happens, so a prize is
        /// never paid twice.
        /// </summary>
        /// <param name="data">The saved game, changed in place.</param>
        /// <param name="prize">Medals won, 0 after a knock-out.</param>
        /// <param name="lastClearedZone">1 to 9, or 0.</param>
        /// <param name="zoneTimes">Seconds of the zones cleared in this run, zone 1 first; 0 for a zone that was not cleared. May be null.</param>
        /// <returns>True when a run was open and is closed now.</returns>
        public static bool EndRun(ProgressData data, int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes = null)
        {
            if (!data.openRun)
            {
                return false;
            }

            ClearZones(data, lastClearedZone, zoneTimes);
            data.openRun = false;
            data.openRunFee = 0;
            data.medals += Math.Max(0, prize);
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
            data.tips &= (1 << TipCount) - 1;
            data.overdriveNotice = Limit(data.overdriveNotice, 0, GearTable.OverdriveCount);
            data.textSize = Limit(data.textSize, 0, 2);
            data.buttonSize = Limit(data.buttonSize, 0, 1);
            data.jumpSide = Limit(data.jumpSide, 0, 1);
            data.sparks = data.sparks > 0.0 && !double.IsInfinity(data.sparks) ? data.sparks : 0.0;
            data.sound = Share(data.sound, 1f);
            data.music = Share(data.music, 1f);
            data.cameraSpeed = data.cameraSpeed >= 0.25f && data.cameraSpeed <= 4f ? data.cameraSpeed : 1f;
            data.language = data.language == "vi" ? "vi" : "en";
            // A game saved when the road had three zones holds three records; the others begin empty.
            var zones = new ZoneRecord[Road.ZoneCount];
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
