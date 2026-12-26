using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>How one run is played.</summary>
    public struct CrewRunPlan
    {
        /// <summary>Number of the run: the seed of the crew and of the machine that plays Tavi.</summary>
        public int Run;

        /// <summary>Tavi's level at the gate.</summary>
        public int Level;

        /// <summary>Where the hall opens.</summary>
        public string Spawn;

        /// <summary>How Tavi is played.</summary>
        public TaviStyle Style;

        /// <summary>The crew setting: 0 off, 1 a few, 2 all.</summary>
        public int Crew;

        /// <summary>Seconds in the hall before Tavi goes.</summary>
        public float HallWait;

        /// <summary>Takes the prize on the plaza instead of going on.</summary>
        public bool Banks;

        /// <summary>Counts the run as a first visit with the fixed cast while its number is 1 or 2.</summary>
        public bool FirstVisits;

        /// <summary>Seconds to watch after the run has ended.</summary>
        public float Tail;

        /// <summary>The course; null for the one of this build.</summary>
        public CourseMap Course;
    }

    /// <summary>A played and watched run.</summary>
    public sealed class CrewRunResult
    {
        /// <summary>Gets or sets how it was played.</summary>
        public CrewRunPlan Plan { get; set; }

        /// <summary>Gets or sets what the watcher noted.</summary>
        public CrewWatch Watch { get; set; }

        /// <summary>Gets or sets the names for the result panel.</summary>
        public int[] RanWith { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 1, -1 for Tavi.</summary>
        public int[] ArchOrder { get; set; }

        /// <summary>Gets or sets the own log of the test: who was behind the arch line first, second and so on.</summary>
        public int[] SeenOrder { get; set; }

        /// <summary>Gets or sets who was first at the arch as the panel asks for it.</summary>
        public int First { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 2, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder2 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 2.</summary>
        public int[] SeenOrder2 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 2 as the panel asks for it.</summary>
        public int First2 { get; set; }

        /// <summary>Gets or sets the zone Tavi had cleared at the end.</summary>
        public int ClearedZone { get; set; }

        /// <summary>Gets or sets whether the run ended with a prize.</summary>
        public bool WasBanked { get; set; }

        /// <summary>Gets or sets whether anybody, Tavi or a co-player, was ever behind the second plaza.</summary>
        public bool BehindPlaza2 { get; set; }

        /// <summary>Gets or sets what the co-players on the second plaza had chosen at the end: how many bank, and how many go.</summary>
        public int BankedAtEnd { get; set; }

        /// <summary>Gets or sets how many had chosen to go on from the second plaza.</summary>
        public int GoAtEnd { get; set; }

        /// <summary>Gets or sets how many had been on the second plaza for 8 s at the end, and had chosen nothing.</summary>
        public int IdleAtEnd { get; set; }

        /// <summary>Gets or sets the farthest metre of zone 2 a co-player reached.</summary>
        public float FarthestInYard { get; set; }

        /// <summary>Gets or sets the simulated seconds.</summary>
        public double Seconds { get; set; }

        /// <summary>Gets or sets whether the run came to its end.</summary>
        public bool Ended { get; set; }
    }

    /// <summary>Plays runs of the whole game for the crew tests and for the crew report.</summary>
    public static class CrewRuns
    {
        /// <summary>Tavi's levels in the runs of the long tests.</summary>
        public static readonly int[] Levels = { 0, 1, 3, 8 };

        private const double LongestRun = 240.0;
        private const float ChoosesWithin = 8f;
        private static readonly string[] Spawns = { "S0", "S1", "S2" };
        private static List<CrewRunResult> _many;
        private static List<CrewRunResult> _closed;

        /// <summary>
        /// Gets the number of runs of the long tests: 200, or the number in the environment variable CREW_RUNS. The script
        /// domain_tests.sh asks for 1,000, the number of UNITY_PLAN.md 5.5; a test run in the Editor takes the short set.
        /// </summary>
        public static int Count => int.TryParse(Environment.GetEnvironmentVariable("CREW_RUNS"), out int count) && count > 0 ? count : 200;

        /// <summary>Gets the seeded runs of F2, F9 and F10. They are played once.</summary>
        public static IReadOnlyList<CrewRunResult> Many
        {
            get
            {
                if (_many == null)
                {
                    _many = PlayAll(Count, PlanOf);
                }

                return _many;
            }
        }

        /// <summary>
        /// Gets runs on <see cref="Rig.ClosedCourse"/>, an eighth of <see cref="Count"/>: a build that ends at a fence in the yard.
        /// </summary>
        public static IReadOnlyList<CrewRunResult> Closed
        {
            get
            {
                if (_closed == null)
                {
                    _closed = PlayAll(Count / 8, index =>
                    {
                        CrewRunPlan plan = PlanOf(index);
                        plan.Course = Rig.ClosedCourse();
                        return plan;
                    });
                }

                return _closed;
            }
        }

        /// <summary>
        /// Plays runs side by side, one on each core but two. A run shares nothing with another but the course, which nobody
        /// changes, so every run is the same as when it is played alone.
        /// </summary>
        /// <param name="count">Number of runs.</param>
        /// <param name="planOf">Gives the plan of a run by its number from 0.</param>
        /// <returns>The runs in the order of their numbers.</returns>
        public static List<CrewRunResult> PlayAll(int count, Func<int, CrewRunPlan> planOf)
        {
            // The shared course is made before the first thread asks for it.
            Assert.That(Rig.Course, Is.Not.Null);
            var runs = new CrewRunResult[count];
            var cores = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) };
            Parallel.For(0, count, cores, i => runs[i] = Play(planOf(i)));
            return new List<CrewRunResult>(runs);
        }

        /// <summary>Gives the plan of a seeded run: every level, every spawn, and every third run ends with the prize.</summary>
        /// <param name="index">Number of the run from 0.</param>
        /// <returns>The plan.</returns>
        public static CrewRunPlan PlanOf(int index)
        {
            return new CrewRunPlan
            {
                Run = index + 1,
                Level = Levels[index % Levels.Length],
                Spawn = Spawns[index / Levels.Length % Spawns.Length],
                Style = TaviStyle.Typical,
                Crew = 2,
                HallWait = 3f,
                Banks = index % 3 == 2,
                Tail = 20f
            };
        }

        /// <summary>Gives the plan of one of the twenty watched runs of F5: zone 1 at level 1 with the whole crew.</summary>
        /// <param name="index">Number of the run from 0.</param>
        /// <returns>The plan.</returns>
        public static CrewRunPlan WatchedPlan(int index)
        {
            return new CrewRunPlan { Run = index + 1, Level = 1, Spawn = "S0", Style = TaviStyle.Typical, Crew = 2, HallWait = 3f, Tail = 5f };
        }

        /// <summary>Makes a game that stands before its hall opens.</summary>
        /// <param name="plan">The plan.</param>
        /// <returns>The game.</returns>
        public static GameLoop Game(in CrewRunPlan plan)
        {
            var progress = new ProgressData { level = plan.Level, runNumber = plan.Run - 1, crew = plan.Crew };
            progress.zones[0].visits = plan.FirstVisits ? plan.Run - 1 : 5;
            return new GameLoop(progress, plan.Course);
        }

        /// <summary>Plays and watches a run.</summary>
        /// <param name="plan">The plan.</param>
        /// <returns>What happened.</returns>
        public static CrewRunResult Play(in CrewRunPlan plan)
        {
            GameLoop game = Game(plan);
            game.OpenHall(plan.Spawn);
            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = plan.Banks };
            var watch = new CrewWatch(game, "run " + plan.Run + " level " + plan.Level + " " + plan.Spawn);
            var result = new CrewRunResult { Plan = plan, Watch = watch };
            var seen = new List<int>();
            var seen2 = new List<int>();
            float arch = game.Course.ToWorld(AreaId.Plaza1, 0f, 0f).Z;
            float arch2 = game.Course.ToWorld(AreaId.Plaza2, 0f, 0f).Z;
            var onPlaza2 = new float[CrewRoster.Count];
            double end = LongestRun;
            while (game.Time < end)
            {
                game.Tick(bot.Next());
                watch.Check();
                NoteArch(game, watch, arch, watch.Starters[0], seen);
                NoteArch(game, watch, arch2, watch.Starters[1], seen2);
                result.BehindPlaza2 |= BehindPlaza2(game);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    onPlaza2[id] = OnPlaza2(game, id) ? onPlaza2[id] + GameLoop.Step : 0f;
                }

                result.FarthestInYard = Math.Max(result.FarthestInYard, FarthestInYard(game));
                if (!result.Ended && (game.Rules.Events & RunEvents.RunEnded) != 0)
                {
                    result.Ended = true;
                    result.RanWith = ToArray(game.Crew.RanWith);
                    end = game.Time + plan.Tail;
                }
            }

            result.Seconds = game.Time;
            result.ArchOrder = ToArray(game.Crew.Race.Order(1));
            result.SeenOrder = seen.ToArray();
            result.First = game.Crew.FirstAtArch(AreaId.Zone1);
            result.ArchOrder2 = ToArray(game.Crew.Race.Order(2));
            result.SeenOrder2 = seen2.ToArray();
            result.First2 = game.Crew.FirstAtArch(AreaId.Zone2);
            result.ClearedZone = game.Rules.ClearedZone;
            result.WasBanked = game.Rules.WasBanked;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                bool there = OnPlaza2(game, id);
                result.IdleAtEnd += onPlaza2[id] > ChoosesWithin && game.Crew.ChoiceOf(id) == PlazaChoice.None ? 1 : 0;
                result.BankedAtEnd += there && game.Crew.ChoiceOf(id) == PlazaChoice.Bank ? 1 : 0;
                result.GoAtEnd += there && game.Crew.ChoiceOf(id) == PlazaChoice.Go ? 1 : 0;
            }

            return result;
        }

        private static bool OnPlaza2(GameLoop game, int id)
        {
            return game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Area == AreaId.Plaza2;
        }

        private static bool BehindPlaza2(GameLoop game)
        {
            bool behind = game.Tavi.State.Area > AreaId.Plaza2;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                behind |= game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Area > AreaId.Plaza2;
            }

            return behind;
        }

        private static void NoteArch(GameLoop game, CrewWatch watch, float arch, List<int> starters, List<int> seen)
        {
            if (watch.SinceGate < 0f)
            {
                return;
            }

            if (game.Tavi.State.Feet.Z >= arch && !seen.Contains(ArchRace.Tavi))
            {
                seen.Add(ArchRace.Tavi);
            }

            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (starters.Contains(id) && game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Feet.Z >= arch && !seen.Contains(id))
                {
                    seen.Add(id);
                }
            }
        }

        private static float FarthestInYard(GameLoop game)
        {
            float farthest = 0f;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                RunnerState state = game.Crew.Crew[id].State;
                farthest = game.Crew.PlaceOf(id) != CrewPlace.Away && state.Area == AreaId.Zone2 ? Math.Max(farthest, state.M) : farthest;
            }

            return farthest;
        }

        private static int[] ToArray(IReadOnlyList<int> list)
        {
            var array = new int[list.Count];
            for (int i = 0; i < array.Length; i++)
            {
                array[i] = list[i];
            }

            return array;
        }
    }
}
