using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;

namespace SpeedRunner.Tests.UI
{
    /// <summary>The marker of a danger behind Tavi on the real interface: its place, its words and its beat. Needs the engine.</summary>
    public sealed class ChaseMarkerTests
    {
        private const string Marker = "Screen/World/ChaseMarker";
        private const int FallingRoad = 1, Klonk = 2;

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>Without a danger behind Tavi there is no marker, in the hall as on the bridge.</summary>
        [Test]
        public void NothingBehindShowsNothing()
        {
            Build("en", 0);
            Assert.That(_bench.Shown(Marker), Is.False, "in the hall");
            GoToTheBridge();
            Assert.That(_bench.Shown(Marker), Is.False, "on the bridge");
            Behind(FallingRoad, 20f);
            Assert.That(_bench.Shown(Marker), Is.False, "too far away");
        }

        /// <summary>It stands in its place, says the whole metres, and its words fit and stand out in every text size.</summary>
        /// <param name="language">Language.</param>
        /// <param name="textSize">Setting Text size, 0 to 2.</param>
        [Test]
        public void ItSaysHowFarTheFallIs([Values("en", "vi")] string language, [Values(0, 2)] int textSize)
        {
            Build(language, textSize);
            _bench.Save.ApplySettings(data => data.lessMotion = true);
            GoToTheBridge();
            foreach ((float metres, string words) in new[] { (14.6f, "14 m"), (12.2f, "12 m"), (15.8f, "15 m"), (3.9f, "3 m"), (0f, "0 m") })
            {
                Behind(FallingRoad, metres);
                Assert.That(_bench.Shown(Marker), Is.True, words);
                Assert.That(_bench.TextOf(Marker + "/Text"), Is.EqualTo(words));
                _bench.AssertTextsFit(Marker, words);
            }

            _bench.AssertTextsStandOut(Marker, "the marker");
            Rect drawn = _bench.PlaceOf(_bench.Find(Marker));
            UiRect place = _bench.Ui.Layout.Chase;
            Assert.That(drawn.x, Is.EqualTo(place.X).Within(1f), "x");
            Assert.That(drawn.y, Is.EqualTo(place.Y).Within(1f), "y");
            Assert.That(drawn.width, Is.EqualTo(place.W).Within(1f), "width: it does not beat with Less motion");
            Assert.That(drawn.height, Is.EqualTo(place.H).Within(1f), "height");
            Behind(Klonk, 124f);
            Assert.That(_bench.TextOf(Marker + "/Text"), Is.EqualTo("124 m"));
            _bench.AssertTextsFit(Marker, "Klonk far away");
        }

        /// <summary>It beats, and it goes with the danger and with a knock-out.</summary>
        [Test]
        public void ItBeatsAndGoes()
        {
            Build("en", 0);
            GoToTheBridge();
            Behind(FallingRoad, 10f);
            float largest = 1f;
            for (int i = 0; i < 12; i++)
            {
                _bench.Frames(1);
                largest = Mathf.Max(largest, _bench.Find(Marker).localScale.x);
            }

            Assert.That(largest, Is.InRange(1.03f, 1.0601f));
            Behind(0, 0f);
            Assert.That(_bench.Shown(Marker), Is.False, "the danger is over");
            Behind(FallingRoad, 10f);
            Assert.That(_bench.Shown(Marker), Is.True);
            _bench.Model.Phase = RunPhase.KnockOut;
            _bench.Frames(1);
            Assert.That(_bench.Shown(Marker), Is.False, "knocked out");
        }

        private void Build(string language, int textSize)
        {
            ProgressData data = UiBench.Rich();
            data.textSize = textSize;
            _bench = new UiBench(language, data);
        }

        private void GoToTheBridge()
        {
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone7;
            _bench.Frames(2);
        }

        private void Behind(int kind, float metres)
        {
            _bench.Model.Behind = kind;
            _bench.Model.BehindMetres = metres;
            _bench.Frames(1);
        }
    }
}
