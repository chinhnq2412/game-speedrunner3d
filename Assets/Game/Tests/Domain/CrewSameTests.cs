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
    /// The crew on the road up to plaza 3, held to the last bit: thirty runs with each crew setting and each kind of road, every drawn
    /// place and state of every step in one number. The numbers were written down on 27 December 2026 with the crew that knew only three
    /// zones. Whoever changes how the crew plays zones 1 to 3 on purpose writes down new ones: a case that fails names them.
    /// Those with a crew were written anew on 29 December 2026, when the camera began to look along the road: what it sees decides who may appear.
    /// </summary>
    public sealed class CrewSameTests
    {
        private const int Seeds = 30;
        private static readonly int[] Levels = { 0, 1, 3, 8, 12, 17, 34, 52 };

        // A float formula worked out with 64 bits in between ends in other last bits than one with 32: the Editor and a phone.
        private static float _big = 16777216f;

        /// <summary>The runs of one road and one setting give the number they gave before.</summary>
        /// <param name="road">"shut" at the third Go gate, "open" with every gate open, or "closed" at a fence in the yard.</param>
        /// <param name="crew">The crew setting.</param>
        /// <param name="start">Zone of a head start, or 0.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase("shut", 0, 0, "36DA49304149C02F", "25FDCB9C36420862")]
        [TestCase("shut", 1, 0, "97E55998C9EBEAF5", "04F5C39BB3437C25")]
        [TestCase("shut", 2, 0, "23D2E8B88D8CB917", "32720F88F75FCEBD")]
        [TestCase("shut", 1, 2, "09302C41C636DA19", "5C2B4142155B6C16")]
        [TestCase("shut", 2, 2, "8B3373D2A9DD7FA8", "EA749E8736B71BF3")]
        [TestCase("shut", 1, 3, "865C41C6F49F9380", "8EAFE8152019C362")]
        [TestCase("shut", 2, 3, "2EB03A74165D516C", "1CC5CE57E30578F3")]
        [TestCase("open", 1, 0, "97E55998C9EBEAF5", "04F5C39BB3437C25")]
        [TestCase("open", 2, 0, "23D2E8B88D8CB917", "32720F88F75FCEBD")]
        [TestCase("open", 2, 3, "2EB03A74165D516C", "1CC5CE57E30578F3")]
        [TestCase("closed", 1, 0, "FDFACF3C94B22635", "3564FD8A0D98F452")]
        [TestCase("closed", 2, 0, "CEDF15E89C014C39", "8EA5B4DFBCFA0386")]
        [TestCase("closed", 2, 2, "83B37442D1032446", "E2E9A6D12D17E57B")]
        public void TheOldRoadGivesTheSameNumbers(string road, int crew, int start, string editor, string phone)
        {
            CourseMap course = road == "shut" ? ShutBehindThree() : road == "open" ? Rig.OpenCourse() : Rig.ClosedCourse();
            var hashes = new ulong[Seeds];
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i => hashes[i] = Play(course, crew, start, i));
            ulong all = 14695981039346656037UL;
            foreach (ulong hash in hashes)
            {
                all = unchecked((all ^ hash) * 1099511628211UL);
            }

            bool wide = _big + 1f - _big > 0.5f;
            Assert.That(all.ToString("X16", CultureInfo.InvariantCulture), Is.EqualTo(wide ? editor : phone), wide ? "64 bits in between" : "32 bits");
        }

        // All eleven files with the third Go gate shut, also when the game has opened it.
        private static CourseMap ShutBehindThree()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 3;
            return new CourseMap(areas);
        }

        private static ulong Play(CourseMap course, int crew, int start, int index)
        {
            CrewRunPlan plan = CrewRuns.PlanOf(index);
            plan.Level = Math.Max(Levels[index % Levels.Length], start == 3 ? 8 : start == 2 ? 4 : 0);
            plan.Style = index % 5 == 4 ? TaviStyle.Resting : index % 7 == 3 ? TaviStyle.Clean : TaviStyle.Typical;
            plan.Crew = crew;
            plan.Course = course;
            plan.StartZone = start;
            GameLoop game = CrewRuns.Game(plan);
            if (start > 1)
            {
                game.StartAt(start);
            }
            else
            {
                game.OpenHall(plan.Spawn);
            }

            AreaId prize = plan.Banks ? AreaId.Plaza1 : plan.BanksSecond ? AreaId.Plaza2 : AreaId.Plaza3;
            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = prize, LooksRound = start > 1 ? 3f : 0f };
            ulong hash = 14695981039346656037UL;
            double end = 260.0;
            bool ended = false;
            while (game.Time < end)
            {
                game.Tick(bot.Next());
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
