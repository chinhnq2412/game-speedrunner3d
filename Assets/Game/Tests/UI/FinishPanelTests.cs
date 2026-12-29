using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// The finish of zone 9 and its credits: what shows when, what each button and Back do, and that everything can be read. Needs the engine, but
    /// no scene.
    /// </summary>
    public sealed class FinishPanelTests
    {
        private const string Panel = "Popups/Finish", Front = Panel + "/Body/Front", Credits = Panel + "/Body/Credits";
        private const string Roll = Credits + "/Roll", SkipButton = Credits + "/Skip";
        private const string ToHall = Front + "/ToHall", ToHallFirst = Front + "/ToHallFirst", OpenCredits = Front + "/OpenCredits";
        private const string Overdrive = Front + "/Overdrive";
        private const int Tier = 21;
        private const long MostTriangles = 12000;

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>The first time: 2.4 s of nothing but the city, then the credits by themselves, then the panel. No veil lies over the city.</summary>
        [Test]
        public void TheFirstTimeTheCreditsComeByThemselves()
        {
            Open("en", true);
            _bench.Frames(22);
            Assert.That(_bench.Shown(Panel), Is.True);
            Assert.That(_bench.Shown(Front) || _bench.Shown(Credits), Is.False, "only the city");
            Assert.That(_bench.Owns(10f, 10f), Is.True, "no finger turns the camera");
            _bench.Frames(4);
            Assert.That(_bench.Shown(Credits), Is.True);
            Assert.That(_bench.Shown(Front), Is.False);
            float high = _bench.PlaceOf(_bench.Find(Roll)).y;
            _bench.Frames(5);
            Assert.That(_bench.PlaceOf(_bench.Find(Roll)).y, Is.LessThan(high), "they roll upwards");
            Assert.That(PicturesUntilThePanel(), Is.InRange(100, 400), "they end by themselves, after 40 s at the latest");
            Assert.That(_bench.Shown(Credits), Is.False);
            Assert.That(_bench.Shown("Screen/Dim"), Is.False, "no veil");
            Assert.That(_bench.Shown("Popups/Result"), Is.False);
            Assert.That(_bench.Shown("Screen/Hud"), Is.False);
            Assert.That(_bench.Told, Is.Empty);
        }

        /// <summary>Later the panel is there at once, with its title and the time, the level and the prize of the run.</summary>
        /// <param name="language">Language.</param>
        /// <param name="title">The title.</param>
        [TestCase("en", "Sparkway is lit!")]
        [TestCase("vi", "Sparkway đã sáng!")]
        public void LaterThePanelComesAtOnce(string language, string title)
        {
            Open(language, false);
            _bench.Frames(2);
            Assert.That(_bench.Shown(Front), Is.True);
            Assert.That(_bench.Shown(Credits), Is.False);
            Assert.That(_bench.TextOf(Front + "/Title"), Is.EqualTo(title));
            Assert.That(_bench.TextOf(Front + "/Time/Value"), Is.EqualTo("12:05"));
            Assert.That(_bench.TextOf(Front + "/Level/Value"), Is.EqualTo("20"));
            Assert.That(_bench.TextOf(Front + "/Medals/Value"), Is.EqualTo("+300"));
            Assert.That(_bench.Shown("Screen/Dim"), Is.False, "no veil");
        }

        /// <summary>OVERDRIVE is there only when a further tier can be taken now; else the way to the hall is the first button.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="needed">Level of the next tier; 0 when there is none.</param>
        /// <param name="offered">OVERDRIVE shows.</param>
        [TestCase(20, Tier, false)]
        [TestCase(21, Tier, true)]
        [TestCase(40, 0, false)]
        public void OverdriveIsOfferedWhenItCanBeTaken(int level, int needed, bool offered)
        {
            Open("en", false, level, needed);
            _bench.Frames(6);
            Assert.That(_bench.Shown(Overdrive), Is.EqualTo(offered));
            Assert.That(_bench.Shown(ToHall), Is.EqualTo(offered));
            Assert.That(_bench.Shown(ToHallFirst), Is.EqualTo(!offered));
            Assert.That(_bench.Shown(OpenCredits), Is.True);
            AssertPartsApart();
        }

        /// <summary>Both looks of TO THE HALL and Back give the same answer, once for a double tap, and not in the first moment.</summary>
        /// <param name="level">Tavi's level, which decides the look.</param>
        /// <param name="back">Back instead of the button.</param>
        [TestCase(20, false)]
        [TestCase(21, false)]
        [TestCase(20, true)]
        public void TheWayToTheHall(int level, bool back)
        {
            string button = level >= Tier ? ToHall : ToHallFirst;
            Open("en", false, level);
            _bench.Frames(1);
            Press(button, back);
            Assert.That(_bench.Told, Is.Empty, "too early");
            _bench.Frames(6);
            Press(button, back);
            Press(button, back);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ToHall }));
            AnswerLikeTheGame(UiCommand.ToHall);
            _bench.Frames(6);
            Assert.That(_bench.Shown(Panel), Is.False);
            Assert.That(_bench.Shown("Screen/Hud"), Is.True);
            Assert.That(_bench.Shown("Popups/Overdrive"), Is.False, "nobody has asked for it");
            Assert.That(_bench.Told, Has.Count.EqualTo(1));
        }

        /// <summary>OVERDRIVE leads to the hall, and there its panel opens by itself, once.</summary>
        [Test]
        public void OverdriveOpensItsPanelInTheHall()
        {
            Open("en", false, Tier);
            _bench.Answer = (command, number) => AnswerLikeTheGame(command);
            _bench.Frames(6);
            _bench.Tap(Overdrive);
            _bench.Tap(Overdrive);
            _bench.Tap(ToHall);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ToHall }));
            _bench.Frames(6);
            Assert.That(_bench.Shown(Panel), Is.False);
            Assert.That(_bench.Shown("Popups/Overdrive"), Is.True);
            Assert.That(_bench.Shown("Popups/Pause"), Is.False);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ToHall, UiCommand.Pause }), "the hall rests behind it");
            _bench.Ui.Back();
            _bench.Frames(20);
            Assert.That(_bench.Shown("Popups/Overdrive"), Is.False, "it does not come again");
        }

        /// <summary>When the game goes elsewhere the wish is over: the panel does not open at the next visit to the hall.</summary>
        [Test]
        public void TheWishDoesNotOutliveTheMoment()
        {
            Open("en", false, Tier);
            _bench.Frames(6);
            _bench.Tap(Overdrive);
            _bench.Ui.HideResult();
            _bench.Model.Phase = RunPhase.Home;
            _bench.Model.Area = AreaId.Hall;
            _bench.Frames(4);
            _bench.Model.Phase = RunPhase.Hall;
            _bench.Frames(4);
            Assert.That(_bench.Shown("Popups/Overdrive"), Is.False);
        }

        /// <summary>SKIP is grey for 3 s and does nothing, and neither does Back; then both lead to the panel, which a double tap does not leave.</summary>
        /// <param name="first">The credits come by themselves; else CREDITS opens them.</param>
        /// <param name="back">Back instead of SKIP.</param>
        [TestCase(true, false)]
        [TestCase(true, true)]
        [TestCase(false, false)]
        [TestCase(false, true)]
        public void TheCreditsCanBeSkippedAfterThreeSeconds(bool first, bool back)
        {
            Open("en", first);
            if (first)
            {
                _bench.Ui.Back();
                _bench.Frames(25);
                Assert.That(_bench.Told, Is.Empty, "Back leaves the city to be seen");
            }
            else
            {
                _bench.Frames(6);
                _bench.Tap(OpenCredits);
                _bench.Tap(OpenCredits);
                _bench.Frames(1);
            }

            Assert.That(_bench.Shown(Credits), Is.True);
            _bench.Frames(26);
            Press(SkipButton, back);
            _bench.Frames(1);
            Assert.That(_bench.Shown(Credits), Is.True, "before 3 s");
            Assert.That(_bench.Shown(Front), Is.False);
            _bench.AssertTextsStandOut(SkipButton, "before 3 s");
            _bench.Frames(5);
            _bench.AssertTextsStandOut(SkipButton, "after 3 s");
            Press(SkipButton, back);
            Press(SkipButton, back);
            _bench.Frames(3);
            Assert.That(_bench.Shown(Front), Is.True);
            Assert.That(_bench.Shown(Credits), Is.False);
            Assert.That(_bench.Told, Is.Empty, "the second tap answers nothing");
            _bench.Frames(4);
            _bench.Ui.Back();
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ToHall }));
        }

        /// <summary>With Less motion the credits stand still, inside their column, and end by themselves.</summary>
        [Test]
        public void WithLessMotionTheCreditsStandStill()
        {
            ProgressData data = Known();
            data.lessMotion = true;
            Open("vi", false, 20, Tier, data);
            _bench.Frames(6);
            _bench.Tap(OpenCredits);
            _bench.Frames(4);
            Text[] lines = _bench.Find(Roll).GetComponentsInChildren<Text>(false);
            Assert.That(lines, Is.Not.Empty);
            Rect[] before = lines.Select(line => _bench.PlaceOf(line)).ToArray();
            _bench.Frames(5);
            UiRect column = _bench.Ui.Layout.Finish.Credits;
            for (int i = 0; i < lines.Length; i++)
            {
                Rect now = _bench.PlaceOf(lines[i]);
                Assert.That(now.y, Is.EqualTo(before[i].y).Within(0.01f), lines[i].text);
                Assert.That(now.yMin, Is.GreaterThanOrEqualTo(column.Y - 1f), lines[i].text);
                Assert.That(now.yMax, Is.LessThanOrEqualTo(column.Bottom + 1f), lines[i].text);
            }

            Assert.That(PicturesUntilThePanel(), Is.InRange(20, 400));
        }

        /// <summary>The next finish of the same session begins as its own model says, and nothing of the last one is left.</summary>
        [Test]
        public void ANewFinishBeginsAnew()
        {
            Open("en", false);
            _bench.Frames(6);
            _bench.Tap(ToHallFirst);
            AnswerLikeTheGame(UiCommand.ToHall);
            _bench.Frames(6);
            Finish(true, 20);
            _bench.Frames(5);
            Assert.That(_bench.Shown(Front) || _bench.Shown(Credits), Is.False, "the city");
            _bench.Frames(60);
            _bench.Tap(SkipButton);
            _bench.Frames(6);
            _bench.Tap(ToHallFirst);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ToHall, UiCommand.ToHall }));
        }

        /// <summary>Panel and credits in both languages and all text sizes, also when the size changes while they are open: room, contrast, places.</summary>
        /// <param name="language">Language.</param>
        /// <param name="textSize">Setting Text size, 0 to 2.</param>
        [TestCase("en", 0)]
        [TestCase("vi", 0)]
        [TestCase("en", 1)]
        [TestCase("vi", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 2)]
        public void EverythingReadsWell(string language, int textSize)
        {
            Open(language, false, Tier);
            _bench.Frames(6);
            _bench.Save.ApplySettings(data => data.textSize = textSize);
            _bench.Frames(1);
            _bench.AssertTextsFit(Front, "the panel");
            _bench.AssertTextsStandOut(Front, "the panel");
            AssertPartsApart();
            _bench.Tap(OpenCredits);
            _bench.Frames(35);
            _bench.AssertTextsFit(Credits, "the credits");
            _bench.AssertTextsStandOut(Credits, "the credits");
            Rect skip = _bench.PlaceOf(_bench.Find(SkipButton));
            float under = float.MinValue;
            foreach (Text line in _bench.Find(Roll).GetComponentsInChildren<Text>(false))
            {
                Rect place = _bench.PlaceOf(line);
                Assert.That(place.xMax, Is.LessThanOrEqualTo(skip.xMin), line.text + " passes SKIP");
                Assert.That(place.yMin, Is.GreaterThanOrEqualTo(under - 0.5f), line.text + " stands below the line before it");
                under = place.yMax;
            }
        }

        /// <summary>What the finish costs, and that neither its panel nor the credits on their way up allocate anything.</summary>
        [Test]
        public void TheFinishStaysLight()
        {
            Open("en", false, Tier);
            _bench.Frames(20);
            FinishPanel panel = _bench.Ui.GetComponentInChildren<FinishPanel>(true);
            var update = (Action)typeof(UiPanel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic).CreateDelegate(typeof(Action), panel);
            Assert.That(_bench.Triangles(Panel), Is.InRange(200, MostTriangles), "the panel");
            Assert.That(() => _bench.Ui.Show(_bench.Model), Is.Not.AllocatingGCMemory());
            Assert.That(() => update(), Is.Not.AllocatingGCMemory(), "the panel");
            _bench.Tap(OpenCredits);
            _bench.Frames(50);
            Assert.That(panel.Stage, Is.EqualTo(FinishStage.Credits));
            Assert.That(_bench.Triangles(Panel), Is.InRange(200, MostTriangles), "the credits");
            Assert.That(() => update(), Is.Not.AllocatingGCMemory(), "the credits");
        }

        private static ProgressData Known()
        {
            ProgressData data = UiBench.Rich();
            data.overdriveNotice = 1;
            return data;
        }

        private void Open(string language, bool first, int level = 20, int needed = Tier, ProgressData data = null)
        {
            _bench = new UiBench(language, data ?? Known());
            _bench.Model.OverdriveLevel = needed;
            Finish(first, level);
        }

        // As the game does it: the run through zone 9, the pictures between its end and the panel, and the result.
        private void Finish(bool first, int level)
        {
            _bench.Model.Level = level;
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone9;
            _bench.Model.Bars = 2;
            _bench.Model.BarsFull = 3;
            _bench.Frames(3);
            _bench.Model.Phase = RunPhase.Result;
            _bench.Model.Area = AreaId.Crown;
            _bench.Model.OnPlatform = true;
            _bench.Frames(3);
            _bench.Ui.ShowResult(new ResultModel
            {
                Banked = true, Finished = true, FirstFinish = first, Zone = 9, Prize = 300, Seconds = 725.6f, Level = level, RanWith = new[] { 0, 1 }
            });
        }

        private void AnswerLikeTheGame(UiCommand command)
        {
            switch (command)
            {
                case UiCommand.ToHall:
                    _bench.Ui.HideResult();
                    _bench.Model.Phase = RunPhase.Hall;
                    _bench.Model.Area = AreaId.Hall;
                    _bench.Model.OnPlatform = false;
                    _bench.Model.Bars = 0;
                    _bench.Model.BarsFull = 0;
                    break;
                case UiCommand.Pause:
                    _bench.Model.Phase = RunPhase.Paused;
                    break;
                case UiCommand.Resume:
                    _bench.Model.Phase = RunPhase.Hall;
                    break;
            }
        }

        private void Press(string button, bool back)
        {
            if (back)
            {
                _bench.Ui.Back();
            }
            else
            {
                _bench.Tap(button);
            }
        }

        private int PicturesUntilThePanel()
        {
            int pictures = 0;
            while (!_bench.Shown(Front) && pictures < 500)
            {
                _bench.Frames(1);
                pictures++;
            }

            _bench.Frames(3);
            return pictures;
        }

        // Measured on the objects and not in the layout.
        private void AssertPartsApart()
        {
            var parts = new List<KeyValuePair<string, Rect>>();
            foreach (string name in new[] { "Title", "Time", "Level", "Medals", "ToHall", "ToHallFirst", "OpenCredits", "Overdrive" })
            {
                RectTransform part = _bench.Find(Front + "/" + name);
                if (part.gameObject.activeInHierarchy)
                {
                    parts.Add(new KeyValuePair<string, Rect>(name, _bench.PlaceOf(part)));
                }
            }

            UiRect safe = _bench.Ui.Layout.Safe;
            for (int i = 0; i < parts.Count; i++)
            {
                Rect place = parts[i].Value;
                Assert.That(place.xMin, Is.GreaterThanOrEqualTo(safe.X - 1f), parts[i].Key);
                Assert.That(place.xMax, Is.LessThanOrEqualTo(safe.Right + 1f), parts[i].Key);
                Assert.That(place.yMin, Is.GreaterThanOrEqualTo(safe.Y - 1f), parts[i].Key);
                Assert.That(place.yMax, Is.LessThanOrEqualTo(safe.Bottom + 1f), parts[i].Key);
                for (int k = 0; k < i; k++)
                {
                    Assert.That(place.Overlaps(parts[k].Value), Is.False, parts[k].Key + " and " + parts[i].Key);
                }
            }
        }
    }
}
