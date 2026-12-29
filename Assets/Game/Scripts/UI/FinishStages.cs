using System;

namespace SpeedRunner.UI
{
    /// <summary>What the finish shows.</summary>
    public enum FinishStage
    {
        /// <summary>Only the lit city.</summary>
        City,

        /// <summary>The credits over the city.</summary>
        Credits,

        /// <summary>Title, numbers and buttons over the city.</summary>
        Panel
    }

    /// <summary>
    /// The order of the finish (GDD.md section 7, UI_DESIGN.md section 6.8): the first time the city for 2.4 s, then the credits by themselves,
    /// then the panel; later the panel at once, and the credits when their button asks for them.
    /// </summary>
    public sealed class FinishStages
    {
        /// <summary>Seconds in which only the city is seen, the first time.</summary>
        public const float CitySeconds = 2.4f;

        /// <summary>Seconds after which the credits can be skipped.</summary>
        public const float SkipAfter = 3f;

        /// <summary>Most seconds that the credits take.</summary>
        public const float MostSeconds = 40f;

        /// <summary>Seconds of one page when the credits stand still; less when there are more than five.</summary>
        public const float PageSeconds = 8f;

        /// <summary>Pixels in a second at which the credits roll; more when they would take longer than MostSeconds.</summary>
        public const float RollSpeed = 62.5f;

        /// <summary>What shows now.</summary>
        public FinishStage Stage { get; private set; } = FinishStage.Panel;

        /// <summary>Seconds since it came.</summary>
        public float Age { get; private set; }

        /// <summary>The credits can be skipped.</summary>
        public bool CanSkip => Stage == FinishStage.Credits && Age >= SkipAfter;

        /// <summary>The panel takes an answer: like its buttons, the Back button of the device means nothing in its first moment.</summary>
        public bool CanAnswer => Stage == FinishStage.Panel && Age >= UiTokens.GuardSeconds;

        /// <summary>Gives the time in which the credits roll over the screen.</summary>
        /// <param name="way">Pixels from the first place to the last.</param>
        /// <returns>Seconds.</returns>
        public static float SecondsOfRoll(float way)
        {
            return Math.Min(MostSeconds, way / RollSpeed);
        }

        /// <summary>Gives the time of credits that stand still, page by page.</summary>
        /// <param name="pages">Number of pages.</param>
        /// <returns>Seconds of all pages together.</returns>
        public static float SecondsOfPages(int pages)
        {
            return Math.Min(MostSeconds, pages * PageSeconds);
        }

        /// <summary>Begins the finish.</summary>
        /// <param name="first">It is the first time.</param>
        public void Begin(bool first)
        {
            Enter(first ? FinishStage.City : FinishStage.Panel);
        }

        /// <summary>Opens the credits from the panel.</summary>
        /// <returns>False when the panel does not show.</returns>
        public bool OpenCredits()
        {
            if (Stage != FinishStage.Panel)
            {
                return false;
            }

            Enter(FinishStage.Credits);
            return true;
        }

        /// <summary>Ends the credits early.</summary>
        /// <returns>False when they cannot be skipped yet, or do not show.</returns>
        public bool Skip()
        {
            if (!CanSkip)
            {
                return false;
            }

            Enter(FinishStage.Panel);
            return true;
        }

        /// <summary>Lets time pass.</summary>
        /// <param name="dt">Seconds since the last picture.</param>
        /// <param name="credits">Seconds that the credits take.</param>
        /// <returns>True when something else shows from now on.</returns>
        public bool Tick(float dt, float credits)
        {
            Age += dt;
            if (Stage == FinishStage.City && Age >= CitySeconds)
            {
                Enter(FinishStage.Credits);
                return true;
            }

            if (Stage == FinishStage.Credits && Age >= credits)
            {
                Enter(FinishStage.Panel);
                return true;
            }

            return false;
        }

        private void Enter(FinishStage stage)
        {
            Stage = stage;
            Age = 0f;
        }
    }
}
