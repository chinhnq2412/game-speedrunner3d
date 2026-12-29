using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using GameFactory.Core;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEngine;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Takes the pictures of a milestone (UNITY_PLAN.md section 9.4) in Play Mode: the four floors and the snow of a step at
    /// 6, 12 and 24 m/s, then the whole automatic play at 2400 x 1080 and its first minute at 1920 x 1080, each moment with the player
    /// camera, with and without the interface, and with the camera of its concept picture. It ends with one sheet beside the concepts.
    /// </summary>
    /// <remarks>
    /// Pictures with the interface are PNG, the others JPG, to stay inside the disk budget. measures.csv holds the numbers the plan
    /// names; a number outside its limits is reported and does not stop the tour, because the owner decides with the pictures.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class CaptureTour : MonoBehaviour
    {
        /// <summary>Sizes of the pictures in pixels.</summary>
        public const int Wide = 2400, Narrow = 1920, High = 1080;

        /// <summary>Name of the sheet, of the table of measures and of the two time lines.</summary>
        public const string SheetName = "sheet-beside-concepts.png", MeasuresName = "measures.csv", TimelineName = "timeline.json", ShortTimelineName = "timeline-1920.json";

        /// <summary>
        /// Number of pictures of a complete tour: 60 of the floors and the snow, 195 of the whole play, 19 of its first minute, 20 of the
        /// panels and notes at each of the two sizes, 4 of the crew on Tumble Hill, and the sheet.
        /// </summary>
        public const int Complete = 60 + 195 + 19 + 2 * 20 + 4 + 1;

        /// <summary>Number of pictures of Grand Sparkway and the finish, which come to them when the road goes on to the Crown: three of each of its seven moments, and three from other places.</summary>
        public const int OfTheLastZone = (3 * 7) + 3;

        /// <summary>Folder below the pictures for the play itself: its time lines, each moment as the player sees it, and the series of pictures.</summary>
        public const string PlayFolder = "play";

        // The concepts of the zones from 4 on, as seen from the folder of the first ones.
        private const string LaterConcepts = "../zones-4-9/concepts/";

        private const int FrameRate = 60;
        private const int ResizeFrames = 12;
        private const int CellWidth = 800, CellHeight = 360, CellGap = 8;
        private const int KickAfter = 3, HighAfter = 9, DeepAfter = 12;
        private const float MovedWithin = 2f;
        private const float BesideConcept = 42f;
        private const int HillLevel = 8;
        private const int StepsPerFrame = 30;
        private const int GrandLevel = 44;
        private const float GrandLimit = 60f, FinishShines = 3.2f;
        private const float AlleyPocket = 36f, OpenColumn = 45f, UnderAPress = 46f, OnTheRoller = 8.8f, OnTheBridge = 20f, UnderTheSwing = 20f;

        // Outside Unity two of three runs with such a rest on the plazas hold a moment like picture 08; a run takes a minute and a half.
        private const float HillRest = 5f;
        private const int HillRuns = 6;
        private const int HillSteps = 60 * 200;

        // Camera and target of the concepts 21, 22, 26 and 27 from Tavi's feet: right, up, along the road.
        private static readonly Vector3 FloorEye = new Vector3(3.3f, 2.45f, -6.3f), FloorAim = new Vector3(-0.2f, 0.8f, 0.9f);

        private static readonly ConceptCamera[] Cameras =
        {
            new ConceptCamera("hall-s0", "03-hub", Anchor.World, new Vector3(0f, 3.5f, -7f), new Vector3(0f, 1.5f, 6f), 46f),
            new ConceptCamera("hall-s0", "15-crew-training", Anchor.World, new Vector3(-2.6f, 1.6f, 7.2f), new Vector3(-5.07f, 1.4f, 16.89f), 36f),
            new ConceptCamera("ring", "04-ring", Anchor.Tavi, new Vector3(2.865f, 1.9f, -4.095f), new Vector3(0.445f, 0.495f, 5.61f), 44f),
            new ConceptCamera("zone1-run-up", "05-way", Anchor.World, new Vector3(1.7f, 4f, 47.6f), new Vector3(1.1f, 0.8f, 64.1f), 46f),
            new ConceptCamera("plaza-choice", "09-choice", Anchor.World, new Vector3(2.5f, 4.3f, 208.5f), new Vector3(-1.25f, 1.72f, 222f), 43.5f),
            new ConceptCamera("plaza-bank", "10-bank", Anchor.World, new Vector3(-3.2f, 3.35f, 205.8f), new Vector3(-2.9f, 1.31f, 220.4f), 34f),
            new ConceptCamera("yard-demo-ring", "06-yard", Anchor.Ring, new Vector3(1.7f, 4.05f, -11.2f), new Vector3(2.6f, 2.05f, 3.2f), 48f),
            new ConceptCamera("yard-ring", "06-yard", Anchor.Ring, new Vector3(1.7f, 4.05f, -11.2f), new Vector3(2.6f, 2.05f, 3.2f), 48f),
            new ConceptCamera("yard-ring", "07-duel", Anchor.Ring, new Vector3(-11.56f, 2.4f, -7.28f), new Vector3(-3.9f, 3f, 2.1f), 52f),
            new ConceptCamera("yard-box-c", "07-duel", Anchor.Ring, new Vector3(-11.56f, 2.4f, -7.28f), new Vector3(-3.9f, 3f, 2.1f), 52f),
            new ConceptCamera("hill-tyre", "08-hill", Anchor.Tavi, new Vector3(1.25f, 3.02f, -7.1f), new Vector3(0.75f, 1.37f, 7f), 50f),
            new ConceptCamera("hill-shelter", "08-hill", Anchor.Tavi, new Vector3(1.25f, 3.02f, -7.1f), new Vector3(0.75f, 1.37f, 7f), 50f),
            new ConceptCamera("hill-crew", "08-hill", Anchor.Tavi, new Vector3(1.25f, 3.02f, -7.1f), new Vector3(0.75f, 1.37f, 7f), 50f),
            new ConceptCamera("alley-gust", "28-alley", Anchor.Tavi, new Vector3(-1.6f, 5.1f, -8.5f), new Vector3(-0.55f, 1.35f, 6.8f), 50f),
            new ConceptCamera("hall-warns", "29-press", Anchor.Tavi, new Vector3(-1.1f, 4.6f, -8.2f), new Vector3(-0.4f, 2.2f, 7.4f), 50f),
            new ConceptCamera("town-belts", "30-belt", Anchor.Tavi, new Vector3(-0.6f, 5f, -8.3f), new Vector3(-0.2f, 1.7f, 7.2f), 50f),
            new ConceptCamera("bridge-start", "31-fade", Anchor.Tavi, new Vector3(5.75f, 7.3f, -13f), new Vector3(0.65f, -0.1f, 3.3f), 54f),
            new ConceptCamera("swing-rest", "32-swing", Anchor.Tavi, new Vector3(-2.1f, 5.2f, -9.4f), new Vector3(0.8f, 2.6f, 7.1f), 54f),
            new ConceptCamera("grand-deck", "33-grand", Anchor.Tavi, new Vector3(0.9f, 4.3f, -8.6f), new Vector3(-0.9f, 5f, 7.9f), 56f),
            new ConceptCamera("grand-chase", "34-chase", Anchor.Tavi, new Vector3(-1.7f, 5.7f, -21.8f), new Vector3(-2.1f, 4.9f, 1.4f), 52f),
            new ConceptCamera("knock-out-500ms", "11-fail", Anchor.Tavi, new Vector3(-7.5f, 3.2f, 0.3f), new Vector3(0f, 0.8f, 0f), 43f)
        };

        // The Crown from beside the road: camera and target from the line, right, up, along the road.
        private const float CrownField = 50f;
        private static readonly Vector3 CrownEye = new Vector3(30f, 2.5f, -60f), CrownAim = new Vector3(0f, 9f, 26f);

        // Moments of the last zone: metres into it.
        private static readonly (string Name, float M)[] GrandMoments =
        {
            ("grand-ramp", 14f), ("grand-beacon", 92f), ("grand-belts", 222f), ("grand-deck", 301.6f), ("grand-chase", 451.6f), ("grand-line", 540f)
        };

        // Concept, picture with its camera, picture of the player.
        private static readonly string[][] Rows =
        {
            new[] { "03-hub", "hall-s0-as-03-hub.jpg", "hall-s0-player-hud.png" },
            new[] { "15-crew-training", "hall-s0-as-15-crew-training.jpg", "ring-player-hud.png" },
            new[] { "04-ring", "ring-as-04-ring.jpg", "ring-player.jpg" },
            new[] { "05-way", "zone1-run-up-as-05-way.jpg", "zone1-run-up-player-hud.png" },
            new[] { "14-cast-run", "zone1-gap1-player-hud.png", "zone1-islands-player-hud.png" },
            new[] { "09-choice", "plaza-choice-as-09-choice.jpg", "plaza-choice-player-hud.png" },
            new[] { "10-bank", "plaza-bank-as-10-bank.jpg", "plaza-bank-player-hud.png" },
            new[] { "06-yard", "yard-ring-as-06-yard.jpg", "yard-ring-player-hud.png" },
            new[] { "07-duel", "yard-ring-as-07-duel.jpg", "yard-demo-landing-player-hud.png" },
            new[] { "07-duel", "yard-box-c-as-07-duel.jpg", "yard-box-c-player-hud.png" },
            new[] { "08-hill", "hill-tyre-as-08-hill.jpg", "hill-tyre-player-hud.png" },
            new[] { "08-hill", "hill-shelter-as-08-hill.jpg", "hill-crest-player-hud.png" },
            new[] { "08-hill", "hill-crew-as-08-hill.jpg", "hill-crew-player-hud.png" },
            new[] { LaterConcepts + "28-alley", "alley-gust-as-28-alley.jpg", "alley-gust-player-hud.png" },
            new[] { LaterConcepts + "28-alley", "alley-calm-player-hud.png", "alley-end-player-hud.png" },
            new[] { LaterConcepts + "29-press", "hall-warns-as-29-press.jpg", "hall-warns-player-hud.png" },
            new[] { LaterConcepts + "29-press", "hall-shutter-player-hud.png", "hall-under-player-hud.png" },
            new[] { LaterConcepts + "30-belt", "town-belts-as-30-belt.jpg", "town-belts-player-hud.png" },
            new[] { LaterConcepts + "30-belt", "town-hop-player-hud.png", "town-end-player-hud.png" },
            new[] { LaterConcepts + "31-fade", "bridge-start-as-31-fade.jpg", "bridge-start-player-hud.png" },
            new[] { LaterConcepts + "31-fade", "bridge-bend-player-hud.png", "bridge-island-player-hud.png" },
            new[] { LaterConcepts + "32-swing", "swing-rest-as-32-swing.jpg", "swing-rest-player-hud.png" },
            new[] { LaterConcepts + "32-swing", "swing-through-player-hud.png", "swing-end-player-hud.png" },
            new[] { "11-fail", "knock-out-500ms-as-11-fail.jpg", "fail-panel-player-hud.png" },
            new[] { "21-kick-sequence", "pressed-50ms.jpg", "pressed-200ms.jpg" },
            new[] { "22-kick-speed", "kick-06-default-picture.jpg", "kick-24-default-picture.jpg" },
            new[] { "25-keys-alphabet", "floor-hall-still-picture.jpg", "floor-hall-still-player.jpg" },
            new[] { "26-keys-zones", "floor-zone1-still-picture.jpg", "floor-zone2-still-picture.jpg" },
            new[] { "26-keys-zones", "floor-zone3-still-picture.jpg", "floor-zone3-fast-picture.jpg" },
            new[] { "27-keys-demo", "floor-zone1-fast-picture.jpg", "floor-plaza-still-player.jpg" }
        };

        // The same for the last zone, when the road goes on to the Crown.
        private static readonly string[][] GrandRows =
        {
            new[] { LaterConcepts + "33-grand", "grand-deck-as-33-grand.jpg", "grand-deck-player-hud.png" },
            new[] { LaterConcepts + "34-chase", "grand-chase-as-34-chase.jpg", "grand-chase-player-hud.png" },
            new[] { "12-finish", "grand-finish-player.jpg", "grand-crown-outside.jpg" }
        };

        private readonly List<string> _pictures = new List<string>();
        private readonly List<string> _misses = new List<string>();
        private readonly List<string> _errors = new List<string>();
        private readonly StringBuilder _measures = new StringBuilder("picture,snowShare,brightShare,crewSeen,crewMoving,nearestToRing,interfaceFits,remark\n");
        private readonly int[] _movedAt = new int[CrewRoster.Count];
        private string _folder;
        private string _concepts;
        private string _saves;
        private Action<int, int> _resize;
        private StillCapture _stills;
        private RunSession _session;
        private SpeedCamera _view;
        private SnowKick _snow;
        private CrewView3D _crew;
        private int _width;
        private string _suffix;
        private int _frameRateBefore;
        private double _nextPicture;
        private bool _toTheCrown;

        private enum Anchor
        {
            World,
            Tavi,
            Ring
        }

        /// <summary>Whether the tour has ended, well or not.</summary>
        public bool Done { get; private set; }

        /// <summary>Why the tour stopped early, or what is wrong with it as a whole; null when it is complete.</summary>
        public string Fault { get; private set; }

        /// <summary>How many pictures there are when the tour is complete.</summary>
        public int Expected => Complete + (_toTheCrown ? OfTheLastZone : 0);

        /// <summary>Full paths of all pictures.</summary>
        public IReadOnlyList<string> Pictures => _pictures;

        /// <summary>Measures outside the limits of the plan, one text each.</summary>
        public IReadOnlyList<string> Misses => _misses;

        /// <summary>Starts the tour. Play Mode has to run; any scene may be open.</summary>
        /// <param name="folder">Where the pictures go. Files of the same name are replaced.</param>
        /// <param name="concepts">Folder with the concept pictures, only read; null leaves the sheet out.</param>
        /// <param name="resize">Sets the size of the screen, so that the interface fits the pictures; null leaves it.</param>
        /// <returns>The tour; ask <see cref="Done"/> each frame.</returns>
        public static CaptureTour Play(string folder, string concepts, Action<int, int> resize)
        {
            var host = new GameObject("Capture Tour");
            DontDestroyOnLoad(host);
            var tour = host.AddComponent<CaptureTour>();
            tour._folder = folder;
            tour._concepts = concepts;
            tour._resize = resize;
            tour._saves = Path.Combine(Application.temporaryCachePath, "capture-tour-" + Guid.NewGuid().ToString("N"));
            tour._frameRateBefore = Time.captureFramerate;
            Application.logMessageReceived += tour.OnLog;
            tour.StartCoroutine(SafeRoutine.Of(tour.Tour(), tour.Finish));
            return tour;
        }

        private IEnumerator Tour()
        {
            Time.captureFramerate = FrameRate;
            Directory.CreateDirectory(_folder);
            yield return Resize(Wide);
            yield return Floors();
            yield return Watch(true, "play", TimelineName);
            yield return HillWithCrew();
            yield return ToTheCrown();
            yield return Texts();
            yield return Resize(Narrow);
            yield return Watch(false, "play-1920", ShortTimelineName);
            yield return Texts();
            File.WriteAllText(Path.Combine(_folder, MeasuresName), _measures.ToString());
            if (_concepts != null)
            {
                Sheet();
            }
        }

        private void Finish(Exception error)
        {
            Fault = error != null ? error.Message : _errors.Count > 0 ? _errors.Count + " errors in the log, the first one: " + _errors[0] : null;
            Application.logMessageReceived -= OnLog;
            if (error != null)
            {
                Debug.LogException(error);
            }

            Time.captureFramerate = _frameRateBefore;
            GameModule.SaveFolder = null;
            Forget();
            Done = true;
        }

        private void OnLog(string text, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                _errors.Add(text);
            }
        }

        private IEnumerator Resize(int width)
        {
            _width = width;
            _suffix = width == Wide ? string.Empty : "-" + width;
            _resize?.Invoke(width, High);
            for (int i = 0; i < ResizeFrames && !(i > 1 && StillCapture.ScreenFits(width, High)); i++)
            {
                yield return null;
            }

            if (!StillCapture.ScreenFits(width, High))
            {
                Miss("the screen is " + Screen.width + " x " + Screen.height + " and not " + width + " x " + High + ": labels stand in the wrong places in the pictures with the interface");
            }
        }

        // ---- the floor and the snow of a step

        private IEnumerator Floors()
        {
            WorldStage stage = null;
            yield return WorldStage.Load(Path.Combine(_saves, "floors"), (services, session) => stage = WorldStage.TakeOver(services, session));
            using (stage)
            {
                Attend(stage.Session);
                foreach ((AreaId area, string name, float m, float seconds) in new[]
                {
                    (AreaId.Hall, "hall", -13f, 1.6f), (AreaId.Zone1, "zone1", 2f, 1.4f), (AreaId.Plaza1, "plaza", 1f, 1f), (AreaId.Zone2, "zone2", 2f, 0.9f),
                    (AreaId.Zone3, "zone3", 2f, 0.9f), (AreaId.Zone4, "zone4", 0.5f, 0.6f), (AreaId.Zone5, "zone5", 22f, 0.6f),
                    (AreaId.Zone6, "zone6", 14f, 0.6f), (AreaId.Zone7, "zone7", 142f, 0.4f), (AreaId.Zone8, "zone8", 38f, 0.4f)
                })
                {
                    stage.HeldLevel = 0;
                    stage.Enter(area, m);
                    stage.Run(1f);
                    FloorPictures(stage, "floor-" + name + "-still");
                    yield return null;

                    // 12 m/s, where the letters begin to fade.
                    stage.HeldLevel = FastLevel(12f);
                    stage.Enter(area, m);
                    stage.Head(0f);
                    stage.Run(seconds);
                    FloorPictures(stage, "floor-" + name + "-fast");
                    yield return null;
                }

                foreach (bool soft in new[] { false, true })
                {
                    stage.Session.Progress.ApplySettings(data => data.softSnow = soft);
                    foreach ((int speed, string name) in new[] { (6, "06"), (12, "12"), (24, "24") })
                    {
                        AfterStep(stage, FastLevel(speed), KickAfter);
                        string picture = "kick-" + name + (soft ? "-" + SnowTuning.SoftSet : "-" + SnowTuning.DefaultSet);
                        FloorPictures(stage, picture);
                        Row(picture, null, "pixels changed by the snow " + SnowPixels(stage) + "; pieces " + stage.Snow.ShownPieces);
                        yield return null;
                        if (!soft)
                        {
                            // The snow of a step is highest here: one picture of 50 ms does not show how much more there is at speed.
                            stage.Step(HighAfter - KickAfter);
                            FloorPictures(stage, "kick-" + name + "-high");
                            Row("kick-" + name + "-high", null, "pixels changed by the snow " + SnowPixels(stage) + "; pieces " + stage.Snow.ShownPieces);
                            yield return null;
                        }
                    }
                }

                stage.Session.Progress.ApplySettings(data => data.softSnow = false);
                foreach (int after in new[] { KickAfter, DeepAfter })
                {
                    AfterStep(stage, 0, after);
                    V3 foot = stage.Session.LastFoot;
                    var at = new Vector3(foot.X, foot.Y, foot.Z);
                    With(at + new Vector3(3.1f, 1.9f, -2.9f), at + new Vector3(0f, 0.25f, 0.25f), 38f,
                        () => Take("pressed-" + Mathf.RoundToInt(1000f * after * WorldStage.Dt).ToString(CultureInfo.InvariantCulture) + "ms.jpg", false));
                    yield return null;
                }
            }

            Forget();
        }

        // Runs up on the first island and stops the game some steps after a footfall.
        private static void AfterStep(WorldStage stage, int level, int steps)
        {
            stage.HeldLevel = level;
            stage.Enter(AreaId.Zone1, 1f);
            stage.Head(0f);
            stage.Run(0.8f);
            long before = stage.Session.Steps;
            if (stage.RunUntil(() => stage.Session.Steps > before, 1f) < 0f)
            {
                throw new InvalidOperationException("Tavi makes no step at level " + level);
            }

            stage.Step(steps);
        }

        private int SnowPixels(WorldStage stage)
        {
            Still with = _stills.Shoot(_width, High, false);
            stage.Snow.gameObject.SetActive(false);
            Still without = _stills.Shoot(_width, High, false);
            stage.Snow.gameObject.SetActive(true);
            return with.Differs(without, WorldSight.AroundFeet(_view.View, _width, High, stage.Session.Tavi.Feet));
        }

        private void FloorPictures(WorldStage stage, string name)
        {
            Take(name + "-player.jpg", false);
            V3 feet = stage.Session.Tavi.Feet;
            var at = new Vector3(feet.X, feet.Y, feet.Z);
            With(at + FloorEye, at + FloorAim, BesideConcept, () => Take(name + "-picture.jpg", false));
        }

        private static int FastLevel(float speed)
        {
            int level = 0;
            while (level < SpeedLadder.MaxLevel && SpeedLadder.TopSpeed(level) < speed)
            {
                level++;
            }

            return level;
        }

        // ---- every panel and note, in Vietnamese: its words are the longer ones

        private IEnumerator Texts()
        {
            WorldStage stage = null;
            yield return WorldStage.Load(Path.Combine(_saves, "texts" + _suffix), (services, session) => stage = WorldStage.TakeOver(services, session));
            using (stage)
            {
                RunSession game = stage.Session;
                Attend(game);
                AreaData hall = game.Course.Data(AreaId.Hall);
                game.Command(UiCommand.SetLanguage, 1);
                game.OpenHall("S0");
                yield return Let(stage, 1.5f, "vi-hall");
                stage.Put(AreaId.Hall, hall.gate.at[1] - 11f, 0f, 0f);
                yield return Let(stage, 1.5f, "vi-gate");
                SpotData stand = hall.stands[1];
                stage.Put(AreaId.Hall, stand.at[1], -stand.at[0] + 1.7f, 0f);
                yield return Let(stage, 1.5f, "vi-gear");

                stage.Enter(AreaId.Zone1, 12f);
                yield return Let(stage, 0.6f, null);
                ScreenFinger.Press(ScreenFinger.SpinRing);
                ScreenFinger.Press(ScreenFinger.Speedo);
                yield return Let(stage, 0.8f, "vi-notes");
                game.Command(UiCommand.Pause, 0);
                yield return Let(stage, 0.8f, "vi-pause");
                ScreenFinger.Press(ScreenFinger.Settings);
                yield return Let(stage, 0.8f, "vi-settings");
                ScreenFinger.Press(ScreenFinger.CloseSettings);
                yield return Let(stage, 0.8f, null);
                ScreenFinger.Press(ScreenFinger.Resume);
                yield return Let(stage, 0.5f, "vi-count");

                BankData bank = game.Course.Data(AreaId.Plaza1).bank;
                stage.Enter(AreaId.Plaza1, 3f);
                yield return Let(stage, 1.5f, "vi-plaza");
                stage.Enter(AreaId.Plaza1, bank.m, bank.u);
                yield return Let(stage, 2.6f, "vi-bank-panel");
                ScreenFinger.Press(ScreenFinger.ToHall);
                yield return Let(stage, 1f, null);

                AreaId last = Road.Behind(game.Course.LastZone);
                if (last == AreaId.Crown)
                {
                    // The first time there are the city and the credits before the panel, the second time it comes at once.
                    stage.Enter(last, 1f);
                    yield return Let(stage, 8f, "vi-credits");
                    game.Command(UiCommand.ToHall, 0);
                    stage.Enter(last, 1f);
                    yield return Let(stage, 2.6f, "vi-finish-panel");
                    game.Command(UiCommand.ToHall, 0);
                }
                else
                {
                    stage.Enter(last, 9f, game.Course.Data(last).go.u);
                    yield return Let(stage, 1.5f, "vi-shut-gate");
                    stage.Enter(last, bank.m, bank.u);
                    yield return Let(stage, 2.6f, "vi-last-panel");
                    ScreenFinger.Press(ScreenFinger.ToHall);
                }

                yield return Let(stage, 1f, null);
                yield return Fail(stage, AreaId.Zone2, 40f, "vi-fail-panel");
                ScreenFinger.Press(ScreenFinger.TryAgain);
                yield return Let(stage, 1f, null);

                // Under a roof with the camera down the hill: the shelter fades out before him.
                AreaData hill = game.Course.Data(AreaId.Zone3);
                stage.Enter(AreaId.Zone3, hill.shelters[1].m + 0.5f * HillShelter.Room, HillShelter.LaneU(hill, hill.shelters[1].lane), 180f);
                yield return Let(stage, 1.5f, "vi-hill-down");
                yield return Fail(stage, AreaId.Zone3, 20f, "vi-tyre-panel");
                ScreenFinger.Press(ScreenFinger.TryAgain);
                yield return Let(stage, 1f, null);

                // In a gust with the words for its sound, and after a fall out of an open column.
                game.Progress.ApplySettings(data => data.soundCaptions = true);
                stage.Enter(AreaId.Zone4, AlleyPocket);
                yield return Let(stage, 2.9f, "vi-alley");
                yield return Fail(stage, AreaId.Zone4, OpenColumn, "vi-fall-panel");
                ScreenFinger.Press(ScreenFinger.TryAgain);
                yield return Let(stage, 1f, null);
                yield return Fail(stage, AreaId.Zone5, UnderAPress, "vi-press-panel");
                ScreenFinger.Press(ScreenFinger.TryAgain);
                yield return Let(stage, 1f, null);
                yield return Fail(stage, AreaId.Zone6, OnTheRoller, "vi-roller-panel");
                ScreenFinger.Press(ScreenFinger.TryAgain);
                yield return Let(stage, 1f, null);
                yield return Fail(stage, AreaId.Zone7, OnTheBridge, "vi-bridge-panel");
                ScreenFinger.Press(ScreenFinger.TryAgain);
                yield return Let(stage, 1f, null);
                yield return Fail(stage, AreaId.Zone8, UnderTheSwing, "vi-swing-panel");
            }

            Forget();
        }

        // ---- the crew on the hill

        // A run from the hall at the level of Tumble Hill, up to a moment like picture 08: tyres beside him and the crew around him. The
        // automatic play comes to the hill some levels higher and leaves the others behind.
        private IEnumerator HillWithCrew()
        {
            WorldStage stage = null;
            yield return WorldStage.Load(Path.Combine(_saves, "hill"), (services, session) => stage = WorldStage.TakeOver(services, session));
            using (stage)
            {
                RunSession game = stage.Session;
                Attend(game);
                stage.HeldLevel = HillLevel;
                bool taken = false;
                for (int run = 0; run < HillRuns && !taken; run++)
                {
                    stage.SetLevel(HillLevel);
                    game.OpenHall(RunSession.RunSpawn);
                    RunPilot pilot = stage.Pilot();
                    pilot.Yard = YardPlan.StopAndPass;
                    pilot.RestOnPlaza = HillRest;
                    pilot.Banks = true;
                    pilot.BanksFrom = AreaId.Plaza3;
                    pilot.Begin();
                    for (int i = 1; i < HillSteps && !taken && game.Phase != RunPhase.Result && game.Phase != RunPhase.KnockOut; i++)
                    {
                        stage.Draws = game.Tavi.Area == AreaId.Zone3;
                        stage.Follow(pilot.Next(game.Tavi, game.Danger, WorldStage.Dt));
                        stage.Step();
                        if (i % StepsPerFrame == 0)
                        {
                            yield return null;
                        }

                        if (LikePicture08(game))
                        {
                            TakeMoment("hill-crew");
                            taken = true;
                        }
                    }
                }

                if (!taken)
                {
                    Miss("no moment on Tumble Hill in " + HillRuns + " runs at level " + HillLevel + " with a tyre beside him and the crew around him");
                }
            }

            Forget();
        }

        // ---- the last zone and the finish

        // The automatic player at the level that is recommended there, from the gate to the Crown, and on until everything shines.
        private IEnumerator ToTheCrown()
        {
            WorldStage stage = null;
            yield return WorldStage.Load(Path.Combine(_saves, "crown"), (services, session) => stage = WorldStage.TakeOver(services, session));
            using (stage)
            {
                RunSession game = stage.Session;
                Attend(game);
                _toTheCrown = game.Course.LastZone == Road.ZoneCount;
                if (_toTheCrown)
                {
                    stage.HeldLevel = GrandLevel;
                    stage.Enter(AreaId.Zone9, RunRules.HeadStartM);
                    RunPilot pilot = stage.Pilot();
                    pilot.Begin();
                    foreach ((string name, float m) in GrandMoments)
                    {
                        if (stage.Drive(pilot, () => game.Rules.Finished || game.Tavi.M >= m, GrandLimit) < 0f || game.Rules.Finished)
                        {
                            Miss("the automatic player did not come to m " + m + " of the last zone");
                            break;
                        }

                        TakeMoment(name);
                        yield return null;
                    }

                    stage.Drive(pilot, () => game.Rules.Finished, GrandLimit);
                    stage.LetGo();
                    yield return Let(stage, FinishShines, null);
                    TakeMoment("grand-finish");
                    V3 crown = game.Course.ToWorld(AreaId.Crown, 0f, 0f);
                    With(Point(crown) + CrownEye, Point(crown) + CrownAim, CrownField, () => Take("grand-crown-outside.jpg", false));
                }
            }

            Forget();
        }

        private bool LikePicture08(RunSession game)
        {
            RunnerState tavi = game.Tavi;
            if (tavi.Area != AreaId.Zone3 || tavi.M < 18f)
            {
                return false;
            }

            bool beside = false;
            foreach (TyreBody tyre in game.Tyres.Bodies)
            {
                float ahead = tyre.M - tavi.M;
                float side = Mathf.Abs(tyre.U - tavi.U);
                beside |= tyre.Stage == TyreStage.Rolling && ahead > 6f && ahead < 14f && side > 3f && side < 7f;
            }

            return beside && WorldSight.CountSeen(_view.View, (float)_width / High, _crew.Shown) >= (tavi.M < 100f ? 3 : 2);
        }

        // Stands in the way until the run is over.
        private IEnumerator Fail(WorldStage stage, AreaId area, float m, string picture)
        {
            // On a winding road the middle is not at 0.
            stage.Enter(area, m, stage.Session.Course.CentreU(area, m));
            for (int i = 0; i < 1800 && stage.Session.Phase != RunPhase.Result; i++)
            {
                stage.Step();
            }

            yield return Let(stage, 1f, picture);
        }

        // Plays on for a while, one step a frame, and takes a picture with the interface at the end.
        private IEnumerator Let(WorldStage stage, float seconds, string picture)
        {
            int steps = Mathf.RoundToInt(seconds / WorldStage.Dt);
            for (int i = 0; i < steps; i++)
            {
                KeepTime();
                yield return null;
                stage.Step();
            }

            if (picture != null)
            {
                Take(picture + _suffix + ".jpg", true);
            }
        }

        // ---- the automatic play

        private static FilmStrip[] Films()
        {
            bool runs = false;
            return new[]
            {
                new FilmStrip("hall", 12, false, session => session.Phase == RunPhase.Hall && session.Step > 60),
                new FilmStrip("ring", 4, false, session => session.Tavi.Mode == RunnerMode.Ring),
                new FilmStrip("run", 3, false, session => session.Tavi.Area == AreaId.Zone1 && session.Tavi.M > 8f),
                new FilmStrip("jump", 3, false, session => session.Tavi.Area == AreaId.Zone1 && session.Tavi.Mode == RunnerMode.Air),
                new FilmStrip("fall", 6, false, session => session.Phase == RunPhase.PowderReturn),
                new FilmStrip("crew", 18, false, session => session.Tavi.Area == AreaId.Zone1 && session.Tavi.M > 95f),
                new FilmStrip("yard", 8, false, session => session.Tavi.Area == AreaId.Zone2 && session.Danger.RingLocked),
                new FilmStrip("spring", 6, false, session => session.Tavi.Area == AreaId.Zone2 && session.Tavi.M > 50f && session.Klonk.Stage == KlonkStage.SpringBack),
                new FilmStrip("hill", 12, false, session => session.Tavi.Area == AreaId.Zone3 && session.Tavi.M > 25f),
                new FilmStrip("alley", 8, false, session => session.Tavi.Area == AreaId.Zone4 && session.Tavi.M > 32f),
                new FilmStrip("press", 8, false, session => session.Tavi.Area == AreaId.Zone5 && session.Tavi.M > 26f),
                new FilmStrip("belts", 8, false, session => session.Tavi.Area == AreaId.Zone6 && session.Tavi.M > 54f),
                new FilmStrip("bridge", 8, false, session => session.Tavi.Area == AreaId.Zone7 && session.Tavi.M > 26f),
                new FilmStrip("swings", 8, false, session => session.Tavi.Area == AreaId.Zone8 && session.Tavi.M > 44f),
                new FilmStrip("knock-out", 4, true, session => session.Tavi.Mode == RunnerMode.KnockedOut),
                new FilmStrip("arrival", 4, true, session => session.Phase == RunPhase.Arrival),
                new FilmStrip("bank", 8, true, session => session.Phase == RunPhase.Plaza && session.Rules.Dwell01 > 0.05f),
                new FilmStrip("run-later", 3, false, session =>
                {
                    // The run after the new sneakers, at the highest speed of the play.
                    runs |= session.Progress.Current.sneakers > 1;
                    return runs && session.Tavi.Area == AreaId.Zone1 && session.Tavi.M > 64f;
                })
            };
        }

        private void Film(FilmStrip[] films, RunSession session)
        {
            foreach (FilmStrip film in films)
            {
                if (film.IsDue(session))
                {
                    // Labels stand right only at the size of the screen; without them half of it is enough.
                    film.Add(film.Hud ? _stills.Shoot(Wide, High, true) : _stills.Shoot(Wide / 2, High / 2, false), session.Step);
                }
            }
        }

        private IEnumerator Watch(bool whole, string save, string timeline)
        {
            yield return WorldStage.Load(Path.Combine(_saves, save), (services, session) => Attend(session));
            FilmStrip[] films = whole ? Films() : Array.Empty<FilmStrip>();
            string play = Path.Combine(_folder, PlayFolder);
            Directory.CreateDirectory(play);
            RunBot bot = RunBot.Play(whole);
            bot.Marked += name =>
            {
                Attend(bot.Session);
                TakeMoment(name);
            };
            while (!bot.Done)
            {
                if (bot.Session != null && bot.Session.IsRunning)
                {
                    Attend(bot.Session);
                    Film(films, bot.Session);
                }

                KeepTime();
                yield return null;
            }

            foreach (FilmStrip film in films)
            {
                if (!film.Begun)
                {
                    Miss("the series " + film.Name + " never began");
                    continue;
                }

                _pictures.Add(film.Save(play));
            }

            bot.Timeline.Save(Path.Combine(_folder, timeline));
            bot.Timeline.Save(Path.Combine(play, timeline));
            string failed = string.Join("; ", bot.Timeline.checks.Where(check => !check.holds).Select(check => check.name + ": " + check.found));
            bool passed = bot.Timeline.passed;
            string fault = bot.Timeline.fault;
            Destroy(bot.gameObject);
            Forget();
            if (!passed)
            {
                // The other pictures and the sheet are still worth having; the tour counts as failed all the same.
                Debug.LogError("[SpeedRunner] the automatic play " + save + " did not pass: " + (string.IsNullOrEmpty(fault) ? failed : fault));
            }
        }

        // The interface counts pictures like the game (UiClock), but a few parts of the shared kit count real seconds. A game that is
        // drawn faster than it is played would come too early for them, so no picture is shorter than one of the game.
        private void KeepTime()
        {
            double now = Time.realtimeSinceStartupAsDouble;
            if (_nextPicture > now)
            {
                Thread.Sleep((int)Math.Ceiling(1000.0 * (_nextPicture - now)));
            }

            _nextPicture = Math.Max(_nextPicture, now) + 1.0 / FrameRate;
        }

        private void TakeMoment(string moment)
        {
            string player = moment + "-player" + _suffix;
            Still scene = Take(player + ".jpg", false);
            string play = Path.Combine(_folder, PlayFolder, moment + _suffix + ".jpg");
            Take(player + "-hud.png", true).Save(play);
            _pictures.Add(play);
            Measure(moment, player, scene);
            foreach (ConceptCamera camera in Cameras.Where(item => item.Moment == moment))
            {
                Vector3 from = camera.From == Anchor.World ? Vector3.zero : camera.From == Anchor.Tavi ? Point(_session.Tavi.Feet) : RingCentre();
                With(from + camera.Eye, from + camera.Aim, camera.FieldOfView, () => Take(moment + "-as-" + camera.Concept + _suffix + ".jpg", false));
            }
        }

        private Vector3 RingCentre()
        {
            DangerView danger = _session.Danger;
            if (!KlonkClock.TryRing(danger, out MarkArea ring))
            {
                return Point(danger.Boot);
            }

            return Point(_session.Course.ToWorld(ring.Area, ring.M, ring.U));
        }

        // ---- the limits of the plan

        private void Measure(string moment, string picture, Still scene)
        {
            float aspect = (float)_width / High;
            int seen = WorldSight.CountSeen(_view.View, aspect, _crew.Shown);
            int moving = 0;
            for (int i = 0; i < _crew.Shown.Count; i++)
            {
                bool moved = _movedAt[i] >= 0 && (_session.Step - _movedAt[i]) * WorldStage.Dt <= MovedWithin;
                moving += moved && WorldSight.IsSeen(_view.View, aspect, _crew.Shown[i]) ? 1 : 0;
            }

            float snow = scene.SnowShare();
            float bright = scene.BrightShare();
            if (moment == "hall-s0")
            {
                Hold(picture, "share of snow", snow, 0.25f, 0.45f);
                Hold(picture, "share of bright pixels", bright, 0f, 0.3f);
                Hold(picture, "co-players in the picture", seen, 5f, CrewRoster.Count);
                Hold(picture, "co-players that moved within 2 s", moving, 3f, CrewRoster.Count);
            }
            else if (moment == "zone1-run-up")
            {
                Hold(picture, "share of snow", snow, 0.35f, 0.55f);
                Hold(picture, "co-players in the picture", seen, 2f, CrewRoster.Count);
            }

            string nearest = string.Empty;
            DangerView danger = _session.Danger;
            if (KlonkClock.TryRing(danger, out MarkArea ring))
            {
                float metres = WorldSight.NearestTo(ring, _crew.Shown);
                nearest = metres < float.MaxValue ? Number(metres) : string.Empty;
                if (moment.StartsWith("yard-", StringComparison.Ordinal) && moment != "yard-spring")
                {
                    // Who has a mistake card runs into the ring; and on his way to the next box Klonk threatens nobody yet.
                    metres = WorldSight.NearestTo(ring, _crew.Shown, mate => _session.Crew.StateOf(mate.Id) == CrewState.Slip);
                    Hold(picture, "metres from the nearest co-player to the ring", metres, 5f, float.MaxValue);
                }
            }

            _measures.Append(picture).Append(',').Append(Number(snow)).Append(',').Append(Number(bright)).Append(',').Append(seen).Append(',').Append(moving).Append(',')
                .Append(nearest).Append(',').Append(StillCapture.ScreenFits(_width, High) ? "yes" : "no").Append(",\n");
        }

        private void Hold(string picture, string what, float value, float least, float most)
        {
            if (value < least || value > most)
            {
                Miss(picture + ": " + what + " " + Number(value) + ", the plan asks for " + Number(least) + (most < float.MaxValue ? " to " + Number(most) : " or more"));
            }
        }

        private void Miss(string text)
        {
            _misses.Add(text);
            Debug.LogWarning("[SpeedRunner] outside the plan: " + text);
        }

        private void Row(string picture, Still scene, string remark)
        {
            _measures.Append(picture).Append(',').Append(scene != null ? Number(scene.SnowShare()) : string.Empty).Append(',')
                .Append(scene != null ? Number(scene.BrightShare()) : string.Empty).Append(",,,,,").Append(remark).Append('\n');
        }

        // ---- pictures

        private Still Take(string name, bool hud)
        {
            string path = Path.Combine(_folder, name);
            Still still = _stills.Shoot(_width, High, hud, path);
            _pictures.Add(path);
            return still;
        }

        // Another camera for one picture. The snow turns its cards to the eye, so it has to be told.
        private void With(Vector3 eye, Vector3 aim, float fieldOfView, Action take)
        {
            Camera camera = _view.View;
            Transform place = camera.transform;
            Vector3 position = place.position;
            Quaternion turn = place.rotation;
            float field = camera.fieldOfView;
            try
            {
                place.position = eye;
                place.LookAt(aim);
                camera.fieldOfView = fieldOfView;
                _snow.Present(new V3(eye.x, eye.y, eye.z), 0f);
                take();
            }
            finally
            {
                place.SetPositionAndRotation(position, turn);
                camera.fieldOfView = field;
                _snow.Present(new V3(position.x, position.y, position.z), 0f);
            }
        }

        // Finds the parts of a newly loaded scene, and takes one picture that nobody keeps: the first one may show shaders that are not ready.
        private void Attend(RunSession session)
        {
            if (session == null || session == _session)
            {
                return;
            }

            Forget();
            _session = session;
            _view = FindFirstObjectByType<SpeedCamera>();
            _snow = FindFirstObjectByType<SnowKick>();
            _crew = FindFirstObjectByType<CrewView3D>();
            for (int i = 0; i < _movedAt.Length; i++)
            {
                _movedAt[i] = -1;
            }

            WorldStage.PosePerPicture();
            session.Stepped += OnStepped;
            _stills = new StillCapture(_view.View) { InterfaceScope = () => new FullScale() };
            _stills.Shoot(_width, High, true);
        }

        private void Forget()
        {
            if (_session != null)
            {
                _session.Stepped -= OnStepped;
            }

            _session = null;
            _stills?.Dispose();
            _stills = null;
        }

        private void OnStepped()
        {
            IReadOnlyList<CrewView> crew = _session.Crew.Crew;
            for (int i = 0; i < crew.Count; i++)
            {
                if (WorldSight.IsMoving(crew[i]))
                {
                    _movedAt[i] = _session.Step;
                }
            }
        }

        // ---- the sheet

        private void Sheet()
        {
            string[][] rows = _toTheCrown ? Rows.Concat(GrandRows).ToArray() : Rows;
            int height = rows.Length * (CellHeight + CellGap) - CellGap;
            var sheet = new Texture2D(3 * CellWidth + 2 * CellGap, height, TextureFormat.RGB24, false);
            var target = new RenderTexture(CellWidth, CellHeight, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            RenderTexture active = RenderTexture.active;
            var list = new StringBuilder("row,concept (left),with its camera (middle),player (right)\n");
            try
            {
                sheet.SetPixels32(Enumerable.Repeat(new Color32(23, 22, 63, 255), sheet.width * sheet.height).ToArray());
                for (int row = 0; row < rows.Length; row++)
                {
                    int y = height - CellHeight - row * (CellHeight + CellGap);
                    for (int column = 0; column < 3; column++)
                    {
                        string file = column == 0 ? Path.Combine(_concepts, rows[row][0] + ".jpg") : Path.Combine(_folder, rows[row][column]);
                        if (!File.Exists(file))
                        {
                            // A play that stopped early has not taken them all: the cell stays empty.
                            Miss("the sheet has no picture " + Path.GetFileName(file));
                            continue;
                        }

                        Cell(file, target);
                        RenderTexture.active = target;
                        sheet.ReadPixels(new Rect(0f, 0f, CellWidth, CellHeight), column * (CellWidth + CellGap), y);
                    }

                    list.Append(row + 1).Append(',').Append(string.Join(",", rows[row])).Append('\n');
                }

                string path = Path.Combine(_folder, SheetName);
                File.WriteAllBytes(path, sheet.EncodeToPNG());
                File.WriteAllText(Path.ChangeExtension(path, ".csv"), list.ToString());
                _pictures.Add(path);
            }
            finally
            {
                RenderTexture.active = active;
                target.Release();
                Destroy(target);
                Destroy(sheet);
            }
        }

        // A picture made smaller, whole and in its own shape, over the ink of the interface.
        private static void Cell(string file, RenderTexture target)
        {
            if (!File.Exists(file))
            {
                throw new FileNotFoundException("a picture of the sheet is missing: " + file, file);
            }

            var picture = new Texture2D(2, 2, TextureFormat.RGBA32, true) { filterMode = FilterMode.Trilinear, wrapMode = TextureWrapMode.Clamp };
            try
            {
                if (!picture.LoadImage(File.ReadAllBytes(file)))
                {
                    throw new InvalidDataException(file + " cannot be read");
                }

                // Fills the cell and cuts what is left over, as much on both sides.
                float shape = (float)picture.width / picture.height;
                float cell = (float)CellWidth / CellHeight;
                var share = new Vector2(Mathf.Min(1f, cell / shape), Mathf.Min(1f, shape / cell));
                Graphics.Blit(picture, target, share, 0.5f * (Vector2.one - share));
            }
            finally
            {
                Destroy(picture);
            }
        }

        private static Vector3 Point(V3 point)
        {
            return new Vector3(point.X, point.Y, point.Z);
        }

        private static string Number(float value)
        {
            return value.ToString("0.###", CultureInfo.InvariantCulture);
        }

        private void OnDestroy()
        {
            Application.logMessageReceived -= OnLog;
        }

        /// <summary>The camera of a concept picture.</summary>
        private sealed class ConceptCamera
        {
            public readonly string Moment, Concept;
            public readonly Anchor From;
            public readonly Vector3 Eye, Aim;
            public readonly float FieldOfView;

            public ConceptCamera(string moment, string concept, Anchor from, Vector3 eye, Vector3 aim, float fieldOfView)
            {
                Moment = moment;
                Concept = concept;
                From = from;
                Eye = eye;
                Aim = aim;
                FieldOfView = fieldOfView;
            }
        }
    }
}
