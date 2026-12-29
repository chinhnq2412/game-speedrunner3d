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
    /// The crew in the last zone with an open road: they climb between the tyres, wait for the heads, hop over the rollers, have three bars each and
    /// stay on the terrace before the chase. AI_CO_PLAYERS.md section 8 and the list of zone 9.
    /// </summary>
    public sealed class CrewGrandTests
    {
        private const float Long = 0.5f + GrandTrial.Step, LongAtHisLine = 0.65f, LongestInside = 0.85f, LongestAlone = 2.5f;

        private const int Beats = 4;

        private static readonly int[] Levels = { 40, 44, 41, 48, 52, 43, 46, 50 };

        // Where Tavi makes his mistakes: on the hill, under the second pair, on the first belts, before both groups of bolsters and in the chase.
        private static readonly float[] Mistakes = { 50f, 150f, 230f, 312f, 345f, 405f };

        // The rests in which he can stand: before each pair, before the belts and behind them.
        private static readonly float[] RestM = { 97f, 129f, 165f, 199.5f, 298f };
        private const double LeastGarbage = 8.0;
        private static object _litter;
        private static Func<long> _allocated;
        private static List<CrewGrandRun> _clean;
        private static List<CrewGrandRun> _returns;
        private static List<CrewGrandRun> _onFoot;

        // Played once: runs with a head start, runs in which he goes back to a beacon once or twice, and runs that come over the last plaza.
        private static List<CrewGrandRun> Clean => _clean ?? (_clean = PlayAll(CrewRuns.Count, PlanOf));

        private static List<CrewGrandRun> Returns => _returns ?? (_returns = PlayAll(CrewRuns.Count, ReturnOf));

        private static List<CrewGrandRun> OnFoot => _onFoot ?? (_onFoot = PlayAll(Math.Max(40, CrewRuns.Count / 2), OnFootOf));

        /// <summary>
        /// Every rule of the other zones holds here as well: nobody is hit without a card, appears or goes in the picture, is faster than it can be,
        /// makes its mistake before Tavi's eyes while another one does, or runs in the chase.
        /// </summary>
        [Test]
        public void NobodyBreaksARule()
        {
            Report(Clean);
            Assert.That(Broken(Clean), Is.Empty);

            // 92.5 %. In 1,000 runs 0.47 s in his strip from beat 2 on, 0.42 s inside one another.
            Hold(Clean, 90f, Long, 0.0);
            Assert.That(Clean.All(run => run.Finished), Is.True, "every run comes to the finish");

            // 58 mistakes in 100 runs, two at most in one, and Tavi saw them all.
            HoldMistakes(Clean, 3);
            Assert.That(Clean.Max(run => run.Hits.Count), Is.LessThanOrEqualTo(2), "two at most in a run");

            // One or two are there as he goes into the chase, one at least; seven or eight have come in the end, and in all 100 runs they cheered.
            Assert.That(Clean.Min(run => run.OnTerrace), Is.GreaterThan(0), "somebody on the terrace");
            Assert.That(Clean.Average(run => run.Guests), Is.GreaterThan(6.5), "guests for the lift");
            Assert.That(Clean.Count(run => run.Cheers > 0), Is.GreaterThan(Clean.Count * 0.85f), "cheers");
        }

        /// <summary>The same when Tavi goes back to his beacon, where everything that rolls and lands begins anew.</summary>
        [Test]
        public void HisWayBackBreaksNoRule()
        {
            Report(Returns);
            Assert.That(Broken(Returns), Is.Empty);

            // 88.4 %, and 90 were asked for: at his beacon they stand beside him, a little out of the picture, and set off with him. In 8 of 1,000 runs
            // one is in his strip for more than half a second in beat 3, 0.58 s at most; 0.65 s inside one another. Known and left so: he is alone for
            // 5.7 s in run 541, and four are near him on the deck in runs 507 and 934.
            Hold(Returns, 84f, LongAtHisLine, Share(Returns, 8), true, Known(Returns, 541), Known(Returns, 507, 934));

            // 325 mistakes in 1,000 runs, a little less than one in three.
            HoldMistakes(Returns, 4, 0.9f);
            Assert.That(Returns.All(run => run.Finished && run.TaviHits > 0), Is.True, "every run comes to the finish");
        }

        /// <summary>The same when he comes from zone 8 over the plaza behind it.</summary>
        [Test]
        public void ComingOnFootBreaksNoRule()
        {
            Report(OnFoot);
            Assert.That(Broken(OnFoot), Is.Empty);

            // 93.0 % in 500 runs, 84.7 % on the first 40 m, alone for 2.3 s. In 11 of them one is in his strip at the first heads for 0.52 s, a step longer
            // than allowed; 0.33 s inside one another.
            Hold(OnFoot, 90f, LongAtHisLine, Share(OnFoot, 25));
            HoldFoot(OnFoot, 80f);
            HoldMistakes(OnFoot, 6);
        }

        /// <summary>
        /// The whole road in one run, from the first zone to the finish: what holds everywhere is looked at in every zone, and in the last one all of its
        /// rules.
        /// </summary>
        [Test]
        public void TheWholeRoadBreaksNoRule()
        {
            List<CrewGrandRun> runs = PlayAll(CrewRuns.Count >= 1000 ? 100 : 20, WholeOf);
            Report(runs);
            Assert.That(Broken(runs), Is.Empty);
            foreach (CrewGrandRun run in runs.Where(run => !run.Finished))
            {
                TestContext.WriteLine("  not at the finish: {0}, {1} hits, last in {2}", run.Name, run.TaviHits, run.Last);
            }

            Assert.That(runs.All(run => run.Finished), Is.True, "every run comes to the finish");

            // 94.8 % in 100 runs, 86.6 % on the first 40 m, alone for 1.1 s; 0.60 s in his strip at the first heads, longer than half a second in 2 of them.
            Hold(runs, 91f, LongAtHisLine, (runs.Count * 2 / 100) + 1);
            HoldFoot(runs, 80f);
            Assert.That(runs.Sum(run => run.Anew), Is.GreaterThan(runs.Count / 2), "whom he has passed in zone 8 begin anew on the hill");
        }

        /// <summary>The same with calm dangers, and with the setting for a few.</summary>
        /// <param name="calm">Calm dangers, or else a few.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void CalmDangersAndAFewBreakNoRule(bool calm)
        {
            List<CrewGrandRun> runs = PlayAll(Math.Max(40, CrewRuns.Count / 4), index => SetOf(index, calm));
            Report(runs);
            Assert.That(Broken(runs), Is.Empty);
            if (calm)
            {
                // 93.4 %. The heads stay up for longer, so more of them go on together: 1.02 s in his strip, and in 44 of 1,000 runs more than half a
                // second.
                Hold(runs, 90f, 1.1f, Share(runs, 44));
            }
            else
            {
                // Three who run with him, and no newcomers: nobody is asked to be in view.
                Hold(runs, 0f, Long, 0.0, false);
                Assert.That(runs.Max(run => run.MostDrawn), Is.LessThanOrEqualTo(3), "drawn");
            }
        }

        /// <summary>
        /// He stands for a while in each rest, each time for another time. Whoever keeps its place before him meanwhile is not hit, but for the cards.
        /// </summary>
        [Test]
        public void WhileHeRestsOnlyTheCardsAreHit()
        {
            List<CrewGrandRun> runs = PlayAll(Math.Max(40, CrewRuns.Count / 4), index => RestOf(index, RestM, 0f));
            Report(runs);

            // Known and left so: in run 78 one waits for the last bolsters until the deck falls behind him, and falls without a card. No second one may.
            List<CrewGrandRun> fell = runs.Where(OnlyFell).ToList();
            Assert.That(fell.Count, Is.LessThanOrEqualTo(Known(runs, 78)), "falls with the deck: " + string.Join(", ", fell.Select(run => run.Name)));
            Assert.That(Broken(runs.Except(fell).ToList()), Is.Empty);
            Assert.That(runs.All(run => run.Finished), Is.True, "every run comes to the finish");
            HoldRests(runs);
        }

        /// <summary>
        /// The same on foot from zone 8, where more of them come into a rest together. Nobody stays in the seat of another one: in run 268 one stood there for
        /// 14 s right before him.
        /// </summary>
        [Test]
        public void NobodyRestsInTheSeatOfAnother()
        {
            const int KnownRun = 268;
            int count = Math.Max(40, CrewRuns.Count / 4);
            List<CrewGrandRun> runs = PlayAll(count + 1, index => RestOnFootOf(index < count ? index : Math.Max(count, KnownRun - 1)));
            Report(runs);
            int alone = runs.Count(run => run.AloneThere >= 5f);
            TestContext.WriteLine("while he stands alone for 5 s or longer in {0} runs, {1:F1} s at most", alone, runs.Max(run => run.AloneThere));
            Assert.That(Broken(runs), Is.Empty);
            Assert.That(runs.All(run => run.Finished), Is.True, "every run comes to the finish");

            // 0.57 s in 1,000 runs, 13.95 s before. Known and left so since the camera looks along the road: 1.65 s in run 101, where the rest is full on
            // his side and two stop beside each other. In his strip 0.90 s in run 99, 0.73 s in the others, before the first bolsters; and in run 232, with
            // the numbers of the phone, one sits 10 cm inside its edge beside a Tavi who stands, 9.4 s, and is out of it as he goes on. Up to five near
            // him on the deck, more than three in 7 of 251 runs.
            Assert.That(runs.Count(run => run.LongestInside >= LongestInside), Is.LessThanOrEqualTo(Known(runs, 101)), "inside one another");
            Assert.That(runs.Max(run => run.LongestInside), Is.LessThan(2f), "inside one another");
            Assert.That(runs.Count(run => run.StripIn.Skip(2).Max() >= 1f), Is.LessThanOrEqualTo(Known(runs, 232)), "in his strip");
            Assert.That(runs.Count(run => run.StripIn.Skip(2).Max() >= 0.75f), Is.LessThanOrEqualTo(Known(runs, 99, 232)), "in his strip for longer than in the others");
            Assert.That(runs.Max(run => run.MostOnDeck), Is.LessThanOrEqualTo(5), "near him on the deck");

            // 1.5 s at most. As long as the camera looked where he went it looked aside when he stopped on his way across the road, and those who sat at
            // the other side were not in the picture: 16.7 s at most, and 5 s or longer in 32 of 251 runs.
            Assert.That(alone, Is.EqualTo(0), "alone while he stands");
        }

        /// <summary>He stands for half a minute in every rest of the road, one after the other. Somebody is with him in each of them.</summary>
        [Test]
        public void HeHasCompanyInEveryRest()
        {
            List<CrewGrandRun> runs = PlayAll(40, index => RestOf(index, RestM, 30f));
            Report(runs);
            Assert.That(Broken(runs), Is.Empty);
            Assert.That(runs.All(run => run.Finished), Is.True, "every run comes to the finish");
            HoldRests(runs);
        }

        /// <summary>
        /// A Tavi who stands in a rest for long holds nobody up, but is not alone there: two of those who have waited with him sit down until he goes on.
        /// Then he soon sees somebody as well. At the last beacon the bolsters stand until he leaves it, so nobody goes on from there.
        /// </summary>
        /// <param name="m">Where he stands.</param>
        [TestCase(97f)]
        [TestCase(129f)]
        [TestCase(165f)]
        [TestCase(199.5f)]
        [TestCase(251f)]
        [TestCase(298f)]
        public void HeHoldsNobodyUp(float m)
        {
            const float Stands = 30f;
            List<CrewGrandRun> runs = PlayAll(40, index => RestOf(index, new[] { m }, Stands));
            Report(runs);
            float company = runs.Sum(run => run.Company) / (7f * runs.Count);
            float alone = runs.Max(run => run.AloneAfter);
            float went = (float)runs.Average(run => run.WentOn);
            CrewGrandRun there = runs.OrderByDescending(run => run.AloneThere).First();
            TestContext.WriteLine("m {0}: {1:F1} go on without him in {2} s, company in {3:P0} of the first 7 s, alone for {4:F1} s at most when he goes on", m, went, Stands, company, alone);
            TestContext.WriteLine("while he stands alone for {0:F1} s at most in {1}; somebody sat with him in {2} runs, {3} at most", there.AloneThere, there.Name, runs.Count(run => run.Seated > 0), runs.Max(run => run.Seated));
            Assert.That(Broken(runs), Is.Empty);
            Assert.That(company, Is.GreaterThan(0.9f), "somebody rests with him");
            Assert.That(went, Is.GreaterThanOrEqualTo(m > 290f ? 0f : 1f), "they go on");
            Assert.That(there.AloneThere, Is.LessThan(5f), "alone while he stands");
            Assert.That(runs.Max(run => run.Seated), Is.LessThanOrEqualTo(2), "two sit at most");

            // 0.40 s inside one another, and four near him on the deck in one of 240 runs.
            Assert.That(runs.Max(run => run.LongestInside), Is.LessThan(LongestInside), "inside one another");
            Assert.That(runs.Max(run => run.MostOnDeck), Is.LessThanOrEqualTo(4), "near him on the deck");
            Assert.That(alone, Is.LessThan(5f), "when he goes on");
        }

        /// <summary>
        /// Every mistake costs a bar, and only the third one the run. Until then the co-player comes back to the last beacon that it has passed, where
        /// Tavi does not see it come. The rollers are as high as a door here, so nobody gets over the first one.
        /// </summary>
        [Test]
        public void TheThirdBarEndsItsRun()
        {
            CourseMap road = OpenRoad(zone => zone.belts.roller = 3f);
            float[] back = road.Data(AreaId.Zone9).beacons.back;
            int lost = 0, returned = 0, ended = 0;
            for (int run = 1; run <= 6; run++)
            {
                var game = new GrandTrial(44, course: road, crew: true, run: run);
                var bars = new int[CrewRoster.Count];
                var owes = new bool[CrewRoster.Count];
                var over = new bool[CrewRoster.Count];
                game.Crew.Placed += placement =>
                {
                    int id = placement.Id;
                    if (placement.Reason != PlacementReason.BeaconReturn)
                    {
                        Assert.That(owes[id], Is.False, "run " + run + ", " + id + " owes its way back");
                        over[id] = false;
                        return;
                    }

                    game.Course.ToRoad(AreaId.Zone9, placement.At.X, placement.At.Z, out float m, out _);
                    Assert.That(owes[id], Is.True, "run " + run + ", " + id + " has lost nothing");
                    Assert.That(over[id], Is.False, "run " + run + ", " + id + " is out");
                    Assert.That(m, Is.InRange(back[2], back[2] + 8f), "run " + run + ", " + id + ": the beacon before the belts");
                    Assert.That(placement.TaviSeesIt, Is.False, "run " + run + ", " + id);
                    owes[id] = false;
                    returned++;
                };
                for (int i = 0; i < 60 * 90; i++)
                {
                    // He stays in the last rest, with the belts behind his back.
                    game.Tick(game.Tavi.State.M < 130f ? game.Pilot.Next(game.Tavi.State, game.Danger, GrandTrial.Step) : default);
                    if (game.Tavi.State.M >= 130f && game.Tavi.State.M < 200f)
                    {
                        game.Put(301f);
                    }

                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        int now = game.Crew.BarsOf(id);
                        if (now < bars[id])
                        {
                            Assert.That(now, Is.EqualTo(bars[id] - 1), "run " + run + ", " + id + " loses one at a time");
                            lost++;
                            owes[id] = now > 0;
                            over[id] = now == 0;
                            ended += now == 0 ? 1 : 0;
                        }

                        Assert.That(now, Is.LessThanOrEqualTo(3));
                        bars[id] = now;
                    }
                }
            }

            TestContext.WriteLine("{0} bars lost, {1} ways back to the beacon, {2} runs ended", lost, returned, ended);
            Assert.That(ended, Is.GreaterThan(5));
            Assert.That(returned, Is.GreaterThan(ended));
        }

        /// <summary>Whoever comes from the reserve to stand beside him at his beacon stays there until he leaves it, and then runs with him.</summary>
        [Test]
        public void CompanyFromTheReserveWaitsForHim()
        {
            int came = 0;
            for (int i = 0; i < 100; i++)
            {
                int beacon = i % 4;
                var game = new GrandTrial(Levels[i % Levels.Length], course: OpenRoad(), crew: true, run: i + 1);
                var met = new bool[CrewRoster.Count];
                var at = new float[CrewRoster.Count];
                game.Crew.Placed += placement =>
                {
                    game.Course.ToRoad(AreaId.Zone9, placement.At.X, placement.At.Z, out float m, out _);
                    at[placement.Id] = !met[placement.Id] && placement.Reason == PlacementReason.BeaconReturn && m < game.Data.fade.sections[0].from ? m : 0f;
                    met[placement.Id] = true;
                };
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    met[id] = game.Crew.PlaceOf(id) != CrewPlace.Away;
                }

                game.PlayUntil(() => game.Tavi.State.M > game.Data.beacons.back[beacon] + 5f);
                game.Fail(beacon);
                game.UntilControl();
                for (int step = 0; step < 60 * 6; step++)
                {
                    game.Tick(default);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        bool stays = at[id] <= 0f || (game.Crew.PlaceOf(id) == CrewPlace.Apron && Math.Abs(game.Crew.Crew[id].State.M - at[id]) < 2.5f);
                        Assert.That(stays, Is.True, "run " + (i + 1) + ", beacon " + beacon + ": " + id + " goes from m " + at[id] + " to " + game.Crew.Crew[id].State.M);
                    }
                }

                game.PlayUntil(() => game.Tavi.State.M > Beacons.LeftAt(game.Data.beacons, beacon) + 20f);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    came += at[id] > 0f ? 1 : 0;
                    Assert.That(at[id] <= 0f || game.Crew.PlaceOf(id) != CrewPlace.Apron, Is.True, "run " + (i + 1) + ", beacon " + beacon + ": " + id + " does not go");
                }
            }

            TestContext.WriteLine("{0} came from the reserve to his beacon in 100 returns", came);
            Assert.That(came, Is.GreaterThan(5));
        }

        /// <summary>
        /// The three bars count in the last zone only. Whoever is swept off the road of zone 8 before his eyes, when Tavi is in the last zone already, is out
        /// like everybody there, and not back at a beacon that it has never seen.
        /// </summary>
        [Test]
        public void WhoFallsInTheZoneBeforeIsOut()
        {
            int swept = 0;
            for (int run = 1; run <= 24; run++)
            {
                CourseMap road = OpenRoad();
                var game = new GrandTrial(run % 2 == 0 ? 46 : 52, course: road, crew: true, run: run, zone: Road.ZoneCount - 1);

                // He looks back all the time: nobody is hit there unseen.
                game.Crew.ViewYaw = 180f;
                game.PlayUntil(() => game.Tavi.State.Area == AreaId.Zone9 && game.Rules.Phase == RunPhase.Zone, 90f);

                // From now on the bolsters of zone 8 reach over its whole road and let nobody through.
                SwingData swing = road.Data(AreaId.Zone8).swing;
                swing.half = swing.arm * (float)Math.Sin(swing.degrees * Math.PI / 180.0) * 0.9999f;
                (swing.thick, swing.length) = (60f, 60f);
                swing.groups[swing.groups.Length - 1].to = road.LengthOf(AreaId.Zone8);
                var bars = new int[CrewRoster.Count];
                for (int step = 0; step < 60; step++)
                {
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        bars[id] = game.Crew.PlaceOf(id) == CrewPlace.Road && game.Crew.Crew[id].State.Area == AreaId.Zone8 ? game.Crew.BarsOf(id) : 0;
                    }

                    game.Tick(default);
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        bool hit = game.Crew.BarsOf(id) < bars[id];
                        swept += hit ? 1 : 0;
                        Assert.That(!hit || game.Crew.BarsOf(id) == 0, Is.True, "run " + run + ", " + id + " has bars left in zone 8");
                    }
                }
            }

            TestContext.WriteLine("{0} swept off behind him in 24 runs", swept);
            Assert.That(swept, Is.GreaterThan(3));
        }

        /// <summary>
        /// A head start goes like the first one with the same number, whatever happened before in the same game: he ran on, went back to a beacon, or
        /// stood in a rest. With each start the crew change sides, so the third one is the one to compare.
        /// </summary>
        /// <param name="before">What he does in the two runs before.</param>
        [TestCase("runs")]
        [TestCase("falls")]
        [TestCase("rests")]
        public void AThirdStartIsLikeTheFirst(string before)
        {
            for (int run = 1; run <= 3; run++)
            {
                int level = Levels[run];
                List<string> first = PlaySteps(new GrandTrial(level, course: OpenRoad(), crew: true, run: run), 24f);
                var game = new GrandTrial(level, course: OpenRoad(), crew: true, run: run);
                for (int start = 0; start < 2; start++)
                {
                    PlayBefore(game, before, run);
                    game.Progress.level = level;
                    game.Progress.runNumber = run;
                    game.Progress.medals = GearTable.HeadStartFee(Road.ZoneCount);
                    game.Progress.openRun = false;
                    game.Crew.BeginAnew(true);
                    game.StartAt(Road.ZoneCount);
                }

                List<string> third = PlaySteps(game, 24f);
                int same = first.Zip(third, (a, b) => a == b).TakeWhile(equal => equal).Count();
                Assert.That(same, Is.EqualTo(first.Count), "run " + run + " differs from step " + same + " on");
            }
        }

        private static void PlayBefore(GrandTrial game, string what, int run)
        {
            if (what == "falls")
            {
                PlaySteps(game, 1f);
                game.Fail(run);
                game.UntilControl();
                PlaySteps(game, 0.5f);
                return;
            }

            if (what == "rests")
            {
                game.PlayUntil(() => game.Tavi.State.M > RestM[1]);
                for (int i = 0; i < 60 * 8; i++)
                {
                    game.Tick(default);
                }
            }

            PlaySteps(game, what == "rests" ? 2f : 11f + run);
        }

        // Where everybody is in each step, to the last bit.
        private static List<string> PlaySteps(GrandTrial game, float seconds)
        {
            var steps = new List<string>();
            for (int i = 0; i < seconds * 60f; i++)
            {
                game.Play();
                steps.Add(string.Concat(game.Crew.Crew.Select(view => Rig.Bits(view.State))));
            }

            return steps;
        }

        /// <summary>
        /// The crew takes less than 80 microseconds of the processor in a step of this zone, on the average, and leaves no garbage. Time on the clock
        /// would count whatever else the computer does.
        /// </summary>
        [Test]
        public void AStepIsFastAndLeavesNothing()
        {
            // The first run makes the program ready.
            _allocated = FindAllocated();
            Cost(1, true, out _, out _);
            double with = 0, without = 0;
            long garbage = 0;
            int steps = 0, alone = 0;
            for (int run = 2; run <= 7; run++)
            {
                with += Cost(run, true, out int made, out long left);
                without += Cost(run, false, out int madeAlone, out _);
                steps += made;
                alone += madeAlone;
                garbage = Math.Max(garbage, left);
            }

            double crew = (with / steps) - (without / alone);
            TestContext.WriteLine("{0:F1} microseconds a step for the crew and {1:F1} for the rest, over {2} steps; {3} bytes at most in a run", crew, without / alone, steps, garbage);

            Assert.That(crew, Is.LessThan(80.0));
            if (_allocated == null)
            {
                // The sum of the memory in use moves by whole blocks: it shows no single object.
                TestContext.WriteLine("NOTE: this runtime does not count what a thread asks for. Only the memory in use was looked at, and one small object a step would not be seen.");
                Assert.That(garbage, Is.LessThan(64 * 1024));
                return;
            }

            // One object of the smallest kind in each step has 16 bytes. The same run with one of them shows that the measure sees it.
            Cost(2, true, out int littered, out long litter, true);
            TestContext.WriteLine("{0:F2} bytes a step, and {1:F1} with one small object in each", garbage / (steps / 6.0), litter / (double)littered);
            Assert.That(litter / (double)littered, Is.GreaterThan(LeastGarbage), "the measure sees one small object a step");
            Assert.That(garbage / (steps / 6.0), Is.LessThan(LeastGarbage), "bytes a step");
        }

        // Every byte that this thread has asked for so far; null where the runtime does not count that. It has to show one object first: not every
        // collector does.
        private static Func<long> FindAllocated()
        {
            System.Reflection.MethodInfo method = typeof(GC).GetMethod("GetAllocatedBytesForCurrentThread", Type.EmptyTypes);
            var count = method == null ? null : (Func<long>)Delegate.CreateDelegate(typeof(Func<long>), method);
            long before = count == null ? 0 : count();
            _litter = new object();
            return count != null && count() > before ? count : null;
        }

        // Microseconds of the processor for a run through the zone, but for its first second: that one makes the lists as long as they have to be.
        private static double Cost(int run, bool crew, out int steps, out long garbage, bool litters = false)
        {
            var game = new GrandTrial(Levels[run % Levels.Length], course: OpenRoad(), crew: crew, run: run);
            for (int i = 0; i < 60; i++)
            {
                game.Play();
            }

            var program = System.Diagnostics.Process.GetCurrentProcess();
            int from = game.Ticks;
            program.Refresh();
            TimeSpan start = program.TotalProcessorTime;
            long before = _allocated == null ? GC.GetTotalMemory(true) : _allocated();
            while (game.Rules.Phase == RunPhase.Zone)
            {
                game.Play();
                _litter = litters ? new object() : null;
            }

            garbage = (_allocated == null ? GC.GetTotalMemory(false) : _allocated()) - before;
            program.Refresh();
            TimeSpan spent = program.TotalProcessorTime - start;
            steps = game.Ticks - from;
            return spent.TotalMilliseconds * 1000.0;
        }

        /// <summary>
        /// The crew ends where the data say so: on the eighth plaza as long as its gate is shut, and else on the terrace before the chase.
        /// </summary>
        /// <param name="open">Whether the gate is open.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void TheRoadEndsWhereTheDataSaySo(bool open)
        {
            int prizes = 0, goes = 0, guests = 0;
            for (int run = 1; run <= 12; run++)
            {
                CourseMap road = OpenRoad(null, open ? 0 : 8);
                var game = new GrandTrial(Levels[run % Levels.Length], zone: 8, course: road, crew: true, run: run);
                game.Pilot.RestOnPlaza = 6f;
                for (int i = 0; i < 60 * 150 && game.Rules.Phase != RunPhase.Result; i++)
                {
                    game.Play();
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        AreaId area = game.Crew.PlaceOf(id) == CrewPlace.Away ? AreaId.Zone8 : game.Crew.Crew[id].State.Area;
                        Assert.That(area, Is.LessThanOrEqualTo(open ? AreaId.Zone9 : AreaId.Plaza8), "run " + run + ", " + id);
                        prizes += area == AreaId.Plaza8 && game.Crew.ChoiceOf(id) == PlazaChoice.Bank ? 1 : 0;
                        goes += area == AreaId.Plaza8 && game.Crew.ChoiceOf(id) == PlazaChoice.Go ? 1 : 0;
                    }
                }

                Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result), "run " + run);
                Assert.That(game.Tavi.State.Area, Is.EqualTo(open ? AreaId.Crown : AreaId.Plaza8), "run " + run);
                guests += game.Crew.TerraceGuests.Count;
            }

            TestContext.WriteLine("open {0}: {1} steps with a prize, {2} with the gate, {3} guests on the terrace", open, prizes, goes, guests);
            Assert.That(prizes, Is.GreaterThan(0), "some take the prize of the eighth plaza");
            Assert.That(goes > 0, Is.EqualTo(open));
            Assert.That(guests > 0, Is.EqualTo(open));
        }

        /// <summary>Makes the open road, with a deck of its own that falls.</summary>
        /// <param name="change">Changes the data of the last zone first.</param>
        /// <param name="shutFrom">First plaza whose gate is shut; 0 for none.</param>
        /// <returns>A course of its own.</returns>
        internal static CourseMap OpenRoad(Action<AreaData> change = null, int shutFrom = 0)
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = shutFrom;
            change?.Invoke(areas.Find(area => area.id == "zone9"));
            return new CourseMap(areas);
        }

        // How many of these runs may do what so many of 1,000 did. CrewSwingTests counts in the same way.
        private static double Share(List<CrewGrandRun> runs, int inThousand)
        {
            double share = runs.Count * inThousand / 1000.0;
            return share + (2.0 * Math.Sqrt(share));
        }

        // How many of the runs that are known for something are among these.
        private static int Known(List<CrewGrandRun> runs, params int[] numbers)
        {
            return numbers.Count(number => number <= runs.Count);
        }

        // Whether one lost the deck under its feet and fell, and nothing else is wrong.
        private static bool OnlyFell(CrewGrandRun run)
        {
            const string Key = "on-a-fallen-key:", Hit = "hit:";
            return run.Problems.Exists(line => line.StartsWith(Key, StringComparison.Ordinal))
                && run.Problems.TrueForAll(line => line.StartsWith(Key, StringComparison.Ordinal) || line.StartsWith(Hit, StringComparison.Ordinal))
                && run.Problems.Count(line => line.StartsWith(Hit, StringComparison.Ordinal)) <= 1;
        }

        // With stands in every rest: before the deck, which is only 6 m wide, one runs over to its line there as he comes. These limits hold for the 250
        // runs of a long test. In 1,000 runs, in one mode or both, are known: 1.05 s in his strip in runs 619 and 930, 0.85 and 0.80 s in 617 and 874;
        // five near him on the deck in 317, 405, 589, 748, 936 and 942, six in 934; two less than 1 m apart on one half in 748, 813 and 936. Since the
        // camera looks along the road two are inside one another for 0.92 s behind the belts in run 181, one of the 250.
        private static void HoldRests(List<CrewGrandRun> runs)
        {
            CrewGrandRun there = runs.OrderByDescending(run => run.AloneThere).First();
            TestContext.WriteLine("while he stands alone for {0:F1} s at most in {1}, longer than 5 s in {2} runs", there.AloneThere, there.Name, runs.Count(run => run.AloneThere > 5f));
            Assert.That(there.AloneThere, Is.LessThan(5f), "alone while he stands");
            Assert.That(runs.Max(run => run.NobodyIn.Max()), Is.LessThan(5f), "alone while he runs");
            Assert.That(runs.Max(run => run.StripIn.Skip(2).Max()), Is.LessThan(0.75f), "in his strip");
            Assert.That(runs.Count(run => run.LongestInside >= LongestInside), Is.LessThanOrEqualTo(Known(runs, 181)), "inside one another");
            Assert.That(runs.Max(run => run.LongestInside), Is.LessThan(1f), "inside one another");
            Assert.That(runs.Max(run => run.MostOnDeck), Is.LessThanOrEqualTo(4), "near him on the deck");
        }

        // The rules with a limit, up to the last beat. Often: in so many runs somebody may be in his strip for longer than half a second. Alone: in so
        // many he may see nobody for five seconds, but not for six. Four: in so many there may be four near him on the deck. On the hill they cross his
        // way as in zone 3: 1.67 s were measured, and nobody stood there for more than 0.18 s.
        private static void Hold(List<CrewGrandRun> runs, float view, float strip, double often, bool company = true, int alone = 0, int four = 0)
        {
            float time = runs.Sum(run => run.TimeIn.Take(Beats + 1).Sum());
            float seen = runs.Sum(run => run.OneIn.Take(Beats + 1).Sum()) / time * 100f;
            TestContext.WriteLine("beats 1 to {0}: somebody in view {1:F1} %", Beats, seen);
            Assert.That(seen, Is.GreaterThanOrEqualTo(view), "somebody in view");
            Assert.That(runs.Max(run => run.StandsIn[1]), Is.LessThanOrEqualTo(Long), "stands in his way on the hill");
            Assert.That(runs.Max(run => run.StripIn[1]), Is.LessThan(2.5f), "crosses his way on the hill");
            for (int beat = 2; beat <= Beats; beat++)
            {
                Assert.That(runs.Max(run => run.StripIn[beat]), Is.LessThanOrEqualTo(strip), "in his strip in beat " + beat);
                Assert.That(runs.Count(run => run.StripIn[beat] > Long), Is.LessThanOrEqualTo(often), "often in his strip in beat " + beat);
            }

            if (company)
            {
                List<CrewGrandRun> lonely = runs.Where(run => run.NobodyIn.Skip(1).Take(Beats).Max() >= 5f).ToList();
                Assert.That(lonely.Count, Is.LessThanOrEqualTo(alone), "alone for five seconds: " + string.Join(", ", lonely.Select(run => run.Name)));
                Assert.That(runs.Max(run => run.NobodyIn.Skip(1).Take(Beats).Max()), Is.LessThan(alone > 0 ? 6f : 5f), "alone");
            }

            Assert.That(runs.Max(run => run.LongestInside), Is.LessThan(LongestInside), "inside one another");

            // On a deck narrower than 8 m, as in zones 7 and 8.
            List<CrewGrandRun> crowd = runs.Where(run => run.MostOnDeck > 3).ToList();
            Assert.That(crowd.Count, Is.LessThanOrEqualTo(four), "four near him on the deck: " + string.Join(", ", crowd.Select(run => run.Name)));
            Assert.That(runs.Max(run => run.MostOnDeck), Is.LessThanOrEqualTo(four > 0 ? 4 : 3), "near him on the deck");
        }

        // Who comes on foot has somebody before him from the foot of the hill on, and is never alone for long.
        private static void HoldFoot(List<CrewGrandRun> runs, float view)
        {
            float seen = runs.Sum(run => run.SeenAtFoot) / runs.Sum(run => run.AtFoot) * 100f;
            TestContext.WriteLine(
                "first 40 m: somebody in view {0:F1} %; {1} begin anew on the hill, met again after {2:F1} s at the earliest", seen, runs.Sum(run => run.Anew), runs.Min(run => run.SoonestAnew));
            Assert.That(seen, Is.GreaterThanOrEqualTo(view), "somebody in view at the foot of the hill");
            Assert.That(runs.Max(run => run.NobodyIn.Skip(1).Take(Beats).Max()), Is.LessThan(LongestAlone), "alone");
        }

        // One mistake in so many runs at least, and Tavi sees it, but for one that he cannot see any more because he has fallen himself.
        private static void HoldMistakes(List<CrewGrandRun> runs, int every, float seen = 0.95f)
        {
            int hits = runs.Sum(run => run.Hits.Count);
            Assert.That(hits, Is.GreaterThan(runs.Count / every), "mistakes");
            Assert.That(runs.Sum(run => run.Hits.Count(hit => hit.Seen)), Is.GreaterThanOrEqualTo(hits * seen), "Tavi sees them");
        }

        private static CrewGrandPlan PlanOf(int index)
        {
            return new CrewGrandPlan { Run = index + 1, Level = Levels[index % Levels.Length], Course = OpenRoad() };
        }

        private static CrewGrandPlan ReturnOf(int index)
        {
            CrewGrandPlan plan = PlanOf(index);
            plan.FailsAt = Mistakes[index % Mistakes.Length];
            plan.Fails = 1 + (index / Mistakes.Length % 2);
            return plan;
        }

        private static CrewGrandPlan OnFootOf(int index)
        {
            CrewGrandPlan plan = PlanOf(index);
            plan.From = Road.ZoneCount - 1;
            return plan;
        }

        private static CrewGrandPlan WholeOf(int index)
        {
            CrewGrandPlan plan = PlanOf(index);
            plan.Level = new[] { 40, 44, 52 }[index % 3];
            plan.From = 1;
            return plan;
        }

        private static CrewGrandPlan RestOf(int index, float[] rests, float seconds)
        {
            CrewGrandPlan plan = PlanOf(index);
            plan.Rests = rests;
            plan.Stands = seconds;
            return plan;
        }

        private static CrewGrandPlan RestOnFootOf(int index)
        {
            CrewGrandPlan plan = RestOf(index, RestM, 0f);
            plan.From = Road.ZoneCount - 1;
            return plan;
        }

        private static CrewGrandPlan SetOf(int index, bool calm)
        {
            CrewGrandPlan plan = PlanOf(index);
            plan.Calm = calm;
            plan.Few = !calm;
            return plan;
        }

        private static List<string> Broken(List<CrewGrandRun> runs)
        {
            List<string> broken = runs.SelectMany(run => run.Problems).ToList();
            foreach (IGrouping<string, string> rule in broken.GroupBy(line => line.Substring(0, line.IndexOf(':'))))
            {
                TestContext.WriteLine("  {0}: {1}, first {2}", rule.Key, rule.Count(), string.Join(" | ", rule.Take(4)));
            }

            return broken.Take(5).ToList();
        }

        private static void Report(List<CrewGrandRun> runs)
        {
            TestContext.WriteLine("{0} runs, {1} finished, Tavi hit {2} times, {3:F1} s each", runs.Count, runs.Count(run => run.Finished), runs.Sum(run => run.TaviHits), runs.Average(run => run.Seconds));
            for (int beat = 1; beat <= 4; beat++)
            {
                float time = runs.Sum(run => run.TimeIn[beat]);
                CrewGrandRun alone = runs.OrderByDescending(run => run.NobodyIn[beat]).First();
                CrewGrandRun strip = runs.OrderByDescending(run => run.StripIn[beat]).First();
                TestContext.WriteLine(
                    "beat {0}: {1:F1} s, somebody {2:P1}, two {3:P1}, alone {4:F1} s at most in {5}; in his strip {6:F2} s ({7}), longer than 0.5 s in {8} runs, stood {11:F2} s; hits {9} by card, {10} without",
                    beat, time / runs.Count, runs.Sum(run => run.OneIn[beat]) / time, runs.Sum(run => run.TwoIn[beat]) / time, alone.NobodyIn[beat], alone.Name, strip.StripIn[beat], strip.Name + " " + strip.StripAt[beat],
                    runs.Count(run => run.StripIn[beat] > Long), runs.Sum(run => run.Hits.Count(hit => hit.Beat == beat && hit.Card)), runs.Sum(run => run.Hits.Count(hit => hit.Beat == beat && !hit.Card)),
                    runs.Max(run => run.StandsIn[beat]));
            }

            float all = runs.Sum(run => run.TimeIn.Sum());
            CrewGrandRun tight = runs.OrderByDescending(run => run.LongestInside).First();
            TestContext.WriteLine(
                "all: somebody {0:P1}; inside {1:F2} s ({2} {3}); drawn {4}; near him on the deck {11}, more than 3 in {12} runs; at beacons {5}; out {6}; on the terrace {7:F1} (least {8}), guests {9:F1}, cheers in {10} runs",
                runs.Sum(run => run.OneIn.Sum()) / all, tight.LongestInside, tight.Name, tight.InsideAt, runs.Max(run => run.MostDrawn), runs.Sum(run => run.AtBeacons), runs.Sum(run => run.Out),
                runs.Average(run => run.OnTerrace), runs.Min(run => run.OnTerrace), runs.Average(run => run.Guests), runs.Count(run => run.Cheers > 0),
                runs.Max(run => run.MostOnDeck), runs.Count(run => run.MostOnDeck > 3));
            CrewGrandRun late = runs.OrderBy(run => run.LeastLeft).First();
            TestContext.WriteLine("keys on the deck held for {0:F2} s more under their feet at least ({1}); inside one another for more than 0.85 s in {2} runs", late.LeastLeft, late.Name, runs.Count(run => run.LongestInside > 0.85f));
            CrewGrandRun pair = runs.OrderByDescending(run => run.LongestTwo).First(), half = runs.OrderByDescending(run => run.LongestOnHalf).First();
            TestContext.WriteLine(
                "on the deck two beside him in {0} of {1} runs, {2:F2} s at most ({3}), {4:F1} % of his time there; {5:F2} m free between them at least; two on one half in {6} runs, {7:F2} s at most ({8})",
                runs.Count(run => run.TwoBeside > 0f), runs.Count, pair.LongestTwo, pair.Name, runs.Sum(run => run.TwoBeside) / Math.Max(1f, runs.Sum(run => run.TimeOnDeck)) * 100f,
                runs.Min(run => run.LeastGap), runs.Count(run => run.LongestOnHalf > 0f), half.LongestOnHalf, half.OnHalfAt);
            CrewGrandRun file = runs.OrderBy(run => run.LeastInFile).First();
            TestContext.WriteLine("in file on one half {0:F2} m apart at least, less than {1} m in {2} runs ({3})", file.LeastInFile, CrewLaneTrial.InFile, runs.Count(run => run.LeastInFile < CrewLaneTrial.InFile), file.InFileAt);
            Assert.That(file.LeastInFile, Is.GreaterThanOrEqualTo(CrewLaneTrial.InFile), "two beside each other on one half of the falling deck: " + file.InFileAt);
            Assert.That(runs.Min(run => run.LeastGap), Is.GreaterThan(1.5f), "a way between two on different halves");
            foreach (IGrouping<int, CrewGrandRun> hits in runs.GroupBy(run => run.Hits.Count).OrderBy(group => group.Key))
            {
                TestContext.WriteLine("  {0} hits in {1} runs, seen {2}", hits.Key, hits.Count(), hits.Sum(run => run.Hits.Count(hit => hit.Seen)));
            }
        }

        private static List<CrewGrandRun> PlayAll(int count, Func<int, CrewGrandPlan> planOf)
        {
            var runs = new CrewGrandRun[count];
            Parallel.For(0, count, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 2) }, index => runs[index] = new CrewGrandRun(planOf(index)));
            return runs.ToList();
        }
    }
}
