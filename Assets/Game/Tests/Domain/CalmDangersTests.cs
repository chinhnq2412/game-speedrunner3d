using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The help option "Calm dangers", GDD.md 9: Klonk and the tyres run at 0.8 of their speed. Everything they show and do stays the same,
    /// it only takes longer, and a runner sees the time that he really has.
    /// </summary>
    public sealed class CalmDangersTests
    {
        private const float Tick = Rig.Step;
        private const float Calm = DangerClock.CalmPace;

        /// <summary>
        /// A danger takes the wish over when it begins anew and at no other moment: a ring that lies on the floor lands when it said it would.
        /// </summary>
        [Test]
        public void ThePaceChangesOnlyAtANewStart()
        {
            foreach (DangerClock danger in new DangerClock[] { Klonk(false), HillTrial.Clock() })
            {
                Assert.That(danger.Pace, Is.EqualTo(1f), "the usual pace");
                danger.Calm = true;
                danger.Tick(At(1f, 0f), Tick);
                Assert.That(danger.Pace, Is.EqualTo(1f), "it runs already");
                danger.Restart();
                Assert.That(danger.Pace, Is.EqualTo(0.8f), "calm from the new start on");
                danger.Calm = false;
                danger.Tick(At(1f, 0f), Tick);
                Assert.That(danger.Pace, Is.EqualTo(0.8f), "it runs already");
                danger.Restart();
                Assert.That(danger.Pace, Is.EqualTo(1f), "the usual pace again");
            }
        }

        /// <summary>Every danger tells its pace in the view, and a view that nobody has written has the usual one: nobody may divide by 0.</summary>
        [Test]
        public void EveryViewHasAPace()
        {
            Assert.That(DangerClock.PaceOf(default(DangerView)), Is.EqualTo(1f));
            foreach (bool calm in new[] { false, true })
            {
                foreach (DangerClock danger in new DangerClock[] { Klonk(calm), Tyres(calm) })
                {
                    DangerView view = default;
                    danger.Fill(ref view);
                    Assert.That(view.Pace, Is.EqualTo(calm ? 0.8f : 1f));
                    Assert.That(DangerClock.PaceOf(view), Is.EqualTo(view.Pace));
                }
            }
        }

        /// <summary>The practice in box A: the ring locks at 0.3 s, the boot lands at 1.2 s and is free at 3 s, each divided by the pace.</summary>
        [Test]
        public void KlonksPracticeTakesLonger()
        {
            KlonkClock klonk = Klonk(true);
            RunnerState tavi = At(1f, 0f);
            float locked = 0f, landed = 0f, free = 0f;
            klonk.Tick(tavi, Tick);
            for (int i = 1; i <= 300 && free <= 0f; i++)
            {
                klonk.Tick(tavi, Tick);
                DangerView view = View(klonk);
                locked = locked <= 0f && view.RingLocked ? i * Tick : locked;
                landed = klonk.LandedNow ? i * Tick : landed;
                free = landed > 0f && !view.BootDown ? i * Tick : 0f;
                if (view.Marks.Count > 0)
                {
                    float seconds = view.Marks[0].TimeLeft / DangerClock.PaceOf(view);
                    Assert.That(seconds, Is.EqualTo(1.5f - i * Tick).Within(1e-3f), "the ring tells the time that is really left");
                }
            }

            Assert.That(locked, Is.EqualTo(0.375f).Within(Tick));
            Assert.That(landed, Is.EqualTo(1.5f).Within(Tick));
            Assert.That(free, Is.EqualTo(3.75f).Within(Tick));
        }

        /// <summary>One cycle in a box takes 4.2 s / 0.8 = 5.25 s, and from the lock to the landing there are 1.125 s instead of 0.9 s.</summary>
        /// <param name="box">Number of the box.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void KlonksCycleTakesLonger(int box)
        {
            KlonkClock klonk = Klonk(true);
            BoxData[] boxes = Rig.Course.Data(AreaId.Zone2).boxes;
            for (int next = 0; next < box; next++)
            {
                RunnerState through = At(boxes[next].fence + 1f, 0f);
                for (int i = 0; i < 60 * 5; i++)
                {
                    klonk.Tick(through, Tick);
                }
            }

            Assert.That(klonk.Box, Is.EqualTo(box));
            RunnerState tavi = At(boxes[box].line + 6f, 0f);
            int locked = 0, last = 0, cycles = 0;
            bool was = false;
            for (int i = 1; i < 60 * 25; i++)
            {
                klonk.Tick(tavi, Tick);
                bool locks = View(klonk).RingLocked;
                locked = locks && !was ? i : locked;
                was = locks;
                if (klonk.LandedNow && klonk.Stage == KlonkStage.Stuck)
                {
                    Assert.That((i - locked) * Tick, Is.EqualTo(0.9f / Calm).Within(1.5f * Tick), "lock to landing");
                    Assert.That(cycles == 0 || Math.Abs(((i - last) * Tick) - (4.2f / Calm)) < 1.5f * Tick, Is.True, "a cycle of " + ((i - last) * Tick) + " s");
                    last = i;
                    cycles++;
                }
            }

            Assert.That(cycles, Is.InRange(4, 5));
        }

        /// <summary>
        /// The ring still lies where a runner will be who runs straight on, though the boot takes longer: the yard asks for a turn as ever. And
        /// who turns a quarter of a second after the lock has more room than at the usual pace.
        /// </summary>
        /// <param name="level">Speed level.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(4)]
        [TestCase(8)]
        public void KlonkAimsForHisOwnPace(int level)
        {
            Assert.That(ThroughTheYard(level, false, false, out float beside), Is.False, "straight on, the usual pace");
            Assert.That(ThroughTheYard(level, true, false, out float besideCalm), Is.False, "straight on, calm");
            ThroughTheYard(level, false, true, out float usual);
            ThroughTheYard(level, true, true, out float room);
            TestContext.WriteLine("level {0}: straight on {1:F2} m from the first ring, {2:F2} m with calm dangers; after a turn {3:F2} m and {4:F2} m", level, beside, besideCalm, usual, room);
            Assert.That(besideCalm, Is.LessThan(beside + 0.5f), "the ring lies where he will be when the calm boot lands");
            Assert.That(room, Is.GreaterThan(usual + 0.3f), "metres from the ring at the landing");
        }

        /// <summary>
        /// Training lets a runner outrun Klonk in the end, and a slower Klonk is outrun sooner: that is the help. He is no walk-over for all
        /// that: far above the level the yard is made for a straight run is still hit.
        /// </summary>
        [Test]
        public void ACalmKlonkIsOutrunALittleSooner()
        {
            int usual = FirstThrough(false);
            int calm = FirstThrough(true);
            TestContext.WriteLine("straight through the yard from level {0} on, with calm dangers from level {1} on", usual, calm);
            Assert.That(calm, Is.LessThan(usual));
            Assert.That(calm, Is.GreaterThan(SpeedLadder.RecommendedLevel(2) + 5));
        }

        /// <summary>The tyres roll at 7.2 m/s, a row starts every 4.25 s, and the rows are as far apart as ever: 30.6 m.</summary>
        [Test]
        public void TyresRollSlower()
        {
            TyreClock tyres = Tyres(true);
            RunnerState far = HillTrial.At(0f, 0f);
            tyres.Tick(far, Tick);
            float from = tyres.PlaceOf(5);
            for (int i = 0; i < 60 * 10; i++)
            {
                tyres.Tick(far, Tick);
                Assert.That(tyres.PlaceOf(6) - tyres.PlaceOf(5), Is.EqualTo(30.6f).Within(1e-3f), "metres between two rows");
            }

            Assert.That(from - tyres.PlaceOf(5), Is.EqualTo(72f).Within(1e-2f), "metres in 10 s");
            Assert.That(30.6f / (HillTrial.Data.tyres.speed * tyres.Pace), Is.EqualTo(4.25f).Within(1e-3f), "seconds from row to row");
        }

        /// <summary>
        /// A co-player rolls the rows on in its head at the pace they really have. One that took calm tyres for quick ones would only be too
        /// careful, and no whole run would tell; so its reader of the rows, which no other assembly sees, is asked itself.
        /// </summary>
        /// <param name="calm">With calm dangers.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void TheCrewReadsTheRowsAtTheirPace(bool calm)
        {
            const float Ahead = 1.5f;
            Type type = typeof(TyreClock).Assembly.GetType("SpeedRunner.Domain.HillRows", true);
            object rows = Activator.CreateInstance(type, HillTrial.Data);
            TyreClock tyres = Tyres(calm);
            RunnerState far = HillTrial.At(0f, 0f);
            for (int i = 0; i < 60; i++)
            {
                tyres.Tick(far, Tick);
            }

            type.GetMethod("Read").Invoke(rows, new object[] { View(tyres) });
            int count = (int)type.GetProperty("Count").GetValue(rows);
            Assert.That(count, Is.GreaterThanOrEqualTo(3), "rows it sees");
            var thought = new float[count];
            for (int row = 0; row < count; row++)
            {
                thought[row] = (float)type.GetMethod("PlaceOf").Invoke(rows, new object[] { row, Ahead });
            }

            for (int i = 0; i < (int)Math.Round(Ahead / Tick); i++)
            {
                tyres.Tick(far, Tick);
            }

            foreach (float m in thought)
            {
                float nearest = float.MaxValue;
                for (int row = 0; row < 12; row++)
                {
                    nearest = Math.Min(nearest, Math.Abs(tyres.PlaceOf(row) - m));
                }

                Assert.That(nearest, Is.LessThan(0.05f), "metres between the row it thought of and the real one");
            }
        }

        /// <summary>A place on the ramp is marked for a quarter longer before the tyre is there.</summary>
        [Test]
        public void TheBandWarnsLonger()
        {
            float usual = WarnedFor(false);
            float calm = WarnedFor(true);
            TestContext.WriteLine("a band warns for {0:F3} s, and for {1:F3} s with calm dangers", usual, calm);
            Assert.That(calm, Is.EqualTo(usual / Calm).Within(2f * Tick));
        }

        /// <summary>The automatic player gets up the hill with calm dangers too: it reads the rows at the pace they really have.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(3)]
        [TestCase(8)]
        [TestCase(20)]
        public void ThePilotClimbsTheHill(int level)
        {
            for (float wait = 0f; wait < 4.2f; wait += 0.6f)
            {
                HillRun run = HillTrial.Run(level, wait, 0f, true);
                Assert.That(run.Through, Is.True, "after " + wait + " s");
                Assert.That(run.Hits, Is.EqualTo(0), "after " + wait + " s");
            }
        }

        private static int FirstThrough(bool calm)
        {
            int level = 0;
            while (level < SpeedLadder.MaxLevel && !ThroughTheYard(level, calm, false, out _))
            {
                level++;
            }

            return level;
        }

        // Seconds for which a place of the ramp is marked before a tyre touches it.
        private static float WarnedFor(bool calm)
        {
            TyreClock tyres = Tyres(calm);
            RunnerState far = HillTrial.At(0f, 0f);
            RunnerState place = HillTrial.At(80f, 0f);
            bool free = false;
            int since = 0;
            for (int i = 0; i < 60 * 30; i++)
            {
                tyres.Tick(far, Tick);
                bool hits = tyres.Hits(place);
                if (hits && since > 0)
                {
                    return since * Tick;
                }

                // A band that lies here from the beginning on has not been seen to come.
                bool marked = HillTrial.Marked(View(tyres), place.M, place.U);
                free |= !marked && !hits;
                since = free && marked ? since + 1 : 0;
            }

            Assert.Fail("no tyre came to m 80");
            return 0f;
        }

        // Runs from the first plaza through the yard, at each ring straight on or away from it. Gives the distance from the first ring that
        // was meant for him at its landing.
        private static bool ThroughTheYard(int level, bool calm, bool turns, out float room)
        {
            KlonkClock klonk = Klonk(calm);
            RunnerMotion tavi = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Plaza1, 18f, 0f));
            room = -1f;
            int since = -1;
            for (int i = 0; i < 60 * 40 && tavi.State.Area != AreaId.Plaza2; i++)
            {
                klonk.Tick(tavi.State, Tick);
                DangerView view = View(klonk);
                since = view.RingLocked && klonk.Stage == KlonkStage.Stomping ? since + 1 : -1;
                tavi.Tick(Rig.Push(turns && since * Tick >= 0.25f - 1e-4f ? -45f : 0f), Tick);
                if (klonk.LandedNow && klonk.Stage == KlonkStage.Stuck && klonk.Box > 0)
                {
                    float dx = view.Boot.X - tavi.State.Feet.X;
                    float dz = view.Boot.Z - tavi.State.Feet.Z;
                    room = room < 0f ? (float)Math.Sqrt((dx * dx) + (dz * dz)) : room;
                    if (turns)
                    {
                        return true;
                    }
                }

                if (klonk.Hits(tavi.State))
                {
                    return false;
                }
            }

            return tavi.State.Area == AreaId.Plaza2;
        }

        private static KlonkClock Klonk(bool calm)
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course) { Calm = calm };
            klonk.Restart();
            return klonk;
        }

        private static TyreClock Tyres(bool calm)
        {
            TyreClock tyres = HillTrial.Clock();
            tyres.Calm = calm;
            tyres.Restart();
            return tyres;
        }

        private static RunnerState At(float m, float u)
        {
            return new RunnerState { Area = AreaId.Zone2, M = m, U = u, Feet = Rig.Course.ToWorld(AreaId.Zone2, m, u), Grounded = true, Mode = RunnerMode.Run };
        }

        private static DangerView View(DangerClock danger)
        {
            DangerView view = default;
            danger.Fill(ref view);
            return view;
        }
    }
}
