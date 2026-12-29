using System;
using System.Reflection;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// The settings (UI_DESIGN.md section 6.10, acceptance check 35): three tabs with their rows, choices that count at once, and the two questions
    /// before the progress is erased. Needs the engine, but no scene.
    /// </summary>
    public sealed class SettingsTests
    {
        private const string Panel = "Popups/Settings", Body = Panel + "/Body", Game = Body + "/Page0/", World = Body + "/Page1/", Assist = Body + "/Page2/";
        private const string Reset = Body + "/Reset", ResetRow = Game + "ResetProgress", Toast = "Screen/Feedback/Toast";
        private const long MostTriangles = 12000;

        // From the edge of the place of a slider to the middle of its knob at the end of its way.
        private const float SliderInset = 42f;

        // Pictures until a part answers a finger after it came: 0.4 s, and one more.
        private const int Live = 6;

        private static readonly Regex TextId = new Regex("^[a-z]+(\\.[a-z0-9]+)+$");
        private static readonly MethodInfo SliderUpdate = typeof(SliderTouch).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

        private static readonly string[][] Rows =
        {
            new[] { "Music", "Sound", "Vibration", "Language", "TextSize", "ButtonSize", "JumpSide", "CameraSpeed", "Tips", "ResetProgress" },
            new[] { "Crew", "SoftSnow", "OfflineNote" },
            new[] { "AutoRun", "SafetyBar", "CalmDangers", "ClearDangers", "SoundCaptions", "CalmCamera", "LessMotion", "AssistNote" }
        };

        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>Check 35: from the title screen and from pause there are three tabs, each with its rows and nothing of the others.</summary>
        /// <param name="home">True for the title screen.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void ThreeTabsHaveTheirRows(bool home)
        {
            Build("en", home);
            for (int tab = 0; tab < Rows.Length; tab++)
            {
                _bench.Tap(Body + "/Tab" + tab);
                for (int page = 0; page < Rows.Length; page++)
                {
                    Assert.That(_bench.Find(Body + "/Page" + page).childCount, Is.EqualTo(Rows[page].Length), "rows of page " + page);
                    foreach (string row in Rows[page])
                    {
                        Assert.That(_bench.Shown(Body + "/Page" + page + "/" + row), Is.EqualTo(page == tab), row + " with tab " + tab);
                    }
                }

                for (int other = 0; other < Rows.Length; other++)
                {
                    Assert.That(_bench.Shown(Body + "/Tab" + other + "/Face/Tick"), Is.EqualTo(other == tab), "the tick shows the open tab");
                }
            }

            // It always begins with the first tab.
            Close();
            Open(home);
            Assert.That(_bench.Shown(Game + "Music"), Is.True);
        }

        /// <summary>
        /// V12 and check 17: in both languages and all text sizes each text has its room, no word is cut in two, and nothing is an id or says "AI".
        /// The panel keeps its size.
        /// </summary>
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
            foreach (bool home in new[] { true, false })
            {
                Build(language, home, data => data.textSize = textSize, canVibrate: home);
                string size = " at size " + textSize + (home ? "" : " from pause");
                Rect panel = _bench.PlaceOf(_bench.Find(Body));
                Assert.That(panel.width, Is.EqualTo(1728f).Within(1f));
                Assert.That(panel.height, Is.EqualTo(912f).Within(1f));
                for (int tab = 0; tab < Rows.Length; tab++)
                {
                    _bench.Tap(Body + "/Tab" + tab);
                    Look("tab " + tab + size);
                }

                if (home)
                {
                    AskFirst();
                    Look("the first question" + size);
                    _bench.Tap(Reset + "/FirstErase");
                    Look("the second question" + size);
                }

                Clean();
            }

            void Look(string where)
            {
                _bench.AssertTextsFit(Body, where);
                if (textSize == 0)
                {
                    // The colours are the same in all sizes, and to look behind every letter takes long.
                    _bench.AssertTextsStandOut(Body, where);
                }

                _bench.AssertShapesBelowTexts(Body);
                Assert.That(_bench.Triangles(Panel), Is.LessThan(MostTriangles), where);
                foreach (Text text in _bench.Find(Body).GetComponentsInChildren<Text>(false))
                {
                    string says = text.text;
                    Assert.That(TextId.IsMatch(says), Is.False, where + ": " + says);
                    Assert.That(says, Does.Not.Match("\\bAI\\b"), where);
                    if (text.horizontalOverflow == HorizontalWrapMode.Wrap && says.Length > 0)
                    {
                        float widest = HudFactory.WidestWord(text, says, text.fontSize);
                        text.text = says;
                        Assert.That(widest, Is.LessThanOrEqualTo(text.rectTransform.rect.width + 1f), where + ": a word of \"" + says + "\" is cut");
                    }
                }
            }
        }

        /// <summary>Each switch writes its own setting at once and shows what is saved; it goes back as well.</summary>
        [Test]
        public void EverySwitchWritesItsSetting()
        {
            Build("en", true);
            (int Tab, string Row, Func<ProgressData, bool> Read)[] switches =
            {
                (0, "Vibration", data => data.vibration), (1, "SoftSnow", data => data.softSnow), (2, "AutoRun", data => data.autoRun),
                (2, "SafetyBar", data => data.safetyBar), (2, "CalmDangers", data => data.calmDangers), (2, "ClearDangers", data => data.clearDangers),
                (2, "SoundCaptions", data => data.soundCaptions), (2, "CalmCamera", data => data.calmCamera), (2, "LessMotion", data => data.lessMotion)
            };
            foreach ((int tab, string row, Func<ProgressData, bool> read) in switches)
            {
                string path = Body + "/Page" + tab + "/" + row;
                _bench.Tap(Body + "/Tab" + tab);
                bool before = read(_bench.Save.Current);
                Assert.That(before, Is.EqualTo(row == "Vibration"), row + " at first");
                float knob = KnobOf(path);
                _bench.Tap(path + "/Toggle");
                Assert.That(read(_bench.Save.Current), Is.Not.EqualTo(before), row + " is saved");
                Assert.That(KnobOf(path) > knob, Is.EqualTo(!before), row + " moves to its side");
                int changed = 0;
                foreach ((int _, string other, Func<ProgressData, bool> readOther) in switches)
                {
                    changed += readOther(_bench.Save.Current) != (other == "Vibration") ? 1 : 0;
                }

                Assert.That(changed, Is.EqualTo(1), row + " changes nothing else");
                _bench.Tap(path + "/Toggle");
                Assert.That(read(_bench.Save.Current), Is.EqualTo(before), row + " goes back");
                Assert.That(KnobOf(path), Is.EqualTo(knob).Within(0.01f));
            }

            _bench.Tap(Body + "/Tab0");
            Assert.That(_bench.TextOf(Game + "Vibration/State"), Is.EqualTo("On"));
            _bench.Tap(Game + "Vibration/Toggle");
            Assert.That(_bench.TextOf(Game + "Vibration/State"), Is.EqualTo("Off"));
        }

        /// <summary>Text size, Button size and Jump side write their number; Language and the crew size ask the game, which saves them.</summary>
        [Test]
        public void EveryChoiceWritesItsNumber()
        {
            Build("en", true);
            for (int i = 2; i >= 0; i--)
            {
                _bench.Tap(Game + "TextSize/Choice" + i);
                Assert.That(_bench.Save.Current.textSize, Is.EqualTo(i));
                AssertChosen(Game + "TextSize", 3, i);
            }

            for (int i = 1; i >= 0; i--)
            {
                _bench.Tap(Game + "ButtonSize/Choice" + i);
                Assert.That(_bench.Save.Current.buttonSize, Is.EqualTo(i));
                AssertChosen(Game + "ButtonSize", 2, i);
                _bench.Tap(Game + "JumpSide/Choice" + i);
                Assert.That(_bench.Save.Current.jumpSide, Is.EqualTo(i));
                AssertChosen(Game + "JumpSide", 2, i);
            }

            Assert.That(_bench.Told, Is.Empty, "the interface has saved them itself");
            string title = _bench.TextOf(Body + "/Title");
            _bench.Tap(Game + "Language/Choice1");
            Assert.That(_bench.TextOf(Body + "/Title"), Is.Not.EqualTo(title), "at once");
            AssertChosen(Game + "Language", 2, 1);
            _bench.Tap(Body + "/Tab1");
            _bench.Tap(World + "Crew/Choice0");
            AssertChosen(World + "Crew", 3, 0);
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.SetLanguage, UiCommand.SetCrew }));
            Assert.That(_bench.Numbers, Is.EqualTo(new[] { 1, 0 }));
        }

        /// <summary>A slider follows the finger in steps, also beyond its ends, and writes only when its value changes.</summary>
        [Test]
        public void SlidersFollowTheFingerInSteps()
        {
            Build("en", true);
            int writes = 0;
            _bench.Save.Changed += () => writes++;
            Slide(Game + "Music", 0.35f);
            Assert.That(_bench.Save.Current.music, Is.EqualTo(0.35f).Within(1e-4f), "a tap is enough");
            Assert.That(_bench.TextOf(Game + "Music/Value"), Is.EqualTo("35"));
            Assert.That(_bench.Save.Current.sound, Is.EqualTo(1f), "the other one stays");
            writes = 0;
            Slide(Game + "Music", 0.36f, 0.34f, 0.355f);
            Assert.That(writes, Is.Zero, "within one step nothing is written");
            Slide(Game + "Sound", 0.6f, 0.4f, -0.5f);
            Assert.That(_bench.Save.Current.sound, Is.Zero, "beyond the left end");
            Slide(Game + "CameraSpeed", 2f / 3f);
            Assert.That(_bench.Save.Current.cameraSpeed, Is.EqualTo(1.5f).Within(1e-4f));
            Assert.That(_bench.TextOf(Game + "CameraSpeed/Value"), Is.EqualTo("150%"));
            Slide(Game + "CameraSpeed", 0.5f, 1.7f);
            Assert.That(_bench.Save.Current.cameraSpeed, Is.EqualTo(2f).Within(1e-4f), "200% at the most");
            Slide(Game + "CameraSpeed", -1f);
            Assert.That(_bench.Save.Current.cameraSpeed, Is.EqualTo(0.5f).Within(1e-4f), "50% at the least");
        }

        /// <summary>A second finger does not take the slider away from the first one, and a slider that goes out of sight lets go.</summary>
        [Test]
        public void ASliderBelongsToOneFinger()
        {
            Build("en", true);
            RectTransform place = _bench.Find(Game + "Music/Slider");
            PointerEventData first = Finger(1, place, 0.5f), second = Finger(2, place, 0.1f);
            ExecuteEvents.Execute(place.gameObject, first, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(place.gameObject, second, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(place.gameObject, second, ExecuteEvents.dragHandler);
            ExecuteEvents.Execute(place.gameObject, second, ExecuteEvents.pointerUpHandler);
            Assert.That(_bench.Save.Current.music, Is.EqualTo(0.5f).Within(1e-4f));
            Assert.That(place.GetComponent<SliderTouch>().Held, Is.True);
            ExecuteEvents.Execute(place.gameObject, first, ExecuteEvents.pointerUpHandler);
            Assert.That(place.GetComponent<SliderTouch>().Held, Is.False);
        }

        /// <summary>A phone without a motor shows the row grey with the reason, and the saved choice stays for the next phone.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void WithoutAMotorTheRowSaysSo(string language)
        {
            Build(language, true, canVibrate: false);
            Assert.That(_bench.TextOf(Game + "Vibration/State"), Is.EqualTo(TextSource.Table(language).Get(TextIds.NoVibration)));
            _bench.Tap(Game + "Vibration/Toggle");
            Assert.That(_bench.Save.Current.vibration, Is.True, "the switch does nothing");
            Assert.That(_bench.TextOf(Game + "Vibration/State"), Is.EqualTo(TextSource.Table(language).Get(TextIds.NoVibration)));
        }

        /// <summary>
        /// Check 35: the progress is erased after two questions, whose erasing buttons are on opposite sides, and never by two quick taps on one
        /// place. Then the panel closes and one line says it.
        /// </summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void ErasingTakesTwoAnswersOnOppositeSides(string language)
        {
            Build(language, true);
            _bench.Tap(ResetRow + "/Button");
            Assert.That(_bench.Shown(Reset), Is.True);
            Assert.That(_bench.Shown(Game + "Music"), Is.False, "it stands in the place of the rows");
            Assert.That(_bench.Shown(Reset + "/SecondErase"), Is.False);
            Rect first = _bench.PlaceOf(_bench.Find(Reset + "/FirstErase"));
            _bench.Tap(Reset + "/FirstErase");
            Assert.That(_bench.Shown(Reset + "/FirstErase"), Is.True, "the first 0.4 s do not count");
            Pass(Live);
            _bench.Tap(Reset + "/FirstErase");
            Assert.That(_bench.Shown(Reset + "/SecondErase"), Is.True);
            Assert.That(_bench.Shown(Reset + "/FirstErase"), Is.False);
            Rect second = _bench.PlaceOf(_bench.Find(Reset + "/SecondErase"));
            Assert.That(first.Overlaps(second), Is.False, "on the other side");
            Assert.That(first.Overlaps(_bench.PlaceOf(_bench.Find(Reset + "/SecondKeep"))), Is.True, "the same place keeps now");
            _bench.Tap(Reset + "/SecondErase");
            Assert.That(_bench.Told, Is.Empty, "the first 0.4 s do not count");
            Pass(Live);
            _bench.Tap(Reset + "/SecondErase");
            _bench.Tap(Reset + "/SecondErase");
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ResetProgress }), "once");
            Pass(Live);
            Assert.That(_bench.Shown(Panel), Is.False, "the title screen is free");
            Assert.That(_bench.Shown(Toast), Is.True);
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo(TextSource.Table(language).Get(TextIds.ResetDone)));
        }

        /// <summary>
        /// The badges call again after a reset, though the player has looked at those screens in the old game. And when the save must not be
        /// written, nobody is told that the old game is gone.
        /// </summary>
        [Test]
        public void AResetForgetsWhatWasSeenAndSaysWhatIsTrue()
        {
            FieldInfo field = typeof(GameUi).GetField("_news", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "GameUi._news has another name now");
            Build("en", true);
            var news = (MenuNews)field.GetValue(_bench.Ui);
            Close();
            Assert.That(news.PairCalls(_bench.Save.Current), Is.True);
            _bench.Ui.OpenMenu(MenuId.Sneakers);
            Pass(Live);
            _bench.Ui.Back();
            Pass(Live);
            Assert.That(news.PairCalls(_bench.Save.Current), Is.False, "the player has seen the next pair");

            // The line about the save shows once by itself; it is gone before the reset.
            _bench.Model.SaveNotice = 2;
            Pass(30);
            Assert.That(_bench.Shown(Toast), Is.False);
            Open(true);
            AskFirst();
            _bench.Tap(Reset + "/FirstErase");
            Pass(Live);
            _bench.Tap(Reset + "/SecondErase");
            Assert.That(_bench.Told, Has.Member(UiCommand.ResetProgress));
            Assert.That(_bench.TextOf(Toast + "/Text"), Is.EqualTo(TextSource.Table("en").Get(TextIds.SaveNotice[1])));
            Assert.That(news.PairCalls(_bench.Save.Current), Is.True, "the badge calls anew");
        }

        /// <summary>Back, Close, a tab and the button that keeps erase nothing, on both questions.</summary>
        /// <param name="second">True for the second question.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void EveryOtherWayOutKeeps(bool second)
        {
            Build("en", true);
            Ask();
            _bench.Ui.Back();
            Assert.That(_bench.Shown(Game + "Music"), Is.True, "Back shows the rows");
            Assert.That(_bench.Shown(Panel), Is.True, "and leaves the settings open");
            Pass(Live);

            Ask();
            _bench.Tap(Reset + (second ? "/SecondKeep" : "/FirstKeep"));
            Assert.That(_bench.Shown(Game + "Music"), Is.True);
            _bench.Tap(ResetRow + "/Button");
            Assert.That(_bench.Shown(Reset), Is.False, "the rows ignore the first 0.4 s too");
            Pass(Live);

            Ask();
            _bench.Tap(Body + "/Tab1");
            Assert.That(_bench.Shown(Reset), Is.False);
            Assert.That(_bench.Shown(World + "Crew"), Is.True);
            _bench.Tap(Body + "/Tab0");

            Ask();
            Close();
            Assert.That(_bench.Shown(Panel), Is.False);
            Open(true);
            Assert.That(_bench.Shown(Reset), Is.False, "the next time it begins with the rows");
            Assert.That(_bench.Told, Is.Empty);

            void Ask()
            {
                AskFirst();
                if (second)
                {
                    _bench.Tap(Reset + "/FirstErase");
                    Pass(Live);
                    Assert.That(_bench.Shown(Reset + "/SecondErase"), Is.True);
                }
            }
        }

        /// <summary>From pause a run would still belong to the progress: the row has the reason in the place of its button.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void FromPauseNothingCanBeErased(string language)
        {
            Build(language, false);
            Assert.That(_bench.Shown(ResetRow + "/Button"), Is.False);
            Assert.That(_bench.TextOf(ResetRow + "/Reason"), Is.EqualTo(TextSource.Table(language).Get(TextIds.ResetAtHome)));
            _bench.Tap(ResetRow + "/Button");
            Assert.That(_bench.Shown(Reset), Is.False);
            _bench.Tap(Body + "/Close");
            _bench.Tap("Popups/Pause/Body/Settings");
            Pass(Live);
            Assert.That(_bench.Shown("Popups/Pause/Body"), Is.True, "back to the pause panel, also when the settings are asked for again too early");
            Assert.That(_bench.Told, Is.Empty);
        }

        /// <summary>Show tips again tells the game once; the button then rests with a tick until the settings open the next time.</summary>
        [Test]
        public void TipsAreAskedForOnce()
        {
            Build("en", true);
            _bench.Tap(Game + "Tips/Button");
            _bench.Tap(Game + "Tips/Button");
            Assert.That(_bench.Told, Is.EqualTo(new[] { UiCommand.ShowTips }));
            Assert.That(_bench.Find(Game + "Tips/Button").GetComponent<UiButton>().Interactable, Is.False);
            Close();
            Open(true);
            _bench.Tap(Game + "Tips/Button");
            Assert.That(_bench.Told, Has.Count.EqualTo(2));
        }

        /// <summary>A finger that is still on its way when the panel opens changes nothing: neither a switch nor a slider.</summary>
        [Test]
        public void TheFirstMomentDoesNotCount()
        {
            Build("en", true);
            Close();
            _bench.Ui.OpenSettings();
            Slide(Game + "Music", 0.2f);
            _bench.Tap(Game + "Vibration/Toggle");
            _bench.Tap(Game + "ButtonSize/Choice1");
            _bench.Tap(Body + "/Tab1");
            Assert.That(_bench.Save.Current.music, Is.EqualTo(1f));
            Assert.That(_bench.Save.Current.vibration, Is.True);
            Assert.That(_bench.Save.Current.buttonSize, Is.Zero);
            Assert.That(_bench.Shown(World + "Crew"), Is.False);
            Pass(Live);
            Slide(Game + "Music", 0.2f);
            Assert.That(_bench.Save.Current.music, Is.EqualTo(0.2f).Within(1e-4f));
        }

        /// <summary>
        /// Check 16: Large and Left change the drawing, the places of the buttons and the touches that belong to the interface together, at once and
        /// back again. ThumbSideTests looks at the same with fingers in the game.
        /// </summary>
        /// <param name="large">Button size Large.</param>
        /// <param name="left">Jump side Left.</param>
        [TestCase(true, false)]
        [TestCase(false, true)]
        [TestCase(true, true)]
        public void TheControlsFollowTheirSettings(bool large, bool left)
        {
            _bench = new UiBench("en", UiBench.Rich());
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone2;
            _bench.Frames(3);
            HudLayout before = _bench.Ui.Layout;
            AssertControls(before);
            _bench.Save.ApplySettings(data =>
            {
                data.buttonSize = large ? 1 : 0;
                data.jumpSide = left ? 1 : 0;
            });
            HudLayout after = _bench.Ui.Layout;
            Assert.That(after.Large, Is.EqualTo(large));
            Assert.That(after.JumpLeft, Is.EqualTo(left));
            _bench.Frames(1);
            AssertControls(after);

            // The rim of the pause button's place answers only when it is large; the drawing stays as it is.
            float rim = before.PauseTouch.X - 6f;
            Assert.That(_bench.Owns(rim, before.PauseTouch.CentreY), Is.EqualTo(large), "beside the pause button");
            Assert.That(_bench.PlaceOf(_bench.Find("Screen/Hud/Controls/Pause/Face")).width, Is.EqualTo(124f).Within(1f));
            if (left)
            {
                Assert.That(_bench.Owns(before.Ring.CentreX, before.Ring.CentreY), Is.False, "where the Spin Ring was");
            }

            _bench.Save.ApplySettings(data => data.buttonSize = data.jumpSide = 0);
            _bench.Frames(1);
            AssertControls(before);
        }

        /// <summary>A save with other settings counts from the first picture on.</summary>
        [Test]
        public void ASavedChoiceCountsFromTheStart()
        {
            ProgressData data = UiBench.Rich();
            data.buttonSize = 1;
            data.jumpSide = 1;
            data.textSize = 2;
            _bench = new UiBench("vi", data);
            AssertControls(new HudLayout(_bench.Ui.Layout.Width, _bench.Ui.Layout.Safe.X, _bench.Ui.Layout.Width - _bench.Ui.Layout.Safe.Right,
                _bench.Ui.Layout.Safe.Y, HudLayout.Height - _bench.Ui.Layout.Safe.Bottom, true, true));
            _bench.Ui.OpenSettings();
            Assert.That(_bench.Find(Game + "Music/Label").GetComponent<Text>().fontSize, Is.EqualTo(TextSteps.Size(UiTokens.Body, 2)));
        }

        private void AssertControls(HudLayout layout)
        {
            AssertPlace("Screen/Hud/Controls/Stick", layout.Stick);
            AssertPlace("Screen/Hud/Controls/Stick/Base", layout.Stick);
            AssertPlace("Screen/Hud/Controls/Jump", layout.Jump);
            AssertPlace("Screen/Hud/Controls/Jump/Face/Plate", layout.Jump);
            AssertPlace("Screen/Hud/Controls/SpinRing", layout.Ring);
            AssertPlace("Screen/Hud/Controls/SpinRing/Face/Plate", layout.Ring);
            AssertPlace("Screen/Hud/Controls/Pause", layout.PauseTouch);
            Assert.That(_bench.Owns(layout.Ring.CentreX, layout.Ring.CentreY), Is.True, "the Spin Ring takes its finger");
            Assert.That(_bench.Owns(layout.PauseTouch.CentreX, layout.PauseTouch.CentreY), Is.True, "Pause takes its finger");
            Assert.That(_bench.Owns(layout.Stick.CentreX, layout.Stick.CentreY), Is.False, "the stick leaves it to the game");
            Assert.That(_bench.Owns(layout.Jump.CentreX, layout.Jump.CentreY), Is.False, "the jump button leaves it to the game");
        }

        private void AssertPlace(string path, in UiRect place)
        {
            Rect drawn = _bench.PlaceOf(_bench.Find(path));
            Assert.That(drawn.x, Is.EqualTo(place.X).Within(1f), path + " x");
            Assert.That(drawn.y, Is.EqualTo(place.Y).Within(1f), path + " y");
            Assert.That(drawn.width, Is.EqualTo(place.W).Within(1f), path + " width");
            Assert.That(drawn.height, Is.EqualTo(place.H).Within(1f), path + " height");
        }

        private void AssertChosen(string row, int count, int chosen)
        {
            for (int i = 0; i < count; i++)
            {
                Assert.That(_bench.Shown(row + "/Choice" + i + "/Face/Tick"), Is.EqualTo(i == chosen), row + " " + i);
            }
        }

        private float KnobOf(string row)
        {
            return _bench.Find(row + "/Toggle/Face/Knob").anchoredPosition.x;
        }

        private void AskFirst()
        {
            _bench.Tap(Body + "/Tab0");
            _bench.Tap(ResetRow + "/Button");
            Pass(Live);
            Assert.That(_bench.Shown(Reset + "/FirstErase"), Is.True, "the first question");
        }

        // The share of the way of a slider that the finger goes to; the first one is where it lands.
        private void Slide(string row, params float[] shares)
        {
            RectTransform place = _bench.Find(row + "/Slider");
            PointerEventData finger = Finger(1, place, shares[0]);
            ExecuteEvents.Execute(place.gameObject, finger, ExecuteEvents.pointerDownHandler);
            for (int i = 1; i < shares.Length; i++)
            {
                finger.position = Finger(1, place, shares[i]).position;
                ExecuteEvents.Execute(place.gameObject, finger, ExecuteEvents.dragHandler);
            }

            ExecuteEvents.Execute(place.gameObject, finger, ExecuteEvents.pointerUpHandler);
        }

        private static PointerEventData Finger(int id, RectTransform place, float share)
        {
            Rect rect = place.rect;
            float x = Mathf.LerpUnclamped(rect.xMin + SliderInset, rect.xMax - SliderInset, share);
            Vector3 at = place.TransformPoint(new Vector3(x, rect.center.y, 0f));
            return new PointerEventData(EventSystem.current) { pointerId = id, position = RectTransformUtility.WorldToScreenPoint(null, at) };
        }

        private void Build(string language, bool home, Action<ProgressData> change = null, bool canVibrate = true)
        {
            ProgressData data = UiBench.Rich();
            change?.Invoke(data);
            _bench = new UiBench(language, data);

            // The machine of the tests has no motor; a phone has one.
            _bench.Ui.GetComponentInChildren<SettingsPanel>(true).CanVibrate = canVibrate;
            _bench.Model.Phase = home ? RunPhase.Home : RunPhase.Paused;
            Pass(Live);
            Open(home);
            _bench.Told.Clear();
            _bench.Numbers.Clear();
        }

        private void Open(bool home)
        {
            _bench.Tap(home ? "Screen/Home/Front/Settings" : "Popups/Pause/Body/Settings");
            Pass(Live);
            Assert.That(_bench.Shown(Panel), Is.True, "the settings are open");
        }

        private void Close()
        {
            _bench.Tap(Body + "/Close");
            Pass(Live);
        }

        // The bench lets the time of panels and buttons pass; a slider has its own guard.
        private void Pass(int pictures)
        {
            for (int i = 0; i < pictures; i++)
            {
                _bench.Frames(1);
                foreach (SliderTouch slider in _bench.Ui.GetComponentsInChildren<SliderTouch>(false))
                {
                    SliderUpdate.Invoke(slider, null);
                }
            }
        }
    }
}
