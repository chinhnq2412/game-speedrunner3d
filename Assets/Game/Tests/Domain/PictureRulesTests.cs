using NUnit.Framework;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The picture on slow and fast phones: when it gets coarser, when finer, and how many pictures a second are asked for.</summary>
    public sealed class PictureRulesTests
    {
        private const float Even = 1f / 45f, Missed = 1f / 30f;

        /// <summary>What the game asks for on the screens that phones have, and what a fast phone gets where that is cut down.</summary>
        /// <param name="hertz">Rate of the screen.</param>
        /// <param name="shown">Pictures a second that the screen makes of the usual 60.</param>
        /// <param name="fast">What a fast phone is asked for.</param>
        [TestCase(60.0, 60.0, 60)]
        [TestCase(59.94, 59.94, 60)]
        [TestCase(60.0002, 60.0002, 60)]
        [TestCase(90.0, 45.0, 90)]
        [TestCase(120.0, 60.0, 60)]
        [TestCase(144.0, 48.0, 72)]
        [TestCase(165.0, 55.0, 83)]
        [TestCase(240.0, 60.0, 60)]
        public void EveryScreenGetsAnEvenRate(double hertz, double shown, int fast)
        {
            var rules = new PictureRules();
            rules.SetScreen(hertz);
            Assert.That(rules.Rate, Is.EqualTo(PictureRules.UsualRate), "nobody begins with the fast rate");
            Assert.That(1.0 / rules.Interval, Is.EqualTo(shown).Within(0.1));
            Assert.That(PictureRules.FastRate(hertz), Is.EqualTo(fast));
        }

        /// <summary>The first phone of the owner on Tumble Hill: 25 ms for a picture that may take 22. Two seconds later the picture is coarser.</summary>
        [Test]
        public void ASlowChipGetsFewerPixels()
        {
            PictureRules rules = Phone();
            float after = MakeCoarse(rules);
            Assert.That(rules.Step, Is.EqualTo(2), "two steps at once: 25 ms are far over 22");
            Assert.That(rules.Fineness, Is.EqualTo(0.81f));
            Assert.That(after, Is.LessThan(3f));
            Assert.That(rules.Rate, Is.EqualTo(PictureRules.UsualRate));

            // That helps, and there it stays while he runs.
            Assert.That(Run(rules, 300f, 19f, 10f, 0), Is.EqualTo(0f));
            Assert.That(rules.Step, Is.EqualTo(2));
        }

        /// <summary>One late picture in a second, or one long wait, is no reason.</summary>
        [Test]
        public void AHitchChangesNothing()
        {
            PictureRules rules = Phone();
            for (int i = 0; i < 60; i++)
            {
                Assert.That(Run(rules, 1.2f, 21f, 10f, 45), Is.EqualTo(0f));
                Assert.That(rules.Look(0.5f, 21f, 10f, true, true), Is.False, "half a second of loading");
            }

            Assert.That(rules.Step, Is.EqualTo(0));
        }

        /// <summary>The app comes back from a call: a long picture, and half a second of late ones behind it. That says nothing about the phone.</summary>
        [Test]
        public void ComingBackChangesNothing()
        {
            PictureRules rules = Phone();
            for (int i = 0; i < 20; i++)
            {
                rules.Look(0.49f, 21f, 10f, true, false);
                for (int late = 0; late < 12; late++)
                {
                    Assert.That(rules.Look(1f / 25f, 21f, 10f, true, false), Is.False, "round " + i);
                }

                Run(rules, 2.5f, 21f, 10f, 0);
            }

            Assert.That(rules.Step, Is.EqualTo(0));
        }

        /// <summary>A processor that is late is not helped by a blurred picture, whether the chip is quick, busy or silent.</summary>
        /// <param name="chip">Milliseconds of the chip.</param>
        [TestCase(12f)]
        [TestCase(19f)]
        [TestCase(0f)]
        public void ASlowProcessorKeepsTheFinePicture(float chip)
        {
            PictureRules rules = Phone();
            Run(rules, 30f, chip, 30f, 2);
            Assert.That(rules.Step, Is.EqualTo(0));
        }

        /// <summary>A phone that allows its games only 30 pictures to save the battery: they are all late, and the chip is not the reason.</summary>
        [Test]
        public void ALimitOfThePhoneIsNoSlowChip()
        {
            PictureRules rules = Phone();
            Run(rules, 60f, 19f, 10f, 1);
            Assert.That(rules.Step, Is.EqualTo(0));

            // With a chip that is really too slow every picture is late as well.
            Run(rules, 5f, 27f, 10f, 1);
            Assert.That(rules.Step, Is.GreaterThan(0));
        }

        /// <summary>A phone that does not tell what its chip needs gets coarser as well: it is the likely reason.</summary>
        [Test]
        public void ASilentPhoneIsHelpedToo()
        {
            PictureRules rules = Phone();
            Run(rules, 30f, 0f, 10f, 3);
            Assert.That(rules.Step, Is.EqualTo(PictureRules.Steps - 1), "step by step to the last one, and no further");
        }

        /// <summary>A finer picture comes back in a quiet place only, after a while without a late second.</summary>
        [Test]
        public void TheFinePictureComesBackOnAPlaza()
        {
            PictureRules rules = Phone();
            MakeCoarse(rules);
            Run(rules, 60f, 15f, 10f, 0);
            Assert.That(rules.Step, Is.EqualTo(2), "not while he runs");
            float after = Run(rules, 5f, 15f, 10f, 0, true);
            Assert.That(rules.Step, Is.EqualTo(1));
            Assert.That(after, Is.LessThan(2f));
        }

        /// <summary>A short wait for the processor now and then does not keep the picture coarse for ever.</summary>
        [Test]
        public void AHitchDoesNotHoldTheFinePictureBack()
        {
            PictureRules rules = Phone();
            MakeCoarse(rules);
            for (int i = 0; i < 3; i++)
            {
                Run(rules, 20f, 15f, 10f, 0);
                Run(rules, 1f, 15f, 10f, 4);
            }

            Run(rules, 5f, 15f, 10f, 0, true);
            Assert.That(rules.Step, Is.EqualTo(1));
        }

        /// <summary>With a chip that is still busy nothing gets finer, however long it waits.</summary>
        [Test]
        public void ABusyChipStaysCoarse()
        {
            PictureRules rules = Phone();
            MakeCoarse(rules);
            Run(rules, 300f, 20.5f, 10f, 0, true);
            Assert.That(rules.Step, Is.EqualTo(2));
        }

        /// <summary>A try that fails is repeated later and later, so the picture does not go to and fro.</summary>
        [Test]
        public void AFailedTryWaitsLonger()
        {
            PictureRules rules = Phone();
            MakeCoarse(rules);
            float before = 0f;
            for (int i = 0; i < 4; i++)
            {
                float wait = Run(rules, 1000f, 15f, 10f, 0, true, true);
                Assert.That(rules.Step, Is.EqualTo(1), "try " + i);
                Assert.That(wait, Is.GreaterThan(1.6f * before), "try " + i);
                before = wait;
                Run(rules, 10f, 23f, 10f, 4, false, true);
                Assert.That(rules.Step, Is.EqualTo(2), "back after try " + i);
            }

            Assert.That(before, Is.GreaterThan(300f));
        }

        /// <summary>The same for who trains in the hall for minutes between a finer picture and the road on which it fails.</summary>
        [Test]
        public void TheHallDoesNotCountAsProof()
        {
            PictureRules rules = Phone();
            MakeCoarse(rules);
            float before = 0f;
            for (int i = 0; i < 3; i++)
            {
                float wait = Run(rules, 1000f, 15f, 10f, 0, true, true);
                Assert.That(wait, Is.GreaterThan(1.6f * before), "try " + i);
                before = wait;
                Run(rules, 40f, 19.5f, 10f, 0, true);
                Assert.That(rules.Step, Is.EqualTo(1), "nothing new in the hall, try " + i);
                Run(rules, 40f, 19.5f, 10f, 0, true);
                Run(rules, 10f, 23f, 10f, 4, false, true);
                Assert.That(rules.Step, Is.EqualTo(2), "back after try " + i);
            }
        }

        /// <summary>A strong phone with a screen of 90 leaves the 45 after a few seconds. It never does on a screen that shows 60 as it is.</summary>
        [Test]
        public void AStrongPhoneUsesItsScreen()
        {
            PictureRules rules = Phone();
            float after = Run(rules, 20f, 5f, 5f, 0, false, true);
            Assert.That(rules.Rate, Is.EqualTo(90));
            Assert.That(1.0 / rules.Interval, Is.EqualTo(90.0).Within(0.001));
            Assert.That(after, Is.InRange(4f, 7f));

            var usual = new PictureRules();
            usual.SetScreen(120.0);
            for (int i = 0; i < 6000; i++)
            {
                Assert.That(usual.Look(1f / 60f, 3f, 3f, true, true), Is.False);
            }
        }

        /// <summary>The phone of the owner is not strong enough for 90, in none of its zones: it keeps its even 45.</summary>
        [Test]
        public void AnOrdinaryPhoneKeepsItsRate()
        {
            PictureRules rules = Phone();
            Run(rules, 120f, 11.7f, 9f, 0, true);
            Assert.That(rules.Rate, Is.EqualTo(PictureRules.UsualRate));
        }

        /// <summary>Who cannot keep the fast rate goes back, tries once more after a longer time, and then never again.</summary>
        [Test]
        public void AFastRateThatFailsIsGivenUp()
        {
            PictureRules rules = Phone();
            for (int i = 0; i < 2; i++)
            {
                Run(rules, 40f, 5f, 5f, 0, false, true);
                Assert.That(rules.IsFast, Is.True, "try " + i);
                for (int frame = 0; frame < 400 && rules.IsFast; frame++)
                {
                    rules.Look(frame % 3 == 0 ? 1f / 45f : 1f / 90f, 12f, 5f, true, false);
                }

                Assert.That(rules.IsFast, Is.False, "back after try " + i);
                Assert.That(rules.Step, Is.EqualTo(0), "the picture stays fine");
            }

            Run(rules, 600f, 5f, 5f, 0);
            Assert.That(rules.IsFast, Is.False);
        }

        /// <summary>Behind the title screen nothing is drawn, so nothing is learnt there. The seconds before and behind it are not put together.</summary>
        [Test]
        public void AHiddenWorldTellsNothing()
        {
            PictureRules rules = Phone();
            for (int i = 0; i < 2000; i++)
            {
                Assert.That(rules.Look(i % 3 == 0 ? Missed : Even, 25f, 10f, false, true), Is.False);
            }

            for (int i = 0; i < 40; i++)
            {
                Run(rules, 1.3f, 25f, 10f, 3);
                rules.Look(Even, 25f, 10f, false, true);
            }

            Assert.That(rules.Step, Is.EqualTo(0), "never two seconds in a row");
        }

        /// <summary>A phone that saves power turns its screen down to 60: the rate follows, and the fineness stays.</summary>
        [Test]
        public void TheScreenMayChange()
        {
            PictureRules rules = Phone();
            Run(rules, 20f, 5f, 5f, 0, false, true);
            Assert.That(rules.Rate, Is.EqualTo(90));
            rules.SetScreen(60.0);
            Assert.That(rules.Rate, Is.EqualTo(60));
            Assert.That(1.0 / rules.Interval, Is.EqualTo(60.0).Within(0.001));
            rules.SetScreen(0.0);
            Assert.That(1.0 / rules.Interval, Is.EqualTo(60.0).Within(0.001), "nobody knows");
        }

        // The phone of the owner: a screen with 90.
        private static PictureRules Phone()
        {
            var rules = new PictureRules();
            rules.SetScreen(90.0);
            return rules;
        }

        // Tumble Hill on it: 25 ms for a picture, every fourth one late. Gives the seconds until the picture gets coarser.
        private static float MakeCoarse(PictureRules rules)
        {
            return Run(rules, 10f, 25f, 10f, 4, false, true);
        }

        // Plays for some seconds with every so many-th picture late (0 for none). Gives the time of the last change, 0 without one.
        private static float Run(PictureRules rules, float seconds, float chip, float processor, int lateEvery, bool quiet = false, bool untilChange = false)
        {
            float changed = 0f;
            int count = 0;
            for (float time = 0f; time < seconds;)
            {
                count++;
                float step = lateEvery > 0 && count % lateEvery == 0 ? Missed : (float)rules.Interval;
                time += step;
                if (!rules.Look(step, chip, processor, true, quiet))
                {
                    continue;
                }

                changed = time;
                if (untilChange)
                {
                    break;
                }
            }

            return changed;
        }
    }
}
