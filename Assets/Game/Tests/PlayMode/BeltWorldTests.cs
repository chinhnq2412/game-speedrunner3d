using System.Collections.Generic;
using System.Linq;
using GameFactory.GameKit.Runtime;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Belt Town in the scene: the automatic player gets through, the lamps say what the belts do, the keys travel with whoever stands on them,
    /// a belt that runs back throws him over its roller, and a lid opens for every co-player that comes up out of a hatch.
    /// </summary>
    public sealed class BeltWorldTests : WorldFixture
    {
        // On the first belts behind their roller, and in the rest behind them. The middle lane of the first block always helps.
        private const float OnTheFirst = 20f, Rest = 60f;

        // What SRKeyCap.shader gets of the belts.
        private const string BeltsOfTheFloor = "_SRBelts";
        private const int VectorsOfBlock = 4;

        private BeltView _view;

        private BeltView View => _view != null ? _view : _view = ViewOf<BeltView>(AreaId.Zone6);

        private BeltRoad Belts => new BeltRoad(Session.Course.Data(AreaId.Zone6));

        /// <summary>V4 for zone 6: the automatic player hops over the rollers, takes the belts that help, and banks on plaza 6.</summary>
        /// <param name="level">Level, held.</param>
        [TestCase(12)]
        [TestCase(22)]
        [TestCase(36)]
        [TestCase(52)]
        public void TheTownCanBePassed(int level)
        {
            Stage.HeldLevel = level;
            GoData go = Session.Course.Data(AreaId.Plaza5).go;
            Stage.Enter(AreaId.Plaza5, go.lineM - 3f, go.u);
            RunPilot pilot = Stage.Pilot();
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza6;
            pilot.Begin();
            float took = Stage.Drive(pilot, () => Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut, 60f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends; he is in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Result), "thrown back at m " + Session.Tavi.M + ", u " + Session.Tavi.U);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza6));
            Assert.That(Session.Rules.WasBanked, Is.True);
            Assert.That(Session.Rules.Payout, Is.EqualTo(GearTable.Prize(6)), "Medals");
            TestContext.WriteLine("level " + level + ": " + Session.Rules.ZoneTimes[5] + " s in zone 6");
        }

        /// <summary>
        /// In every step the lamp and the lines of a belt say what the rules have: aqua for the one that helps, the blinking sign for the one that
        /// helps next and only while the warning lasts, dark for all others. With less motion the sign is lit without blinking.
        /// </summary>
        /// <param name="still">The setting.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheLampsSayWhatTheBeltsDo(bool still)
        {
            Session.Progress.ApplySettings(data => data.lessMotion = still);
            Stage.Enter(AreaId.Zone6, OnTheFirst);
            BeltRoad road = Belts;
            var seen = new Dictionary<LampSign, int>();
            for (float time = 0f; time < 12f; time += Dt)
            {
                Stage.Step();
                Stage.Draw();
                for (int block = 0; block < road.Belts.blocks.Length; block++)
                {
                    BeltPhase phase = BeltClock.PhaseOf(road.Belts, Session.Danger.BeltTime, block);
                    for (int lane = 1; lane <= road.LanesOf(block); lane++)
                    {
                        LampSign sign = View.Lamps.SignOf((block * road.LanesOf(block)) + lane - 1);
                        string where = "block " + block + ", lane " + lane + ", " + time;
                        seen[sign] = (seen.TryGetValue(sign, out int so) ? so : 0) + 1;
                        Assert.That(sign == LampSign.Helps, Is.EqualTo(phase.Helps == lane), "aqua is the one that helps, " + where);
                        Assert.That(sign != LampSign.HelpsNext || (phase.Warns && phase.Next == lane), Is.True, "the sign before a change, " + where);
                        Assert.That(!still || !phase.Warns || phase.Next != lane || lane == phase.Helps || sign == LampSign.HelpsNext, Is.True, "lit all the time, " + where);
                    }
                }
            }

            Assert.That(seen.ContainsKey(LampSign.HelpsNext), Is.True, "a change was announced");
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "he rode into the rest");
            Assert.That(Session.Tavi.M, Is.InRange(56f, 64f));
        }

        /// <summary>The key under a foot goes with him: he stands still on the belt, comes along the road, and has the same key all the way.</summary>
        [Test]
        public void TheKeysTravelWithHim()
        {
            Stage.Enter(AreaId.Zone6, OnTheFirst, 0.4f);
            Stage.Run(0.4f);
            float from = Session.Tavi.M;
            int key = Stage.Floor.FindKey(AreaId.Zone6, Session.Tavi.Feet.X, Session.Tavi.Feet.Z);
            Assert.That(key, Is.GreaterThanOrEqualTo(0));
            for (float time = 0f; time < 2f; time += Dt)
            {
                Stage.Step();
                Assert.That(Stage.Floor.FindKey(AreaId.Zone6, Session.Tavi.Feet.X, Session.Tavi.Feet.Z), Is.EqualTo(key), "after " + time + " s, m " + Session.Tavi.M);
            }

            Assert.That(Session.Tavi.M - from, Is.EqualTo(2f * Belts.Belts.forward).Within(0.3f), "metres that the belt carried him");
        }

        /// <summary>Who stands on a belt that runs back comes to its roller and is thrown over the lip; the panel names the roller.</summary>
        [Test]
        public void ABeltThatRunsBackThrowsHimOut()
        {
            var sounds = Object.FindFirstObjectByType<AudioCueService>();
            sounds.ClearHistory();
            Session.Progress.ApplySettings(data => data.soundCaptions = true);
            Stage.Enter(AreaId.Zone6, OnTheFirst, Belts.MiddleOf(0, 1));
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.KnockOut, 4f), Is.GreaterThan(0f), "he comes back to the roller");
            Assert.That(Session.Rules.Cause, Is.EqualTo(HitCause.Roller));
            Assert.That(sounds.History.Count(cue => cue.Id == SoundBoard.BeltRoller && cue.Played), Is.EqualTo(1), "the roller is heard once");
            Assert.That(Session.Sounds.Last, Is.EqualTo(SoundBoard.KnockOut), "and the hit with it");
            Assert.That(Session.Hud.Caption, Is.EqualTo(SessionEffects.RollerCaption), "and it has its picture");
            Assert.That(UiProbe.IsShown(UiProbe.Find(UiProbe.Hud + "/CaptionLeft")), Is.True, "which shows though the run is over");
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 6f), Is.GreaterThan(0f), "the panel opens");
            Assert.That(Session.Result.Banked, Is.False);
            Assert.That(Session.Result.Cause, Is.EqualTo(HitCause.Roller));
            Assert.That(Session.Tavi.M, Is.LessThan(Belts.RollerM(0)), "he lies before the slot");
        }

        /// <summary>
        /// Whoever comes up out of a hatch comes through an open lid: as its head reaches the floor the lid beside it is open, and a moment after
        /// it has run on every lid is shut again.
        /// </summary>
        [Test]
        public void ALidOpensForWhoComesUp()
        {
            const float Most = 24f, HeadRoom = 0.2f, Tallest = 2.1f;
            Stage.HeldLevel = 22;
            RunPilot pilot = Stage.Pilot();
            float[] hatches = Session.Course.Data(AreaId.Zone6).crew.entryM;
            int came = 0;
            for (int run = 0; run < 6 && came == 0; run++)
            {
                Stage.Enter(AreaId.Zone6, 1f);
                pilot.Begin();
                Stage.Drive(pilot, () =>
                {
                    foreach (CrewView mate in Stage.Crew.Shown)
                    {
                        V3 feet = mate.State.Feet;
                        float floor = Session.Course.RoadY(feet.Z);
                        bool rises = mate.Drawn && mate.State.Mode == RunnerMode.Scripted && mate.State.Area == AreaId.Zone6 && feet.Y < floor - HeadRoom && feet.Y > floor - Tallest + (4f * HeadRoom);
                        if (!rises)
                        {
                            continue;
                        }

                        float m = feet.Z - Session.Course.ToWorld(AreaId.Zone6, 0f, 0f).Z;
                        int place = System.Array.FindIndex(hatches, at => Mathf.Abs(at - m) < 1f);
                        Assert.That(place, Is.GreaterThanOrEqualTo(0), "it comes up at m " + m);
                        Assert.That(View.OpenOf((2 * place) + (feet.X < 0f ? 0 : 1)), Is.GreaterThan(0.5f), "the lid at m " + m);
                        came++;
                    }

                    return Session.Tavi.Area != AreaId.Zone6 || Session.Phase == RunPhase.KnockOut;
                }, Most);
            }

            Assert.That(came, Is.GreaterThan(0), "somebody came up out of a hatch");
            Stage.LetGo();
            Stage.Run(3f);
            for (int hatch = 0; hatch < 2 * hatches.Length; hatch++)
            {
                Assert.That(View.OpenOf(hatch), Is.Zero, "hatch " + hatch + " is shut again");
            }
        }

        /// <summary>The rails of every zone and plaza stand at the height of the road beside them. They are made for a level road and have to be lifted.</summary>
        [Test]
        public void TheRailsStandOnTheRoad()
        {
            // The gate of planks at the end of the road is put together with the rails of its plaza. With its snow it is 2.7 m high.
            const float Under = 0.6f, Over = 1.8f, OverTheShutGate = 2.8f;
            string last = "plaza" + Session.Course.LastZone;
            var areas = new HashSet<string>();
            foreach (MeshRenderer rail in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                int name = rail.name.IndexOf("-rail-", System.StringComparison.Ordinal);
                if (name < 0 || rail.name.StartsWith("hall", System.StringComparison.Ordinal))
                {
                    continue;
                }

                Bounds bounds = rail.bounds;
                float near = Session.Course.RoadY(bounds.min.z), far = Session.Course.RoadY(bounds.max.z);
                Assert.That(bounds.min.y, Is.GreaterThan(Mathf.Min(near, far) - Under), rail.name);
                string area = rail.name.Substring(0, name);
                Assert.That(bounds.max.y, Is.LessThan(Mathf.Max(near, far) + (area == last ? OverTheShutGate : Over)), rail.name);
                areas.Add(area);
            }

            Assert.That(areas, Is.SupersetOf(new[] { "plaza1", "zone2", "zone3", "plaza3", "plaza5", "zone6", "plaza6" }));
        }

        /// <summary>In the rest he hears the lamps of the block before him tick, once for each change.</summary>
        [Test]
        public void HeHearsTheNextChange()
        {
            Stage.Enter(AreaId.Zone6, OnTheFirst);
            Assert.That(Stage.RunUntil(() => Session.Tavi.M > Rest - 4f, 10f), Is.GreaterThan(0f), "the belt brings him to the rest");
            int ticks = 0;
            BeltRoad road = Belts;
            bool warned = BeltClock.PhaseOf(road.Belts, Session.Danger.BeltTime, 1).Warns;
            Session.Sounds.Play(SoundBoard.Level);
            for (float time = 0f; time < 3f * road.Belts.period; time += Dt)
            {
                Stage.Step();
                bool warns = BeltClock.PhaseOf(road.Belts, Session.Danger.BeltTime, 1).Warns;
                if (warns && !warned)
                {
                    ticks++;
                    Assert.That(Session.Sounds.Last, Is.EqualTo(SoundBoard.BeltTick), "as the warning begins");

                    // Another sound between two ticks, or the first one would do for the second.
                    Session.Sounds.Play(SoundBoard.Level);
                }
                else
                {
                    Assert.That(Session.Sounds.Last, Is.Not.EqualTo(SoundBoard.BeltTick), "no tick without a warning, " + time);
                }

                warned = warns;
            }

            Assert.That(ticks, Is.InRange(2, 3));
        }

        /// <summary>
        /// Whatever begins the belts anew, "Calm dangers" on the way as well: the picture of a key never lies more than its row and one step beside
        /// its place, or all keys of the belts are gone for one picture.
        /// </summary>
        [Test]
        public void TheKeysStayOnTheirBeltsWhenTheyBeginAnew()
        {
            Stage.HeldLevel = 22;
            GoData go = Session.Course.Data(AreaId.Plaza5).go;
            Stage.Enter(AreaId.Plaza5, go.lineM - 6f, go.u);
            Stage.Run(1f);
            Session.Progress.ApplySettings(data => data.calmDangers = true);
            RunPilot pilot = Stage.Pilot();
            pilot.Begin();
            float most = 0f;
            Stage.Drive(pilot, () =>
            {
                Stage.Draw();
                foreach (float share in new[] { 0f, 0.5f, 1f })
                {
                    View.Present(share, default);
                    Stage.Floor.Present(Session.Tavi.Feet, 0f);
                    Vector4[] belts = Shader.GetGlobalVectorArray(BeltsOfTheFloor);
                    for (int block = 0; block < Belts.Belts.blocks.Length; block++)
                    {
                        Vector4 rests = belts[(block * VectorsOfBlock) + 1];
                        most = Mathf.Max(most, Mathf.Abs(rests.x), Mathf.Max(Mathf.Abs(rests.y), Mathf.Abs(rests.z)));
                    }
                }

                return Session.Tavi.Area == AreaId.Zone6 && Session.Tavi.M > 4f;
            }, 6f);
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Zone6));
            Assert.That(most, Is.InRange(0.5f, 1.3f), "metres beside its place");
        }

        /// <summary>
        /// The floor gets the ends and the height of each block as the road has them: zone 6 lies high above the first zones, and before the belts
        /// of zone 9 the ramp makes the way along the world shorter than the road.
        /// </summary>
        /// <param name="area">The zone.</param>
        [TestCase(AreaId.Zone6)]
        [TestCase(AreaId.Zone9)]
        public void TheFloorKnowsWhereTheBlocksLie(AreaId area)
        {
            const float Near = 0.01f;
            BeltData belts = Session.Course.Data(area).belts;
            Stage.Enter(area, belts.blocks[0].m - 5f);
            Stage.Draw();
            Vector4[] floor = Shader.GetGlobalVectorArray(BeltsOfTheFloor);
            for (int block = 0; block < belts.blocks.Length; block++)
            {
                float m = belts.blocks[block].m;
                V3 begin = Session.Course.ToWorld(area, m, 0f), end = Session.Course.ToWorld(area, m + belts.blocks[block].length, 0f);
                Vector4 ends = floor[(block * VectorsOfBlock) + 2], height = floor[(block * VectorsOfBlock) + 3];
                Assert.That(ends.x, Is.EqualTo(begin.Z).Within(Near), "where block " + block + " begins");
                Assert.That(ends.y, Is.EqualTo(Session.Course.ToWorld(area, m + belts.slot, 0f).Z).Within(Near), "where its slot ends");
                Assert.That(ends.z, Is.EqualTo(end.Z).Within(Near), "where it ends");
                Assert.That(height.x, Is.EqualTo(begin.Y).Within(Near), "its height");
                Assert.That(height.x + (height.y * (ends.z - ends.x)), Is.EqualTo(end.Y).Within(Near), "the height of its end");
            }
        }

        /// <summary>A pause holds the belts, their rollers and whoever stands on them, and afterwards they go on where they were.</summary>
        [Test]
        public void APauseHoldsTheBelts()
        {
            Stage.Enter(AreaId.Zone6, OnTheFirst);
            Stage.Run(1f);
            Stage.Draw();
            Quaternion turned = View.RollerOf(1);
            Stage.Run(0.2f);
            Stage.Draw();
            Assert.That(Quaternion.Angle(turned, View.RollerOf(1)), Is.GreaterThan(20f), "the rollers turn");
            Session.Command(UiCommand.Pause, 0);
            Stage.Step();
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Paused));
            double at = Session.Danger.BeltTime;
            float m = Session.Tavi.M;
            Stage.Draw();
            turned = View.RollerOf(1);
            Stage.Run(2f);
            Stage.Draw(0.1f);
            Assert.That(Quaternion.Angle(turned, View.RollerOf(1)), Is.LessThan(0.1f), "the rollers stand");
            Assert.That(Session.Danger.BeltTime, Is.EqualTo(at));
            Assert.That(Session.Tavi.M, Is.EqualTo(m));
        }
    }
}
