using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>What the coach marks ask for, UI_DESIGN.md 6.11: steps on keys, gaps that were jumped, and a gap that is near.</summary>
    public sealed class DeedsTests
    {
        private const float Tick = Rig.Step;

        /// <summary>A whole way through zone 1 crosses five gaps, one after the other. Each is near from 18 m before its edge until he lands.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(8)]
        [TestCase(20)]
        public void EveryGapCountsOnce(int level)
        {
            IslandData[] islands = Rig.Course.Data(AreaId.Zone1).islands;
            var game = new GameLoop(new ProgressData { level = level, runNumber = 9 });
            game.OpenHall("S0");
            var bot = new TaviBot(game, TaviStyle.Clean, 1);
            var deeds = new Deeds(Rig.Course.Data(AreaId.Zone1));
            int before = 0;
            while (game.Tavi.State.Area != AreaId.Plaza1 && game.Time < 90f)
            {
                game.Progress.level = level;
                game.Tick(bot.Next(), false);
                RunnerState tavi = game.Tavi.State;
                deeds.Follow(tavi, false);
                if (tavi.Area == AreaId.Zone1 && tavi.Grounded)
                {
                    Assert.That(deeds.GapsCleared, Is.EqualTo(tavi.Deck), "on island " + tavi.Deck);
                    bool near = tavi.Deck < islands.Length - 1 && islands[tavi.Deck].m[1] - tavi.M <= Deeds.GapFrom;
                    Assert.That(deeds.GapAhead, Is.EqualTo(near), "at m " + tavi.M);
                }
                else if (tavi.Mode == RunnerMode.Air && tavi.Area == AreaId.Zone1)
                {
                    Assert.That(deeds.GapAhead, Is.EqualTo(before < islands.Length - 1), "over the gap");
                    Assert.That(deeds.GapsCleared, Is.EqualTo(before), "he has not landed yet");
                }

                before = deeds.GapsCleared;
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza1), "he came through");
            Assert.That(deeds.GapsCleared, Is.EqualTo(islands.Length - 1));
            Assert.That(deeds.GapAhead, Is.False, "there is no gap on the plaza");
        }

        /// <summary>Whoever falls into the powder has jumped nothing, though he stands on an island again. The mark goes until he runs up once more.</summary>
        [Test]
        public void AFallIsNoJump()
        {
            var deeds = new Deeds(Rig.Course.Data(AreaId.Zone1));
            deeds.Follow(On(0, 25f, RunnerMode.Run), false);
            Assert.That(deeds.GapAhead, Is.True);
            deeds.Follow(On(0, 30.5f, RunnerMode.Air), false);
            Assert.That(deeds.GapAhead, Is.True);
            deeds.Follow(On(0, 31f, RunnerMode.Fallen), false);
            Assert.That(deeds.GapAhead, Is.False);
            deeds.Follow(On(1, 33f, RunnerMode.Scripted), false);
            deeds.Follow(On(1, 33f, RunnerMode.Run), false);
            Assert.That(deeds.GapsCleared, Is.EqualTo(0), "he was put there");
            deeds.Follow(On(1, 57f, RunnerMode.Run), false);
            deeds.Follow(On(1, 59f, RunnerMode.Air), false);
            deeds.Follow(On(2, 61f, RunnerMode.Run), false);
            Assert.That(deeds.GapsCleared, Is.EqualTo(1), "and this one he jumped");
        }

        /// <summary>A jump on the spot, a jump back, one in the hall and one on the hill are no gaps.</summary>
        [Test]
        public void OnlyAFartherIslandCounts()
        {
            var deeds = new Deeds(Rig.Course.Data(AreaId.Zone1));
            deeds.Follow(On(1, 40f, RunnerMode.Run), false);
            deeds.Follow(On(1, 41f, RunnerMode.Air), false);
            deeds.Follow(On(1, 42f, RunnerMode.Run), false);
            deeds.Follow(On(1, 31f, RunnerMode.Air), false);
            deeds.Follow(On(0, 29f, RunnerMode.Run), false);
            Assert.That(deeds.GapsCleared, Is.EqualTo(0));
            foreach (AreaId area in new[] { AreaId.Hall, AreaId.Zone2, AreaId.Zone3 })
            {
                RunnerState tavi = On(0, 20f, RunnerMode.Run);
                tavi.Area = area;
                deeds.Follow(tavi, false);
                Assert.That(deeds.GapAhead, Is.False, area.ToString());
                tavi.Mode = RunnerMode.Air;
                tavi.Grounded = false;
                deeds.Follow(tavi, false);
                Assert.That(deeds.GapAhead, Is.False, area.ToString());
            }

            deeds.Follow(On(3, 100f, RunnerMode.Run), false);
            Assert.That(deeds.GapsCleared, Is.EqualTo(0), "he came from another area");
        }

        /// <summary>Steps on keys count, also in the hall. Those in a Spin Ring do not: they take nobody anywhere.</summary>
        [Test]
        public void StepsAreSteps()
        {
            var deeds = new Deeds(Rig.Course.Data(AreaId.Zone1));
            deeds.NoteStep(On(0, 1f, RunnerMode.Run));
            deeds.NoteStep(On(0, 2f, RunnerMode.Run));
            Assert.That(deeds.StepsTaken, Is.EqualTo(2));
            deeds.NoteStep(On(0, 2f, RunnerMode.Ring));
            Assert.That(deeds.StepsTaken, Is.EqualTo(2));
        }

        /// <summary>The camera mark goes as the player turns the picture, and the answer is of this very step.</summary>
        [Test]
        public void TurningThePictureIsOfThisStep()
        {
            var deeds = new Deeds(Rig.Course.Data(AreaId.Zone1));
            deeds.Follow(On(0, 1f, RunnerMode.Run), true);
            Assert.That(deeds.ViewTurns, Is.True);
            deeds.Follow(On(0, 1f, RunnerMode.Air), false);
            Assert.That(deeds.ViewTurns, Is.False);
        }

        private static RunnerState On(int deck, float m, RunnerMode mode)
        {
            return new RunnerState { Area = AreaId.Zone1, Deck = deck, M = m, Mode = mode, Grounded = mode == RunnerMode.Run };
        }
    }
}
