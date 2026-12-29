using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The bolsters of Swing Yard: their clock, whom they sweep off and to which side, and the way through at the levels of the design; and the
    /// same clock with the bolsters of zone 9. LEVEL_DESIGN.md 4.8 and 4.9, GDD.md 7.
    /// </summary>
    public sealed class SwingClockTests
    {
        private const float Tick = GameLoop.Step;
        private const int Groups = 6;

        // Seconds from one crossing to the next, of a crossing, and between two.
        private const double Beat = 2.1, Blocked = 0.6, Open = 1.5;

        // The first group opens then, and each one a little later than the one before it.
        private const double First = 0.5, Lag = 0.1;

        private static CourseMap _late;

        private static AreaData Yard => Rig.WholeRoad.Data(AreaId.Zone8);

        private static SwingData Swing => Yard.swing;

        // The road with the bolsters of beat 4 on zone 9: two swept stretches under one swing.
        private static CourseMap Late
        {
            get
            {
                if (_late == null)
                {
                    List<AreaData> areas = AreaReader.AllAreas();
                    areas.Find(area => area.id == "plaza").go.shutFrom = 0;
                    areas.Find(area => area.id == "zone9").swing = BeatFour();

                    // Without the beacons, before which the bolsters would wait for him: BeaconTests.
                    areas.Find(area => area.id == "zone9").beacons = null;
                    _late = new CourseMap(areas);
                }

                return _late;
            }
        }

        /// <summary>
        /// Each group is open for 1.5 s and blocked for 0.6 s, a tenth of a second later than the one before it. A moment before and a moment
        /// behind each change tell the same. After a thousand swings nothing has moved.
        /// </summary>
        /// <param name="since">Seconds since the group opened.</param>
        /// <param name="blocked">Whether it is blocked from that moment on.</param>
        /// <param name="warns">Whether it warns from that moment on.</param>
        /// <param name="ends">Seconds until that way opens or closes.</param>
        [TestCase(0.0, false, false, 1.5f)]
        [TestCase(0.6, false, true, 0.9f)]
        [TestCase(1.5, true, false, 0.6f)]
        [TestCase(2.1, false, false, 1.5f)]
        public void TheGroupsKeepTheirTimes(double since, bool blocked, bool warns, float ends)
        {
            Assert.That(SwingClock.BlockedSeconds(Swing), Is.EqualTo(Blocked).Within(1e-9));
            Assert.That(SwingClock.OpenSeconds(Swing), Is.EqualTo(Open).Within(1e-9));
            foreach (int beats in new[] { 0, 1, 2000 })
            {
                for (int group = 0; group < Groups; group++)
                {
                    double time = (beats * Beat) + First + (Lag * group) + since;
                    string where = "group " + group + " after " + beats + " crossings";
                    SwingPhase phase = SwingClock.PhaseOf(Swing, time, group);
                    Assert.That(phase.Blocked, Is.EqualTo(blocked), where);
                    Assert.That(phase.Warns, Is.EqualTo(warns), where);
                    Assert.That(blocked ? phase.OpensIn : phase.ClosesIn, Is.EqualTo(ends).Within(1e-3f), where);
                    Assert.That(blocked ? phase.ClosesIn : phase.OpensIn, Is.EqualTo(0f), where);
                    Assert.That(phase.OpenFor, Is.EqualTo(blocked ? 0f : (float)(since % Beat)).Within(1e-3f), where);
                    SwingPhase before = SwingClock.PhaseOf(Swing, time - 0.001, group);
                    Assert.That(before.Blocked, Is.EqualTo(!blocked && !warns), where + ", a moment before");
                    Assert.That(before.Warns, Is.EqualTo(blocked), where + ", a moment before");
                    SwingPhase behind = SwingClock.PhaseOf(Swing, time + 0.001, group);
                    Assert.That(behind.Blocked, Is.EqualTo(blocked), where + ", a moment behind");
                }
            }
        }

        /// <summary>
        /// The bolsters swing as the design says: 9.56 m to each side, 1.2 m over the road in the middle and 5.9 m at the ends, 14.3 m/s as they
        /// cross, the first time to the right. Speed and turn belong to the place, and the way is blocked just while they are over it.
        /// </summary>
        [Test]
        public void TheBolstersSwingAsDesigned()
        {
            const double Small = 1e-4;
            for (int group = 0; group < Groups; group++)
            {
                double middle = First + (Lag * group) - (Blocked * 0.5);
                SwingPhase first = SwingClock.PhaseOf(Swing, middle, group);
                Assert.That(first.U, Is.EqualTo(0f).Within(1e-3f));
                Assert.That(first.Height, Is.EqualTo(1.2f).Within(1e-3f));
                Assert.That(first.Speed, Is.EqualTo(-14.3f).Within(0.01f), "to the right");
                Assert.That(SwingClock.PhaseOf(Swing, middle + Beat, group).Speed, Is.EqualTo(14.3f).Within(0.01f), "and back");
                SwingPhase end = SwingClock.PhaseOf(Swing, middle + (Beat * 0.5), group);
                Assert.That(end.U, Is.EqualTo(-9.56f).Within(0.01f));
                Assert.That(end.Angle, Is.EqualTo(-52.8f).Within(0.01f));
                Assert.That(end.Height, Is.EqualTo(5.94f).Within(0.01f));
                Assert.That(end.Speed, Is.EqualTo(0f).Within(1e-3f));
                for (int i = 0; i < 4200; i++)
                {
                    double time = 0.0005 + (i * 0.001);
                    SwingPhase phase = SwingClock.PhaseOf(Swing, time, group);
                    SwingPhase next = SwingClock.PhaseOf(Swing, time + Small, group);
                    string where = "group " + group + " at " + time;
                    Assert.That(phase.U, Is.EqualTo(12.0 * Math.Sin(phase.Angle * Math.PI / 180.0)).Within(1e-3), where);
                    Assert.That((next.U - phase.U) / Small, Is.EqualTo(phase.Speed).Within(0.05), where);
                    Assert.That((next.Angle - phase.Angle) / Small, Is.EqualTo(phase.Turn).Within(0.3), where);
                    Assert.That(phase.Blocked, Is.EqualTo(Math.Abs(phase.U) < Swing.half), where + ", at u " + phase.U);
                }
            }
        }

        /// <summary>
        /// A bolster hits whom its pad touches and nobody else, told by another way of measuring: many points in the runner against the roll. No
        /// pad touches anybody on the deck while the way is open.
        /// </summary>
        [Test]
        public void ThePadHitsWhomItTouches()
        {
            var random = new Random(8);
            int hits = 0, open = 0;
            for (int i = 0; i < 20000; i++)
            {
                int group = random.Next(0, Groups);
                SwingGroupData data = Swing.groups[group];
                double time = random.NextDouble() * 60.0;
                float m = data.from + ((float)random.NextDouble() * (data.to - data.from - 0.01f));
                float u = ((float)random.NextDouble() * 6f) - 3f;
                float feet = i % 2 == 0 ? 0f : (float)random.NextDouble() * 3f;
                RunnerState state = At(m, u, feet);
                SwingClock clock = ClockAt(time);
                SwingPhase phase = clock.PhaseOf(group);
                float near = Distance(data, phase, m, u, feet);
                if (Math.Abs(near) < 0.01f)
                {
                    continue;
                }

                bool hit = clock.Hits(state);
                Assert.That(hit, Is.EqualTo(near < 0f), "m " + m + " u " + u + " feet " + feet + " time " + time + ": " + near);
                Assert.That(hit && !phase.Blocked, Is.False);
                hits += hit ? 1 : 0;
                open += phase.Blocked ? 0 : 1;
            }

            Assert.That(hits, Is.GreaterThan(500));
            Assert.That(open, Is.GreaterThan(5000));
        }

        /// <summary>Nobody finds a place under a group on which he may stand: not between two bolsters and not at an edge. Every crossing takes him.</summary>
        [Test]
        public void NoPlaceInAGroupIsSafe()
        {
            for (int group = 0; group < Groups; group++)
            {
                SwingGroupData data = Swing.groups[group];
                SwingClock clock = ClockAt(First + (Lag * group) + 0.01);
                var places = new List<RunnerState>();
                for (float m = data.from; m < data.to; m += 0.25f)
                {
                    for (float u = -3f; u <= 3f; u += 0.5f)
                    {
                        places.Add(At(m, u));
                    }
                }

                var last = new int[places.Count];
                for (int crossing = 1; crossing <= 4; crossing++)
                {
                    for (int i = 0; i < 126; i++)
                    {
                        clock.Tick(places[0], Tick);
                        for (int place = 0; place < places.Count; place++)
                        {
                            last[place] = clock.Hits(places[place]) ? crossing : last[place];
                        }
                    }

                    int missed = Array.FindIndex(last, value => value != crossing);
                    Assert.That(missed, Is.EqualTo(-1), "group " + group + " crossing " + crossing + (missed < 0 ? string.Empty : ", m " + places[missed].M + " u " + places[missed].U));
                }
            }
        }

        /// <summary>It sweeps off who runs, jumps or turns in the Spin Ring, and nobody who is out already, falls, or is led back.</summary>
        /// <param name="mode">What moves him.</param>
        /// <param name="hit">Whether the pad gets him.</param>
        [TestCase(RunnerMode.Run, true)]
        [TestCase(RunnerMode.Air, true)]
        [TestCase(RunnerMode.Ring, true)]
        [TestCase(RunnerMode.Fallen, false)]
        [TestCase(RunnerMode.KnockedOut, false)]
        [TestCase(RunnerMode.Scripted, false)]
        public void WhoIsOutAlreadyIsLeftAlone(RunnerMode mode, bool hit)
        {
            RunnerState state = At(97f, 0f);
            state.Mode = mode;
            Assert.That(ClockAt(First + (Lag * 2) - (Blocked * 0.5)).Hits(state), Is.EqualTo(hit));
        }

        /// <summary>In a rest, on an apron and on the open deck behind the two bolsters of the first group nobody is ever hit, on the ground or in the air.</summary>
        [Test]
        public void TheRestsAreSafe()
        {
            var random = new Random(8);
            int asked = 0;
            for (int i = 0; i < 20000; i++)
            {
                float m = i % 4 == 0 ? Swing.groups[i / 4 % Groups].from - 0.001f : i % 4 == 1 ? Swing.groups[i / 4 % Groups].to : (float)random.NextDouble() * 239.9f;
                if (SwingClock.GroupAt(Swing, m) >= 0)
                {
                    continue;
                }

                asked++;
                RunnerState state = At(m, ((float)random.NextDouble() * 10f) - 5f, i % 3 == 0 ? (float)random.NextDouble() * 2f : 0f);
                Assert.That(ClockAt(random.NextDouble() * 60.0).Hits(state), Is.False, "m " + m + " u " + state.U);
            }

            Assert.That(asked, Is.GreaterThan(10000));
            Assert.That(SwingClock.GroupAt(Swing, 26f), Is.EqualTo(-1), "12 m of open deck behind the first two");
            Assert.That(Rig.WholeRoad.IsOpen(AreaId.Zone8, 26f), Is.True);
        }

        /// <summary>
        /// A jump is no way out: the top of a pad is as high as a full jump on the spot. Only who is at his highest in the very step in which the
        /// pad is below him clears it; every other jump under a bolster ends at it.
        /// </summary>
        [Test]
        public void AJumpIsNoWayOut()
        {
            const int Group = 2;
            int cleared = 0;
            for (int wait = 0; wait < 126; wait++)
            {
                CourseMap course = Rig.WholeRoad;
                SwingClock clock = ClockAt(First + (Lag * Group) + 0.01);
                RunnerMotion runner = Rig.Runner(36, course.ToWorld(AreaId.Zone8, 97f, 0f), 0f, course);
                bool hit = false;
                for (int i = 0; i < 126 && !hit; i++)
                {
                    clock.Tick(runner.State, Tick);
                    runner.Tick(new RunnerInput { JumpPressed = i == wait, JumpHeld = i >= wait }, Tick);
                    hit = clock.Hits(runner.State);
                }

                cleared += hit ? 0 : 1;
            }

            Assert.That(cleared, Is.LessThanOrEqualTo(2), "of 126 moments to take off");
        }

        /// <summary>
        /// He is swept off to the side to which the bolster goes, wherever it has caught him. All holds for 0.08 s, then he flies over the edge
        /// above the deck, clear of the walls, and falls beside it. At 0.6 s the cloud has him and the panel comes.
        /// </summary>
        /// <param name="m">Metres along the zone.</param>
        /// <param name="u">Metres to the left of the middle.</param>
        /// <param name="toTheLeft">Whether it is a crossing to the left.</param>
        [TestCase(11f, 0f, false)]
        [TestCase(11f, 0f, true)]
        [TestCase(57f, 2.9f, false)]
        [TestCase(57f, 2.9f, true)]
        [TestCase(100f, -2.9f, false)]
        [TestCase(100f, -2.9f, true)]
        [TestCase(48.05f, 1.5f, true)]
        [TestCase(48.05f, -1.5f, false)]
        [TestCase(48.05f, 2.5f, true)]
        [TestCase(191.95f, 1.5f, false)]
        [TestCase(231.95f, -1.5f, true)]
        public void HeIsSweptToTheSideToWhichItGoes(float m, float u, bool toTheLeft)
        {
            GameLoop game = InYard(36, false);
            int group = SwingClock.GroupAt(Swing, m);
            Until(game, () => !game.Swing.PhaseOf(group).Blocked && game.Swing.PhaseOf(group).U > 0f == !toTheLeft);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, m, u), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            KnockOutTimeline shown = game.Rules.KnockOut;
            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Swing));
            Assert.That(shown.Swept && shown.Falling && shown.Holding, Is.True);
            Assert.That(game.Swing.PhaseOf(group).Speed > 0f, Is.EqualTo(toTheLeft));
            Assert.That(game.Rules.Payout, Is.EqualTo(0));
            float side = toTheLeft ? 1f : -1f;
            float deck = game.Course.ToWorld(AreaId.Zone8, m, 0f).Y;
            RunnerState last = game.Tavi.State;
            float tumbles = -1f, gone = -1f, panel = -1f;
            for (int step = 1; step <= 40; step++)
            {
                game.Tick(default, false);
                RunnerState state = game.Tavi.State;
                string where = "step " + step + " at u " + state.U + " and " + (state.Feet.Y - deck);
                TimelineEvents events = game.Rules.TimelineEvents;
                tumbles = (events & TimelineEvents.Tumble) != 0 ? step * Tick : tumbles;
                gone = (events & TimelineEvents.Poof) != 0 ? step * Tick : gone;
                panel = (game.Rules.Events & RunEvents.PanelDue) != 0 ? step * Tick : panel;
                float moved = (state.U - last.U) * side;
                Assert.That(moved, (step + 1) * Tick < KnockOutTimeline.Hold ? Is.EqualTo(0f).Within(1e-4f) : Is.InRange(-1e-4f, 0.5f), where);
                Assert.That(state.Feet.Y >= deck - 1e-3f || state.U * side >= 3f, Is.True, where + ": into the deck");
                float x = state.Feet.X, z = state.Feet.Z, vx = 0f, vz = 0f;
                game.Course.PushOut(ref x, ref z, ref vx, ref vz, state.Feet.Y, CourseMap.RunnerRadius);
                Assert.That(Math.Abs(x - state.Feet.X) + Math.Abs(z - state.Feet.Z), Is.LessThan(0.1f), where + ": into a wall");
                last = state;
            }

            Assert.That(tumbles, Is.EqualTo(KnockOutTimeline.Hold).Within(1.5f * Tick));
            Assert.That(gone, Is.EqualTo(KnockOutTimeline.Panel).Within(1.5f * Tick));
            Assert.That(panel, Is.EqualTo(KnockOutTimeline.Panel).Within(1.5f * Tick));
            Assert.That(last.U * side, Is.GreaterThan(3f + CourseMap.RunnerRadius), "beside the deck");
            Assert.That(last.Feet.Y, Is.LessThan(deck - 1f), "below it");
            Assert.That(Math.Abs(last.M - m), Is.LessThan(1.3f));
        }

        /// <summary>
        /// A group has open edges: whoever steps off falls, and the fall ends the run as in the zones before. A bolster that flies past him then
        /// has nothing to do with it. In a rest and on an apron walls hold him.
        /// </summary>
        /// <param name="m">Metres along the zone.</param>
        /// <param name="open">Whether the deck is open there.</param>
        [TestCase(4f, false)]
        [TestCase(26f, true)]
        [TestCase(40f, false)]
        [TestCase(60f, true)]
        [TestCase(120f, false)]
        [TestCase(210f, true)]
        [TestCase(236f, false)]
        public void WhoStepsOffFalls(float m, bool open)
        {
            foreach (float side in new[] { 90f, -90f })
            {
                GameLoop game = InYard(36, false);
                int group = SwingClock.GroupAt(Swing, m);
                Until(game, () => group < 0 || game.Swing.PhaseOf(group).OpenFor > 0f);
                game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, m, 0f), side);
                for (int i = 0; i < 60 && game.Rules.Phase == RunPhase.Zone; i++)
                {
                    game.Tick(Rig.Push(side), false);
                }

                Assert.That(game.Rules.Phase, Is.EqualTo(open ? RunPhase.KnockOut : RunPhase.Zone), "m " + m + " to " + side);
                Assert.That(game.Rules.Cause, Is.EqualTo(open ? HitCause.Fall : HitCause.None));
                Assert.That(game.Rules.KnockOut.Swept, Is.False);
            }
        }

        /// <summary>
        /// The free return of the Safety bar leads to the apron before the first group. The bolsters swing on as if nothing had happened: the crew
        /// runs under them meanwhile. A second hit ends the run.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="still">With Less motion.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void TheFreeReturnLeadsBeforeTheFirstGroup(bool calm, bool still)
        {
            GameLoop game = InYard(36, calm, true, still);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, 137f, 1f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            Assert.That(game.Rules.Returns, Is.True);
            double time = game.Swing.Time;
            double from = game.Time;
            Until(game, () => (game.Rules.Events & RunEvents.FreeReturn) != 0);
            Assert.That(game.Swing.Time - time, Is.EqualTo((game.Time - from) * (calm ? DangerClock.CalmPace : 1f)).Within(1e-3), "it swings on");
            Assert.That(game.Danger.SwingTime, Is.EqualTo(game.Swing.Time), "for everybody");
            Until(game, () => game.Rules.Phase == RunPhase.Zone);
            RunnerState back = game.Tavi.State;
            Assert.That(back.Area, Is.EqualTo(AreaId.Zone8));
            Assert.That(back.M, Is.EqualTo(RunRules.HeadStartM).Within(0.02f));
            Assert.That(back.U, Is.EqualTo(0f).Within(0.02f));
            for (int i = 0; i < 600; i++)
            {
                game.Tick(default, false);
                Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Zone), "he may stand there");
            }

            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, 137f, 1f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            Assert.That(game.Rules.Events & RunEvents.RunEnded, Is.EqualTo(RunEvents.RunEnded), "the second hit ends the run");
        }

        /// <summary>The bolsters swing from the start of the run on and go on while he is knocked out: they are a machine and wait for nobody.</summary>
        [Test]
        public void TheBolstersWaitForNobody()
        {
            GameLoop game = InYard(36, false);
            Assert.That(game.Swing.Time, Is.EqualTo(0.0));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Plaza7, 5f, 0f), 0f);
            for (int i = 0; i < 60; i++)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Swing.Time, Is.EqualTo(1.0).Within(1e-4), "he is on the plaza before them");
            Assert.That(game.Danger.SwingTime, Is.EqualTo(game.Swing.Time));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, 11f, 0f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            double time = game.Swing.Time;
            for (int i = 0; i < 300; i++)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(game.Swing.Time - time, Is.EqualTo(5.0).Within(1e-3));
        }

        /// <summary>With calm dangers all of it takes a quarter longer: 1.875 s open and 0.75 s blocked, and the bolsters fly slower.</summary>
        [Test]
        public void CalmDangersSwingSlower()
        {
            foreach (bool calm in new[] { false, true })
            {
                var clock = new SwingClock(Yard, Rig.WholeRoad) { Calm = calm };
                clock.Restart();
                RunnerState far = At(4f, 0f);
                int open = 0, blocked = 0;
                for (int i = 0; i < 60 * 105; i++)
                {
                    clock.Tick(far, Tick);
                    open += clock.PhaseOf(3).Blocked ? 0 : 1;
                    blocked += clock.PhaseOf(3).Blocked ? 1 : 0;
                }

                double pace = calm ? 0.8 : 1.0;
                Assert.That(clock.Time, Is.EqualTo(105.0 * pace).Within(1e-3));
                Assert.That(open / (double)(open + blocked), Is.EqualTo(Open / Beat).Within(0.01));
                DangerView view = default;
                clock.Fill(ref view);
                Assert.That(DangerClock.PaceOf(view), Is.EqualTo((float)pace).Within(1e-6f));
                Assert.That(view.SwingTime, Is.EqualTo(clock.Time));
            }
        }

        /// <summary>
        /// Whoever switches calm dangers on the way gets them at the gate, where he sees all groups swing: none of them leaps, they only go on
        /// slower.
        /// </summary>
        /// <param name="calm">Whether they are switched on, or off.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void CalmDangersAtTheGateMoveNothing(bool calm)
        {
            GameLoop game = InYard(36, !calm, zone: 7);
            float go = game.Course.Data(AreaId.Plaza7).go.lineM;
            foreach ((AreaId area, float m) in new[] { (AreaId.Plaza7, 0.5f), (AreaId.Plaza7, go + 0.1f) })
            {
                game.Tavi.Place(game.Course.ToWorld(area, m, 0f), 0f);
                Until(game, () => game.Swing.Time > (m < go ? 1.0 : 3.2));
            }

            game.Progress.calmDangers = calm;
            var before = new float[Groups];
            for (int group = 0; group < Groups; group++)
            {
                before[group] = game.Swing.PhaseOf(group).U;
            }

            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, 0.1f, 0f), 0f);
            game.Tick(default, false);
            Assert.That(game.Rules.Events & RunEvents.ZoneEntered, Is.EqualTo(RunEvents.ZoneEntered));
            Assert.That(game.Swing.Pace, Is.EqualTo(calm ? DangerClock.CalmPace : 1f), "the new pace");
            Assert.That(DangerClock.PaceOf(game.Danger), Is.EqualTo(game.Swing.Pace), "for everybody");
            Assert.That(game.Danger.SwingTime, Is.EqualTo(game.Swing.Time));
            for (int group = 0; group < Groups; group++)
            {
                Assert.That(game.Swing.PhaseOf(group).U, Is.EqualTo(before[group]).Within(14.4f * Tick), "group " + group);
            }
        }

        /// <summary>
        /// The warning tells of the pad that comes to him next, 0.9 s before nobody gets through his group and for longer before a pad touches
        /// him, on the side from which it comes. It ends as the way opens. With calm dangers it is a quarter longer.
        /// </summary>
        /// <param name="m">Metres along the zone.</param>
        /// <param name="group">The group that is meant.</param>
        /// <param name="pad">Metres along the zone to the middle of the pad.</param>
        [TestCase(4f, 0, 11f)]
        [TestCase(9f, 0, 11f)]
        [TestCase(18f, 0, 17f)]
        [TestCase(33f, 1, 51f)]
        [TestCase(59f, 1, 57f)]
        [TestCase(71.9f, 1, 69f)]
        [TestCase(220f, 5, 217f)]
        public void TheWarningComesInTime(float m, int group, float pad)
        {
            foreach (bool calm in new[] { false, true })
            {
                var clock = new SwingClock(Yard, Rig.WholeRoad) { Calm = calm };
                clock.Restart();
                RunnerState tavi = At(m, 0f);
                bool blocked = true, whole = false;
                int crossings = 0;
                float side = 0f, warned = 0f;
                for (int i = 0; i < 60 * 12; i++)
                {
                    clock.Tick(tavi, Tick);
                    SwingPhase phase = clock.PhaseOf(group);
                    bool threat = clock.TryThreat(tavi, out V3 at);
                    Assert.That(threat, Is.EqualTo(phase.Warns || phase.Blocked), "at " + clock.Time);
                    if (threat)
                    {
                        V3 road = Rig.WholeRoad.ToWorld(AreaId.Zone8, pad, phase.U);
                        Assert.That(Math.Abs(at.X - road.X) + Math.Abs(at.Z - road.Z), Is.LessThan(1e-3f), "it is the nearest pad");
                        Assert.That(at.Y - road.Y, Is.EqualTo(phase.Height - (Swing.thick * 0.5f)).Within(1e-3f), "its lower edge");
                        side = warned == 0f ? Math.Sign(phase.U) : side;
                        if (whole && phase.Blocked && !blocked)
                        {
                            crossings++;
                            Assert.That(warned, Is.EqualTo(0.9f / clock.Pace).Within(1.5f * Tick), "seconds of warning");
                            Assert.That(Math.Sign(phase.U), Is.EqualTo(side), "it comes from the side that was told");
                            Assert.That(clock.Hits(tavi), Is.False, "and has not touched him yet");
                        }
                    }

                    whole |= !threat;
                    warned = threat ? warned + Tick : 0f;
                    blocked = phase.Blocked;
                }

                Assert.That(crossings, Is.EqualTo(calm ? 4 : 5));
            }
        }

        /// <summary>Nothing warns where no bolster comes to him: far before a group, behind the last one, in another zone, and who is out already.</summary>
        [Test]
        public void NobodyIsWarnedWithoutADanger()
        {
            RunnerState falls = At(57f, 0f), lies = At(57f, 0f), returns = At(57f, 0f), elsewhere = At(57f, 0f);
            falls.Mode = RunnerMode.Fallen;
            lies.Mode = RunnerMode.KnockedOut;
            returns.Mode = RunnerMode.Scripted;
            elsewhere.Area = AreaId.Plaza7;
            for (double time = 0.0; time < 4.2; time += 0.05)
            {
                SwingClock clock = ClockAt(time);
                foreach (RunnerState state in new[] { At(24f, 0f), At(48f - SwingClock.ThreatWithin - 0.1f, 0f), At(232.1f, 0f), falls, lies, returns, elsewhere })
                {
                    Assert.That(clock.TryThreat(state, out _), Is.False, state.Area + " m " + state.M + " " + state.Mode + " at " + time);
                }
            }
        }

        /// <summary>
        /// At level 36 he runs through with a wait of a twentieth of a second before each group. At level 29, the floor, he needs all but a
        /// hundredth of a second of each opening and waits for the next one in every rest. Nobody is hit, and all come through at the first try.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="seconds">Seconds from the apron to the arch.</param>
        [TestCase(36, false, 13.2f)]
        [TestCase(29, false, 24f)]
        [TestCase(52, false, 12.85f)]
        [TestCase(36, true, 16.1f)]
        [TestCase(29, true, 16.4f)]
        public void TheWayThroughHasTheTimesOfTheDesign(int level, bool calm, float seconds)
        {
            GameLoop game = InYard(level, calm);
            float time = Through(game, level, true, out float[] waits, out float least);
            Console.WriteLine("level " + level + " calm " + calm + ": " + time.ToString("0.00") + " s, slower than top speed before the groups by " +
                              string.Join(" ", waits.Select(wait => wait.ToString("0.00"))) + " s, least time to spare " + (least * 1000f).ToString("0") + " ms");
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza8), "he ends at m " + game.Tavi.State.M + ", " + game.Rules.Cause);
            Assert.That(least, Is.GreaterThan(-0.016f), "he is out before the way closes");
            Assert.That(time, Is.EqualTo(seconds).Within(0.1f));
        }

        /// <summary>The player of the build, who plays the captures and the measures on a phone, gets through as well, from whatever moment on.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(29)]
        [TestCase(36)]
        [TestCase(52)]
        public void TheAutomaticPlayerGetsThrough(int level)
        {
            float least = float.MaxValue, most = 0f;
            for (int start = 0; start < 42; start++)
            {
                GameLoop game = InYard(level, false);
                for (int i = 0; i < start * 3; i++)
                {
                    game.Tick(default, false);
                }

                var pilot = new RunPilot(game.Course, new DangerClock[] { game.Swing }, () => level);
                pilot.Begin();
                while (game.Tavi.State.Area != AreaId.Plaza8 && game.Time < 60.0)
                {
                    game.Tick(pilot.Next(game.Tavi.State, default, Tick), false);
                    Assert.That(game.Rules.Phase, Is.Not.EqualTo(RunPhase.KnockOut), "start " + start + ": hit at m " + game.Tavi.State.M);
                }

                Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza8), "start " + start + ": he ends at m " + game.Tavi.State.M);
                float time = game.Rules.ZoneTimes[7] - (start * 3 * Tick);
                least = Math.Min(least, time);
                most = Math.Max(most, time);
            }

            Console.WriteLine("level " + level + " from 42 moments of a beat: " + least.ToString("0.00") + " to " + most.ToString("0.00") + " s");
            Assert.That(most - least, Is.LessThan(Beat + 0.2), "a late start costs one beat at the most");
        }

        /// <summary>
        /// Level 29 crosses 24 m in the 1.5 s for which a group is open, and level 28 does not, as tools/check_zones.py counts. That is a limit
        /// of the lamps: the pads themselves come to the middle of the road 0.2 s later.
        /// </summary>
        [Test]
        public void LevelTwentyNineIsTheFloor()
        {
            Assert.That(24f / SpeedLadder.TopSpeed(36), Is.LessThanOrEqualTo(1.5f));
            Assert.That(24f / SpeedLadder.TopSpeed(29), Is.LessThanOrEqualTo(1.5f));
            Assert.That(24f / SpeedLadder.TopSpeed(28), Is.GreaterThan(1.5f));
            Assert.That(SpeedLadder.FloorLevel(8), Is.EqualTo(29));
            for (int i = 1; i < Groups; i++)
            {
                Assert.That(Swing.groups[i].to - Swing.groups[i].from, Is.EqualTo(24f));
            }
        }

        /// <summary>
        /// What the pads themselves leave open is more than the lamps say. At level 28 the pilot goes at the first moment and is out a little
        /// after the way has closed, but before a pad comes. At top speed on the middle of the road level 29 has half a second for the right
        /// moment; far below the floor there is none.
        /// </summary>
        [Test]
        public void ThePadsLeaveMoreTimeThanTheLamps()
        {
            GameLoop game = InYard(28, false);
            float time = Through(game, 28, true, out _, out float least);
            Console.WriteLine("level 28: " + time.ToString("0.00") + " s, he is out " + (-least * 1000f).ToString("0") + " ms after a way has closed");
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza8));
            Assert.That(least, Is.InRange(-0.045f, -0.018f));
            int lowest = 0;
            for (int level = 29; level > 0 && Moments(level) > 0; level--)
            {
                lowest = level;
            }

            Console.WriteLine("moments of 126 at which one gets through a group: level 36 " + Moments(36) + ", 29 " + Moments(29) + ", 28 " + Moments(28) + "; lowest level " + lowest);
            Assert.That(Moments(29) * Tick, Is.InRange(0.3f, 0.5f));
            Assert.That(lowest, Is.InRange(18, 21));
        }

        /// <summary>
        /// The same clock with the bolsters of zone 9: two swept stretches under one swing. They open together, 1.5 s of every 2.1 s, and hit
        /// there and nowhere else. A runner who goes into the first as it opens finds the second open for long enough at the levels of the design.
        /// </summary>
        [Test]
        public void TheBolstersOfZoneNineSwingAsOne()
        {
            SwingData swing = Late.Data(AreaId.Zone9).swing;
            for (int i = 0; i < 420; i++)
            {
                SwingPhase one = SwingClock.PhaseOf(swing, i * 0.01, 0);
                SwingPhase two = SwingClock.PhaseOf(swing, i * 0.01, 1);
                Assert.That(two.U, Is.EqualTo(one.U));
                Assert.That(two.Blocked, Is.EqualTo(one.Blocked));
            }

            foreach (int level in new[] { 44, 40 })
            {
                float speed = SpeedLadder.TopSpeed(level);
                float lag = Math.Abs((44f / speed) - 2.1f);
                Assert.That((12f / speed) + lag, Is.LessThanOrEqualTo(1.5f), "level " + level);
            }

            var clock = new SwingClock(Late.Data(AreaId.Zone9), Late);
            Assert.That(clock.Zone, Is.EqualTo(9));
            for (int i = 0; i < 252; i++)
            {
                RunnerState far = On(Late, AreaId.Zone9, 345f, 0f);
                clock.Tick(far, Tick);
                Assert.That(clock.Hits(far), Is.False, "between the two");
                Assert.That(clock.Hits(On(Late, AreaId.Zone9, 313.9f, 0f)) || clock.Hits(On(Late, AreaId.Zone9, 326f, 0f)), Is.False);
                Assert.That(clock.Hits(On(Late, AreaId.Zone9, 317f, 0f)), Is.EqualTo(clock.Hits(On(Late, AreaId.Zone9, 367f, 0f))));
                Assert.That(clock.Hits(On(Late, AreaId.Zone8, 317f, 0f)), Is.False, "another zone");
            }

            int hits = 0;
            for (int i = 0; i < 252; i++)
            {
                clock.Tick(default, Tick);
                hits += clock.Hits(On(Late, AreaId.Zone9, 361f, 0f)) ? 1 : 0;
            }

            Assert.That(hits, Is.InRange(16, 24), "two crossings of a sixth of a second");
        }

        /// <summary>The pilot takes both swept stretches of zone 9 at the levels of the design, from whatever moment on.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(40)]
        [TestCase(44)]
        public void ThePilotGetsThroughZoneNine(int level)
        {
            SwingData swing = Late.Data(AreaId.Zone9).swing;
            for (int start = 0; start < 42; start++)
            {
                var clock = new SwingClock(Late.Data(AreaId.Zone9), Late);
                clock.Tick(default, start * 0.05f);
                RunnerMotion runner = Rig.Runner(level, Late.ToWorld(AreaId.Zone9, 302f, Late.CentreU(AreaId.Zone9, 302f)), 0f, Late);
                var pilot = new SwingPilot(swing, clock);
                pilot.Begin();
                for (int i = 0; i < 60 * 12 && runner.State.M < 371f; i++)
                {
                    clock.Tick(runner.State, Tick);
                    runner.Tick(pilot.Next(runner.State, SpeedLadder.TopSpeed(level)), Tick);
                    Assert.That(clock.Hits(runner.State), Is.False, "start " + start + ": hit at m " + runner.State.M);
                }

                Assert.That(runner.State.M, Is.GreaterThanOrEqualTo(371f), "start " + start);
            }
        }

        /// <summary>
        /// Two zones with bolsters share one view: it tells the time of the first from the start on, and that of the later one from the plaza
        /// before it on.
        /// </summary>
        [Test]
        public void AViewTellsTheTimeOfTheNextBolsters()
        {
            var first = new SwingClock(Late.Data(AreaId.Zone8), Late);
            var second = new SwingClock(Late.Data(AreaId.Zone9), Late);
            DangerView view = default;
            foreach ((AreaId area, bool late) in new[] { (AreaId.Hall, false), (AreaId.Plaza7, false), (AreaId.Zone8, false), (AreaId.Plaza8, true), (AreaId.Zone9, true) })
            {
                first.Tick(new RunnerState { Area = area }, 1f);
                second.Tick(new RunnerState { Area = area }, 0.5f);
                first.Fill(ref view);
                second.Fill(ref view);
                Assert.That(view.SwingTime, Is.EqualTo(late ? second.Time : first.Time), area.ToString());
            }
        }

        /// <summary>A step of the clock, a look at every group and a question for a hit cost no memory.</summary>
        [Test]
        public void AStepCostsNoMemory()
        {
            SwingClock clock = ClockAt(0.0);
            var places = new RunnerState[24];
            for (int i = 0; i < places.Length; i++)
            {
                places[i] = At(i * 10f, 0f);
            }

            int hits = Steps(clock, places);
            long before = GC.GetTotalMemory(true);
            for (int round = 0; round < 10; round++)
            {
                hits += Steps(clock, places);
            }

            Assert.That(GC.GetTotalMemory(false) - before, Is.LessThan(64 * 1024), "6000 steps");
            Assert.That(hits, Is.GreaterThan(0));
        }

        // At how many moments of a beat a runner at top speed on the middle of the road gets through the second group.
        private static int Moments(int level)
        {
            int through = 0;
            float speed = SpeedLadder.TopSpeed(level);
            for (int start = 0; start < 126; start++)
            {
                SwingClock clock = ClockAt(start * (double)Tick);
                bool hit = false;
                for (float m = 46f; m < 74f && !hit; m += speed * Tick)
                {
                    clock.Tick(At(m, 0f), Tick);
                    hit = clock.Hits(At(m, 0f));
                }

                through += hit ? 0 : 1;
            }

            return through;
        }

        private static int Steps(SwingClock clock, RunnerState[] places)
        {
            int hits = 0;
            DangerView view = default;
            for (int i = 0; i < 600; i++)
            {
                clock.Tick(places[0], Tick);
                clock.Fill(ref view);
                for (int group = 0; group < Groups; group++)
                {
                    hits += SwingClock.PhaseOf(Swing, view.SwingTime, group).U > 100f ? 1 : 0;
                }

                foreach (RunnerState place in places)
                {
                    hits += clock.Hits(place) && clock.CauseOf(place).Y > -100f ? 1 : 0;
                }
            }

            return hits;
        }

        // Runs from the apron to the arch with the pilot. For each group it tells by how many seconds he comes to it later than at top speed, and
        // over all the least time from his way out until the group closes.
        private static float Through(GameLoop game, int level, bool honest, out float[] waits, out float least)
        {
            float top = SpeedLadder.TopSpeed(level);
            var pilot = new SwingPilot(Swing, game.Swing);
            waits = new float[Groups];
            least = float.MaxValue;
            int last = -1;
            double since = game.Time;
            float from = game.Tavi.State.M;
            while (game.Tavi.State.Area != AreaId.Plaza8 && game.Time < 60.0 && game.Rules.Phase == RunPhase.Zone)
            {
                game.Tick(pilot.Next(game.Tavi.State, top), false);
                float m = game.Tavi.State.M;
                int now = game.Tavi.State.Area == AreaId.Zone8 ? SwingClock.GroupAt(Swing, m) : -1;
                if (now >= 0 && last < 0)
                {
                    waits[now] = (float)(game.Time - since) - ((m - from) / top);
                    Assert.That(game.Swing.PhaseOf(now).Blocked, Is.EqualTo(false).Or.EqualTo(!honest), "he goes in as it is open, group " + now);
                }
                else if (now < 0 && last >= 0)
                {
                    SwingPhase phase = game.Swing.PhaseOf(last);
                    least = Math.Min(least, (phase.Blocked ? phase.OpensIn - (float)Blocked : phase.ClosesIn) / game.Swing.Pace);
                    since = game.Time;
                    from = m;
                }

                last = now;
            }

            return game.Rules.ZoneTimes[7];
        }

        // Metres from the runner to the nearest pad, less than 0 where they touch: 201 points on his axis, each with his radius.
        private static float Distance(SwingGroupData group, in SwingPhase phase, float m, float u, float feet)
        {
            float near = float.MaxValue;
            for (int i = 0; i <= 200; i++)
            {
                float height = feet + 0.4f + (i * (1.9f - 0.8f) / 200f);
                float beside = Math.Max(0f, (float)Math.Sqrt(((u - phase.U) * (u - phase.U)) + ((height - phase.Height) * (height - phase.Height))) - 0.8f);
                foreach (float middle in group.bolsters)
                {
                    float along = Math.Max(0f, Math.Abs(m - middle) - 2.65f);
                    near = Math.Min(near, (float)Math.Sqrt((beside * beside) + (along * along)) - 0.4f);
                }
            }

            return near;
        }

        // Beat 4 of LEVEL_DESIGN.md 4.9.
        private static SwingData BeatFour()
        {
            return new SwingData
            {
                period = 4.2f,
                arm = 12f,
                pivot = 13.2f,
                degrees = 52.8f,
                length = 5.3f,
                thick = 1.6f,
                half = 4.15f,
                first = 0.5f,
                lag = 0f,
                warn = 0.9f,
                groups = new[]
                {
                    new SwingGroupData { from = 314f, to = 326f, bolsters = new[] { 317f, 323f } },
                    new SwingGroupData { from = 358f, to = 370f, bolsters = new[] { 361f, 367f } }
                }
            };
        }

        private static int Until(GameLoop game, Func<bool> done)
        {
            for (int i = 1; i < 60 * 20; i++)
            {
                game.Tick(default, false);
                if (done())
                {
                    return i;
                }
            }

            Assert.Fail("it never came to that");
            return 0;
        }

        private static GameLoop InYard(int level, bool calm, bool safety = false, bool still = false, int zone = 8)
        {
            var progress = new ProgressData { level = level, crew = 2, calmDangers = calm, safetyBar = safety, lessMotion = still, medals = GearTable.HeadStartFee(8) };
            for (int i = 0; i < 7; i++)
            {
                progress.zones[i].cleared = true;
            }

            var game = new GameLoop(progress, Rig.WholeRoad);
            Assert.That(game.StartAt(zone), Is.True);
            return game;
        }

        // A clock so many seconds after its start.
        private static SwingClock ClockAt(double seconds)
        {
            var clock = new SwingClock(Yard, Rig.WholeRoad);
            clock.Tick(At(1f, 0f), (float)seconds);
            return clock;
        }

        private static RunnerState At(float m, float u, float feet = 0f)
        {
            RunnerState state = On(Rig.WholeRoad, AreaId.Zone8, m, u);
            state.Feet = new V3(state.Feet.X, state.Feet.Y + feet, state.Feet.Z);
            state.Grounded = feet <= 0f;
            state.Mode = feet > 0f ? RunnerMode.Air : RunnerMode.Run;
            return state;
        }

        private static RunnerState On(CourseMap course, AreaId area, float m, float u)
        {
            return new RunnerState { Area = area, M = m, U = u, Feet = course.ToWorld(area, m, u), Grounded = true, Mode = RunnerMode.Run };
        }
    }
}
