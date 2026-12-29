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
    /// Zone 7 with plaza 7, and the road under the bolsters with plaza 8, held to the last bit as <see cref="CrewSameTownTests"/> does it for zone 6.
    /// All were written down on 28 December 2026, when the crew ran over the falling bridge and under the bolsters. Whoever changes on purpose how
    /// one of them plays writes down new ones: a case that fails names them.
    /// Those with a crew were written anew on 29 December 2026, when the camera began to look along the road: what it sees decides who may appear.
    /// </summary>
    public sealed class CrewSameSwingTests
    {
        private const int Seeds = 30;
        private static readonly int[] Levels = { 29, 36, 26, 48, 34, 60, 42, 30 };

        // A float formula worked out with 64 bits in between ends in other last bits than one with 32: the Editor and a phone.
        private static float _big = 16777216f;

        /// <summary>The runs give the number they gave before.</summary>
        /// <param name="zone">Zone of the head start; its plaza is the last one.</param>
        /// <param name="crew">The crew setting.</param>
        /// <param name="calm">With calm dangers.</param>
        /// <param name="editor">The number with 64 bits in between.</param>
        /// <param name="phone">The number with 32 bits.</param>
        [TestCase(7, 0, false, "912C1C1BBB1C3941", "48B54EECFABCFF44")]
        [TestCase(7, 1, false, "3083729884523D56", "B27C7FA109CDA85F")]
        [TestCase(7, 2, false, "E94A865F87257EB0", "845932F52E5BEF99")]
        [TestCase(8, 0, false, "C06ACA977AEE9E4D", "C0B42D709EA5DFB6")]
        [TestCase(8, 1, false, "ED909923E11D8FF1", "22E78C892DE26016")]
        [TestCase(8, 2, false, "20030A98EF5BE19C", "FDCDB2E35355FCC9")]
        [TestCase(8, 2, true, "58DF56E340B71BB8", "55339FAACD47780E")]
        public void TheLateZonesGiveTheSameNumbers(int zone, int crew, bool calm, string editor, string phone)
        {
            // With the gate of its plaza shut, also when the game has opened it.
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = zone;
            var course = new CourseMap(areas);
            var hashes = new ulong[Seeds];
            int came = 0;
            Parallel.For(0, Seeds, new ParallelOptions { MaxDegreeOfParallelism = 4 }, i =>
            {
                hashes[i] = Play(course, zone, crew, calm, i, out bool there);
                System.Threading.Interlocked.Add(ref came, there ? 1 : 0);
            });
            ulong all = 14695981039346656037UL;
            foreach (ulong hash in hashes)
            {
                all = unchecked((all ^ hash) * 1099511628211UL);
            }

            bool wide = _big + 1f - _big > 0.5f;
            Assert.That(came, Is.GreaterThan(Seeds / 3), "runs that come to the plaza");
            Assert.That(all.ToString("X16", CultureInfo.InvariantCulture), Is.EqualTo(wide ? editor : phone), wide ? "64 bits in between" : "32 bits");
        }

        private static ulong Play(CourseMap course, int zone, int crew, bool calm, int index, out bool came)
        {
            var plan = new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                Style = index % 5 == 4 ? TaviStyle.Resting : index % 7 == 3 ? TaviStyle.Clean : TaviStyle.Typical,
                StartZone = zone,
                Crew = crew,
                HallWait = index % 3,
                CalmDangers = calm,
                Course = course
            };
            GameLoop game = CrewRuns.Game(plan);
            Assert.That(game.StartAt(zone), Is.True);
            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = Road.Behind(zone), LooksRound = plan.HallWait };
            ulong hash = 14695981039346656037UL;
            double end = 240.0;
            bool ended = false;
            came = false;
            while (game.Time < end)
            {
                RunnerState tavi = game.Tavi.State;
                game.Tick(tavi.Area == AreaId.Zone7 ? AlongTheLine(game.Course, tavi) : bot.Next());
                came |= game.Tavi.State.Area == Road.Behind(zone);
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

        // Along the middle of the bridge, which winds, without a stop.
        private static RunnerInput AlongTheLine(CourseMap course, in RunnerState tavi)
        {
            float ahead = tavi.M + 0.5f + (0.15f * Math.Max(0f, tavi.Velocity.Z));
            V3 goal = course.ToWorld(tavi.Area, ahead, course.CentreU(tavi.Area, ahead));
            float x = goal.X - tavi.Feet.X, z = goal.Z - tavi.Feet.Z;
            float length = (float)Math.Sqrt((x * x) + (z * z));
            return new RunnerInput { MoveX = x / length, MoveZ = z / length };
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
