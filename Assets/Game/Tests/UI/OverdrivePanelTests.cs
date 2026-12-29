using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T12 and V12: the Overdrive button, its panel with two questions, and the 2.4 s after the second answer. Needs the engine, but no scene.</summary>
    public sealed class OverdrivePanelTests
    {
        private const string Panel = "Popups/Overdrive", Body = Panel + "/Body", Go = Body + "/Go", Later = Body + "/Later";
        private const string Button = "Screen/Hud/HallMenu/Overdrive", Layer = "Popups/OverdriveChange", Toast = "Screen/Feedback/Toast";
        private const string LevelNumber = "Screen/Hud/Speedo/Level/Number";
        private const long MostTriangles = 12000;

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>Check 27: when the level is reached the padlock goes, the badge comes, and one toast says so, once for the tier.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheButtonAndOneToastSayThatItIsReady(string language)
        {
            Open(language, 20);
            string locked = TextSource.Table(language).Format(TextIds.FromLevel, 21);
            Assert.That(_bench.TextOf(Button + "/Face/Label"), Is.EqualTo(locked));
            Assert.That(_bench.Shown(Button + "/Face/Badge"), Is.False);
            Assert.That(_bench.Told, Is.Empty);

            _bench.Model.Level = 21;
            _bench.Frames(2);
            Assert.That(_bench.TextOf(Button + "/Face/Label"), Is.EqualTo(TextSource.Table(language).Get(TextIds.Overdrive)));
            Assert.That(_bench.Shown(Button + "/Face/Badge"), Is.True);
            Assert.That(_bench.Shown(Toast), Is.True);
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo(TextSource.Table(language).Get(TextIds.OverdriveReady)));
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.NoticeSeen }));
            Assert.That(_bench.Numbers[0], Is.EqualTo(1), "tier 1");
            _bench.AssertTextsFit(Button, "the ready button");
            _bench.AssertTextsFit(Toast, "the toast");

            // Neither time nor a new start brings it back: the saved game knows the tier.
            _bench.Frames(40);
            Assert.That(_bench.Shown(Toast), Is.False);
            Assert.That(_bench.Told, Has.Count.EqualTo(1));
            _bench.Dispose();
            ProgressData data = UiBench.Rich();
            data.overdriveNotice = 1;
            Open(language, 21, data);
            _bench.Frames(5);
            Assert.That(_bench.Told, Is.Empty);
            Assert.That(_bench.Shown(Button + "/Face/Badge"), Is.True);
        }

        /// <summary>The toast waits for the hall, for the end of another toast, and for every panel to close.</summary>
        [Test]
        public void TheToastWaitsForItsMoment()
        {
            Open("en", 20);
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone1;
            _bench.Model.Level = 21;
            _bench.Frames(5);
            Assert.That(_bench.Told, Is.Empty, "in a zone");
            _bench.Model.Phase = RunPhase.Hall;
            _bench.Model.Area = AreaId.Hall;
            _bench.Model.SaveNotice = 1;
            _bench.Frames(1);
            Assert.That(_bench.Told, Is.Empty, "beside another toast");
            _bench.Frames(30);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.NoticeSeen }));
        }

        /// <summary>
        /// Check 13: the panel rests the hall, and until the second yes nothing has changed. NOT YET and Back lead out of both questions, and no
        /// second tap falls through to the stick behind the button.
        /// </summary>
        /// <param name="atTheSecond">Leave at the second question.</param>
        /// <param name="back">Leave with Back.</param>
        [TestCase(false, false)]
        [TestCase(false, true)]
        [TestCase(true, false)]
        [TestCase(true, true)]
        public void NothingChangesBeforeTheSecondYes(bool atTheSecond, bool back)
        {
            Open("en", 21, Known());
            Ask();
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.Pause }));
            Assert.That(_bench.Shown("Popups/Pause"), Is.False, "no pause panel behind it");
            Assert.That(_bench.Owns(10f, 10f), Is.True, "no finger steers Tavi");
            if (atTheSecond)
            {
                _bench.Tap(Go);
                Assert.That(_bench.TextOf(Go + "/Face/Label"), Is.EqualTo("YES, RESET LEVEL"));
            }

            _bench.Frames(5);
            if (back)
            {
                _bench.Ui.Back();
            }
            else
            {
                _bench.Tap(Later);
            }

            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.Pause, UiCommand.Resume }));
            _bench.Frames(1);
            UiRect later = _bench.Ui.GetComponentInChildren<OverdrivePanel>(true).LaterBox;
            Assert.That(_bench.Owns(later.CentreX, later.CentreY), Is.True, "a second tap");
            _bench.Frames(6);
            Assert.That(_bench.Shown(Panel), Is.False);
            Assert.That(_bench.Shown("Popups/Pause"), Is.False);
            Assert.That(_bench.Shown("Screen/Hud"), Is.True);
            Assert.That(_bench.Owns(later.X + 20f, later.CentreY), Is.False, "the stick answers again");
            Assert.That(_bench.TextOf(LevelNumber), Is.EqualTo("21"));

            // Whoever comes back is asked both questions again.
            Ask();
            Assert.That(_bench.TextOf(Go + "/Face/Label"), Is.EqualTo("GO OVERDRIVE"));
        }

        /// <summary>A double tap gives only the first answer.</summary>
        [Test]
        public void ADoubleTapDoesNotAnswerTwice()
        {
            Open("en", 21, Known());
            Ask();
            _bench.Tap(Go);
            _bench.Tap(Go);
            _bench.Frames(2);
            _bench.Tap(Go);
            Assert.That(_bench.Told, Has.No.Member(UiCommand.TakeOverdrive));
            _bench.Frames(5);
            _bench.Tap(Go);
            Assert.That(_bench.Told, Has.Member(UiCommand.TakeOverdrive));
        }

        /// <summary>
        /// A finger that lands right after the first answer and stays long, or that lay on the button already, was never asked the second
        /// question: it does not count, however late it lifts.
        /// </summary>
        /// <param name="before">The finger lands before the first answer, else 0.2 s after it.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ASlowSecondTapDoesNotAnswer(bool before)
        {
            Open("en", 21, Known());
            Ask();
            PointerEventData slow = before ? _bench.Land(Go) : null;
            _bench.Tap(Go);
            _bench.Frames(2);
            slow = slow ?? _bench.Land(Go);
            _bench.Frames(5);
            _bench.Lift(Go, slow);
            Assert.That(_bench.Told, Has.No.Member(UiCommand.TakeOverdrive));
            _bench.Tap(Go);
            Assert.That(_bench.Told, Has.Member(UiCommand.TakeOverdrive), "the next tap is an answer");
        }

        /// <summary>
        /// The second yes tells the game once. Then the level runs down, the district lights up, the factor stamps in, and the hall goes on after
        /// 2.4 s. No number of a step shows, and no finger reaches Tavi in that time.
        /// </summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheSecondYesMakesTheTrade(string language)
        {
            Open(language, 21, Known());
            _bench.Model.LastStep = 1.1;
            Assert.That(_bench.Ui.OverdriveShare, Is.EqualTo(1f), "nothing waits for its light");
            Take();
            Assert.That(_bench.Told.Count(command => command == UiCommand.TakeOverdrive), Is.EqualTo(1));
            _bench.Frames(3);
            Assert.That(_bench.Shown(Panel), Is.False, "the Speedo and the city are in view");
            Assert.That(int.Parse(_bench.TextOf(LevelNumber)), Is.InRange(8, 17), "the level runs down");
            Assert.That(_bench.Ui.OverdriveShare, Is.Zero);
            Assert.That(_bench.Shown("Screen/Feedback/Steps/Plus0"), Is.False, "this was no step");
            Assert.That(_bench.Owns(400f, 700f), Is.True);
            Assert.That(_bench.Told, Has.No.Member(UiCommand.Resume));
            _bench.Frames(6);
            Assert.That(_bench.TextOf(LevelNumber), Is.EqualTo("0"));
            _bench.Frames(3);
            Assert.That(_bench.Ui.OverdriveShare, Is.InRange(0.3f, 0.7f));
            _bench.Frames(5);
            Assert.That(_bench.Ui.OverdriveShare, Is.EqualTo(1f));
            Assert.That(_bench.Shown(Layer + "/Stamp"), Is.True);
            Assert.That(_bench.TextOf(Layer + "/Stamp/Factor"), Is.EqualTo(language == "vi" ? "x1,3" : "x1.3"));
            _bench.AssertTextsFit(Layer + "/Stamp", "the stamp");
            Assert.That(_bench.TextOf("Screen/Hud/Multiplier/Text"), Is.EqualTo(language == "vi" ? "x1,43" : "x1.43"), "check 28");
            Assert.That(_bench.Shown("Popups/Pause"), Is.False);
            _bench.Frames(10);
            Assert.That(_bench.Told.Last(), Is.EqualTo(UiCommand.Resume));
            Assert.That(_bench.Told.Count(command => command == UiCommand.Resume), Is.EqualTo(1));
            Assert.That(_bench.Shown(Layer), Is.False);
            Assert.That(_bench.Owns(400f, 700f), Is.False, "the hall goes on");
        }

        /// <summary>A tap or Back ends the change after 0.8 s and not before.</summary>
        /// <param name="back">Back instead of a tap.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheChangeCanBeSkipped(bool back)
        {
            Open("en", 21, Known());
            Take();
            _bench.Frames(4);
            Skip(back);
            _bench.Frames(1);
            Assert.That(_bench.Told, Has.No.Member(UiCommand.Resume), "too early");
            _bench.Frames(5);
            Skip(back);
            _bench.Frames(2);
            Assert.That(_bench.Told.Last(), Is.EqualTo(UiCommand.Resume));
            Assert.That(_bench.Ui.OverdriveShare, Is.EqualTo(1f));
            Assert.That(_bench.TextOf(LevelNumber), Is.EqualTo("0"));
            Assert.That(_bench.Shown("Popups/Pause"), Is.False);
        }

        /// <summary>With Less motion the new level stands there at once.</summary>
        [Test]
        public void LessMotionShowsTheNewLevelAtOnce()
        {
            ProgressData data = Known();
            data.lessMotion = true;
            Open("en", 21, data);
            Take();
            _bench.Frames(1);
            Assert.That(_bench.TextOf(LevelNumber), Is.EqualTo("0"));
        }

        /// <summary>When the game refuses the trade the interface pretends nothing.</summary>
        [Test]
        public void ARefusedTradeShowsNoChange()
        {
            Open("en", 21, Known());
            Ask();
            _bench.Tap(Go);
            _bench.Frames(5);
            _bench.Tap(Go);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.Pause, UiCommand.TakeOverdrive, UiCommand.Resume }));
            _bench.Frames(5);
            Assert.That(_bench.Shown(Layer), Is.False);
            Assert.That(_bench.TextOf(LevelNumber), Is.EqualTo("21"));
        }

        /// <summary>Before the level is reached the panel says how far it is, and its button does nothing.</summary>
        /// <param name="language">Language.</param>
        /// <param name="progress">The line beside the bar.</param>
        [TestCase("en", "Level 18 of 21")]
        [TestCase("vi", "Cấp 18/21")]
        public void BeforeTheLevelItSaysHowFarItIs(string language, string progress)
        {
            Open(language, 18, Known());
            Ask();
            Assert.That(_bench.TextOf(Body + "/Progress/Text"), Is.EqualTo(progress));
            Assert.That(_bench.TextOf(Body + "/Level/Before"), Is.EqualTo("21"), "the trade is told at its level");
            _bench.Tap(Go);
            _bench.Frames(5);
            _bench.Tap(Go);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.Pause }));
        }

        /// <summary>When every tier has been taken the button is quiet, and the panel says so with the factor that he keeps.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void WithEveryTierTakenItSaysThatNothingIsLeft(string language)
        {
            Open(language, 40, Known());
            _bench.Model.OverdriveLevel = 0;
            _bench.Model.OverdriveNow = 1.3f;
            _bench.Frames(3);
            Assert.That(_bench.Shown(Button + "/Face/Badge"), Is.False);
            Assert.That(_bench.Told, Is.Empty, "no toast");
            Ask();
            Assert.That(_bench.TextOf(Body + "/Full/Line"), Is.EqualTo(TextSource.Table(language).Get(TextIds.OverdriveAll)));
            Assert.That(_bench.TextOf(Body + "/Full/Value"), Does.Contain(language == "vi" ? "1,3" : "1.3"));
            Assert.That(_bench.Shown(Body + "/Level"), Is.False);
            Assert.That(_bench.Shown(Body + "/Progress"), Is.False);
            _bench.Tap(Go);
            _bench.Frames(5);
            _bench.Tap(Go);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.Pause }));
            _bench.AssertTextsFit(Body, "no further tier");
        }

        /// <summary>The dynamo in the hall opens the same panel.</summary>
        [Test]
        public void TheDynamoOpensThePanel()
        {
            Open("en", 21, Known());
            var offer = new GearOffer();
            _bench.Model.Tavi = new V3(offer.places[2 * GearOffer.DynamoPlace] + 1f, 0f, offer.places[2 * GearOffer.DynamoPlace + 1]);
            _bench.Frames(6);
            Assert.That(_bench.TextOf("Screen/Hud/HallMenu/Place/Face/Label"), Is.EqualTo("Overdrive"));
            _bench.Tap("Screen/Hud/HallMenu/Place");
            _bench.Frames(1);
            Assert.That(_bench.Shown(Panel), Is.True);
        }

        /// <summary>Every state of the panel in both languages and all text sizes: each text has room on its plate and stands out from it.</summary>
        /// <param name="language">Language.</param>
        /// <param name="textSize">Setting Text size, 0 to 2.</param>
        [TestCase("en", 0)]
        [TestCase("vi", 0)]
        [TestCase("en", 1)]
        [TestCase("vi", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 2)]
        public void EveryStateReadsWell(string language, int textSize)
        {
            ProgressData data = Known();
            data.textSize = textSize;
            Open(language, 18, data);
            Look("level 18");
            _bench.Model.Level = 21;
            _bench.Frames(2);
            Look("ready");
            _bench.Model.Level = 63;
            _bench.Model.OverdriveLevel = 63;
            _bench.Model.OverdriveNow = 1.75f;
            _bench.Model.OverdriveThen = 2.25f;
            _bench.Frames(2);
            Look("a later tier");

            void Look(string state)
            {
                Ask();
                string where = state + " in " + language + ", text size " + textSize;
                _bench.AssertTextsFit(Body, where);
                _bench.AssertTextsStandOut(Body, where);
                _bench.Tap(Go);
                _bench.AssertTextsFit(Body, where + ", second question");
                _bench.Ui.Back();
                _bench.Frames(6);
                Assert.That(_bench.Shown(Panel), Is.False);
            }
        }

        /// <summary>What the panel costs, that its shapes come before its texts, and that a picture in which nothing changes allocates nothing.</summary>
        [Test]
        public void ThePanelStaysLight()
        {
            Open("en", 18, Known());
            Ask();
            long triangles = _bench.Triangles(Panel);
            TestContext.WriteLine("Overdrive panel: " + triangles + " triangles");
            Assert.That(triangles, Is.InRange(200, MostTriangles));
            _bench.AssertShapesBelowTexts(Panel);
            _bench.Frames(30);
            Assert.That(() => _bench.Ui.Show(_bench.Model), Is.Not.AllocatingGCMemory());
        }

        private static ProgressData Known()
        {
            ProgressData data = UiBench.Rich();
            data.overdriveNotice = 1;
            return data;
        }

        private void Open(string language, int level, ProgressData data = null)
        {
            _bench = new UiBench(language, data ?? UiBench.Rich());
            _bench.RestLikeTheGame();
            _bench.Model.Level = level;
            _bench.Frames(2);
            _bench.Told.Clear();
            _bench.Numbers.Clear();
        }

        // Opens the panel with its button and waits until it answers.
        private void Ask()
        {
            _bench.Tap(Button);
            _bench.Frames(6);
            Assert.That(_bench.Shown(Body), Is.True, "the panel is open");
        }

        // Both answers, and what the game does with the second one.
        private void Take()
        {
            _bench.Answer += (command, number) =>
            {
                if (command == UiCommand.TakeOverdrive)
                {
                    _bench.Save.Current.overdrive++;
                    _bench.Model.Level = 0;
                    _bench.Model.KmH = 12;
                    _bench.Model.Sparks = 0;
                    _bench.Model.Multiplier = 1.43f;
                    _bench.Model.OverdriveLevel = 0;
                    _bench.Model.OverdriveNow = 1.3f;
                }
            };
            Ask();
            _bench.Tap(Go);
            _bench.Frames(5);
            _bench.Tap(Go);
        }

        private void Skip(bool back)
        {
            if (back)
            {
                _bench.Ui.Back();
            }
            else
            {
                _bench.Tap(Layer);
            }
        }
    }
}
