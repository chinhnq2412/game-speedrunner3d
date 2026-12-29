using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Gameplay;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>The answers in the hand, UI_DESIGN.md section 8: at a few moments, never with a step, and never when the player does not want them.</summary>
    public sealed class HapticsTests : WorldFixture
    {
        private readonly List<HapticPulse> _heard = new List<HapticPulse>();
        private readonly ProgressData _saved = new ProgressData();

        /// <summary>Two pulses at once become the stronger one; a weaker one that comes a moment later is left out.</summary>
        [Test]
        public void PulsesDoNotPileUp()
        {
            Haptics haptics = Make();
            haptics.Play(HapticPulse.Light);
            haptics.Play(HapticPulse.Heavy);
            haptics.Play(HapticPulse.Double);
            haptics.Play(HapticPulse.Heavy);
            Assert.That(_heard, Is.EqualTo(new[] { HapticPulse.Light, HapticPulse.Heavy }));
            haptics.Tick(0.2f);
            haptics.Play(HapticPulse.Double);
            Assert.That(_heard, Is.EqualTo(new[] { HapticPulse.Light, HapticPulse.Heavy, HapticPulse.Double }));
        }

        /// <summary>Levels follow each other quickly at first: at most one answer a second.</summary>
        [Test]
        public void QuickLevelsAnswerOnceASecond()
        {
            Haptics haptics = Make();
            for (int i = 0; i < 30; i++)
            {
                haptics.Play(HapticPulse.Light);
                haptics.Tick(0.1f);
            }

            Assert.That(_heard.Count, Is.InRange(3, 4));
        }

        /// <summary>Off is off, also for a pulse that waits; without a motor the moments are still counted.</summary>
        [Test]
        public void TheSettingIsObeyed()
        {
            Haptics haptics = Make();
            haptics.PlayLater(HapticPulse.Light, 1f);
            _saved.vibration = false;
            haptics.Play(HapticPulse.Heavy);
            haptics.Tick(1.5f);
            Assert.That(_heard, Is.Empty);
            _saved.vibration = true;
            haptics.PlayLater(HapticPulse.Light, 1f);
            haptics.Tick(0.9f);
            Assert.That(_heard, Is.Empty);
            haptics.Tick(0.2f);
            haptics.Tick(5f);
            Assert.That(_heard, Is.EqualTo(new[] { HapticPulse.Light }), "once");

            var mute = new Haptics(null, () => _saved);
            mute.Play(HapticPulse.Medium);
            Assert.That(mute.Played(HapticPulse.Medium), Is.EqualTo(1));
        }

        /// <summary>In the game: running answers nothing, a bank answers with its own pulse.</summary>
        [Test]
        public void StepsNeverAnswerAndABankDoes()
        {
            // So high that no level is gained on the way; the arrival has given its own answer before he runs.
            Stage.SetLevel(40);
            Session.OpenHall("S0");
            Stage.Run(1.5f);
            var pulses = new[] { HapticPulse.Light, HapticPulse.Medium, HapticPulse.Double, HapticPulse.Heavy };
            int[] before = pulses.Select(Session.Haptics.Played).ToArray();
            Stage.Stick(0f, 1f);
            long steps = Session.Steps;
            Stage.Run(0.6f);
            Assert.That(Session.Steps, Is.GreaterThan(steps), "he runs");
            Assert.That(pulses.Select(Session.Haptics.Played), Is.EqualTo(before), "light, medium, double, heavy");
            Stage.LetGo();
            Bank();
            Assert.That(Session.Haptics.Played(HapticPulse.Double), Is.EqualTo(before[2] + 1), "a bank");
        }

        private Haptics Make()
        {
            _heard.Clear();
            _saved.vibration = true;
            return new Haptics(_heard.Add, () => _saved);
        }
    }
}
