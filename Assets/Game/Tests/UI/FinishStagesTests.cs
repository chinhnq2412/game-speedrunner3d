using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>What the finish shows when: the city, the credits, the panel. Needs no engine.</summary>
    public sealed class FinishStagesTests
    {
        private const float Frame = 0.1f, Credits = 27f;

        private FinishStages _stages;

        /// <summary>Begins with a finish that nobody has opened.</summary>
        [SetUp]
        public void Begin()
        {
            _stages = new FinishStages();
        }

        /// <summary>The first time: 2.4 s of the city, the whole credits, then the panel, which stays.</summary>
        [Test]
        public void TheFirstTimeShowsCityCreditsAndPanel()
        {
            _stages.Begin(true);
            Assert.That(_stages.Stage, Is.EqualTo(FinishStage.City));
            Assert.That(TimeUntil(FinishStage.Credits), Is.EqualTo(2.4f).Within(0.11f));
            Assert.That(TimeUntil(FinishStage.Panel), Is.EqualTo(Credits).Within(0.11f));
            Run(60f);
            Assert.That(_stages.Stage, Is.EqualTo(FinishStage.Panel));
        }

        /// <summary>Later the panel is there at once, and the credits come when they are asked for and lead back to it.</summary>
        [Test]
        public void LaterThePanelComesAtOnce()
        {
            _stages.Begin(false);
            Assert.That(_stages.Stage, Is.EqualTo(FinishStage.Panel));
            Assert.That(_stages.OpenCredits(), Is.True);
            Assert.That(_stages.OpenCredits(), Is.False, "a second tap");
            Assert.That(_stages.Stage, Is.EqualTo(FinishStage.Credits));
            Assert.That(TimeUntil(FinishStage.Panel), Is.EqualTo(Credits).Within(0.11f));
        }

        /// <summary>Neither the city nor the first 3 s of the credits can be skipped, however the credits were opened.</summary>
        /// <param name="first">The first time.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void SkipWorksAfterThreeSeconds(bool first)
        {
            _stages.Begin(first);
            Assert.That(_stages.Skip(), Is.False);
            if (first)
            {
                Assert.That(_stages.OpenCredits(), Is.False, "the city cannot be left early");
                TimeUntil(FinishStage.Credits);
            }
            else
            {
                _stages.OpenCredits();
            }

            Run(2.8f);
            Assert.That(_stages.CanSkip, Is.False);
            Assert.That(_stages.Skip(), Is.False);
            Assert.That(_stages.Stage, Is.EqualTo(FinishStage.Credits));
            Run(0.3f);
            Assert.That(_stages.CanSkip, Is.True);
            Assert.That(_stages.Skip(), Is.True);
            Assert.That(_stages.Stage, Is.EqualTo(FinishStage.Panel));
            Assert.That(_stages.Skip(), Is.False, "a second tap");
        }

        /// <summary>The panel takes no answer in its first 0.4 s, so a second Back at the end of the credits does not leave it.</summary>
        [Test]
        public void ThePanelWaitsForItsAnswer()
        {
            _stages.Begin(false);
            Assert.That(_stages.CanAnswer, Is.False);
            Run(0.5f);
            Assert.That(_stages.CanAnswer, Is.True);
            _stages.OpenCredits();
            Run(5f);
            Assert.That(_stages.CanAnswer, Is.False, "the credits are no panel");
            _stages.Skip();
            Assert.That(_stages.CanAnswer, Is.False);
            Run(0.5f);
            Assert.That(_stages.CanAnswer, Is.True);
        }

        /// <summary>Short credits roll at the speed of the design; long ones roll faster and end after 40 s, and so do many pages.</summary>
        [Test]
        public void TheCreditsTakeAtMostFortySeconds()
        {
            Assert.That(FinishStages.SecondsOfRoll(1250f), Is.EqualTo(20f).Within(0.01f));
            Assert.That(FinishStages.SecondsOfRoll(2500f), Is.EqualTo(40f).Within(0.01f));
            Assert.That(FinishStages.SecondsOfRoll(9000f), Is.EqualTo(40f));
            Assert.That(FinishStages.SecondsOfPages(1), Is.EqualTo(8f));
            Assert.That(FinishStages.SecondsOfPages(9), Is.EqualTo(40f));
            Assert.That(FinishStages.SecondsOfPages(1), Is.GreaterThan(FinishStages.SkipAfter), "SKIP is of use on a single page too");
        }

        private void Run(float seconds)
        {
            for (float t = 0f; t < seconds - 0.001f; t += Frame)
            {
                _stages.Tick(Frame, Credits);
            }
        }

        private float TimeUntil(FinishStage stage)
        {
            float seconds = 0f;
            while (_stages.Stage != stage && seconds < 100f)
            {
                bool changed = _stages.Tick(Frame, Credits);
                seconds += Frame;
                Assert.That(changed, Is.EqualTo(_stages.Stage == stage), "it says when something else shows");
            }

            return seconds;
        }
    }
}
