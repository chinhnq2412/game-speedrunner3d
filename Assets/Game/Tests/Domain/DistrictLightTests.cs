using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The windows of Station Row light up block by block after the first Overdrive, each later tier lights its own district, and they stay so.</summary>
    public sealed class DistrictLightTests
    {
        private const float Frame = 1f / 60f;

        /// <summary>
        /// The number of a step stays away from the two values that windows have without one, and from the alphas from 25 to 228 of what
        /// glows a little in other models: the shader would take those for windows.
        /// </summary>
        [Test]
        public void TheNumbersOfTheStepsAreFree()
        {
            var seen = new HashSet<byte>();
            for (int step = 1; step <= DistrictLight.LastStep; step++)
            {
                byte glows = DistrictLight.AlphaOf(step, true);
                byte dark = DistrictLight.AlphaOf(step, false);
                Assert.That(seen.Add(glows) && seen.Add(dark), Is.True, "step " + step + " has numbers of its own");
                Assert.That(glows, Is.InRange(1, 24));
                Assert.That(dark, Is.InRange(229, 254));
            }

            Assert.Throws<ArgumentOutOfRangeException>(() => DistrictLight.AlphaOf(0, true));
            Assert.Throws<ArgumentOutOfRangeException>(() => DistrictLight.AlphaOf(DistrictLight.LastStep + 1, false));
        }

        /// <summary>The shader has the limits of these numbers written into it.</summary>
        [Test]
        public void TheShaderKnowsTheSameSteps()
        {
            string core = File.ReadAllText(Path.Combine(AreaReader.DataFolder(), "..", "Shaders", "SRCore.hlsl"));
            string glows = (DistrictLight.AlphaOf(DistrictLight.LastStep, true) + 0.5f).ToString("0.0", CultureInfo.InvariantCulture);
            string dark = (DistrictLight.AlphaOf(DistrictLight.LastStep, false) - 0.5f).ToString("0.0", CultureInfo.InvariantCulture);
            Assert.That(core, Does.Contain("step(0.5, code) * step(code, " + glows + ")"));
            Assert.That(core, Does.Contain("step(" + dark + ", code) * step(code, 254.5)"));
        }

        /// <summary>The nearest block is the first, every step has about as many, and what the fog hides comes last.</summary>
        [Test]
        public void TheBlocksLightUpFromTheHallOutwards()
        {
            // 40 blocks in sight in no order, and four behind the fog.
            float[] away = Enumerable.Range(0, 40).Select(i => 80f + (i * 7 % 40) * 3f).Concat(new[] { 200f, 240f, 300f, 350f }).ToArray();
            int[] steps = DistrictLight.StepsOf(away, 200f);
            for (int a = 0; a < 40; a++)
            {
                for (int b = 0; b < 40; b++)
                {
                    Assert.That(away[a] < away[b] && steps[a] > steps[b], Is.False, away[a] + " m after " + away[b] + " m");
                }
            }

            int[] each = Enumerable.Range(1, DistrictLight.Steps).Select(step => steps.Take(40).Count(found => found == step)).ToArray();
            Assert.That(each.Min(), Is.EqualTo(2), "blocks of a step");
            Assert.That(each.Max(), Is.EqualTo(3), "blocks of a step");
            Assert.That(steps.Skip(40), Is.All.EqualTo(DistrictLight.Steps), "behind the fog");
            Assert.That(DistrictLight.StepsOf(new float[0], 200f), Is.Empty);
        }

        /// <summary>UI_DESIGN.md section 7: 0 to 800 ms nothing yet, 800 to 1600 ms the district lights up, and then it stays.</summary>
        [Test]
        public void ItLightsUpBetween800And1600Milliseconds()
        {
            var city = new DistrictLight();
            city.Tick(0, Frame);
            Assert.That(city.Lit, Is.Zero, "before");
            float before = 0f;
            for (int frame = 0; frame <= 600; frame++)
            {
                city.Tick(1, Frame);
                float at = frame * Frame;
                float share = Math.Min(1f, Math.Max(0f, (at - 0.8f) / 0.8f));
                Assert.That(city.Lit, Is.EqualTo(share * DistrictLight.Steps).Within(0.02f), "at " + at + " s");
                Assert.That(city.Lit, Is.GreaterThanOrEqualTo(before));
                before = city.Lit;
            }

            Assert.That(city.Lit, Is.EqualTo((float)DistrictLight.Steps), "for good");
        }

        /// <summary>A saved game with an Overdrive shows the lit town at once; one that begins anew shows it dark at once and can light it again.</summary>
        [Test]
        public void ASavedGameShowsItAtOnce()
        {
            var city = new DistrictLight();
            city.Tick(1, Frame);
            Assert.That(city.Lit, Is.EqualTo((float)DistrictLight.Steps), "loaded");
            city.Tick(0, Frame);
            Assert.That(city.Lit, Is.Zero, "begun anew");
            city.Tick(1, Frame);
            Assert.That(city.Lit, Is.Zero, "the next Overdrive starts from the dark town");
            for (int frame = 0; frame < 100; frame++)
            {
                city.Tick(1, Frame);
            }

            Assert.That(city.Lit, Is.EqualTo((float)DistrictLight.Steps));
        }

        /// <summary>A later tier leaves the districts before it lit, waits its 0.8 s, and lights its own one and no other.</summary>
        /// <param name="tier">The tier that is taken now.</param>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void ALaterTierLightsItsOwnDistrict(int tier)
        {
            var city = new DistrictLight();
            city.Tick(tier - 1, Frame);
            Assert.That(city.Lit, Is.EqualTo((float)DistrictLight.StepOf(tier - 1)), "loaded");
            for (int frame = 0; frame <= 150; frame++)
            {
                city.Tick(tier, Frame);
                float share = Math.Min(1f, Math.Max(0f, (frame * Frame - 0.8f) / 0.8f));
                Assert.That(city.Lit, Is.EqualTo(DistrictLight.StepOf(tier - 1) + share).Within(0.01f), "frame " + frame);
            }

            Assert.That(city.Lit, Is.EqualTo((float)DistrictLight.StepOf(tier)));
            for (int zone = 0; zone <= 9; zone++)
            {
                int district = DistrictLight.DistrictOf(zone);
                Assert.That(DistrictLight.StepOf(district) <= city.Lit, Is.EqualTo(district <= tier), "zone " + zone);
            }

            city.Tick(0, Frame);
            Assert.That(city.Lit, Is.Zero, "begun anew");
        }

        /// <summary>Two zones a district and zone 9 alone (LEVEL_DESIGN.md section 2), and a build offers a tier when its district is there.</summary>
        [Test]
        public void EveryTierHasItsZones()
        {
            Assert.That(Enumerable.Range(0, 10).Select(DistrictLight.DistrictOf), Is.EqualTo(new[] { 1, 1, 1, 2, 2, 3, 3, 4, 4, 5 }));
            Assert.That(Enumerable.Range(1, 9).Select(DistrictLight.TiersUpTo), Is.EqualTo(new[] { 1, 1, 1, 2, 2, 3, 3, 4, 5 }));
            Assert.That(DistrictLight.Districts, Is.EqualTo(GearTable.OverdriveCount));
            Assert.That(DistrictLight.StepOf(DistrictLight.Districts), Is.EqualTo(DistrictLight.LastStep));
        }
    }
}
