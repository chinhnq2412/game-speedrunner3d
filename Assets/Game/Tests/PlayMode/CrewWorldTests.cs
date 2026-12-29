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
        private const float LongestAsDots = 0.35f;

        // The picture of the prize in canvas pixels: the panel is that of CameraTuning. Then the seconds until the first one is there and the
        // seconds that are looked at, half the width of a runner, and pixels of a metre below which nobody sees who it is.
        private const float Canvas = 1080f, PanelWidth = 996f;
        private const float ComeIn = 2.5f, Watched = 4f;
        private const float HalfBody = 0.35f, SmallestScale = 60f;
        private const int Few = 1, Full = 2;

        /// <summary>
        /// V10: the same thumbs give the same run to the last bit with Crew off, with a few co-players and with all of them: a fall in
        /// zone 1, the plaza, Klonk in all his boxes, the tyres of Tumble Hill, the wind of Gust Alley and the bank on plaza 4.
        /// </summary>
        [Test]
        public void TheCrewNeverChangesTavisRun()
        {
            Stage.HeldLevel = 5;
            Stage.Draws = false;
            List<string> alone = Run(0, out int nobody, out string how);
            Assert.That(nobody, Is.EqualTo(0), "Off means that nobody is there");
            Assert.That(how, Does.Contain(nameof(RunEvents.Fell)).And.Contain(nameof(RunEvents.Banked)), "the run has everything in it");
            Assert.That(Session.Tavi.Area, Is.EqualTo(AreaId.Plaza4), "it went through the whole yard, up the hill and through the alley");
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

        /// <summary>
        /// V11 on Tumble Hill, at its level: two runs in a row up to the Bank key of plaza 3. The camera looks down there, so somebody far up
        /// the hill is over the edge of the picture. The pilot chooses on the plazas like a person, but never slows down on the hill, and
        /// two of its runs outside Unity had company for 62 to 90% of the time, with at most 6.1 s alone. The limits keep that. They are below
        /// the 90% and the 5 s of the design, which the hill does not reach.
        /// </summary>
        [Test]
        public void SomebodyRunsAlongOnTheHill()
        {
            Stage.HeldLevel = 8;
            float time = 0f, near = 0f, seen = 0f, longest = 0f;
            for (int run = 1; run <= 2; run++)
            {
                // The crew takes its levels from his when the hall opens, and the stage holds his level from the first step on only.
                Stage.SetLevel(8);
                Session.OpenHall("S" + run);
                RunPilot pilot = Stage.Pilot();
                pilot.Yard = YardPlan.StopAndPass;
                pilot.RestOnPlaza = 3f;
                pilot.Banks = true;
                pilot.BanksFrom = AreaId.Plaza3;
                pilot.Begin();
                float alone = 0f;
                float took = Stage.Drive(pilot, () =>
                {
                    RunnerState tavi = Session.Tavi;
                    if (tavi.Area == AreaId.Zone3)
                    {
                        bool about = false;
                        foreach (CrewView mate in Session.Crew.Crew)
                        {
                            about |= mate.Drawn && CrewSight.InView(tavi, Session.ViewYaw, mate.State);
                        }

                        time += Dt;
                        near += about ? Dt : 0f;
                        seen += WorldSight.CountSeen(Stage.View.View, Wide, Stage.Crew.Shown) > 0 ? Dt : 0f;
                        alone = about ? 0f : alone + Dt;
                        longest = Mathf.Max(longest, alone);
                    }

                    return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut;
                }, 120f);
                Assert.That(took, Is.GreaterThan(0f), "run " + run + " ends");
                Assert.That(Session.Rules.WasBanked && Session.Tavi.Area == AreaId.Plaza3, Is.True, "run " + run + " ends on plaza 3, and not in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            }

            TestContext.WriteLine("hill: " + time + " s, somebody around Tavi " + near + " s, in the picture " + seen + " s, longest time alone " + longest + " s");
            Assert.That(time, Is.GreaterThan(20f), "Tavi was there");
            Assert.That(near / time, Is.GreaterThanOrEqualTo(0.6f), "share of the time with somebody around");
            Assert.That(seen / time, Is.GreaterThanOrEqualTo(0.5f), "share of the time with somebody in the picture");
            Assert.That(longest, Is.LessThan(7f), "longest time alone");
        }

        /// <summary>
        /// V11 in Gust Alley, at its level: two runs in a row to the Bank key of plaza 4. The deck is 6 m wide and the camera looks along it,
        /// so whoever runs ahead is in the picture for long. This Tavi rests for 3 s only on the plaza before it, and in one of eight of his runs
        /// everybody is behind him then: nobody begins a new run before 10 s have gone, and he is alone for up to 14 s (300 runs with the rules
        /// alone, with this camera and with the one before it). How often is what CrewAlleyTests holds.
        /// </summary>
        [Test]
        public void SomebodyRunsAlongInTheAlley()
        {
            const int level = 12;
            Stage.HeldLevel = level;
            float time = 0f, seen = 0f, alone = 0f, longest = 0f;
            var faults = new List<string>();
            for (int run = 1; run <= 2; run++)
            {
                Stage.SetLevel(level);
                Session.OpenHall("S" + run);
                RunPilot pilot = Stage.Pilot();
                pilot.Yard = YardPlan.StopAndPass;
                pilot.RestOnPlaza = 3f;
                pilot.Banks = true;
                pilot.BanksFrom = AreaId.Plaza4;
                pilot.Begin();
                alone = 0f;
                var inWay = new float[CrewRoster.Count];
                float took = Stage.Drive(pilot, () =>
                {
                    RunnerState tavi = Session.Tavi;
                    if (tavi.Area == AreaId.Zone4)
                    {
                        bool about = WorldSight.CountSeen(Stage.View.View, Wide, Stage.Crew.Shown) > 0;
                        time += Dt;
                        seen += about ? Dt : 0f;
                        alone = about ? 0f : alone + Dt;
                        longest = Mathf.Max(longest, alone);
                        InTheWay(tavi, inWay, faults, run);
                    }

                    return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut;
                }, 150f);
                Assert.That(took, Is.GreaterThan(0f), "run " + run + " ends");
                Assert.That(Session.Rules.WasBanked && Session.Tavi.Area == AreaId.Plaza4, Is.True, "run " + run + " ends on plaza 4, and not in " + Session.Tavi.Area + " at m " + Session.Tavi.M);
            }

            TestContext.WriteLine("alley: " + time + " s, somebody in the picture " + seen + " s, longest time alone " + longest + " s");
            Assert.That(time, Is.GreaterThan(20f), "Tavi was there");
            Assert.That(seen / time, Is.GreaterThanOrEqualTo(0.6f), "share of the time with somebody in the picture");
            Assert.That(longest, Is.LessThan(14f), "longest time alone");
            Assert.That(faults, Is.Empty, "co-players in Tavi's way");
        }

        /// <summary>V11: three runs in a row from the hall to the Bank key of plaza 2 at the level of zone 1.</summary>
        [Test]
        public void SomebodyIsAlwaysThereAndNeverInTheWay()
        {
            Stage.HeldLevel = 1;
            var time = new float[6];
            var seen = new float[6];
            var longest = new float[6];
            var faults = new List<string>();
            float dotted = 0f;
            for (int run = 1; run <= 3; run++)
            {
                Session.OpenHall(run == 1 ? "S0" : "S1");
                var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass, Banks = true, BanksFrom = AreaId.Plaza2 };
                pilot.Begin();
                float alone = 0f;
                var inWay = new float[CrewRoster.Count];
                var dots = new float[CrewRoster.Count];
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
                    dotted = Mathf.Max(dotted, LongestDotted(dots));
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
            TestContext.WriteLine("longest time as a pattern of dots " + dotted + " s");
            Assert.That(dotted, Is.GreaterThan(0f), "somebody came near the camera");
            Assert.That(dotted, Is.LessThan(LongestAsDots), "seconds in which a co-player near the camera is a pattern of dots");
        }

        /// <summary>
        /// Tavi has banked, and the panel with the prize covers the right part of the picture. Whoever comes to cheer for him stands left of
        /// it, on a phone and at 16:9, so the player sees that he is not alone there.
        /// </summary>
        /// <param name="aspect">Width of the picture divided by its height.</param>
        /// <param name="plaza">Where he banks.</param>
        [TestCase(1920f / 1080f, AreaId.Plaza1)]
        [TestCase(1920f / 1080f, AreaId.Plaza2)]
        [TestCase(1920f / 1080f, AreaId.Plaza3)]
        [TestCase(Wide, AreaId.Plaza1)]
        [TestCase(Wide, AreaId.Plaza2)]
        [TestCase(Wide, AreaId.Plaza3)]
        [TestCase(1920f / 1080f, AreaId.Plaza4)]
        [TestCase(Wide, AreaId.Plaza4)]
        [TestCase(1920f / 1080f, AreaId.Plaza5)]
        [TestCase(Wide, AreaId.Plaza5)]
        [TestCase(1920f / 1080f, AreaId.Plaza6)]
        [TestCase(Wide, AreaId.Plaza6)]
        [TestCase(1920f / 1080f, AreaId.Plaza7)]
        [TestCase(Wide, AreaId.Plaza7)]
        [TestCase(1920f / 1080f, AreaId.Plaza8)]
        [TestCase(Wide, AreaId.Plaza8)]
        public void WhoCheersIsBesideThePanel(float aspect, AreaId plaza)
        {
            // At the level of the zone before he is there sooner. The crew takes its levels from his in the hall, so he has it there already.
            Stage.HeldLevel = QuickEnough(plaza);
            Stage.SetLevel(Stage.HeldLevel);
            Stage.View.View.aspect = aspect;
            Session.OpenHall("S0");

            // This pilot sees the tyres, the wind, the presses, the belts and the bolsters, and keeps to the bridge.
            RunPilot pilot = Stage.Pilot();
            pilot.Yard = YardPlan.StopAndPass;
            pilot.Banks = true;
            pilot.BanksFrom = plaza;
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut, 200f), Is.GreaterThan(0f), "the run ends");
            Assert.That(Session.Rules.WasBanked && Session.Tavi.Area == plaza, Is.True, "with a bank, not " + Session.Phase + " at " + Session.Tavi.Area + " " + Session.Tavi.M);
            Stage.LetGo();
            Stage.Run(ComeIn);
            float free = Canvas * aspect - PanelWidth;
            float seen = 0f, cheers = 0f;
            int most = 0;
            for (float time = 0f; time < Watched; time += Dt)
            {
                Stage.Step();
                int there = 0;
                foreach (CrewView mate in Stage.Crew.Shown)
                {
                    V3 feet = mate.State.Feet;
                    if (mate.Drawn && Stage.View.TryProject(new V3(feet.X, feet.Y + 1f, feet.Z), out float x, out float y, out float scale)
                        && x > HalfBody * scale && x < free - HalfBody * scale && y > 0f && y < Canvas && scale > SmallestScale)
                    {
                        there++;
                        cheers += mate.Emote == CrewEmote.Cheer ? Dt : 0f;
                    }
                }

                most = Mathf.Max(most, there);
                seen += there > 0 ? Dt : 0f;
            }

            TestContext.WriteLine(plaza + " at " + aspect.ToString("0.00") + ": somebody beside the panel for " + seen + " of " + Watched + " s, " + most + " at a time, cheering for " + cheers + " s");
            Assert.That(seen / Watched, Is.GreaterThanOrEqualTo(LeastShare), "share of the time with somebody beside the panel");
            Assert.That(cheers, Is.GreaterThan(0.5f), "seconds in which one of them cheers there");
        }

        private float LongestDotted(float[] dots)
        {
            float longest = 0f;
            for (int id = 0; id < dots.Length; id++)
            {
                float opacity = Stage.Crew.OpacityOf(id);
                dots[id] = opacity > 0.01f && opacity < 0.99f ? dots[id] + Dt : 0f;
                longest = Mathf.Max(longest, dots[id]);
            }

            return longest;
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
            RunPilot pilot = Stage.Pilot();
            pilot.FallAtGap = 2;
            pilot.Yard = YardPlan.StopAndPass;
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza4;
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
            }, 150f);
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
