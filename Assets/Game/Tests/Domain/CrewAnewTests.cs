using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// AI_CO_PLAYERS.md section 10, rule 6: when Tavi begins at level 0 again, after an Overdrive or a reset of his progress, the crew does
    /// so too. Without that he would stand alone among runners of level 20.
    /// </summary>
    public sealed class CrewAnewTests
    {
        /// <summary>Everybody is within the reach of Tavi's new level at once, nobody is moved, nobody cheers for the levels they have trained.</summary>
        /// <param name="newGame">After a reset; else after an Overdrive.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheCrewBeginsAgainWithTavi(bool newGame)
        {
            GameLoop game = Opened(24, 30);
            var before = new List<string>();
            int highest = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                before.Add(Rig.Bits(game.Crew.Crew[id].State) + game.Crew.PlaceOf(id));
                highest = System.Math.Max(highest, game.Crew.LevelOf(id));
            }

            Assert.That(highest, Is.GreaterThan(15), "they had trained with him");
            Begin(game, newGame);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                Assert.That(game.Crew.LevelOf(id), Is.EqualTo(game.Crew.Roster.TargetLevel(id, 0, 1)), "level of " + id);
                Assert.That(Rig.Bits(game.Crew.Crew[id].State) + game.Crew.PlaceOf(id), Is.EqualTo(before[id]), id + " stays where it is");
            }

            var was = new int[CrewRoster.Count];
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                was[id] = game.Crew.Crew[id].Emote;
            }

            for (int i = 0; i < 30; i++)
            {
                game.Tick(default);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    int emote = game.Crew.Crew[id].Emote;
                    Assert.That(emote == CrewEmote.Cheer && was[id] != CrewEmote.Cheer, Is.False, "nobody cheers for a level that was lost");
                    was[id] = emote;
                }
            }
        }

        /// <summary>The next runs are played at Tavi's new level, as far from it as those of any other Tavi of this level.</summary>
        /// <param name="newGame">After a reset; else after an Overdrive.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheNextRunIsAsEvenAsEver(bool newGame)
        {
            GameLoop game = Opened(24, 30);
            Begin(game, newGame);
            game.OpenHall("S1");
            int[] expected = LikeANewGame(game.Progress.runNumber);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                Assert.That(game.Crew.LevelOf(id), Is.LessThanOrEqualTo(expected[id]), "level of " + id);
            }
        }

        private static GameLoop Opened(int level, int run)
        {
            var game = new GameLoop(new ProgressData { level = level, runNumber = run, crew = 2 });
            game.OpenHall("S0");
            for (int i = 0; i < 60; i++)
            {
                game.Tick(default);
            }

            return game;
        }

        // What RunSession does with the saved game, and then with the crew.
        private static void Begin(GameLoop game, bool newGame)
        {
            game.Progress.level = 0;
            game.Progress.sparks = 0.0;
            game.Progress.overdrive = newGame ? 0 : 1;
            game.Progress.runNumber = newGame ? 0 : game.Progress.runNumber;
            game.Crew.BeginAnew(newGame);
        }

        // The levels of a crew that has only ever known a Tavi of level 0, at the same run, and one more: who has trained longer may be ahead.
        private static int[] LikeANewGame(int run)
        {
            GameLoop game = Opened(0, run);
            var levels = new int[CrewRoster.Count];
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                levels[id] = game.Crew.LevelOf(id) + 1;
            }

            return levels;
        }
    }
}
