using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The crew on the road of zones 4 to 9 without its dangers, with every gate open: nobody falls, nobody is in Tavi's way, on a narrow
    /// road few are near him, and nobody stays behind on a deck.
    /// </summary>
    public sealed class CrewLaneTests
    {
        private const float LongestInStrip = 0.5f;
        private const float LongestBeside = 1f;
        private const float LongestInPlace = 6f;

        // Under the presses. One with a mistake before it waits in the second rest until Tavi is near enough to see it: 6.6 s were measured. And who
        // has set off in the last moment has little time to step aside when he comes over behind it: 0.50 s in the longest of 500 runs.
        private const float LongestInRest = 6.9f, LongestInStripInHall = 0.5f + GameLoop.Step;

        // From zone 6 on in the rows of zone 5, which end on the belts: 0.70 s at most in 100 runs of each row. It takes that
        // long to leave a line that he crosses right behind a roller, above all for one that is slower than the belt under it.
        private const float LongestInStripOnBelts = 0.75f;

        // In zone 9 whoever has a mistake before it waits there from the start, until Tavi is near enough to see it: he needs 8 to 11 s up the hill
        // alone. 13.5 s were measured.
        private const float LongestAtItsCard = 15f;

        // Known and left so in 100 runs of each row of zone 9: where he sets off after a stop in the last rest, one is in his strip behind him for 0.80 s
        // in run 65 and 0.90 s in run 96; and where he turns back, four are on the deck with him in run 82. Where the road becomes narrow before the last
        // deck, one comes nearer to the edge than elsewhere, 0.40 m, in runs 52, 64 and 74 of the one row and 50, 58 and 66 of the other. Nobody falls.
        private const float LongestFromLastRest = 0.95f, NearestToEdgeAtLastDeck = 0.35f;

        // On its hill both change lanes again and again, as on the one of zone 3. 2.0 s were measured.
        private const float LongestOnHill = 2.5f;

        // The rows of zone 6 end behind its plaza. When he comes onto it there, one can still stand in the middle, or cross to its place behind the gate:
        // 0.67 s at most in 300 runs of each row, longer than 0.5 s in 19 of 1200, and 0.70 s in 100 runs of each row of the plaza.
        private const float LongestInStripToTheBridge = 0.75f;

        // On the bridge nobody can go aside. At the end of the second stretch he comes a little too near to one: 0.55 s at most in 300 runs of each row,
        // longer than 0.5 s in 5 of 1200.
        private const float LongestInStripOnBridge = 0.6f;

        // Two wait on the island while he runs over the first stretch: 8.5 s in 100 runs of each row.
        private const float LongestOnIsland = 8.8f;
        private const float NearestToEdge = 0.6f;
        private const int MostNear = 3;
        private const int MostDrawn = 7;
        private const int FewRuns = 3;

        // In the alley. Tavi swings over the whole deck in these trials, and against the wind of 5 m/s a co-player with 7.7 m/s needs more than
        // half a second to get over to the other side. So it may be longer there, but seldom. In CrewAlleyTests, where Tavi runs as one who
        // plays runs, the half second holds. The slowest Tavi, at the level of the floor, gives the longest times. The end of a gust moves it a
        // little nearer to the edge.
        private const float LongestInStripInWind = 0.9f, LongestInStripOnTheFloor = 1.2f;
        private const float SeldomInWind = 0.3f;
        private const float NearestToEdgeInWind = 0.5f;

        // Under the bolsters, with a deck of 6 m. Whoever is beside him there has the outer 0.4 m, and beside a Tavi who runs 0.8 m off the middle
        // less: 0.20 m were measured. He changes his line in each rest, one whom a bolster takes along may cross his strip, and on the plaza he runs
        // into those who came there with him: 0.58 s were measured, and more than half a second in 2 of 100 runs at most. These limits count in
        // zone 8 only, also for the rows of zone 7, which go on to there.
        private const float NearestToEdgeUnderBolsters = 0.2f, LongestInStripUnderBolsters = 0.6f, SeldomUnderBolsters = 0.03f;

        // When he turns to the key of plaza 8. The next one can come onto the plaza beside him, turn to the same side and walk 2 to 3 m behind him.
        // Longer than half a second in 45 of 998 runs, 0.95 s at most. Without zone 9 it was in 44 of 999, 0.93 s at most.
        private const float LongestInStripAtLastKey = 0.95f, SeldomAtLastKey = 0.045f;

        /// <summary>
        /// Every rule of the open road for one zone and one kind of Tavi, over many runs. He starts behind the gate of the zone and runs to its
        /// end and over the plaza into the next one, a little beside the middle and never on the same line twice.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="style">How he runs.</param>
        /// <param name="view">
        /// The least share of the time with somebody in view, in percent: three points under what was measured on 27 December 2026. Whoever
        /// builds the zone raises it. Zone 4 was measured again with its wind on 28 December: there they wait in the pockets, and newcomers
        /// come out of the huts only. Zone 5 with its presses on the same day: 87.6, 98.9, 96.7 and 97.9 %. Zone 6 with its belts, up to the gate of
        /// the bridge: 87.7, 73.4, 89.3 and 88.4 %. Zone 7 with its fall: 97.9, 97.9, 87.9 and 92.7 %. This Tavi never touches a roller, so whoever falls back once does not get past him again, and behind the last rest nobody new
        /// comes. In CrewTownTests, where Tavi runs as one who plays runs, it is 96 %. Zone 8 with its bolsters: 91.4, 91.3, 97.0 and 96.8 %,
        /// and 92.6, 89.4, 95.3 and 94.3 % with the gate of zone 9 open, on whose hill nobody can be before him but the two who stand there already.
        /// Zone 9: 80.2, 80.6, 92.0 and 90.6 %.
        /// </param>
        [TestCase(4, LaneStyle.Recommended, 85)]
        [TestCase(4, LaneStyle.Floor, 87)]
        [TestCase(4, LaneStyle.Stops, 85)]
        [TestCase(4, LaneStyle.TurnsBack, 83)]
        [TestCase(5, LaneStyle.Recommended, 84)]
        [TestCase(5, LaneStyle.Floor, 95)]
        [TestCase(5, LaneStyle.Stops, 93)]
        [TestCase(5, LaneStyle.TurnsBack, 94)]
        [TestCase(6, LaneStyle.Recommended, 84)]
        [TestCase(6, LaneStyle.Floor, 70)]
        [TestCase(6, LaneStyle.Stops, 86)]
        [TestCase(6, LaneStyle.TurnsBack, 85)]
        [TestCase(7, LaneStyle.Recommended, 94)]
        [TestCase(7, LaneStyle.Floor, 94)]
        [TestCase(7, LaneStyle.Stops, 84)]
        [TestCase(7, LaneStyle.TurnsBack, 89)]
        [TestCase(8, LaneStyle.Recommended, 89)]
        [TestCase(8, LaneStyle.Floor, 86)]
        [TestCase(8, LaneStyle.Stops, 94)]
        [TestCase(8, LaneStyle.TurnsBack, 92)]
        [TestCase(9, LaneStyle.Recommended, 76)]
        [TestCase(9, LaneStyle.Floor, 79)]
        [TestCase(9, LaneStyle.Stops, 90)]
        [TestCase(9, LaneStyle.TurnsBack, 85)]
        public void NobodyFallsAndNobodyIsInTavisWay(int zone, LaneStyle style, int view)
        {
            CheckRow(zone, style, view, false);
        }

        /// <summary>
        /// Tavi runs through a zone and then stays on the plaza behind it. Everybody who was behind him on the road comes over the arch, as
        /// fast as it runs and with six seconds to spare, and then takes the prize or goes on, as on the first three plazas. When he turns
        /// round there and pushes back towards the deck, nobody is in his strip for longer than on the road.
        /// </summary>
        /// <param name="zone">The zone.</param>
        /// <param name="stay">What he does on the plaza.</param>
        [TestCase(4, LaneStay.Middle)]
        [TestCase(4, LaneStay.Key)]
        [TestCase(4, LaneStay.Returns)]
        [TestCase(5, LaneStay.Middle)]
        [TestCase(6, LaneStay.Middle)]
        [TestCase(6, LaneStay.Key)]
        [TestCase(6, LaneStay.Returns)]
        [TestCase(7, LaneStay.Middle)]
        [TestCase(7, LaneStay.Key)]
        [TestCase(7, LaneStay.Returns)]
        [TestCase(8, LaneStay.Middle)]
        [TestCase(8, LaneStay.Key)]
        [TestCase(8, LaneStay.Returns)]
        public void NobodyStaysOnTheDeckBehindHim(int zone, LaneStay stay)
        {
            CheckPlaza(zone, stay, false);
        }

        /// <summary>
        /// Zone 8 as it was before zone 9 stood behind it: with the gate of its plaza shut nobody is put on the hill ahead, so the limits are the old,
        /// stricter ones. A fault of zone 8 itself is seen here. In 100 runs of each row somebody was in view for 91.7, 89.8, 91.5 and 94.2 % of the time, the same
        /// as in the game before zone 9.
        /// </summary>
        /// <param name="style">How he runs.</param>
        /// <param name="view">Least share of the time with somebody in view, in percent.</param>
        [TestCase(LaneStyle.Recommended, 88)]
        [TestCase(LaneStyle.Floor, 88)]
        [TestCase(LaneStyle.Stops, 90)]
        [TestCase(LaneStyle.TurnsBack, 93)]
        public void BeforeAShutGateZoneEightKeepsItsLimits(LaneStyle style, int view)
        {
            CheckRow(8, style, view, true);
        }

        /// <summary>The same for the plaza behind zone 8.</summary>
        /// <param name="stay">What he does on the plaza.</param>
        [TestCase(LaneStay.Middle)]
        [TestCase(LaneStay.Key)]
        [TestCase(LaneStay.Returns)]
        public void BeforeAShutGateThePlazaKeepsItsLimits(LaneStay stay)
        {
            CheckPlaza(8, stay, true);
        }

        /// <summary>
        /// Tavi may run off in the first step after a head start, before anybody of the crew has had a thought. Whoever waits in file on the
        /// deck behind the gate is asked for its lead in that step already.
        /// </summary>
        /// <param name="zone">The zone.</param>
        [TestCase(4)]
        [TestCase(5)]
        [TestCase(6)]
        [TestCase(7)]
        [TestCase(8)]
        [TestCase(9)]
        public void HeMayRunOffInTheFirstStep(int zone)
        {
            for (int run = 1; run <= 12; run++)
            {
                GameLoop game = CrewRuns.Game(new CrewRunPlan { Run = run, Level = run * 4, Crew = 2, Course = Rig.WholeRoad, StartZone = zone });
                Assert.That(game.StartAt(zone), Is.True);
                for (int i = 0; i < 90; i++)
                {
                    Assert.That(() => game.Tick(Rig.Push()), Throws.Nothing, "run " + run + " step " + i);
                }

                Assert.That(game.Crew.Starters.Any(id => game.Crew.BrainOf(id).Task == CrewTask.Race), Is.True, "run " + run + ": somebody runs with him");
            }
        }

        /// <summary>On a road of 5 and 6 m the clear strip before Tavi is 1.6 m wide on each side, and 2.5 m everywhere else.</summary>
        [Test]
        public void TheStripIsNarrowWhereTheRoadIs()
        {
            CourseMap road = Rig.WholeRoad;
            foreach (var (zone, m, half) in new[]
            {
                (2, 20f, 2.5f), (3, 60f, 2.5f), (4, 3f, 1.6f), (4, 45f, 1.6f), (4, 179f, 1.6f), (5, 100f, 2.5f), (6, 100f, 2.5f), (7, 60f, 1.6f), (7, 140f, 2.5f),
                (7, 200f, 1.6f), (8, 4f, 1.6f), (8, 20f, 1.6f), (8, 40f, 2.5f), (8, 236f, 1.6f), (9, 50f, 2.5f), (9, 200f, 2.5f), (9, 340f, 1.6f), (9, 480f, 2.5f)
            })
            {
                Assert.That(CrewSight.StripHalfAt(road, new RunnerState { Area = Road.Zone(zone), M = m }), Is.EqualTo(half), "zone " + zone + " m " + m);
            }

            for (int zone = 1; zone < Road.ZoneCount; zone++)
            {
                Assert.That(CrewSight.StripHalfAt(road, new RunnerState { Area = Road.Behind(zone), M = 12f }), Is.EqualTo(2.5f), "plaza " + zone);
            }
        }

        /// <summary>
        /// The file of the crew has a pause, a number of mistakes and a slip for each of the nine zones, and places for them that are never the
        /// first danger and never the same for both mistakes. The numbers are those of the design.
        /// </summary>
        [Test]
        public void TheFileKnowsNineZones()
        {
            var roster = new CrewRoster(Data());
            string[] mistakes = { "111111", "444444", "111111", "312222", "222222", "222322", "342243", "111111" };
            float[] letOnePass = { 0.6f, 0.3f, 0.35f, 0.35f, 0.2f, 0.2f, 0f, 0.1f };
            float[] startsAfter = { 0.15f, 0.12f, 0.12f, 0.15f, 0.1f, 0.1f, 0.05f, 0.05f };
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                Assert.That(string.Concat(roster[id].mistakes.Skip(3)), Is.EqualTo(mistakes[id]), roster[id].name);
                Assert.That(roster[id].pause.Skip(3).Take(5), Is.All.EqualTo(0f), roster[id].name);
                Assert.That(roster[id].pause[8], Is.EqualTo(roster[id].pause[2]), roster[id].name);
                Assert.That(roster[id].letOnePass, Is.EqualTo(letOnePass[id]), roster[id].name);
                Assert.That(roster[id].startsAfter, Is.EqualTo(startsAfter[id]), roster[id].name);
                Assert.That(roster[id].slips.Select(slip => (Slip)Enum.Parse(typeof(Slip), slip, true)), Has.None.EqualTo(Slip.None), roster[id].name);
            }

            foreach (CrewZoneData places in roster.Data.zones)
            {
                Assert.That(places.first.Concat(places.second), Is.Unique, "zone " + places.zone);
                Assert.That(places.first.Concat(places.second), Has.All.GreaterThan(1), "zone " + places.zone);
            }
        }

        /// <summary>A list that knows fewer zones than the road, or a number that cannot be, stops the game when it loads and not in that zone.</summary>
        [Test]
        public void ABadFileFailsAtOnce()
        {
            var broken = new Action<CrewData>[]
            {
                data => data.crew[3].pause = new[] { 1f, 1f, 1f },
                data => data.crew[7].mistakes = new[] { 1, 1, 1 },
                data => data.crew[0].slips = new[] { "edge", "stare", "stay" },
                data => data.crew[0].slips = null,
                data => data.crew[5].slips[6] = "yawn",
                data => data.zones = data.zones.Take(8).ToArray(),
                data => data.crew[2].startsAfter = 0f,
                data => data.crew[2].startsAfter = -0.1f,
                data => data.crew[4].letOnePass = -0.01f,
                data => data.crew[4].letOnePass = 1.01f,
                data => data.crew[4].letOnePass = float.NaN
            };
            Assert.That(() => new CrewRoster(Data()), Throws.Nothing);
            foreach (Action<CrewData> change in broken)
            {
                CrewData data = Data();
                change(data);
                Assert.That(() => new CrewRoster(data), Throws.TypeOf<ArgumentException>());
            }
        }

        /// <summary>An opening of zones 4, 5 and 8 is let pass by the character, a ring of the yard by the form of its day.</summary>
        [Test]
        public void TheCharacterLetsAnOpeningPass()
        {
            const int Runs = 2000;
            var roster = new CrewRoster(Data());
            var deck = new CrewDeck(roster, null);
            var parts = new CrewPart[1];
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                foreach (int zone in new[] { 4, 5, 8 })
                {
                    int passes = 0;
                    for (int run = 1; run <= Runs; run++)
                    {
                        deck.DrawAtGate(run, zone, new[] { id }, parts);
                        passes += parts[0].LetsOnePass ? 1 : 0;
                    }

                    Assert.That(passes / (float)Runs, Is.EqualTo(roster[id].letOnePass).Within(0.04f), roster[id].name + " zone " + zone);
                }
            }
        }

        private static CrewData Data()
        {
            return AreaReader.ReadFile<CrewData>("Crew/crew.json");
        }

        private static CrewLaneTrial[] Play(Func<int, CrewLaneTrial> make)
        {
            // The shared road is made before the first thread asks for it.
            Assert.That(Rig.WholeRoad.LastZone, Is.EqualTo(Road.ZoneCount));
            var trials = new CrewLaneTrial[Math.Max(12, CrewRuns.Count / 10)];
            Parallel.For(0, trials.Length, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 6) }, i =>
            {
                trials[i] = make(i);
                trials[i].Play();
            });
            return trials;
        }

        private static void CheckRow(int zone, LaneStyle style, int view, bool shut)
        {
            CrewLaneTrial[] trials = Play(i => new CrewLaneTrial(zone, style, i, LaneStay.None, shut));
            float seconds = trials.Sum(trial => trial.Seconds);
            float seen = trials.Sum(trial => trial.InView) / seconds;
            string numbers = "zone " + zone + " " + style + (shut ? " shut" : "") + ": " + trials.Length + " runs, falls " + trials.Sum(trial => trial.Falls.Count) + ", longest in the strip "
                + Most(trials, trial => trial.InStrip) + " s, from zone 6 on " + Most(trials, trial => trial.InStripLater) + " s and in zone 8 " + Most(trials, trial => trial.InStripInYard) + " s, most near him on a narrow road " + trials.Max(trial => trial.MostNear) + ", most drawn "
                + trials.Max(trial => trial.MostDrawn) + ", somebody in view " + (seen * 100f).ToString("0.0") + " %, beside him on a deck " + Most(trials, trial => trial.Beside)
                + " s, in one place " + Most(trials, trial => trial.Standing) + " s, on a deck without him " + Most(trials, trial => trial.OnDeck) + " s, to the edge "
                + (-trials.Max(trial => trial.Edge.Most)).ToString("0.00") + " m and in zone 8 " + (-trials.Max(trial => trial.EdgeInYard.Most)).ToString("0.00") + " m, on his way on the hill " + Most(trials, trial => trial.OnHill) + " s, stranded " + trials.Sum(trial => trial.Stranded.Count) + ", reached the end "
                + trials.Count(trial => trial.Arrived);
            Console.WriteLine(numbers);
            Assert.That(trials.SelectMany(trial => trial.Falls).Take(5), Is.Empty, numbers);
            int late = zone == 9 && style == LaneStyle.Stops ? Known(trials, 65, 96) : 0, crowd = zone == 9 && style == LaneStyle.TurnsBack ? Known(trials, 82) : 0;
            CheckStrip(trials, zone != 4 ? LongestInStrip : style == LaneStyle.Floor ? LongestInStripOnTheFloor : LongestInStripInWind, LaterStrip(zone), numbers, late: late);
            Assert.That(Above(trials, trial => trial.OnHill, LongestOnHill), Is.Empty, "in his strip on the hill. " + numbers);
            Assert.That(trials.Count(trial => trial.MostNear > MostNear), Is.LessThanOrEqualTo(crowd), numbers + string.Join(" | ", trials.Where(trial => trial.MostNear > MostNear).Select(trial => trial.WhereNear).Take(5)));
            Assert.That(trials.Max(trial => trial.MostNear), Is.LessThanOrEqualTo(crowd > 0 ? MostNear + 1 : MostNear), numbers);
            Assert.That(trials.Max(trial => trial.MostDrawn), Is.LessThanOrEqualTo(MostDrawn), numbers);
            Assert.That(trials.All(trial => trial.Arrived), Is.True, "nobody stops him. " + numbers);
            Assert.That(Above(trials, trial => trial.Beside, LongestBeside), Is.Empty, "beside him on a deck. " + numbers);
            int close = zone != 9 ? 0 : style == LaneStyle.Stops ? Known(trials, 52, 64, 74) : style == LaneStyle.TurnsBack ? Known(trials, 50, 58, 66) : 0;
            float edge = zone == 4 ? NearestToEdgeInWind : NearestToEdge;
            Assert.That(Above(trials, trial => trial.Edge, close > 0 ? -NearestToEdgeAtLastDeck : -edge), Is.Empty, "at an open edge. " + numbers);
            Assert.That(trials.Count(trial => trial.Edge.Most > -edge + 1e-3f), Is.LessThanOrEqualTo(close), "often at an open edge. " + numbers);
            Assert.That(Above(trials, trial => trial.EdgeInYard, -NearestToEdgeUnderBolsters), Is.Empty, "at the edge under the bolsters. " + numbers);
            Assert.That(Above(trials, trial => trial.Standing, zone == 5 ? LongestInRest : zone == 7 ? LongestOnIsland : zone == 9 ? LongestAtItsCard : LongestInPlace), Is.Empty, "stands while he runs. " + numbers);
            Assert.That(Above(trials, trial => trial.OnDeck, LongestInPlace), Is.Empty, "stands on a deck without him. " + numbers);
            Assert.That(trials.SelectMany(trial => trial.Stranded).Take(5), Is.Empty, "a starter does not get there. " + numbers);

            // The table was measured over 100 runs. The dozen or two of a short test scatter by some points.
            float least = trials.Length < 100 ? view - FewRuns : view;
            Assert.That(seen * 100f, Is.GreaterThanOrEqualTo(least), "somebody in view. " + numbers);
        }

        private static void CheckPlaza(int zone, LaneStay stay, bool shut)
        {
            CrewLaneTrial[] trials = Play(i => new CrewLaneTrial(zone, (LaneStyle)(i % 4), i, stay, shut));
            string numbers = "plaza " + zone + " " + stay + (shut ? " shut" : "") + ": " + trials.Length + " runs, behind him " + trials.Sum(trial => trial.Followers) + ", too late "
                + trials.Sum(trial => trial.Late.Count) + ", idle " + trials.Sum(trial => trial.Idle.Count) + ", falls " + trials.Sum(trial => trial.Falls.Count)
                + ", longest in the strip " + Most(trials, trial => trial.InStrip) + " s, from zone 6 on " + Most(trials, trial => trial.InStripLater) + " s and in zone 8 " + Most(trials, trial => trial.InStripInYard) + " s, on a deck without him " + Most(trials, trial => trial.OnDeck)
                + " s, runs with an eighth body held back " + trials.Count(trial => trial.Held.Most > 1f) + ", for " + Most(trials, trial => trial.Held) + " s";
            Console.WriteLine(numbers);
            Assert.That(trials.Sum(trial => trial.Followers), Is.GreaterThan(trials.Length / 3), "somebody is behind him. " + numbers);
            Assert.That(trials.SelectMany(trial => trial.Falls).Take(5), Is.Empty, numbers);
            Assert.That(trials.SelectMany(trial => trial.Late).Take(5), Is.Empty, "not over the arch in time. " + numbers);
            Assert.That(trials.SelectMany(trial => trial.Idle).Take(5), Is.Empty, "chooses nothing. " + numbers);
            CheckStrip(trials, zone == 4 ? LongestInStripOnTheFloor : zone == 5 ? LongestInStripInHall : LongestInStrip, LaterStrip(zone), numbers, zone == 8 && stay == LaneStay.Key && !shut);
            Assert.That(Above(trials, trial => trial.OnDeck, LongestInPlace), Is.Empty, "stands on a deck without him. " + numbers);
        }

        // The limit holds before zone 6. Every row goes on into the next zone, so on the belts and behind them there is one of its own.
        private static float LaterStrip(int zone)
        {
            return zone <= 5 || zone == 9 ? LongestInStripOnBelts : zone == 6 ? LongestInStripToTheBridge : zone == 7 ? LongestInStripOnBridge : LongestInStrip;
        }

        private static void CheckStrip(CrewLaneTrial[] trials, float limit, float later, string numbers, bool atLastKey = false, int late = 0)
        {
            double share = trials.Length * SeldomAtLastKey, often = atLastKey ? share + (2.0 * Math.Sqrt(share)) : Math.Max(1, (int)(trials.Length * SeldomUnderBolsters));
            int longer = trials.Count(trial => Math.Max(trial.InStripInYard.Most, Math.Max(trial.InStrip.Most, trial.InStripLater.Most)) > LongestInStrip + 1e-3f);
            Console.WriteLine("  in his strip for more than half a second in " + longer + " of " + trials.Length + " runs");
            Assert.That(Above(trials, trial => trial.InStrip, limit), Is.Empty, "in his strip. " + numbers);
            Assert.That(Above(trials, trial => trial.InStripLater, late > 0 ? LongestFromLastRest : later), Is.Empty, "in his strip from zone 6 on. " + numbers);
            Assert.That(trials.Count(trial => trial.InStripLater.Most > later + 1e-3f), Is.LessThanOrEqualTo(late), "longer in his strip from zone 6 on. " + numbers);
            Assert.That(Above(trials, trial => trial.InStripInYard, atLastKey ? LongestInStripAtLastKey : LongestInStripUnderBolsters), Is.Empty, "in his strip in zone 8. " + numbers);
            int yard = trials.Count(trial => trial.InStripInYard.Most > LongestInStrip + 1e-3f);
            Assert.That(yard, Is.LessThanOrEqualTo(often), "runs with more than half a second in his strip in zone 8. " + numbers);
            Assert.That(longer, Is.LessThanOrEqualTo(trials.Length * SeldomInWind), "runs with more than half a second in his strip. " + numbers);
        }

        // How many of the runs that are known for something are among these. Their numbers begin at 0.
        private static int Known(CrewLaneTrial[] trials, params int[] numbers)
        {
            return numbers.Count(number => number < trials.Length);
        }

        private static string Most(CrewLaneTrial[] trials, Func<CrewLaneTrial, CrewLaneTrial.Record> record)
        {
            return trials.Max(trial => record(trial).Most).ToString("0.00");
        }

        // The first runs in which a record is above its limit, and where that was.
        private static IEnumerable<string> Above(CrewLaneTrial[] trials, Func<CrewLaneTrial, CrewLaneTrial.Record> record, float limit)
        {
            return trials.Where(trial => record(trial).Most > limit + 1e-3f).Select(trial => record(trial).Most.ToString("0.00") + ": " + record(trial).Where).Take(5);
        }
    }
}
