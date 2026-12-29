using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The belts of Belt Town: which one helps and when its lamp says so, how they carry a runner, whom the rollers hit, and the way through at
    /// the levels of the design. LEVEL_DESIGN.md 4.6, GDD.md 7.
    /// </summary>
    public sealed class BeltTests
    {
        private const float Tick = Rig.Step;
        private const int Blocks = 4;

        private static AreaData Town => Rig.WholeRoad.Data(AreaId.Zone6);

        private static BeltData Belts => Town.belts;

        /// <summary>The helpers of each period as the design has them, over and over. Block 1 never changes and its lamps never warn.</summary>
        /// <param name="block">Number of the block from 1.</param>
        /// <param name="helpers">Lane that helps in each period.</param>
        [TestCase(1, new[] { 2, 2, 2, 2, 2, 2, 2, 2 })]
        [TestCase(2, new[] { 2, 1, 2, 3, 2, 1, 2, 3 })]
        [TestCase(3, new[] { 1, 3, 2, 3, 1, 3, 2, 3 })]
        [TestCase(4, new[] { 1, 2, 1, 3, 1, 2, 1, 3 })]
        public void TheHelpersKeepTheirOrder(int block, int[] helpers)
        {
            foreach (int cycles in new[] { 0, 1, 1000 })
            {
                for (int i = 0; i < helpers.Length; i++)
                {
                    double from = (cycles * 24.0) + (i * 3.0);
                    int next = helpers[(i + 1) % helpers.Length];
                    foreach (double since in new[] { 0.0, 1.0, 2.0, 3.0 - (1.0 / 60.0) })
                    {
                        BeltPhase phase = BeltClock.PhaseOf(Belts, from + since, block - 1);
                        string where = "block " + block + " period " + i + " at " + since + " after " + cycles + " rounds";
                        Assert.That(phase.Helps, Is.EqualTo(helpers[i]), where);
                        Assert.That(phase.Next, Is.EqualTo(next), where);
                        Assert.That(phase.ChangesIn, Is.EqualTo((float)(3.0 - since)).Within(1e-3f), where);
                        Assert.That(phase.Warns, Is.EqualTo(next != helpers[i] && since > 2.2), where);
                    }
                }
            }
        }

        /// <summary>The lamp of the next helper warns from the step that lies 0.8 s before the change, not one earlier.</summary>
        [Test]
        public void TheLampWarnsToTheStep()
        {
            const double Step = 1.0 / 60.0;
            Assert.That(BeltClock.PhaseOf(Belts, 2.2, 1).Warns, Is.True);
            Assert.That(BeltClock.PhaseOf(Belts, 2.2 - Step, 1).Warns, Is.False);
            Assert.That(BeltClock.PhaseOf(Belts, 3.0, 1).Warns, Is.False);
        }

        /// <summary>
        /// The clock stands until Tavi is on a belt for the first time, whichever it is: not on the apron, not above the roller, not in the air
        /// over a belt. From then on it goes on in the rests too.
        /// </summary>
        [Test]
        public void TheClockBeginsOnTheFirstBelt()
        {
            foreach (int lane in new[] { 1, 2, 3 })
            {
                RunnerMotion tavi = At(22, 1f, BeltClock.MiddleOf(lane, 12f, 3), out BeltClock clock);
                var pilot = new BeltPilot(Rig.WholeRoad, clock) { Keeps = lane };
                bool first = true;
                for (int i = 0; i < 600 && tavi.State.Area == AreaId.Zone6 && tavi.State.M < 60f; i++)
                {
                    clock.Tick(tavi.State, Tick);
                    bool onBelt = tavi.State.Grounded && tavi.State.M > 9.6f;
                    Assert.That(clock.Started, Is.EqualTo(onBelt || !first), "lane " + lane + " m " + tavi.State.M);
                    first &= !onBelt;
                    tavi.Tick(pilot.Next(tavi.State, SpeedLadder.TopSpeed(22)), Tick);
                }

                Assert.That(first, Is.False);
                Assert.That(clock.Time, Is.GreaterThan(1.0));
            }
        }

        /// <summary>
        /// Over the ground a runner of level 22 makes 19.7 m/s on the belt that helps and 3.7 m/s on another one; at level 12, the lowest for
        /// this zone, 0.2 m/s are left. His own speed, and with it the rhythm of his steps, is the same everywhere.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="lane">Lane of block 1; lane 2 helps.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="speed">Metres per second over the ground.</param>
        [TestCase(22, 2, false, 19.7f)]
        [TestCase(22, 1, false, 3.7f)]
        [TestCase(22, 3, false, 3.7f)]
        [TestCase(12, 2, false, 16.2f)]
        [TestCase(12, 1, false, 0.2f)]
        [TestCase(12, 3, true, 2.2f)]
        [TestCase(22, 2, true, 18.5f)]
        public void ABeltCarriesHim(int level, int lane, bool calm, float speed)
        {
            RunnerMotion tavi = At(level, 20f, BeltClock.MiddleOf(lane, 12f, 3), out BeltClock clock, calm);
            for (int i = 0; i < 30; i++)
            {
                tavi.Tick(Rig.Push(), Tick);
            }

            float from = tavi.State.M;
            for (int i = 0; i < 60; i++)
            {
                tavi.Tick(Rig.Push(), Tick);
            }

            Assert.That(tavi.State.M - from, Is.EqualTo(speed).Within(0.02f));
            Assert.That(tavi.State.Velocity.Z, Is.EqualTo(SpeedLadder.TopSpeed(level)).Within(1e-3f));
            Assert.That(clock.Hits(tavi.State), Is.False);
        }

        /// <summary>In a jump he keeps the speed of the belt that he left, over another belt and over a rest too, and loses it as he lands.</summary>
        [Test]
        public void AJumpKeepsTheSpeedOfItsBelt()
        {
            float top = SpeedLadder.TopSpeed(22);
            RunnerMotion tavi = At(22, 30f, 0f, out _);
            while (tavi.State.M < 43f)
            {
                tavi.Tick(Rig.Push(), Tick);
            }

            tavi.Tick(Rig.Push(0f, true, true), Tick);
            while (!tavi.State.Grounded)
            {
                float before = tavi.State.M;
                tavi.Tick(Rig.Push(0f, false, true), Tick);
                Assert.That((tavi.State.M - before) / Tick, Is.EqualTo(top + 6f).Within(0.05f), "m " + tavi.State.M);
            }

            float landed = tavi.State.M;
            Assert.That(landed, Is.GreaterThan(57f), "in the rest");
            tavi.Tick(Rig.Push(), Tick);
            Assert.That((tavi.State.M - landed) / Tick, Is.EqualTo(top).Within(0.05f));
        }

        /// <summary>
        /// Whoever does not jump is hit by the roller of every block, in every lane and at every level. A short hop and a full jump whose
        /// middle lies over it carry him across, from the lowest level of the zone to the highest there is.
        /// </summary>
        [Test]
        public void ARollerHitsWhoeverDoesNotJump()
        {
            foreach (int level in new[] { 12, 22, 40, 52 })
            {
                float top = SpeedLadder.TopSpeed(level);
                for (int block = 0; block < Blocks; block++)
                {
                    for (int lane = 1; lane <= 3; lane++)
                    {
                        foreach (float seconds in new[] { 0f, 0.48f, 0.8f })
                        {
                            // The run-up fits into the rest before the block.
                            float roller = Belts.blocks[block].m + 0.8f;
                            float takesOff = roller - Math.Min(4f, seconds * 0.5f * top);
                            RunnerMotion tavi = At(level, roller - 8f, BeltClock.MiddleOf(lane, 12f, 3), out BeltClock clock);
                            bool hit = false;
                            bool jumped = seconds == 0f;
                            for (int i = 0; i < 180 && tavi.State.M < roller + 2f; i++)
                            {
                                bool now = !jumped && tavi.State.M >= takesOff;
                                jumped |= now;
                                tavi.Tick(Rig.Push(0f, now, seconds > 0.5f), Tick);
                                hit |= clock.Hits(tavi.State);
                            }

                            Assert.That(hit, Is.EqualTo(seconds == 0f), "level " + level + " block " + (block + 1) + " lane " + lane + " jump " + seconds);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// A belt never knocks anybody out, but whoever stands still on one that runs back comes to the roller, which does. On the belt that
        /// helps he comes to the rest and stands there.
        /// </summary>
        [Test]
        public void WhoStandsStillIsCarried()
        {
            // From wherever he starts: a step of the belt is 0.17 m long, and none of them may leave him between the belt and the roller.
            BeltClock clock;
            for (int i = 0; i < 40; i++)
            {
                float from = 30f + (i * 0.0125f);
                RunnerMotion back = At(22, from, 4f, out clock, i % 2 == 1);
                int steps = 0;
                while (!clock.Hits(back.State) && steps < 600)
                {
                    back.Tick(default, Tick);
                    steps++;
                }

                Assert.That(steps * Tick, Is.EqualTo((from - 9.5f) / (10f * clock.Pace)).Within(0.04f), "seconds to the roller from m " + from);
                Assert.That(back.State.M, Is.GreaterThan(9.3f), "he only touches it");
            }

            RunnerMotion on = At(22, 30f, 0f, out clock);
            for (int i = 0; i < 600; i++)
            {
                on.Tick(default, Tick);
                Assert.That(clock.Hits(on.State), Is.False);
            }

            Assert.That(on.State.M, Is.InRange(56f, 56.2f), "in the rest");
        }

        /// <summary>
        /// The clean way of level 22: it finds the lanes 2, 1, 2 and 3, leaves each block a good moment before its helper changes and needs
        /// about 12.6 s. Level 12 gets through too, and so do the levels between and above; nobody is hit.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="u">Where he comes from: from the middle of the road, or from the line between two lanes.</param>
        [TestCase(12, false, 0f)]
        [TestCase(14, false, 0f)]
        [TestCase(17, false, 0f)]
        [TestCase(19, false, 0f)]
        [TestCase(22, false, 0f)]
        [TestCase(22, false, 2f)]
        [TestCase(22, false, -2f)]
        [TestCase(26, false, 0f)]
        [TestCase(31, false, 0f)]
        [TestCase(40, false, 0f)]
        [TestCase(52, false, 0f)]
        [TestCase(12, true, 0f)]
        [TestCase(22, true, 0f)]
        public void TheWayThrough(int level, bool calm, float u)
        {
            float top = SpeedLadder.TopSpeed(level);
            RunnerMotion tavi = At(level, -6f, u, out BeltClock clock, calm);
            while (tavi.State.Area != AreaId.Zone6)
            {
                tavi.Tick(Rig.Push(), Tick);
            }

            var pilot = new BeltPilot(Rig.WholeRoad, clock);
            var road = new BeltRoad(Town);
            var lanes = new List<int>();
            var spare = new List<float>();
            int steps = 0;
            int block = -1;
            int helped = 0;
            int onBelts = 0;
            while (tavi.State.Area == AreaId.Zone6 && steps < 60 * 60)
            {
                clock.Tick(tavi.State, Tick);
                tavi.Tick(pilot.Next(tavi.State, top), Tick);
                steps++;
                RunnerState now = tavi.State;
                Assert.That(clock.Hits(now), Is.False, "level " + level + ": hit at m " + now.M);
                int here = now.Area == AreaId.Zone6 ? BeltClock.BlockAt(Belts, now.M) : -1;
                if (block >= 0 && here < 0)
                {
                    BeltPhase phase = clock.PhaseOf(block);
                    lanes.Add(road.LaneAt(block, now.U));
                    spare.Add(phase.Next == phase.Helps ? float.PositiveInfinity : phase.ChangesIn);
                }

                clock.Ride(now, out _, out float ride);
                onBelts += ride != 0f && now.Grounded ? 1 : 0;
                helped += ride > 0f && now.Grounded ? 1 : 0;
                block = here;
            }

            float seconds = steps * Tick;
            Console.WriteLine("level " + level + (calm ? " calm" : string.Empty) + " from u " + u + ": " + seconds.ToString("0.00") + " s, leaves lanes " + string.Join(" ", lanes)
                + ", before the change " + string.Join(" ", spare.ConvertAll(left => float.IsInfinity(left) ? "never" : left.ToString("0.00"))) + ", helped " + (100 * helped / Math.Max(1, onBelts)) + "% of the time on belts");
            Assert.That(tavi.State.Area, Is.EqualTo(AreaId.Plaza6), "level " + level);
            Assert.That(lanes.Count, Is.EqualTo(Blocks));
            if (level == 22 && !calm)
            {
                Assert.That(lanes, Is.EqualTo(new[] { 2, 1, 2, 3 }));
                Assert.That(seconds, Is.EqualTo(12.6f).Within(0.4f));

                // The design names 0.3 to 0.8 s, to one place behind the point. The first block never changes.
                Assert.That(spare[0], Is.EqualTo(float.PositiveInfinity));
                Assert.That(spare.GetRange(1, Blocks - 1).ConvertAll(left => (float)Math.Round(left, 1)), Is.All.InRange(0.3f, 0.8f));
            }
        }

        /// <summary>The line between two lanes, 2 m beside the middle, belongs to the lane on its right, in every block.</summary>
        /// <param name="u">Metres from the middle.</param>
        /// <param name="lane">The lane there.</param>
        [TestCase(2.001f, 1)]
        [TestCase(2f, 2)]
        [TestCase(1.999f, 2)]
        [TestCase(-1.999f, 2)]
        [TestCase(-2f, 3)]
        [TestCase(-2.001f, 3)]
        public void TheLineBetweenTwoLanes(float u, int lane)
        {
            var road = new BeltRoad(Town);
            for (int block = 0; block < Blocks; block++)
            {
                Assert.That(road.LaneAt(block, u), Is.EqualTo(lane), "block " + (block + 1));
            }
        }

        /// <summary>
        /// The belts go on in the picture by the way that they carry a runner, through every change and with both paces: the key under a runner
        /// who stands still stays under him.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ThePictureGoesWithHim(bool calm)
        {
            for (int lane = 1; lane <= 3; lane++)
            {
                RunnerMotion tavi = At(22, 90f, BeltClock.MiddleOf(lane, 12f, 3), out BeltClock clock, calm);
                double way = clock.WayOf(1, lane);
                float from = tavi.State.M;
                while (tavi.State.M > 67f && tavi.State.M < 111f)
                {
                    clock.Tick(tavi.State, Tick);
                    tavi.Tick(default, Tick);
                    Assert.That(tavi.State.M - from, Is.EqualTo((float)(clock.WayOf(1, lane) - way)).Within(0.02f), "lane " + lane + " m " + tavi.State.M);
                }

                Assert.That(clock.Started, Is.True);
                clock.Restart();
                Assert.That(clock.WayOf(1, lane), Is.Zero);
            }
        }

        /// <summary>Whoever keeps one lane at level 40 gets through by his own speed alone, whatever the belts do.</summary>
        [Test]
        public void AStrongRunnerNeedsNoLamp()
        {
            for (int lane = 1; lane <= 3; lane++)
            {
                RunnerMotion tavi = At(40, 0.01f, BeltClock.MiddleOf(lane, 12f, 3), out BeltClock clock);
                var pilot = new BeltPilot(Rig.WholeRoad, clock) { Keeps = lane };
                int steps = 0;
                while (tavi.State.Area == AreaId.Zone6 && steps < 60 * 60)
                {
                    clock.Tick(tavi.State, Tick);
                    tavi.Tick(pilot.Next(tavi.State, SpeedLadder.TopSpeed(40)), Tick);
                    steps++;
                    Assert.That(clock.Hits(tavi.State), Is.False, "lane " + lane + " m " + tavi.State.M);
                }

                Assert.That(tavi.State.Area, Is.EqualTo(AreaId.Plaza6), "lane " + lane);
                Assert.That(steps * Tick, Is.LessThan(23f), "the time of the zone in GDD.md");
            }
        }

        /// <summary>
        /// The roller throws him straight back over the lip into the rest or onto the apron before it: whoever runs into it, and whoever a belt
        /// has carried back onto it from the other side. He makes no jump in the first step, slides nowhere to the side and does not fall.
        /// </summary>
        /// <param name="block">Number of the block.</param>
        /// <param name="aside">Where he is hit, metres from the middle of the slot.</param>
        /// <param name="u">Metres to the left of the middle.</param>
        /// <param name="yaw">Where he looks, in degrees.</param>
        [TestCase(1, -0.65f, 0f, 0f)]
        [TestCase(1, 0.69f, 4f, 0f)]
        [TestCase(2, -0.4f, -5f, 60f)]
        [TestCase(2, 0.69f, 2f, 90f)]
        [TestCase(3, 0f, 0f, 180f)]
        [TestCase(4, 0.6f, 5.6f, -45f)]
        public void HeIsThrownBackOverTheLip(int block, float aside, float u, float yaw)
        {
            GameLoop game = InTown(22, false, false);
            float slot = Belts.blocks[block - 1].m;
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone6, slot + 0.8f + aside, u), yaw);
            game.Tick(default, false);
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.KnockOut));
            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Roller));
            Assert.That(game.Rules.KnockOut.Falling, Is.False);
            float last = game.Tavi.State.M;
            for (int i = 0; i < 90; i++)
            {
                game.Tick(default, false);
                RunnerState state = game.Tavi.State;
                Assert.That(last - state.M, Is.InRange(-1e-3f, 0.2f), "step " + i);
                Assert.That(state.U, Is.EqualTo(u).Within(1e-3f), "step " + i);
                Assert.That(state.Mode, Is.EqualTo(RunnerMode.KnockedOut));
                last = state.M;
            }

            Assert.That(last, Is.EqualTo(slot - 2f).Within(1e-2f), "2 m before the slot");
            Assert.That(game.Tavi.State.Feet.Y, Is.EqualTo(game.Course.RoadY(game.Tavi.State.Feet.Z)).Within(1e-3f), "on the ground");
        }

        /// <summary>The belts go on while he is knocked out and under the panel, and carry him nowhere.</summary>
        [Test]
        public void TheBeltsGoOnWhileHeIsOut()
        {
            GameLoop game = InTown(22, false, false);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone6, 30f, 4f), 0f);
            while (game.Rules.Phase == RunPhase.Zone && game.Time < 10.0)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Roller), "carried back to it");
            double time = game.Belts.Time;
            for (int i = 0; i < 300; i++)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(game.Belts.Time - time, Is.EqualTo(5.0).Within(1e-3));
            Assert.That(game.Tavi.State.M, Is.EqualTo(6f).Within(1e-2f));
        }

        /// <summary>
        /// The free return of the Safety bar leads onto the apron before block 1. The belts are as he found them first and begin to change when
        /// he stands on one again; the time of the zone goes on meanwhile. A second hit ends the run.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="still">With Less motion.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void TheFreeReturnLeadsBeforeTheFirstBlock(bool calm, bool still)
        {
            GameLoop game = InTown(22, calm, true, still);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone6, 125f, 4f), 0f);
            while (game.Rules.Phase != RunPhase.KnockOut && game.Time < 10.0)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Roller));
            float time = game.Rules.ZoneTime;
            int steps = 0;
            while ((game.Rules.Events & RunEvents.FreeReturn) == 0 && steps < 600)
            {
                game.Tick(default, false);
                steps++;
            }

            Assert.That(game.Belts.Started, Is.False, "from the cut on");
            Assert.That(game.Belts.Time, Is.EqualTo(0.0));
            Assert.That(game.Belts.WayOf(1, 1), Is.EqualTo(0.0));
            while (!game.Belts.Started && steps < 900)
            {
                bool hop = game.Tavi.State.Grounded && game.Tavi.State.M > 5f;
                game.Tick(new RunnerInput { MoveZ = 1f, JumpPressed = hop, JumpHeld = true }, false);
                Assert.That(game.Rules.Phase, Is.Not.EqualTo(RunPhase.Result), "step " + steps);
                steps++;
            }

            Assert.That(game.Tavi.State.M, Is.InRange(9.6f, 20f), "on the first belts");
            Assert.That(game.Rules.ZoneTime - time, Is.EqualTo(steps * Tick).Within(0.05f), "the way back costs its time");
            Assert.That(game.Belts.Pace, Is.EqualTo(calm ? DangerClock.CalmPace : 1f));
            Assert.That(game.Rules.Safety, Is.EqualTo(2));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone6, 64.5f, 0f), 0f);
            game.Tick(default, false);
            Assert.That(game.Rules.Events & RunEvents.RunEnded, Is.EqualTo(RunEvents.RunEnded), "the second hit ends the run");
        }

        /// <summary>
        /// The same class runs the belts of the last zone with other data: two blocks of other lengths behind each other, the first of them
        /// without a change. They carry, throw back and come round as those of Belt Town do.
        /// </summary>
        [Test]
        public void OtherDataMakeTheBeltsOfTheLastZone()
        {
            AreaData last = AreaReader.AllAreas().Find(area => area.id == "zone9");
            last.belts = new BeltData
            {
                forward = 6f, back = 10f, period = 3f, warn = 0.8f, slot = 1.6f, roller = 0.6f,
                blocks = new[] { new BeltBlockData { m = 206f, length = 44f, order = new[] { 2 } }, new BeltBlockData { m = 256f, length = 40f, order = new[] { 3, 2 } } }
            };
            var clock = new BeltClock(last, Rig.WholeRoad);
            Assert.That(clock.Zone, Is.EqualTo(9));
            for (int block = 0; block < last.belts.blocks.Length; block++)
            {
                BeltBlockData data = last.belts.blocks[block];
                var road = new BeltRoad(last);
                for (int lane = 1; lane <= road.LanesOf(block); lane++)
                {
                    float u = road.MiddleOf(block, lane);
                    Assert.That(road.LaneAt(block, u), Is.EqualTo(lane));
                    RunnerMotion runner = Rig.Runner(40, Rig.WholeRoad.ToWorld(AreaId.Zone9, data.m + 20f, u), 0f, Rig.WholeRoad);
                    clock.Restart();
                    clock.Ride(runner.State, out _, out float speed);
                    Assert.That(speed, Is.EqualTo(lane == data.order[0] ? last.belts.forward : -last.belts.back), "block " + block + " lane " + lane);
                    runner.Place(Rig.WholeRoad.ToWorld(AreaId.Zone9, data.m + 0.8f, u), 0f);
                    Assert.That(clock.Hits(runner.State), Is.True);
                    Assert.That(BeltClock.ThrowsBack(last.belts, runner.State.M), Is.EqualTo(2.8f).Within(1e-3f));
                }

                Assert.That(road.BlockUnder(data.m + 0.8f), Is.EqualTo(-1), "the slot");
                Assert.That(road.BlockUnder(data.m + data.length - 0.1f), Is.EqualTo(block));
                Assert.That(road.BlockUnder(data.m + data.length + 0.1f), Is.EqualTo(-1), "behind it");
            }
        }

        private static GameLoop InTown(int level, bool calm, bool safety, bool still = false)
        {
            var progress = new ProgressData { level = level, crew = 0, calmDangers = calm, safetyBar = safety, lessMotion = still, medals = GearTable.HeadStartFee(6) };
            for (int zone = 0; zone < 5; zone++)
            {
                progress.zones[zone].cleared = true;
            }

            var game = new GameLoop(progress);
            Assert.That(game.StartAt(6), Is.True);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone6, 2f, 0f), 0f);
            game.Tick(default, false);
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Zone));
            return game;
        }

        private static RunnerMotion At(int level, float m, float u, out BeltClock clock, bool calm = false)
        {
            clock = new BeltClock(Town, Rig.WholeRoad) { Calm = calm };
            clock.Restart();
            RunnerMotion runner = Rig.Runner(level, Rig.WholeRoad.ToWorld(AreaId.Zone6, m, u), 0f, Rig.WholeRoad);
            runner.Bodies = new DangerClock[] { clock };
            return runner;
        }
    }
}
