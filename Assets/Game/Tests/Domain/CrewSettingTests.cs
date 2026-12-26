using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>F3, the second half of F4, F7, and the settings "A few" and "Off" of F10. UNITY_PLAN.md 5.5.</summary>
    public sealed class CrewSettingTests
    {
        /// <summary>F3: the crew changes nothing for Tavi: his path, the dangers, his sparks and his Medals are the same to the last bit.</summary>
        /// <param name="run">Number of the run.</param>
        /// <param name="level">Tavi's level.</param>
        /// <param name="banks">Takes the prize.</param>
        [TestCase(3, 1, false)]
        [TestCase(4, 0, true)]
        [TestCase(11, 3, false)]
        [TestCase(12, 8, false)]
        [TestCase(21, 1, true)]
        public void F3_NothingChangesForTavi(int run, int level, bool banks)
        {
            string off = TaviStory(run, level, banks, 0);
            Assert.That(TaviStory(run, level, banks, 1), Is.EqualTo(off));
            Assert.That(TaviStory(run, level, banks, 2), Is.EqualTo(off));
        }

        /// <summary>F4: the same run number and the same input give the same paths of all eight, to the last bit.</summary>
        /// <param name="run">Number of the run.</param>
        /// <param name="level">Tavi's level.</param>
        [TestCase(5, 1)]
        [TestCase(18, 3)]
        public void F4_SameNumberSameRun(int run, int level)
        {
            ulong first = CrewStory(run, level);
            Assert.That(CrewStory(run, level), Is.EqualTo(first));
            Assert.That(CrewStory(run + 1, level), Is.Not.EqualTo(first));
        }

        /// <summary>F7: a co-player who gets Tavi's perfect input clears zone 1 on exactly his path.</summary>
        /// <param name="id">Number of the co-player.</param>
        [TestCase(0)]
        [TestCase(5)]
        [TestCase(7)]
        public void F7_CoPlayerWithTavisInput(int id)
        {
            var game = new GameLoop(new ProgressData { runNumber = 6, crew = 0 });
            game.OpenHall("S0");
            var bot = new TaviBot(game, TaviStyle.Clean, 7);

            // The motor of the co-player as the director has made it. It starts at level 0 as Tavi and gains by its own steps.
            RunnerMotion motion = game.Crew.MotionOf(id);
            motion.Place(game.Tavi.State.Feet, 0f);
            while (game.Tavi.State.Area < AreaId.Plaza1 && game.Time < 60.0)
            {
                RunnerInput input = bot.Next();
                motion.Tick(input, GameLoop.Step);
                game.Tick(input);
                Assert.That(Rig.Bits(motion.State), Is.EqualTo(Rig.Bits(game.Tavi.State)), "at " + game.Time);
            }

            Assert.That(motion.State.Area, Is.EqualTo(AreaId.Plaza1));
            Assert.That(game.Crew.LevelOf(id), Is.EqualTo(game.Progress.level));
            Assert.That(game.Progress.level, Is.GreaterThan(0));
        }

        /// <summary>F7: the head with a "no jump" card makes a runner of Tavi's level fall at the gap of the card, and only there.</summary>
        /// <param name="gap">Number of the gap.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        [TestCase(5)]
        public void F7_TaviWithTheCard(int gap)
        {
            CourseMap course = Rig.Course;
            var roster = new CrewRoster(AreaReader.ReadFile<CrewData>("Crew/crew.json"));
            var brain = new CrewBrain(roster, 2, course, () => 1);
            RunnerMotion tavi = Rig.Runner(1, course.ToWorld(AreaId.Zone1, 1f, 0f));
            brain.BeginZone(new CrewPart { Id = 2, Zone = 1, Role = CrewRole.Pace, Form = 1, Slip = Slip.Lip, SlipAt = gap }, 1);
            brain.Race();
            var nobody = new CrewView[CrewRoster.Count];
            for (int id = 0; id < nobody.Length; id++)
            {
                nobody[id].Id = id;
            }

            // Tavi himself is far away in the hall, so nobody has to be let through.
            var away = new RunnerState { Feet = new V3(0f, 0f, 0f), Grounded = true, Area = AreaId.Hall };
            RunnerInput input = default;
            for (int step = 0; step < 60 * 60 && tavi.State.Mode != RunnerMode.Fallen; step++)
            {
                input.JumpPressed = false;
                input = step % CrewBrain.StepsPerThought == 0 ? brain.Think(tavi.State, away, nobody, default, course) : input;
                tavi.Tick(input, GameLoop.Step);
            }

            Assert.That(tavi.State.Mode, Is.EqualTo(RunnerMode.Fallen));
            Assert.That(tavi.State.Deck, Is.EqualTo(gap - 1));
            Assert.That(tavi.LeftDeckM, Is.EqualTo(course.Data(AreaId.Zone1).islands[gap - 1].m[1]).Within(0.2f));
        }

        /// <summary>F10: "Off" means nobody, anywhere, at any step.</summary>
        [Test]
        public void F10_Off()
        {
            CrewRunResult run = CrewRuns.Play(new CrewRunPlan { Run = 7, Level = 1, Spawn = "S0", Style = TaviStyle.Typical, Crew = 0, HallWait = 2f, Tail = 5f });
            Assert.That(run.Ended, Is.True);
            Assert.That(run.Watch.MostDrawn, Is.EqualTo(0));
            Assert.That(run.Watch.Placed, Is.All.EqualTo(0));
            Assert.That(run.RanWith, Is.Empty);
        }

        /// <summary>F10: "A few" means three people: two in the hall and one on the apron, two starters, one in reserve, one name in the panel.</summary>
        [Test]
        public void F10_Few()
        {
            var seen = new HashSet<int>();
            for (int i = 0; i < 40; i++)
            {
                var plan = new CrewRunPlan
                {
                    Run = 3 + i,
                    Level = CrewRuns.Levels[i % CrewRuns.Levels.Length],
                    Spawn = "S" + (i % 3),
                    Style = TaviStyle.Typical,
                    Crew = 1,
                    HallWait = 3f,
                    Banks = i % 2 == 0,
                    Tail = 3f
                };
                GameLoop game = CrewRuns.Game(plan);
                game.OpenHall(plan.Spawn);
                Assert.That(Count(game, CrewPlace.Hall), Is.EqualTo(2), "run " + plan.Run);
                Assert.That(Count(game, CrewPlace.Apron), Is.EqualTo(1), "run " + plan.Run);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    if (game.Crew.PlaceOf(id) != CrewPlace.Away)
                    {
                        seen.Add(id);
                    }
                }

                CrewRunResult run = CrewRuns.Play(plan);
                Assert.That(run.Watch.MostDrawn, Is.LessThanOrEqualTo(3), run.Watch.Name);
                Assert.That(run.Watch.Starters[0].Count, Is.EqualTo(2), run.Watch.Name);
                Assert.That(run.Watch.Starters[1].Count, Is.LessThanOrEqualTo(3), run.Watch.Name);
                Assert.That(run.RanWith.Length, Is.EqualTo(1), run.Watch.Name);
                Assert.That(run.Watch.Problems.FindAll(line => !line.StartsWith("strip:", StringComparison.Ordinal)), Is.Empty);
            }

            Assert.That(seen.Count, Is.EqualTo(CrewRoster.Count), "everybody has a turn");
        }

        /// <summary>The setting can change at any time; Tavi's run goes on and the number of people follows at once.</summary>
        [Test]
        public void SettingChangesAtOnce()
        {
            var game = new GameLoop(new ProgressData { level = 1, runNumber = 8, crew = 2 });
            game.OpenHall("S0");
            Wait(game, 1f);
            game.Progress.crew = 0;
            Wait(game, 0.1f);
            Assert.That(Drawn(game), Is.EqualTo(0));
            game.Progress.crew = 1;
            Wait(game, 0.1f);
            Assert.That(Drawn(game), Is.EqualTo(3));
            game.Progress.crew = 2;
            Wait(game, 0.1f);
            Assert.That(Drawn(game), Is.EqualTo(8));
        }

        private static void Wait(GameLoop game, float seconds)
        {
            for (int i = 0; i < seconds * 60f; i++)
            {
                game.Tick(default);
            }
        }

        private static int Drawn(GameLoop game)
        {
            int count = 0;
            foreach (CrewView view in game.Crew.Crew)
            {
                count += view.Drawn ? 1 : 0;
            }

            return count;
        }

        private static int Count(GameLoop game, CrewPlace place)
        {
            int count = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                count += game.Crew.PlaceOf(id) == place ? 1 : 0;
            }

            return count;
        }

        private static string TaviStory(int run, int level, bool banks, int crew)
        {
            var progress = new ProgressData { level = level, runNumber = run - 1, crew = crew };
            progress.zones[0].visits = 5;
            var game = new GameLoop(progress);
            game.OpenHall("S0");
            var bot = new TaviBot(game, TaviStyle.Typical, run, 2f) { Banks = banks };
            ulong path = 14695981039346656037UL;
            ulong dangers = path;
            double end = 240.0;
            while (game.Time < end)
            {
                game.Tick(bot.Next());
                Mix(ref path, game.Tavi.State);
                DangerView danger = game.Danger;
                Mix(ref dangers, danger.Boot.X);
                Mix(ref dangers, danger.Boot.Y);
                Mix(ref dangers, danger.Boot.Z);
                Mix(ref dangers, danger.RingLocked ? 1f : 0f);
                Mix(ref dangers, game.Klonk.LandedNow ? 1f : 0f);
                end = (game.Rules.Events & RunEvents.RunEnded) != 0 ? game.Time + 1.0 : end;
            }

            Assert.That(end, Is.LessThan(240.0), "the run came to its end");
            return string.Join(" ", path, dangers, progress.level, BitConverter.DoubleToInt64Bits(progress.sparks), progress.medals, game.TaviSteps, game.Time);
        }

        private static ulong CrewStory(int run, int level)
        {
            var progress = new ProgressData { level = level, runNumber = run - 1, crew = 2 };
            progress.zones[0].visits = 5;
            var game = new GameLoop(progress);
            game.OpenHall("S0");
            var bot = new TaviBot(game, TaviStyle.Typical, 5, 2f);
            ulong path = 14695981039346656037UL;
            while (game.Time < 70.0)
            {
                game.Tick(bot.Next());
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    Mix(ref path, game.Crew.Crew[id].State);
                    Mix(ref path, game.Crew.Crew[id].Drawn ? 1f : 0f);
                }
            }

            return path;
        }

        private static void Mix(ref ulong hash, in RunnerState state)
        {
            Mix(ref hash, state.Feet.X);
            Mix(ref hash, state.Feet.Y);
            Mix(ref hash, state.Feet.Z);
            Mix(ref hash, state.Velocity.X);
            Mix(ref hash, state.Velocity.Y);
            Mix(ref hash, state.Velocity.Z);
            Mix(ref hash, state.Yaw);
            Mix(ref hash, (float)state.Mode);
        }

        private static void Mix(ref ulong hash, float value)
        {
            hash = (hash ^ (uint)BitConverter.ToInt32(BitConverter.GetBytes(value), 0)) * 1099511628211UL;
        }
    }
}
