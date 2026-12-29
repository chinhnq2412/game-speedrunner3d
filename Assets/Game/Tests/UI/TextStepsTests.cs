using NUnit.Framework;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>The setting Text size (UI_DESIGN.md section 8): 100, 115 and 130% for sentences, labels and buttons; what is large already stays.</summary>
    public sealed class TextStepsTests
    {
        /// <summary>The sizes of each step.</summary>
        /// <param name="size">Normal size.</param>
        /// <param name="large">At 115%.</param>
        /// <param name="largest">At 130%.</param>
        [TestCase(36, 41, 47)]
        [TestCase(42, 48, 55)]
        [TestCase(48, 55, 62)]
        [TestCase(54, 62, 70)]
        [TestCase(60, 60, 60)]
        [TestCase(72, 72, 72)]
        [TestCase(120, 120, 120)]
        public void SizesFollowTheSetting(int size, int large, int largest)
        {
            Assert.That(TextSteps.Size(size, 0), Is.EqualTo(size));
            Assert.That(TextSteps.Size(size, 1), Is.EqualTo(large));
            Assert.That(TextSteps.Size(size, 2), Is.EqualTo(largest));
        }

        /// <summary>A number that no switch gives, as from a broken save, counts as the nearest step.</summary>
        [Test]
        public void OtherNumbersCountAsTheNearestStep()
        {
            Assert.That(TextSteps.Size(36, -3), Is.EqualTo(36));
            Assert.That(TextSteps.Size(36, 9), Is.EqualTo(47));
            Assert.That(TextSteps.StepFor(36, 9, 0f), Is.EqualTo(2));
        }

        /// <summary>A place that is too low for the wanted step gets the largest one that has room, and never less than the normal size.</summary>
        [Test]
        public void ALowPlaceTakesASmallerStep()
        {
            Assert.That(TextSteps.StepFor(36, 2, TextSteps.LineHeight(47)), Is.EqualTo(2), "just enough");
            Assert.That(TextSteps.StepFor(36, 2, TextSteps.LineHeight(47) - 1f), Is.EqualTo(1));
            Assert.That(TextSteps.StepFor(36, 2, TextSteps.LineHeight(41) - 1f), Is.EqualTo(0));
            Assert.That(TextSteps.StepFor(36, 2, 1f), Is.EqualTo(0), "never below the normal size");
            Assert.That(TextSteps.StepFor(36, 1, 500f), Is.EqualTo(1), "never above the setting");
            Assert.That(TextSteps.StepFor(36, 2, 2f * TextSteps.LineHeight(47), 2), Is.EqualTo(2), "two lines");
            Assert.That(TextSteps.StepFor(36, 2, 2f * TextSteps.LineHeight(47) - 1f, 2), Is.EqualTo(1), "two lines in less");
        }
    }
}
