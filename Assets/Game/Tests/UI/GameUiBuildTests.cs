using System.Collections.Generic;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// Builds the real interface and reads what stands on it: no missing text, no "AI" on it (owner, 2026-12-24),
    /// no prices after a knock-out (T11), and who owns a touch. Needs the engine.
    /// </summary>
    public sealed class GameUiBuildTests
    {
        // A tenth of what a whole picture may have, V15.
        private const long MostTriangles = 12000;

        private static readonly Regex TextId =new Regex("^[a-z]+(\\.[a-z0-9]+)+$");
        private static readonly string[] CrewNames = { "Bax", "Tabbo", "Enta", "Tilda", "Uppa", "Altie", "Eski", "Asti" };

        private GameUi _ui;
        private HudLayout _layout;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            if (_ui != null)
            {
                Object.DestroyImmediate(_ui.gameObject);
            }
        }

        /// <summary>No part shows the id of a text instead of the text.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void NoPartShowsATextId(string language)
        {
            Build(language);
            _ui.Show(InHall());
            _ui.Show(InZone());
            _ui.Show(OnPlaza());
            int texts = 0;
            foreach (Text text in _ui.GetComponentsInChildren<Text>(true))
            {
                texts++;
                Assert.That(TextId.IsMatch(text.text ?? string.Empty), Is.False, text.name + " shows " + text.text);
            }

            Assert.That(texts, Is.GreaterThan(30));
        }

        /// <summary>No plate and no chip hangs over a co-player, neither in the hall nor in a zone (owner, 2026-12-24).</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void NoLabelHangsOverACoPlayer(string language)
        {
            Build(language);
            var crew = new List<CrewView> { default };
            for (int id = 0; id < CrewNames.Length; id++)
            {
                crew[0] = Runner(id, AreaId.Hall, LabelKind.Plate);
                _ui.Show(InHall());
                _ui.ShowCrew(crew);
                crew[0] = Runner(id, AreaId.Zone1, LabelKind.Chip);
                _ui.Show(InZone());
                _ui.ShowCrew(crew);
            }

            // A label gets its text when it is given to a co-player.
            int labels = 0;
            foreach (Text text in _ui.GetComponentsInChildren<Text>(true))
            {
                string parent = text.transform.parent.name;
                if (text.name == "Ai" && (parent.StartsWith("Plate") || parent.StartsWith("Chip")))
                {
                    labels++;
                    Assert.That(text.text, Is.Empty, parent);
                }
            }

            Assert.That(labels, Is.EqualTo(2 * CrewLabelPlacer.MaxLabels), "labels that were looked at");
        }

        /// <summary>Both result panels list the co-players of the run without "AI"; after a knock-out no Medals are named.</summary>
        /// <param name="language">Language.</param>
        /// <param name="banked">True for the panel after a bank.</param>
        [TestCase("en", true)]
        [TestCase("vi", true)]
        [TestCase("en", false)]
        [TestCase("vi", false)]
        public void ResultListsCoPlayersWithoutAi(string language, bool banked)
        {
            Build(language);
            HudModel model = OnPlaza();
            model.Phase = RunPhase.Result;
            _ui.Show(model);
            _ui.ShowResult(new ResultModel
            {
                Banked = banked,
                Cause = banked ? HitCause.None : HitCause.Boot,
                Prize = banked ? 3 : 0,
                NextPairMissing = 1,
                First = 2,
                RanWith = new[] { 0, 2, 5 }
            });
            string all = string.Empty;
            bool named = false;
            foreach (Text text in _ui.GetComponentsInChildren<Text>(false))
            {
                if (!IsUnder(text.transform, "Result"))
                {
                    continue;
                }

                all += text.text + "\n";
                Assert.That(text.text, Does.Not.Match("\\bAI\\b"));
                foreach (string name in CrewNames)
                {
                    named |= text.text.Contains(name);
                }
            }

            Assert.That(named, Is.True, "the co-players of the run are listed: " + all);
            string medal = language == "vi" ? "huy chương" : "medal";
            Assert.That(all.ToLowerInvariant().Contains(medal), Is.EqualTo(banked), all);
        }

        /// <summary>The plate at the top names the speed a zone needs, and its line never runs into the prize beside it.</summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheGoalLineKeepsOffThePrize(string language)
        {
            Build(language);
            Transform plate = _ui.transform.Find("Screen/Hud/GoalPlate");
            foreach (int hint in new[] { 0, 1, 2 })
            {
                foreach (int need in new[] { 23, 118 })
                {
                    HudModel model = InHall();
                    model.Hint = hint;
                    model.NeedKmH = need;
                    _ui.Show(model);
                    foreach (string part in new[] { "Name", "Hint" })
                    {
                        Text text = plate.Find(part).GetComponent<Text>();
                        Assert.That(text.preferredWidth, Is.LessThanOrEqualTo(text.rectTransform.sizeDelta.x), text.text);
                    }

                    if (hint < 2 && need == 23)
                    {
                        Assert.That(plate.Find("Hint").GetComponent<Text>().text, Does.Contain("23 km/h"));
                    }
                }
            }
        }

        /// <summary>
        /// Behind a Go gate the plaza goes on for some metres, and before the shutter of the Press Hall he waits there: the plate names the zone
        /// that comes, not the one that he has cleared.
        /// </summary>
        [Test]
        public void BehindAGateThePlateNamesTheNextZone()
        {
            Build("en");
            HudModel model = OnPlaza();
            model.Area = AreaId.Plaza4;
            model.NextZone = 5;
            model.OnPlatform = false;
            _ui.Show(model);
            Transform plate = _ui.transform.Find("Screen/Hud/GoalPlate");
            string name = plate.Find("Name").GetComponent<Text>().text;
            string line = plate.Find("Hint").GetComponent<Text>().text;
            model.Phase = RunPhase.Zone;
            model.Area = AreaId.Zone4;
            _ui.Show(model);
            Assert.That(plate.Find("Name").GetComponent<Text>().text, Is.Not.EqualTo(name), "zone 4 has another name");
            model.Area = AreaId.Zone5;
            _ui.Show(model);
            Assert.That(plate.Find("Name").GetComponent<Text>().text, Is.EqualTo(name));
            Assert.That(plate.Find("Hint").GetComponent<Text>().text, Is.EqualTo(line));
        }

        /// <summary>
        /// What the interface costs in each picture, in triangles: text, icons and plates are meshes as well. V15 counts them with the
        /// world; here they are counted alone, without a scene.
        /// </summary>
        [Test]
        public void TheInterfaceStaysLight()
        {
            Build("en");
            foreach ((string name, HudModel model) in new[] { ("hall", InHall()), ("zone", InZone()), ("plaza", OnPlaza()) })
            {
                _ui.Show(model);
                Canvas.ForceUpdateCanvases();
                var parts = new SortedDictionary<string, long>();
                long all = 0;
                foreach (Graphic part in _ui.GetComponentsInChildren<Graphic>(false))
                {
                    Mesh mesh = part.canvasRenderer.GetMesh();
                    if (mesh == null || part.canvasRenderer.GetInheritedAlpha() <= 0f)
                    {
                        continue;
                    }

                    long triangles = mesh.GetIndexCount(0) / 3;
                    string path = part.transform.parent.parent.name + "/" + part.transform.parent.name + "/" + part.name;
                    parts.TryGetValue(path, out long sum);
                    parts[path] = sum + triangles;
                    all += triangles;
                }

                var largest = new List<KeyValuePair<string, long>>(parts);
                largest.Sort((a, b) => b.Value.CompareTo(a.Value));
                TestContext.WriteLine(name + ": " + all + " triangles, the largest: " + string.Join(", ", largest.GetRange(0, Mathf.Min(16, largest.Count))));
                Assert.That(all, Is.InRange(500, MostTriangles), name);
            }
        }

        /// <summary>
        /// At the fence that closes this version the panel says why it pays the last safe prize. The words fit, nothing lies over them, and
        /// the panel stays inside the screen. After a bank they are not there.
        /// </summary>
        /// <param name="language">Language.</param>
        [TestCase("en")]
        [TestCase("vi")]
        public void TheClosedFenceIsExplained(string language)
        {
            Build(language);
            HudModel model = InZone();
            model.Phase = RunPhase.Result;
            _ui.Show(model);
            var result = new ResultModel { Banked = true, Prize = 1, NextPairMissing = 3, First = 2, RanWith = new[] { 0, 2, 5 } };
            _ui.ShowResult(result);
            Transform body = _ui.transform.Find("Popups/Result/Body");
            var line = (RectTransform)body.Find("Banked/End");
            float before = ((RectTransform)body).sizeDelta.y;
            Assert.That(line.gameObject.activeSelf, Is.False, "after a bank");
            _ui.HideResult();
            result.AtFence = true;
            _ui.ShowResult(result);
            Assert.That(line.gameObject.activeSelf, Is.True, "at the fence");
            Text text = line.GetComponent<Text>();
            Assert.That(text.text, Is.EqualTo(TextSource.Table(language).Get(TextIds.WayEnds)));
            Assert.That(text.preferredHeight, Is.LessThanOrEqualTo(line.sizeDelta.y), "its lines fit");
            float height = ((RectTransform)body).sizeDelta.y;
            Assert.That(height, Is.GreaterThan(before).And.LessThanOrEqualTo(984f), "height of the panel");
            var next = (RectTransform)body.Find("Banked/NextPair");
            var gain = (RectTransform)body.Find("Banked/Gain");
            Assert.That(TopOf(line), Is.GreaterThanOrEqualTo(TopOf(gain) + gain.sizeDelta.y), "below the prize");
            Assert.That(TopOf(line) + line.sizeDelta.y, Is.LessThanOrEqualTo(TopOf(next)), "above the next pair");
        }

        // Pixels below the top of the parent; every part of a panel hangs there by its middle.
        private static float TopOf(RectTransform part)
        {
            return -part.anchoredPosition.y - 0.5f * part.sizeDelta.y;
        }

        /// <summary>The Pause button owns its touches, the side of the stick does not, and an open panel owns all.</summary>
        [Test]
        public void TouchesBelongToButtonsAndPanels()
        {
            Build("en");
            _ui.Show(InHall());
            UiRect pause = _layout.PauseTouch;
            UiRect stick = _layout.Stick;
            Assert.That(Owns(pause.CentreX, pause.CentreY), Is.True, "Pause");
            Assert.That(Owns(stick.CentreX, stick.CentreY), Is.False, "stick");

            HudModel paused = InHall();
            paused.Phase = RunPhase.Paused;
            _ui.Show(paused);
            Assert.That(Owns(stick.CentreX, stick.CentreY), Is.True, "stick behind the pause panel");
        }

        /// <summary>When the game cannot be saved the player reads it once in one line, and the line goes away.</summary>
        /// <param name="language">Language.</param>
        /// <param name="notice">1: it is tried again; 2: nothing of this session is kept.</param>
        [Test]
        public void ASaveThatFailsIsTold([Values("en", "vi")] string language, [Values(1, 2)] int notice)
        {
            Build(language);
            Transform toast = _ui.transform.Find("Screen/Feedback/Toast");
            Assert.That(toast.gameObject.activeSelf, Is.False, "nothing is told while saving works");
            HudModel model = InHall();
            model.SaveNotice = notice;
            _ui.Show(model);
            Assert.That(toast.gameObject.activeSelf, Is.True, "the line shows");
            string line = toast.Find("Text").GetComponent<Text>().text;
            Assert.That(line, Is.EqualTo(TextSource.Table(language).Get(TextIds.SaveNotice[notice - 1])));
            Assert.That(line, Is.Not.Empty.And.Not.EqualTo(TextIds.SaveNotice[notice - 1]));
        }

        private void Build(string language)
        {
            _ui = GameUi.Create(null, TextSource.Table(language));
            Rect safe = Screen.safeArea;
            _layout = HudLayout.FromScreen(Screen.width, Screen.height, safe.xMin, safe.yMin, safe.xMax, safe.yMax);
            _ui.Bind(new MiddleOfTheScreen(_layout.Width));

            // The HUD fades in with the clock, and labels wait for it. The clock may stand still in an EditMode test.
            _ui.Show(InHall());
            _ui.transform.Find("Screen").Find("Hud").GetComponent<CanvasGroup>().alpha = 1f;
        }

        private bool Owns(float x, float y)
        {
            float scale = Screen.height / HudLayout.Height;
            return _ui.OwnsTouch(x * scale, (HudLayout.Height - y) * scale);
        }

        private static bool IsUnder(Transform item, string name)
        {
            for (Transform at = item; at != null; at = at.parent)
            {
                if (at.name == name)
                {
                    return true;
                }
            }

            return false;
        }

        private static CrewView Runner(int id, AreaId area, LabelKind label)
        {
            return new CrewView { Id = id, Drawn = true, Label = label, State = new RunnerState { Area = area } };
        }

        private static HudModel InHall()
        {
            return new HudModel
            {
                Phase = RunPhase.Hall,
                Area = AreaId.Hall,
                Level = 12,
                KmH = 37,
                Medals = 26,
                NextZone = 2,
                NeedKmH = 47,
                Hint = 1,
                NextPrize = 12,
                Sparks = 31,
                SparksNeeded = 52,
                Multiplier = 1.1f,
                RingAllowed = true,
                Tavi = new V3(0f, 0f, -100f)
            };
        }

        private static HudModel InZone()
        {
            HudModel model = InHall();
            model.Phase = RunPhase.Zone;
            model.Area = AreaId.Zone1;
            model.RingAllowed = false;
            model.ZoneProgress = 0.4f;
            return model;
        }

        private static HudModel OnPlaza()
        {
            HudModel model = InHall();
            model.Phase = RunPhase.Plaza;
            model.Area = AreaId.Plaza1;
            model.OnPlatform = true;
            model.Prize = 3;
            return model;
        }

        /// <summary>A camera that shows every point with Z 0 in the middle of the screen; everything else lies behind it.</summary>
        private sealed class MiddleOfTheScreen : IScreenMap
        {
            private readonly float _width;

            public MiddleOfTheScreen(float width)
            {
                _width = width;
            }

            public bool TryProject(V3 world, out float x, out float y, out float pixelsPerMetre)
            {
                x = 0.5f * _width;
                y = 320f;
                pixelsPerMetre = 120f;
                return world.Z > -1f;
            }
        }
    }
}
