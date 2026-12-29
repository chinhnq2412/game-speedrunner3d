using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// Zone 9 in the HUD: the battery in the place of the Safety bar, a bar that falls out of it, and the line for each beacon. Needs the engine,
    /// but no scene.
    /// </summary>
    public sealed class BatteryChipTests
    {
        private const string Battery = "Screen/Hud/Battery", Lost = Battery + "/Lost", Safety = "Screen/Hud/Safety", Toast = "Screen/Feedback/Toast";

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>The battery has the place of the Safety bar in zone 9, and nothing changes in the hall and in the other zones.</summary>
        /// <param name="full">Bars at the start: 3, or 4 with the Safety bar.</param>
        [TestCase(3)]
        [TestCase(4)]
        public void TheBatteryStandsInZoneNineOnly(int full)
        {
            Build("en");
            _bench.Model.Safety = full == 4 ? 1 : 0;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Battery), Is.False, "the hall");
            GoTo(AreaId.Zone8);
            Assert.That(_bench.Shown(Battery), Is.False, "another zone");
            Assert.That(_bench.Shown(Safety), Is.EqualTo(full == 4), "its chip is as before");

            GoToTheLastZone(full);
            Assert.That(_bench.Shown(Battery), Is.True);
            Assert.That(_bench.Shown(Safety), Is.False, "one of them in one place");
            Assert.That(_bench.Shown(Lost), Is.False);
            Rect drawn = _bench.PlaceOf(_bench.Find(Battery));
            UiRect place = _bench.Ui.Layout.Safety;
            Assert.That(drawn.x, Is.EqualTo(place.X).Within(4f));
            Assert.That(drawn.y, Is.EqualTo(place.Y).Within(4f));
            Assert.That(drawn.width, Is.EqualTo(place.W).Within(4f));
            Rect bars = _bench.PlaceOf(_bench.Find(Battery + "/Bars"));
            Assert.That(bars.xMin, Is.GreaterThanOrEqualTo(drawn.xMin + UiTokens.Stroke), "it lies on its plate");
            Assert.That(bars.xMax, Is.LessThanOrEqualTo(drawn.xMax - UiTokens.Stroke), "it lies on its plate");
            Assert.That(bars.yMin, Is.GreaterThanOrEqualTo(drawn.yMin + UiTokens.Stroke), "it lies on its plate");
            Assert.That(bars.yMax, Is.LessThanOrEqualTo(drawn.yMax - UiTokens.Stroke), "it lies on its plate");

            GoTo(AreaId.Hall);
            Assert.That(_bench.Shown(Battery), Is.False, "back in the hall");
        }

        /// <summary>A lost bar falls down out of the battery and is gone after 0.3 s.</summary>
        [Test]
        public void ALostBarFallsOut()
        {
            Build("en");
            GoToTheLastZone(3);
            _bench.Model.Bars = 2;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Lost), Is.True);
            float high = _bench.PlaceOf(_bench.Find(Lost)).y;
            _bench.Frames(1);
            float lower = _bench.PlaceOf(_bench.Find(Lost)).y;
            Assert.That(lower, Is.GreaterThan(high), "it falls");
            _bench.Frames(1);
            Assert.That(_bench.PlaceOf(_bench.Find(Lost)).y - lower, Is.GreaterThan(lower - high), "faster and faster");
            _bench.Frames(2);
            Assert.That(_bench.Shown(Lost), Is.False);
        }

        /// <summary>The knock-out takes the HUD away: the lost bar waits in its place and falls when the HUD is back.</summary>
        [Test]
        public void TheBarFallsWhenTheHudIsBack()
        {
            Build("en");
            GoToTheLastZone(3);
            float rest = _bench.PlaceOf(_bench.Find(Battery + "/Bars")).y;
            _bench.Model.Phase = RunPhase.KnockOut;
            _bench.Model.Bars = 2;
            _bench.Frames(6);
            Assert.That(_bench.Shown(Battery), Is.False);
            _bench.Model.Phase = RunPhase.Arrival;
            _bench.Frames(4);
            Assert.That(_bench.Find(Lost).gameObject.activeSelf, Is.True);
            Assert.That(_bench.PlaceOf(_bench.Find(Lost)).y, Is.EqualTo(rest).Within(0.01f), "it waits");
            int pictures = 0;
            while (!(_bench.PlaceOf(_bench.Find(Lost)).y > rest + 0.01f) && pictures < 20)
            {
                _bench.Frames(1);
                pictures++;
            }

            Assert.That(_bench.Shown(Lost), Is.True, "now it falls and is seen");
            _bench.Frames(4);
            Assert.That(_bench.Shown(Lost), Is.False);
            Assert.That(_bench.Shown(Battery), Is.True);
        }

        /// <summary>With Less motion the bar is just gone.</summary>
        [Test]
        public void WithLessMotionNothingFalls()
        {
            ProgressData data = UiBench.Rich();
            data.lessMotion = true;
            _bench = new UiBench("en", data);
            GoToTheLastZone(3);
            _bench.Model.Bars = 2;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Lost), Is.False);
            Assert.That(_bench.Shown(Battery), Is.True);
        }

        /// <summary>Each beacon is told once, for 1.2 s, with its number and how many there are; and the line has room in every text size.</summary>
        /// <param name="language">Language.</param>
        /// <param name="textSize">Setting Text size, 0 to 2.</param>
        /// <param name="second">What the second beacon says.</param>
        [TestCase("en", 0, "Beacon 2 of 5")]
        [TestCase("vi", 0, "Trạm 2 trên 5")]
        [TestCase("en", 2, "Beacon 2 of 5")]
        [TestCase("vi", 2, "Trạm 2 trên 5")]
        public void EachBeaconIsToldOnce(string language, int textSize, string second)
        {
            Build(language, textSize);
            GoToTheLastZone(3);
            _bench.Model.Beacons = 5;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Toast), Is.False);
            _bench.Model.Beacon = 1;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Toast), Is.True);
            _bench.Frames(13);
            Assert.That(_bench.Shown(Toast), Is.False, "1.2 s");

            _bench.Model.Beacon = 2;
            _bench.Frames(1);
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo(second));
            _bench.AssertTextsFit(Toast, "beacon");
            _bench.AssertTextsStandOut(Toast, "beacon");
            _bench.Frames(10);
            Assert.That(_bench.Shown(Toast), Is.True, "still there after 1.1 s");
            _bench.Frames(3);
            Assert.That(_bench.Shown(Toast), Is.False);

            // Tavi is knocked out and comes back to the beacon.
            _bench.Model.Phase = RunPhase.KnockOut;
            _bench.Model.Bars = 2;
            _bench.Frames(6);
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Frames(6);
            Assert.That(_bench.Shown(Toast), Is.False, "it was lit already");
        }

        /// <summary>A beacon that was lit when the game was loaded is no news, and another line has its old text and time.</summary>
        [Test]
        public void ALoadedBeaconIsNoNews()
        {
            Build("en");
            _bench.Model.Phase = RunPhase.Loading;
            _bench.Model.Beacon = 3;
            _bench.Model.Beacons = 5;
            _bench.Frames(2);
            GoToTheLastZone(3);
            Assert.That(_bench.Shown(Toast), Is.False);
            _bench.Model.Beacon = 4;
            _bench.Frames(1);
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo("Beacon 4 of 5"));
            _bench.Save.ApplySettings(data => data.language = "vi");
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo("Trạm 4 trên 5"), "in the language of the player");
            _bench.Model.SaveNotice = 1;
            _bench.Frames(20);
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo(TextSource.Table("vi").Get(TextIds.SaveNotice[0])));
            Assert.That(_bench.Shown(Toast), Is.True, "2.4 s for a line without numbers");
        }

        /// <summary>A picture of zone 9 in which nothing changes allocates nothing, and neither does a bar on its way down.</summary>
        [Test]
        public void ZoneNineAllocatesNothing()
        {
            Build("en");
            GoToTheLastZone(4);
            _bench.Model.Beacon = 2;
            _bench.Model.Beacons = 5;
            _bench.Frames(30);
            Assert.That(() => _bench.Ui.Show(_bench.Model), Is.Not.AllocatingGCMemory());
            _bench.Model.Bars = 3;
            _bench.Frames(1);
            Assert.That(() => _bench.Ui.Show(_bench.Model), Is.Not.AllocatingGCMemory(), "a bar falls");
        }

        private void Build(string language, int textSize = 0)
        {
            ProgressData data = UiBench.Rich();
            data.textSize = textSize;
            _bench = new UiBench(language, data);
        }

        private void GoTo(AreaId area)
        {
            _bench.Model.Phase = area == AreaId.Hall ? RunPhase.Hall : RunPhase.Zone;
            _bench.Model.Area = area;
            _bench.Model.Bars = 0;
            _bench.Model.BarsFull = 0;
            _bench.Frames(3);
        }

        private void GoToTheLastZone(int full)
        {
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone9;
            _bench.Model.Bars = full;
            _bench.Model.BarsFull = full;
            _bench.Frames(3);
        }
    }
}
