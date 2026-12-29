using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Whole runs with the help option "Calm dangers" beside the same runs without it. The co-players read the dangers at the pace they
    /// have: whoever no danger hits gets through, nobody falls more often, and nobody waits for ever for a ring or a row that comes later.
    /// The share that gets through in all is an alarm for a clear drop only: from the hall one of 3 in a hundred shows, after a head start one
    /// of 9.
    /// </summary>
    public sealed class CalmRunTests
    {
        /// <summary>Runs from the hall through all three zones.</summary>
        [Test]
        public void FromTheHall()
        {
            Compare("from the hall", 1, Math.Max(60, CrewRuns.Count / 2), ToTheEnd);
        }

        /// <summary>
        /// A run that broke a rule once, whatever the number of runs above: Tavi looked across the yard while a co-player was thrown behind a
        /// fence, saw it lie there through the mouth, and it was gone.
        /// </summary>
        [Test]
        public void NobodyVanishesBehindAFenceSeenFromTheSide()
        {
            CrewRunResult run = CrewRuns.Play(Paced(ToTheEnd(359), true));
            Assert.That(run.Watch.Problems.FindAll(line => !Excused(line)), Is.Empty);
        }

        /// <summary>Runs with a head start, where the company starts around Tavi.</summary>
        /// <param name="zone">The zone.</param>
        [TestCase(2)]
        [TestCase(3)]
        public void WithAHeadStart(int zone)
        {
            Compare("head start in zone " + zone, zone, Math.Max(60, CrewRuns.Count / 5), index => new CrewRunPlan
            {
                Run = index + 1,
                Level = CrewRuns.Levels[index % CrewRuns.Levels.Length] + (index % 3 == 2 ? 14 : 0),
                StartZone = zone,
                Style = TaviStyle.Typical,
                Crew = 2,
                HallWait = index % 3,
                Tail = 20f
            });
        }

        /// <summary>
        /// Whoever changes the help option on the way gets it with the next zone. Klonk and the tyres behind him go on at their old pace, and the
        /// co-players who are still there reckon with that one and not with the pace before Tavi. No view tells it from outside, so the danger
        /// that a head has looked at is asked itself.
        /// </summary>
        /// <param name="calm">What he begins with. He changes it in the yard, and on the hill he changes it back.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void WhoIsBehindHimReckonsWithThePaceThere(bool calm)
        {
            const int Settled = 2 * CrewBrain.StepsPerThought;
            FieldInfo looks = typeof(CrewBrain).GetField("_danger", BindingFlags.NonPublic | BindingFlags.Instance);
            var problems = new List<string>();
            var other = new int[5];
            for (int index = 0; index < 96; index++)
            {
                CrewRunPlan plan = Paced(ToTheEnd(index), calm);
                GameLoop game = CrewRuns.Game(plan);
                game.OpenHall(plan.Spawn);
                var bot = new TaviBot(game, plan.Style, plan.Run, plan.HallWait) { Banks = true, BanksFrom = AreaId.Plaza5 };
                var watch = new CrewWatch(game, "run " + plan.Run + " level " + plan.Level);
                DangerClock[] clocks = { null, game.Klonk, game.Tyres, game.Wind, game.Press };
                var area = new AreaId[CrewRoster.Count];
                var pace = new float[CrewRoster.Count];
                var since = new int[CrewRoster.Count];
                while (game.Time < 300.0 && game.Rules.Phase != RunPhase.Result)
                {
                    RunnerState tavi = game.Tavi.State;
                    game.Progress.calmDangers = tavi.Area == AreaId.Zone2 && tavi.M > 40f ? !calm : tavi.Area == AreaId.Zone3 && tavi.M > 80f ? calm : game.Progress.calmDangers;
                    game.Tick(bot.Next());
                    watch.Check();
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        RunnerState state = game.Crew.Crew[id].State;
                        int zone = Road.NumberOf(state.Area + 1);
                        DangerClock own = zone <= clocks.Length ? clocks[zone - 1] : null;
                        bool thinks = own != null && game.Crew.PlaceOf(id) == CrewPlace.Road && state.Mode == RunnerMode.Run;
                        since[id] = thinks && state.Area == area[id] && own.Pace == pace[id] ? since[id] + 1 : 0;
                        area[id] = state.Area;
                        pace[id] = own != null ? own.Pace : 0f;
                        if (since[id] < Settled)
                        {
                            continue;
                        }

                        float seen = ((DangerView)looks.GetValue(game.Crew.BrainOf(id))).Pace;
                        Assert.That(seen, Is.EqualTo(own.Pace), watch.Name + " runner " + id + " at " + state.Area + " m " + state.M + ", Tavi " + tavi.Area);
                        other[zone - 1] += own.Pace != game.Danger.Pace ? 1 : 0;
                    }
                }

                problems.AddRange(watch.Problems.FindAll(line => !Excused(line)).ConvertAll(line => watch.Name + ": " + line));
            }

            TestContext.WriteLine("begins {0}: somebody behind Tavi with another pace than his for {1:F0} s in the yard and {2:F0} s on the hill", calm ? "calm" : "usual", other[1] / 60f, other[2] / 60f);
            Assert.That(other[1], Is.GreaterThan(60), "somebody is still in the yard");
            Assert.That(other[2], Is.GreaterThan(60), "somebody is still on the hill");
            Assert.That(problems, Is.Empty, string.Join("\n", problems.Take(12)));
        }

        private static void Compare(string name, int first, int count, Func<int, CrewRunPlan> planOf)
        {
            Tally usual = Play(name, count, planOf, false);
            Tally calm = Play(name, count, planOf, true);
            foreach (Tally tally in new[] { usual, calm })
            {
                TestContext.WriteLine(tally.ToString());
                TestContext.WriteLine("  on the way: " + string.Join("; ", tally.Late.Take(12)));

                // Whoever is still on the hill when Tavi goes into the alley is not counted there. At most 2.8 in a hundred were measured.
                Assert.That(tally.Anew, Is.LessThanOrEqualTo(1 + ((tally.Anew + tally.Starters[2]) / 25)), "starters who are left on the hill: " + tally);
            }

            Assert.That(calm.Problems, Is.Empty, string.Join("\n", calm.Problems.Take(12)));
            Assert.That(calm.Unplayed, Is.Empty, "every mistake card of the yard is played when its moment comes: " + string.Join("; ", calm.Unplayed.Take(6)));
            for (int zone = first - 1; zone < 3; zone++)
            {
                Assert.That(Math.Min(usual.Starters[zone], calm.Starters[zone]), Is.GreaterThan(100), "somebody runs in zone " + (zone + 1));

                // Whom no danger hits gets through; hits without a mistake card are counted below. Only an eighth body, which is held back out
                // of sight while seven are drawn, can still be on the way when Tavi's run is over: one in a hundred at most.
                Assert.That(calm.OthersShare(zone), Is.GreaterThanOrEqualTo(0.99f), "without a hit, through zone " + (zone + 1));

                // How many cards are played depends on where Tavi is when the danger comes, and that is another place in every run. So as
                // many get through as at the usual pace, but for the scatter of so many starters.
                Assert.That(calm.Share(zone), Is.GreaterThanOrEqualTo(usual.Share(zone) - Scatter(usual, calm, zone)), "through zone " + (zone + 1));
            }

            Assert.That(calm.Late.FindAll(line => !line.Contains("held back")), Is.Empty, "nobody else is left on the way");
            Assert.That(calm.Falls, Is.LessThanOrEqualTo(usual.Falls), "falls in zone 1");
            Assert.That(calm.HitsWithoutCard, Is.LessThanOrEqualTo(usual.HitsWithoutCard + (count / 100)), "hits without a card, out of Tavi's sight");
            Assert.That(calm.StandsInYard, Is.LessThanOrEqualTo(usual.StandsInYard + 4f), "seconds somebody stands in the yard");
            Assert.That(calm.StandsOnHill, Is.LessThan(13f), "seconds somebody stands on the hill, the limit of the usual pace");
        }

        // Three standard errors of the difference of two shares, sqrt(p (1 - p) (1 / n + 1 / n')), with p taken over both sets and every starter
        // counted by himself. For 230 starters that is 9 in a hundred, for 3,500 it is 2.5.
        private static float Scatter(Tally usual, Tally calm, int zone)
        {
            double all = usual.Starters[zone] + calm.Starters[zone];
            double share = (usual.Through[zone] + calm.Through[zone]) / all;
            return (float)(3.0 * Math.Sqrt(share * (1.0 - share) * ((1.0 / usual.Starters[zone]) + (1.0 / calm.Starters[zone]))));
        }

        private static Tally Play(string name, int count, Func<int, CrewRunPlan> planOf, bool calm)
        {
            var tally = new Tally { Name = name + (calm ? ", pace 0.8" : ", pace 1  ") };
            float[] arches = { ArchOf(AreaId.Plaza1), ArchOf(AreaId.Plaza2), ArchOf(AreaId.Plaza3) };
            foreach (CrewRunResult run in CrewRuns.PlayAll(count, index => Paced(planOf(index), calm)))
            {
                CrewWatch watch = run.Watch;
                tally.Runs++;
                tally.TaviThrough += run.ClearedZone >= 3 ? 1 : 0;
                tally.Falls += watch.Falls;
                tally.KnockOuts += watch.KnockOuts;
                tally.HitsWithoutCard += Count(watch, "hit") + Count(watch, "hit-unseen");
                tally.StandsInYard = Math.Max(tally.StandsInYard, watch.LongestInYard.Max());
                tally.StandsOnHill = Math.Max(tally.StandsOnHill, watch.LongestOnHill.Max());
                tally.Problems.AddRange(watch.Problems.FindAll(line => !Excused(line)).ConvertAll(line => watch.Name + ": " + line));
                foreach (int id in watch.Starters[1])
                {
                    // Its moment is a ring that locks on Tavi while it is near enough to get into it before the landing.
                    CrewPart part = watch.Parts[1][id];
                    if (part.Slip != Slip.None && watch.SawLock[id, part.SlipAt - 1] && watch.HitIn[id] != part.SlipAt)
                    {
                        tally.Unplayed.Add(watch.Name + " runner " + id + " in box " + part.SlipAt);
                    }
                }

                for (int zone = 0; zone < 3; zone++)
                {
                    if (run.ClearedZone <= zone)
                    {
                        // Tavi's own run was over here. It ends the race of the crew as well.
                        continue;
                    }

                    foreach (int id in watch.Starters[zone])
                    {
                        bool through = watch.Farthest[id] >= arches[zone];
                        bool hit = zone == 1 ? watch.HitIn[id] > 0 : zone == 2 && watch.HitOnLeg[id] > 0;
                        if (!through && !hit && zone == 2 && watch.LeftOnHill[id])
                        {
                            // Tavi went on into the alley. One who was far behind him begins a run of its own then.
                            tally.Anew++;
                            continue;
                        }

                        tally.Starters[zone]++;
                        tally.Through[zone] += through ? 1 : 0;
                        tally.OutByHit[zone] += !through && hit ? 1 : 0;
                        if (!through && !hit)
                        {
                            tally.Late.Add(watch.Name + " runner " + id + (watch.HeldBack[id] ? " held back" : string.Empty) + ", " + (arches[zone] - watch.Farthest[id]).ToString("F0") + " m before arch " + (zone + 1));
                        }
                    }
                }
            }

            return tally;
        }

        private static CrewRunPlan ToTheEnd(int index)
        {
            CrewRunPlan plan = CrewRuns.PlanOf(index);
            plan.Banks = false;
            plan.BanksSecond = false;
            return plan;
        }

        private static CrewRunPlan Paced(CrewRunPlan plan, bool calm)
        {
            plan.CalmDangers = calm;
            return plan;
        }

        private static float ArchOf(AreaId plaza)
        {
            return Rig.Course.ToWorld(plaza, 0f, 0f).Z;
        }

        private static int Count(CrewWatch watch, string rule)
        {
            return watch.Counts.TryGetValue(rule, out int count) ? count : 0;
        }

        // The clear way is counted by other tests. Out of Tavi's sight a quick one misjudges a row now and then, at any pace.
        private static bool Excused(string line)
        {
            return line.StartsWith("strip:", StringComparison.Ordinal) || line.StartsWith("hit-unseen:", StringComparison.Ordinal);
        }

        private sealed class Tally
        {
            public string Name;
            public int Runs, TaviThrough, Anew, Falls, KnockOuts, HitsWithoutCard;
            public float StandsInYard, StandsOnHill;

            public int[] Starters { get; } = new int[3];

            public int[] Through { get; } = new int[3];

            // With a mistake card nearly always; those without one are in HitsWithoutCard too.
            public int[] OutByHit { get; } = new int[3];

            public List<string> Problems { get; } = new List<string>();

            public List<string> Late { get; } = new List<string>();

            public List<string> Unplayed { get; } = new List<string>();

            public float Share(int zone)
            {
                return Starters[zone] == 0 ? 0f : (float)Through[zone] / Starters[zone];
            }

            public float OthersShare(int zone)
            {
                int others = Starters[zone] - OutByHit[zone];
                return others == 0 ? 0f : (float)Through[zone] / others;
            }

            public override string ToString()
            {
                return Name + ", " + Runs + " runs: through zone 1 " + Of(0) + ", yard " + Of(1) + ", hill " + Of(2) + ", left there " + Anew + "; Tavi to the end " + TaviThrough
                    + "; falls " + Falls + ", knock-outs " + KnockOuts + ", without a card " + HitsWithoutCard
                    + "; longest stand in the yard " + StandsInYard.ToString("F1") + " s, on the hill " + StandsOnHill.ToString("F1") + " s; broken rules " + Problems.Count;
            }

            private string Of(int zone)
            {
                return Through[zone] + " of " + Starters[zone] + " (" + (100f * Share(zone)).ToString("F1") + "%), " + OutByHit[zone] + " hit and out and "
                    + (Starters[zone] - Through[zone] - OutByHit[zone]) + " still on the way";
            }
        }
    }
}
