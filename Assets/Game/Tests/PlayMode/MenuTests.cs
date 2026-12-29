using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using SpeedRunner.UI;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// T9: the title screen, the map, the shops and the buttons of the hall, pressed as a finger presses them, in the game that is shipped;
    /// and what a player sees of a pair and of a trail in the world.
    /// </summary>
    public sealed class MenuTests : WorldFixture
    {
        // A button is live 0.3 s after its screen came; a fade is shorter.
        private const float Live = 0.6f;
        private const int Rich = 100;

        /// <summary>RUN on the title screen leads into the hall; before it nothing of the world is drawn, and the pause menu leads back.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator RunLeadsIntoTheHallAndHomeLeadsBack()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Open(true);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Home), "the game begins with the title screen");
                Assert.That(UiProbe.IsShown(UiProbe.Find("Screen/Home")), Is.True);
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud)), Is.False, "no HUD behind it");
                Assert.That(Stage.View.View.cullingMask, Is.EqualTo(0), "nothing of the world is drawn behind the picture");
                int step = Session.Step;
                Press(ScreenFinger.Run);
                Stage.Step();
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
                Assert.That(Session.Step, Is.GreaterThan(step), "the hall is played");
                AssertAt("S0");
                Assert.That(UiProbe.IsShown(UiProbe.Find("Screen/Home")), Is.False);
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud)), Is.True);
                Assert.That(Stage.View.View.cullingMask, Is.Not.EqualTo(0), "the hall is drawn");

                Press(ScreenFinger.Pause);
                yield return Settle(Live);
                Press(ScreenFinger.Home);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Home), "HOME in the pause menu");
                Assert.That(UiProbe.IsShown(UiProbe.Find("Popups/Pause")), Is.False);
                Press(ScreenFinger.Run);
                Stage.Step();
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "and into the hall again");
            }
        }

        /// <summary>The map starts a run at each open zone, from the title screen and from the hall, takes the fee once and leaves a closed zone shut.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheMapStartsARunAtAnOpenZone()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Open(true);
                Stage.Reward(Rich, 1);
                yield return Settle(Live);
                Press(ScreenFinger.HomeMap);
                yield return Settle(Live);
                Press(ScreenFinger.Map + ScreenFinger.Pin + 3);
                Press(ScreenFinger.Map + ScreenFinger.Start);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Home), "zone 3 is shut until zone 2 was cleared");
                Assert.That(Saved.medals, Is.EqualTo(Rich));
                Press(ScreenFinger.Map + ScreenFinger.Pin + 2);
                Press(ScreenFinger.Map + ScreenFinger.Start);
                Stage.Step();
                AssertInZone(AreaId.Zone2);
                int fee = GearTable.HeadStartFee(2);
                Assert.That(fee, Is.GreaterThan(0));
                Assert.That(Saved.medals, Is.EqualTo(Rich - fee), "the fee");
                yield return Settle(Live);
                Assert.That(UiProbe.IsShown(UiProbe.Find("Screen/Map")), Is.False, "the map has gone");
                Assert.That(UiProbe.IsShown(UiProbe.Find("Screen/Home")), Is.False);
                Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud)), Is.True);

                yield return OpenNew();
                Stage.Reward(Rich, 2);
                yield return Settle(Live);
                Press(ScreenFinger.HallMap);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), "the hall rests behind the map");
                Assert.That(Stage.View.View.cullingMask, Is.EqualTo(0), "nothing of it is drawn");
                for (int zone = 1; zone <= 3; zone++)
                {
                    Press(ScreenFinger.Map + ScreenFinger.Pin + zone);
                    RawImage view = UiProbe.Find("Screen/Map/Front/Zone/View").GetComponent<RawImage>();
                    Assert.That(view.gameObject.activeInHierarchy && view.texture != null, Is.True, "the view of zone " + zone);
                    Assert.That(view.color, Is.EqualTo(Color.white), "the view of zone " + zone + " has its own colours");
                }

                Press(ScreenFinger.Map + ScreenFinger.Start);
                Stage.Step();
                AssertInZone(AreaId.Zone3);
                Assert.That(Saved.medals, Is.EqualTo(Rich - GearTable.HeadStartFee(3)), "the fee of zone 3");
                Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut || Session.Tavi.M > 2f, 3f), Is.LessThan(0f), "he waits there until he is told to run");
                Stage.Head(0f);
                Assert.That(Stage.RunUntil(() => Session.Tavi.M > 2f || Session.Phase == RunPhase.KnockOut, 5f), Is.GreaterThan(0f), "and he can run");

                yield return OpenNew();
                Stage.Reward(Rich, 0);
                yield return Settle(Live);
                Press(ScreenFinger.HallMap);
                yield return Settle(Live);
                Press(ScreenFinger.Map + ScreenFinger.Pin + 1);
                Press(ScreenFinger.Map + ScreenFinger.Start);
                Stage.Step();
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "zone 1 begins in front of its gate");
                AssertAt("S1");
                Assert.That(Saved.medals, Is.EqualTo(Rich), "zone 1 is free");
            }
        }

        /// <summary>The shops sell the next pair and the next trail, put on a trail that is owned, and all of it is there after the app was closed.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheShopsSellAndItIsThereAgain()
        {
            return Through(Script());

            IEnumerator Script()
            {
                int left = GearTable.SneakerPrice(2) + GearTable.SneakerPrice(3) + GearTable.TrailPrice(1) + GearTable.TrailPrice(2) + 5;
                Stage.Reward(left, 1);
                yield return Settle(Live);
                Assert.That(Stage.Tavi.Shoes.Worn, Is.EqualTo(1));
                Press(ScreenFinger.HallSneakers);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), "the hall rests behind the shop");
                for (int pair = 2; pair <= 3; pair++)
                {
                    Press(ScreenFinger.Sneakers + ScreenFinger.Card + (pair - 1));
                    Press(ScreenFinger.Sneakers + ScreenFinger.Act);
                    left -= GearTable.SneakerPrice(pair);
                    Assert.That(Saved.sneakers, Is.EqualTo(pair));
                    Assert.That(Saved.medals, Is.EqualTo(left));
                    yield return Settle(Live);
                }

                Press(ScreenFinger.Sneakers + ScreenFinger.Card + 4);
                Press(ScreenFinger.Sneakers + ScreenFinger.Act);
                Assert.That(Saved.sneakers, Is.EqualTo(3), "pair 5 is not for sale before pair 4");
                Press(ScreenFinger.Sneakers + ScreenFinger.Back);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "Back leads into the hall again");
                AssertShoes(3);

                Press(ScreenFinger.HallTrails);
                yield return Settle(Live);
                for (int trail = 1; trail <= 2; trail++)
                {
                    Press(ScreenFinger.Trails + ScreenFinger.Card + trail);
                    Press(ScreenFinger.Trails + ScreenFinger.Act);
                    left -= GearTable.TrailPrice(trail);
                    Assert.That(Saved.trails, Is.EqualTo(trail));
                    Assert.That(Saved.trailWorn, Is.EqualTo(trail), "a new trail is put on");
                    Assert.That(Saved.medals, Is.EqualTo(left));
                    yield return Settle(Live);
                }

                Press(ScreenFinger.Trails + ScreenFinger.Card + 1);
                Press(ScreenFinger.Trails + ScreenFinger.Act);
                Assert.That(Saved.trailWorn, Is.EqualTo(1), "the first trail again");
                Assert.That(Saved.medals, Is.EqualTo(left), "that costs nothing");
                Press(ScreenFinger.Trails + ScreenFinger.Back);
                yield return Settle(Live);

                System.Threading.Tasks.Task write = Session.Progress.FlushAsync();
                float limit = Time.realtimeSinceStartup + 10f;
                while (!write.IsCompleted && Time.realtimeSinceStartup < limit)
                {
                    yield return null;
                }

                Assert.That(write.IsCompleted, Is.True, "the game is on disk");
                yield return OpenFromDisk();
                yield return Settle(Live);
                Assert.That(Saved.sneakers, Is.EqualTo(3));
                Assert.That(Saved.trails, Is.EqualTo(2));
                Assert.That(Saved.trailWorn, Is.EqualTo(1));
                Assert.That(Saved.medals, Is.EqualTo(left));
                AssertShoes(3);
            }
        }

        /// <summary>
        /// The buttons of the hall come with the first bank. At the zone board, the head-start gate, the kiosk and the dynamo one large button
        /// stands in their place and opens what belongs there.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EachPlaceOfTheHallHasItsButton()
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Settle(Live);
                Assert.That(UiProbe.IsShown(UiProbe.Find("Screen/Hud/HallMenu")), Is.False, "not before the first bank");
                Stage.Reward(1, 1);
                yield return Settle(Live);
                Assert.That(UiProbe.IsShown(UiProbe.Find(ScreenFinger.HallMap)), Is.True);
                Assert.That(UiProbe.IsShown(UiProbe.Find(ScreenFinger.HallPlace)), Is.False);
                Press(ScreenFinger.HallOverdrive);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), "the panel tells how far Overdrive is");
                Press(ScreenFinger.OverdriveGo);
                Press(ScreenFinger.OverdriveLater);
                yield return Settle(Live);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));
                Assert.That(Saved.overdrive, Is.EqualTo(0), "it cannot be taken yet");

                foreach ((string prop, string screen, string leave) in new[]
                {
                    ("zone-board", "Screen/Map", ScreenFinger.Map + ScreenFinger.Back), ("head-start-gate", "Screen/Map", ScreenFinger.Map + ScreenFinger.Back),
                    ("trail-kiosk", "Screen/Trails", ScreenFinger.Trails + ScreenFinger.Back), ("dynamo", "Popups/Overdrive", ScreenFinger.OverdriveLater)
                })
                {
                    SpotData place = Session.Course.Data(AreaId.Hall).props.First(spot => spot.id == prop);

                    // He stands on the side of the hall's middle, where his body has room.
                    var to = new Vector2(-place.at[0], 10f - place.at[1]);
                    Vector2 stand = new Vector2(place.at[0], place.at[1]) + 2.2f * to.normalized;
                    Stage.Put(AreaId.Hall, stand.y, -stand.x, 0f);
                    Stage.Step();
                    yield return Settle(Live);
                    Assert.That(UiProbe.IsShown(UiProbe.Find(ScreenFinger.HallPlace)), Is.True, "the button of " + prop);
                    Assert.That(UiProbe.IsShown(UiProbe.Find(ScreenFinger.HallMap)), Is.False, "instead of the four small ones");
                    Press(ScreenFinger.HallPlace);
                    yield return Settle(Live);
                    Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused), prop);
                    Assert.That(UiProbe.IsShown(UiProbe.Find(screen)), Is.True, prop + " opens " + screen);
                    Press(leave);
                    yield return Settle(Live);
                    Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "out of " + screen);
                }
            }
        }

        /// <summary>
        /// Checks 27 and 28 of UI_DESIGN.md with fingers in the hall: at level 21 the button opens the panel, NOT YET changes nothing, two
        /// answers make the trade in one write, and afterwards Tavi runs on at level 0 with 1.3 times the sparks.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator AnOverdriveTakesTwoAnswers()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Stage.Reward(Rich, 1);
                Stage.SetLevel(GearTable.OverdriveLevel(1));
                Session.OpenHall("S1");
                yield return Settle(Live);
                Assert.That(Saved.overdriveNotice, Is.EqualTo(1), "a toast has said that it is ready");
                int medals = Saved.medals;
                double sparks = ProgressRules.SparksPerStep(Saved, 0);
                Press(ScreenFinger.HallOverdrive);
                yield return Settle(Live);
                Press(ScreenFinger.OverdriveLater);
                yield return Settle(Live);
                Assert.That(Saved.level, Is.EqualTo(GearTable.OverdriveLevel(1)), "NOT YET");
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall));

                Press(ScreenFinger.HallOverdrive);
                yield return Settle(Live);
                Press(ScreenFinger.OverdriveGo);
                Press(ScreenFinger.OverdriveGo);
                yield return Settle(Live);
                Assert.That(Saved.overdrive, Is.EqualTo(0), "a double tap is one answer");
                Press(ScreenFinger.OverdriveGo);
                yield return Settle(Live);
                Assert.That(new[] { Saved.level, Saved.overdrive, Saved.medals }, Is.EqualTo(new[] { 0, 1, medals }));
                yield return Settle(4f);
                Assert.That(Session.Phase, Is.EqualTo(RunPhase.Hall), "the hall goes on after the change");
                Assert.That(ProgressRules.SparksPerStep(Saved, 0), Is.EqualTo(1.3 * sparks).Within(1e-9));
                Assert.That(Session.Hud.Level, Is.EqualTo(0));
            }
        }

        /// <summary>The panels write the prices, the factors and the places by which the game goes.</summary>
        [Test]
        public void ThePanelsWriteTheNumbersOfTheGame()
        {
            FieldInfo field = typeof(UiModule).GetField("_offer", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "UiModule._offer has another name now");
            var offer = (GearOffer)field.GetValue(Object.FindFirstObjectByType<UiModule>());
            Assert.That(offer.lastPair, Is.EqualTo(ShoePair.Count));
            for (int pair = 1; pair <= offer.lastPair; pair++)
            {
                Assert.That(offer.Price(pair), Is.EqualTo(GearTable.SneakerPrice(pair)), "price of pair " + pair);
                Assert.That(offer.Sparks(pair), Is.EqualTo(GearTable.SneakerSparks(pair)), "sparks of pair " + pair);
            }

            for (int trail = 0; trail <= offer.TrailCount; trail++)
            {
                Assert.That(offer.TrailPrice(trail), Is.EqualTo(GearTable.TrailPrice(trail)), "price of trail " + trail);
                Assert.That(offer.TrailFactor(trail), Is.EqualTo((float)GearTable.TrailFactor(trail)).Within(1e-5f), "factor of trail " + trail);
            }

            AreaData hall = Session.Course.Data(AreaId.Hall);
            string[] props = { "zone-board", "head-start-gate", "trail-kiosk", "dynamo" };
            for (int i = 0; i < props.Length; i++)
            {
                SpotData spot = hall.props.First(prop => prop.id == props[i]);
                Assert.That(offer.places[2 * i], Is.EqualTo(spot.at[0]).Within(0.01f), props[i]);
                Assert.That(offer.places[2 * i + 1], Is.EqualTo(spot.at[1]).Within(0.01f), props[i]);
            }

            for (int i = 0; 2 * i < offer.stands.Length; i++)
            {
                Assert.That(offer.stands[2 * i], Is.EqualTo(hall.stands[i].at[0]).Within(0.01f), "stand " + (i + 1));
                Assert.That(offer.stands[2 * i + 1], Is.EqualTo(hall.stands[i].at[1]).Within(0.01f), "stand " + (i + 1));
            }
        }

        /// <summary>
        /// Each trail flies behind Tavi, between him and the camera and not before him, also behind the others; it changes with the choice and
        /// ends with it.
        /// </summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EachTrailFliesBehindTheRunners()
        {
            return Through(Script());

            IEnumerator Script()
            {
                Stage.HeldLevel = 6;
                int all = Enumerable.Range(1, 6).Sum(trail => GearTable.TrailPrice(trail));
                Stage.Reward(all, 1);
                RunnerTrails trails = Object.FindFirstObjectByType<RunnerTrails>();
                var others = new HashSet<int>();
                for (int trail = 0; trail <= 6; trail++)
                {
                    if (trail > 0)
                    {
                        Session.Command(UiCommand.BuyTrail, trail);
                        Assert.That(Saved.trailWorn, Is.EqualTo(trail));
                    }

                    Session.OpenHall("S1");
                    Stage.Head(0f);
                    Assert.That(Stage.RunUntil(() => Session.Tavi.Area == AreaId.Zone1 && Session.Tavi.M > 8f, 10f), Is.GreaterThan(0f), "he runs into zone 1");
                    int his = 0;
                    for (int i = 0; i < trails.Pieces.Count; i++)
                    {
                        TrailPiece piece = trails.Pieces.At(i);
                        Assert.That((int)piece.Kind, Is.EqualTo(trail), "the trail that is worn");
                        if (piece.Runner != 0)
                        {
                            others.Add(piece.Runner);
                            continue;
                        }

                        his++;
                        Assert.That(piece.Place.z, Is.LessThan(Session.Tavi.Feet.Z + 0.35f), "behind his heels");
                        Assert.That(piece.Place.z, Is.GreaterThan(Stage.View.Eye.Z), "in front of the camera");
                        Assert.That(piece.Place.y, Is.GreaterThan(Session.Tavi.Feet.Y - 0.3f), "above the snow");
                    }

                    Assert.That(his, trail == 0 ? Is.EqualTo(0) : Is.GreaterThan(3), "pieces of trail " + trail);
                    Assert.That(trails.Triangles, trail == 0 ? Is.EqualTo(0) : Is.GreaterThan(20), "triangles of trail " + trail);
                    yield return null;
                }

                Assert.That(others, Is.Not.Empty, "the others wear trails too");
                Session.Command(UiCommand.WearTrail, 0);
                Session.OpenHall("S1");
                Stage.Run(1f);
                Assert.That(trails.Pieces.Count, Is.EqualTo(0), "without one nothing flies");
            }
        }

        /// <summary>His shoes and the five stands show each of the eight pairs in turn.</summary>
        [Test]
        public void EachPairIsOnHisFeetAndOnTheStands()
        {
            int price = Enumerable.Range(2, ShoePair.Count - 1).Sum(pair => GearTable.SneakerPrice(pair));
            Stage.Reward(price, 1);
            for (int pair = 1; pair <= ShoePair.Count; pair++)
            {
                if (pair > 1)
                {
                    Session.Command(UiCommand.BuySneakers, pair);
                }

                Stage.Step();
                AssertShoes(pair);
            }

            AssertSlots(Stage.Tavi.Shoes.Feet);
            Mesh[] rows = Stage.Tavi.Shoes.Rows.Select(row => row.GetComponent<MeshFilter>().sharedMesh).ToArray();
            Assert.That(rows.Distinct().Count(), Is.EqualTo(ShoePair.Count), "each case has its own mesh");
            for (int pair = 2; pair <= ShoePair.Count; pair++)
            {
                Assert.That(rows[pair - 1].colors32, Is.Not.EqualTo(rows[pair - 2].colors32), "the shoes on the stands change with pair " + pair);
            }
        }

        /// <summary>All seven pictures of the menus are in the game; without one a plain field would stand in its place.</summary>
        [Test]
        public void EveryMenuHasItsPicture()
        {
            FieldInfo field = typeof(UiModule).GetField("_pictures", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "UiModule._pictures has another name now");
            var pictures = (UiPictures)field.GetValue(Object.FindFirstObjectByType<UiModule>());
            Assert.That(pictures.home, Is.Not.Null, "title screen");
            Assert.That(pictures.map, Is.Not.Null, "map");
            Assert.That(pictures.sneakers, Is.Not.Null, "sneakers");
            Assert.That(pictures.runner, Is.Not.Null, "runner of the trails");
            for (int zone = 1; zone <= Session.Course.LastZone; zone++)
            {
                Assert.That(pictures.Zone(zone), Is.Not.Null, "view of zone " + zone);
            }
        }

        private void AssertShoes(int pair)
        {
            ShoeRack shoes = Stage.Tavi.Shoes;
            Assert.That(Saved.sneakers, Is.EqualTo(pair));
            Assert.That(shoes.Worn, Is.EqualTo(pair), "on his feet");
            for (int i = 0; i < shoes.Rows.Length; i++)
            {
                Assert.That(shoes.Rows[i].activeSelf, Is.EqualTo(i == pair - 1), "stands of pair " + (i + 1));
            }

            // The signs name the pairs from the worn one on; a stand behind the last pair has none.
            string[] signs = shoes.Rows[pair - 1].GetComponentsInChildren<MeshRenderer>().Where(part => part.gameObject != shoes.Rows[pair - 1])
                .Select(part => part.name).ToArray();
            int stands = Session.Course.Data(AreaId.Hall).stands.Length;
            Assert.That(signs, Is.EqualTo(Enumerable.Range(pair, Mathf.Min(stands, ShoePair.Count + 1 - pair)).Select(number => "sign-stand-" + number)), "signs");

            Assert.That(shoes.Feet.sharedMaterial.IsKeywordEnabled("_SR_SLOTS"), Is.True, "the shoes take the colours of a pair");
            var block = new MaterialPropertyBlock();
            shoes.Feet.GetPropertyBlock(block);
            ShoePair dress = ShoePair.Of(pair, PaletteOf());
            Color[] colours = { dress.Upper, dress.Toe, dress.Heel, dress.Sole };
            for (int i = 0; i < colours.Length; i++)
            {
                Assert.That(Vector4.Distance(block.GetVector("_Slot" + i), colours[i]), Is.LessThan(0.01f), "slot " + i + " of pair " + pair);
            }
        }

        // Every corner of the shoes names its slot, or -1 for the laces and the edge, which keep their own colour.
        private static void AssertSlots(Renderer feet)
        {
#if UNITY_EDITOR
            // The models are imported without a copy for the processor; the Editor can read them all the same.
            Mesh mesh = feet is SkinnedMeshRenderer skinned ? skinned.sharedMesh : feet.GetComponent<MeshFilter>().sharedMesh;
            using (Mesh.MeshDataArray all = UnityEditor.MeshUtility.AcquireReadOnlyMeshData(mesh))
            using (var slots = new NativeArray<Vector2>(all[0].vertexCount, Allocator.Temp))
            {
                Assert.That(all[0].HasVertexAttribute(VertexAttribute.TexCoord0), Is.True);
                all[0].GetUVs(0, slots);
                int[] found = slots.ToArray().Select(slot => Mathf.RoundToInt(slot.x)).Distinct().OrderBy(slot => slot).ToArray();
                Assert.That(found, Is.EqualTo(new[] { -1, 0, 1, 2, 3 }), "the four slots and the rest");
            }
#endif
        }

        private static PaletteData PaletteOf()
        {
            FieldInfo field = typeof(ShoeRack).GetField("_palette", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(field, Is.Not.Null, "ShoeRack._palette has another name now");
            return (PaletteData)field.GetValue(Object.FindFirstObjectByType<ShoeRack>());
        }

        private void AssertAt(string spawn)
        {
            SpotData place = Session.Course.Data(AreaId.Hall).spawns.First(spot => spot.id == spawn);
            Assert.That(Flat(Session.Tavi.Feet, new V3(place.at[0], 0f, place.at[1])), Is.LessThan(0.5f), "he stands at " + spawn);
        }

        private void AssertInZone(AreaId zone)
        {
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "the run is on");
            Assert.That(Session.Tavi.Area, Is.EqualTo(zone));
            Assert.That(Session.Tavi.M, Is.InRange(0f, 2f), "at the beginning of the zone");
        }

        // A card outside the window of its shop is scrolled into it first. Then nothing may lie over the middle of the button.
        private static void Press(string path)
        {
            ScreenFinger.Show(path);
            string met = ScreenFinger.Meets(path);
            Assert.That(met, Is.Null.Or.Empty, "a finger on " + path + " meets something else");
            Assert.That(ScreenFinger.Press(path), Is.True, path + " is in the picture");
            if (met == null)
            {
                TestContext.WriteLine("not drawn yet, so nobody can tell what lies over it: " + path);
            }
        }
    }
}
