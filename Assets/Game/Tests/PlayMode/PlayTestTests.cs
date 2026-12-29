using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The play test in the game that is shipped: without its file nothing of it is there; with it every zone is open, free and met at its own
    /// level, in a saved game of its own, and the real one stays byte for byte as it is.
    /// </summary>
    public sealed class PlayTestTests : WorldFixture
    {
        private const string Settings = "Popups/Settings/Body/", Row = Settings + "Page0/PlayTest";
        private const string RealFiles = "slot-" + ProgressService.Slot + ".*", TestFiles = "slot-" + ProgressService.PlayTestSlot + ".*";

        // A panel takes no taps for 0.4 s.
        private const float Live = 0.6f, LoadSeconds = 60f, WriteSeconds = 10f;
        private const int Medals = 37, Cleared = 2, Level = 9;

        private ProgressService Service => (ProgressService)Session.Progress;

        /// <summary>Forgets the offer and the choice; the fixture removes the saved games.</summary>
        [TearDown]
        public void Forget()
        {
            PlayTestMode.Offer = null;
            PlayerPrefs.DeleteKey(PlayTestMode.Name);
            PlayerPrefs.Save();
        }

        /// <summary>
        /// The project itself has no file that offers it. Then neither the row nor the second saved game is there, not even when a play-test
        /// build has left its choice on the phone.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator WithoutItsFileNothingOfItIsThere()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Assert.That(Resources.Load<TextAsset>(PlayTestMode.Name), Is.Null, "the file belongs into the copy from which a play test is built, not here");
                PlayerPrefs.SetInt(PlayTestMode.Name, 1);
                yield return Open(true);
                Assert.That(PlayTestMode.Offered, Is.False);
                Assert.That(Service.PlayTest, Is.False);
                Assert.That(Stage.Services.IsRegistered<IPlayTest>(), Is.False);
                yield return Settle(Live);
                Press(ScreenFinger.HomeSettings);
                yield return Settle(Live);
                Assert.That(UiProbe.IsShown(UiProbe.Find(Settings + "Page0/Tips")), Is.True, "the settings are open, and the tips have their place");
                Assert.That(UiProbe.Find(Settings + "Page0").Find("PlayTest"), Is.Null, "no row");

                Stage.Reward(Medals, 1);
                yield return Settled();
                Assert.That(Files(RealFiles), Is.Not.Empty, "the real game is written");
                Assert.That(Files(TestFiles), Is.Empty, "and no other");
                Stage.Draw();
                Assert.That(Session.Hud.Zones[2].Open, Is.False, "zone 3 is shut");
                Assert.That(Session.Hud.Zones[1].Fee, Is.EqualTo(GearTable.HeadStartFee(2)), "zone 2 has its fee");
            }
        }

        /// <summary>
        /// The whole way of a tester: he turns the switch in the settings, begins at every zone, wins a prize, erases the progress of the play
        /// test and turns the switch back. The files of the real game never change, and it is there again as it was.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EveryZoneIsOpenAndTheRealGameStaysAsItIs()
        {
            return Through(Script());

            IEnumerator Script()
            {
                PlayTestMode.Offer = true;
                yield return Open(true);
                NeedZone9();
                Assert.That(Service.PlayTest, Is.False, "off at first");
                Stage.Reward(Medals, Cleared);
                Stage.SetLevel(Level);
                Session.Progress.ApplySettings(data =>
                {
                    data.language = "vi";
                    data.sound = 0.4f;
                    data.jumpSide = 1;
                });
                yield return Settled();
                var before = new ProgressData();
                ProgressService.Copy(Saved, before);
                Dictionary<string, byte[]> real = Files(RealFiles);
                Assert.That(real, Is.Not.Empty, "the real game is on disk");

                yield return TurnTheSwitch();
                AssertSame(real, "after the switch");
                Assert.That(Service.PlayTest, Is.True, "the choice is there after the start of the app");
                var wanted = new ProgressData { language = "vi", sound = 0.4f, jumpSide = 1 };
                Assert.That(Differences(wanted, Saved, "a new game with the settings of the real one"), Is.Empty);

                yield return Settle(Live);
                foreach (ZoneCard card in Session.Hud.Zones)
                {
                    Assert.That(card.Open, Is.True, "a zone is shut");
                    Assert.That(card.Fee, Is.Zero, "a zone has a fee");
                }

                yield return StartByFinger(4);
                Session.Command(UiCommand.GiveUp, 0);
                yield return EveryZone();
                OnFoot();

                Bank();
                Assert.That(Saved.medals, Is.EqualTo(GearTable.Prize(1)), "a prize is paid as ever");
                yield return Settled();
                Assert.That(Files(TestFiles), Is.Not.Empty, "the play test is saved");
                AssertSame(real, "after the runs");

                Session.OpenHome();
                Session.Command(UiCommand.ResetProgress, 0);
                Assert.That(Saved.medals, Is.Zero, "the play test begins anew");
                yield return Settled();
                AssertSame(real, "after a reset");

                yield return TurnTheSwitch();
                Assert.That(Service.PlayTest, Is.False);
                Assert.That(Differences(before, Saved, "the real game"), Is.Empty);
                AssertSame(real, "at the end");
                Stage.Draw();
                Assert.That(Session.Hud.Zones[Cleared].Open, Is.True, "the zone behind the last cleared one");
                Assert.That(Session.Hud.Zones[Cleared + 1].Open, Is.False, "and no further");
                Assert.That(Session.Hud.Zones[Cleared].Fee, Is.EqualTo(GearTable.HeadStartFee(Cleared + 1)), "for its fee");
            }
        }

        /// <summary>In the real game a start from the map keeps level and sparks and takes the fee, also in a build that offers the play test.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheRealGameKeepsItsRulesBesideTheOffer()
        {
            return Through(Script());

            IEnumerator Script()
            {
                PlayTestMode.Offer = true;
                yield return Open(true);
                Stage.Reward(Medals, Cleared);
                Stage.SetLevel(Level);
                Session.Progress.AddStep(1.0);
                Session.Command(UiCommand.StartAtZone, 1);
                AssertEarned("zone 1");
                Session.Command(UiCommand.StartAtZone, Cleared + 2);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "a zone that is shut");
                Session.Command(UiCommand.StartAtZone, Cleared + 1);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "an open one");
                AssertEarned("zone " + (Cleared + 1));
                Assert.That(Saved.medals, Is.EqualTo(Medals - GearTable.HeadStartFee(Cleared + 1)), "the fee");
            }
        }

        private void AssertEarned(string where)
        {
            Assert.That(Saved.level, Is.EqualTo(Level), "level at " + where);
            Assert.That(Saved.sparks, Is.EqualTo(1.0), "sparks at " + where);
        }

        private IEnumerator EveryZone()
        {
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                Session.Command(UiCommand.StartAtZone, zone);
                AssertBegun(zone);
                yield return null;
                Session.Command(UiCommand.GiveUp, 0);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "back from zone " + zone);
            }
        }

        // Through the map of the title screen: a zone that nobody has reached yet names no price, and its button starts a run.
        private IEnumerator StartByFinger(int zone)
        {
            Assert.That(ProgressRules.MayStartAt(Saved, zone), Is.False, "in the real game zone " + zone + " would be shut");
            Press(ScreenFinger.HomeMap);
            yield return Settle(Live);
            Press(ScreenFinger.Map + ScreenFinger.Pin + zone);
            yield return Settle(Live);
            Assert.That(UiProbe.Find(ScreenFinger.Map + "Zone/Cost").GetComponent<Text>().text, Is.Empty, "no price and no word about a locked zone");
            Press(ScreenFinger.Map + ScreenFinger.Start);
            AssertBegun(zone);
        }

        private void AssertBegun(int zone)
        {
            Stage.Step();
            Assert.That(Saved.level, Is.EqualTo(SpeedLadder.RecommendedLevel(zone)), "level at zone " + zone);
            Assert.That(Session.Motion.Level, Is.EqualTo(Saved.level), "Tavi runs with it");
            Assert.That(new[] { Saved.medals, Saved.openRunFee }, Is.EqualTo(new[] { 0, 0 }), "zone " + zone + " is free");
            Assert.That(Session.Rules.NextZone, Is.EqualTo(zone), "he is on his way into zone " + zone);
            Assert.That(Session.Phase, Is.EqualTo(zone == 1 ? RunPhase.Hall : RunPhase.Zone), "zone 1 begins in front of its gate");
        }

        // Out of the hall through Gate 1 he keeps the level that he has.
        private void OnFoot()
        {
            Stage.SetLevel(Level);
            Stage.Enter(AreaId.Zone1, 1f);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone));
            Assert.That(Saved.level, Is.EqualTo(Level), "on foot the level stays");
            Session.Command(UiCommand.GiveUp, 0);
        }

        // The switch loads the scene by itself. Then it is loaded once more, as after the end of the app, because the stage has to take it over.
        private IEnumerator TurnTheSwitch()
        {
            yield return Settle(Live);
            Press(ScreenFinger.HomeSettings);
            yield return Settle(Live);
            Assert.That(UiProbe.IsShown(UiProbe.Find(Row)), Is.True, "the row of the play test");
            GameModule old = UnityEngine.Object.FindFirstObjectByType<GameModule>();
            Press(Row + "/Toggle");
            float limit = Time.realtimeSinceStartup + LoadSeconds;
            GameModule game = old;

            // While neither scene is there both are null, and it goes on waiting.
            while (game == old || !game.IsReady)
            {
                Assert.That(Time.realtimeSinceStartup, Is.LessThan(limit), "the scene is loaded again");
                yield return null;
                game = UnityEngine.Object.FindFirstObjectByType<GameModule>();
                Assert.That(game != null ? game.Failure : null, Is.Null, "the game starts again");
            }

            yield return Open(true);
        }

        private static void Press(string path)
        {
            Assert.That(ScreenFinger.Press(path), Is.True, path + " is in the picture");
        }

        // Waits until everything is on disk.
        private IEnumerator Settled()
        {
            Task write = Service.FlushAsync();
            float limit = Time.realtimeSinceStartup + WriteSeconds;
            while (!write.IsCompleted && Time.realtimeSinceStartup < limit)
            {
                yield return null;
            }

            Assert.That(write.Status, Is.EqualTo(TaskStatus.RanToCompletion), "the game is on disk");
        }

        private Dictionary<string, byte[]> Files(string pattern)
        {
            var files = new Dictionary<string, byte[]>();
            if (Directory.Exists(SaveFolder))
            {
                foreach (string file in Directory.GetFiles(SaveFolder, pattern))
                {
                    files.Add(Path.GetFileName(file), File.ReadAllBytes(file));
                }
            }

            return files;
        }

        private void AssertSame(Dictionary<string, byte[]> real, string when)
        {
            Dictionary<string, byte[]> now = Files(RealFiles);
            Assert.That(now.Keys, Is.EquivalentTo(real.Keys), "files of the real game " + when);
            foreach (KeyValuePair<string, byte[]> file in real)
            {
                Assert.That(Convert.ToBase64String(now[file.Key]), Is.EqualTo(Convert.ToBase64String(file.Value)), file.Key + " " + when);
            }
        }
    }
}
