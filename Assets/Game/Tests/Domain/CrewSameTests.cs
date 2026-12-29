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
        [TestCase("shut", 1, 0, "A2D08A938A1E4581", "FC5E7FDB01F46A86")]
        [TestCase("shut", 2, 0, "EA19A5F3D51F670A", "CABE4FF593389B3A")]
        [TestCase("shut", 1, 2, "2ED47340A84F2A1D", "25D460586E9B466E")]
        [TestCase("shut", 2, 2, "B49061B5A2D43F3A", "58E2046A44E42F75")]
        [TestCase("shut", 1, 3, "0624F32356089F02", "CCC5FBE673D3C6D1")]
        [TestCase("shut", 2, 3, "94A8EC16A10E364B", "9B220D0F3FEDD785")]
        [TestCase("open", 1, 0, "A2D08A938A1E4581", "FC5E7FDB01F46A86")]
        [TestCase("open", 2, 0, "EA19A5F3D51F670A", "CABE4FF593389B3A")]
        [TestCase("open", 2, 3, "0CF6B793FB514952", "76E55D3D904613B8")]
        [TestCase("closed", 1, 0, "A76E46DF8ADC094B", "D0EEE7BF082134BF")]
        [TestCase("closed", 2, 0, "54A3F78BC40B4C06", "D6D794434161D7EF")]
        [TestCase("closed", 2, 2, "1E2D0DA35662EBB3", "18B8285419F4E09D")]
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
