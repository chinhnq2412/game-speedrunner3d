using System;
using System.Collections;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>T9, the Overdrive part, and what the coach marks and the new settings are in the saved game.</summary>
    public sealed class OverdriveTests
    {
        private const int Built = 1;

        /// <summary>Level and sparks go to 0 and the tier rises, in one change. Everything else stays (GDD.md section 7, check 12).</summary>
        [Test]
        public void OnlyLevelSparksAndTierChange()
        {
            ProgressData data = Rich();
            ProgressData before = Rich();
            Assert.That(ProgressRules.TryOverdrive(data, Built), Is.True);
            Assert.That(data.level, Is.EqualTo(0));
            Assert.That(data.sparks, Is.EqualTo(0.0));
            Assert.That(data.overdrive, Is.EqualTo(1));
            before.level = 0;
            before.sparks = 0.0;
            before.overdrive = 1;
            Assert.That(Difference(before, data), Is.Empty);
        }

        /// <summary>Tier 1 asks for level 21, is there once, and never during a run. A refusal changes nothing.</summary>
        /// <param name="level">Level of Tavi.</param>
        /// <param name="tier">Tier he has.</param>
        /// <param name="running">A run is open.</param>
        /// <param name="built">Tiers of the version.</param>
        /// <param name="taken">It is taken.</param>
        [TestCase(20, 0, false, 1, false)]
        [TestCase(21, 0, false, 1, true)]
        [TestCase(30, 0, false, 1, true)]
        [TestCase(30, 0, true, 1, false)]
        [TestCase(30, 0, false, 0, false)]
        [TestCase(60, 1, false, 1, false)]
        [TestCase(27, 1, false, 5, false)]
        [TestCase(28, 1, false, 5, true)]
        [TestCase(60, 5, false, 9, false)]
        public void ItAsksForItsLevel(int level, int tier, bool running, int built, bool taken)
        {
            ProgressData data = Rich();
            data.level = level;
            data.overdrive = tier;
            data.openRun = running;
            Assert.That(ProgressRules.TryOverdrive(data, built), Is.EqualTo(taken));
            Assert.That(data.level, Is.EqualTo(taken ? 0 : level));
            Assert.That(data.overdrive, Is.EqualTo(taken ? tier + 1 : tier));
            Assert.That(data.sparks, Is.EqualTo(taken ? 0.0 : 7.5));
        }

        /// <summary>The interface learns the level of the next tier, and 0 when there is none.</summary>
        /// <param name="tier">Tier Tavi has.</param>
        /// <param name="built">Tiers of the version.</param>
        /// <param name="level">Level the next one asks for.</param>
        [TestCase(0, 1, 21)]
        [TestCase(1, 1, 0)]
        [TestCase(1, 5, 28)]
        [TestCase(5, 5, 0)]
        [TestCase(5, 9, 0)]
        public void TheNextTierIsKnown(int tier, int built, int level)
        {
            Assert.That(ProgressRules.NextOverdriveLevel(new ProgressData { overdrive = tier }, built), Is.EqualTo(level));
        }

        /// <summary>After tier 1 a step gives 1.3 times as many sparks, whatever is worn.</summary>
        [Test]
        public void StepsGiveMoreForGood()
        {
            ProgressData data = Rich();
            double before = ProgressRules.SparksPerStep(data, 2);
            ProgressRules.TryOverdrive(data, Built);
            Assert.That(ProgressRules.SparksPerStep(data, 2), Is.EqualTo(1.3 * before).Within(1e-9));
        }

        /// <summary>A coach mark is over once; marks that do not exist change nothing.</summary>
        [Test]
        public void ACoachMarkIsOverOnce()
        {
            var data = new ProgressData();
            Assert.That(ProgressRules.SeeTip(data, 1), Is.True);
            Assert.That(ProgressRules.SeeTip(data, 1), Is.False);
            Assert.That(ProgressRules.SeeTip(data, 7), Is.True);
            Assert.That(ProgressRules.SeeTip(data, 0), Is.False);
            Assert.That(ProgressRules.SeeTip(data, 8), Is.False);
            Assert.That(ProgressRules.SeeTip(data, 40), Is.False);
            Assert.That(data.tips, Is.EqualTo(0b1000001));
            data.dragged = true;
            ProgressRules.ShowTips(data);
            Assert.That(data.tips, Is.EqualTo(0));
            Assert.That(data.dragged, Is.False, "the mark about the camera comes again as well");
        }

        /// <summary>Values out of their limits come back into them, and good ones stay.</summary>
        [Test]
        public void ADamagedSaveIsRepaired()
        {
            var data = new ProgressData { tips = -1, overdriveNotice = 9, textSize = 7, buttonSize = -3, jumpSide = 5 };
            ProgressRules.Repair(data);
            Assert.That(data.tips, Is.EqualTo((1 << ProgressRules.TipCount) - 1));
            Assert.That(data.overdriveNotice, Is.EqualTo(GearTable.OverdriveCount));
            Assert.That(data.textSize, Is.EqualTo(2));
            Assert.That(data.buttonSize, Is.EqualTo(0));
            Assert.That(data.jumpSide, Is.EqualTo(1));
            ProgressData good = Rich();
            ProgressRules.Repair(good);
            Assert.That(Difference(Rich(), good), Is.Empty);
        }

        private static ProgressData Rich()
        {
            var data = new ProgressData
            {
                level = 24, sparks = 7.5, medals = 37, sneakers = 4, trails = 3, trailWorn = 2, runNumber = 41, hallVisits = 12, firstBank = true, firstResult = true,
                tips = 21, overdriveNotice = 1, dragged = true, textSize = 2, buttonSize = 1, jumpSide = 1, vibration = false, safetyBar = true, calmDangers = true,
                clearDangers = true, soundCaptions = true, language = "vi", crew = 1, sound = 0.5f
            };
            data.zones[0].cleared = true;
            data.zones[0].bestTime = 21.5f;
            data.zones[1].visits = 6;
            return data;
        }

        // Every field, also those that come later: a new one that is forgotten somewhere shows up here.
        private static string Difference(object wanted, object found)
        {
            foreach (FieldInfo field in wanted.GetType().GetFields(BindingFlags.Instance | BindingFlags.Public))
            {
                object a = field.GetValue(wanted);
                object b = field.GetValue(found);
                if (a is Array list)
                {
                    IEnumerator other = ((Array)b).GetEnumerator();
                    foreach (object item in list)
                    {
                        other.MoveNext();
                        string inner = Difference(item, other.Current);
                        if (inner.Length > 0)
                        {
                            return field.Name + "." + inner;
                        }
                    }
                }
                else if (!Equals(a, b))
                {
                    return field.Name + ": " + a + " is " + b;
                }
            }

            return string.Empty;
        }
    }
}
