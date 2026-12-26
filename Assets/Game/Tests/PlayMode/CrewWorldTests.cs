using System.Collections.Generic;
using System.Text;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V10 and V11: the co-players change nothing for Tavi, and yet he is never alone: they are in his picture in the hall, in zone 1,
    /// on the plaza and in the yard, and keep out of his way. The picture of the real camera counts here, with its walls and its fog.
    /// </summary>
    public sealed class CrewWorldTests : WorldFixture
    {
        private const float Wide = 2400f / 1080f;
        private const float LeastShare = 0.9f;
        private const float LongestAlone = 5f;
        private const float LongestInWay = 0.5f;
        private const int Few = 1, Full = 2;

        /// <summary>
        /// V10: the same thumbs give the same run to the last bit with Crew off, with a few co-players and with all of them: a fall in
        /// zone 1, the plaza, Klonk in all his boxes and the bank on plaza 2.
        /// </summary>
        [Test]
        public void TheCrewNeverChangesTavisRun()
        {
            Stage.HeldLevel = 4;
            Stage.Draws = false;
            List<string> alone = Run(0, out int nobody, out string how);
            Assert.That(nobody, Is.EqualTo(0), "Off means that nobody is there");
            Assert.That(how, Does.Contain(nameof(RunEvents.Fell)).And.Contain(nameof(RunEvents.Banked)), "the run has everything in it");
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza2), "it went through the whole yard");
            List<string> withFew = Run(Few, out int few, out _);
            List<string> withAll = Run(Full, out int all, out _);
            Assert.That(few, Is.InRange(1, 3), "a few co-players");
            Assert.That(all, Is.GreaterThan(few), "more of them with Full");
            AssertSame(alone, withFew, "a few");
            AssertSame(alone, withAll, "all");
        }

        /// <summary>V11: in the hall somebody is always in the picture, and most of the crew is busy.</summary>
        /// <param name="spawn">Where Tavi stands.</param>
        [TestCase("S0")]
        [TestCase("S1")]
        [TestCase("S2")]
        public void TheHallIsFullOfLife(string spawn)
        {
            Session.OpenHall(spawn);
            int most = 0;
            var moved = new HashSet<int>();
            float alone = 0f;
            float seen = 0f;
            const float seconds = 12f;
            for (int i = 0; i < seconds / Dt; i++)
            {
                Stage.Step();
                int inView = WorldSight.CountSeen(Stage.View.View, Wide, Stage.Crew.Shown);
                most = Mathf.Max(most, inView);
                seen += inView > 0 ? Dt : 0f;
                alone = inView > 0 ? 0f : alone + Dt;
                Assert.That(alone, Is.LessThan(LongestAlone), "seconds with nobody in the picture");
                if (i * Dt > 2f)
                {
                    continue;
                }

                foreach (CrewView mate in Stage.Crew.Shown)
                {
                    if (WorldSight.IsMoving(mate) && WorldSight.IsSeen(Stage.View.View, Wide, mate))
                    {
                        moved.Add(mate.Id);
                    }
                }
            }

            Assert.That(seen / seconds, Is.GreaterThanOrEqualTo(LeastShare), "share of the time with somebody in the picture");
            if (spawn == "S0")
            {
                // The first picture of the game: plan 9.4.
                Assert.That(most, Is.GreaterThanOrEqualTo(5), "co-players in the picture");
                Assert.That(moved.Count, Is.GreaterThanOrEqualTo(3), "co-players that move within the first 2 s");
            }
        }

        /// <summary>V11: three runs in a row from the hall to the Bank key of plaza 2, at the level of zone 1.</summary>
        [Test]
        public void SomebodyIsAlwaysThereAndNeverInTheWay()
        {
            Stage.HeldLevel = 1;
            var time = new float[6];
            var seen = new float[6];
            var longest = new float[6];
            var faults = new List<string>();
            for (int run = 1; run <= 3; run++)
            {
                Session.OpenHall(run == 1 ? "S0" : "S1");
                var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass };
                pilot.Begin();
                float alone = 0f;
                var inWay = new float[CrewRoster.Count];
                float took = Stage.Drive(pilot, () =>
                {
                    RunnerState tavi = Session.Tavi;
                    int area = (int)tavi.Area;
                    int inView = WorldSight.CountSeen(Stage.View.View, Wide, Stage.Crew.Shown);
                    time[area] += Dt;
                    seen[area] += inView > 0 ? Dt : 0f;
                    alone = inView > 0 ? 0f : alone + Dt;
                    longest[area] = Mathf.Max(longest[area], alone);
                    InTheWay(tavi, inWay, faults, run);
                    return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut;
                }, 90f);
                Assert.That(took, Is.GreaterThan(0f), "run " + run + " ends");
                Assert.That(Session.Rules.WasBanked && Session.Tavi.Area == AreaId.Plaza2, Is.True, "run " + run + " ends on plaza 2, and not in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            }

            foreach (AreaId area in new[] { AreaId.Hall, AreaId.Zone1, AreaId.Plaza1, AreaId.Zone2, AreaId.Plaza2 })
            {
                int i = (int)area;
                TestContext.WriteLine(area + ": " + time[i] + " s, somebody in the picture " + seen[i] + " s, longest time alone " + longest[i] + " s");
                Assert.That(time[i], Is.GreaterThan(3f), area + ": Tavi was there");
                Assert.That(seen[i] / time[i], Is.GreaterThanOrEqualTo(LeastShare), area + ": share of the time with somebody in the picture");
                Assert.That(longest[i], Is.LessThan(LongestAlone), area + ": longest time alone");
            }

            Assert.That(faults, Is.Empty, "co-players in Tavi's way");
        }

        // One line for each fixed step: everything about Tavi, in all its digits.
        private List<string> Run(int crew, out int drawn, out string how)
        {
            Session.Progress.ApplySettings(data => data.crew = crew);

            // The thumbs of the run before must not touch the first step of this one.
            Stage.LetGo();
            Session.OpenHall("S0");
            Stage.Step();
            drawn = 0;
            foreach (CrewView mate in Session.Crew.Crew)
            {
                drawn += mate.Drawn ? 1 : 0;
            }

            var lines = new List<string>();
            RunEvents all = RunEvents.None;
            long before = Session.Steps;
            var pilot = new RunPilot(Session.Course) { FallAtGap = 2, Yard = YardPlan.StopAndPass };
            pilot.Begin();
            var line = new StringBuilder();
            Stage.Drive(pilot, () =>
            {
                RunnerState tavi = Session.Tavi;
                all |= Session.Events;
                line.Clear();
                line.Append(tavi.Feet.X.ToString("R")).Append(' ').Append(tavi.Feet.Y.ToString("R")).Append(' ').Append(tavi.Feet.Z.ToString("R")).Append(' ')
                    .Append(tavi.Yaw.ToString("R")).Append(' ').Append(tavi.Mode).Append(' ').Append(Session.Phase).Append(' ').Append(Session.Steps - before)
                    .Append(' ').Append(Session.LastKey).Append(' ').Append(Session.Klonk.Stage).Append(' ').Append(Session.Events);
                lines.Add(line.ToString());
                return Session.Phase == RunPhase.Result;
            }, 90f);
            how = all.ToString();
            return lines;
        }

        private static void AssertSame(List<string> alone, List<string> together, string who)
        {
            int common = Mathf.Min(alone.Count, together.Count);
            for (int i = 0; i < common; i++)
            {
                Assert.That(together[i], Is.EqualTo(alone[i]), "with " + who + " co-players, step " + i);
            }

            Assert.That(together.Count, Is.EqualTo(alone.Count), "with " + who + " co-players: length of the run");
        }

        // AI_CO_PLAYERS.md section 7: nobody runs in Tavi's strip for more than half a second. While he climbs out of the powder there
        // is no way of his to keep free, and in the yard a co-player that is hit plays that inside the ring.
        private void InTheWay(in RunnerState tavi, float[] inWay, List<string> faults, int run)
        {
            bool runs = tavi.Area != AreaId.Hall && (tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air);
            foreach (CrewView mate in Session.Crew.Crew)
            {
                bool slips = mate.State.Area == AreaId.Zone2 && Session.Crew.StateOf(mate.Id) == CrewState.Slip;
                bool inside = runs && mate.Drawn && !slips && mate.State.Feet.Y > -0.6f && CrewSight.InStrip(tavi, mate.State, Session.Course);
                float before = inWay[mate.Id];
                inWay[mate.Id] = inside ? before + Dt : 0f;
                if (before <= LongestInWay && inWay[mate.Id] > LongestInWay)
                {
                    faults.Add("run " + run + ": " + Session.Crew.Roster[mate.Id].name + " at m " + mate.State.M + " of " + mate.State.Area + ", Tavi at m " + tavi.M);
                }
            }
        }
    }
}
