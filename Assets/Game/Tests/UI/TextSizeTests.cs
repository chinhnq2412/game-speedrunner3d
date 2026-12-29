using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// The setting Text size on every screen (UI_DESIGN.md section 8, acceptance check 17): the letters grow while a screen is open, no text leaves
    /// its place, no panel changes its size, and the way back gives the picture of before. Needs the engine, but no scene.
    /// </summary>
    public sealed class TextSizeTests
    {
        private UiBench _bench;

        /// <summary>Removes the interface.</summary>
        [TearDown]
        public void Clean()
        {
            _bench?.Dispose();
            _bench = null;
        }

        /// <summary>The title screen and the three menu screens.</summary>
        /// <param name="language">Language.</param>
        /// <param name="step">Setting Text size.</param>
        [TestCase("en", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 1)]
        [TestCase("vi", 2)]
        public void TheMenusHaveRoom(string language, int step)
        {
            Build(language, RunPhase.Home);
            Compare("home", step, "Screen/Home");
            foreach (MenuId menu in new[] { MenuId.Map, MenuId.Sneakers, MenuId.Trails })
            {
                _bench.Ui.OpenMenu(menu);
                _bench.Frames(6);
                Compare(menu.ToString(), step, "Screen/" + menu);
                _bench.Ui.Back();
                _bench.Frames(6);
            }
        }

        /// <summary>The HUD in the hall and in a zone, with the Spin Ring on and off.</summary>
        /// <param name="language">Language.</param>
        /// <param name="step">Setting Text size.</param>
        [TestCase("en", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 1)]
        [TestCase("vi", 2)]
        public void TheHudHasRoom(string language, int step)
        {
            Build(language, RunPhase.Hall);
            Compare("the hall", step, "Screen/Hud");
            _bench.Model.RingOn = true;
            _bench.Frames(3);
            Compare("the Spin Ring", step, "Screen/Hud");
            _bench.Model.RingOn = false;
            _bench.Model.Phase = RunPhase.Zone;
            _bench.Model.Area = AreaId.Zone2;
            _bench.Frames(6);
            Compare("a zone", step, "Screen/Hud", grows: false);
        }

        /// <summary>The pause panel and both result panels.</summary>
        /// <param name="language">Language.</param>
        /// <param name="step">Setting Text size.</param>
        [TestCase("en", 1)]
        [TestCase("en", 2)]
        [TestCase("vi", 1)]
        [TestCase("vi", 2)]
        public void ThePanelsHaveRoom(string language, int step)
        {
            Build(language, RunPhase.Paused);
            Compare("pause", step, "Popups/Pause");
            foreach (bool banked in new[] { true, false })
            {
                Clean();
                Build(language, RunPhase.Result);
                _bench.Ui.ShowResult(new ResultModel
                {
                    Banked = banked, Cause = banked ? HitCause.None : HitCause.Boot, Prize = banked ? 3 : 0, NextPairMissing = 1, First = 2,
                    RanWith = new[] { 0, 2, 5 }
                });
                _bench.Frames(20);
                Compare(banked ? "banked" : "knocked out", step, "Popups/Result");
            }
        }

        /// <summary>T12 on the pause panel and both result panels: every text reaches 4.5:1 against what is really drawn below its letters.</summary>
        [Test]
        public void ThePanelsStandOut()
        {
            Build("vi", RunPhase.Paused);
            _bench.AssertTextsStandOut("Popups/Pause", "pause");
            foreach (bool banked in new[] { true, false })
            {
                Clean();
                Build("vi", RunPhase.Result);
                _bench.Ui.ShowResult(new ResultModel
                {
                    Banked = banked, Cause = banked ? HitCause.None : HitCause.Boot, Prize = banked ? 3 : 0, NextPairMissing = 1, First = 2,
                    RanWith = new[] { 0, 2, 5 }
                });
                _bench.Frames(20);
                _bench.AssertTextsStandOut("Popups/Result", banked ? "banked" : "knocked out");
            }
        }

        private void Compare(string where, int step, string path, bool grows = true)
        {
            var normal = new Dictionary<Text, int>();
            foreach (Text text in Texts(path))
            {
                normal[text] = text.fontSize;
            }

            Assert.That(normal, Is.Not.Empty, where);
            Transform body = _bench.Ui.transform.Find(path + "/Body");
            Vector2 size = body != null ? ((RectTransform)body).sizeDelta : Vector2.zero;
            _bench.Save.ApplySettings(data => data.textSize = step);
            _bench.Frames(1);
            int larger = 0;
            foreach (Text text in Texts(path))
            {
                AssertFits(where + " at size " + step, text);
                if (normal.TryGetValue(text, out int before))
                {
                    Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(before), where + ": \"" + text.text + "\" got smaller");
                    larger += text.fontSize > before ? 1 : 0;
                }
            }

            // In a zone nearly every place is as low as its letters.
            Assert.That(larger, Is.GreaterThan(grows ? 1 : 0), where + ": the setting does something");
            if (body != null)
            {
                Assert.That(((RectTransform)body).sizeDelta, Is.EqualTo(size), where + ": the panel keeps its size");
            }

            _bench.Save.ApplySettings(data => data.textSize = 0);
            _bench.Frames(1);
            foreach (Text text in Texts(path))
            {
                AssertFits(where, text);
                if (normal.TryGetValue(text, out int before))
                {
                    Assert.That(text.fontSize, Is.EqualTo(before), where + ": \"" + text.text + "\" goes back");
                }
            }
        }

        private IEnumerable<Text> Texts(string path)
        {
            Canvas.ForceUpdateCanvases();
            foreach (Text text in _bench.Find(path).GetComponentsInChildren<Text>(false))
            {
                if (!string.IsNullOrEmpty(text.text) && text.canvasRenderer.GetInheritedAlpha() > 0f)
                {
                    yield return text;
                }
            }
        }

        private static void AssertFits(string where, Text text)
        {
            Rect place = text.rectTransform.rect;
            bool wraps = text.horizontalOverflow == HorizontalWrapMode.Wrap;
            string name = where + ": " + text.transform.parent.name + "/" + text.name + " \"" + text.text + "\"";
            Assert.That(wraps ? text.preferredHeight : text.preferredWidth, Is.LessThanOrEqualTo((wraps ? place.height : place.width) + 1f), name);

            // A layer over the whole screen is no plate.
            var parent = (RectTransform)text.transform.parent;
            if (parent.anchorMin == parent.anchorMax)
            {
                float left = parent.InverseTransformPoint(text.transform.TransformPoint(place.min)).x;
                float right = parent.InverseTransformPoint(text.transform.TransformPoint(place.max)).x;
                Assert.That(left, Is.GreaterThanOrEqualTo(parent.rect.xMin - 4f), name + " begins on its plate");
                Assert.That(right, Is.LessThanOrEqualTo(parent.rect.xMax + 4f), name + " ends on its plate");
            }
        }

        private void Build(string language, RunPhase phase)
        {
            _bench = new UiBench(language, UiBench.Rich());
            var zones = new ZoneCard[MenuLayout.Zones];
            for (int i = 0; i < zones.Length; i++)
            {
                zones[i] = new ZoneCard { Prize = 1 + i * i, Fee = i, NeedKmH = 23 + 12 * i, Hint = i % 3, Built = i < 3, Open = i < 3, Cleared = i < 2 };
            }

            _bench.Model.Zones = zones;
            _bench.Model.Phase = phase;
            _bench.Frames(8);
        }
    }
}
