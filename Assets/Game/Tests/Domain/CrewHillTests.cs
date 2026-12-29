using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>One co-player at a time, for two faults that whole runs show once in some hundred: at the shelters and after the boot.</summary>
    public sealed class CrewHillTests
    {
        private const float Tick = Rig.Step;

        /// <summary>
        /// The careful one goes for each shelter from every lane and with run-ups of 4 to 14 m, with no tyre on the hill. It gets in through
        /// the open low end or stays out: it never pushes against a wall from outside. A quick one used to slide past the open end and to
        /// stand beside the wall until the next tyre took it: in 8 of these 600 starts at level 21, in 90 at level 30, in none at level 8.
        /// </summary>
        /// <param name="level">Its level.</param>
        [TestCase(8)]
        [TestCase(21)]
        [TestCase(30)]
        public void NobodyPushesAgainstAShelterFromOutside(int level)
        {
            AreaData hill = HillTrial.Data;
            var roster = new CrewRoster(AreaReader.ReadFile<CrewData>("Crew/crew.json"));
            int starts = 0;
            int got = 0;
            var stuck = new List<string>();
            for (int leg = 0; leg < hill.shelters.Length; leg++)
            {
                for (int lane = 1; lane <= hill.lanes.count; lane++)
                {
                    for (float runUp = 4f; runUp < 14f; runUp += 0.25f)
                    {
                        starts++;
                        got += GetsIn(roster, level, leg, HillTrial.At(hill.crew.readM[leg] - runUp, HillShelter.LaneU(hill, lane)), out float pushed) ? 1 : 0;
                        if (pushed > 0.3f)
                        {
                            stuck.Add("shelter " + (leg + 1) + " from lane " + lane + ", run-up " + runUp + " m: " + pushed + " s");
                        }
                    }
                }
            }

            TestContext.WriteLine("level {0}: {1} starts, under the roof {2}, against a wall {3}", level, starts, got, stuck.Count);
            Assert.That(got, Is.GreaterThan(starts / 3), "it uses the shelters");
            Assert.That(stuck, Is.Empty, string.Join("\n", stuck));
        }

        /// <summary>
        /// The boot makes a co-player bounce out of the picture: over the next fence while that hides the landing from Tavi, and into the
        /// snow beside the yard when Tavi can be through the mouth by then. It used to land on the open floor before his eyes, and vanish.
        /// </summary>
        /// <param name="hitM">Where the boot lands, metres of the yard.</param>
        /// <param name="hitU">Across the yard.</param>
        /// <param name="from">Where Tavi is then.</param>
        /// <param name="runs">He runs on through the mouth of fence B. Else he stands.</param>
        /// <param name="snow">It ends in the snow.</param>
        [TestCase(38.3f, -1.26f, 40f, true, true)]
        [TestCase(44f, -5f, 26f, false, false)]
        public void NobodyVanishesAfterTheBoot(float hitM, float hitU, float from, bool runs, bool snow)
        {
            const int Level = 8;
            const float MouthU = 3f;
            CourseMap course = Rig.Course;
            var progress = new ProgressData { level = Level, crew = 2 };
            var boot = new Boot(course.Data(AreaId.Zone2), course);
            var crew = new CrewDirector(AreaReader.ReadFile<CrewData>("Crew/crew.json"), course, () => progress, new List<DangerClock> { boot });
            RunnerMotion tavi = Rig.Runner(Level, course.ToWorld(AreaId.Zone2, from, MouthU));
            crew.BeginRunAt(2, 1, tavi.State);
            int id = 0;
            while (id < CrewRoster.Count - 1 && crew.PlaceOf(id) != CrewPlace.Apron)
            {
                id++;
            }

            var camera = new CameraRules();
            camera.Snap(tavi.State);
            CameraPose pose = camera.Tick(tavi.State, default, 0f);
            crew.MotionOf(id).Place(course.ToWorld(AreaId.Zone2, hitM, hitU), 0f);
            boot.At = crew.MotionOf(id).State.Feet;
            for (int step = 0; step < 60 * 5 && crew.PlaceOf(id) != CrewPlace.Away; step++)
            {
                tavi.Tick(runs ? Rig.Push() : default, Tick);
                crew.ViewYaw = camera.Yaw;
                crew.Tick(tavi.State, default, Tick);
                pose = camera.Tick(tavi.State, default, Tick);
            }

            RunnerState last = crew.MotionOf(id).State;
            float height = crew.Roster[id].height;
            string where = "gone at m " + last.M + " u " + last.U + ", " + last.Feet.Y + " m high, Tavi at m " + tavi.State.M;
            Assert.That(crew.IsKnockedOut(id), Is.True);
            Assert.That(crew.PlaceOf(id), Is.EqualTo(CrewPlace.Away));
            Assert.That(tavi.State.M > course.Data(AreaId.Zone2).boxes[1].fence, Is.EqualTo(runs), "Tavi is through the mouth");
            Assert.That(new CrewEye(course).Sees(pose, last.Feet, height), Is.False, where);
            Assert.That(last.Feet.Y < -height, Is.EqualTo(snow), where);
        }

        /// <summary>
        /// Who is still on the hill when Tavi comes through the gate of zone 4 gets its draw for that zone there. It changes nothing on the
        /// way up: the co-player reads the rows at the same places and for the same time, also when the draw holds a mistake for zone 4.
        /// </summary>
        /// <param name="slip">The mistake drawn for zone 4.</param>
        /// <param name="at">Number of the danger for it.</param>
        [TestCase(Slip.None, 0)]
        [TestCase(Slip.Stare, 5)]
        public void TheDrawOfZoneFourChangesNothingOnTheHill(Slip slip, int at)
        {
            var roster = new CrewRoster(AreaReader.ReadFile<CrewData>("Crew/crew.json"));
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                var hill = new CrewPart { Id = id, Zone = 3, Role = CrewRole.Pace, Form = 1, Dice = 0.5f };
                CrewPart next = hill;
                next.Zone = 4;
                next.Slip = slip;
                next.SlipAt = at;
                foreach (float after in new[] { 2f, 5f, 9f })
                {
                    Assert.That(WayUp(roster, hill, next, after), Is.EqualTo(WayUp(roster, hill, null, after)), roster[id].name + " after " + after + " s");
                }
            }
        }

        // Sends one alone up the hill for 40 s, without a tyre on it, and notes where it is at each thought. After some seconds it may
        // get another draw.
        private static List<V3> WayUp(CrewRoster roster, in CrewPart part, CrewPart? next, float after)
        {
            const int Level = 8;
            var way = new List<V3>();
            var brain = new CrewBrain(roster, part.Id, HillTrial.Hill, () => Level);
            brain.BeginZone(part, 1);
            brain.Race();
            var nobody = new CrewView[CrewRoster.Count];
            for (int other = 0; other < nobody.Length; other++)
            {
                nobody[other].Id = other;
            }

            var away = new RunnerState { Grounded = true, Area = AreaId.Hall };
            RunnerMotion runner = Rig.Runner(Level, HillTrial.At(0.5f, 0f).Feet);
            RunnerInput input = default;
            for (int step = 0; runner.State.Area == AreaId.Zone3 && step < 60 * 40; step++)
            {
                if (next != null && step * Tick >= after)
                {
                    brain.ChangePart(next.Value);
                    next = null;
                }

                if (step % CrewBrain.StepsPerThought == 0)
                {
                    input = brain.Think(runner.State, away, nobody, default, HillTrial.Hill);
                    way.Add(runner.State.Feet);
                }

                runner.Tick(input, Tick);
            }

            Assert.That(next, Is.Null, roster[part.Id].name + " is still on the hill after " + after + " s");
            return way;
        }

        // Lets Bax, who shelters, run up to a shelter while Tavi is in the hall. Tells whether it got under the roof, and for how long it
        // pushed against a wall before.
        private static bool GetsIn(CrewRoster roster, int level, int leg, in RunnerState from, out float longest)
        {
            AreaData hill = HillTrial.Data;
            float wall = hill.shelters[leg].m;
            int id = 0;
            while (roster[id].name != "Bax")
            {
                id++;
            }

            var brain = new CrewBrain(roster, id, HillTrial.Hill, () => level);
            brain.BeginZone(new CrewPart { Id = id, Zone = 3, Role = CrewRole.Front, Form = 1 }, 1);
            brain.Race();
            var nobody = new CrewView[CrewRoster.Count];
            for (int other = 0; other < nobody.Length; other++)
            {
                nobody[other].Id = other;
            }

            var away = new RunnerState { Grounded = true, Area = AreaId.Hall };
            RunnerMotion runner = Rig.Runner(level, from.Feet);
            RunnerInput input = default;
            float pushes = 0f;
            longest = 0f;
            for (int step = 0; step < 60 * 5; step++)
            {
                input = step % CrewBrain.StepsPerThought == 0 ? brain.Think(runner.State, away, nobody, default, HillTrial.Hill) : input;
                runner.Tick(input, Tick);
                RunnerState now = runner.State;
                if (HillShelter.Covers(hill, now.M, now.U))
                {
                    return true;
                }

                bool beside = now.M > wall - 0.5f && now.M < wall + hill.shelters[leg].length;
                bool pushing = Math.Abs(input.MoveX) + Math.Abs(input.MoveZ) > 0.1f && Rig.SpeedOf(runner) < 0.1f;
                pushes = beside && pushing ? pushes + Tick : 0f;
                longest = Math.Max(longest, pushes);
            }

            return false;
        }

        // A landing of the boot without Klonk: it knocks out whoever is on one spot.
        private sealed class Boot : DangerClock
        {
            public Boot(AreaData area, ICourse course)
                : base(area, course)
            {
            }

            public V3 At { get; set; }

            public override HitCause Cause => HitCause.Boot;

            public override void Restart()
            {
            }

            public override void Tick(in RunnerState tavi, float dt)
            {
            }

            public override bool Hits(in RunnerState runner)
            {
                return Math.Abs(runner.Feet.X - At.X) < 0.5f && Math.Abs(runner.Feet.Z - At.Z) < 0.5f;
            }

            public override V3 CauseOf(in RunnerState runner)
            {
                return At;
            }

            public override void Fill(ref DangerView view)
            {
            }
        }
    }
}
