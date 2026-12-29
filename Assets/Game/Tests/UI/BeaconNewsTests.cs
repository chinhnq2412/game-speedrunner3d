using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>Each beacon of zone 9 is told once. Needs no engine.</summary>
    public sealed class BeaconNewsTests
    {
        private BeaconNews _news;

        /// <summary>Begins with the first picture of the game still to come.</summary>
        [SetUp]
        public void Begin()
        {
            _news = new BeaconNews();
        }

        /// <summary>A model that nobody has filled never tells anything.</summary>
        [Test]
        public void AnEmptyModelTellsNothing()
        {
            HudModel model = default;
            for (int i = 0; i < 5; i++)
            {
                Assert.That(_news.Tick(model.Beacon, false), Is.False);
            }
        }

        /// <summary>Each of the five is told in the picture in which it lights up, and in no other one.</summary>
        [Test]
        public void EachBeaconIsToldOnce()
        {
            _news.Tick(0, false);
            for (int beacon = 1; beacon <= 5; beacon++)
            {
                Assert.That(_news.Tick(beacon, false), Is.True, "beacon " + beacon);
                Assert.That(_news.Tick(beacon, false), Is.False, "beacon " + beacon + " again");
            }
        }

        /// <summary>What is lit in the first picture, or while the game loads, was lit before.</summary>
        [Test]
        public void AfterALoadNothingIsNew()
        {
            Assert.That(_news.Tick(3, false), Is.False, "the first picture");
            Assert.That(_news.Tick(4, false), Is.True, "the next one is new");
            Begin();
            _news.Tick(0, true);
            Assert.That(_news.Tick(2, true), Is.False, "while it loads");
            Assert.That(_news.Tick(2, false), Is.False, "after it");
            Assert.That(_news.Tick(3, false), Is.True);
        }

        /// <summary>A new run tells its beacons again, and going back to the first one is no news.</summary>
        [Test]
        public void ANewRunTellsThemAgain()
        {
            _news.Tick(0, false);
            _news.Tick(1, false);
            _news.Tick(2, false);
            Assert.That(_news.Tick(0, false), Is.False, "the hall");
            Assert.That(_news.Tick(1, false), Is.True, "the first one of the new run");
        }
    }
}
