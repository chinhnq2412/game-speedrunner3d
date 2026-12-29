using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>T8 and T14: bank, Go gate, closed fence, knock-out, falls, and what they do to the saved game.</summary>
    public sealed class RulesTests
    {
        private const float Tick = Rig.Step;

        /// <summary>The Bank key pays the prize of zone 1 once, after 0.5 s on it.</summary>
        [Test]
        public void BankPaysOnce()
        {
            RunRules rules = OnPlaza();
            Assert.That(rules.Prize, Is.EqualTo(1));
            var data = new ProgressData();
            Assert.That(ProgressRules.StartRun(data, 0), Is.True);
            RunnerState pad = At(AreaId.Plaza1, 7f, 4.5f);
            int paid = 0;
            int panels = 0;
            for (int i = 1; i <= 120; i++)
            {
                rules.Tick(pad, HitCause.None, Tick);
                if ((rules.Events & RunEvents.PanelDue) != 0)
                {
                    panels++;
                    Assert.That((i - 30) * Tick, Is.EqualTo(0.7f).Within(Tick), "the panel waits until the Medal is up");
                }

                if ((rules.Events & RunEvents.RunEnded) != 0)
                {
                    paid++;
                    Assert.That(i, Is.EqualTo(30));
                    Assert.That(rules.Payout, Is.EqualTo(1));
                    Assert.That(ProgressRules.EndRun(data, rules.Payout, rules.ClearedZone, rules.ZoneTimes), Is.True);
                }
            }

            Assert.That(paid, Is.EqualTo(1));
            Assert.That(panels, Is.EqualTo(1));
            Assert.That(ProgressRules.EndRun(data, 1, 1), Is.False, "a closed run cannot be paid again");
            Assert.That(data.medals, Is.EqualTo(1));
            Assert.That(data.zones[0].cleared, Is.True);
            Assert.That(data.zones[1].cleared, Is.False);
            Assert.That(data.zones[0].bestTime, Is.EqualTo(rules.ZoneTimes[0]));
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(rules.WasBanked, Is.True);
        }

        /// <summary>
        /// The app is killed on the plaza behind a zone that was cleared for the first time: the zone stays cleared with its time, the next one is
        /// open, the fee comes back, and nothing is paid for a run that never ended.
        /// </summary>
        [Test]
        public void AZoneStaysClearedWhenTheAppIsKilledOnThePlaza()
        {
            var data = new ProgressData { medals = 5 };
            Assert.That(ProgressRules.ClearZones(data, 1, new[] { 9f }), Is.False, "without a run nothing is cleared");
            Assert.That(data.zones[0].cleared, Is.False);
            Assert.That(ProgressRules.StartRun(data, 2), Is.True);
            Assert.That(ProgressRules.ClearZones(data, 1, new[] { 9f }), Is.True);
            Assert.That(ProgressRules.ClearZones(data, 1, new[] { 9f }), Is.False, "the same arch twice");
            Assert.That(ProgressRules.ClearZones(data, 1, new[] { 12f }), Is.False, "a slower time");
            Assert.That(ProgressRules.CloseLostRun(data), Is.True);
            Assert.That(data.medals, Is.EqualTo(5), "the fee, and no prize");
            Assert.That(data.zones[0].cleared, Is.True);
            Assert.That(data.zones[0].bestTime, Is.EqualTo(9f));
            Assert.That(data.zones[1].cleared, Is.False);
            Assert.That(ProgressRules.MayStartAt(data, 2), Is.True);
            Assert.That(ProgressRules.MayStartAt(data, 3), Is.False);
        }

        /// <summary>Leaving the Bank key before 0.5 s starts the dwell again.</summary>
        [Test]
        public void DwellStartsAgain()
        {
            RunRules rules = OnPlaza();
            for (int i = 0; i < 29; i++)
            {
                rules.Tick(At(AreaId.Plaza1, 7f, 4.5f), HitCause.None, Tick);
            }

            Assert.That(rules.Dwell01, Is.EqualTo(29f / 30f).Within(1e-3f));
            rules.Tick(At(AreaId.Plaza1, 7f, 1.9f), HitCause.None, Tick);
            Assert.That(rules.Dwell01, Is.EqualTo(0f));
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Plaza));
        }

        /// <summary>Go on and be knocked out: no Medal, and the sparks stay.</summary>
        [Test]
        public void GoOnAndFailPaysNothing()
        {
            RunRules rules = OnPlaza();
            var data = new ProgressData { level = 5, sparks = 12.5, medals = 3 };
            ProgressRules.StartRun(data, 0);
            rules.Tick(At(AreaId.Plaza1, 22.1f, -2f), HitCause.None, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.WentOn));
            rules.Tick(At(AreaId.Zone2, 0.1f, -2f), HitCause.None, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.ZoneEntered));
            Assert.That(rules.NextZone, Is.EqualTo(2));
            rules.DangerPoint = Rig.Course.ToWorld(AreaId.Zone2, 47f, 0f);
            RunnerMotion tavi = Rig.Runner(5, Rig.Course.ToWorld(AreaId.Zone2, 46f, 1f));
            rules.Tick(tavi.State, HitCause.Boot, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.RunEnded | RunEvents.KnockedOut));
            Assert.That(rules.Payout, Is.EqualTo(0));
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.KnockOut));
            ProgressRules.EndRun(data, rules.Payout, rules.ClearedZone, rules.ZoneTimes);
            Assert.That(data.medals, Is.EqualTo(3));
            Assert.That(data.level, Is.EqualTo(5));
            Assert.That(data.sparks, Is.EqualTo(12.5));
            Assert.That(data.openRun, Is.False);
            int panel = 0;
            for (int i = 1; i < 90; i++)
            {
                rules.Tick(tavi.State, HitCause.Boot, Tick);
                rules.Drive(tavi, Tick);
                Assert.That((rules.Events & RunEvents.RunEnded) == 0, Is.True, "nothing can hit Tavi again");
                panel = (rules.Events & RunEvents.PanelDue) != 0 ? i : panel;
            }

            Assert.That(panel * Tick, Is.EqualTo(0.6f).Within(Tick));
        }

        /// <summary>
        /// Tavi goes on from plazas 1 to 7, and every arch makes the prize larger. The Bank key of a plaza pays it once. In the game the gate of
        /// plaza 8 is open, too; here it is shut, as at the end of a build that has no zone behind it.
        /// </summary>
        /// <param name="plaza">The plaza on which he takes the prize.</param>
        /// <param name="zone">The zone before it.</param>
        /// <param name="prize">Its prize in Medals.</param>
        [TestCase(AreaId.Plaza2, 2, 3)]
        [TestCase(AreaId.Plaza3, 3, 8)]
        [TestCase(AreaId.Plaza4, 4, 16)]
        [TestCase(AreaId.Plaza5, 5, 30)]
        [TestCase(AreaId.Plaza6, 6, 55)]
        [TestCase(AreaId.Plaza7, 7, 90)]
        [TestCase(AreaId.Plaza8, 8, 140)]
        public void EveryPlazaPaysAndTheLastGateIsShut(AreaId plaza, int zone, int prize)
        {
            Assert.That(Rig.Course.IsShut(plaza), Is.False, "the game has no shut gate");
            RunRules rules = OnPlaza(Rig.ShutRoad);
            for (AreaId at = AreaId.Plaza1; at < plaza; at += 2)
            {
                Assert.That(rules.GateShut, Is.False, at + " leads on");
                rules.Tick(At(at, 22.1f, -2f), HitCause.None, Tick);
                Assert.That((rules.Events & RunEvents.WentOn) != 0, Is.True);
                for (int i = 0; i < 60; i++)
                {
                    rules.Tick(At(at + 1, 1f + i, 0f), HitCause.None, Tick);
                }

                rules.Tick(At(at + 2, 0.1f, 0f), HitCause.None, Tick);
                Assert.That(rules.Events, Is.EqualTo(RunEvents.ArchCrossed));
            }

            Assert.That(rules.ClearedZone, Is.EqualTo(zone));
            Assert.That(rules.Prize, Is.EqualTo(prize));
            Assert.That(rules.GateShut, Is.EqualTo(plaza == AreaId.Plaza8));

            // Even a place on the line, which the wall does not allow, opens nothing at a shut gate.
            foreach (float m in rules.GateShut ? new[] { 21f, 21.9f, 22.1f, 23.9f } : new float[0])
            {
                for (int i = 0; i < 60; i++)
                {
                    rules.Tick(At(plaza, m, -2f), HitCause.None, Tick);
                    Assert.That(rules.Events, Is.EqualTo(RunEvents.None), "m " + m);
                    Assert.That(rules.Phase, Is.EqualTo(RunPhase.Plaza), "m " + m);
                }
            }

            int paid = 0;
            for (int i = 0; i < 120; i++)
            {
                rules.Tick(At(plaza, 7f, 4.5f), HitCause.None, Tick);
                paid += (rules.Events & RunEvents.RunEnded) != 0 ? rules.Payout : 0;
            }

            Assert.That(paid, Is.EqualTo(prize));
            Assert.That(rules.WasBanked, Is.True);
            Assert.That(rules.AtFence, Is.False);
            Assert.That(rules.ZoneTimes[zone - 1], Is.EqualTo(1f).Within(0.05f), "the time of a zone stops at its arch");
        }

        /// <summary>The way of <see cref="Rig.ClosedCourse"/>: a fence that closes a build ends the run once, with the prize of zone 1.</summary>
        [Test]
        public void ClosedFencePaysOnce()
        {
            CourseMap course = Rig.ClosedCourse();
            RunRules rules = OnPlaza(course);
            RunnerMotion tavi = Rig.Runner(6, course.ToWorld(AreaId.Plaza1, 20f, -2f), 0f, course);
            int ended = 0;
            for (int i = 0; i < 60 * 12; i++)
            {
                float turn = tavi.State.Area == AreaId.Zone2 && tavi.State.M > 26f && tavi.State.U < 4f ? -30f : 0f;
                tavi.Tick(Rig.Push(turn), Tick);
                rules.Tick(tavi.State, HitCause.None, Tick);
                if ((rules.Events & RunEvents.RunEnded) != 0)
                {
                    ended++;
                    Assert.That((rules.Events & RunEvents.FenceReached) != 0, Is.True);
                    Assert.That(rules.Payout, Is.EqualTo(1));
                    Assert.That(tavi.State.M, Is.EqualTo(55.2f).Within(0.05f));
                }
            }

            Assert.That(ended, Is.EqualTo(1));
            Assert.That(rules.AtFence, Is.True, "the panel says why the way ends");
        }

        /// <summary>A prize without an arch does not exist: a run that is given up in zone 1 pays nothing.</summary>
        [Test]
        public void GiveUpPaysNothing()
        {
            var rules = new RunRules(Rig.Course);
            Assert.That(rules.GiveUp(), Is.False);
            rules.OpenHall();
            rules.Tick(At(AreaId.Zone1, 3f, 0f), HitCause.None, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.RunStarted | RunEvents.ZoneEntered));
            Assert.That(rules.GiveUp(), Is.True);
            Assert.That(rules.Payout, Is.EqualTo(0));
            Assert.That(rules.GiveUp(), Is.False);
        }

        /// <summary>A run that was open when the app was killed gives its fee back once.</summary>
        [Test]
        public void LostRunGivesTheFeeBack()
        {
            var data = new ProgressData { medals = 10 };
            Assert.That(ProgressRules.StartRun(data, 2), Is.True);
            Assert.That(ProgressRules.StartRun(data, 2), Is.False);
            Assert.That(data.medals, Is.EqualTo(8));
            Assert.That(data.runNumber, Is.EqualTo(1));
            Assert.That(ProgressRules.CloseLostRun(data), Is.True);
            Assert.That(ProgressRules.CloseLostRun(data), Is.False);
            Assert.That(data.medals, Is.EqualTo(10));
        }

        /// <summary>Sneakers are bought in order, for their price, once.</summary>
        [Test]
        public void SneakersAreBoughtInOrder()
        {
            var data = new ProgressData { medals = 40 };
            Assert.That(ProgressRules.NextPairMissing(data), Is.EqualTo(0));
            Assert.That(ProgressRules.TryBuySneakers(data, 1), Is.False);
            Assert.That(ProgressRules.TryBuySneakers(data, 3), Is.False);
            Assert.That(ProgressRules.TryBuySneakers(data, 2), Is.True);
            Assert.That(ProgressRules.TryBuySneakers(data, 2), Is.False);
            Assert.That(ProgressRules.TryBuySneakers(data, 3), Is.True);
            Assert.That(data.medals, Is.EqualTo(6));
            Assert.That(ProgressRules.TryBuySneakers(data, 4), Is.False);
            Assert.That(ProgressRules.NextPairMissing(data), Is.EqualTo(104));
            Assert.That(ProgressRules.SparksPerStep(data, 2), Is.EqualTo(6.0));
        }

        /// <summary>A damaged game comes back inside its limits.</summary>
        [Test]
        public void RepairKeepsTheLimits()
        {
            var data = new ProgressData { level = 99, medals = -4, sneakers = 0, trailWorn = 5, crew = 7, sparks = double.NaN, sound = 9f, language = "xx", zones = null };
            ProgressRules.Repair(data);
            Assert.That(data.level, Is.EqualTo(52));
            Assert.That(data.medals, Is.EqualTo(0));
            Assert.That(data.sneakers, Is.EqualTo(1));
            Assert.That(data.trailWorn, Is.EqualTo(0));
            Assert.That(data.crew, Is.EqualTo(2));
            Assert.That(data.sparks, Is.EqualTo(0.0));
            Assert.That(data.sound, Is.EqualTo(1f));
            Assert.That(data.language, Is.EqualTo("en"));
            Assert.That(data.zones.Length, Is.EqualTo(Road.ZoneCount));
        }

        /// <summary>
        /// Whatever list of zones a file holds, the game has one record for each of the nine: the save of the version with three zones, one
        /// with an empty entry in it, and one with more zones than this build knows. What the first records say stays.
        /// </summary>
        /// <param name="records">Records in the file.</param>
        /// <param name="empty">Number of the entry that is empty, from 0.</param>
        [TestCase(3, 9)]
        [TestCase(3, 1)]
        [TestCase(0, 9)]
        [TestCase(12, 9)]
        public void RepairGivesNineZones(int records, int empty)
        {
            var data = new ProgressData { zones = new ZoneRecord[records] };
            for (int i = 0; i < records; i++)
            {
                data.zones[i] = i == empty ? null : new ZoneRecord { cleared = true, bestTime = 20f + i, visits = 5 + i };
            }

            ProgressRules.Repair(data);
            Assert.That(data.zones.Length, Is.EqualTo(Road.ZoneCount));
            for (int i = 0; i < Road.ZoneCount; i++)
            {
                bool told = i < records && i != empty;
                Assert.That(data.zones[i], Is.Not.Null, "zone " + (i + 1));
                Assert.That(data.zones[i].cleared, Is.EqualTo(told), "zone " + (i + 1));
                Assert.That(data.zones[i].bestTime, Is.EqualTo(told ? 20f + i : 0f), "zone " + (i + 1));
                Assert.That(data.zones[i].visits, Is.EqualTo(told ? 5 + i : 0), "zone " + (i + 1));
            }
        }

        /// <summary>
        /// T14: a fall from each island, over a side before and after its return key and into the gap. Tavi lands on the return key
        /// or on the early return, never more than 4 m ahead of the place it left, and has control 1.5 s after the powder.
        /// </summary>
        /// <param name="island">Number of the island.</param>
        /// <param name="m">m where the runner leaves it.</param>
        /// <param name="overSide">Over the side; else straight on into the gap.</param>
        /// <param name="backM">m of the key where it stands again.</param>
        /// <param name="backU">u of that key.</param>
        [TestCase(1, 12f, true, 4f, 0f)]
        [TestCase(1, 26f, true, 24f, 0f)]
        [TestCase(1, 29f, false, 24f, 0f)]
        [TestCase(2, 33f, true, 36f, 0f)]
        [TestCase(2, 40f, true, 36f, 0f)]
        [TestCase(2, 54f, true, 52f, 0f)]
        [TestCase(2, 57f, false, 52f, 0f)]
        [TestCase(3, 70f, true, 64.2f, -1f)]
        [TestCase(3, 84f, true, 82.2f, 0.5f)]
        [TestCase(3, 87f, false, 82.2f, 0.5f)]
        [TestCase(4, 100f, true, 94.7f, 0f)]
        [TestCase(4, 112f, true, 110.7f, 0f)]
        [TestCase(4, 115f, false, 110.7f, 0f)]
        [TestCase(5, 125f, true, 123f, 1f)]
        [TestCase(5, 143f, true, 141f, 0f)]
        [TestCase(5, 146f, false, 141f, 0f)]
        [TestCase(6, 151f, true, 154f, 0f)]
        [TestCase(6, 170f, true, 154f, 0f)]
        public void Falls(int island, float m, bool overSide, float backM, float backU)
        {
            IslandData data = Rig.Course.Data(AreaId.Zone1).islands[island - 1];
            var rules = new RunRules(Rig.Course);
            rules.OpenHall();
            RunnerMotion tavi = Rig.Runner(1, Rig.Course.ToWorld(AreaId.Zone1, m, overSide ? data.u + data.width * 0.5f - 0.3f : data.u));
            rules.Tick(tavi.State, HitCause.None, Tick);
            float left = 0f;
            int sincePowder = -1;
            for (int i = 0; i < 60 * 5; i++)
            {
                tavi.Tick(Rig.Push(overSide ? -90f : 0f), Tick);
                left = tavi.State.Grounded && sincePowder < 0 ? tavi.State.M : left;
                rules.Tick(tavi.State, HitCause.None, Tick);
                sincePowder = (rules.Events & RunEvents.Fell) != 0 ? 0 : sincePowder >= 0 ? sincePowder + 1 : -1;
                rules.Drive(tavi, Tick);
                if ((rules.Events & RunEvents.BackOnDeck) != 0)
                {
                    Assert.That((sincePowder + 1) * Tick, Is.EqualTo(1.5f).Within(1e-3f));
                    Assert.That(tavi.State.M, Is.EqualTo(backM).Within(1e-3f));
                    Assert.That(tavi.State.U, Is.EqualTo(backU).Within(1e-3f));
                    Assert.That(tavi.State.M - left, Is.LessThanOrEqualTo(4f));
                    Assert.That(tavi.State.Grounded, Is.True);
                    Assert.That(rules.Phase, Is.EqualTo(RunPhase.Zone));
                    Assert.That((rules.Events & RunEvents.RunEnded) == 0, Is.True, "a fall in zone 1 is no knock-out");

                    // A co-player that falls there comes back in the same row, beside that key and never on it.
                    foreach (int side in new[] { -1, 1 })
                    {
                        Rig.Course.TryClearReturn(island - 1, left, data.u + side, data.u, out V3 crew);
                        Rig.Course.ToRoad(AreaId.Zone1, crew.X, crew.Z, out float crewM, out float crewU);
                        Assert.That(crewM, Is.EqualTo(backM).Within(1e-3f));
                        Assert.That(Math.Abs(crewU - backU), Is.GreaterThanOrEqualTo(2f - 1e-3f));
                        Assert.That(Math.Abs(crewU - data.u), Is.LessThanOrEqualTo(data.width * 0.5f - 1f + 1e-3f), "1 m from the edge");
                    }

                    return;
                }
            }

            Assert.Fail("Tavi never came back");
        }

        /// <summary>During the return the runner never cuts through the island: it rises out of the gap before it moves across.</summary>
        [Test]
        public void ReturnArcClearsTheEdge()
        {
            var back = new ReturnTimeline(1.5f);
            RunnerMotion runner = Rig.Runner(1, Rig.Course.ToWorld(AreaId.Zone1, 57f, 0f));
            V3 from = Rig.Course.ToWorld(AreaId.Zone1, 58.8f, 0f);
            back.Begin(new V3(from.X, -5f, from.Z), Rig.Course.ReturnPoint(1, 57.9f), 0f);
            while (back.Active)
            {
                back.Drive(runner, Tick);
                Assert.That(runner.State.M > 58.4f || runner.State.Feet.Y > -0.01f, Is.True, "at m " + runner.State.M + ", height " + runner.State.Feet.Y);
            }
        }

        /// <summary>The knock-out: hold, tumble, HUD, colours, camera, panel and buttons at the times of the interface design.</summary>
        [Test]
        public void KnockOutKeepsItsTimes()
        {
            var time = new KnockOutTimeline();
            RunnerMotion runner = Rig.Runner(4, Rig.Course.ToWorld(AreaId.Zone2, 45f, 1f));
            time.Begin(runner.State, Rig.Course.ToWorld(AreaId.Zone2, 45f, 0f));
            TimelineEvents seen = TimelineEvents.None;
            for (int i = 1; i <= 60; i++)
            {
                TimelineEvents events = time.Drive(runner, Rig.Course, Tick);
                Assert.That((events & seen) == 0, Is.True, "an event comes once");
                seen |= events;
                float now = i * Tick;
                Assert.That(time.Holding, Is.EqualTo(now < 0.08f));
                Assert.That(time.Hud01 <= 0f, Is.EqualTo(now >= 0.2f - 1e-4f));
                Assert.That((seen & TimelineEvents.PanelDue) != 0, Is.EqualTo(now >= 0.6f - 1e-4f));
                Assert.That(time.ButtonsLive, Is.EqualTo(now >= 1f - 1e-4f));
                if (now >= 0.4f)
                {
                    Assert.That(time.Colours, Is.EqualTo(0.6f).Within(1e-3f));
                    Assert.That(time.Camera01, Is.EqualTo(1f).Within(1e-3f));
                }
            }

            Assert.That(runner.State.U, Is.GreaterThan(1.5f), "thrown away from the boot");
            Assert.That(runner.State.Feet.Y, Is.EqualTo(0f).Within(1e-3f));
        }

        /// <summary>The arrival: cut, drop, hidden, hop, control at 0.75 s and never later than 0.85 s, the shake afterwards.</summary>
        [Test]
        public void ArrivalKeepsItsTimes()
        {
            var rules = new RunRules(Rig.Course);
            RunnerMotion tavi = Rig.Runner(2, default);
            V3 spawn = Rig.Course.ToWorld(AreaId.Hall, 24f, 0f);
            rules.Arrive(spawn, 0f, false);
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Arrival));
            float control = 0f, done = 0f, cut = 0f;
            for (int i = 1; i < 120; i++)
            {
                rules.Tick(tavi.State, HitCause.None, Tick);
                rules.Drive(tavi, Tick);
                cut = (rules.TimelineEvents & TimelineEvents.Cut) != 0 ? i * Tick : cut;
                control = (rules.TimelineEvents & TimelineEvents.ControlBack) != 0 ? i * Tick : control;
                done = (rules.TimelineEvents & TimelineEvents.Done) != 0 ? i * Tick : done;
                if (i * Tick > 0.31f && i * Tick < 0.44f)
                {
                    Assert.That(rules.Arrival.Hidden, Is.True);
                    Assert.That(tavi.State.Feet.X, Is.EqualTo(-2f).Within(1e-3f), "the drift lies to the left of the spawn key");
                }

                if (control > 0f && done <= 0f)
                {
                    tavi.Tick(Rig.Push(), Tick);
                }
            }

            Assert.That(cut, Is.EqualTo(0.12f).Within(Tick));
            Assert.That(control, Is.EqualTo(0.75f).Within(1e-3f));
            Assert.That(done, Is.EqualTo(1.35f).Within(1e-3f));
            Assert.That(tavi.State.Feet.Z, Is.GreaterThan(26f), "Tavi runs while the snow is shaken off");
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Zone).Or.EqualTo(RunPhase.Hall));
            rules.Arrive(spawn, 0f, true);
            for (int i = 1; i <= 8; i++)
            {
                rules.Tick(tavi.State, HitCause.None, Tick);
                rules.Drive(tavi, Tick);
            }

            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Hall), "with Less motion control returns at 0.12 s");
            Assert.That(tavi.State.Feet.X, Is.EqualTo(0f).Within(1e-4f));
        }

        /// <summary>Behind Gate 1 there is no way back into the hall, and behind the arch and the Go gate none into the zone before.</summary>
        [Test]
        public void NoWayBack()
        {
            var rules = new RunRules(Rig.Course);
            rules.OpenHall();
            RunnerMotion tavi = Rig.Runner(2, Rig.Course.ToWorld(AreaId.Zone1, 3f, 0f));
            rules.Tick(tavi.State, HitCause.None, Tick);
            Assert.That(BackTo(tavi, rules), Is.EqualTo(31f).Within(0.01f));
            tavi.Place(Rig.Course.ToWorld(AreaId.Plaza1, 3f, 0f), 0f);
            Assert.That(BackTo(tavi, rules), Is.EqualTo(211.2f).Within(0.01f));
            tavi.Place(Rig.Course.ToWorld(AreaId.Zone2, 1f, 0f), 0f);
            Assert.That(BackTo(tavi, rules), Is.EqualTo(233.2f).Within(0.01f));
        }

        private static float BackTo(RunnerMotion tavi, RunRules rules)
        {
            for (int i = 0; i < 120; i++)
            {
                rules.Drive(tavi, Tick);
                tavi.Tick(Rig.Push(180f), Tick);
            }

            return tavi.State.Feet.Z;
        }

        private static RunnerState At(AreaId area, float m, float u)
        {
            return new RunnerState { Area = area, M = m, U = u, Feet = Rig.Course.ToWorld(area, m, u), Grounded = true };
        }

        // The rules in the moment Tavi has crossed the first arch.
        private static RunRules OnPlaza(CourseMap course = null)
        {
            var rules = new RunRules(course ?? Rig.Course);
            rules.OpenHall();
            for (int i = 0; i < 60; i++)
            {
                rules.Tick(At(AreaId.Zone1, 1f + i, 0f), HitCause.None, Tick);
            }

            rules.Tick(At(AreaId.Plaza1, 0.1f, 0f), HitCause.None, Tick);
            Assert.That(rules.Events, Is.EqualTo(RunEvents.ArchCrossed));
            return rules;
        }
    }
}
