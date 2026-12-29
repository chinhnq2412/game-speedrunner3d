using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Grand Sparkway, LEVEL_DESIGN.md 4.9: four beats with the dangers of the zones before, on a road that climbs, and clocks of the same kind
    /// that stand on two roads. The beacons are in <see cref="BeaconTests"/>, Klonk and the line in <see cref="ChaseTests"/>.
    /// </summary>
    public sealed class GrandTests
    {
        private const float Step = GrandTrial.Step;
        private static readonly string[] Beats = { "tyres", "presses", "belts", "fading deck", "chase" };

        /// <summary>The floor of the zone, the level of the design and the highest one get to the line without a hit, with calm dangers too.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="calm">With Calm dangers.</param>
        [TestCase(40, false)]
        [TestCase(42, false)]
        [TestCase(44, false)]
        [TestCase(46, false)]
        [TestCase(48, false)]
        [TestCase(50, false)]
        [TestCase(52, false)]
        [TestCase(40, true)]
        [TestCase(44, true)]
        [TestCase(48, true)]
        [TestCase(52, true)]
        public void TheAutomaticPlayerGetsToTheCrown(int level, bool calm)
        {
            var game = new GrandTrial(level, calm);
            game.PlayUntil(() => game.Rules.Phase != RunPhase.Zone);
            Assert.That(game.Hits, Is.Empty);
            Assert.That(game.Rules.Finished, Is.True);
            Assert.That(game.Rules.Battery.Bars, Is.EqualTo(3));
            Assert.That(game.Rules.Battery.Lit, Is.EqualTo(5));
        }

        /// <summary>The clean times of the design at level 44: 5.8, 4.7, 3.9, 4.7 and 9.05 s, 28.2 s together. He begins from a stand.</summary>
        [Test]
        public void TheBeatsTakeTheTimesOfTheDesign()
        {
            var game = new GrandTrial(44);
            var seconds = new List<float>();
            game.PlayUntil(() => game.Rules.Battery.Lit == 1);
            for (int beacon = 2; beacon <= 5; beacon++)
            {
                seconds.Add(game.PlayUntil(() => game.Rules.Battery.Lit == beacon) * Step);
            }

            seconds.Add(game.PlayUntil(() => game.Rules.Finished) * Step);
            float[] design = { 5.8f, 4.7f, 3.9f, 4.7f, 9.05f };
            for (int i = 0; i < design.Length; i++)
            {
                Assert.That(seconds[i], Is.EqualTo(design[i]).Within(0.6f), Beats[i] + ": " + string.Join(" ", seconds));
            }

            Assert.That(seconds.Sum(), Is.EqualTo(28.2f).Within(1f));
        }

        /// <summary>Each beat has its own mistake. It costs a bar and leads back to the beacon before the beat, and the next try goes well.</summary>
        /// <param name="beacon">Index of the beacon.</param>
        /// <param name="cause">What hits him.</param>
        /// <param name="back">Where he comes back.</param>
        [TestCase(0, HitCause.Tyre, 0.4f)]
        [TestCase(1, HitCause.Press, 96f)]
        [TestCase(2, HitCause.Roller, 199f)]
        [TestCase(3, HitCause.Fall, 297f)]
        [TestCase(4, HitCause.Caught, 395f)]
        public void EachBeatCanBeFailed(int beacon, HitCause cause, float back)
        {
            var game = new GrandTrial(44);
            Assert.That(game.Fail(beacon), Is.EqualTo(cause));
            Assert.That(game.Rules.Battery.Bars, Is.EqualTo(2));
            game.UntilControl();
            Assert.That(game.Tavi.State.M, Is.EqualTo(back).Within(0.05f));
            game.Pilot.Begin();
            game.PlayUntil(() => beacon == 4 ? game.Rules.Finished : game.Rules.Battery.Lit == beacon + 2);
            Assert.That(game.Hits, Has.Count.EqualTo(1));
        }

        /// <summary>
        /// Whoever runs onto the deck without a look at the bolsters is swept off it, or gets through when their way is open just then: the solid
        /// apron before it is the place to wait. Every one who is swept off comes back to the fourth beacon.
        /// </summary>
        [Test]
        public void ABolsterSweepsHimOffTheDeck()
        {
            int swept = 0, through = 0;
            for (int wait = 0; wait < 126; wait += 9)
            {
                var game = new GrandTrial(44);
                game.Put(301f);
                for (int i = 0; game.Hits.Count == 0 && game.Tavi.State.M < 372f; i++)
                {
                    game.Tick(i < wait ? default : Rig.Push());
                }

                if (game.Hits.Count == 0)
                {
                    through++;
                    continue;
                }

                swept++;
                Assert.That(game.Hits[0].Cause, Is.EqualTo(HitCause.Swing));
                Assert.That((game.Hits[0].M > 313f && game.Hits[0].M < 327f) || (game.Hits[0].M > 357f && game.Hits[0].M < 371f), Is.True, "at " + game.Hits[0].M);
                game.UntilControl();
                Assert.That(game.Tavi.State.M, Is.EqualTo(297f).Within(0.05f));
            }

            Assert.That(swept, Is.InRange(2, 9));
            Assert.That(through, Is.InRange(5, 12));
        }

        /// <summary>
        /// Every clock stands until he leaves the beacon, so a beat that he tries again is the same step for step, however long he looked at it
        /// first: Tavi, tyres, wind, presses, belts, bolsters, the deck, Klonk and his balls.
        /// </summary>
        /// <param name="beacon">Index of the beacon.</param>
        /// <param name="calm">With Calm dangers.</param>
        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(0, true)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        public void ARetryIsTheSameStepForStep(int beacon, bool calm)
        {
            var game = new GrandTrial(44, calm);
            List<string> first = Retry(game, beacon, 0);
            List<string> second = Retry(game, beacon, 97);
            Assert.That(first, Has.Count.GreaterThan(200));
            Assert.That(second, Is.EqualTo(first));
            List<string> other = Retry(new GrandTrial(44, calm), beacon, 311);
            Assert.That(other, Is.EqualTo(first), "in another run too");
        }

        /// <summary>The rows of the design: a single tyre in lane 3, then 1 2 4, 2 3 5 and 1 4 5. The racing line 4 3 4 3 stays free.</summary>
        [Test]
        public void TheRowsAreThoseOfTheDesign()
        {
            var tyres = new GrandTrial(44).Clock<TyreClock>();
            int[][] rows = { new[] { 3 }, new[] { 1, 2, 4 }, new[] { 2, 3, 5 }, new[] { 1, 4, 5 } };
            int[] racing = { 4, 3, 4, 3 };
            for (int row = 0; row < rows.Length; row++)
            {
                Assert.That(tyres.LanesOf(row), Is.EqualTo(rows[row]), "row " + (row + 1));
                Assert.That(Array.IndexOf(rows[row], racing[row]), Is.LessThan(0));
            }

            Assert.That(Enumerable.Range(1, 5).Select(lane => HillShelter.LaneU(tyres.OnLanes, lane)), Is.EqualTo(new[] { 10f, 5f, 0f, -5f, -10f }).Within(1e-4f));
        }

        /// <summary>
        /// Whoever changes the lane at each row goes on by 16.5 m/s and meets them at m 19.8, 39.6, 59.4 and 79.2: every 1.2 s, as the design
        /// counts it.
        /// </summary>
        [Test]
        public void TheRowsMeetHimWhereTheDesignSaysIt()
        {
            var tyres = new GrandTrial(44).Clock<TyreClock>();
            var met = new List<float>();
            float m = 1f;
            for (int i = 0; i < 60 * 8 && met.Count < 4; i++)
            {
                m += (m < 8f ? 21.4f : 16.5f) * Step;
                tyres.Tick(new RunnerState { Area = AreaId.Zone9, M = m, Mode = RunnerMode.Run, Grounded = true }, Step);
                if (tyres.PlaceOf(met.Count) <= m)
                {
                    met.Add(m);
                }
            }

            Assert.That(met, Is.EqualTo(new[] { 19.8f, 39.6f, 59.4f, 79.2f }).Within(1.2f), string.Join(" ", met));
        }

        /// <summary>The first column of fans pushes to the hill side, the second one to the sky side, 5 m/s each.</summary>
        /// <param name="m">A place in the column.</param>
        /// <param name="push">+1 to the left, which is the hill side.</param>
        [TestCase(31f, 1)]
        [TestCase(69f, -1)]
        public void TheWindPushesAcrossTheRamp(float m, int push)
        {
            var game = new GrandTrial(44);
            var wind = game.Clock<WindClock>();
            game.Put(m);
            var drifts = new HashSet<float>();
            for (int i = 0; i < 60 * 5; i++)
            {
                wind.Tick(game.Tavi.State, Step);
                wind.Drift(game.Tavi.State, out float x, out float z);
                drifts.Add(x);
                Assert.That(z, Is.EqualTo(0f));
            }

            Assert.That(drifts, Is.EquivalentTo(new[] { 0f, -5f * push }), "world X runs to the right");
        }

        /// <summary>
        /// Two roads have wind, presses, belts and bolsters. What a view holds once comes from the road that he is on or comes to next, and a
        /// clock is started by its own road only.
        /// </summary>
        [Test]
        public void EachRoadHasItsOwnClocks()
        {
            var alley = new GrandTrial(30, zone: 4);
            for (int i = 0; i < 90; i++)
            {
                alley.Tick(Rig.Push());
            }

            Assert.That(alley.Tavi.State.Area, Is.EqualTo(AreaId.Zone4));
            Assert.That(alley.Clock<WindClock>(4).Started, Is.True);
            Assert.That(alley.Clock<WindClock>().Started, Is.False);
            Assert.That(alley.Danger.Wind.EndsIn, Is.EqualTo(alley.Clock<WindClock>(4).Phase.EndsIn));
            Assert.That(alley.Danger.Wind.NextIn, Is.EqualTo(alley.Clock<WindClock>(4).Phase.NextIn));
            var game = new GrandTrial(44);
            game.PlayUntil(() => game.Tavi.State.M > 320f);
            Assert.That(game.Danger.PressTime, Is.EqualTo(game.Clock<PressClock>().Time).And.GreaterThan(1.0));
            Assert.That(game.Danger.BeltTime, Is.EqualTo(game.Clock<BeltClock>().Time).And.GreaterThan(1.0));
            Assert.That(game.Danger.SwingTime, Is.EqualTo(game.Clock<SwingClock>().Time).And.GreaterThan(0.5));
            Assert.That(game.Danger.Wind.NextIn, Is.EqualTo(game.Clock<WindClock>().Phase.NextIn));
            Assert.That(game.Danger.Tyres, Is.SameAs(ViewOf(game.Clock<TyreClock>()).Tyres));
            Assert.That(game.Clock<PressClock>(5).Started || game.Clock<BeltClock>(6).Started || game.Clock<TyreClock>(3).Started, Is.False);
        }

        /// <summary>
        /// The reader of the game fills what a file does not name with an empty object or an empty list. Nothing of that is a danger, a beacon or a
        /// step: the same clocks on every road, the same ends, and the same run to the bit.
        /// </summary>
        [Test]
        public void ABlockWithNothingInItIsNone()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            areas.ForEach(Fill);
            CourseMap full = GrandTrial.Open(), filled = new CourseMap(areas);
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                IEnumerable<Type> kinds = DangerClocks.OfZone(full, zone).Select(clock => clock.GetType());
                Assert.That(DangerClocks.OfZone(filled, zone).Select(clock => clock.GetType()), Is.EqualTo(kinds), "zone " + zone);
                Assert.That(Beacons.Has(filled.Data(Road.Zone(zone))), Is.EqualTo(zone == GrandTrial.Zone));
                Assert.That(filled.WayEndM(Road.Zone(zone)), Is.EqualTo(full.WayEndM(Road.Zone(zone))));
                Assert.That(filled.WayEndM(Road.Behind(zone)), Is.EqualTo(full.WayEndM(Road.Behind(zone))));
            }

            var strict = new GrandTrial(44, zone: 8, course: full);
            var game = new GrandTrial(44, zone: 8, course: filled);
            for (int i = 0; i < 60 * 120 && !strict.Rules.Finished; i++)
            {
                strict.Play();
                game.Play();
                Assert.That(Rig.Bits(game.Tavi.State), Is.EqualTo(Rig.Bits(strict.Tavi.State)), "step " + i);
            }

            Assert.That(game.Rules.Finished, Is.True);
        }

        /// <summary>The marks of all clocks lie in one list, each once, step after step: those of a road never take away those of another one.</summary>
        [Test]
        public void EveryMarkIsThereOnce()
        {
            var game = new GrandTrial(44);
            var hill = game.Clock<TyreClock>(3);
            RunnerState below = Rig.Runner(20, game.Course.ToWorld(AreaId.Zone3, 1f, 0f), 0f, game.Course).State;
            int most = 0, together = 0;
            var view = default(DangerView);
            for (int i = 0; i < 60 * 40 && game.Rules.Phase == RunPhase.Zone; i++)
            {
                game.Play();
                hill.Tick(below, Step);
                foreach (DangerClock danger in game.Dangers)
                {
                    danger.Fill(ref view);
                }

                List<string> seen = view.Marks.Select(mark => mark.Area + " " + mark.M + " " + mark.U).ToList();
                Assert.That(seen.Distinct().Count(), Is.EqualTo(seen.Count), "step " + i);
                most = Math.Max(most, seen.Count);
                together += view.Marks.Any(mark => mark.Area == AreaId.Zone3) && view.Marks.Any(mark => mark.Area == AreaId.Zone9) ? 1 : 0;
            }

            Assert.That(together, Is.GreaterThan(300));
            Assert.That(most, Is.LessThanOrEqualTo((2 * TyreClock.MostTyres) + 14));
        }

        /// <summary>
        /// The road climbs by one metre in ten, and the ground comes up under a short tap of the button. So the rollers here are lower than in
        /// Belt Town: the tap carries him over from a stretch of 3.4 m at least, where a roller of 0.6 m left 0.8 m at level 52. With the button
        /// held for 0.12 s it is 5.7 m.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="held">Steps for which the button is down.</param>
        /// <param name="least">Least number of places, 0.1 m apart, from which he gets over.</param>
        /// <param name="most">Most of them.</param>
        [TestCase(40, 1, 30, 45)]
        [TestCase(44, 1, 30, 45)]
        [TestCase(48, 1, 30, 45)]
        [TestCase(52, 1, 30, 50)]
        [TestCase(40, 7, 50, 65)]
        [TestCase(48, 7, 50, 65)]
        [TestCase(52, 7, 50, 65)]
        public void ATapIsEnoughForTheRollerUphill(int level, int held, int least, int most)
        {
            int places = 0;
            for (float from = 199.5f; from < 206f; from += 0.1f)
            {
                var game = new GrandTrial(level, course: Rig.WholeRoad);
                game.Put(192f);
                int down = 0;
                while (game.Hits.Count == 0 && game.Tavi.State.M < 212f)
                {
                    bool press = down == 0 && game.Tavi.State.M >= from;
                    down += press || (down > 0 && down < held) ? 1 : 0;
                    game.Tick(Rig.Push(0f, press, down > 0 && down < held));
                }

                places += game.Hits.Count == 0 ? 1 : 0;
            }

            Assert.That(places, Is.InRange(least, most));
        }

        /// <summary>
        /// The camera looks from behind without a break from the fourth beacon to the line, over the deck that falls and in front of Klonk, and
        /// not before.
        /// </summary>
        [Test]
        public void TheCameraStaysBehindHimFromTheFourthBeaconOn()
        {
            var game = new GrandTrial(44);
            while (game.Rules.Phase == RunPhase.Zone)
            {
                RunnerState tavi = game.Tavi.State;
                Assert.That(game.Dangers.Any(clock => clock.ComesBehind(tavi)), Is.EqualTo(tavi.M >= 300f), "at " + tavi.M);
                game.Play();
            }
        }

        /// <summary>Calm dangers slow down every clock of the zone to 0.8, Klonk too, and the floor of the zone stays what it is.</summary>
        [Test]
        public void CalmDangersSlowDownEveryClock()
        {
            var game = new GrandTrial(44, true);
            DangerClock[] clocks = game.Dangers.Where(clock => clock.Zone == GrandTrial.Zone).ToArray();
            Assert.That(clocks, Has.Length.EqualTo(7));
            foreach (DangerClock clock in clocks)
            {
                Assert.That(clock.Pace, Is.EqualTo(DangerClock.CalmPace), clock.GetType().Name);
            }

            Assert.That(SpeedLadder.FloorLevel(GrandTrial.Zone), Is.EqualTo(40));
        }

        /// <summary>
        /// Whatever the crew does, it never touches him: with the gate open Tavi plays the same run to the bit, with it and without it, over the plaza
        /// before the zone and to the line.
        /// </summary>
        [Test]
        public void TheCrewBreaksNothing()
        {
            var with = new GrandTrial(44, zone: 8, crew: true);
            var without = new GrandTrial(44, zone: 8);
            for (int i = 0; i < 60 * 120 && !with.Rules.Finished; i++)
            {
                with.Play();
                without.Play();
                Assert.That(Rig.Bits(with.Tavi.State), Is.EqualTo(Rig.Bits(without.Tavi.State)), "step " + i);
            }

            Assert.That(with.Rules.Finished, Is.True);
            for (int i = 0; i < 60 * 10; i++)
            {
                with.Tick(default);
            }
        }

        // As JsonUtility does it: no object and no list is null, down to the lists of an object that nobody named.
        private static void Fill(object data)
        {
            foreach (FieldInfo field in data.GetType().GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                Type type = field.FieldType;
                if (type.IsArray && field.GetValue(data) == null)
                {
                    field.SetValue(data, Array.CreateInstance(type.GetElementType(), 0));
                }
                else if (type.IsClass && !type.IsArray && type != typeof(string))
                {
                    object block = field.GetValue(data) ?? Activator.CreateInstance(type);
                    Fill(block);
                    field.SetValue(data, block);
                }
            }
        }

        /// <summary>A step of all clocks of the zone, with their marks and the question for a hit, costs no memory.</summary>
        [Test]
        public void AStepCostsNoMemory()
        {
            var game = new GrandTrial(44);
            DangerClock[] clocks = game.Dangers.Where(clock => clock.Zone == GrandTrial.Zone).ToArray();
            var way = new List<RunnerState>();
            while (game.Rules.Phase == RunPhase.Zone)
            {
                game.Play();
                way.Add(game.Tavi.State);
            }

            var view = default(DangerView);
            int hits = Run(clocks, way, ref view);
            long before = GC.GetTotalMemory(true);
            for (int round = 0; round < 4; round++)
            {
                hits += Run(clocks, way, ref view);
            }

            Assert.That(GC.GetTotalMemory(false) - before, Is.LessThan(64 * 1024), (4 * way.Count) + " steps");
            Assert.That(hits, Is.GreaterThanOrEqualTo(0));
        }

        private static int Run(DangerClock[] clocks, List<RunnerState> way, ref DangerView view)
        {
            int hits = 0;
            for (int i = 0; i < clocks.Length; i++)
            {
                clocks[i].Restart();
            }

            for (int i = 0; i < way.Count; i++)
            {
                for (int c = 0; c < clocks.Length; c++)
                {
                    clocks[c].Tick(way[i], Step);
                    clocks[c].Fill(ref view);
                    hits += clocks[c].Hits(way[i]) ? 1 : 0;
                }
            }

            return hits;
        }

        private static DangerView ViewOf(DangerClock clock)
        {
            var view = default(DangerView);
            clock.Fill(ref view);
            return view;
        }

        // Fails a beat, stands beside the beacon for some steps, and writes down the next four seconds from there on to the last bit.
        private static List<string> Retry(GrandTrial game, int beacon, int waits)
        {
            game.Fail(beacon);
            game.UntilControl();
            for (int i = 0; i < waits; i++)
            {
                game.Tick(default);
            }

            game.Pilot.Begin();
            var lines = new List<string>();
            for (int i = 0; i < 60 * 4; i++)
            {
                game.Play();
                DangerView view = game.Danger;
                RunnerState tavi = game.Tavi.State;
                lines.Add(string.Join(" ", new[] { tavi.Feet.X, tavi.Feet.Y, tavi.Feet.Z, tavi.Velocity.X, tavi.Velocity.Y, tavi.Velocity.Z }.Select(value => (value + 0f).ToString("R"))) + " " + view.PressTime.ToString("R") + " " + view.BeltTime.ToString("R") + " " + view.SwingTime.ToString("R") + " "
                    + view.Wind.EndsIn.ToString("R") + " " + view.Wind.NextIn.ToString("R") + " " + game.Chase.Time.ToString("R") + " " + game.Chase.Ball.Share.ToString("R") + " "
                    + string.Join(" ", view.Marks.Where(mark => mark.Area == AreaId.Zone9).Select(mark => mark.M.ToString("R") + "/" + mark.U.ToString("R") + "/" + mark.TimeLeft.ToString("R"))));
            }

            return lines;
        }
    }
}
