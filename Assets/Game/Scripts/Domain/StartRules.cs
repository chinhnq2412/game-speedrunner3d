using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Where a run may begin and what it costs. In a play test every zone is open and free; in the real game the rules of
    /// <see cref="ProgressRules"/> and the fees of <see cref="GearTable"/> hold.
    /// </summary>
    public static class StartRules
    {
        /// <summary>Tells whether a run may begin at a zone.</summary>
        /// <param name="data">The saved game.</param>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <param name="playTest">True in a play test.</param>
        /// <returns>True when it is open.</returns>
        public static bool MayStartAt(ProgressData data, int zone, bool playTest)
        {
            return playTest ? zone >= 1 && zone <= Road.ZoneCount : ProgressRules.MayStartAt(data, zone);
        }

        /// <summary>Gives the fee of a start at a zone.</summary>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <param name="playTest">True in a play test.</param>
        /// <returns>Medals.</returns>
        public static int Fee(int zone, bool playTest)
        {
            return playTest ? 0 : GearTable.HeadStartFee(zone);
        }
    }
}
