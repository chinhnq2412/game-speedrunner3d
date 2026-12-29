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

        /// <summary>The zone of a head start, 2 or later; 0 or 1 for a run from the hall.</summary>
        public int StartZone;

        /// <summary>The crew setting: 0 off, 1 a few, 2 all.</summary>
        public int Crew;

        /// <summary>Seconds in the hall before Tavi goes.</summary>
        public float HallWait;

        /// <summary>
        /// Takes the prize on the first plaza, on the second or on the third one. Otherwise Tavi takes it on the last one of the course, whose
        /// gate is shut.
        /// </summary>
        public bool Banks, BanksSecond, BanksThird;

        /// <summary>Counts the run as a first visit with the fixed cast while its number is 1 or 2.</summary>
        public bool FirstVisits;

        /// <summary>Seconds to watch after the run has ended.</summary>
        public float Tail;

        /// <summary>The help options: slower dangers, and one free return.</summary>
        public bool CalmDangers, SafetyBar;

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

        /// <summary>Gets or sets the order at the arch of zone 3, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder3 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 3.</summary>
        public int[] SeenOrder3 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 3 as the panel asks for it.</summary>
        public int First3 { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 4, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder4 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 4.</summary>
        public int[] SeenOrder4 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 4 as the panel asks for it.</summary>
        public int First4 { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 5, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder5 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 5.</summary>
        public int[] SeenOrder5 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 5 as the panel asks for it.</summary>
        public int First5 { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 6, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder6 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 6.</summary>
        public int[] SeenOrder6 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 6 as the panel asks for it.</summary>
        public int First6 { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 7, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder7 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 7.</summary>
        public int[] SeenOrder7 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 7 as the panel asks for it.</summary>
        public int First7 { get; set; }

        /// <summary>Gets or sets the order at the arch of zone 8, -1 for Tavi; empty when nobody got there.</summary>
        public int[] ArchOrder8 { get; set; }

        /// <summary>Gets or sets the own log of the test at the arch of zone 8.</summary>
        public int[] SeenOrder8 { get; set; }

        /// <summary>Gets or sets who was first at the arch of zone 8 as the panel asks for it.</summary>
        public int First8 { get; set; }

        /// <summary>Gets or sets the zone Tavi had cleared at the end.</summary>
        public int ClearedZone { get; set; }

        /// <summary>Gets or sets whether the run ended with a prize.</summary>
        public bool WasBanked { get; set; }

        /// <summary>Gets or sets whether anybody, Tavi or a co-player, was ever behind the last plaza of the course.</summary>
        public bool BehindLast { get; set; }

        /// <summary>Gets or sets what the co-players on the last plaza had chosen at the end: how many bank, and how many go.</summary>
        public int BankedAtEnd { get; set; }

        /// <summary>Gets or sets how many had chosen to go on from the last plaza.</summary>
        public int GoAtEnd { get; set; }

        /// <summary>Gets or sets how many had been on the last plaza for 8 s at the end, and had chosen nothing.</summary>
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
        /// <summary>Seconds on a plaza after which a co-player must have chosen between the prize and the gate.</summary>
        public const float ChoosesWithin = 8f;

        /// <summary>Tavi's levels in the runs of the long tests.</summary>
        public static readonly int[] Levels = { 0, 1, 3, 8 };

        private const double LongestRun = 360.0;
        private static readonly string[] Spawns = { "S0", "S1", "S2" };
        private static List<CrewRunResult> _many;
        private static List<CrewRunResult> _closed, _shut;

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

        /// <summary>Gets the runs of <see cref="Many"/> on <see cref="Rig.ShutRoad"/>, where nobody gets past plaza 8. They are played once.</summary>
        public static IReadOnlyList<CrewRunResult> Shut
        {
            get
            {
                if (_shut == null)
                {
                    CourseMap road = Rig.ShutRoad;
                    _shut = PlayAll(Count, index =>
                    {
                        CrewRunPlan plan = PlanOf(index);
                        plan.Course = road;
                        return plan;
                    });
                }

                return _shut;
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

        /// <summary>
        /// Gives the plan of a seeded run: every level and every spawn. Every third run ends on the first plaza and every sixth on the
        /// second one; half of all runs go over the hill and through the alley behind it.
        /// </summary>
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
                BanksSecond = index % 6 == 1,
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
            progress.calmDangers = plan.CalmDangers;
            progress.safetyBar = plan.SafetyBar;
            progress.zones[0].visits = plan.FirstVisits ? plan.Run - 1 : 5;
            for (int zone = 1; zone < plan.StartZone; zone++)
            {
                progress.zones[zone - 1].cleared = true;
            }

            progress.medals = GearTable.HeadStartFee(Math.Max(1, plan.StartZone));
            return new GameLoop(progress, plan.Course);
        }

        /// <summary>Plays and watches a run.</summary>
        /// <param name="plan">The plan.</param>
        /// <returns>What happened.</returns>
        public static CrewRunResult Play(in CrewRunPlan plan)
        {
            GameLoop game = Game(plan);
            bool ahead = plan.StartZone > 1;
            if (ahead)
            {
                Assert.That(game.StartAt(plan.StartZone), Is.True, "the plan can pay its head start");
            }
            else
            {
                game.OpenHall(plan.Spawn);
            }

            // A build that is closed by a fence in the yard has no last plaza: then it is the third one, where nobody comes.
            AreaId last = LastPrize(game.Course);
            AreaId prize = plan.Banks ? AreaId.Plaza1 : plan.BanksSecond ? AreaId.Plaza2 : plan.BanksThird ? AreaId.Plaza3 : last;
            var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = prize, LooksRound = ahead ? plan.HallWait : 0f };
            string from = ahead ? "zone " + plan.StartZone : plan.Spawn;
            var watch = new CrewWatch(game, "run " + plan.Run + " level " + plan.Level + " " + from, ahead ? plan.StartZone : 0);
            var result = new CrewRunResult { Plan = plan, Watch = watch };
            var arch = new ArchLog(game, AreaId.Plaza1, watch.Starters[0]);
            var arch2 = new ArchLog(game, AreaId.Plaza2, watch.Starters[1]);
            var arch3 = new ArchLog(game, AreaId.Plaza3, watch.Starters[2]);
            var arch4 = new ArchLog(game, AreaId.Plaza4, watch.Starters[3]);
            var arch5 = new ArchLog(game, AreaId.Plaza5, watch.Starters[4]);
            var arch6 = new ArchLog(game, AreaId.Plaza6, watch.Starters[5]);
            var arch7 = new ArchLog(game, AreaId.Plaza7, watch.Starters[6]);
            var arch8 = new ArchLog(game, AreaId.Plaza8, watch.Starters[7]);
            var onLast = new float[CrewRoster.Count];
            double end = LongestRun;
            while (game.Time < end)
            {
                game.Tick(bot.Next());
                watch.Check();
                arch.Note(game);
                arch2.Note(game);
                arch3.Note(game);
                arch4.Note(game);
                arch5.Note(game);
                arch6.Note(game);
                arch7.Note(game);
                arch8.Note(game);
                result.BehindLast |= IsBehind(game, last);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    onLast[id] = IsOn(game, last, id) ? onLast[id] + GameLoop.Step : 0f;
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
            result.SeenOrder = arch.Seen.ToArray();
            result.First = game.Crew.FirstAtArch(AreaId.Zone1);
            result.ArchOrder2 = ToArray(game.Crew.Race.Order(2));
            result.SeenOrder2 = arch2.Seen.ToArray();
            result.First2 = game.Crew.FirstAtArch(AreaId.Zone2);
            result.ArchOrder3 = ToArray(game.Crew.Race.Order(3));
            result.SeenOrder3 = arch3.Seen.ToArray();
            result.First3 = game.Crew.FirstAtArch(AreaId.Zone3);
            result.ArchOrder4 = ToArray(game.Crew.Race.Order(4));
            result.SeenOrder4 = arch4.Seen.ToArray();
            result.First4 = game.Crew.FirstAtArch(AreaId.Zone4);
            result.ArchOrder5 = ToArray(game.Crew.Race.Order(5));
            result.SeenOrder5 = arch5.Seen.ToArray();
            result.First5 = game.Crew.FirstAtArch(AreaId.Zone5);
            result.ArchOrder6 = ToArray(game.Crew.Race.Order(6));
            result.SeenOrder6 = arch6.Seen.ToArray();
            result.First6 = game.Crew.FirstAtArch(AreaId.Zone6);
            result.ArchOrder7 = ToArray(game.Crew.Race.Order(7));
            result.SeenOrder7 = arch7.Seen.ToArray();
            result.First7 = game.Crew.FirstAtArch(AreaId.Zone7);
            result.ArchOrder8 = ToArray(game.Crew.Race.Order(8));
            result.SeenOrder8 = arch8.Seen.ToArray();
            result.First8 = game.Crew.FirstAtArch(AreaId.Zone8);
            result.ClearedZone = game.Rules.ClearedZone;
            result.WasBanked = game.Rules.WasBanked;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                bool there = IsOn(game, last, id);
                result.IdleAtEnd += onLast[id] > ChoosesWithin && game.Crew.ChoiceOf(id) == PlazaChoice.None ? 1 : 0;
                result.BankedAtEnd += there && game.Crew.ChoiceOf(id) == PlazaChoice.Bank ? 1 : 0;
                result.GoAtEnd += there && game.Crew.ChoiceOf(id) == PlazaChoice.Go ? 1 : 0;
            }

            return result;
        }

        /// <summary>Gives the last plaza where a run can end with the prize. Behind zone 9 lies the Crown, which has none.</summary>
        /// <param name="course">The road.</param>
        /// <returns>The plaza.</returns>
        public static AreaId LastPrize(CourseMap course)
        {
            return Road.Behind(Math.Max(3, Math.Min(Road.ZoneCount - 1, course.LastZone)));
        }

        private static bool IsOn(GameLoop game, AreaId plaza, int id)
        {
            return game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Area == plaza;
        }

        // Where the gate of the last plaza is shut its line ends the world.
        private static bool IsBehind(GameLoop game, AreaId plaza)
        {
            if (!game.Course.IsShut(plaza))
            {
                return false;
            }

            float end = game.Course.ToWorld(plaza, game.Course.Data(plaza).go.lineM, 0f).Z;
            bool behind = game.Tavi.State.Feet.Z > end;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                behind |= game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Feet.Z > end;
            }

            return behind;
        }

        // Who runs through the arch of a zone, in the order of the steps. A starter that was knocked out is not in this race any more, and
        // who is put down behind the arch for the next zone has not run through it.
        private sealed class ArchLog
        {
            private const float LongestStep = 1f;

            private readonly float _arch;
            private readonly List<int> _starters;
            private readonly float[] _before = new float[CrewRoster.Count];
            private readonly bool[] _out = new bool[CrewRoster.Count];

            public ArchLog(GameLoop game, AreaId plaza, List<int> starters)
            {
                _arch = game.Course.ToWorld(plaza, 0f, 0f).Z;
                _starters = starters;
            }

            public List<int> Seen { get; } = new List<int>();

            public void Note(GameLoop game)
            {
                if (_starters.Count == 0)
                {
                    return;
                }

                if (game.Tavi.State.Feet.Z >= _arch && !Seen.Contains(ArchRace.Tavi))
                {
                    Seen.Add(ArchRace.Tavi);
                }

                foreach (CrewPlacement placement in game.Placements)
                {
                    // A starter that begins its next run at a rest of this zone is not in this race any more either.
                    _out[placement.Id] |= placement.Reason == PlacementReason.LaterArrival && _starters.Contains(placement.Id);
                }

                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    float now = game.Crew.Crew[id].State.Feet.Z;
                    bool ran = _before[id] < _arch && now >= _arch && now - _before[id] < LongestStep;
                    _before[id] = now;
                    _out[id] |= game.Crew.IsKnockedOut(id);
                    if (ran && !_out[id] && _starters.Contains(id) && game.Crew.PlaceOf(id) != CrewPlace.Away && !Seen.Contains(id))
                    {
                        Seen.Add(id);
                    }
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
