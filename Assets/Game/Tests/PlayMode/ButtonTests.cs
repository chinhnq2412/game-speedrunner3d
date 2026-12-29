using System.Collections;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Every button of the interface that starts, ends or changes something, pressed as a finger presses it, in the game that is shipped.
    /// Pause, Resume and Give up have their tests in TouchTests, Try again in SetbackTests.
    /// </summary>
    public sealed class ButtonTests : WorldFixture
    {
        private const string Ring = UiProbe.Hud + "/Controls/SpinRing", Settings = "Popups/Settings", Pause = "Popups/Pause";
        private const int Price = 4;

        // A panel takes no taps for 0.4 s; the one of a prize comes 0.7 s after it.
        private const float Live = 0.5f, PrizePanel = 0.75f;

        /// <summary>The Spin Ring button starts the training and ends it.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheRingButtonStartsAndStops()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Settle(Live);
                UiProbe.Click(Ring);
                Stage.Step();
                Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Ring), "it starts");
                Stage.Run(1f);
                yield return null;
                UiProbe.Click(Ring);
                Stage.Step(2);
                Assert.That(Session.Tavi.Mode, Is.EqualTo(RunnerMode.Run), "it stops");
                Assert.That(Saved.sparks + Saved.level, Is.GreaterThan(0.0), "he has trained");
            }
        }

        /// <summary>The two buttons after a prize lead where they say, and GET at the stand buys the pair for the Medals of four prizes.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator RunAgainToTheHallAndGet()
        {
            return Through(Script());

            IEnumerator Script()
            {
                for (int i = 1; i <= Price; i++)
                {
                    Bank();
                    Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Result)), Is.False, "the picture has the first moment, not the panel");
                    Stage.Run(PrizePanel);
                    yield return Settle(Live);
                    Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Result)), Is.True, "the panel is open");
                    bool again = i < Price;
                    UiProbe.Click(UiProbe.Result + (again ? "/Body/RunAgain" : "/Body/ToHall"));
                    Stage.Step();
                    Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), again ? "Run again" : "To the hall");
                    SpotData place = System.Array.Find(Session.Course.Data(AreaId.Hall).spawns, spawn => spawn.id == (again ? "S1" : "S0"));
                    Assert.That(Flat(Session.Tavi.Feet, new V3(place.at[0], 0f, place.at[1])), Is.LessThan(0.5f), "he stands at " + place.id);
                    yield return Settle(Live);
                }

                Assert.That(Saved.medals, Is.EqualTo(Price));
                SpotData stand = Session.Course.Data(AreaId.Hall).stands[1];
                Stage.Put(AreaId.Hall, stand.at[1], -stand.at[0] + 1.6f, 90f);
                Stage.Step();
                yield return Settle(2f * Live);
                UiProbe.Click(UiProbe.Hud + "/GearPanel/Get");
                Stage.Step();
                Assert.That(Saved.sneakers, Is.EqualTo(2), "he wears the second pair");
                Assert.That(Saved.medals, Is.EqualTo(0), "it costs four Medals");
                UiProbe.Click(UiProbe.Hud + "/GearPanel/Get");
                Stage.Step();
                Assert.That(Saved.sneakers, Is.EqualTo(2), "without Medals the button gives nothing");
            }
        }

        /// <summary>Train more brings him beside the Spin Rings after a knock-out.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TrainMoreLeadsToTheRings()
        {
            return Through(Script());

            IEnumerator Script()
            {
                StandInYard(40f);
                Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 20f), Is.GreaterThan(0f), "Klonk hits");
                yield return Settle(Live + 0.1f);
                UiProbe.Click(UiProbe.Result + "/Body/TrainMore");
                Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 2f), Is.GreaterThan(0f), "he is back in the hall");
                SpotData place = System.Array.Find(Session.Course.Data(AreaId.Hall).spawns, spawn => spawn.id == "S2");
                Assert.That(Flat(Session.Tavi.Feet, new V3(place.at[0], 0f, place.at[1])), Is.LessThan(0.5f), "beside the rings");
            }
        }

        /// <summary>The settings open from the pause panel, and each choice counts at once: language, crew size, Calm camera and Less motion.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EverySettingCountsAtOnce()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Settle(Live);
                UiProbe.Tap(UiProbe.Hud + "/Controls/Pause");
                Stage.Draw();
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
                yield return Settle(Live);
                Text title = UiProbe.Find(Pause + "/Body/Title").GetComponent<Text>();
                string english = title.text;
                UiProbe.Click(Pause + "/Body/Settings");
                yield return Settle(Live + 0.1f);
                Assert.That(UiProbe.IsShown(UiProbe.Find(Settings)), Is.True, "the settings are open");

                UiProbe.Click(Settings + "/Body/Page0/Language/Choice1");
                yield return Settle(0.1f);
                Assert.That(Saved.language, Is.EqualTo("vi"));
                Assert.That(title.text, Is.Not.EqualTo(english), "the texts have changed");
                UiProbe.Click(Settings + "/Body/Page0/Language/Choice0");
                yield return Settle(0.1f);
                Assert.That(Saved.language, Is.EqualTo("en"));
                Assert.That(title.text, Is.EqualTo(english));

                UiProbe.Click(Settings + "/Body/Tab2");
                foreach (string row in new[] { "CalmCamera", "LessMotion" })
                {
                    bool calm = row == "CalmCamera";
                    Assert.That(calm ? Saved.calmCamera : Saved.lessMotion, Is.False);
                    UiProbe.Click(Settings + "/Body/Page2/" + row + "/Toggle");
                    yield return Settle(0.1f);
                    Assert.That(calm ? Saved.calmCamera : Saved.lessMotion, Is.True, row + " on");
                    UiProbe.Click(Settings + "/Body/Page2/" + row + "/Toggle");
                    yield return Settle(0.1f);
                    Assert.That(calm ? Saved.calmCamera : Saved.lessMotion, Is.False, row + " off");
                }

                UiProbe.Click(Settings + "/Body/Tab1");
                foreach (int size in new[] { 1, 2, 0 })
                {
                    UiProbe.Click(Settings + "/Body/Page1/Crew/Choice" + size);
                    yield return Settle(0.1f);
                    Assert.That(Saved.crew, Is.EqualTo(size), "crew size");
                }

                UiProbe.Click(Settings + "/Body/Close");
                yield return Settle(Live);
                Assert.That(UiProbe.IsShown(UiProbe.Find(Settings)), Is.False, "the settings are closed");
                Assert.That(UiProbe.IsShown(UiProbe.Find(Pause)), Is.True, "over the pause panel");
                UiProbe.Click(Pause + "/Body/Resume");
                float until = Stage.InterfaceSeconds + 4f;
                while (Session.Phase == RunPhase.Paused && Stage.InterfaceSeconds < until)
                {
                    yield return null;
                    Stage.Draw();
                }

                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "the game goes on");
                Session.OpenHall("S1");
                Stage.Step(2);
                foreach (CrewView mate in Session.Crew.Crew)
                {
                    Assert.That(mate.Drawn, Is.False, "without co-players nobody is there");
                }
            }
        }
    }
}
