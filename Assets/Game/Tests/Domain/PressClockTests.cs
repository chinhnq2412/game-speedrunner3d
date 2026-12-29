using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The presses of Press Hall: their clock, their shutter, whom they hit and whom they only hold, and the way through at the levels of the
    /// design. LEVEL_DESIGN.md 4.5, GDD.md 7.
    /// </summary>
    public sealed class PressClockTests
    {
        private const float Tick = GameLoop.Step;
        private const float Cycle = 3f;
        private const int Pairs = 6;

        // Milliseconds of a step, for places in the cycle right before and right behind a change.
        private const double Step = 1.0 / 60.0;

        private static AreaData Hall => Rig.Course.Data(AreaId.Zone5);

        private static PressData Press => Hall.press;

        /// <summary>
        /// Each pair opens, shakes, falls and lies at the times of the design, a quarter of a second later than the one before it. A step before
        /// and a step behind each change tell the same. After a thousand cycles nothing has moved.
        /// </summary>
        /// <param name="since">Seconds since the pair opened.</param>
        /// <param name="before">What it does a step earlier.</param>
        /// <param name="then">What it does from that moment on.</param>
        /// <param name="ends">Seconds until that ends.</param>
        [TestCase(0.0, PressStep.Down, PressStep.Open, 1.7f)]
        [TestCase(1.7, PressStep.Open, PressStep.Shake, 0.5f)]
        [TestCase(2.2, PressStep.Shake, PressStep.Drop, 0.2f)]
        [TestCase(2.4, PressStep.Drop, PressStep.Down, 0.6f)]
        [TestCase(3.0, PressStep.Down, PressStep.Open, 1.7f)]
        public void ThePairsKeepTheirTimes(double since, PressStep before, PressStep then, float ends)
        {
            foreach (int cycles in new[] { 0, 1, 1000 })
            {
                for (int pair = 0; pair < Pairs; pair++)
                {
                    double time = (cycles * (double)Cycle) + (0.25 * pair) + since;
                    string where = "pair " + pair + " after " + cycles + " cycles";
                    PressPhase phase = PressClock.PhaseOf(Press, time, pair);
                    Assert.That(phase.Step, Is.EqualTo(then), where);
                    Assert.That(phase.EndsIn, Is.EqualTo(ends).Within(1e-3f), where);
                    Assert.That(phase.OpensIn, Is.EqualTo(then == PressStep.Open || then == PressStep.Shake ? 0f : (float)(Cycle - since)).Within(1e-3f), where);
                    Assert.That(phase.ClosesIn, Is.EqualTo(then == PressStep.Open || then == PressStep.Shake ? (float)(2.2 - (since % Cycle)) : 0f).Within(1e-3f), where);
                    Assert.That(PressClock.PhaseOf(Press, time - Step, pair).Step, Is.EqualTo(before), where + ", a step before");
                    Assert.That(PressClock.PhaseOf(Press, time + Step, pair).Step, Is.EqualTo(then), where + ", a step behind");
                }
            }
        }

        /// <summary>
        /// While a pair is open or shakes, its heads are above a runner in every step. In the drop they come down in every step, and they lie on
        /// the floor until they begin to rise, a moment before the pair opens.
        /// </summary>
        [Test]
        public void TheHeadsAreUpWhileOneMayPass()
        {
            for (int pair = 0; pair < Pairs; pair++)
            {
                float last = PressClock.HeadUp;
                PressStep before = PressStep.Down;
                for (int i = 0; i < 60 * 9; i++)
                {
                    PressPhase phase = PressClock.PhaseOf(Press, i * Step, pair);
                    string where = "pair " + pair + " step " + i;
                    if (phase.Step == PressStep.Open || phase.Step == PressStep.Shake)
                    {
                        Assert.That(phase.Height, Is.InRange(PressClock.Felt, PressClock.HeadUp), where);
                        Assert.That(PressClock.Stops(phase), Is.False, where);
                    }
                    else if (phase.Step == PressStep.Drop)
                    {
                        // The first step may lie anywhere in a drop.
                        last = i > 0 ? last : float.MaxValue;
                        before = i > 0 ? before : PressStep.Drop;
                        Assert.That(phase.Height, before == PressStep.Drop ? Is.LessThan(last) : Is.EqualTo(PressClock.HeadUp), where);
                    }
                    else
                    {
                        Assert.That(PressClock.Stops(phase), Is.True, where);
                        Assert.That(phase.Height, phase.EndsIn > 0.17f ? Is.EqualTo(0f).Within(1e-6f) : Is.LessThan(PressClock.Felt), where);
                    }

                    last = phase.Height;
                    before = phase.Step;
                }
            }
        }

        /// <summary>
        /// He stands before the shutter for one whole cycle from the step in which he crosses the Go line: 3.0 s, and 3.75 s with calm dangers.
        /// Then he runs in. Not even the fastest runner gets through before, and none into a head that is down.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="calm">With calm dangers.</param>
        [TestCase(9, false)]
        [TestCase(16, false)]
        [TestCase(16, true)]
        [TestCase(52, false)]
        [TestCase(52, true)]
        public void TheShutterHoldsHimForOneCycle(int level, bool calm)
        {
            GameLoop game = InHall(level, calm);
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza4), "on the plaza side");
            Assert.That(game.Tavi.State.M, Is.EqualTo(24f - RunRules.BeforeShutterM).Within(1e-3f));
            int steps = 0;
            while (game.Press.Shut)
            {
                game.Tick(Rig.Push(), false);
                steps++;
                Assert.That(game.Tavi.State.Feet.Z, Is.LessThanOrEqualTo(ZOf(-CourseMap.RunnerRadius) + (game.Press.Shut ? 1e-3f : 0.5f)), "step " + steps);
                Assert.That(game.Rules.ZoneTime, Is.EqualTo(0f), "the time of the zone begins behind it");
            }

            // The first of them is the one in which the clock sees him behind the Go line.
            Assert.That(steps, Is.EqualTo((int)Math.Round((calm ? 3.75f : 3f) / Tick) + 1));
            for (int i = 0; i < 30; i++)
            {
                game.Tick(Rig.Push(), false);
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Zone5));
            Assert.That(game.Rules.ZoneTime, Is.GreaterThan(0f));
        }

        /// <summary>
        /// A runner who pushes on without a look is stopped by every head that is down, from the first step of its rest to the last one, and
        /// comes no deeper into it than a step. That holds for the greatest speed there is.
        /// </summary>
        [Test]
        public void AHeadThatIsDownIsAWall()
        {
            for (int pair = 0; pair < Pairs; pair++)
            {
                float from = PressClock.StartOf(Press, pair);
                for (int way = 0; way < 40; way++)
                {
                    PressClock clock = ClockAt(Cycle + (0.25 * pair) + 2.4 + (way * 0.005));
                    RunnerMotion runner = Rig.Runner(60, At(from - 0.45f - (way * 0.02f), 0f).Feet);
                    runner.Bodies = new DangerClock[] { clock };
                    for (int i = 0; i < 20; i++)
                    {
                        clock.Tick(runner.State, Tick);
                        runner.Tick(Rig.Push(), Tick);
                        Assert.That(runner.State.Feet.Z, Is.LessThanOrEqualTo(ZOf(from - CourseMap.RunnerRadius) + 1e-3f), "pair " + pair + " way " + way + " step " + i);
                        Assert.That(clock.Hits(runner.State), Is.False);
                    }
                }
            }
        }

        /// <summary>
        /// At level 16 he runs through without a wait but for the shutter and the moments before each opening: 17.2 s and five times 0.15 s.
        /// More speed does not help, for each pair opens 3.25 s after the one before it. Level 9 needs 3.9 s for that way, so it waits for the
        /// next opening in every rest; it needs all of each opening and gets through with the first try. Nobody is hit.
        /// </summary>
        /// <param name="level">Speed level.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="seconds">Seconds from the shutter to the arch.</param>
        [TestCase(16, false, 17.95f)]
        [TestCase(9, false, 33.35f)]
        [TestCase(36, false, 17.25f)]
        [TestCase(16, true, 22f)]
        [TestCase(9, true, 22.4f)]
        public void TheWayThroughHasTheTimesOfTheDesign(int level, bool calm, float seconds)
        {
            GameLoop game = InHall(level, calm);
            var pilot = new PressPilot(game.Course, game.Press);
            var tries = new int[Pairs];
            float least = float.MaxValue;
            int pair = -1;
            while (game.Tavi.State.Area != AreaId.Plaza5 && game.Time < 60.0)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(level)), false);
                Assert.That(game.Rules.Phase, Is.Not.EqualTo(RunPhase.KnockOut), "level " + level + ": hit at m " + game.Tavi.State.M);
                int now = game.Tavi.State.Area == AreaId.Zone5 ? PressClock.PairAt(Press, game.Tavi.State.M) : -1;
                if (pair >= 0 && now < 0)
                {
                    DangerView danger = default;
                    game.Press.Fill(ref danger);
                    least = Math.Min(least, PressWay.LandsIn(Press, danger, pair));
                }

                tries[Math.Max(0, now)] += now >= 0 && pair < 0 ? 1 : 0;
                pair = now;
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza5));
            float time = game.Rules.ZoneTimes[4];
            Console.WriteLine("level " + level + " calm " + calm + ": " + time.ToString("0.00") + " s from the shutter, least time to spare under a head " + (least * 1000f).ToString("0") + " ms");
            Assert.That(tries, Is.All.EqualTo(1));
            Assert.That(time, Is.EqualTo(seconds).Within(0.1f));
        }

        /// <summary>The player of the build, who plays the captures and the measures on a phone, gets through as well: from the gate, at the first try.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(9)]
        [TestCase(16)]
        [TestCase(52)]
        public void TheAutomaticPlayerGetsThrough(int level)
        {
            GameLoop game = InHall(level, false);
            var pilot = new SpeedRunner.Playtest.RunPilot(game.Course, new DangerClock[] { game.Press }, () => level);
            pilot.Begin();
            while (game.Tavi.State.Area != AreaId.Plaza5 && game.Time < 60.0)
            {
                game.Tick(pilot.Next(game.Tavi.State, default, Tick), false);
                Assert.That(game.Rules.Phase, Is.Not.EqualTo(RunPhase.KnockOut), "hit at m " + game.Tavi.State.M);
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza5), "he ends at m " + game.Tavi.State.M);
        }

        /// <summary>
        /// Level 8 is below the zone: the way through a pair takes longer than the pair is open. Whoever sets off from the shutter at that level
        /// as it opens is caught under the first pair, and at level 9 he gets out.
        /// </summary>
        [Test]
        public void LevelNineIsTheFloor()
        {
            Assert.That(Press.length / SpeedLadder.TopSpeed(9), Is.EqualTo(2.19f).Within(0.01f));
            Assert.That(Press.length / SpeedLadder.TopSpeed(9), Is.LessThan(Press.open + Press.shake));
            Assert.That(Press.length / SpeedLadder.TopSpeed(8), Is.GreaterThan(Press.open + Press.shake));
            Assert.That(SpeedLadder.FloorLevel(5), Is.EqualTo(9));
            foreach (int level in new[] { 8, 9 })
            {
                GameLoop game = InHall(level, false);
                var pilot = new PressPilot(game.Course, game.Press);
                bool under = false;
                while (game.Press.Shut)
                {
                    game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(level)), false);
                }

                for (int i = 0; i < 60 * 4 && game.Rules.Phase != RunPhase.KnockOut && !(under && PressClock.PairAt(Press, game.Tavi.State.M) < 0); i++)
                {
                    game.Tick(Rig.Push(), false);
                    under |= game.Tavi.State.Area == AreaId.Zone5 && PressClock.PairAt(Press, game.Tavi.State.M) >= 0;
                }

                Assert.That(under, Is.True, "level " + level + " runs in");
                Assert.That(game.Rules.Phase == RunPhase.KnockOut, Is.EqualTo(level < 9), "level " + level + " is hit");
            }
        }

        /// <summary>
        /// Whoever stands in a rest is never hit, wherever and whenever, nor is one who stands half a metre before a head or behind it: 10,000
        /// places and times.
        /// </summary>
        [Test]
        public void TheRestsAreSafe()
        {
            var random = new Random(5);
            for (int i = 0; i < 10000; i++)
            {
                int pair = random.Next(0, Pairs);
                float end = PressClock.StartOf(Press, pair) + Press.length;
                float m = i % 4 == 0 ? PressClock.StartOf(Press, pair) - 0.5f : i % 4 == 1 ? end + 0.5f : end + ((float)random.NextDouble() * (Press.every - Press.length));
                m = Math.Min(m, 199.9f);
                m = pair == Pairs - 1 && i % 4 != 0 ? PressClock.StartOf(Press, pair) - 3f : m;
                PressClock clock = ClockAt(random.NextDouble() * 60.0);
                RunnerState state = At(m, ((float)random.NextDouble() * 11f) - 5.5f);
                if (PressClock.PairAt(Press, m) >= 0)
                {
                    continue;
                }

                Assert.That(clock.Hits(state), Is.False, "m " + m);
                float x = state.Feet.X, z = state.Feet.Z, vx = 0f, vz = 0f;
                clock.PushAside(ref x, ref z, ref vx, ref vz, CourseMap.RunnerRadius);
                Assert.That(Math.Abs(z - state.Feet.Z), Is.LessThanOrEqualTo(CourseMap.RunnerRadius + 1e-3f), "it only makes room for itself at m " + m);
            }
        }

        /// <summary>
        /// Whoever is under a head as it lands is hit in every pair, Tavi and a co-player alike, in the same step, at every place and both
        /// paces. Before it lands nobody is, although it is down to the cap.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void WhoeverIsUnderALandingHeadIsHit(bool calm)
        {
            for (int pair = 0; pair < Pairs; pair++)
            {
                foreach (float deep in new[] { 0f, 0.1f, 5f, 10f, 15f, 19.95f })
                {
                    var clock = new PressClock(Hall, Rig.Course) { Calm = calm };
                    clock.Restart();
                    RunnerState state = At(PressClock.StartOf(Press, pair) + deep, 1f);
                    int hits = 0;
                    for (int i = 0; i < 60 * 12; i++)
                    {
                        clock.Tick(state, Tick);
                        bool hit = clock.Hits(state);
                        hits += hit ? 1 : 0;

                        // The heads start to fall 2.2 s after the pair has opened and lie on the floor at 2.4 s. They come down to his cap in between.
                        double since = (clock.Time - (0.25 * pair)) % Cycle;
                        bool lands = !clock.Shut && since > 2.365 && since < 2.395;
                        bool above = clock.Shut || since < 2.35 || since > 2.405;
                        Assert.That(hit, lands ? Is.True : above ? Is.False : Is.EqualTo(hit), "pair " + pair + " step " + i + ", " + since + " s after it opened");
                    }

                    Assert.That(hits, Is.GreaterThanOrEqualTo(4), "at least two steps in each cycle without the shutter, pair " + pair + " at " + deep);
                }
            }
        }

        /// <summary>
        /// He is thrown to the nearer wall and stays in the hall: he ends at the wall, on the side on which he was, as far along the road as he
        /// was, and he does not fall. In the first step after the hold he has not jumped anywhere.
        /// </summary>
        /// <param name="u">Metres to the left of the middle.</param>
        [TestCase(0f)]
        [TestCase(0.01f)]
        [TestCase(-0.02f)]
        [TestCase(2.5f)]
        [TestCase(-4f)]
        [TestCase(5.5f)]
        public void HeIsThrownToTheNearerWall(float u)
        {
            GameLoop game = InHall(16, false);
            Until(game, () => !game.Press.Shut);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone5, 82f, u), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Press));
            Assert.That(game.Rules.KnockOut.Falling, Is.False);
            float last = game.Tavi.State.U;
            for (int i = 0; i < 60; i++)
            {
                game.Tick(default, false);
                RunnerState state = game.Tavi.State;
                Assert.That(Math.Abs(state.U - last), Is.LessThan(0.25f), "step " + i);
                Assert.That(state.M, Is.EqualTo(82f).Within(1e-3f));
                Assert.That(state.Mode, Is.EqualTo(RunnerMode.KnockedOut));
                last = state.U;
            }

            Assert.That(last, Is.EqualTo((u >= 0f ? 1f : -1f) * (6f - CourseMap.RunnerRadius)).Within(0.31f));
            Assert.That(Math.Abs(last), Is.LessThanOrEqualTo(6f - CourseMap.RunnerRadius + 1e-3f), "in the hall");
            Assert.That(game.Tavi.State.Feet.Y, Is.EqualTo(game.Course.RoadY(game.Tavi.State.Feet.Z)).Within(1e-3f), "on the floor");
        }

        /// <summary>The heads go on while he is knocked out and under the panel: they are a machine and wait for nobody.</summary>
        [Test]
        public void TheHeadsGoOnWhileHeIsOut()
        {
            GameLoop game = InHall(16, false);
            Until(game, () => !game.Press.Shut);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone5, 10f, 0f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            double time = game.Press.Time;
            for (int i = 0; i < 300; i++)
            {
                game.Tick(default, false);
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(game.Press.Time - time, Is.EqualTo(5.0).Within(1e-3));
        }

        /// <summary>
        /// The free return of the Safety bar leads to the plaza side of the shutter. It is down again and lifts one whole cycle after the cut;
        /// the time of the zone goes on meanwhile. Then he runs through, and a second hit ends the run.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="still">With Less motion.</param>
        [TestCase(false, false)]
        [TestCase(true, false)]
        [TestCase(false, true)]
        public void TheFreeReturnLeadsBeforeTheShutter(bool calm, bool still)
        {
            GameLoop game = InHall(16, calm, true, still);
            Until(game, () => !game.Press.Shut);
            Assert.That(game.Rules.Safety, Is.EqualTo(1));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone5, 118f, 2f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            float time = game.Rules.ZoneTime;
            int steps = Until(game, () => (game.Rules.Events & RunEvents.FreeReturn) != 0);
            Assert.That(game.Press.Shut, Is.True, "from the cut on");
            Assert.That(game.Press.Time, Is.EqualTo(0.0));
            int shut = Until(game, () => !game.Press.Shut);
            Assert.That(shut, Is.EqualTo((int)Math.Round((calm ? 3.75f : 3f) / Tick) + 1).Within(1));
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Zone), "he has had control for a while");
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza4));
            Assert.That(game.Tavi.State.M, Is.EqualTo(24f - RunRules.BeforeShutterM).Within(1e-3f));
            Assert.That(game.Tavi.State.U, Is.EqualTo(game.Course.Data(AreaId.Plaza4).go.u).Within(1e-3f), "in the middle of the gate");
            Assert.That(game.Rules.ZoneTime - time, Is.EqualTo((steps + shut) * Tick).Within(0.03f), "the way back costs its time");
            Assert.That(game.Rules.Safety, Is.EqualTo(2));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone5, 10f, 0f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            Assert.That(game.Rules.Events & RunEvents.RunEnded, Is.EqualTo(RunEvents.RunEnded), "the second hit ends the run");
        }

        /// <summary>
        /// With a head start he stands between the Go gate and the shutter, and cannot go back over the Go line to the prize of a zone that he has
        /// not run.
        /// </summary>
        [Test]
        public void AHeadStartBeginsBeforeTheShutter()
        {
            GameLoop game = InHall(16, false);
            for (int i = 0; i < 120; i++)
            {
                game.Tick(Rig.Push(180f), false);
                Assert.That(game.Tavi.State.M, Is.GreaterThanOrEqualTo(game.Course.Data(AreaId.Plaza4).go.lineM - 1e-3f), "step " + i);
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Zone));
        }

        /// <summary>
        /// Whoever changes the help option on the plaza has it from the Go gate on, and the shutter does not come down on anybody: the presses do
        /// not begin a second time as he crosses the line of the zone.
        /// </summary>
        [Test]
        public void CalmDangersBeginAtTheGoGate()
        {
            var progress = new ProgressData { level = 16, crew = 0, medals = GearTable.HeadStartFee(4), openRun = false };
            for (int zone = 0; zone < 4; zone++)
            {
                progress.zones[zone].cleared = true;
            }

            var game = new GameLoop(progress);
            Assert.That(game.StartAt(4), Is.True);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone4, 179.5f, 0f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.Plaza, Rig.Push());
            progress.calmDangers = true;
            game.Tavi.Place(game.Course.ToWorld(AreaId.Plaza4, 20f, -2f), 0f);
            Until(game, () => game.Press.Started, Rig.Push());
            Assert.That(game.Press.Pace, Is.EqualTo(DangerClock.CalmPace));
            progress.calmDangers = false;
            double last = 0.0;
            for (int i = 0; i < 60 * 5; i++)
            {
                game.Tick(Rig.Push(), false);
                Assert.That(game.Press.Time, Is.GreaterThan(last), "step " + i);
                last = game.Press.Time;
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Zone5));
            Assert.That(game.Press.Pace, Is.EqualTo(DangerClock.CalmPace), "until the next zone");
        }

        /// <summary>
        /// The threat keys: all 55 keys under a pair and none of a rest, from the step in which the shake begins to the one in which the pair opens,
        /// with the seconds until its heads land. Before Tavi has crossed the gate nothing is marked, and nothing after he has left the plaza behind.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheKeysUnderAPairWarn(bool calm)
        {
            KeyData keys = AreaReader.Keys("zone5");
            var clock = new PressClock(Hall, Rig.Course) { Calm = calm };
            clock.Restart();
            DangerView view = default;
            clock.Tick(default, Tick);
            clock.Fill(ref view);
            Assert.That(view.Marks, Is.Empty, "he is not there yet");
            var before = new PressStep[Pairs];
            var began = new int[Pairs];
            for (int i = 0; i < 60 * 9; i++)
            {
                clock.Tick(At(1f, 0f), Tick);
                clock.Fill(ref view);
                Assert.That(view.Marks, Has.All.Matches<MarkArea>(mark => mark.Area == AreaId.Zone5 && mark.Radius == 0f));
                for (int pair = 0; pair < Pairs; pair++)
                {
                    PressPhase phase = clock.PhaseOf(pair);
                    float from = PressClock.StartOf(Press, pair);
                    List<MarkArea> bands = view.Marks.Where(mark => mark.M > from && mark.M < from + Press.length).ToList();
                    Assert.That(bands.Count, Is.EqualTo(phase.Step == PressStep.Open ? 0 : 1), "pair " + pair + " step " + i + " " + phase.Step);
                    began[pair] += phase.Step == PressStep.Shake && before[pair] == PressStep.Open ? 1 : 0;
                    before[pair] = phase.Step;
                    if (bands.Count == 0)
                    {
                        continue;
                    }

                    // While they fall or shake it is the time to the floor, and 0 as long as they lie there.
                    float lands = phase.Step == PressStep.Shake ? phase.EndsIn + Press.drop : phase.Step == PressStep.Drop ? phase.EndsIn : 0f;
                    Assert.That(bands[0].TimeLeft, Is.EqualTo(lands).Within(1e-4f), "pair " + pair + " step " + i);
                    if (i % 30 == 0)
                    {
                        List<int> marked = Enumerable.Range(0, keys.count).Where(key => Covers(bands[0], keys, key)).ToList();
                        Assert.That(marked.Count, Is.EqualTo(55), "pair " + pair);
                        Assert.That(marked, Has.All.Matches<int>(key => keys.m[key] > from && keys.m[key] < from + Press.length), "none of a rest");
                    }
                }
            }

            Assert.That(began, Is.All.InRange(2, 4), "in nine seconds, the shake behind the closed shutter counted");
            RunnerState later = At(1f, 0f);
            later.Area = AreaId.Plaza5;
            clock.Tick(later, Tick);
            clock.Fill(ref view);
            Assert.That(view.Marks, Is.Not.Empty, "he can look back");
            later.Area = AreaId.Zone6;
            clock.Tick(later, Tick);
            clock.Fill(ref view);
            Assert.That(view.Marks, Is.Empty);
        }

        /// <summary>
        /// All dangers share one list. The ring of Klonk stays its first entry, the bands of the hill stay too, and the marks of two roads under
        /// presses are side by side, also when one of the clocks writes twice. Nobody takes a band of a press for a ring or for a tyre.
        /// </summary>
        [Test]
        public void TheMarksOfTheOtherDangersStay()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            AreaData last = areas.Find(area => area.id == "zone9");
            last.press = new PressData { open = 1.7f, shake = 0.5f, drop = 0.2f, down = 0.6f, lag = 1.7f, from = 106f, every = 36f, length = 20f, count = 3, heads = 2 };

            // Without the beacons, before which the presses would wait for him: BeaconTests.
            last.beacons = null;
            var course = new CourseMap(areas);
            var first = new PressClock(course.Data(AreaId.Zone5), course);
            var second = new PressClock(last, course);
            var others = new List<MarkArea>
            {
                new MarkArea { Area = AreaId.Zone2, M = 30f, Radius = 3f, TimeLeft = 1f },
                new MarkArea { Area = AreaId.Zone3, M = 60f, HalfM = 2f, HalfU = 1f }
            };
            RunnerState tavi = At(1f, 0f);
            for (int i = 0; i < 60 * 4; i++)
            {
                DangerView view = default;
                view.Marks = others;
                first.Tick(tavi, Tick);
                second.Tick(In(course, 1f), Tick);
                first.Fill(ref view);
                int ofFirst = view.Marks.Count - others.Count;
                second.Fill(ref view);
                int all = view.Marks.Count;
                first.Fill(ref view);
                first.Fill(ref view);
                Assert.That(view.Marks.Count, Is.EqualTo(all), "step " + i);
                Assert.That(view.Marks.Count(mark => mark.Area == AreaId.Zone5), Is.EqualTo(ofFirst));
                Assert.That(KlonkClock.TryRing(view, out MarkArea ring), Is.True);
                Assert.That(ring.Radius, Is.EqualTo(3f));
                Assert.That(view.Marks[1].Area, Is.EqualTo(AreaId.Zone3));
                view.Marks = view.Marks.Skip(others.Count).ToList();
                Assert.That(KlonkClock.TryRing(view, out _), Is.False, "a band is no ring");
            }
        }

        /// <summary>The presses hear of Tavi only: with the crew and without it everything lands in the same steps, and he runs the same run.</summary>
        [Test]
        public void TheCrewChangesNothing()
        {
            foreach (int level in new[] { 9, 16, 30 })
            {
                GameLoop with = InHall(level, false), without = InHall(level, false);
                var pilot = new PressPilot(with.Course, with.Press);
                for (int i = 0; i < 60 * 40 && with.Tavi.State.Area != AreaId.Plaza5; i++)
                {
                    RunnerInput input = pilot.Next(with.Tavi.State, SpeedLadder.TopSpeed(level));
                    with.Tick(input);
                    without.Tick(input, false);
                    Assert.That(Rig.Bits(with.Tavi.State), Is.EqualTo(Rig.Bits(without.Tavi.State)));
                    Assert.That(with.Press.Time, Is.EqualTo(without.Press.Time));
                }

                Assert.That(with.Tavi.State.Area, Is.EqualTo(AreaId.Plaza5));
            }
        }

        /// <summary>
        /// The same class runs the presses of zone 9 with other data: from metre 106 on, each pair 1.7 s later, without a shutter. Nobody waits
        /// at the gate, whoever stands under a head is hit, and between the pairs one is safe.
        /// </summary>
        [Test]
        public void OtherDataMakeThePressesOfTheLastZone()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            AreaData last = areas.Find(area => area.id == "zone9");
            last.press = new PressData { open = 1.7f, shake = 0.5f, drop = 0.2f, down = 0.6f, lag = 1.7f, from = 106f, every = 36f, length = 20f, count = 3, heads = 2 };

            // Without the beacons, before which the presses would wait for him: BeaconTests.
            last.beacons = null;
            var course = new CourseMap(areas);
            var clock = new PressClock(last, course);
            Assert.That(clock.Zone, Is.EqualTo(9));
            Assert.That(clock.Shut, Is.False);
            Assert.That(PressClock.PairAt(last.press, 105.9f), Is.EqualTo(-1));
            Assert.That(PressClock.PairAt(last.press, 106f), Is.EqualTo(0));
            Assert.That(PressClock.PairAt(last.press, 126f), Is.EqualTo(-1));
            Assert.That(PressClock.PairAt(last.press, 178f), Is.EqualTo(2));
            Assert.That(PressClock.PairAt(last.press, 214f), Is.EqualTo(-1), "there is no fourth one");
            Assert.That(PressClock.NextPair(last.press, 0f), Is.EqualTo(0));
            Assert.That(PressClock.NextPair(last.press, 180f), Is.EqualTo(-1));
            var hits = new int[3];
            for (int i = 0; i < 60 * 12; i++)
            {
                clock.Tick(In(course, 1f), Tick);
                for (int pair = 0; pair < 3; pair++)
                {
                    PressPhase phase = clock.PhaseOf(pair);
                    Assert.That(phase.Step, Is.EqualTo(PressClock.PhaseOf(last.press, clock.Time - (1.7 * pair) + 9.0, 0).Step), "each 1.7 s later");
                    hits[pair] += clock.Hits(In(course, 116f + (36f * pair))) ? 1 : 0;
                    Assert.That(clock.Hits(In(course, 130f + (36f * pair))), Is.False);
                }
            }

            Assert.That(hits, Is.All.InRange(6, 12), "in each of three or four cycles");
        }

        // ---- the game around it

        // As KeyMap.Collect asks it: the key lies wholly in the band.
        private static bool Covers(in MarkArea band, KeyData keys, int key)
        {
            const float Tolerance = 0.01f;
            return Math.Abs(keys.m[key] - band.M) + keys.halfM[key] <= band.HalfM + Tolerance && Math.Abs(keys.u[key] - band.U) + keys.halfU[key] <= band.HalfU + Tolerance;
        }

        private static RunnerState In(CourseMap course, float m)
        {
            return new RunnerState { Area = AreaId.Zone9, M = m, Feet = course.ToWorld(AreaId.Zone9, m, 0f), Grounded = true, Mode = RunnerMode.Run };
        }

        private static int Until(GameLoop game, Func<bool> done, RunnerInput input = default)
        {
            for (int i = 1; i < 60 * 20; i++)
            {
                game.Tick(input, false);
                if (done())
                {
                    return i;
                }
            }

            Assert.Fail("it never came to that");
            return 0;
        }

        private static GameLoop InHall(int level, bool calm, bool safety = false, bool still = false)
        {
            var progress = new ProgressData { level = level, crew = 2, calmDangers = calm, safetyBar = safety, lessMotion = still, medals = GearTable.HeadStartFee(5) };
            for (int zone = 0; zone < 4; zone++)
            {
                progress.zones[zone].cleared = true;
            }

            var game = new GameLoop(progress);
            Assert.That(game.StartAt(5), Is.True);
            return game;
        }

        // A clock so many seconds after Tavi crossed the gate, and at the least a whole cycle: the shutter is up.
        private static PressClock ClockAt(double seconds)
        {
            var clock = new PressClock(Hall, Rig.Course);
            clock.Tick(At(1f, 0f), Tick);
            clock.Tick(At(1f, 0f), (float)Math.Max(Cycle, seconds));
            return clock;
        }

        private static RunnerState At(float m, float u)
        {
            return new RunnerState { Area = AreaId.Zone5, M = m, U = u, Feet = Rig.Course.ToWorld(AreaId.Zone5, m, u), Grounded = true, Mode = RunnerMode.Run };
        }

        private static float ZOf(float m)
        {
            return Rig.Course.ToWorld(AreaId.Zone5, 0f, 0f).Z + m;
        }
    }
}
