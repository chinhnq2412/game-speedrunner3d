using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Runners on the road of zones 4 to 9, without any danger: gates, walls, bends and climbs. Then the rules of a run over nine zones.</summary>
    public sealed class LongRunTests
    {
        private const float Tick = Rig.Step;

        // Seconds that a runner who follows the centre line looks ahead.
        private const float LooksAhead = 0.15f;

        /// <summary>
        /// Whoever follows the centre line runs from the gate of zone 4 through every zone and plaza to the end of zone 9. He never falls and
        /// loses no speed, but for the ramp of zone 9. The camera keeps the height of his feet.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(12)]
        [TestCase(29)]
        [TestCase(52)]
        public void TheCentreLineLeadsToTheEnd(int level)
        {
            CourseMap road = Rig.WholeRoad;
            RunnerMotion runner = Rig.Runner(level, road.ToWorld(AreaId.Zone4, 0.1f, 0f), 0f, road);
            var camera = new CameraRules();
            camera.Snap(runner.State);
            float top = SpeedLadder.TopSpeed(level);
            float slowest = top;
            float aside = 0f;
            int ticks = 0;
            for (; !(runner.State.Area == AreaId.Zone9 && runner.State.M > 559f) && ticks < 60 * 400; ticks++)
            {
                runner.Tick(AlongTheLine(road, runner.State), Tick);
                RunnerState now = runner.State;
                string where = now.Area + " m " + now.M;
                Assert.That(now.Grounded, Is.True, where);
                Assert.That(now.Feet.Y, Is.EqualTo(road.ToWorld(now.Area, now.M, now.U).Y).Within(2e-3f), where);
                aside = Math.Max(aside, Math.Abs(now.U - road.CentreU(now.Area, now.M)));
                bool ramp = now.Area == AreaId.Zone9 && now.M > 7f && now.M < 94f;
                slowest = ticks < 60 || ramp ? slowest : Math.Min(slowest, Rig.SpeedOf(runner));
                camera.Tick(now, default, Tick);
                Assert.That(camera.Ground, Is.EqualTo(now.Feet.Y).Within(1e-3f), where);
                Assert.That(camera.Height, Is.EqualTo(now.Feet.Y).Within(1f), where);
            }

            Assert.That(runner.State.Area, Is.EqualTo(AreaId.Zone9));
            Assert.That(slowest, Is.GreaterThan(0.93f * top), "in a bend he turns by 46 degrees");
            Assert.That(aside, Is.LessThan(0.8f), "he cuts the corners of the line a little");
            TestContext.WriteLine("level " + level + ": " + ticks * Tick + " s from gate 4 to the end, slowest " + slowest / top + " of the top speed, up to " + aside + " m beside the line");
        }

        /// <summary>
        /// Every plaza leads onto the deck behind it: from each place of the gate a runner who only pushes straight on comes onto the deck,
        /// also where the deck is 3 m narrower than the gate reaches. He slides along the round corner and never stands still at it.
        /// </summary>
        /// <param name="zone">Zone behind the gate.</param>
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public void EveryPlaceOfTheGateLeadsOntoTheDeck(int zone)
        {
            CourseMap road = Rig.WholeRoad;
            float longest = 0f;
            foreach (int level in new[] { 0, 12, 29, 52 })
            {
                for (float u = -5.85f; u <= 1.85f; u += 0.11f)
                {
                    RunnerMotion runner = Rig.Runner(level, road.ToWorld(Road.Behind(zone - 1), 12f, u), 0f, road);
                    float ticks = 0f;
                    while (!(runner.State.Area == Road.Zone(zone) && runner.State.M > 3f))
                    {
                        runner.Tick(Rig.Push(), Tick);
                        Assert.That(runner.State.Grounded, Is.True, "level " + level + " from u " + u + " at m " + runner.State.M);
                        Assert.That(++ticks, Is.LessThan(60 * 8), "level " + level + " stands still, from u " + u + " at m " + runner.State.M);
                    }

                    longest = Math.Max(longest, ticks * Tick * SpeedLadder.TopSpeed(level) / 15f);
                }
            }

            TestContext.WriteLine("zone " + zone + ": the slowest way is " + longest + " times as long as the free one");
        }

        /// <summary>Nobody drops beside the deck from the last metres of a plaza, in whatever direction he runs or jumps there.</summary>
        /// <param name="zone">Zone behind the gate.</param>
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public void NobodyDropsBesideTheEntrance(int zone)
        {
            CourseMap road = Rig.WholeRoad;
            AreaId plaza = Road.Behind(zone - 1);
            var random = new Random(zone);
            foreach (int level in new[] { 0, 12, 52 })
            {
                for (int run = 0; run < 120; run++)
                {
                    RunnerMotion runner = Rig.Runner(level, road.ToWorld(plaza, 22.4f, 4.9f * (float)random.NextDouble() - 3.1f), 0f, road);
                    float degrees = 0f;
                    for (int i = 0; i < 240 && runner.State.Area == plaza; i++)
                    {
                        degrees = i % 24 == 0 ? 180f * (float)random.NextDouble() - 90f : degrees;
                        runner.Tick(Rig.Push(degrees, run % 2 == 0 && i % 50 == 10, i % 50 < 40), Tick);
                    }

                    RunnerState now = runner.State;
                    road.TryWidth(Road.Zone(zone), 0f, out _, out float half);
                    Assert.That(now.Mode, Is.Not.EqualTo(RunnerMode.Fallen), "level " + level + " u " + now.U);
                    Assert.That(Math.Abs(now.U), Is.LessThanOrEqualTo(half), "level " + level + " in " + now.Area + " at m " + now.M);
                }
            }
        }

        /// <summary>
        /// The walls hold beside every part that is not open, on the straight, in the bends of the chase and at the corners where the road
        /// gets narrower: whoever runs or jumps against them stays on the road and comes as far as his radius allows.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(5)]
        [TestCase(20)]
        [TestCase(52)]
        public void WallsHoldBesideClosedParts(int level)
        {
            CourseMap road = Rig.WholeRoad;
            int parts = 0;
            for (int zone = 4; zone <= Road.ZoneCount; zone++)
            {
                AreaId area = Road.Zone(zone);
                foreach (PartData part in road.Data(area).parts)
                {
                    if (part.open)
                    {
                        continue;
                    }

                    parts++;
                    float nearest = float.MaxValue;
                    for (float m = part.m[0] + 1f; m < part.m[1]; m += Math.Max(2f, 0.05f * (part.m[1] - part.m[0])))
                    {
                        foreach (float degrees in new[] { -160f, -90f, -60f, -25f, 25f, 60f, 90f, 160f })
                        {
                            nearest = Math.Min(nearest, RoomAtTheWall(road, area, part, level, m, degrees));
                        }
                    }

                    Assert.That(nearest, Is.InRange(CourseMap.RunnerRadius - 1e-3f, CourseMap.RunnerRadius + 0.06f), area + " m " + part.m[0]);
                }
            }

            Assert.That(parts, Is.EqualTo(9 + 1 + 8 + 1 + 7 + 7));
        }

        /// <summary>
        /// A runner who leans against the wall of the chase and pushes straight on slides through all its bends. The walls follow the smooth
        /// line for that: one that jumped with each row would stop him at every second metre.
        /// </summary>
        /// <param name="level">Level.</param>
        /// <param name="side">1 for the left wall, -1 for the right one.</param>
        [TestCase(5, 1)]
        [TestCase(5, -1)]
        [TestCase(40, 1)]
        [TestCase(40, -1)]
        [TestCase(52, 1)]
        [TestCase(52, -1)]
        public void AWallLeadsThroughTheBends(int level, int side)
        {
            CourseMap road = Rig.WholeRoad;
            RunnerMotion runner = Rig.Runner(level, road.ToWorld(AreaId.Zone9, 400f, side * 5.5f), 0f, road);
            int ticks = 0;
            while (runner.State.M < 556f && ticks < 60 * 60)
            {
                runner.Tick(Rig.Push(-side * 20f), Tick);
                Assert.That(runner.State.Grounded, Is.True, "m " + runner.State.M);
                ticks++;
            }

            Assert.That(ticks * Tick, Is.LessThan(1.3f * 156f / SpeedLadder.TopSpeed(level)));
        }

        /// <summary>Beside an open part nothing holds a runner, and in a hole of zone 7 there is no ground: he falls.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="m">Where he stands.</param>
        /// <param name="degrees">Where he runs to.</param>
        [TestCase(4, 45f, 90f)]
        [TestCase(4, 45f, -90f)]
        [TestCase(7, 20f, 90f)]
        [TestCase(7, 200f, -90f)]
        [TestCase(8, 60f, 90f)]
        [TestCase(9, 340f, -90f)]
        public void WhoLeavesAnOpenDeckFalls(int zone, float m, float degrees)
        {
            CourseMap road = Rig.WholeRoad;
            AreaId area = Road.Zone(zone);
            RunnerMotion runner = Rig.Runner(5, road.ToWorld(area, m, road.CentreU(area, m)), 0f, road);
            for (int i = 0; i < 90; i++)
            {
                runner.Tick(Rig.Push(degrees), Tick);
            }

            Assert.That(runner.State.Mode, Is.EqualTo(RunnerMode.Fallen));
            Assert.That(runner.State.Area, Is.EqualTo(area));
        }

        /// <summary>
        /// A climb is no ramp: uphill and downhill a runner makes his full speed on the map with his feet on the ground. A jump there lands
        /// as fully as on the plain, and only as much earlier or later as the ground comes up to him or sinks away.
        /// </summary>
        /// <param name="level">Level.</param>
        [TestCase(0)]
        [TestCase(12)]
        [TestCase(29)]
        [TestCase(52)]
        public void AClimbSlowsNobody(int level)
        {
            CourseMap road = Rig.WholeRoad;
            float top = SpeedLadder.TopSpeed(level);
            float flat = JumpLength(level, AreaId.Zone5, 100f, 0f);
            foreach (float way in new[] { 1f, -1f })
            {
                float yaw = way > 0f ? 0f : 180f;
                foreach (float m in new[] { 150f, 250f, 345f, 387f })
                {
                    RunnerMotion runner = Rig.Runner(level, road.ToWorld(AreaId.Zone9, m, 0f), yaw, road);
                    float from = runner.State.Feet.Y;
                    for (int i = 0; i < 60; i++)
                    {
                        runner.Tick(Rig.Push(yaw), Tick);
                        string where = "m " + runner.State.M;
                        Assert.That(runner.State.Grounded, Is.True, where);
                        Assert.That(runner.State.Feet.Y, Is.EqualTo(road.RoadY(runner.State.Feet.Z)).Within(1e-3f), where);
                        Assert.That(i < 30 ? top : Rig.SpeedOf(runner), Is.EqualTo(top).Within(1e-3f), where);
                    }

                    Assert.That(way * (runner.State.Feet.Y - from), Is.GreaterThan(0.3f), "it is a climb");
                }

                const float rise = 0.08f;
                float share = 1f - way * rise * top / RunnerMotion.MakeNumbers().JumpSpeed;
                Assert.That(JumpLength(level, AreaId.Zone9, 150f, yaw), Is.EqualTo(share * flat).Within(1.1f * top * Tick), "way " + way);
            }
        }

        /// <summary>The Spin Ring unfolds on every plaza and in no zone.</summary>
        [Test]
        public void EveryPlazaHasRoomForTheRing()
        {
            for (AreaId area = AreaId.Zone1; area <= AreaId.Zone9; area++)
            {
                RunnerMotion runner = Rig.Runner(3, Rig.WholeRoad.ToWorld(area, 10f, 0f), 0f, Rig.WholeRoad);
                Assert.That(runner.EnterRing(), Is.EqualTo(Road.IsPlaza(area)), area.ToString());
            }
        }

        /// <summary>
        /// A run goes over nine zones: each arch counts its zone and names its prize, each Go gate opens the next one, and a head start begins
        /// at every zone from 2 to 9 behind its gate, and at the bridge in it.
        /// </summary>
        /// <param name="start">Zone at which the run begins.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(4)]
        [TestCase(7)]
        [TestCase(9)]
        public void ARunGoesOverNineZones(int start)
        {
            CourseMap road = Rig.WholeRoad;
            var rules = new RunRules(road);
            var race = new ArchRace();
            if (start == 1)
            {
                rules.OpenHall();
            }
            else
            {
                V3 at = rules.StartAt(start);
                float back = road.Data(Road.Zone(start)).originZ;
                if (start == 7)
                {
                    // Before the bridge, which would fall away under him: in the gate, and the line of the gate is behind him.
                    back = road.ToWorld(AreaId.Plaza6, road.Data(AreaId.Plaza6).go.lineM, 0f).Z;
                    Assert.That(road.AreaAt(at.Z), Is.EqualTo(AreaId.Plaza6));
                    Assert.That(at.Z, Is.GreaterThan(back + CourseMap.RunnerRadius));
                }
                else
                {
                    Assert.That(road.AreaAt(at.Z), Is.EqualTo(Road.Zone(start)));
                }

                Assert.That(road.TryGround(at.X, at.Z, out _), Is.True);
                Assert.That(rules.BackStopZ, Is.EqualTo(back).Within(1e-3f));
            }

            for (int zone = start; zone <= Road.ZoneCount; zone++)
            {
                rules.Tick(At(road, Road.Zone(zone), 1f, 0f), HitCause.None, Tick);
                Assert.That(rules.Events & RunEvents.ZoneEntered, Is.Not.EqualTo(RunEvents.None), "zone " + zone);
                Assert.That(rules.NextZone, Is.EqualTo(zone));
                Assert.That(rules.Prize, Is.EqualTo(zone == start ? 0 : GearTable.Prize(zone - 1)));
                race.Begin(zone, new[] { 1, 2 });
                Assert.That(race.First(Road.Zone(zone)), Is.EqualTo(ArchRace.Nobody));
                Assert.That(race.Cross(zone, 2), Is.True);
                Assert.That(race.First(Road.Zone(zone)), Is.EqualTo(2));
                Assert.That(race.First(Road.Behind(zone)), Is.EqualTo(ArchRace.Nobody), "a plaza has no race");
                if (zone == Road.ZoneCount)
                {
                    break;
                }

                rules.Tick(At(road, Road.Behind(zone), 1f, 0f), HitCause.None, Tick);
                Assert.That(rules.Events & RunEvents.ArchCrossed, Is.Not.EqualTo(RunEvents.None), "arch " + zone);
                Assert.That(rules.ClearedZone, Is.EqualTo(zone));
                Assert.That(rules.ZoneTimes[zone - 1], Is.GreaterThan(0f));
                Assert.That(rules.GateShut, Is.False);
                rules.Tick(At(road, Road.Behind(zone), 22.5f, 0f), HitCause.None, Tick);
                Assert.That(rules.Events, Is.EqualTo(RunEvents.WentOn));
            }

            Assert.That(rules.ZoneTimes.Count, Is.EqualTo(Road.ZoneCount));
            Assert.That(() => rules.StartAt(10), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        /// <summary>A build that ends at a later plaza ends there in every rule: no way on, no head start behind it, and its prize is paid.</summary>
        [Test]
        public void TheLastGateMayBeAnyGate()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 7;
            var road = new CourseMap(areas);
            var rules = new RunRules(road);
            Assert.That(() => rules.StartAt(8), Throws.TypeOf<ArgumentOutOfRangeException>());
            rules.StartAt(7);
            rules.Tick(At(road, AreaId.Zone7, 1f, 0f), HitCause.None, Tick);
            rules.Tick(At(road, AreaId.Plaza7, 1f, 0f), HitCause.None, Tick);
            Assert.That(rules.GateShut, Is.True);
            Assert.That(rules.NextZone, Is.EqualTo(7));
            rules.Tick(At(road, AreaId.Plaza7, 22.5f, 0f), HitCause.None, Tick);
            Assert.That(rules.Phase, Is.EqualTo(RunPhase.Plaza), "nobody goes through a shut gate");
            for (int i = 0; i < 40 && rules.Phase == RunPhase.Plaza; i++)
            {
                rules.Tick(At(road, AreaId.Plaza7, 7f, 4.5f), HitCause.None, Tick);
            }

            Assert.That(rules.Payout, Is.EqualTo(GearTable.Prize(7)));
        }

        /// <summary>The powder and the return keys belong to zone 1: a fall in a later zone never leads back to an island.</summary>
        /// <param name="zone">The zone.</param>
        [TestCase(4)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public void AFallBehindZone1DoesNotLeadToAnIsland(int zone)
        {
            CourseMap road = Rig.WholeRoad;
            var rules = new RunRules(road);
            rules.StartAt(zone);
            RunnerState fallen = At(road, Road.Zone(zone), 20f, 9f);
            fallen.Mode = RunnerMode.Fallen;
            fallen.Grounded = false;
            fallen.Feet = new V3(fallen.Feet.X, -30f, fallen.Feet.Z);
            for (int i = 0; i < 10; i++)
            {
                rules.Tick(fallen, HitCause.None, Tick);
                Assert.That(rules.Return.Active, Is.False);
                Assert.That(rules.Events & RunEvents.Fell, Is.EqualTo(RunEvents.None));
            }
        }

        // Runs from a place against a wall until he leaves the part, and gives the least room he had beside it, measured across the road.
        private static float RoomAtTheWall(CourseMap road, AreaId area, PartData part, int level, float m, float degrees)
        {
            RunnerMotion runner = Rig.Runner(level, road.ToWorld(area, m, road.CentreU(area, m)), 0f, road);
            float nearest = float.MaxValue;
            for (int i = 0; i < 150; i++)
            {
                runner.Tick(Rig.Push(degrees, i % 60 == 30, i % 60 < 50), Tick);
                RunnerState now = runner.State;
                if (now.Area != area || now.M <= part.m[0] + 0.5f || now.M >= part.m[1] - 0.5f)
                {
                    break;
                }

                float room = 0.5f * part.width - Math.Abs(now.U - road.CentreU(area, now.M));
                nearest = Math.Min(nearest, room);
                string where = area + " m " + now.M + " u " + now.U + ", level " + level + " from m " + m + " to " + degrees;
                Assert.That(now.Mode, Is.Not.EqualTo(RunnerMode.Fallen), where);
                Assert.That(road.TryGround(now.Feet.X, now.Feet.Z, out _), Is.True, where);
            }

            return nearest;
        }

        // Metres on the map from the take-off to the landing at full speed. The whole jump is held.
        private static float JumpLength(int level, AreaId area, float m, float degrees)
        {
            CourseMap road = Rig.WholeRoad;
            RunnerMotion runner = Rig.Runner(level, road.ToWorld(area, m, 0f), degrees, road);
            bool? full = null;
            runner.Landed += whole => full = whole;
            for (int i = 0; i < 60; i++)
            {
                runner.Tick(Rig.Push(degrees), Tick);
            }

            float from = runner.State.Feet.Z;
            runner.Tick(Rig.Push(degrees, true, true), Tick);
            Assert.That(runner.State.Grounded, Is.False);
            for (int i = 0; i < 120 && full == null; i++)
            {
                runner.Tick(Rig.Push(degrees, false, true), Tick);
            }

            Assert.That(full, Is.True, "a full landing");
            Assert.That(runner.State.Feet.Y, Is.EqualTo(road.RoadY(runner.State.Feet.Z)).Within(1e-3f));
            return Math.Abs(runner.State.Feet.Z - from);
        }

        // The stick of somebody who looks a little ahead along the centre line, or a line beside it: further the faster he is, because he needs time to
        // turn.
        internal static RunnerInput AlongTheLine(CourseMap road, in RunnerState now, float beside = 0f)
        {
            float ahead = now.M + 0.5f + LooksAhead * now.Velocity.Z;
            V3 goal = road.ToWorld(now.Area, ahead, road.CentreU(now.Area, ahead) + beside);
            return Rig.Push((float)(Math.Atan2(goal.X - now.Feet.X, goal.Z - now.Feet.Z) * 180.0 / Math.PI));
        }

        private static RunnerState At(CourseMap road, AreaId area, float m, float u)
        {
            return new RunnerState { Area = area, M = m, U = u, Feet = road.ToWorld(area, m, u), Grounded = true, Mode = RunnerMode.Run };
        }
    }
}
