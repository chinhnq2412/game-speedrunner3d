using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SpeedRunner.Tests.UI
{
    /// <summary>T12 and V12: the coach marks as they are drawn. When each of them shows is tested in CoachGuideTests. Needs the engine, but no scene.</summary>
    public sealed class CoachMarkTests
    {
        private const string Mark = "Screen/Hud/CoachMark";

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>Every mark in both languages and all text sizes says its sentence, has room for it, and takes no finger away from the game.</summary>
        /// <param name="language">Language.</param>
        /// <param name="textSize">Setting Text size, 0 to 2.</param>
        [TestCase("en", 0)]
        [TestCase("vi", 0)]
        [TestCase("en", 1)]
        [TestCase("vi", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 2)]
        public void EveryMarkReadsWell(string language, int textSize)
        {
            string[] ids = { TextIds.TipRun, TextIds.TipSteps, TextIds.TipSpin, TextIds.TipJump, TextIds.TipBank, null, TextIds.TipLook };
            for (int mark = 1; mark <= CoachGuide.Last; mark++)
            {
                if (ids[mark - 1] == null)
                {
                    continue;
                }

                Show(mark, language, textSize);
                string where = "mark " + mark + " in " + language + ", text size " + textSize;
                Assert.That(_bench.Shown(Mark), Is.True, where);
                Assert.That(_bench.TextOf(Mark + "/Text"), Is.EqualTo(TextSource.Table(language).Get(ids[mark - 1])), where);
                _bench.AssertTextsFit(Mark, where);
                _bench.AssertTextsStandOut(Mark, where);
                Assert.That(_bench.Find(Mark).rect.width, Is.LessThanOrEqualTo(_bench.Ui.Layout.CoachLeft.W + 0.01f), where);
                foreach (Graphic part in _bench.Find(Mark).GetComponentsInChildren<Graphic>(true))
                {
                    Assert.That(part.raycastTarget, Is.False, where + ": " + part.name + " takes the finger that should drag");
                }

                _bench.Dispose();
                _bench = null;
            }
        }

        /// <summary>With Auto-run Tavi runs by himself, so mark 1 speaks of steering, also when the setting changes while it shows.</summary>
        [Test]
        public void WithAutoRunTheFirstMarkSpeaksOfSteering()
        {
            Show(CoachGuide.Run, "en", 0);
            Assert.That(_bench.TextOf(Mark + "/Text"), Is.EqualTo("Drag to run"));
            _bench.Save.Current.autoRun = true;
            _bench.Frames(1);
            Assert.That(_bench.TextOf(Mark + "/Text"), Is.EqualTo("Drag to steer"));
        }

        /// <summary>A mark that is over is told to the game once, with its number, and shows its tick before it goes.</summary>
        [Test]
        public void TheGameHearsOfAMarkThatIsOver()
        {
            Show(CoachGuide.Run, "en", 0);
            _bench.Model.StepsTaken = 3;
            _bench.Frames(1);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.TipSeen }));
            Assert.That(_bench.Numbers, Is.EqualTo(new[] { CoachGuide.Run }));
            Assert.That(_bench.Shown(Mark), Is.True, "with a tick");
            _bench.Frames(12);
            Assert.That(_bench.Shown(Mark), Is.False);
            Assert.That(_bench.Told, Has.Count.EqualTo(1));
        }

        /// <summary>The mark makes room for a toast and lies on neither the Speedo, the toast nor the menu buttons.</summary>
        [Test]
        public void ItGoesOutOfTheWay()
        {
            Show(CoachGuide.Steps, "vi", 0);
            _bench.Model.Multiplier = 1f;
            _bench.Frames(1);
            _bench.Ui.Coach.Restart();
            _bench.Frames(2);
            HudLayout layout = _bench.Ui.Layout;
            Assert.That(_bench.Ui.Coach.Box.Y, Is.EqualTo(layout.CoachLeftHigh.Y), "right under the Speedo");
            _bench.Model.SaveNotice = 1;
            _bench.Frames(2);
            Assert.That(_bench.Ui.Coach.Box.Y, Is.EqualTo(layout.CoachLeft.Y), "below the toast");
            Assert.That(_bench.Ui.Coach.Box.Overlaps(layout.Toast), Is.False);
            Assert.That(_bench.Ui.Coach.Box.Overlaps(layout.Menu.Grid), Is.False);
        }

        /// <summary>No mark shows under a panel, and it is there again when the game goes on.</summary>
        [Test]
        public void ItWaitsBehindAPanel()
        {
            Show(CoachGuide.Spin, "en", 0);
            _bench.Model.Phase = RunPhase.Paused;
            _bench.Frames(3);
            Assert.That(_bench.Shown("Popups/Pause"), Is.True);
            Assert.That(_bench.Shown(Mark), Is.False);
            _bench.Model.Phase = RunPhase.Hall;
            _bench.Frames(5);
            Assert.That(_bench.Shown(Mark), Is.True);
        }

        /// <summary>"Show tips again" brings back what the player has learnt long ago.</summary>
        [Test]
        public void ShowTipsAgainBringsThemBack()
        {
            _bench = new UiBench("en", UiBench.Rich());
            Assert.That(_bench.Shown(Mark), Is.False);
            _bench.Save.Current.tips = 0;
            _bench.Ui.Coach.Restart();
            _bench.Frames(2);
            Assert.That(_bench.Shown(Mark), Is.True);
            Assert.That(_bench.TextOf(Mark + "/Text"), Is.EqualTo("Drag to run"));
        }

        /// <summary>A picture in which nothing changes allocates nothing, and the mark is two batches: its shape and its text.</summary>
        [Test]
        public void ItStaysLight()
        {
            Show(CoachGuide.Bank, "en", 0);
            long triangles = _bench.Triangles(Mark);
            TestContext.WriteLine("coach mark: " + triangles + " triangles");
            Assert.That(triangles, Is.InRange(50, 2500));
            Assert.That(_bench.Find(Mark).GetComponentsInChildren<Graphic>(true), Has.Length.EqualTo(2));
            _bench.Frames(5);
            Assert.That(() => _bench.Ui.Show(_bench.Model), Is.Not.AllocatingGCMemory());
        }

        // Builds the interface at the moment in which only this mark is open.
        private void Show(int mark, string language, int textSize)
        {
            ProgressData data = UiBench.Rich();
            data.tips &= ~(1 << (mark - 1));
            data.dragged = false;
            data.textSize = textSize;
            _bench = new UiBench(language, data);
            if (mark == CoachGuide.Jump)
            {
                _bench.Model.Phase = RunPhase.Zone;
                _bench.Model.Area = AreaId.Zone1;
                _bench.Model.GapAhead = true;
            }
            else if (mark == CoachGuide.Bank)
            {
                _bench.Model.Phase = RunPhase.Plaza;
                _bench.Model.Area = AreaId.Plaza1;
                _bench.Model.OnPlatform = true;
                _bench.Model.Prize = 3;
            }

            _bench.Frames(3);
            _bench.Told.Clear();
            _bench.Numbers.Clear();
        }
    }
}
