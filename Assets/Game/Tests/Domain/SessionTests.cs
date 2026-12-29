using System;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// What RunSession builds on: which events come in one step, that every way out of a run leads to a playable hall, and that the
    /// picture never jumps except at a cut.
    /// </summary>
    public sealed class SessionTests
    {
        private const float Tick = GameLoop.Step;

        /// <summary>Hall, zone 1, plaza, bank, Run again, twice: the events in order, one payment each, and the hall works again.</summary>
        [Test]
        public void HallToBankTwice()
        {
            var trial = new SessionTrial(Saved(4));
            for (int run = 1; run <= 2; run++)
            {
                trial.Log.Clear();
                var bot = new TaviBot(trial.Game, TaviStyle.Clean, run) { Banks = true };
                Assert.That(trial.Until(bot.Next, () => trial.Game.Rules.Phase == RunPhase.Result, 90f), Is.True, "run " + run + " ends");
                Assert.That(trial.Log, Is.EqualTo(new[]
                {
                    RunEvents.RunStarted | RunEvents.ZoneEntered, RunEvents.ArchCrossed, RunEvents.RunEnded | RunEvents.Banked
                }));
                Assert.That(trial.Game.Progress.medals, Is.EqualTo(run * GearTable.Prize(1)));
                Assert.That(trial.Game.Progress.runNumber, Is.EqualTo(3 + run));
                Assert.That(trial.Game.Progress.openRun, Is.False);
                Assert.That(trial.Game.Progress.zones[0].cleared, Is.True);
                Assert.That(trial.Game.Crew.RanWith.Count, Is.InRange(1, 3), "somebody ran along");
                Assert.That(trial.Game.Rules.Dwell01, Is.EqualTo(1f), "the pad stays down under the panel");

                // The Medal rises first, then the panel comes. Under the panel nothing pays again.
                Assert.That(trial.Until(() => default, () => trial.Game.Rules.Events != RunEvents.None, RunRules.PrizePanel + Tick), Is.True);
                Assert.That(trial.Game.Rules.Events, Is.EqualTo(RunEvents.PanelDue));
                Assert.That(trial.Game.Rules.Prize01, Is.EqualTo(1f), "the picture has turned before");
                Assert.That(trial.Until(() => default, () => trial.Game.Rules.Events != RunEvents.None, 3f), Is.False);
                trial.OpenHall("S1");
                Assert.That(trial.Game.Rules.Phase, Is.EqualTo(RunPhase.Hall));
                Assert.That(trial.Game.Rules.Dwell01, Is.EqualTo(0f));
                Assert.That(trial.Game.Danger.BootDown, Is.False);
            }
        }

        /// <summary>
        /// Go on, stand in box B and be hit: the run ends at the hit, the panel is due 0.6 s later, nothing is paid, and the prize of
        /// zone 1 is lost.
        /// </summary>
        [Test]
        public void GoOnAndBeHit()
        {
            SessionTrial trial = Hit(4, out int steps);
            Assert.That(trial.Log[0], Is.EqualTo(RunEvents.RunStarted | RunEvents.ZoneEntered));
            Assert.That(trial.Log[1], Is.EqualTo(RunEvents.ArchCrossed));
            Assert.That(trial.Log[2], Is.EqualTo(RunEvents.WentOn));
            Assert.That(trial.Log[3], Is.EqualTo(RunEvents.ZoneEntered));
            Assert.That(trial.Log[4], Is.EqualTo(RunEvents.KnockedOut | RunEvents.RunEnded));
            Assert.That(trial.Log[5], Is.EqualTo(RunEvents.PanelDue));
            Assert.That(trial.Log.Count, Is.EqualTo(6));
            Assert.That(steps * Tick, Is.EqualTo(KnockOutTimeline.Panel).Within(1.5f * Tick));
            Assert.That(trial.Game.Rules.Cause, Is.EqualTo(HitCause.Boot));
            Assert.That(trial.Game.Rules.WasBanked, Is.False);
            Assert.That(trial.Game.Progress.medals, Is.EqualTo(0));
            Assert.That(trial.Game.Progress.openRun, Is.False);
            Assert.That(trial.Game.Progress.zones[1].visits, Is.EqualTo(1));
        }

        /// <summary>The camera asks before the tumble where Tavi will lie: a runner nobody sees plays it to the same place.</summary>
        [TestCase(40f, 0f)]
        [TestCase(47f, 3f)]
        [TestCase(52f, -9f)]
        public void RestingPlaceIsKnownAtTheHit(float m, float u)
        {
            var game = new GameLoop(Saved(4));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone2, m, u), 0f);
            V3 boot = game.Course.ToWorld(AreaId.Zone2, m + 1f, u + 0.5f);
            var ghost = new RunnerMotion(RunnerMotion.MakeNumbers(), game.Course, () => 0);
            RunnerState hit = game.Tavi.State;
            V3 seen = Tumble(ghost, game.Course, hit, boot);
            V3 real = Tumble(game.Tavi, game.Course, hit, boot);
            Assert.That(Flat(seen, real), Is.LessThan(1e-3f));
            Assert.That(Flat(real, hit.Feet), Is.GreaterThan(1f), "it is thrown");
        }

        /// <summary>From the first step after the hit he is beside the boot, never inside it, also when it came down on his head.</summary>
        /// <param name="beside">Metres between Tavi and the middle of the boot.</param>
        [TestCase(0f)]
        [TestCase(0.3f)]
        [TestCase(1f)]
        [TestCase(2.8f)]
        public void HeTumblesBesideTheBoot(float beside)
        {
            var game = new GameLoop(Saved(4));
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone2, 40f, 0f), 0f);
            V3 boot = game.Course.ToWorld(AreaId.Zone2, 40f + beside, 0f);
            var fall = new KnockOutTimeline();
            fall.Begin(game.Tavi.State, boot);
            while (fall.Tumble01 < 1f)
            {
                fall.Drive(game.Tavi, game.Course, Tick);
                Assert.That(Flat(game.Tavi.State.Feet, boot), Is.GreaterThan(1.65f), "at " + fall.Elapsed + " s");
            }
        }

        /// <summary>
        /// Try again and Train more: the cut at 0.12 s, control at 0.75 s, drift and spawn key on the deck and free, nobody in the way
        /// while Tavi is under the snow, also with a few co-players.
        /// </summary>
        [TestCase("S1", 2)]
        [TestCase("S1", 1)]
        [TestCase("S2", 2)]
        [TestCase("S2", 1)]
        public void RetryThroughTheSnow(string spawn, int crew)
        {
            for (int run = 1; run <= 12; run++)
            {
                SessionTrial trial = Hit(4, out _, run, crew);
                GameLoop game = trial.Game;
                V3 lies = game.Tavi.State.Feet;
                trial.Retry(spawn);
                V3 drift = game.Rules.Arrival.Drift;
                V3 key = SessionTrial.PlaceOf(game.Course, spawn, out float yaw);
                AssertFree(game.Course, drift, spawn + ", drift");
                AssertFree(game.Course, key, spawn + ", key");
                bool cut = false;
                int steps = 0;
                while (game.Rules.Phase != RunPhase.Hall && steps < 120)
                {
                    trial.Tick(new RunnerInput { MoveZ = 1f, JumpPressed = true });
                    steps++;
                    if (trial.WasCut)
                    {
                        cut = true;
                        Assert.That(steps * Tick, Is.EqualTo(ArrivalTimeline.Cut).Within(Tick));
                    }

                    if (!cut)
                    {
                        Assert.That(Flat(game.Tavi.State.Feet, lies), Is.LessThan(1e-3f), "Tavi lies where he was until the cut");
                        continue;
                    }

                    foreach (CrewView mate in game.Crew.Crew.Where(mate => mate.Drawn))
                    {
                        string who = spawn + ", run " + run + ", " + game.Crew.Roster[mate.Id].name;
                        Assert.That(Flat(mate.State.Feet, drift), Is.GreaterThan(1f), who + " at the drift");
                        Assert.That(Flat(mate.State.Feet, key), Is.GreaterThan(1f), who + " at the spawn key");
                    }
                }

                Assert.That(cut, Is.True);
                Assert.That(steps * Tick, Is.LessThanOrEqualTo(0.85f), "control is back");
                Assert.That(Flat(game.Tavi.State.Feet, key), Is.LessThan(1e-3f));
                Assert.That(game.Tavi.State.Yaw, Is.EqualTo(yaw).Within(1e-3f));
                Assert.That(game.Tavi.State.Mode, Is.EqualTo(RunnerMode.Run));

                // The stick works, the next run opens, and the crew comes along.
                var bot = new TaviBot(game, TaviStyle.Clean, run);
                Assert.That(trial.Until(bot.Next, () => game.Rules.Phase == RunPhase.Zone, 20f), Is.True);
                Assert.That(game.Progress.openRun, Is.True);
                Assert.That(game.Klonk.Stage, Is.EqualTo(KlonkStage.Waiting), "Klonk starts again");
            }
        }

        /// <summary>With a quiet setting Tavi stands on the key at the cut and has control in the same step.</summary>
        [Test]
        public void QuietRetry()
        {
            SessionTrial trial = Hit(4, out _);
            trial.Retry("S1", true);
            int steps = 0;
            while (trial.Game.Rules.Phase != RunPhase.Hall && steps < 60)
            {
                trial.Tick(default);
                steps++;
            }

            Assert.That(trial.WasCut, Is.True);
            Assert.That(steps * Tick, Is.EqualTo(ArrivalTimeline.Cut).Within(Tick));
            Assert.That(trial.Game.Rules.Arrival.DriftShown, Is.False);
            Assert.That(trial.Game.Rules.Arrival.Cap01, Is.GreaterThan(0.9f));
        }

        /// <summary>Give up from the pause in a zone, on a plaza and in the powder: no Medal, no open run, control in the hall.</summary>
        [TestCase(RunPhase.Zone)]
        [TestCase(RunPhase.Plaza)]
        [TestCase(RunPhase.PowderReturn)]
        public void GiveUpLeadsToTheHall(RunPhase from)
        {
            var trial = new SessionTrial(Saved(3));
            GameLoop game = trial.Game;
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone1, 2f, 0f), 0f);
            trial.Tick(default);
            if (from == RunPhase.Plaza)
            {
                game.Tavi.Place(game.Course.ToWorld(AreaId.Plaza1, 2f, 0f), 0f);
            }
            else if (from == RunPhase.PowderReturn)
            {
                IslandData first = game.Course.Data(AreaId.Zone1).islands[0];
                game.Tavi.Place(game.Course.ToWorld(AreaId.Zone1, first.m[1] - 0.2f, 0f), 0f);
            }

            Assert.That(trial.Until(() => new RunnerInput { MoveZ = from == RunPhase.PowderReturn ? 1f : 0f }, () => game.Rules.Phase == from, 5f), Is.True);
            game.Rules.Paused = true;
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Paused));
            Assert.That(trial.GiveUp(), Is.True);
            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Hall));
            Assert.That(game.Progress.openRun, Is.False);
            Assert.That(game.Progress.medals, Is.EqualTo(0));
            Assert.That(trial.GiveUp(), Is.False, "nothing is open any more");
            float z = game.Tavi.State.Feet.Z;
            Assert.That(trial.Until(() => new RunnerInput { MoveZ = 1f }, () => game.Tavi.State.Feet.Z > z + 5f, 3f), Is.True, "Tavi runs again");
        }

        /// <summary>
        /// Height and distance of the camera change their speed by a few centimetres a step at most, and it turns no faster than 90
        /// degrees a second: in a run, a jump, a fall into the powder, the throw out of it, on a plaza, at a knock-out and after an
        /// arrival. RunSession draws the way between two steps, so a jump here would be seen as a jump.
        /// </summary>
        [TestCase(0)]
        [TestCase(4)]
        [TestCase(12)]
        public void PictureOnlyJumpsAtACut(int level)
        {
            SessionTrial trial = null;
            float height = 0f;
            float distance = 0f;
            float yaw = 0f;
            float rise = 0f;
            float recede = 0f;
            float most = 0f;
            float fastest = 0f;
            string worst = string.Empty;
            void Look()
            {
                RunnerState tavi = trial.Game.Tavi.State;
                float nowHeight = trial.Pose.At.Y;
                float nowDistance = Flat(trial.Pose.At, tavi.Feet);
                float nowRise = trial.WasCut ? 0f : nowHeight - height;
                float nowRecede = trial.WasCut ? 0f : nowDistance - distance;
                float change = trial.WasCut ? 0f : Math.Max(Math.Abs(nowRise - rise), Math.Abs(nowRecede - recede));
                fastest = trial.WasCut ? fastest : Math.Max(fastest, Math.Abs((trial.Pose.Yaw - yaw + 540f) % 360f - 180f) / Tick);
                if (change > most)
                {
                    most = change;
                    worst = trial.Game.Rules.Phase + " in " + tavi.Area + " at m " + tavi.M + ", u " + tavi.U + ", view turned to " + trial.Pose.Yaw + ": up " + (nowRise - rise) + ", back " + (nowRecede - recede);
                }

                height = nowHeight;
                distance = nowDistance;
                yaw = trial.Pose.Yaw;
                rise = nowRise;
                recede = nowRecede;
            }

            trial = new SessionTrial(Saved(level));
            height = trial.Pose.At.Y;
            distance = Flat(trial.Pose.At, trial.Game.Tavi.State.Feet);
            var bot = new TaviBot(trial.Game, TaviStyle.Typical, 5);
            bool ended = trial.Until(bot.Next, () => { Look(); return trial.Game.Rules.Phase == RunPhase.Result; }, 200f);
            Assert.That(ended, Is.True, "the run ends");
            if (!trial.Game.Rules.WasBanked)
            {
                trial.Retry("S1");
                trial.Until(() => default, () => { Look(); return false; }, 2f);
            }

            Assert.That(most, Is.LessThan(0.1f), worst);
            Assert.That(fastest, Is.LessThan(91f), "degrees a second");
        }

        /// <summary>A step gives sparks on every floor Tavi can reach, also on the plaza, where the session reads the shared file.</summary>
        [Test]
        public void EveryFloorGivesSparks()
        {
            var course = new GameLoop(Saved(0)).Course;
            for (AreaId area = AreaId.Hall; area <= Road.Behind(course.LastZone); area++)
            {
                Assert.That(ProgressRules.SparksPerStep(Saved(0), course.Data(area).keyFactor), Is.GreaterThan(0.0), area.ToString());
            }
        }

        private static ProgressData Saved(int level)
        {
            return new ProgressData { level = level, runNumber = 3 };
        }

        // Stands in box B until the boot comes down, then waits for the panel.
        private static SessionTrial Hit(int level, out int steps, int run = 3, int crew = 2)
        {
            ProgressData progress = Saved(level);
            progress.runNumber = run;
            progress.crew = crew;
            var trial = new SessionTrial(progress);
            trial.JumpToYard(40f, 0f);
            Assert.That(trial.Until(() => default, () => trial.Game.Rules.Phase == RunPhase.KnockOut, 20f), Is.True, "Klonk hits");
            steps = 0;
            while (trial.Game.Rules.Phase == RunPhase.KnockOut && steps < 120)
            {
                trial.Tick(default);
                steps++;
            }

            Assert.That(trial.Game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            return trial;
        }

        private static V3 Tumble(RunnerMotion runner, CourseMap course, in RunnerState hit, V3 boot)
        {
            var fall = new KnockOutTimeline();
            runner.Place(hit.Feet, hit.Yaw);
            fall.Begin(hit, boot);
            while (fall.Tumble01 < 1f)
            {
                fall.Drive(runner, course, Tick);
            }

            return runner.State.Feet;
        }

        private static void AssertFree(CourseMap course, V3 at, string name)
        {
            Assert.That(course.TryGround(at.X, at.Z, out GroundHit ground), Is.True, name + ": on the deck");
            Assert.That(ground.Area, Is.EqualTo(AreaId.Hall), name);
            float x = at.X;
            float z = at.Z;
            float vx = 0f;
            float vz = 0f;
            course.PushOut(ref x, ref z, ref vx, ref vz, 0f, CourseMap.RunnerRadius);
            Assert.That(Math.Abs(x - at.X) + Math.Abs(z - at.Z), Is.LessThan(1e-3f), name + ": free");
        }

        private static float Flat(V3 a, V3 b)
        {
            return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
        }
    }
}
