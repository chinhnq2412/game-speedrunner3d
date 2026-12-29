using System.Collections;
using System.IO;
using GameFactory.GameKit.Playtest;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
#endif

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The pictures of the menus, the trails and the pairs for a person to look at (V14 and T9), at both shapes of the screen. They only fail
    /// when a screen does not open.
    /// </summary>
    public sealed class MenuPictureTests : WorldFixture
    {
        private const string Pictures = "artifacts/speed-runner-unity/u3/menus";
        private const int High = 1080;
        private const float Live = 0.7f;
        private const int Trails = 6;

        private StillCapture _stills;
        private int _width;

        /// <summary>Also after a test that has failed: the next one has another scene, and the camera of this one is gone then.</summary>
        [TearDown]
        public void PutTheCameraAway()
        {
            CloseStills();
        }
#if UNITY_EDITOR
        private bool _async;

        /// <summary>A shader that is still being compiled is drawn as a plain colour, so nothing is compiled beside the test.</summary>
        [SetUp]
        public void WaitForShaders()
        {
            _async = ShaderUtil.allowAsyncCompilation;
            ShaderUtil.allowAsyncCompilation = false;
        }

        /// <summary>Sets the Editor back.</summary>
        [TearDown]
        public void LetShadersWait()
        {
            ShaderUtil.allowAsyncCompilation = _async;
        }
#endif

        /// <summary>The screens on a long phone and on a short one.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheMenus([Values(2400, 1920)] int width)
        {
            NeedPictures();
            _width = width;
            return Through(Script());

            IEnumerator Script()
            {
                yield return Resize(width, High);
                yield return Open(true);
                yield return Shoot("home-new");
                Stage.Reward(75, 2);
                Stage.SetLevel(11);
                yield return Shoot("home-later");
                yield return Screen(ScreenFinger.HomeMap, ScreenFinger.Map, "map");
                yield return Screen(ScreenFinger.HomeSneakers, ScreenFinger.Sneakers, "sneakers");
                yield return Screen(ScreenFinger.HomeTrails, ScreenFinger.Trails, "trails");
                Session.Command(UiCommand.SetLanguage, 1);
                yield return Shoot("home-vi");
                yield return Screen(ScreenFinger.HomeMap, ScreenFinger.Map, "map-vi");
                yield return Screen(ScreenFinger.HomeSneakers, ScreenFinger.Sneakers, "sneakers-vi");
                yield return Screen(ScreenFinger.HomeTrails, ScreenFinger.Trails, "trails-vi");
                Session.Command(UiCommand.SetLanguage, 0);
                ScreenFinger.Press(ScreenFinger.Run);
                Stage.Run(2f);
                yield return Shoot("hall-menu");
                yield return Screen(ScreenFinger.HallSneakers, ScreenFinger.Sneakers, "hall-sneakers");
                Stage.Put(AreaId.Hall, 23f, -15.3f, 60f);
                Stage.Run(1f);
                yield return Shoot("hall-kiosk");
                ScreenFinger.Press(ScreenFinger.Pause);
                yield return Shoot("hall-pause");
                CloseStills();
            }
        }

        /// <summary>Every trail on the floors of the game, and every pair on Tavi and on the stands.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheTrailsAndThePairs()
        {
            NeedPictures();
            _width = 1920;
            return Through(Script());

            IEnumerator Script()
            {
                yield return Resize(_width, High);
                int all = 0;
                for (int i = 1; i <= Trails; i++)
                {
                    all += GearTable.TrailPrice(i);
                }

                for (int i = 2; i <= ShoePair.Count; i++)
                {
                    all += GearTable.SneakerPrice(i);
                }

                Stage.Reward(all, 3);
                for (int pair = 1; pair <= ShoePair.Count; pair++)
                {
                    if (pair > 1)
                    {
                        Session.Command(UiCommand.BuySneakers, pair);
                    }

                    Stage.Put(AreaId.Hall, 6.5f, -5.6f, 60f);
                    Stage.Run(1f);
                    Look(new Vector3(-2.2f, 1.5f, -3.6f), new Vector3(2f, 0.5f, 3.4f), "pair-" + pair);
                    yield return null;
                }

                Stage.HeldLevel = 10;
                for (int trail = 1; trail <= Trails; trail++)
                {
                    Session.Command(UiCommand.BuyTrail, trail);
                    foreach ((AreaId area, float from, float to, string name) in new[]
                    {
                        (AreaId.Hall, -14f, 0f, "hall"), (AreaId.Zone1, 2f, 16f, "zone1"), (AreaId.Zone2, 1f, 13f, "zone2"), (AreaId.Zone3, 0.5f, 11f, "zone3")
                    })
                    {
                        Stage.Enter(area, from);
                        Stage.Head(0f);
                        Stage.RunUntil(() => Session.Tavi.M > to || Session.Phase == RunPhase.KnockOut, 6f);
                        Take("trail-" + trail + "-" + name, false);
                        yield return null;
                    }
                }

                CloseStills();
            }
        }

        /// <summary>The settings with their tabs, the two questions before the progress is erased, and Overdrive, in both languages.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheSettingsAndOverdrive([Values(2400, 1920)] int width)
        {
            const string Reset = "Popups/Settings/Body/Reset/";
            NeedPictures();
            _width = width;
            return Through(Script());

            IEnumerator Script()
            {
                yield return Resize(width, High);
                yield return Open(true);
                Stage.Reward(75, 2);
                Stage.SetLevel(14);
                foreach (int size in new[] { 0, 2 })
                {
                    Session.Progress.ApplySettings(data => data.textSize = size);
                    for (int language = 0; language < 2; language++)
                    {
                        Session.Command(UiCommand.SetLanguage, language);
                        string end = (language == 0 ? "-en" : "-vi") + (size == 0 ? string.Empty : "-130");
                        yield return Press(ScreenFinger.HomeSettings, "settings-game" + end);
                        yield return Press(ScreenFinger.SettingsTab + 1, "settings-world" + end);
                        yield return Press(ScreenFinger.SettingsTab + 2, "settings-assist" + end);
                        yield return Press(ScreenFinger.SettingsTab + 0, null);
                        yield return Press("Popups/Settings/Body/Page0/ResetProgress/Button", "reset-1" + end);
                        yield return Press(Reset + "FirstErase", "reset-2" + end);
                        yield return Press(Reset + "SecondKeep", null);
                        yield return Press(ScreenFinger.CloseSettings, null);
                    }
                }

                Session.Progress.ApplySettings(data => data.textSize = 0);
                yield return Press(ScreenFinger.Run, null);
                Stage.Run(2f);
                for (int language = 1; language >= 0; language--)
                {
                    string end = language == 0 ? "-en" : "-vi";
                    Session.Command(UiCommand.SetLanguage, language);
                    Stage.SetLevel(14);

                    // The panel takes the numbers of the last picture.
                    Stage.Step();
                    yield return Press(ScreenFinger.HallOverdrive, "overdrive-early" + end);
                    yield return Press(ScreenFinger.OverdriveLater, null);
                    Stage.SetLevel(21);
                    yield return Shoot("overdrive-ready-hall" + end);
                    yield return Settle(3f);
                    yield return Press(ScreenFinger.HallOverdrive, "overdrive-ready" + end);
                    yield return Press(ScreenFinger.OverdriveGo, "overdrive-sure" + end);
                    if (language == 1)
                    {
                        yield return Press(ScreenFinger.OverdriveLater, null);
                    }
                }

                Assert.That(ScreenFinger.Press(ScreenFinger.OverdriveGo), Is.True);
                for (int i = 1; i <= 6; i++)
                {
                    yield return Settle(0.4f);
                    Take("overdrive-change-" + i, true);
                }

                yield return Settle(2f);
                yield return Press(ScreenFinger.HallOverdrive, "overdrive-closed-en");
                yield return Press(ScreenFinger.OverdriveLater, null);
                Session.Progress.ApplySettings(data =>
                {
                    data.buttonSize = 1;
                    data.jumpSide = 1;
                    data.textSize = 2;
                });
                yield return Shoot("hall-large-left-130");
                yield return Press(ScreenFinger.Pause, "pause-large-left-130");
                yield return Press(ScreenFinger.Settings, "settings-in-the-hall-130");
                CloseStills();
            }

            IEnumerator Press(string button, string name)
            {
                Assert.That(ScreenFinger.Press(button), Is.True, button);
                Stage.Step();
                yield return Settle(Live);
                if (name != null)
                {
                    Take(name, true);
                }
            }
        }

        /// <summary>The marks for a new player, the typed path, the safety bar, the sound captions, the bolder marks and the lit city.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheHelpInTheWorld()
        {
            NeedPictures();
            _width = 2400;
            return Through(Script());

            IEnumerator Script()
            {
                yield return Resize(_width, High);

                // A new game, as a new player meets it: the marks come one after the other.
                Session.OpenHall("S0");
                Stage.Run(1.1f);
                yield return Shoot("help-run");
                Stage.Run(1.5f);
                yield return Shoot("help-path");
                int steps = Session.Hud.StepsTaken;
                Stage.Stick(0f, 1f);
                Assert.That(Stage.RunUntil(() => Session.Hud.StepsTaken >= steps + 4, 5f), Is.GreaterThan(0f), "he runs");
                Stage.LetGo();
                Stage.Run(1.1f);
                yield return Settle(1.2f);
                yield return Shoot("help-steps");
                Stage.SetLevel(Mathf.Max(2, Saved.level + 1));
                Stage.Run(1.2f);
                yield return Settle(1.2f);
                yield return Shoot("help-spin");
                AreaData first = Session.Course.Data(AreaId.Zone1);
                Stage.Enter(AreaId.Zone1, first.islands[0].m[1] - 7f);
                Stage.Stick(0f, 1f);
                Stage.Run(0.5f);
                Stage.LetGo();
                yield return Shoot("help-jump");
                Stage.Enter(AreaId.Plaza1, 2f);
                Stage.Run(1.1f);
                yield return Shoot("help-bank");
                Bank();
                Stage.Run(1f);
                yield return Settle(Live);
                UiProbe.Tap(UiProbe.Result + "/Body/ToHall");
                Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Hall, 3f), Is.GreaterThan(0f), "the panel is closed");
                Stage.Run(1.1f);
                yield return Settle(1.2f);
                yield return Shoot("help-look");

                Stage.HeldLevel = 6;
                Session.Progress.ApplySettings(data =>
                {
                    data.safetyBar = true;
                    data.soundCaptions = true;
                });
                Stage.Enter(AreaId.Zone2, 24f);
                yield return Shoot("safety-free");
                foreach (bool clear in new[] { false, true })
                {
                    string end = clear ? "-clear" : "-usual";
                    Session.Progress.ApplySettings(data => data.clearDangers = clear);

                    // From here Klonk's practice ring lies before Tavi; a ring behind him is only an arrow in the picture.
                    Stage.Enter(AreaId.Zone2, 4f);
                    Assert.That(Stage.RunUntil(() => Session.Danger.RingLocked, 12f), Is.GreaterThan(0f), "the ring stops");
                    Stage.Run(0.3f);
                    Take("ring" + end, true);
                    Stage.Enter(AreaId.Zone3, 14f, 2.5f);
                    Assert.That(Stage.RunUntil(() => Session.Hud.Caption != 0, 12f), Is.GreaterThan(0f), "a tyre is heard");
                    Stage.Draw(0.1f);
                    Take("tyres" + end, true);
                }

                // Where SetbackTests stands to be hit.
                Stage.Enter(AreaId.Zone2, 40f);
                Assert.That(Stage.RunUntil(() => Session.Hud.Safety == 2, 25f), Is.GreaterThan(0f), "the safety bar takes a hit");
                Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Arrival, 3f), Is.GreaterThan(0f), "the free return");
                Stage.Run(0.35f);
                Take("safety-return", true);
                Stage.Run(1.5f);
                yield return Shoot("safety-used");
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "the run goes on");

                // The town round the hall before the first Overdrive and after it.
                Session.OpenHall("S0");
                Stage.Run(1f);
                Take("town-before", false);
                Look(new Vector3(0f, 6f, 4f), new Vector3(-30f, 8f, 60f), "town-before-far");
                Stage.SetLevel(21);
                Session.Command(UiCommand.TakeOverdrive, 0);
                Stage.Run(2.5f);
                Take("town-after", false);
                Look(new Vector3(0f, 6f, 4f), new Vector3(-30f, 8f, 60f), "town-after-far");
                CloseStills();
            }
        }

        private IEnumerator Screen(string button, string screen, string name)
        {
            Assert.That(ScreenFinger.Press(button), Is.True, button);
            yield return Shoot(name);
            Assert.That(UiProbe.IsShown(UiProbe.Find(screen.TrimEnd('/'))), Is.True, name + " is open");
            Assert.That(ScreenFinger.Press(screen + ScreenFinger.Back), Is.True);
            yield return Settle(Live);
        }

        private IEnumerator Shoot(string name)
        {
            yield return Settle(Live);
            Take(name, true);
        }

        private void Take(string name, bool hud)
        {
            // Each loaded scene has a camera of its own.
            _stills ??= new StillCapture(Stage.View.View) { InterfaceScope = () => new FullScale() };
            string path = Path.Combine(PlaytestRecorder.FindRepositoryRoot(), Pictures, name + "-" + _width + ".jpg");
            _stills.Shoot(_width, High, hud, path);
        }

        // A picture from another place, measured from Tavi's feet.
        private void Look(Vector3 eye, Vector3 aim, string name)
        {
            Transform place = Stage.View.View.transform;
            Vector3 position = place.position;
            Quaternion turn = place.rotation;
            V3 feet = Session.Tavi.Feet;
            var from = new Vector3(feet.X, feet.Y, feet.Z);
            place.SetPositionAndRotation(from + eye, Quaternion.LookRotation(aim - eye));
            Take(name, false);
            place.SetPositionAndRotation(position, turn);
        }

        private void CloseStills()
        {
            _stills?.Dispose();
            _stills = null;
        }
    }
}
