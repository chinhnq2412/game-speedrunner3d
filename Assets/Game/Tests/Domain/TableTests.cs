using NUnit.Framework;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>T1 and T2: the tables of speed, sparks, gear and prizes. How amounts are written is in the tests of the interface.</summary>
    public sealed class TableTests
    {
        /// <summary>Speed of a level in m/s and km/h.</summary>
        /// <param name="level">Level.</param>
        /// <param name="speed">Metres per second.</param>
        /// <param name="kmh">Whole km/h.</param>
        [TestCase(0, 6f, 22)]
        [TestCase(1, 6.35f, 23)]
        [TestCase(10, 9.5f, 34)]
        [TestCase(20, 13f, 47)]
        [TestCase(40, 20f, 72)]
        [TestCase(52, 24f, 86)]
        [TestCase(60, 24f, 86)]
        public void SpeedOfALevel(int level, float speed, int kmh)
        {
            Assert.That(SpeedLadder.TopSpeed(level), Is.EqualTo(speed).Within(1e-4f));
            Assert.That(SpeedLadder.KmH(level), Is.EqualTo(kmh));
        }

        /// <summary>Cost to leave a level and all sparks up to it.</summary>
        /// <param name="level">Level.</param>
        /// <param name="cost">Sparks to the next level.</param>
        /// <param name="total">Sparks from level 0.</param>
        [TestCase(0, 20, 0)]
        [TestCase(1, 24, 20)]
        [TestCase(2, 29, 44)]
        [TestCase(3, 35, 73)]
        [TestCase(4, 43, 108)]
        [TestCase(5, 52, 151)]
        [TestCase(8, 92, -1)]
        [TestCase(10, 135, 545)]
        [TestCase(12, 197, -1)]
        [TestCase(15, 349, 1566)]
        [TestCase(16, 422, -1)]
        [TestCase(20, 905, 4214)]
        [TestCase(21, 1095, 5119)]
        [TestCase(25, 2348, 11083)]
        [TestCase(30, 6090, 28901)]
        [TestCase(40, 40968, 194989)]
        public void CostOfALevel(int level, int cost, int total)
        {
            Assert.That(SparkTable.Cost(level), Is.EqualTo(cost));
            if (total >= 0)
            {
                Assert.That(SparkTable.Total(level), Is.EqualTo(total));
            }
        }

        /// <summary>Sparks above the cost carry over, also over several levels, and stop at the last level.</summary>
        [Test]
        public void SparksCarryOver()
        {
            int level = 0;
            double sparks = 0.0;
            Assert.That(SparkTable.Add(ref level, ref sparks, 50.0), Is.EqualTo(2));
            Assert.That(level, Is.EqualTo(2));
            Assert.That(sparks, Is.EqualTo(6.0).Within(1e-9));
            level = SpeedLadder.MaxLevel - 1;
            sparks = 0.0;
            Assert.That(SparkTable.Add(ref level, ref sparks, 1e12), Is.EqualTo(1));
            Assert.That(level, Is.EqualTo(SpeedLadder.MaxLevel));
            Assert.That(sparks, Is.EqualTo(0.0));
            Assert.That(SparkTable.Add(ref level, ref sparks, 100.0), Is.EqualTo(0));
        }

        /// <summary>Broken sparks change nothing.</summary>
        /// <param name="gain">The broken number.</param>
        [TestCase(-5.0)]
        [TestCase(double.NaN)]
        [TestCase(double.PositiveInfinity)]
        public void BrokenSparksAreIgnored(double gain)
        {
            int level = 3;
            double sparks = 7.0;
            Assert.That(SparkTable.Add(ref level, ref sparks, gain), Is.EqualTo(0));
            Assert.That(level, Is.EqualTo(3));
            Assert.That(sparks, Is.EqualTo(7.0));
        }

        /// <summary>Sneakers: name, sparks and price.</summary>
        /// <param name="pair">Number of the pair.</param>
        /// <param name="name">Name.</param>
        /// <param name="sparks">Sparks of a step.</param>
        /// <param name="price">Medals.</param>
        [TestCase(1, "Doorstep Daps", 1, 0)]
        [TestCase(2, "Parcel Hoppers", 2, 4)]
        [TestCase(3, "Zigzag Soles", 3, 30)]
        [TestCase(4, "Popcorn Treads", 4, 110)]
        [TestCase(5, "Lantern Lo-Tops", 6, 320)]
        [TestCase(6, "Thunder Socks", 8, 800)]
        [TestCase(7, "Comet Clogs", 11, 1400)]
        [TestCase(8, "Grand Glowsoles", 15, 2400)]
        public void Sneakers(int pair, string name, int sparks, int price)
        {
            Assert.That(GearTable.SneakerName(pair), Is.EqualTo(name));
            Assert.That(GearTable.SneakerSparks(pair), Is.EqualTo(sparks));
            Assert.That(GearTable.SneakerPrice(pair), Is.EqualTo(price));
            Assert.That(GearTable.SneakerCount, Is.EqualTo(8));
        }

        /// <summary>Trails: factor and price.</summary>
        /// <param name="trail">Number of the trail.</param>
        /// <param name="factor">Factor.</param>
        /// <param name="price">Medals.</param>
        [TestCase(0, 1.0, 0)]
        [TestCase(1, 1.1, 12)]
        [TestCase(2, 1.2, 60)]
        [TestCase(3, 1.3, 200)]
        [TestCase(4, 1.45, 500)]
        [TestCase(5, 1.6, 1000)]
        [TestCase(6, 1.8, 1900)]
        public void Trails(int trail, double factor, int price)
        {
            Assert.That(GearTable.TrailFactor(trail), Is.EqualTo(factor));
            Assert.That(GearTable.TrailPrice(trail), Is.EqualTo(price));
        }

        /// <summary>Overdrive tiers: level and factor.</summary>
        /// <param name="tier">Tier.</param>
        /// <param name="level">Level it asks for.</param>
        /// <param name="factor">Factor.</param>
        [TestCase(1, 21, 1.3)]
        [TestCase(2, 28, 1.7)]
        [TestCase(3, 35, 2.2)]
        [TestCase(4, 42, 2.8)]
        [TestCase(5, 49, 3.5)]
        public void Overdrive(int tier, int level, double factor)
        {
            Assert.That(GearTable.OverdriveLevel(tier), Is.EqualTo(level));
            Assert.That(GearTable.OverdriveFactor(tier), Is.EqualTo(factor));
        }

        /// <summary>Prize and head start fee of a zone.</summary>
        /// <param name="zone">Zone.</param>
        /// <param name="prize">Medals.</param>
        /// <param name="fee">Medals.</param>
        [TestCase(0, 0, 0)]
        [TestCase(1, 1, 0)]
        [TestCase(2, 3, 1)]
        [TestCase(3, 8, 2)]
        [TestCase(4, 16, 4)]
        [TestCase(5, 30, 6)]
        [TestCase(6, 55, 11)]
        [TestCase(7, 90, 18)]
        [TestCase(8, 140, 28)]
        [TestCase(9, 300, 60)]
        public void PrizesAndFees(int zone, int prize, int fee)
        {
            Assert.That(GearTable.Prize(zone), Is.EqualTo(prize));
            Assert.That(GearTable.HeadStartFee(zone), Is.EqualTo(fee));
        }

        /// <summary>The hint in front of a zone.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="zone">Zone.</param>
        /// <param name="hint">0 ready, 1 risky, 2 too fast.</param>
        [TestCase(0, 1, 1)]
        [TestCase(1, 1, 0)]
        [TestCase(2, 2, 2)]
        [TestCase(3, 2, 1)]
        [TestCase(4, 2, 0)]
        [TestCase(3, 3, 2)]
        [TestCase(7, 3, 1)]
        [TestCase(8, 3, 0)]
        [TestCase(4, 4, 2)]
        [TestCase(5, 4, 1)]
        [TestCase(12, 4, 0)]
        [TestCase(15, 5, 1)]
        [TestCase(21, 6, 1)]
        [TestCase(25, 7, 2)]
        [TestCase(36, 8, 0)]
        [TestCase(40, 9, 1)]
        [TestCase(44, 9, 0)]
        public void Hint(int level, int zone, int hint)
        {
            Assert.That(SpeedLadder.Hint(level, zone), Is.EqualTo(hint));
        }

        /// <summary>Twenty fixed steps are one step of the foot; standing does not count and loses nothing.</summary>
        [Test]
        public void StepClockCountsWholeTicks()
        {
            var clock = new StepClock();
            int steps = 0;
            for (int i = 0; i < 60 * 60; i++)
            {
                steps += clock.Tick(true, Rig.Step) ? 1 : 0;
            }

            Assert.That(steps, Is.EqualTo(180));
            for (int i = 0; i < 19; i++)
            {
                Assert.That(clock.Tick(true, Rig.Step), Is.False);
            }

            Assert.That(clock.Tick(false, Rig.Step), Is.False);
            Assert.That(clock.Tick(true, 0f), Is.False);
            Assert.That(clock.Tick(true, Rig.Step), Is.True);
        }
    }
}
