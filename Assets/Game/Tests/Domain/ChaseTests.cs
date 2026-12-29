using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The chase and the finish, LEVEL_DESIGN.md 4.9: Klonk 24 m behind at 19 m/s, three packed snowballs, and a line at m 560 that ends it all.
    /// </summary>
    public sealed class ChaseTests
    {
        private const float Step = GrandTrial.Step;

        // Metres of road and seconds of dodges with which the design counts the chase.
        private const float Way = 168f, Dodges = 1.2f;

        /// <summary>
        /// The sum of the design: 168 m of road and 1.2 s of dodges against Klonk's 9.68 s. Level 40 needs 9.60 s and escapes, level 39 needs
        /// 9.75 s and is caught before the line.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="caught">Whether Klonk reaches him.</param>
        [TestCase(38, true)]
        [TestCase(39, true)]
        [TestCase(40, false)]
        [TestCase(44, false)]
        [TestCase(52, false)]
        public void TheClockDividesLevel39From40(int level, bool caught)
        {
            ChaseClock klonk = new GrandTrial(level).Chase;
            float seconds = (Way / SpeedLadder.TopSpeed(level)) + Dodges;
            RunnerState tavi = default;
            bool hit = false;
            for (int i = 0; !hit && i * Step < seconds; i++)
            {
                float speed = 160f / seconds;
                tavi = At(400f + (speed * i * Step), 0f, speed);
                klonk.Tick(tavi, Step);
                hit = klonk.Hits(tavi) && klonk.Cause == HitCause.Caught;
            }

            Assert.That(hit, Is.EqualTo(caught), "at " + tavi.M + ", Klonk at " + klonk.BodyM);
        }

        /// <summary>The automatic player, who loses as much at a ring as the design gives him, escapes from level 40 on and never at 39.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="escapes">Whether he gets over the line.</param>
        [TestCase(39, false)]
        [TestCase(40, true)]
        [TestCase(41, true)]
        [TestCase(44, true)]
        [TestCase(52, true)]
        public void TheAutomaticPlayerEscapesFromLevel40On(int level, bool escapes)
        {
            var game = new GrandTrial(level);
            game.PlayUntil(() => game.Rules.Phase == RunPhase.Result || (game.Rules.Phase == RunPhase.KnockOut && !game.Rules.Returns), 90f);
            Assert.That(game.Rules.Finished, Is.EqualTo(escapes));
            Assert.That(game.Hits.Select(hit => hit.Cause), escapes ? (NUnit.Framework.Constraints.IResolveConstraint)Is.Empty : Is.EqualTo(new[] { HitCause.Caught, HitCause.Caught, HitCause.Caught }));
            Assert.That(game.Hits.All(hit => hit.M > 525f), Is.True, "at the last ring: " + string.Join(" ", game.Hits));
        }

        /// <summary>
        /// What the rules allow beyond the design: whoever loses nothing at the rings has more to spare. The floor of the zone is a sum with 1.2 s
        /// of dodges and no wall: this test keeps the number so that nobody takes it for one.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="escapes">Whether he gets over the line.</param>
        [TestCase(32, false)]
        [TestCase(34, true)]
        [TestCase(39, true)]
        public void APlayerWhoLosesNothingEscapesBelowTheFloor(int level, bool escapes)
        {
            var game = new GrandTrial(level);
            var pilot = new ChasePilot(game.Course, game.Chase) { RunsOn = true };
            game.Put(380f);
            while (game.Rules.Phase == RunPhase.Zone && game.Hits.Count == 0)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(level)));
            }

            Assert.That(game.Rules.Finished, Is.EqualTo(escapes));
        }

        /// <summary>
        /// His place begins 24 m behind the last beacon in the very moment in which Tavi passes it, wherever in the step that is, and moves on by
        /// 19 m in each second, for every level, whatever Tavi does; with calm dangers by 15.2 m.
        /// </summary>
        /// <param name="speed">Tavi's speed.</param>
        /// <param name="over">Metres behind the beacon at which the step ends.</param>
        /// <param name="calm">With Calm dangers.</param>
        [TestCase(20f, 0f, false)]
        [TestCase(20f, 0.2f, false)]
        [TestCase(24.2f, 0.4f, false)]
        [TestCase(24.2f, 0.1f, true)]
        public void HisPlaceMovesFromTheVeryMoment(float speed, float over, bool calm)
        {
            ChaseClock klonk = new GrandTrial(44, calm).Chase;
            float pace = calm ? DangerClock.CalmPace : 1f;
            klonk.Tick(At(399.9f, 0f, speed), Step);
            Assert.That(klonk.Stage, Is.EqualTo(ChaseStage.Waiting));
            Assert.That(klonk.BodyM, Is.EqualTo(376f));
            klonk.Tick(At(400f + over, 0f, speed), Step);
            Assert.That(klonk.Stage, Is.EqualTo(ChaseStage.Running));
            float since = over / speed;
            for (int i = 1; i <= 240; i++)
            {
                // After this step's tick he is where he will be as Tavi has moved once more.
                Assert.That(klonk.BodyM, Is.EqualTo(376f + (19f * pace * (since + (i * Step)))).Within(2e-3f), "step " + i);
                klonk.Tick(At(420f + (i * 0.1f), 5f, i % 7), Step);
            }
        }

        /// <summary>He reaches him on every place across the road, in the air too, and it costs a bar. Then he waits for him again.</summary>
        /// <param name="u">Beside the middle of the road.</param>
        [TestCase(0f)]
        [TestCase(5.4f)]
        [TestCase(-5.4f)]
        public void WhomHeReachesHeHasCaught(float u)
        {
            var game = new GrandTrial(52);
            game.Put(402f, u);
            float before = 0f;
            while (game.Hits.Count == 0)
            {
                Assert.That(game.Chase.TryBehind(game.Tavi.State, out before), Is.EqualTo(game.Ticks > 0));
                game.Tick(new RunnerInput { JumpPressed = game.Ticks % 50 == 0, JumpHeld = true });
            }

            Assert.That(game.Hits.Single().Cause, Is.EqualTo(HitCause.Caught));
            Assert.That(before, Is.LessThan(0.7f), "not from afar");
            Assert.That(game.Ticks * Step, Is.EqualTo(26f / 19f).Within(0.05f));
            Assert.That(game.Rules.Battery.Bars, Is.EqualTo(2));
            double stands = game.Chase.Time;
            for (int i = 0; i < 30; i++)
            {
                game.Tick(default);
                Assert.That(game.Chase.Time, Is.EqualTo(stands).Within(2.0 * Step), "he stands while Tavi lies there");
            }

            game.UntilControl();
            Assert.That(game.Chase.Stage, Is.EqualTo(ChaseStage.Waiting));
            Assert.That(game.Chase.TryBehind(game.Tavi.State, out _), Is.False);
        }

        /// <summary>
        /// The balls leave his glove as Tavi reaches m 440, 490 and 525 and come down where he is then if he keeps his way: near m 459, 509 and
        /// 544 at level 44. Each flies for 0.9 s, with calm dangers for 1.125 s, and comes down 3 m wide.
        /// </summary>
        /// <param name="calm">With Calm dangers.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheRingsLieWhereHeWillBe(bool calm)
        {
            var game = new GrandTrial(44, calm);
            var pilot = new ChasePilot(game.Course, game.Chase) { RunsOn = true };
            game.Put(380f);
            var locks = new List<float>();
            var rings = new List<float>();
            var flights = new List<int>();
            while (game.Rules.Phase == RunPhase.Zone)
            {
                float m = game.Tavi.State.M;
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(44)));
                if (game.Chase.ThrewNow)
                {
                    locks.Add(m);
                    flights.Add(0);
                    MarkArea ring = game.Danger.Marks.Single(mark => mark.Area == AreaId.Zone9 && mark.Radius > 0f && mark.M > 400f);
                    rings.Add(ring.M);
                    Assert.That(ring.Radius, Is.EqualTo(3f));
                    Assert.That(ring.TimeLeft, Is.EqualTo(0.9f).Within(1e-3f));
                }
                else if (flights.Count > 0 && (game.Chase.Ball.Flies || game.Chase.LandedNow))
                {
                    flights[flights.Count - 1]++;
                }
            }

            Assert.That(game.Hits, Is.Empty);
            Assert.That(locks, Is.EqualTo(new[] { 440f, 490f, 525f }).Within(0.4f));
            Assert.That(flights, Is.All.EqualTo(calm ? 68 : 54).Within(1));
            float further = calm ? 4.5f : 0f;
            Assert.That(rings, Is.EqualTo(new[] { 459f + further, 509f + further, 544f + further }).Within(1.5f), string.Join(" ", rings));
        }

        /// <summary>Who stays on his way is in the middle of the first ring as it comes down; it costs a bar and has a cause of its own.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="u">Beside the middle of the road.</param>
        [TestCase(40, 0f)]
        [TestCase(44, 0f)]
        [TestCase(52, 0f)]
        [TestCase(44, 2f)]
        [TestCase(44, -2.8f)]
        public void WhoStaysOnHisWayIsHit(int level, float u)
        {
            var game = new GrandTrial(level);
            var pilot = new ChasePilot(game.Course, game.Chase) { Stays = true };
            game.Put(420f, u);
            float ring = 0f;
            while (game.Hits.Count == 0 && game.Rules.Phase == RunPhase.Zone)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(level)));
                ring = game.Chase.ThrewNow ? game.Danger.Marks.Last().M : ring;
            }

            Assert.That(game.Hits.Single().Cause, Is.EqualTo(HitCause.Snowball));
            Assert.That(game.Hits.Single().M, Is.EqualTo(ring).Within(1.5f));
            Assert.That(game.Chase.Thrown, Is.EqualTo(1));
            game.UntilControl();
            Assert.That(game.Tavi.State.M, Is.EqualTo(395f).Within(0.05f));
        }

        /// <summary>A ball hits within 3 m of its middle, at any height, in the one step in which it lands and never again.</summary>
        [Test]
        public void ABallHitsOnceAndThreeMetresWide()
        {
            ChaseClock klonk = new GrandTrial(44).Chase;
            klonk.Tick(At(400f, 0f, 20f), Step);
            while (klonk.Thrown == 0)
            {
                klonk.Tick(At(440f, 0f, 20f), Step);
            }

            Assert.That(klonk.Hits(At(458f, 0f, 20f)), Is.False, "not before it lands");
            int landed = 0;
            while (klonk.Ball.Flies)
            {
                klonk.Tick(At(450f, 0f, 20f), Step);
                landed++;
            }

            Assert.That(klonk.LandedNow, Is.True);
            Assert.That(landed * Step, Is.EqualTo(0.9f).Within(Step));
            Rig.WholeRoad.ToRoad(AreaId.Zone9, klonk.Ball.To.X, klonk.Ball.To.Z, out float m, out float u);
            u -= Rig.WholeRoad.CentreU(AreaId.Zone9, m);
            float aside = Rig.WholeRoad.CentreU(AreaId.Zone9, m);
            foreach ((float dm, float du, float up, bool hit) in new[] { (0f, 0f, 0f, true), (2.9f, 0f, 0f, true), (3.1f, 0f, 0f, false), (-2f, 2f, 0f, true), (-2.2f, 2.2f, 0f, false), (0f, 2.9f, 1.8f, true) })
            {
                RunnerState runner = At(m + dm, u + du + aside - Rig.WholeRoad.CentreU(AreaId.Zone9, m + dm), 20f);
                runner.Feet = new V3(runner.Feet.X, runner.Feet.Y + up, runner.Feet.Z);
                runner.Grounded = up <= 0f;
                Assert.That(klonk.Hits(runner), Is.EqualTo(hit), dm + " " + du);
                Assert.That(!hit || klonk.Cause == HitCause.Snowball, Is.True);
            }

            klonk.Tick(At(m, u, 20f), Step);
            Assert.That(klonk.LandedNow, Is.False);
            Assert.That(klonk.Hits(At(m, u, 20f)), Is.False, "it leaves nothing");
        }

        /// <summary>A ring never reaches over the edge of the road: whoever runs along one wall has room at the other one.</summary>
        /// <param name="u">Beside the middle of the road.</param>
        [TestCase(5.4f)]
        [TestCase(-5.4f)]
        public void ARingStaysOnTheRoad(float u)
        {
            var game = new GrandTrial(44);
            game.Put(439f, u);
            while (game.Chase.Thrown == 0)
            {
                game.Tick(Rig.Push());
            }

            MarkArea ring = game.Danger.Marks.Last();
            Assert.That(ring.U - game.Course.CentreU(AreaId.Zone9, ring.M), Is.EqualTo(3f * Math.Sign(u)).Within(0.02f));
        }

        /// <summary>The way of a ball for the picture: out of a glove 5 m above his place, up in a bow and down to the middle of the ring.</summary>
        [Test]
        public void ABallFliesFromHisGloveToTheRing()
        {
            var game = new GrandTrial(44);
            var pilot = new ChasePilot(game.Course, game.Chase) { RunsOn = true };
            game.Put(420f);
            V3 body = default;
            while (!game.Chase.ThrewNow)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(44)));
                body = game.Chase.Body;
            }

            Snowball ball = game.Chase.Ball;
            Assert.That(ball.From.Y - body.Y, Is.EqualTo(5f).Within(1e-3f));
            Assert.That(ball.From.Z, Is.EqualTo(body.Z).Within(1e-3f));
            float share = 0f, highest = 0f;
            V3 last = ball.At;
            while (game.Chase.Ball.Flies)
            {
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(44)));
                ball = game.Chase.Ball;
                Assert.That(ball.Share, Is.GreaterThan(share));
                Assert.That(ball.At.Z, Is.GreaterThan(last.Z));
                share = ball.Share;
                last = ball.At;
                highest = Math.Max(highest, ball.At.Y);
            }

            Assert.That(share, Is.EqualTo(1f));
            Assert.That(ball.At.X, Is.EqualTo(ball.To.X).Within(1e-3f));
            Assert.That(ball.At.Y, Is.EqualTo(ball.To.Y).Within(1e-3f));
            Assert.That(ball.At.Z, Is.EqualTo(ball.To.Z).Within(1e-3f));
            Assert.That(highest, Is.GreaterThan(ball.From.Y + 1f), "a bow");
        }

        /// <summary>
        /// The view knows half a second before when a ball leaves his glove, to a few hundredths: his arm swings for 0.4 s before that.
        /// </summary>
        [Test]
        public void HisArmCanBeginBeforeTheThrow()
        {
            var game = new GrandTrial(44);
            var pilot = new ChasePilot(game.Course, game.Chase) { RunsOn = true };
            game.Put(380f);
            Assert.That(game.Chase.TryNextThrow(game.Tavi.State, out _), Is.False, "he sits");
            int told = 0, checks = 0;
            while (game.Rules.Phase == RunPhase.Zone)
            {
                int thrown = game.Chase.Thrown;
                game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(44)));
                if (told == 0 && game.Chase.TryNextThrow(game.Tavi.State, out float seconds) && seconds < 0.4f)
                {
                    told = game.Ticks + (int)Math.Round(seconds / Step);
                }

                if (game.Chase.Thrown > thrown)
                {
                    Assert.That(game.Ticks, Is.EqualTo(told).Within(4));
                    told = 0;
                    checks++;
                }
            }

            Assert.That(checks, Is.EqualTo(3));
            Assert.That(game.Chase.TryNextThrow(game.Tavi.State, out _), Is.False, "he has none left");
        }

        /// <summary>A foot of his comes down every 5.07 m, as often as in his clip: 3.75 times in a second. Each has one step of its own.</summary>
        [Test]
        public void EachStepOfHisHasASound()
        {
            var game = new GrandTrial(44);
            game.Put(399f);
            int steps = 0;
            var at = new List<int>();
            while (game.Rules.Phase == RunPhase.Zone)
            {
                game.Play();
                if (game.Chase.SteppedNow)
                {
                    at.Add(game.Ticks);
                    steps++;
                }

                Assert.That(game.Chase.Steps, Is.EqualTo(steps));
            }

            Assert.That(steps, Is.EqualTo((int)(game.Chase.Time * 19.0 / game.Data.chase.stride)).And.GreaterThan(30));
            for (int i = 1; i < at.Count; i++)
            {
                Assert.That(at[i] - at[i - 1], Is.EqualTo(16).Within(1));
            }
        }

        /// <summary>
        /// The finish: 300 medals in the step in which he crosses the line, without a pad, once; the zone is cleared, its time counts, and the
        /// panel comes a moment later. He stands before the steps and nothing goes on.
        /// </summary>
        [Test]
        public void TheFinishPaysOnce()
        {
            var game = new GrandTrial(44);
            game.PlayUntil(() => game.Rules.Phase != RunPhase.Zone);
            const RunEvents All = RunEvents.ArchCrossed | RunEvents.Finished | RunEvents.FirstFinish | RunEvents.RunEnded;
            Assert.That(game.Rules.Events, Is.EqualTo(All));
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Crown));
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(game.Rules.WasBanked, Is.True, "a prize, no knock-out");
            Assert.That(game.Rules.ClearedZone, Is.EqualTo(9));
            Assert.That(game.Rules.Payout, Is.EqualTo(300));
            float seconds = game.Ticks * Step;
            for (int i = 0; i < 60 * 8; i++)
            {
                game.Tick(Rig.Push());
                Assert.That(game.Rules.Events & (All | RunEvents.KnockedOut | RunEvents.BarLost), Is.EqualTo(RunEvents.None));
            }

            Assert.That(game.Paid, Is.EqualTo(new[] { 300 }));
            Assert.That(game.Panels, Is.EqualTo(1));
            Assert.That(game.Progress.medals, Is.EqualTo(300));
            Assert.That(game.Progress.zones[8].cleared, Is.True);
            Assert.That(game.Progress.zones[8].bestTime, Is.EqualTo(seconds).Within(0.1f));
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Crown));
        }

        /// <summary>The first finish of a saved game is told apart from every later one; the prize is the same.</summary>
        [Test]
        public void OnlyTheFirstFinishIsTheFirst()
        {
            var game = new GrandTrial(44);
            game.PlayUntil(() => game.Rules.Finished);
            Assert.That(game.Rules.Events & RunEvents.FirstFinish, Is.EqualTo(RunEvents.FirstFinish));
            Assert.That(game.Progress.medals, Is.EqualTo(300));
            game.StartAt(GrandTrial.Zone);
            int left = game.Progress.medals;
            Assert.That(game.Rules.Finished, Is.False);
            game.PlayUntil(() => game.Rules.Finished);
            Assert.That(game.Rules.Events & (RunEvents.Finished | RunEvents.FirstFinish), Is.EqualTo(RunEvents.Finished));
            Assert.That(game.Progress.medals, Is.EqualTo(left + 300));
        }

        /// <summary>A Klonk who is one centimetre behind him as he crosses the line does nothing any more, and no ball comes down on him.</summary>
        [Test]
        public void OneCentimetreIsEnough()
        {
            float speed = 19f;
            GrandTrial game = null;
            for (int i = 0; i < 40; i++)
            {
                float now = speed;
                game = new GrandTrial(44, course: GrandTrial.Open(zone => zone.chase.speed = now));
                var pilot = new ChasePilot(game.Course, game.Chase) { RunsOn = true };
                game.Put(380f);
                while (game.Rules.Phase == RunPhase.Zone && game.Hits.Count == 0)
                {
                    game.Tick(pilot.Next(game.Tavi.State, SpeedLadder.TopSpeed(44)));
                }

                float behind = 560f - game.Chase.BodyM;
                if (game.Rules.Finished && behind < 0.05f)
                {
                    break;
                }

                // So much faster that he is at the line with him.
                speed += game.Rules.Finished ? (behind - 0.01f) / (float)game.Chase.Time : -0.002f;
            }

            Assert.That(game.Rules.Finished, Is.True, "at " + speed + " m/s");
            Assert.That(560f - game.Chase.BodyM, Is.LessThan(0.05f));
            for (int i = 0; i < 60 * 3; i++)
            {
                game.Tick(default);
            }

            Assert.That(game.Hits, Is.Empty);
            Assert.That(game.Chase.Stage, Is.EqualTo(ChaseStage.Over));
            Assert.That(game.Chase.Ball.Flies, Is.False);
            Assert.That(game.Chase.TryBehind(game.Tavi.State, out _), Is.False);
            Assert.That(game.Danger.Marks.Any(mark => mark.Area == AreaId.Zone9 && mark.M > 400f), Is.False);
        }

        /// <summary>A saved game of today keeps everything: a finish changes the medals, the record of the last zone and what a run always does.</summary>
        [Test]
        public void ASavedGameKeepsEverything()
        {
            var game = new GrandTrial(44, still: true, safety: true);
            ProgressData save = game.Progress;
            save.medals = 77;
            save.sneakers = 5;
            save.trails = 3;
            save.trailWorn = 1;
            save.overdrive = 2;
            save.hallVisits = 12;
            save.language = "vi";
            save.crew = 1;
            save.nameTags = false;
            save.sound = 0.4f;
            save.zones[6].bestTime = 31.5f;
            save.zones[6].visits = 9;
            string before = Written(save);
            game.PlayUntil(() => game.Rules.Finished);
            Assert.That(save.medals, Is.EqualTo(377));
            Assert.That(save.zones[8].cleared, Is.True);
            Assert.That(save.zones[8].visits, Is.EqualTo(1));
            Assert.That(Written(save), Is.EqualTo(before));
        }

        // Everything in the saved game that a run does not change.
        private static string Written(ProgressData save)
        {
            string[] changes = { "medals", "openRun", "openRunFee", "zones", "sparks", "runNumber", "firstBank", "firstResult", "level" };
            IEnumerable<string> fields = typeof(ProgressData).GetFields().Where(field => Array.IndexOf(changes, field.Name) < 0)
                .Select(field => field.Name + " " + field.GetValue(save));
            return string.Join("\n", fields.Concat(save.zones.Take(8).Select(zone => zone.cleared + " " + zone.bestTime + " " + zone.visits)));
        }

        private static RunnerState At(float m, float u, float speed)
        {
            CourseMap road = Rig.WholeRoad;
            float middle = road.CentreU(AreaId.Zone9, m);
            return new RunnerState
            {
                Area = AreaId.Zone9, M = m, U = middle + u, Feet = road.ToWorld(AreaId.Zone9, m, middle + u), Velocity = new V3(0f, 0f, speed), Grounded = true, Mode = RunnerMode.Run
            };
        }
    }
}
