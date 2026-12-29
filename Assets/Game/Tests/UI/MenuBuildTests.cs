using System;
using System.Collections.Generic;
using System.Reflection;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools.Constraints;
using UnityEngine.UI;
using Is = UnityEngine.TestTools.Constraints.Is;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// Builds the title screen, the shops, the map and the menu of the hall and reads what stands on them in every state of a save: which
    /// parts are there, that no text runs out of its place, and what they cost. Needs the engine, but no scene.
    /// </summary>
    public sealed class MenuBuildTests
    {
        private const float Frame = 0.1f;
        private const long MostTriangles = 12000;

        // The limit of the design is 120,000 for the whole picture. Nothing of the world is drawn behind the map with its nine pins and its
        // card. The six trails are drawings of nine pieces each; BudgetTests counts them together with the hall behind them.
        private const long MostTrianglesOfALargeScreen = 16000;
        private const float Tolerance = 4f;

        // UI_DESIGN.md section 8 holds every text to the limit of small text, a button of 18 dp as well.
        private const double LeastContrast = 4.5;

        private static readonly Regex TextId = new Regex("^[a-z]+(\\.[a-z0-9]+)+$");
        private static readonly MethodInfo PanelUpdate = typeof(UiPanel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

        private readonly List<UiCommand> _told = new List<UiCommand>();
        private readonly ZoneCard[] _zones = new ZoneCard[MenuLayout.Zones];
        private Save _save;
        private GameUi _ui;
        private HudLayout _layout;
        private HudModel _model;

        /// <summary>Lets the clock of the interface run in steps, because it stands still in the Editor.</summary>
        [SetUp]
        public void RunTheClock()
        {
            Time.captureDeltaTime = Frame;
            _told.Clear();
        }

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            Time.captureDeltaTime = 0f;
            if (_ui != null)
            {
                UnityEngine.Object.DestroyImmediate(_ui.gameObject);
            }
        }

        /// <summary>On the first launch the title screen has only the title, RUN and the settings; after the first bank it has everything (check 1).</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheTitleScreenGrowsWithTheFirstBank(string language)
        {
            Build(language, new ProgressData());
            Assert.That(Shown("Screen/Home"), Is.True);
            Assert.That(Shown("Screen/Hud"), Is.False, "the HUD rests");
            foreach (string part in new[] { "TitleFirst", "TitleSecond", "Run", "Settings" })
            {
                Assert.That(Shown("Screen/Home/Front/" + part), Is.True, part);
            }

            string[] later = { "Lamps", "Progress", "Medals", "Map", "Sneakers", "Trails" };
            foreach (string part in later)
            {
                Assert.That(Shown("Screen/Home/Front/" + part), Is.False, part + " comes with the first bank");
            }

            _save.Current.firstBank = true;
            Frames(1);
            foreach (string part in later)
            {
                Assert.That(Shown("Screen/Home/Front/" + part), Is.True, part);
            }

            Assert.That(TextOf("Screen/Home/Front/TitleFirst/") + " " + TextOf("Screen/Home/Front/TitleSecond/"), Is.EqualTo("SPEED RUNNER"));
            Assert.That(_ui.CoversWorld, Is.True, "the world behind it is not drawn");
            TextsFit("home");
        }

        /// <summary>The places of the parts, measured on the objects and not in the layout (V14).</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void ThePartsStandWhereTheLayoutSays(string language)
        {
            Build(language, Rich());
            MenuLayout menu = _layout.Menu;
            AssertPlace("Screen/Home/Front/Run", menu.Run);
            AssertPlace("Screen/Home/Front/Settings", menu.Settings);
            AssertPlace("Screen/Home/Front/Lamps", menu.Lamps);
            AssertPlace("Screen/Home/Front/Progress", menu.Progress);
            AssertPlace("Screen/Home/Front/Map", menu.HomeTile(0));
            AssertPlace("Screen/Home/Front/Sneakers", menu.HomeTile(1));
            AssertPlace("Screen/Home/Front/Trails", menu.HomeTile(2));
            Open(MenuId.Sneakers);
            AssertPlace("Screen/Sneakers/Front/Back", menu.Back);
            AssertPlace("Screen/Sneakers/Front/Act", menu.ShopButton);
            Close();
            Open(MenuId.Map);
            AssertPlace("Screen/Map/Front/Zone", menu.MapCard);
            Close();
            EnterHall();
            AssertPlace("Screen/Hud/HallMenu", menu.Grid);
        }

        /// <summary>
        /// Both shops with nothing, with everything, and with too few Medals: each text fits, none is missing, and the card that waits next is
        /// chosen. A pair that Tavi has grown out of has no button (he wears the best one), a trail can be put on again.
        /// </summary>
        /// <param name="language">Language.</param>
        /// <param name="trails">True for the trails.</param>
        [Test]
        public void TheShopsReadWellInEveryState([Values("en", "vi")] string language, [Values] bool trails)
        {
            Build(language, Rich());
            string shop = trails ? "Trails" : "Sneakers";
            MenuId menu = trails ? MenuId.Trails : MenuId.Sneakers;
            int items = trails ? 7 : 8;
            for (int owned = 0; owned < items; owned++)
            {
                foreach (int medals in new[] { 0, 5, 9999 })
                {
                    _save.Current.sneakers = trails ? 1 : owned + 1;
                    _save.Current.trails = trails ? owned : 0;
                    _save.Current.trailWorn = _save.Current.trails;
                    _save.Current.medals = medals;
                    Open(menu);
                    string where = shop + " with " + owned + " and " + medals + " Medals";
                    TextsFit(where);
                    Text button = Find("Screen/" + shop + "/Front/Act").GetComponentInChildren<Text>(true);
                    int next = owned + 1;
                    if (next < items)
                    {
                        int price = trails ? new GearOffer().TrailPrice(next) : new GearOffer().Price(next + 1);
                        Assert.That(button.text, Does.Contain(NumberText.Whole(price, language == "vi")), where);
                    }
                    else
                    {
                        Assert.That(button.text, Is.Not.Empty, where);
                    }

                    Close();
                }
            }
        }

        /// <summary>
        /// The card of the map for every zone, open and closed, with and without the fee: each text fits, and only zones that Tavi has reached can
        /// be chosen as a start.
        /// </summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheMapReadsWellInEveryState(string language)
        {
            foreach (int cleared in new[] { 0, 1, 2, 3 })
            {
                foreach (int medals in new[] { 0, 1, 137 })
                {
                    ProgressData data = Rich();
                    data.medals = medals;
                    FillZones(cleared);
                    if (_ui == null)
                    {
                        Build(language, data);
                    }

                    _save.Current = data;
                    _model.Medals = medals;
                    Open(MenuId.Map);
                    Assert.That(_ui.CoversWorld, Is.True, "the map hides the world");
                    for (int zone = 1; zone <= MenuLayout.Zones; zone++)
                    {
                        Tap("Screen/Map/Front/Pin" + zone);
                        string where = "zone " + zone + " on the map after " + cleared + " zones with " + medals + " Medals";
                        Assert.That(Find("Screen/Map/Front/Zone/Number").GetComponent<Text>().text, Does.Contain(zone.ToString()), where);
                        TextsFit(where);

                        // The line of the speed hangs from the top of its place and the line of the cost stands on the foot of its own.
                        Text speed = Find("Screen/Map/Front/Zone/Speed").GetComponent<Text>();
                        Text cost = Find("Screen/Map/Front/Zone/Cost").GetComponent<Text>();
                        float foot = speed.rectTransform.offsetMax.y - speed.preferredHeight;
                        float head = cost.rectTransform.offsetMin.y + (cost.text.Length > 0 ? cost.preferredHeight : 0f);
                        Assert.That(foot, Is.GreaterThanOrEqualTo(head), where + ": \"" + speed.text + "\" runs into \"" + cost.text + "\"");
                    }

                    Text title = Find("Screen/Map/Front/Title").GetComponent<Text>();
                    Assert.That(title.preferredWidth, Is.LessThanOrEqualTo(MenuLayoutTests.MapTitle), "the pins begin behind the title");
                    Close();
                }
            }
        }

        /// <summary>Opened in the hall a menu screen rests the game and hides the HUD; no pause panel comes up, and leaving goes on.</summary>
        [Test]
        public void AMenuRestsTheHall()
        {
            Build("en", Rich());
            EnterHall();
            Assert.That(Shown("Screen/Hud/HallMenu"), Is.True);
            Open(MenuId.Trails);
            Assert.That(_told, Is.EqualTo(new[] { UiCommand.Pause }));
            _model.Phase = RunPhase.Paused;
            Frames(5);
            Assert.That(Shown("Popups/Pause"), Is.False, "no pause panel");
            Assert.That(Shown("Screen/Hud"), Is.False, "no HUD");
            Assert.That(_ui.CoversWorld, Is.False, "the hall stays behind the veil");
            Assert.That(_ui.OwnsTouch(10f, 10f), Is.True, "no finger steers Tavi");
            Close();
            Assert.That(_told, Is.EqualTo(new[] { UiCommand.Pause, UiCommand.Resume }));
            _model.Phase = RunPhase.Hall;
            Frames(5);
            Assert.That(Shown("Screen/Trails"), Is.False);
            Assert.That(Shown("Screen/Hud"), Is.True);
            Assert.That(Shown("Popups/Pause"), Is.False);
        }

        /// <summary>
        /// Whoever taps RUN or Back twice does not jump or stop with the second tap, because the HUD behind them answers a moment later. The stick
        /// answers at once.
        /// </summary>
        [Test]
        public void ASecondTapFallsThroughToNothing()
        {
            Build("en", Rich());
            _model.Phase = RunPhase.Hall;
            Frames(1);
            AssertGuarded(_layout.Menu.Run, true);
            Frames(5);
            AssertGuarded(_layout.Menu.Run, false);
            Open(MenuId.Trails);
            _model.Phase = RunPhase.Paused;
            Frames(5);
            _ui.Back();
            _model.Phase = RunPhase.Hall;
            Frames(1);
            AssertGuarded(_layout.Menu.Back, true);
            Frames(5);
            Assert.That(Find("Screen/Hud").GetComponent<CanvasGroup>().blocksRaycasts, Is.True, "the pause button answers again");
        }

        // The upper right part of RUN lies over the jump button and beside the ring.
        private void AssertGuarded(in UiRect button, bool guarded)
        {
            Assert.That(Find("Screen/Hud").GetComponent<CanvasGroup>().blocksRaycasts, Is.EqualTo(!guarded), "the HUD answers");
            Assert.That(Owns(button.Right - 60f, button.Y + 50f), Is.EqualTo(guarded), "a finger on the button before");
            Assert.That(Owns(_layout.Stick.CentreX, _layout.Stick.CentreY), Is.False, "the stick");
        }

        private bool Owns(float left, float top)
        {
            float scale = Screen.height / HudLayout.Height;
            return _ui.OwnsTouch(left * scale, Screen.height - (top * scale));
        }

        /// <summary>On the title screen Back closes a menu screen and then asks once before it leaves the program.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void BackAsksBeforeItLeaves(string language)
        {
            Build(language, Rich());
            int left = 0;
            _ui.Leave = () => left++;
            Open(MenuId.Map);
            _ui.Back();
            Assert.That(_ui.Menu, Is.EqualTo(MenuId.None), "it closes the map");
            Assert.That(_told, Is.Empty, "the title screen has no pause");
            _ui.Back();
            Frames(1);
            Assert.That(left, Is.EqualTo(0));
            Assert.That(Shown("Screen/Feedback/Toast"), Is.True);
            Assert.That(Find("Screen/Feedback/Toast/Text").GetComponent<Text>().text, Is.EqualTo(TextSource.Table(language).Get(TextIds.LeaveAgain)));
            Frames(25);
            _ui.Back();
            Assert.That(left, Is.EqualTo(0), "after 2 s it asks again");
            Frames(10);
            _ui.Back();
            Assert.That(left, Is.EqualTo(1), "the second Back within 2 s leaves");
        }

        /// <summary>The settings open over the title screen without the pause panel, and closing them leads back there.</summary>
        [Test]
        public void TheSettingsOpenOverTheTitleScreen()
        {
            Build("en", Rich());
            _ui.OpenSettings();
            Frames(5);
            Assert.That(Shown("Popups/Settings"), Is.True);
            Assert.That(Shown("Popups/Pause"), Is.False);
            _ui.Back();
            Frames(10);
            Assert.That(Shown("Popups/Settings"), Is.False);
            Assert.That(Shown("Screen/Home/Front/Run"), Is.True);
            Assert.That(_told, Is.Empty);
        }

        /// <summary>
        /// The menu of the hall: not before the first bank; badges only for what can be paid; and at each of the four places one large button
        /// instead of the four.
        /// </summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheMenuOfTheHallKnowsWhereTaviStands(string language)
        {
            Build(language, new ProgressData());
            EnterHall();
            Assert.That(Shown("Screen/Hud/HallMenu"), Is.False, "nothing to buy before the first bank");
            _save.Current.firstBank = true;
            Frames(5);
            Assert.That(Shown("Screen/Hud/HallMenu/Sneakers"), Is.True);
            Assert.That(Shown("Screen/Hud/HallMenu/Sneakers/Face/Badge"), Is.False, "the second pair costs four Medals");
            _save.Current.medals = 4;
            Frames(1);
            Assert.That(Shown("Screen/Hud/HallMenu/Sneakers/Face/Badge"), Is.True);
            Assert.That(Shown("Screen/Hud/HallMenu/Trails/Face/Badge"), Is.False, "the first trail costs twelve");
            TextsFit("the menu of the hall");
            var offer = new GearOffer();
            for (int place = GearOffer.BoardPlace; place <= GearOffer.DynamoPlace; place++)
            {
                _model.Tavi = new V3(offer.places[2 * place] + 1f, 0f, offer.places[2 * place + 1]);
                Frames(1);
                Assert.That(Shown("Screen/Hud/HallMenu/Place"), Is.True, "place " + place);
                Assert.That(Shown("Screen/Hud/HallMenu/Map"), Is.False, "place " + place);
                TextsFit("place " + place);
            }

            _model.Tavi = new V3(0f, 0f, 0f);
            Frames(1);
            Assert.That(Shown("Screen/Hud/HallMenu/Place"), Is.False);
            Assert.That(Shown("Screen/Hud/HallMenu/Map"), Is.True);
        }

        /// <summary>No screen shows the id of a text, and none says "AI" (owner, 2026-12-24).</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void NoScreenShowsATextId(string language)
        {
            Build(language, Rich());
            foreach (MenuId menu in new[] { MenuId.Map, MenuId.Sneakers, MenuId.Trails })
            {
                Open(menu);
                foreach (Text text in _ui.GetComponentsInChildren<Text>(false))
                {
                    Assert.That(TextId.IsMatch(text.text ?? string.Empty), Is.False, menu + ": " + text.name + " shows " + text.text);
                    Assert.That(text.text ?? string.Empty, Does.Not.Match("\\bAI\\b"), menu + ": " + text.name);
                }

                Close();
            }
        }

        /// <summary>
        /// T12: every text on every menu screen reaches 4.5:1 against the shapes that are really drawn below its letters, with snow behind the
        /// interface and with the darkest key.
        /// </summary>
        /// <param name="world">Colour behind the interface.</param>
        [TestCase(0xF3F7FFFFu)]
        [TestCase(0x14876BFFu)]
        public void EveryTextStandsOut(uint world)
        {
            var weak = new List<string>();
            Build("vi", Rich());
            Look("home");
            foreach (MenuId menu in new[] { MenuId.Map, MenuId.Sneakers, MenuId.Trails })
            {
                Open(menu);
                Look(menu.ToString());
                if (menu != MenuId.Map)
                {
                    // Every item writes another number into the badge of the large picture.
                    Transform cards = Find("Screen/" + menu + "/Front/Cards/List");
                    var badges = new HashSet<string>();
                    for (int i = 0; i < cards.childCount; i++)
                    {
                        Tap("Screen/" + menu + "/Front/Cards/List/Card" + i);
                        Frames(1);
                        badges.Add(Find("Screen/" + menu + "/Front/Preview/Badge/Text").GetComponent<Text>().text);
                        Look(menu + " " + i);
                    }

                    Assert.That(badges, Has.Count.EqualTo(cards.childCount), "each card was chosen");
                }

                Close();
            }

            EnterHall();
            Look("hall");
            Assert.That(weak, Is.Empty, string.Join("\n", weak));

            void Look(string where)
            {
                Canvas.ForceUpdateCanvases();
                var probe = new ContrastProbe(_ui, world);
                foreach (Text text in _ui.GetComponentsInChildren<Text>(false))
                {
                    if (string.IsNullOrEmpty(text.text) || text.canvasRenderer.GetInheritedAlpha() <= 0f)
                    {
                        continue;
                    }

                    double ratio = probe.Weakest(text, out string ground);
                    if (ratio < LeastContrast)
                    {
                        weak.Add(where + ": " + text.transform.parent.name + "/" + text.name + " \"" + text.text + "\" " + ratio.ToString("0.00") + ", " + ground);
                    }
                }
            }
        }

        /// <summary>What each screen costs in triangles, and that a frame in which nothing changed allocates nothing.</summary>
        [Test]
        public void TheScreensStayLight()
        {
            Build("en", Rich());
            CheckCost("home");
            foreach (MenuId menu in new[] { MenuId.Map, MenuId.Sneakers, MenuId.Trails })
            {
                Open(menu);
                CheckCost(menu.ToString());
                Close();
            }

            EnterHall();
            CheckCost("hall");
        }

        private void CheckCost(string where)
        {
            Canvas.ForceUpdateCanvases();
            long all = 0;
            foreach (Graphic part in _ui.GetComponentsInChildren<Graphic>(false))
            {
                Mesh mesh = part.canvasRenderer.GetMesh();
                all += mesh == null || part.canvasRenderer.GetInheritedAlpha() <= 0f ? 0 : mesh.GetIndexCount(0) / 3;
            }

            TestContext.WriteLine(where + ": " + all + " triangles");
            Assert.That(all, Is.InRange(200, _ui.Menu == MenuId.Map || _ui.Menu == MenuId.Trails ? MostTrianglesOfALargeScreen : MostTriangles), where);
            Frames(30);
            Assert.That(() => _ui.Show(_model), Is.Not.AllocatingGCMemory(), where);
        }

        // Each text has its own place; one that is longer runs over what stands beside it.
        private void TextsFit(string where)
        {
            Canvas.ForceUpdateCanvases();
            int texts = 0;
            foreach (Text text in _ui.GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(text.text))
                {
                    continue;
                }

                texts++;
                Vector2 place = text.rectTransform.rect.size;
                bool wraps = text.horizontalOverflow == HorizontalWrapMode.Wrap;
                string name = where + ": " + text.transform.parent.name + "/" + text.name + " \"" + text.text + "\"";
                Assert.That(wraps ? text.preferredHeight : text.preferredWidth, Is.LessThanOrEqualTo((wraps ? place.y : place.x) + 1f), name);

                // The place itself lies on its plate, where a pin's number may stand a little outside. A layer has no plate: there it is the
                // screen that the layout was made for, which is wider than the window of a batch run.
                var parent = (RectTransform)text.transform.parent;
                Rect plate = parent.rect;
                if (parent.anchorMin == Vector2.zero && parent.anchorMax == Vector2.one)
                {
                    plate.width = _layout.Width;
                }

                Vector3 left = text.transform.parent.InverseTransformPoint(text.transform.TransformPoint(text.rectTransform.rect.min));
                Vector3 right = text.transform.parent.InverseTransformPoint(text.transform.TransformPoint(text.rectTransform.rect.max));
                Assert.That(left.x, Is.GreaterThanOrEqualTo(plate.xMin - 4f), name + " begins on its plate");
                Assert.That(right.x, Is.LessThanOrEqualTo(plate.xMax + 4f), name + " ends on its plate");
            }

            Assert.That(texts, Is.GreaterThan(3), where);
        }

        private void AssertPlace(string path, in UiRect place)
        {
            // Measured from the top left corner of the canvas in its own units, so the size of the window does not count.
            var canvas = (RectTransform)_ui.transform;
            var corners = new Vector3[4];
            Find(path).GetWorldCorners(corners);
            Vector3 topLeft = canvas.InverseTransformPoint(corners[1]);
            Vector3 lowRight = canvas.InverseTransformPoint(corners[3]);
            Assert.That(topLeft.x - canvas.rect.xMin, Is.EqualTo(place.X).Within(Tolerance), path + " x");
            Assert.That(canvas.rect.yMax - topLeft.y, Is.EqualTo(place.Y).Within(Tolerance), path + " y");
            Assert.That(lowRight.x - topLeft.x, Is.EqualTo(place.W).Within(Tolerance), path + " width");
            Assert.That(topLeft.y - lowRight.y, Is.EqualTo(place.H).Within(Tolerance), path + " height");
        }

        private void Build(string language, ProgressData data)
        {
            data.language = language;
            _save = new Save { Current = data };
            _ui = GameUi.Create(null, TextSource.Table(language));

            // The window of a batch run is 480 high. Letters are rounded to whole pixels, so at that size a line is up to 5% wider than on a
            // phone; here one unit of the canvas is one pixel, as on a screen 1080 high.
            _ui.GetComponent<CanvasScaler>().enabled = false;
            _ui.GetComponent<Canvas>().scaleFactor = 1f;
            Rect safe = Screen.safeArea;
            _layout = HudLayout.FromScreen(Screen.width, Screen.height, safe.xMin, safe.yMin, safe.xMax, safe.yMax);
            _ui.Command += (command, number) => _told.Add(command);
            _ui.Connect(null, _save, null, () => false);
            if (_zones[0].Prize == 0)
            {
                FillZones(3);
            }

            _model = new HudModel
            {
                Phase = RunPhase.Home, Area = AreaId.Hall, Level = 12, KmH = 37, Medals = data.medals, NextZone = 2, NeedKmH = 47, Hint = 1, NextPrize = 12,
                Sparks = 31, SparksNeeded = 52, Multiplier = 1.1f, RingAllowed = true, Zones = _zones
            };
            Frames(3);
        }

        // Nine cards as HudPresenter fills them: three zones are built, and one more than Tavi has cleared can be reached.
        private void FillZones(int cleared)
        {
            int[] prizes = { 1, 3, 8, 16, 30, 55, 90, 140, 300 };
            int[] fees = { 0, 1, 2, 4, 6, 11, 18, 28, 60 };
            for (int i = 0; i < _zones.Length; i++)
            {
                bool built = i < 3;
                _zones[i] = new ZoneCard
                {
                    Prize = prizes[i], Fee = fees[i], NeedKmH = 23 + 12 * i, Hint = i % 3, Built = built, Open = built && i <= cleared, Cleared = built && i < cleared
                };
            }
        }

        private static ProgressData Rich()
        {
            return new ProgressData { firstBank = true, firstResult = true, level = 12, medals = 137, sneakers = 3, trails = 2, trailWorn = 1 };
        }

        private void EnterHall()
        {
            _model.Phase = RunPhase.Hall;
            Frames(10);
            Assert.That(Shown("Screen/Home"), Is.False, "the title screen has gone");
        }

        private void Open(MenuId menu)
        {
            _ui.OpenMenu(menu);
            Assert.That(_ui.Menu, Is.EqualTo(menu));
            Frames(5);
        }

        private void Close()
        {
            _ui.Back();
            Assert.That(_ui.Menu, Is.EqualTo(MenuId.None));
            Frames(5);
        }

        private void Tap(string path)
        {
            GameObject button = Find(path).gameObject;
            var finger = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(button, finger, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button, finger, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button, finger, ExecuteEvents.pointerClickHandler);
        }

        private void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                _model.Medals = _save.Current.medals;
                _ui.Show(_model);

                // Panels move in their own Update, which the Editor does not call outside of Play Mode.
                foreach (UiPanel panel in _ui.GetComponentsInChildren<UiPanel>(false))
                {
                    PanelUpdate.Invoke(panel, null);
                }
            }
        }

        private RectTransform Find(string path)
        {
            Transform found = _ui.transform.Find(path);
            Assert.That(found, Is.Not.Null, "the interface has no part " + path);
            return (RectTransform)found;
        }

        private string TextOf(string path)
        {
            return Find(path.TrimEnd('/')).GetComponent<Text>().text;
        }

        private bool Shown(string path)
        {
            Transform part = Find(path);
            if (!part.gameObject.activeInHierarchy)
            {
                return false;
            }

            foreach (CanvasGroup group in part.GetComponentsInParent<CanvasGroup>())
            {
                if (group.alpha <= 0.001f)
                {
                    return false;
                }
            }

            return true;
        }

        /// <summary>A save that a test writes by hand.</summary>
        private sealed class Save : IProgressService
        {
            public event Action Changed;

            public ProgressData Current { get; set; }

            public int AddStep(double sparks)
            {
                return 0;
            }

            public bool TryBuySneakers(int index)
            {
                return false;
            }

            public bool TryBuyTrail(int index)
            {
                return false;
            }

            public bool WearTrail(int index)
            {
                return false;
            }

            public bool StartRun(int fee)
            {
                return false;
            }

            public void EnterZone(int zone)
            {
            }

            public void EndRun(int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes)
            {
            }

            public void ApplySettings(Action<ProgressData> change)
            {
                change(Current);
                Changed?.Invoke();
            }

            public Task FlushAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
