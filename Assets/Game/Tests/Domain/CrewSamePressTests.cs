using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Press Hall and plaza 5, held to the last bit as <see cref="CrewSameAlleyTests"/> does it for zone 4: whole runs up to the prize of
    /// plaza 5, every place and state of every step in one number. The numbers were written down on 28 December 2026, before zone 6 came.
    /// Whoever changes how zone 5 plays on purpose writes down new ones: a case that fails names them. The two from the hall were written anew on
    /// the same day, for the same reason as in <see cref="OldRoadTests"/>: the order of obstacles that begin at the same place.
    /// Those with a crew were written anew on 29 December 2026, when the camera began to look along the road: what it sees decides who may appear.
    /// </summary>
    public sealed class CrewSamePressTests
    {
        private const int Seeds = 30;
        private static readonly int[] Levels = { 9, 12, 16, 22, 34, 52, 10, 26 };

        // A float formula worked out with 64 bits in between ends in other last bits than one with 32: the Editor and a phone.
        private static float _big = 16777216f;

        /// <summary>The runs give the number they gave before.</summary>
        /// <param name="crew">The crew setting.</param>
        /// <param name="start">Zone of a head start, or 0 for a run from the hall.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase(0, 5, false, "556E0B29297B1625", "C2BAE2763A390031")]
        [TestCase(1, 5, false, "D80FF0C469A7717B", "03324FB27AB9DE2F")]
        [TestCase(2, 5, false, "D9288AF52FF5F84B", "D0B57E2E0B4EB510")]
        [TestCase(2, 5, true, "3FD8F6450B7FE3D5", "E70FD7FE0EC16D5E")]
        [TestCase(1, 0, false, "475DEB351FA9C6ED", "813E14AE1B38DF9F")]
        [TestCase(2, 0, false, "2976535FFD6D4268", "DF24A0D8174FAF3A")]
        public void ThePressHallGivesTheSameNumbers(int crew, int start, bool calm, string editor, string phone)
        {
            // With the gate of plaza 5 shut, also when the game has opened it.
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 5;
            var course = new CourseMap(areas);
            var hashes = new ulong[Seeds];
            int came = 0;
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                hashes[i] = Play(course, crew, start, calm, i, out bool there);
                System.Threading.Interlocked.Add(ref came, there ? 1 : 0);
            });
            ulong all = 14695981039346656037UL;
            foreach (ulong hash in hashes)
            {
                all = unchecked((all ^ hash) * 1099511628211UL);
            }

            bool wide = _big + 1f - _big > 0.5f;
            Assert.That(came, Is.GreaterThan(Seeds / 3), "runs that come to plaza 5");
            Assert.That(all.ToString("X16", CultureInfo.InvariantCulture), Is.EqualTo(wide ? editor : phone), wide ? "64 bits in between" : "32 bits");
        }

        private static ulong Play(CourseMap course, int crew, int start, bool calm, int index, out bool came)
        {
            var plan = new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                Spawn = index % 3 == 0 ? "S0" : index % 3 == 1 ? "S1" : "S2",
                Style = index % 5 == 4 ? TaviStyle.Resting : index % 7 == 3 ? TaviStyle.Clean : TaviStyle.Typical,
                StartZone = start,
                Crew = crew,
                HallWait = index % 3,
                CalmDangers = calm,
                Course = course
            };
            GameLoop game = CrewRuns.Game(plan);
            if (start > 1)
            {
                Assert.That(game.StartAt(start), Is.True);
            }
            else
            {
                game.OpenHall(plan.Spawn);
            }

            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = AreaId.Plaza5, LooksRound = start > 1 ? plan.HallWait : 0f };
            ulong hash = 14695981039346656037UL;
            double end = 360.0;
            bool ended = false;
            came = false;
            while (game.Time < end)
            {
                game.Tick(bot.Next());
                came |= game.Tavi.State.Area == AreaId.Plaza5;
                Add(ref hash, game.Tavi.State);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    CrewView view = game.Crew.Crew[id];
                    Add(ref hash, view.State);
                    Add(ref hash, (view.Drawn ? 1 : 0) + ((int)view.Label * 10) + ((int)view.Rank * 100) + (view.Emote * 1000));
                    Add(ref hash, (int)game.Crew.PlaceOf(id) + ((int)game.Crew.StateOf(id) * 10) + ((int)game.Crew.ChoiceOf(id) * 1000) + (game.Crew.LevelOf(id) * 10000));
                }

                if (!ended && (game.Rules.Events & RunEvents.RunEnded) != 0)
                {
                    ended = true;
                    end = game.Time + 12.0;
                }
            }

            foreach (int id in game.Crew.RanWith)
            {
                Add(ref hash, id);
            }

            return hash;
        }

        private static void Add(ref ulong hash, in RunnerState state)
        {
            Add(ref hash, state.Feet.X);
            Add(ref hash, state.Feet.Y);
            Add(ref hash, state.Feet.Z);
            Add(ref hash, state.Velocity.X);
            Add(ref hash, state.Velocity.Y);
            Add(ref hash, state.Velocity.Z);
            Add(ref hash, state.Yaw);
            Add(ref hash, state.M);
            Add(ref hash, state.U);
            Add(ref hash, (int)state.Mode + ((int)state.Area * 10) + (state.Deck * 1000) + (state.Grounded ? 100000 : 0));
        }

        private static void Add(ref ulong hash, float value)
        {
            Add(ref hash, BitConverter.ToInt32(BitConverter.GetBytes(value), 0));
        }

        private static void Add(ref ulong hash, int value)
        {
            hash = unchecked((hash ^ (uint)value) * 1099511628211UL);
        }
    }
}
