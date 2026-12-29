using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Whoever falls off a deck beyond zone 1 is knocked out by the fall. LEVEL_DESIGN.md 4.4, UI_DESIGN.md section 7.</summary>
    public sealed class FallTests
    {
        private const float Tick = GameLoop.Step;

        // Middle of the third column, the first one without a railing, and what the camera may sink below the deck.
        private const float OpenM = 45f;
        private const float CameraSinks = 1.5f;

        /// <summary>
        /// The wind takes a Tavi who stands on the open deck over the edge. 1.5 m below it the run is over: he falls on without a hold, is gone
        /// in a cloud at 0.45 s, and the panel comes at 0.6 s as after a hit. The camera stays with the deck.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(5)]
        [TestCase(52)]
        public void TheWindEndsTheRun(int level)
        {
            GameLoop game = InZone(4, level, false);
            float deck = game.Course.RoadY(game.Course.ToWorld(AreaId.Zone4, OpenM, 0f).Z);
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone4, OpenM, 0f), 0f);
            Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Fall));
            Assert.That(game.Rules.Events, Is.EqualTo(RunEvents.KnockedOut | RunEvents.RunEnded));
            Assert.That(game.Rules.KnockOut.Falling, Is.True);
            Assert.That(game.Rules.KnockOut.Holding, Is.False, "nothing hit him");
            Assert.That(game.Tavi.State.Feet.Y, Is.LessThanOrEqualTo(deck - KnockOutTimeline.FallDepth).And.GreaterThan(deck - KnockOutTimeline.FallDepth - 0.5f));
            Assert.That(game.Rules.Payout, Is.EqualTo(0));

            float gone = -1f, panel = -1f, low = float.MaxValue, last = game.Tavi.State.Feet.Y;
            for (int step = 1; panel < 0f && step < 120; step++)
            {
                game.Tick(Rig.Push());
                float y = game.Tavi.State.Feet.Y;
                bool falls = step * Tick < KnockOutTimeline.Gone - Tick;
                Assert.That(y, falls ? Is.LessThan(last) : Is.LessThanOrEqualTo(last), "step " + step);
                last = y;
                low = Math.Min(low, game.Camera.At.Y - game.Camera.Up);
                gone = gone < 0f && (game.Rules.TimelineEvents & TimelineEvents.Poof) != 0 ? step * Tick : gone;
                panel = (game.Rules.Events & RunEvents.PanelDue) != 0 ? step * Tick : panel;
            }

            Assert.That(gone, Is.EqualTo(KnockOutTimeline.Gone).Within(1.5f * Tick), "gone in the cloud");
            Assert.That(panel, Is.EqualTo(KnockOutTimeline.Panel).Within(1.5f * Tick), "the panel");
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(low, Is.GreaterThanOrEqualTo(deck - CameraSinks), "the camera does not follow him down");
        }

        /// <summary>With the safety bar the first fall puts him on the first metre of zone 4 again, and the second one ends the run.</summary>
        [Test]
        public void TheSafetyBarBringsHimBackToTheGate()
        {
            GameLoop game = InZone(4, 12, true);
            for (int fall = 1; fall <= 2; fall++)
            {
                game.Tavi.Place(game.Course.ToWorld(AreaId.Zone4, OpenM + (18f * fall), 0f), 0f);
                Until(game, () => game.Rules.Phase == RunPhase.KnockOut);
                Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Fall), "fall " + fall);
                Assert.That(game.Rules.Returns, Is.EqualTo(fall == 1), "fall " + fall);
                Until(game, () => game.Rules.Phase == (fall == 1 ? RunPhase.Zone : RunPhase.Result));
                if (fall == 1)
                {
                    RunnerState back = game.Tavi.State;
                    Assert.That(back.Area, Is.EqualTo(AreaId.Zone4));
                    Assert.That(back.M, Is.EqualTo(RunRules.HeadStartM).Within(0.02f));
                    Assert.That(back.U, Is.EqualTo(0f).Within(0.02f));
                    Assert.That(back.Mode, Is.Not.EqualTo(RunnerMode.Fallen).And.Not.EqualTo(RunnerMode.KnockedOut));
                    Assert.That(game.Rules.Safety, Is.EqualTo(2), "it is used up");
                }
            }

            Assert.That(game.Rules.Payout, Is.EqualTo(0));
        }

        /// <summary>
        /// Nobody falls for ever. Beside the decks of the yard and of the hill there are walls, but a Tavi who gets out there all the same, and
        /// on every later road, is knocked out by the fall within a second.
        /// </summary>
        /// <param name="zone">The zone.</param>
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void NobodyFallsForEver(int zone)
        {
            GameLoop game = InZone(zone, 12, false);
            RunnerState tavi = game.Tavi.State;
            Assert.That(tavi.Area, Is.EqualTo(Road.Zone(zone)));

            // Far outside of everything that has a floor.
            V3 beside = game.Course.ToWorld(tavi.Area, tavi.M, 30f);
            Assert.That(game.Course.TryGround(beside.X, beside.Z, out _), Is.False);
            game.Tavi.Place(beside, 0f);
            int steps = 0;
            while (game.Rules.Phase == RunPhase.Zone && steps < 60)
            {
                game.Tick(default);
                steps++;
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.KnockOut), "after " + steps + " steps");
            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Fall));
            Until(game, () => game.Rules.Phase == RunPhase.Result);
        }

        /// <summary>A co-player who falls is gone in the cloud a moment later as well, and is not in the picture any more.</summary>
        [Test]
        public void ACoPlayerIsGoneInTheCloud()
        {
            int gone = 0;
            for (int run = 1; run <= 40; run++)
            {
                CrewRunResult played = CrewRuns.Play(new CrewRunPlan { Run = run, Level = 12, StartZone = 4, Style = TaviStyle.Typical, Crew = 2, Tail = 3f });
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    gone += played.Watch.FellInColumn[id] > 0 ? 1 : 0;
                }

                Assert.That(played.Watch.Problems.FindAll(line => line.StartsWith("vanish:", StringComparison.Ordinal) || line.StartsWith("pop:", StringComparison.Ordinal)), Is.Empty);
            }

            Assert.That(gone, Is.GreaterThan(3), "somebody fell in these runs");
        }

        private static GameLoop InZone(int zone, int level, bool safetyBar)
        {
            var progress = new ProgressData { level = level, runNumber = 6, medals = 20, crew = 2, safetyBar = safetyBar };
            for (int i = 0; i < zone; i++)
            {
                progress.zones[i].cleared = true;
            }

            var game = new GameLoop(progress);
            Assert.That(game.StartAt(zone), Is.True);
            game.Tick(Rig.Push());
            for (int i = 0; i < 60 * 5 && !(game.Tavi.State.Area == Road.Zone(zone) && game.Tavi.State.M > 2f); i++)
            {
                game.Tick(Rig.Push());
            }

            return game;
        }

        private static void Until(GameLoop game, Func<bool> done)
        {
            for (int i = 0; i < 60 * 10 && !done(); i++)
            {
                game.Tick(default);
            }

            Assert.That(done(), Is.True);
        }
    }
}
