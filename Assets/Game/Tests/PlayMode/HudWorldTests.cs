using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V14: the interface over the running game: every part in its place at both sizes and in both languages, the road free, every
    /// co-player without a label, and the two parts that answer a tap.
    /// </summary>
    public sealed class HudWorldTests : WorldFixture
    {
        private const float Height = 1080f, Off = 4f;
        private const float RoadHalf = 420f, RoadTop = 132f, HalfMarker = 17f;
        private const int SampleEvery = 12;
        private const float Big = 80f, Edge = 12f;

        // Heights of the co-players in metres, in the order of the roster (AI_CO_PLAYERS.md section 3).
        private static readonly float[] Heights = { 1.60f, 1.47f, 1.60f, 1.80f, 1.47f, 1.68f, 1.68f, 1.38f };

        /// <summary>The rectangles of UI_DESIGN.md section 4, within 4 px.</summary>
        /// <param name="width">Width of the screen.</param>
        /// <param name="language">0 English, 1 Vietnamese.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EveryPartStandsInItsPlace([Values(2400, 1920)] int width, [Values(0, 1)] int language)
        {
            IEnumerator wait = Resize(width, (int)Height);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            Assert.That(Screen.safeArea, Is.EqualTo(new Rect(0f, 0f, Screen.width, Screen.height)), "a screen without a cut-out");
            Session.Command(UiCommand.SetLanguage, language);
            Stage.Step();
            wait = Settle(0.6f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            float middle = 0.5f * width;
            AssertPlace("Speedo", 36f, 24f, 504f, 336f);
            AssertPlace("GoalPlate", middle - 390f, 24f, 780f, 108f);
            AssertPlace("Medals", width - 492f, 48f, 288f, 96f);
            AssertPlace("Controls/Pause/Face", width - 160f, 24f, 124f, 124f);
            AssertPlace("Controls/Stick", 112f, 680f, 304f, 304f);
            AssertPlace("Controls/Jump", width - 348f, 734f, 236f, 236f);
            AssertPlace("Controls/SpinRing", width - 540f, 876f, 168f, 168f);

            Stage.Enter(AreaId.Plaza1, 3f);
            wait = Settle(0.4f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            AssertPlace("SplitPlate/Bank", middle - 390f, 24f, 378f, 108f);
            AssertPlace("SplitPlate/Go", middle + 12f, 24f, 378f, 108f);
            Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/GoalPlate")), Is.False, "one plate at a time");
        }

        /// <summary>
        /// Nothing of the HUD enters the middle 840 px below y 132, at a sneaker stand, with the note of the Spin Ring open, and on
        /// the whole way to the Bank key of plaza 2. Labels, the arrow and "+n" have layers of their own and may.
        /// </summary>
        /// <param name="width">Width of the screen.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheRoadStaysFree([Values(2400, 1920)] int width)
        {
            IEnumerator wait = Resize(width, (int)Height);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            Stage.HeldLevel = 1;
            var found = new List<string>();
            SpotData stand = Session.Course.Data(AreaId.Hall).stands[1];
            Stage.Put(AreaId.Hall, stand.at[1], -stand.at[0] + 1.6f, 90f);
            Stage.Step();
            wait = Settle(0.4f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/GearPanel")), Is.True, "the panel of the stand is open");
            LookAtRoad("at a stand", found);

            Session.OpenHall("S1");
            bool asked = false;
            int steps = 0;
            var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass };
            pilot.Begin();
            float took = Stage.Drive(pilot, () =>
            {
                if (!asked && Session.Tavi.Area == AreaId.Zone1 && Session.Tavi.M > 5f)
                {
                    asked = true;
                    UiProbe.Click(UiProbe.Hud + "/Controls/SpinRing");
                    Stage.Draw();
                    Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/RingNote")), Is.True, "the note is open");
                    LookAtRoad("with the note", found);
                }

                if (++steps % SampleEvery == 0)
                {
                    LookAtRoad(Session.Tavi.Area + " m " + Mathf.RoundToInt(Session.Tavi.M), found);
                }

                return Session.Phase == RunPhase.Result;
            }, 90f);
            Assert.That(took, Is.GreaterThan(0f), "he banks on plaza 2");
            Assert.That(asked, Is.True);
            Assert.That(found, Is.Empty);
        }

        /// <summary>
        /// The owner took the labels over the co-players away (2026-12-24): neither a name plate nor an AI chip shows in the hall, in
        /// zone 1 or in zone 2, although co-players are large in the picture there.
        /// </summary>
        /// <param name="width">Width of the screen; the wide one is checked in English, the other in Vietnamese.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator NoLabelHangsOverACoPlayer([Values(2400, 1920)] int width)
        {
            IEnumerator wait = Resize(width, (int)Height);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            Session.Command(UiCommand.SetLanguage, width == 2400 ? 0 : 1);
            SpotData bay = Session.Course.Data(AreaId.Hall).bays[1];
            Stage.Put(AreaId.Hall, bay.at[1] - 4f, -bay.at[0] - 2.4f, 0f);
            Stage.Run(0.5f);
            wait = Settle(0.4f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            var faults = new List<string>();
            Assert.That(LookForLabels(width, faults), Is.True, "a co-player of 80 px or more beside the Spin Rings");

            foreach ((int level, AreaId zone) in new[] { (1, AreaId.Zone1), (4, AreaId.Zone2) })
            {
                Stage.HeldLevel = level;
                Session.OpenHall("S1");
                int frames = 0;
                int steps = 0;
                var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass };
                pilot.Begin();
                Stage.Drive(pilot, () =>
                {
                    if (++steps % SampleEvery == 0)
                    {
                        bool big = LookForLabels(width, faults);
                        frames += Session.Phase == RunPhase.Zone && Session.Tavi.Area == zone && big ? 1 : 0;
                    }

                    return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut || Session.Tavi.Area > zone;
                }, 90f);
                Assert.That(frames, Is.GreaterThanOrEqualTo(8), zone + ": pictures with a co-player of 80 px or more");
            }

            Assert.That(faults, Is.Empty);
        }

        /// <summary>
        /// From the first place of the hall the gate is free of labels, so that zone 1 and the co-players in it are seen through it; the plate
        /// at the top names the speed. Near the gate the labels hang there.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheGateIsLabelledOnlyNearby()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Session.OpenHall("S0");
                Stage.Step();
                yield return Settle(0.6f);
                Transform go = UiProbe.Find(UiProbe.World + "/Go");
                Assert.That(UiProbe.IsShown(go), Is.False, "31 m before the gate");
                string plate = string.Empty;
                foreach (Text text in UiProbe.Find(UiProbe.Hud + "/GoalPlate").GetComponentsInChildren<Text>())
                {
                    plate += text.text + " ";
                }

                Assert.That(plate, Does.Contain(Session.Hud.NeedKmH + " km/h"), "the speed that zone 1 needs");
                Stage.Put(AreaId.Hall, Session.Course.Data(AreaId.Hall).gate.at[1] - 11f, 0f, 0f);
                Stage.Step();
                Stage.Run(1.5f);
                yield return Settle(0.6f);
                Assert.That(UiProbe.IsShown(go), Is.True, "11 m before the gate");
            }
        }

        /// <summary>
        /// A prize has its moment before its panel: the Medal over the key is gone after 0.2 s, one flies through the picture to where the
        /// panel will show it, and the panel opens 0.7 s after the prize.
        /// </summary>
        /// <param name="width">Width of the screen.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheMedalFliesToItsPanel([Values(2400, 1920)] int width)
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Resize(width, (int)Height);
                Bank();
                Assert.That(Stage.Tavi.HasPrize, Is.False, "the Medal still hangs there");
                RectTransform flying = UiProbe.Find("Screen/Feedback/FlyingMedal");
                Transform panel = UiProbe.Find(UiProbe.Result);
                float taken = -1f;
                float left = -1f;
                float opened = -1f;
                Vector2 last = default;
                for (int i = 1; i <= 60 && opened < 0f; i++)
                {
                    Stage.Step();
                    float time = i * Dt;
                    taken = taken < 0f && Stage.Tavi.HasPrize ? time : taken;
                    opened = panel.gameObject.activeInHierarchy ? time : opened;
                    if (UiProbe.IsShown(flying))
                    {
                        left = left < 0f ? time : left;
                        last = UiProbe.PlaceOf(flying).center;
                        Assert.That(last.x > 0f && last.x < Height * Screen.width / Screen.height && last.y > 0f && last.y < Height, Is.True, "in the picture at " + time);
                    }
                }

                Assert.That(taken, Is.EqualTo(0.2f).Within(0.04f), "he takes the Medal over the key");
                Assert.That(left, Is.EqualTo(0.2f).Within(0.04f), "it flies");
                Assert.That(opened, Is.EqualTo(0.7f).Within(0.04f), "the panel opens");
                yield return Settle(1.2f);
                Vector2 shown = UiProbe.PlaceOf(UiProbe.Find(UiProbe.Result + "/Body/Banked/Gain/Medal")).center;
                Assert.That((shown - last).magnitude, Is.LessThan(30f), "it arrives at " + last + " where the panel shows it, at " + shown);
                Session.OpenHall("S1");
                Stage.Step(2);
                Assert.That(Stage.Tavi.HasPrize, Is.False, "the next run finds a Medal over the key");
            }
        }

        /// <summary>
        /// Before the shut gate of plaza 2 the interface offers only what there is: the prize of zone 2. No GO FOR in the plate and over
        /// the gate, no hint for a zone 3, and the board says in the player's language that the way goes on in the next version.
        /// </summary>
        /// <param name="language">0 English, 1 Vietnamese.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheShutGateOffersNothing([Values(0, 1)] int language)
        {
            return Through(Script());

            IEnumerator Script()
            {
                Session.Command(UiCommand.SetLanguage, language);
                Stage.Enter(AreaId.Plaza1, 3f);
                Stage.Run(0.6f);
                yield return Settle(0.4f);
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/SplitPlate/Go")), Is.True, "plaza 1 has a way on");
                Stage.Enter(AreaId.Plaza2, 3f);
                Stage.Run(0.6f);
                yield return Settle(0.6f);
                Assert.That(Session.Hud.Prize, Is.EqualTo(GearTable.Prize(2)), "the prize of zone 2");
                Assert.That(Session.Hud.NextPrize, Is.EqualTo(0), "no prize behind the gate");
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/SplitPlate/Bank")), Is.True, "BANK in the plate");
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/SplitPlate/Go")), Is.False, "GO FOR in the plate");
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.World + "/Bank")), Is.True, "BANK over the key");
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.World + "/Go")), Is.False, "GO FOR over the gate");
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.World + "/GateSign")), Is.False, "the hint for a zone 3");
                string board = GameObject.Find("Text of the closed way").GetComponentInChildren<Text>().text.Replace('\n', ' ');
                Assert.That(board, Is.EqualTo(language == 0 ? "Opens in the next version" : "Sẽ mở ở phiên bản sau"));
            }
        }

        /// <summary>Check 29: a tap on the Speedo shows the count of sparks for 3 s.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ATapOnTheSpeedoCountsTheSparks()
        {
            Stage.Enter(AreaId.Zone1, 5f);
            IEnumerator wait = Settle(0.3f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            RectTransform count = UiProbe.Find(UiProbe.Hud + "/SparkCount");
            Assert.That(UiProbe.IsShown(count), Is.False, "nothing before the tap");
            UiProbe.Tap(UiProbe.Hud + "/Speedo");
            float from = Stage.InterfaceSeconds;
            Stage.Draw();
            Assert.That(UiProbe.IsShown(count), Is.True, "the count after the tap");
            Assert.That(count.GetComponentInChildren<Text>().text, Does.Match("[0-9]"), "it is a number");
            while (UiProbe.IsShown(count) && Stage.InterfaceSeconds - from < 5f)
            {
                yield return null;
                Stage.Draw();
            }

            Assert.That(Stage.InterfaceSeconds - from, Is.EqualTo(3f).Within(0.15f), "seconds");
        }

        /// <summary>Check 31: a tap on the locked Spin Ring tells why for 2.4 s, at most every 10 s, and does not start it.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheLockedSpinRingSaysWhy()
        {
            Stage.Enter(AreaId.Zone1, 5f);
            IEnumerator wait = Settle(0.3f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            const string ring = UiProbe.Hud + "/Controls/SpinRing";
            RectTransform note = UiProbe.Find(UiProbe.Hud + "/RingNote");
            Assert.That(UiProbe.IsShown(note), Is.False);
            UiProbe.Click(ring);
            float from = Stage.InterfaceSeconds;
            Stage.Draw();
            Assert.That(UiProbe.IsShown(note), Is.True, "the reason");
            while (UiProbe.IsShown(note) && Stage.InterfaceSeconds - from < 5f)
            {
                yield return null;
                Stage.Draw();
            }

            Assert.That(Stage.InterfaceSeconds - from, Is.EqualTo(2.4f).Within(0.15f), "seconds");
            while (Stage.InterfaceSeconds - from < 9.6f)
            {
                UiProbe.Click(ring);
                yield return null;
                Stage.Draw();
                Assert.That(UiProbe.IsShown(note), Is.False, "not again " + (Stage.InterfaceSeconds - from) + " s after the first tap");
            }

            wait = Settle(0.6f);
            while (wait.MoveNext())
            {
                yield return wait.Current;
            }

            UiProbe.Click(ring);
            Stage.Draw();
            Assert.That(UiProbe.IsShown(note), Is.True, "again after 10 s");
            Stage.Step();
            Assert.That(Session.Hud.RingOn, Is.False, "the ring stays off");
        }

        private static void AssertPlace(string part, float x, float y, float w, float h)
        {
            RectTransform found = UiProbe.Find(UiProbe.Hud + "/" + part);
            Assert.That(UiProbe.IsShown(found), Is.True, part + " is shown");
            Rect place = UiProbe.PlaceOf(found);
            string all = part + " is at " + place + " and not at " + new Rect(x, y, w, h);
            Assert.That(place.x, Is.EqualTo(x).Within(Off), all);
            Assert.That(place.y, Is.EqualTo(y).Within(Off), all);
            Assert.That(place.width, Is.EqualTo(w).Within(Off), all);
            Assert.That(place.height, Is.EqualTo(h).Within(Off), all);
        }

        private static void LookAtRoad(string where, List<string> found)
        {
            float middle = 0.5f * Height * Screen.width / Screen.height;
            foreach (Graphic part in UiProbe.Find(UiProbe.Hud).GetComponentsInChildren<Graphic>())
            {
                // The distance line lies on the lower edge of the plate (UI_DESIGN.md section 6.3), so half of its two markers is below it.
                float from = RoadTop + (part.transform.parent.name == "Way" ? HalfMarker : 0f);
                var road = Rect.MinMaxRect(middle - RoadHalf + 1f, from + 1f, middle + RoadHalf - 1f, Height);

                // The fields for a finger are not drawn.
                bool drawn = part.color.a > 0f && part.GetType().Name != "KitHitArea" && UiProbe.IsShown(part.transform);
                Rect place = UiProbe.PlaceOf(part.rectTransform);
                if (!drawn || place.width <= 0f || place.height <= 0f || !place.Overlaps(road))
                {
                    continue;
                }

                // A turned part has a box far larger than what is drawn in it: the pointer of the Speedo is a small wedge in a square.
                place = UiProbe.DrawnPlaceOf(part);
                if (place.Overlaps(road))
                {
                    found.Add(where + ": " + part.transform.parent.name + "/" + part.name + " at " + place);
                }
            }
        }

        // Notes every plate and chip that shows, and tells whether a co-player is large enough to carry one.
        private bool LookForLabels(float width, List<string> faults)
        {
            int labels = UiProbe.Labels("Plate") + UiProbe.Labels("Chip") + UiProbe.Places().Count;
            if (labels > 0)
            {
                faults.Add(Session.Tavi.Area + " m " + Session.Tavi.M.ToString("0.0") + ": " + labels + " labels");
            }

            bool big = false;
            foreach (CrewView mate in Stage.Crew.Shown)
            {
                big |= mate.Drawn && Stage.View.TryProject(mate.State.Feet, out float x, out _, out float metre) &&
                       Heights[mate.Id] * metre >= Big && x >= Edge && x <= width - Edge && mate.State.Area == Session.Tavi.Area;
            }

            return big;
        }
    }
}
