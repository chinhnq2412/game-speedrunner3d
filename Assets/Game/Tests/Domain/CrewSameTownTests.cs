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
    /// Belt Town and plaza 6, held to the last bit as <see cref="CrewSamePressTests"/> does it for zone 5: whole runs up to the prize of
    /// plaza 6, every place and state of every step in one number. The numbers were written down on 28 December 2026, before the crew's
    /// look ahead on the belts was made quicker: it finds the same way with less work. Whoever changes how zone 6 plays on purpose writes down new
    /// ones: a case that fails names them. Those with a crew were written anew twice the same day: nobody walks up to the first roller any more
    /// before it sets off, a newcomer out of a hatch counts the belt under Tavi too, and nobody brings its pace from the last run along. Then nobody
    /// steps aside before it outruns a belt, nobody turns round right before Tavi, and who cannot get to its place on the plaza takes another one.
    /// Those with a crew were written anew on 29 December 2026, when the camera began to look along the road: what it sees decides who may appear.
    /// </summary>
    public sealed class CrewSameTownTests
    {
        private const int Seeds = 30;
        private static readonly int[] Levels = { 12, 16, 22, 34, 52, 14, 28, 45 };

        // A float formula worked out with 64 bits in between ends in other last bits than one with 32: the Editor and a phone.
        private static float _big = 16777216f;

        /// <summary>The runs give the number they gave before.</summary>
        /// <param name="crew">The crew setting.</param>
        /// <param name="start">Zone of a head start, or 0 for a run from the hall.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase(0, 6, false, "7540971C1A12DA65", "D64DD726E5DC854F")]
        [TestCase(1, 6, false, "D9CC993EB553A219", "CB6F4C3B00F02A27")]
        [TestCase(2, 6, false, "4CB9281C91FFEA12", "64F8F61C19763547")]
        [TestCase(2, 6, true, "16DEDDC97402BDD1", "4B07A1A016F3C228")]
        [TestCase(2, 5, false, "A875BDE19F3DC236", "A65A10C2D152A293")]
        public void BeltTownGivesTheSameNumbers(int crew, int start, bool calm, string editor, string phone)
        {
            // With the gate of plaza 6 shut, also when the game has opened it.
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 6;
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
            Assert.That(came, Is.GreaterThan(Seeds / 3), "runs that come to plaza 6");
            Assert.That(all.ToString("X16", CultureInfo.InvariantCulture), Is.EqualTo(wide ? editor : phone), wide ? "64 bits in between" : "32 bits");
        }

        private static ulong Play(CourseMap course, int crew, int start, bool calm, int index, out bool came)
        {
            var plan = new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                Style = index % 5 == 4 ? TaviStyle.Resting : index % 7 == 3 ? TaviStyle.Clean : TaviStyle.Typical,
                StartZone = start,
                Crew = crew,
                HallWait = index % 3,
                CalmDangers = calm,
                Course = course
            };
            GameLoop game = CrewRuns.Game(plan);
            Assert.That(game.StartAt(start), Is.True);
            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = AreaId.Plaza6, LooksRound = plan.HallWait };
            ulong hash = 14695981039346656037UL;
            double end = 240.0;
            bool ended = false;
            came = false;
            while (game.Time < end)
            {
                game.Tick(bot.Next());
                came |= game.Tavi.State.Area == AreaId.Plaza6;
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
