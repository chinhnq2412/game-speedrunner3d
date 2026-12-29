using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// The switch of a play test in the settings: it is there only when the game offers it, and only on the way from the title screen. Needs the
    /// engine, but no scene.
    /// </summary>
    public sealed class PlayTestRowTests
    {
        private const string Panel = "Popups/Settings", Body = Panel + "/Body", Game = Body + "/Page0", World = Body + "/Page1", Row = Game + "/PlayTest";

        // Rows of the tabs Game and World in every other build (SettingsTests), and pictures until a part answers a finger.
        private const int GameRows = 10, WorldRows = 3, Live = 6;

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>Without the offer nothing of it is there, on neither way into the settings.</summary>
        /// <param name="home">True for the title screen.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void WithoutAnOfferThereIsNoRow(bool home)
        {
            Build("en", home, null);
            Assert.That(_bench.Ui.transform.Find(Row), Is.Null);
            Assert.That(_bench.Find(Game).childCount, Is.EqualTo(GameRows));
            Assert.That(_bench.Find(World).childCount, Is.EqualTo(WorldRows));
            Assert.That(_bench.Shown(Game + "/Tips"), Is.True);
        }

        /// <summary>The switch says what it is, is off at first, and asks the game once for each tap. The saved game is not touched by it.</summary>
        /// <param name="language">Language.</param>
        /// <param name="label">What stands on the row.</param>
        [TestCase("en", "Play test: all zones")]
        [TestCase("vi", "Chơi thử: mở mọi khu")]
        public void TheSwitchAsksTheGame(string language, string label)
        {
            var playTest = new Offer();
            Build(language, true, playTest);
            int changes = 0;
            _bench.Save.Changed += () => changes++;
            Assert.That(_bench.Shown(Row), Is.True);
            Assert.That(_bench.TextOf(Row + "/Label"), Is.EqualTo(label));
            Assert.That(_bench.TextOf(Row + "/State"), Is.EqualTo(TextSource.Table(language).Get(TextIds.Off)));
            float off = Knob();
            _bench.Tap(Row + "/Toggle");
            Assert.That(playTest.Asked, Is.EqualTo(new[] { true }));
            Assert.That(_bench.TextOf(Row + "/State"), Is.EqualTo(TextSource.Table(language).Get(TextIds.On)));
            Assert.That(Knob(), Is.GreaterThan(off));
            _bench.Tap(Row + "/Toggle");
            Assert.That(playTest.Asked, Is.EqualTo(new[] { true, false }));
            Assert.That(Knob(), Is.EqualTo(off).Within(0.01f));
            Assert.That(_bench.Told, Is.Empty, "it has no command");
            Assert.That(changes, Is.Zero, "and is no setting of the saved game");
        }

        /// <summary>
        /// In the real game the map comes with the first bank. A play test begins with an empty saved game, and the map is its way to the zones:
        /// it is there at once, on the title screen and in the hall.
        /// </summary>
        /// <param name="on">Whether the play test is on.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void ATesterHasTheMapAtOnce(bool on)
        {
            var data = new ProgressData { tips = (1 << CoachGuide.Last) - 1 };
            _bench = new UiBench("vi", data);
            _bench.Ui.Connect(null, _bench.Save, null, () => false, new Offer { On = on });
            _bench.Model.Phase = RunPhase.Home;
            _bench.Frames(Live);
            Assert.That(_bench.Shown("Screen/Home/Front/Run"), Is.True, "the title screen");
            Assert.That(_bench.Shown("Screen/Home/Front/Map"), Is.EqualTo(on), "the map on the title screen");
            Assert.That(_bench.Shown("Screen/Home/Front/Sneakers"), Is.EqualTo(on));
            _bench.Model.Phase = RunPhase.Hall;
            _bench.Frames(40);
            Assert.That(_bench.Shown("Screen/Hud/HallMenu"), Is.EqualTo(on), "the menu of the hall");
            if (on)
            {
                Assert.That(_bench.Shown("Screen/Hud/HallMenu/Map"), Is.True, "the map in the hall");
            }
        }

        /// <summary>As long as the game has not changed, the switch shows what is true.</summary>
        [Test]
        public void ARefusedChangeIsNotShown()
        {
            var playTest = new Offer { Refuses = true };
            Build("en", true, playTest);
            _bench.Tap(Row + "/Toggle");
            Assert.That(playTest.Asked, Is.EqualTo(new[] { true }));
            Assert.That(_bench.TextOf(Row + "/State"), Is.EqualTo("Off"));
        }

        /// <summary>The tips make room for the switch and still work. From pause the settings are those of every other build.</summary>
        [Test]
        public void TheTipsMakeRoomOnTheTitleScreenOnly()
        {
            Build("en", true, new Offer());
            Vector2 place = _bench.PlaceOf(_bench.Find(Row)).center;
            Assert.That(Overlaps(Game), Is.Empty);
            Assert.That(Overlaps(World), Is.Empty);
            Assert.That(_bench.Find(Game).childCount, Is.EqualTo(GameRows), "one came and one went");
            _bench.Tap(Body + "/Tab1");
            Assert.That(_bench.Shown(World + "/Tips"), Is.True);
            _bench.Tap(World + "/Tips/Button");
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ShowTips }));
            Clean();

            Build("en", false, new Offer());
            Assert.That(_bench.Shown(Row), Is.False, "a run may be open");
            Assert.That(_bench.Shown(Game + "/Tips"), Is.True, "the tips are back");
            Assert.That(Vector2.Distance(_bench.PlaceOf(_bench.Find(Game + "/Tips")).center, place), Is.LessThan(1f), "on their place");
            Assert.That(_bench.Find(World).childCount, Is.EqualTo(WorldRows));
        }

        /// <summary>In both languages and all text sizes the texts of both tabs have their room, and no shape lies over one of them.</summary>
        /// <param name="language">Language.</param>
        /// <param name="textSize">Setting Text size.</param>
        [TestCase("en", 0)]
        [TestCase("en", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 0)]
        [TestCase("vi", 1)]
        [TestCase("vi", 2)]
        public void EveryTextHasRoom(string language, int textSize)
        {
            Build(language, true, new Offer { On = textSize > 0 }, textSize);
            for (int tab = 0; tab < 2; tab++)
            {
                _bench.Tap(Body + "/Tab" + tab);
                _bench.AssertTextsFit(Body, "tab " + tab + " at size " + textSize);
                _bench.AssertShapesBelowTexts(Body);
            }
        }

        private float Knob()
        {
            return _bench.Find(Row + "/Toggle/Face/Knob").anchoredPosition.x;
        }

        private List<string> Overlaps(string page)
        {
            var found = new List<string>();
            RectTransform rows = _bench.Find(page);
            for (int i = 0; i < rows.childCount; i++)
            {
                for (int k = 0; k < i; k++)
                {
                    if (_bench.PlaceOf(rows.GetChild(i)).Overlaps(_bench.PlaceOf(rows.GetChild(k))))
                    {
                        found.Add(rows.GetChild(i).name + " and " + rows.GetChild(k).name);
                    }
                }
            }

            return found;
        }

        private void Build(string language, bool home, IPlayTest playTest, int textSize = 0)
        {
            ProgressData data = UiBench.Rich();
            data.textSize = textSize;
            _bench = new UiBench(language, data);

            // The bench has connected the interface without it, as every other build does.
            if (playTest != null)
            {
                _bench.Ui.Connect(null, _bench.Save, null, () => false, playTest);
            }

            _bench.Model.Phase = home ? RunPhase.Home : RunPhase.Paused;
            _bench.Frames(Live);
            _bench.Tap(home ? "Screen/Home/Front/Settings" : "Popups/Pause/Body/Settings");
            _bench.Frames(Live);
            Assert.That(_bench.Shown(Panel), Is.True, "the settings are open");
            _bench.Told.Clear();
        }

        // The game changes at once here; the real one loads its scene again.
        private sealed class Offer : IPlayTest
        {
            public bool On { get; set; }

            public bool Refuses { get; set; }

            public List<bool> Asked { get; } = new List<bool>();

            public void Turn(bool on)
            {
                Asked.Add(on);
                On = Refuses ? On : on;
            }
        }
    }
}
