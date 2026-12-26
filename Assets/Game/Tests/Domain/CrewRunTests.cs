using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// F2, F9 and F10 of UNITY_PLAN.md 5.5 on the same seeded runs from the hall opening through zone 1, the plaza and the yard to the
    /// second plaza. <see cref="CrewWatch"/> looks at every fixed step.
    /// </summary>
    public sealed class CrewRunTests
    {
        private const float KeepsFromRing = 5f;

        /// <summary>
        /// F2: every change of a place is running at the level speed at most, or it is in the log with a reason, out of sight. Levels
        /// come from own steps. Nobody steps in the air or more than three times a second, and nobody wears better gear.
        /// </summary>
        /// <param name="rule">The rule as the watcher names it.</param>
        [TestCase("speed")]
        [TestCase("placed-in-view")]
        [TestCase("pop")]
        [TestCase("vanish")]
        [TestCase("passed-ahead")]
        [TestCase("level")]
        [TestCase("air-step")]
        [TestCase("step-rate")]
        [TestCase("gear")]
        public void F2_Fair(string rule)
        {
            NoneBroke(rule);
        }

        /// <summary>
        /// F9: nobody falls or is hit without a mistake card, stands on a forbidden place or on the take-off row for long, or leaves a
        /// box of the yard before a ring has locked in it.
        /// </summary>
        /// <param name="rule">The rule as the watcher names it.</param>
        [TestCase("fall")]
        [TestCase("hit")]
        [TestCase("landing")]
        [TestCase("place")]
        [TestCase("row")]
        [TestCase("yard")]
        public void F9_PlaysByItsOwnHead(string rule)
        {
            NoneBroke(rule);
        }

        /// <summary>
        /// F2 and F9 far above the level of the zone, where a runner crosses an island in half a second: still no fall, no knock-out
        /// and no landing without a card, and nobody appears or goes in the picture.
        /// </summary>
        /// <param name="level">Tavi's level.</param>
        [TestCase(17)]
        [TestCase(34)]
        [TestCase(52)]
        public void FastRunnersPlayByTheRules(int level)
        {
            foreach (CrewRunResult run in CrewRuns.PlayAll(70, i => new CrewRunPlan { Run = i + 1, Level = level, Spawn = "S" + (i % 3), Style = TaviStyle.Typical, Crew = 2, HallWait = 3f, Tail = 5f }))
            {
                CrewWatch watch = run.Watch;
                Assert.That(watch.Problems.FindAll(line => !line.StartsWith("strip:", System.StringComparison.Ordinal)), Is.Empty, watch.Name);
            }
        }

        /// <summary>F9: every starter without a card reaches the arch; every card of zone 1 gives its fall at its gap, and the runner is back.</summary>
        [Test]
        public void F9_CardsOfZone1()
        {
            int cards = 0;
            foreach (CrewRunResult run in CrewRuns.Many)
            {
                CrewWatch watch = run.Watch;
                float arch = Rig.Course.ToWorld(AreaId.Plaza1, 0f, 0f).Z;
                Assert.That(watch.Starters[0].Count, Is.EqualTo(StartersOf(run)), watch.Name);
                foreach (int id in watch.Starters[0])
                {
                    CrewPart part = watch.Parts[0][id];
                    string who = watch.Name + " runner " + id + " " + part.Role + " " + part.Slip + " at " + part.SlipAt;
                    if (part.Slip == Slip.None)
                    {
                        // Eight bodies can be on the way to a plaza, and seven may be drawn: the last one stays out of sight before
                        // the arch while Tavi stands there with the others.
                        Assert.That(watch.Farthest[id], Is.GreaterThanOrEqualTo(watch.HeldBack[id] ? arch - 6f : arch), who);
                        Assert.That(watch.FellAt[id], Is.EqualTo(0), who);
                        continue;
                    }

                    cards++;
                    Assert.That(watch.FellAt[id], Is.EqualTo(part.SlipAt), who);
                    Assert.That(watch.CameBack[id], Is.True, who);
                }
            }

            Assert.That(cards, Is.GreaterThan(CrewRuns.Count / 2));
        }

        /// <summary>
        /// F9 in the whole yard. Who has no card keeps 5 m from the centre of the ring at every landing in boxes B, C and D, is never
        /// hit, gets past fence B, and is on the second plaza when Tavi takes his prize there. A card of box B, C or D gives its hit in
        /// that box when a ring locks on Tavi while the runner is there too and can still get into it. When Tavi has left the box before
        /// the runner came, or his run is over, no ring locks and there is no mistake; the runner goes on. An eighth body that is held back out of sight because
        /// seven are drawn is left out of the two rules about how far they come (measured behind fence B: 22 in 1,000 runs).
        /// </summary>
        [Test]
        public void F9_CardsOfZone2()
        {
            var hits = new int[5];
            var without = new int[5];
            int held = 0;
            int late = 0;
            float fence = Rig.Course.ToWorld(AreaId.Zone2, Rig.Course.Data(AreaId.Zone2).boxes[1].fence, 0f).Z;
            float arch = Rig.Course.ToWorld(AreaId.Plaza2, 0f, 0f).Z;
            foreach (CrewRunResult run in CrewRuns.Many.Where(item => !item.Plan.Banks))
            {
                CrewWatch watch = run.Watch;
                Assert.That(run.Ended, Is.True, watch.Name);
                Assert.That(watch.Starters[1].Count, Is.EqualTo(CrewRoster.Starters), watch.Name);
                Assert.That(watch.LandedNearest, Is.GreaterThanOrEqualTo(KeepsFromRing), watch.Name);
                foreach (int id in watch.Starters[1])
                {
                    CrewPart part = watch.Parts[1][id];
                    string who = watch.Name + " runner " + id + " " + part.Role + " " + part.Slip + " in " + part.SlipAt;
                    Assert.That(part.SlipAt, Is.Not.EqualTo(1), who);
                    if (part.Slip != Slip.None && (watch.SawLock[id, part.SlipAt - 1] || watch.HitIn[id] == part.SlipAt))
                    {
                        hits[part.SlipAt]++;
                        Assert.That(watch.HitIn[id], Is.EqualTo(part.SlipAt), who);
                        continue;
                    }

                    without[part.SlipAt] += part.Slip != Slip.None ? 1 : 0;
                    Assert.That(watch.HitIn[id], Is.EqualTo(0), who);
                    bool prize = run.WasBanked && run.ClearedZone == 2;
                    if (watch.HeldBack[id] && watch.Farthest[id] < (prize ? arch : fence))
                    {
                        held += watch.Farthest[id] < fence ? 1 : 0;
                        late += watch.Farthest[id] < fence ? 0 : 1;
                        continue;
                    }

                    Assert.That(watch.Farthest[id], Is.GreaterThan(fence), who);
                    Assert.That(!prize || watch.Farthest[id] >= arch, Is.True, who + " is not on the plaza");
                }
            }

            TestContext.WriteLine("cards with a hit and without a ring: box B {0} and {1}, C {2} and {3}, D {4} and {5}", hits[2], without[2], hits[3], without[3], hits[4], without[4]);
            TestContext.WriteLine("runners held back out of sight in {0} runs: {1} before fence B, {2} behind it", CrewRuns.Count, held, late);
            Assert.That(hits[2], Is.GreaterThan(CrewRuns.Count / 5));
            Assert.That(without[2], Is.LessThanOrEqualTo(2 + CrewRuns.Count / 100), "cards of box B without a ring");
            Assert.That(hits[3] * hits[4], Is.GreaterThan(0), "every box has its mistakes");
            Assert.That(without[3] + without[4], Is.LessThan(hits[3] + hits[4]), "cards of boxes C and D without a ring");
            Assert.That(without[3] + without[4], Is.LessThanOrEqualTo(4 + CrewRuns.Count / 25), "cards of boxes C and D without a ring (measured: 34 in 1,000 runs)");
            Assert.That(held, Is.LessThanOrEqualTo(2 + CrewRuns.Count / 100), "held back before fence B");
            Assert.That(late, Is.LessThanOrEqualTo(2 + CrewRuns.Count * 3 / 100), "held back in boxes C and D");
        }

        /// <summary>
        /// The clear way in front of Tavi in all runs, zone 2 and higher levels included, where F5 does not look: when Tavi dodges to
        /// the side he takes the strip with him, and a runner who is on its way through a mouth or over a gap cannot always leave it
        /// within 0.5 s. That stays rare and short. Up to fence B the limit is the one of the first build, 4 runs in 100; boxes C and D
        /// each bring another dodge, which ends where somebody waits beside him, and have 6 in 100 together (measured: 5.2).
        /// </summary>
        [Test]
        public void ClearWayIsSeldomTaken()
        {
            const float Long = 0.5f + GameLoop.Step;
            int before = CrewRuns.Many.Count(run => run.Watch.LongestInStripToB > Long);
            int behind = CrewRuns.Many.Count(run => run.Watch.LongestInStripPastB > Long);
            float longest = CrewRuns.Many.Max(run => run.Watch.LongestInStrip);
            TestContext.WriteLine("somebody in Tavi's way for more than 0.5 s in {0} of {1} runs up to fence B and in {2} behind it, longest {3:F2} s", before, CrewRuns.Count, behind, longest);
            Assert.That(before, Is.LessThanOrEqualTo(2 + CrewRuns.Count * 4 / 100), "up to fence B");
            Assert.That(behind, Is.LessThanOrEqualTo(2 + CrewRuns.Count * 6 / 100), "boxes C and D and the plaza");
            Assert.That(longest, Is.LessThan(1.5f));
        }

        /// <summary>F9: nobody stands longer than its rule allows. The longest patience is 9 s, and somebody may queue behind it.</summary>
        [Test]
        public void F9_NobodyStandsTooLong()
        {
            const float longest = 9.5f;
            foreach (CrewRunResult run in CrewRuns.Many)
            {
                Assert.That(run.Watch.LongestStand[(int)CrewState.Act], Is.LessThan(0.5f), run.Watch.Name);
                Assert.That(run.Watch.LongestStand[(int)CrewState.Slip], Is.LessThan(0.5f), run.Watch.Name);
                Assert.That(run.Watch.LongestStand[(int)CrewState.Read], Is.LessThan(2.5f), run.Watch.Name);
                foreach (CrewState state in new[] { CrewState.Run, CrewState.Pass, CrewState.Yield, CrewState.WaitUp })
                {
                    Assert.That(run.Watch.LongestStand[(int)state], Is.LessThan(longest), run.Watch.Name + " " + state);
                }
            }
        }

        /// <summary>F10: at most seven bodies on the road and eight in the hall, at most three out when a zone starts.</summary>
        /// <param name="rule">The rule as the watcher names it.</param>
        [TestCase("drawn")]
        [TestCase("out")]
        public void F10_CountRule(string rule)
        {
            NoneBroke(rule);
        }

        // From 8 m/s on Tavi outruns whoever starts behind him, so two start with him and the others come in ahead of him.
        private static int StartersOf(CrewRunResult run)
        {
            return SpeedLadder.TopSpeed(run.Plan.Level) < 8f ? CrewRoster.Starters : 2;
        }

        /// <summary>
        /// F10: five starters, each once, one of each pair and one more, with the five roles in their order. With a quick Tavi zone 1
        /// has the first two of them.
        /// </summary>
        [Test]
        public void F10_Starters()
        {
            foreach (CrewRunResult run in CrewRuns.Many)
            {
                List<int> first = run.Watch.Starters[0];
                Assert.That(first.Distinct().Count(), Is.EqualTo(StartersOf(run)), run.Watch.Name);
                Assert.That(first.Select(id => id / 2).Distinct().Count(), Is.EqualTo(Math.Min(4, StartersOf(run))), run.Watch.Name);
                for (int zone = 0; zone < 2; zone++)
                {
                    List<int> starters = run.Watch.Starters[zone];
                    for (int i = 0; i < starters.Count; i++)
                    {
                        Assert.That(run.Watch.Parts[zone][starters[i]].Role, Is.EqualTo((CrewRole)i), run.Watch.Name + " zone " + (zone + 1));
                    }

                    Assert.That(starters.Distinct().Count(), Is.EqualTo(starters.Count), run.Watch.Name);
                }

                // Zone 2 opens only when Tavi goes on.
                Assert.That(run.Watch.Starters[1].Count, Is.EqualTo(run.Plan.Banks ? 0 : CrewRoster.Starters), run.Watch.Name);
            }
        }

        /// <summary>F10: the crew row of the result has three names in roster order; the arch line is the log of the crossings.</summary>
        [Test]
        public void F10_ResultPanel()
        {
            int taviFirst = 0;
            foreach (CrewRunResult run in CrewRuns.Many)
            {
                Assert.That(run.RanWith.Length, Is.EqualTo(3), run.Watch.Name);
                Assert.That(run.RanWith, Is.Ordered.Ascending, run.Watch.Name);
                Assert.That(run.RanWith.Distinct().Count(), Is.EqualTo(3), run.Watch.Name);
                Assert.That(run.ArchOrder.Length, Is.GreaterThan(0), run.Watch.Name);
                Assert.That(run.First, Is.EqualTo(run.ArchOrder[0]), run.Watch.Name);

                // After the Go gate nobody races for this arch any more: the log is the beginning of what the test saw.
                Assert.That(run.ArchOrder, Is.EqualTo(run.SeenOrder.Take(run.ArchOrder.Length).ToArray()), run.Watch.Name);
                taviFirst += run.First == ArchRace.Tavi ? 1 : 0;
            }

            TestContext.WriteLine("Tavi is first at the arch in {0} of {1} runs", taviFirst, CrewRuns.Count);
            Assert.That(taviFirst, Is.InRange(1, CrewRuns.Count - 1));
        }

        /// <summary>
        /// F10 at the end of this build: the gate of the second plaza is shut, so nobody ever stands behind it and everybody on the
        /// plaza banks. The arch line of zone 2 is the log of the crossings, with Tavi first now and then.
        /// </summary>
        [Test]
        public void F10_TheSecondPlazaIsTheEnd()
        {
            int prizes = 0;
            int first = 0;
            foreach (CrewRunResult run in CrewRuns.Many)
            {
                Assert.That(run.BehindPlaza2, Is.False, run.Watch.Name);
                Assert.That(run.GoAtEnd, Is.EqualTo(0), run.Watch.Name + ": nobody goes to a shut gate");
                Assert.That(run.IdleAtEnd, Is.EqualTo(0), run.Watch.Name + ": everybody takes the prize");
                Assert.That(run.ArchOrder2, Is.EqualTo(run.SeenOrder2.Take(run.ArchOrder2.Length).ToArray()), run.Watch.Name);
                if (run.ClearedZone < 2)
                {
                    continue;
                }

                prizes++;
                Assert.That(run.WasBanked, Is.True, run.Watch.Name);
                Assert.That(run.ArchOrder2, Does.Contain(ArchRace.Tavi), run.Watch.Name);
                Assert.That(run.First2, Is.EqualTo(run.ArchOrder2[0]), run.Watch.Name);
                Assert.That(run.BankedAtEnd, Is.GreaterThan(0), run.Watch.Name + ": company on the plaza");
                first += run.First2 == ArchRace.Tavi ? 1 : 0;
            }

            TestContext.WriteLine("{0} runs end with the prize of zone 2, Tavi is first at its arch in {1}", prizes, first);
            Assert.That(prizes, Is.GreaterThan(CrewRuns.Count / 3));
            Assert.That(first, Is.InRange(1, prizes - 1));
        }

        /// <summary>
        /// F10: in a build that ends at a fence in the yard the crew stops at that fence, more than a metre outside the mouth of fence B,
        /// and keeps every rule on the way there.
        /// </summary>
        [Test]
        public void F10_StopsAtTheClosedFence()
        {
            CourseMap course = Rig.ClosedCourse();
            AreaData yard = course.Data(AreaId.Zone2);
            int rests = 0;
            foreach (CrewRunResult run in CrewRuns.Closed)
            {
                Assert.That(run.Watch.Problems.FindAll(line => !line.StartsWith("strip:", System.StringComparison.Ordinal)), Is.Empty, run.Watch.Name);
                Assert.That(run.FarthestInYard, Is.LessThanOrEqualTo(course.ClosedTouchM(AreaId.Zone2) + 0.001f), run.Watch.Name);
                if (run.Watch.RestM[1] < 0f)
                {
                    continue;
                }

                rests++;
                Assert.That(run.Watch.RestM[0], Is.GreaterThan(yard.boxes[1].fence + 2f), run.Watch.Name);
                Assert.That(run.Watch.RestM[1], Is.LessThan(yard.closedAt - 1f), run.Watch.Name);
                Assert.That(run.Watch.RestFromMouth, Is.GreaterThan(1f), run.Watch.Name);
            }

            Assert.That(rests, Is.GreaterThan(CrewRuns.Closed.Count / 3));
        }

        private static void NoneBroke(string rule)
        {
            var broken = new List<string>();
            foreach (CrewRunResult run in CrewRuns.Many)
            {
                if (run.Watch.Counts.ContainsKey(rule))
                {
                    broken.Add(run.Watch.Problems.Find(line => line.StartsWith(rule + ":", System.StringComparison.Ordinal)) ?? run.Watch.Name);
                }
            }

            Assert.That(broken.Count, Is.EqualTo(0), broken.Count + " of " + CrewRuns.Count + " runs: " + string.Join("\n", broken.Take(5)));
        }
    }
}
