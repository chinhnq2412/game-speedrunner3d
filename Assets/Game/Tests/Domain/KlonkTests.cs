using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// T6 and T7: Klonk's clock in the four boxes, what his ring and his boot hit, and what a turn away from the ring does. Boxes have
    /// the numbers 0 to 3 for A to D.
    /// </summary>
    public sealed class KlonkTests
    {
        private const float Tick = Rig.Step;

        /// <summary>The demonstration: the ring locks at 0.3 s, the boot lands at 1.2 s and is free at 3.0 s.</summary>
        [Test]
        public void DemonstrationKeepsItsTimes()
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            RunnerState tavi = At(1f, 0f);
            float locked = 0f, landed = 0f, free = 0f;
            klonk.Tick(tavi, Tick);
            for (int i = 1; i <= 240 && free <= 0f; i++)
            {
                klonk.Tick(tavi, Tick);
                DangerView view = View(klonk);
                locked = locked <= 0f && view.RingLocked ? i * Tick : locked;
                landed = klonk.LandedNow ? i * Tick : landed;
                free = landed > 0f && !view.BootDown ? i * Tick : 0f;
                if (view.Marks.Count > 0)
                {
                    Assert.That(view.Marks[0].M, Is.EqualTo(12f));
                    Assert.That(view.Marks[0].U, Is.EqualTo(-7f));
                    Assert.That(view.Marks[0].TimeLeft, Is.EqualTo(1.2f - i * Tick).Within(1e-3f));
                }
            }

            Assert.That(locked, Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(landed, Is.EqualTo(1.2f).Within(1e-4f));
            Assert.That(free, Is.EqualTo(3f).Within(1e-4f));
        }

        /// <summary>
        /// The timeline of each box (LEVEL_DESIGN.md 4.2): the moment Tavi is through the fence before it Klonk springs back to the
        /// spot of the box, 1.4 s. He walks for 1.5 s, the ring locks, the boot lands 0.9 s later and is stuck for 1.8 s.
        /// </summary>
        /// <param name="box">Number of the box.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void EveryBoxKeepsItsTimeline(int box)
        {
            KlonkClock klonk = AtSpringTo(box);
            BoxData data = Rig.Course.Data(AreaId.Zone2).boxes[box];
            RunnerState tavi = At(data.line + 6f, 1f);
            int step = 1;
            int back = 0, locked = 0, landed = 0, free = 0;
            for (; step < 60 * 7 && free == 0; step++)
            {
                klonk.Tick(tavi, Tick);
                DangerView view = View(klonk);
                if (back == 0 && klonk.LandedNow)
                {
                    back = step;
                    Assert.That(klonk.BodyM, Is.EqualTo(data.spot[0]).Within(1e-3f), "he comes down on his spot");
                    Assert.That(klonk.BodyU, Is.EqualTo(data.spot[1]).Within(1e-3f), "he comes down on his spot");
                }
                else if (back > 0 && locked == 0 && view.RingLocked && klonk.Stage == KlonkStage.Stomping)
                {
                    locked = step;
                    Assert.That(view.Marks[0].M, Is.EqualTo(tavi.M).Within(1e-3f), "the ring lies on Tavi");
                    Assert.That(view.Marks[0].U, Is.EqualTo(tavi.U).Within(1e-3f), "the ring lies on Tavi");
                }
                else if (locked > 0 && klonk.LandedNow)
                {
                    landed = step;
                }
                else if (landed > 0 && !view.BootDown)
                {
                    free = step;
                }
            }

            Assert.That(klonk.Box, Is.EqualTo(box));
            Assert.That(back * Tick, Is.EqualTo(1.4f).Within(Tick * 1.5f), "spring back");
            Assert.That((locked - back) * Tick, Is.EqualTo(1.5f).Within(Tick * 1.5f), "walk");
            Assert.That((landed - locked) * Tick, Is.EqualTo(0.9f).Within(Tick * 1.5f), "lock to landing");
            Assert.That((free - landed) * Tick, Is.EqualTo(1.8f).Within(Tick * 1.5f), "stuck");
        }

        /// <summary>One cycle is 4.2 s: 1.5 s of walk, 0.9 s from the lock to the landing, 1.8 s stuck.</summary>
        /// <param name="box">Number of the box.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void CycleTakesFourPointTwoSeconds(int box)
        {
            KlonkClock klonk = InBox(box);
            RunnerState tavi = At(Rig.Course.Data(AreaId.Zone2).boxes[box].line + 6f, 0f);
            float last = 0f;
            int cycles = 0;
            for (int i = 1; i < 60 * 20; i++)
            {
                klonk.Tick(tavi, Tick);
                if (klonk.LandedNow && klonk.Stage == KlonkStage.Stuck)
                {
                    if (cycles > 0)
                    {
                        Assert.That(i * Tick - last, Is.EqualTo(4.2f).Within(1e-3f));
                    }

                    last = i * Tick;
                    cycles++;
                }
            }

            Assert.That(cycles, Is.InRange(4, 5));
        }

        /// <summary>
        /// The landing hits at 2.9 m from the ring's centre and not at 3.1 m, on the ground and in the air; before it nothing hits,
        /// not even on the centre. Then the stuck boot hits at 1.1 m and not at 1.3 m.
        /// </summary>
        /// <param name="landing">Which landing: "demo", "spring" or "aimed".</param>
        /// <param name="box">Number of the box in which it is.</param>
        [TestCase("demo", 0)]
        [TestCase("aimed", 0)]
        [TestCase("spring", 1)]
        [TestCase("aimed", 1)]
        [TestCase("spring", 2)]
        [TestCase("aimed", 2)]
        [TestCase("spring", 3)]
        [TestCase("aimed", 3)]
        public void LandingHitsTheWholeRing(string landing, int box)
        {
            KlonkClock klonk;
            RunnerState tavi = At(Rig.Course.Data(AreaId.Zone2).boxes[box].line + 6f, 0f);
            if (landing == "demo")
            {
                klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
                tavi = At(1f, 6f);
                klonk.Tick(tavi, Tick);
            }
            else
            {
                klonk = landing == "spring" ? AtSpringTo(box) : InBox(box);
            }

            Assert.That(klonk.Box, Is.EqualTo(box));
            float m = 0f, u = 0f;
            for (int i = 0; i < 60 * 6; i++)
            {
                klonk.Tick(tavi, Tick);
                DangerView view = View(klonk);
                if (view.Marks.Count > 0)
                {
                    m = view.Marks[0].M;
                    u = view.Marks[0].U;
                    Assert.That(klonk.Hits(At(m, u)), Is.False, "a mark that only warns must not hit");
                }

                if (klonk.LandedNow)
                {
                    break;
                }
            }

            Assert.That(klonk.LandedNow, Is.True);
            if (landing == "aimed")
            {
                Assert.That(m, Is.EqualTo(tavi.M).Within(1e-3f), "aimed at Tavi");
                Assert.That(u, Is.EqualTo(tavi.U).Within(1e-3f), "aimed at Tavi");
            }

            foreach (float height in new[] { 0f, 1.9f })
            {
                foreach (float turn in new[] { 0f, 1.1f, 2.7f, 4.9f })
                {
                    float dm = (float)Math.Cos(turn), du = (float)Math.Sin(turn);
                    Assert.That(klonk.Hits(At(m + 2.9f * dm, u + 2.9f * du, height)), Is.True, "2.9 m");
                    Assert.That(klonk.Hits(At(m + 3.1f * dm, u + 3.1f * du, height)), Is.False, "3.1 m");
                }
            }

            if (landing == "spring")
            {
                klonk.Tick(tavi, Tick);
                Assert.That(klonk.Hits(At(m, u)), Is.False, "after a spring-back no boot is stuck");
                return;
            }

            for (int i = 0; i < 100; i++)
            {
                klonk.Tick(tavi, Tick);
                Assert.That(klonk.Hits(At(m + 1.1f, u)), Is.True, "1.1 m from the stuck boot");
                Assert.That(klonk.Hits(At(m, u - 1.3f)), Is.False, "1.3 m from the stuck boot");
                Assert.That(klonk.Hits(At(m + 2.9f, u)), Is.False, "2.9 m from the stuck boot");
            }
        }

        /// <summary>A straight run is hit by the landing in box B, at the m the plan gives.</summary>
        /// <param name="level">Level, held.</param>
        /// <param name="place">m of the hit.</param>
        /// <param name="time">Seconds since the gate.</param>
        [TestCase(0, 47f, 7.8f)]
        [TestCase(1, 48.2f, 7.58f)]
        [TestCase(4, 52.2f, 7.04f)]
        [TestCase(5, 54f, 6.9f)]
        [TestCase(6, 55.1f, 6.8f)]
        public void StraightRunIsHit(int level, float place, float time)
        {
            Assert.That(Dodge(level, 9f, 0f, out _, out float m, out float seconds), Is.True);
            Assert.That(m, Is.EqualTo(place).Within(0.5f));
            Assert.That(seconds, Is.EqualTo(time).Within(0.1f));
        }

        /// <summary>The table of UNITY_PLAN.md 6.4: distance from the ring's centre at the landing after a turn to the left, where mouth B is open.</summary>
        /// <param name="level">Level, held.</param>
        /// <param name="degrees">Angle of the turn.</param>
        /// <param name="delay">Seconds after the lock.</param>
        /// <param name="distance">Metres from the ring's centre.</param>
        /// <param name="hit">Whether the landing hits.</param>
        [TestCase(0, 45f, 0.25f, 2.81f, true)]
        [TestCase(1, 45f, 0.25f, 2.96f, true)]
        [TestCase(1, 60f, 0.25f, 3.79f, false)]
        [TestCase(1, 45f, 0.15f, 3.45f, false)]
        [TestCase(3, 45f, 0.25f, 3.26f, false)]
        [TestCase(4, 45f, 0.25f, 3.41f, false)]
        [TestCase(6, 45f, 0.25f, 3.71f, false)]
        public void TurnAway(int level, float degrees, float delay, float distance, bool hit)
        {
            Assert.That(Dodge(level, delay, -degrees, out float away, out _, out _), Is.EqualTo(hit));
            Assert.That(away, Is.EqualTo(distance).Within(0.05f));
        }

        /// <summary>
        /// The dodge of the plan in every box: Tavi stands 8 m past the white line until the ring locks on him. A 45 degree turn to
        /// the mouth 0.25 s later is out of the ring at level 4, at each of the three fences, and who stays is hit.
        /// </summary>
        /// <param name="box">Number of the box.</param>
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        public void TheSameTurnClearsEveryBox(int box)
        {
            foreach (bool turns in new[] { true, false })
            {
                KlonkClock klonk = InBox(box);
                BoxData data = Rig.Course.Data(AreaId.Zone2).boxes[box];
                RunnerMotion runner = Rig.Runner(4, Rig.Course.ToWorld(AreaId.Zone2, data.line + 1f, 0f));
                float mouth = (data.mouth[0] + data.mouth[1]) * 0.5f;
                int since = -1;
                bool hit = false;
                for (int i = 0; i < 60 * 6; i++)
                {
                    klonk.Tick(runner.State, Tick);
                    since = since >= 0 || (View(klonk).RingLocked && klonk.Stage == KlonkStage.Stomping) ? since + 1 : -1;
                    if (klonk.LandedNow)
                    {
                        hit = klonk.Hits(runner.State);
                        break;
                    }

                    // Straight on when the lock comes, as a runner is, then to the side of the mouth.
                    bool away = turns && since * Tick >= 0.25f - 1e-4f;
                    runner.Tick(since < 0 && klonk.Stage != KlonkStage.Stomping && runner.State.M > data.line + 8f ? default : Rig.Push(away ? (mouth > 0f ? -45f : 45f) : 0f), Tick);
                    if (!turns && since >= 0)
                    {
                        // Who stays stands where the ring lies.
                        runner.Place(runner.State.Feet, 0f);
                    }
                }

                Assert.That(since, Is.GreaterThan(0), "a ring has locked");
                Assert.That(hit, Is.EqualTo(!turns), turns ? "turns away" : "stays");
            }
        }

        /// <summary>
        /// Nobody up to level 21 gets through the yard by running straight ahead along the middle: a runner who would be through a fence
        /// before the ring locks is aimed at earlier. From level 24 on he is out of every box before Klonk is there, the reward of training.
        /// Every ring is seen to follow for 0.35 s and then lies still for 0.9 s, however early he aims. This holds for who runs in from the
        /// gate; who waits in box A until Klonk is free meets him sooner.
        /// </summary>
        [Test]
        public void RunningStraightAheadIsNoWayThrough()
        {
            for (int level = 0; level <= SpeedLadder.MaxLevel; level++)
            {
                for (float u = -0.6f; u <= 0.61f; u += 0.3f)
                {
                    bool hit = Straight(level, u, out float follows, out float still, out string where);
                    TestContext.WriteLine("level " + level + ", u " + u + ": " + where);
                    Assert.That(follows, Is.GreaterThanOrEqualTo(0.35f - 1.5f * Tick), "level " + level + ", u " + u + ": seconds a ring follows him");
                    Assert.That(still, Is.GreaterThanOrEqualTo(0.9f - 1.5f * Tick), "level " + level + ", u " + u + ": seconds it lies still");
                    if (level <= 21 || level >= 24)
                    {
                        Assert.That(hit, Is.EqualTo(level <= 21), "level " + level + ", u " + u);
                    }
                }
            }
        }

        // Runs straight through the whole yard. Gives the shortest times for which a ring of the walk followed him and lay still.
        private static bool Straight(int level, float u, out float follows, out float still, out string where)
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            RunnerMotion runner = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Plaza1, 18f, u));
            follows = 99f;
            still = 99f;
            float seen = 0f;
            float locked = 0f;
            for (int i = 0; i < 60 * 30 && runner.State.Area != AreaId.Plaza2; i++)
            {
                klonk.Tick(runner.State, Tick);
                runner.Tick(Rig.Push(0f), Tick);
                if (klonk.LandedNow && klonk.Stage == KlonkStage.Stuck && klonk.Box > 0)
                {
                    follows = Math.Min(follows, seen);
                    still = Math.Min(still, locked);
                }

                DangerView view = View(klonk);
                bool aims = view.Marks.Count > 0 && klonk.Stage != KlonkStage.SpringBack;
                seen = !aims ? 0f : view.RingLocked ? seen : seen + Tick;
                locked = aims && view.RingLocked ? locked + Tick : 0f;
                if (klonk.Hits(runner.State))
                {
                    where = "hit at m " + runner.State.M + " in box " + klonk.Box + " while " + klonk.Stage;
                    return true;
                }
            }

            where = "through";
            return false;
        }

        /// <summary>
        /// Box A, LEVEL_DESIGN.md 4.2: Klonk targets the runner only inside the box he guards. Before the white line of box A Tavi can
        /// wait as long as he likes: the only ring is the practice mark, and nothing hits him.
        /// </summary>
        /// <param name="m">Where Tavi stands.</param>
        [TestCase(1f)]
        [TestCase(3f)]
        [TestCase(5.9f)]
        public void NoAimBeforeTheLineOfBoxA(float m)
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            int landings = 0;
            for (int i = 0; i < 60 * 13; i++)
            {
                klonk.Tick(At(m, 0f), Tick);
                landings += klonk.LandedNow ? 1 : 0;
                Assert.That(klonk.Hits(At(m, 0f)), Is.False, "at " + i * Tick);
            }

            Assert.That(landings, Is.EqualTo(1), "only the demonstration");
        }

        /// <summary>
        /// Tavi waits 12 s inside box A. The demonstration lands on its empty mark; then Klonk aims at Tavi as in every box, with 0.9 s
        /// between the lock and the landing, and one who sets off a quarter of a second after the lock is out of the ring.
        /// </summary>
        /// <param name="level">Level, held.</param>
        /// <param name="moves">Whether Tavi leaves the ring.</param>
        [TestCase(0, true)]
        [TestCase(1, true)]
        [TestCase(1, false)]
        public void AimsAtTaviWhoWaitsInBoxA(int level, bool moves)
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            RunnerMotion tavi = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Zone2, 12f, 0f));
            int since = -1;
            int rings = 0;
            int hits = 0;
            float side = 90f;
            for (int i = 0; i < 60 * 12; i++)
            {
                klonk.Tick(tavi.State, Tick);
                DangerView view = View(klonk);
                bool aimed = view.RingLocked && klonk.Stage == KlonkStage.Stomping;
                if (aimed && since < 0)
                {
                    rings++;
                    Assert.That(i * Tick, Is.GreaterThan(3f), "not before the demonstration is over");
                    Assert.That(view.Marks[0].M, Is.EqualTo(tavi.State.M).Within(0.1f));
                    Assert.That(view.Marks[0].U, Is.EqualTo(tavi.State.U).Within(0.1f));
                    side = tavi.State.U > 0f ? 90f : -90f;
                }

                since = aimed ? since + 1 : -1;
                if (klonk.LandedNow && rings > 0)
                {
                    hits += klonk.Hits(tavi.State) ? 1 : 0;
                }
                else
                {
                    Assert.That(klonk.Hits(tavi.State), Is.EqualTo(!moves && hits > 0 && klonk.Stage == KlonkStage.Stuck), "only a landing on Tavi hits");
                }

                Assert.That(since, Is.LessThan(54), "0.9 s from the lock to the landing");
                tavi.Tick(moves && since * Tick >= 0.25f ? Rig.Push(side) : default, Tick);
            }

            Assert.That(klonk.Box, Is.EqualTo(0));
            Assert.That(rings, Is.EqualTo(2));
            Assert.That(hits, Is.EqualTo(moves ? 0 : rings));
        }

        /// <summary>
        /// Between a fence and the next white line Tavi can rest: Klonk has sprung to his spot in the box behind the line, stays in that
        /// box and locks no ring. Behind fence D he stays in box D.
        /// </summary>
        /// <param name="m">Where Tavi stands.</param>
        /// <param name="box">Number of the box Klonk guards.</param>
        [TestCase(28f, 1)]
        [TestCase(54f, 2)]
        [TestCase(80f, 3)]
        [TestCase(106f, 3)]
        public void NoRingOutsideTheBox(float m, int box)
        {
            KlonkClock klonk = InBox(box);
            BoxData data = Rig.Course.Data(AreaId.Zone2).boxes[box];
            for (int i = 0; i < 60 * 10; i++)
            {
                klonk.Tick(At(m, 0f), Tick);
                Assert.That(View(klonk).RingLocked, Is.False);
            }

            Assert.That(klonk.Box, Is.EqualTo(box));
            Assert.That(klonk.BodyM, Is.InRange(data.line, data.fence));
        }

        /// <summary>In a build that ends at a fence behind box B he stays in box B when Tavi stands at that fence.</summary>
        [Test]
        public void StaysInTheLastBoxOfAClosedBuild()
        {
            CourseMap course = Rig.ClosedCourse();
            var klonk = new KlonkClock(course.Data(AreaId.Zone2), course);
            for (int i = 0; i < 60 * 20; i++)
            {
                klonk.Tick(At(Math.Min(53f, i * 0.11f), 0f), Tick);
                Assert.That(i < 60 * 10 || !View(klonk).RingLocked, Is.True);
            }

            Assert.That(klonk.Box, Is.EqualTo(1));
            Assert.That(klonk.BodyM, Is.InRange(32f, 50f));
        }

        /// <summary>A ring that is locked lands, wherever Tavi goes meanwhile.</summary>
        [Test]
        public void LockedRingAlwaysLands()
        {
            KlonkClock klonk = InBoxB(out _);
            RunnerState tavi = At(40f, 0f);
            while (!View(klonk).RingLocked)
            {
                klonk.Tick(tavi, Tick);
            }

            int ticks = 0;
            while (!klonk.LandedNow)
            {
                klonk.Tick(At(20f, 0f), Tick);
                ticks++;
            }

            Assert.That(ticks, Is.EqualTo(54));
        }

        /// <summary>With zone 2 open to its end he guards four boxes, keeps off the arch and never puts a ring near it.</summary>
        [Test]
        public void KeepsOffTheArch()
        {
            CourseMap open = Rig.OpenCourse();
            var klonk = new KlonkClock(open.Data(AreaId.Zone2), open);
            for (int i = 0; i < 60 * 20; i++)
            {
                RunnerState tavi = At(Math.Min(101.5f, i * 0.2f), 0f);
                tavi.Velocity = new V3(0f, 0f, 24f);
                klonk.Tick(tavi, Tick);
                DangerView view = View(klonk);
                Assert.That(klonk.BodyM, Is.LessThanOrEqualTo(106f));
                Assert.That(view.Marks.Count == 0 || view.Marks[0].M <= 105f, Is.True);
            }

            Assert.That(klonk.Box, Is.EqualTo(3));
        }

        /// <summary>
        /// LEVEL_DESIGN.md 4.2: while he stands or walks his legs push a runner aside and knock nobody out. A runner who runs at him comes
        /// no nearer than 1.6 m to his middle, slides round him and is past him soon.
        /// </summary>
        /// <param name="level">Level, held.</param>
        /// <param name="besides">Metres beside his middle at which the runner comes in.</param>
        [TestCase(1, 0.3f)]
        [TestCase(1, -1f)]
        [TestCase(12, 0.3f)]
        [TestCase(34, 1f)]
        public void HisBodyPushesARunnerAside(int level, float besides)
        {
            KlonkClock klonk = InBoxB(out _);
            RunnerMotion runner = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Zone2, klonk.BodyM - 4f, klonk.BodyU + besides));
            runner.Bodies = new DangerClock[] { klonk };
            RunnerState away = At(28f, 0f);
            float nearest = float.MaxValue;
            int ticks = 0;
            while (runner.State.M < klonk.BodyM + 2f && ticks < 60 * 4)
            {
                klonk.Tick(away, Tick);
                runner.Tick(Rig.Push(), Tick);
                float dm = runner.State.M - klonk.BodyM;
                float du = runner.State.U - klonk.BodyU;
                nearest = Math.Min(nearest, (float)Math.Sqrt(dm * dm + du * du));
                Assert.That(klonk.Hits(runner.State), Is.False, "he only pushes");
                ticks++;
            }

            Assert.That(klonk.Stage, Is.EqualTo(KlonkStage.Walking));
            Assert.That(nearest, Is.EqualTo(1.6f).Within(0.05f), "metres from his middle");
            Assert.That(ticks * Tick, Is.LessThan(6f / SpeedLadder.TopSpeed(level) + 0.9f), "seconds to get past him");
        }

        /// <summary>
        /// A stomp goes over the heads and no higher, so that his face stays near the picture. The way over a fence of 2.6 m is higher,
        /// forwards to the next box and backwards after a Tavi who has run back through the mouth.
        /// </summary>
        [Test]
        public void OnlyTheHopOverAFenceIsHigh()
        {
            KlonkClock klonk = AtSpringBack();
            Assert.That(HighestIn(klonk, KlonkStage.SpringBack, At(28f, 0f), out _), Is.EqualTo(3.2f).Within(0.01f), "metres over the fence");
            float stomp = HighestIn(StompAt(klonk, At(40f, 0f)), KlonkStage.Stomping, At(40f, 0f), out _);
            Assert.That(stomp, Is.EqualTo(KlonkClock.StompHeight).Within(0.01f), "metres of a stomp");
            Assert.That(stomp, Is.GreaterThan(1.8f), "over the tallest runner");

            // At full speed the place where he will be lies behind the fence at 24 m, though he is still in box B.
            RunnerState turns = At(32.5f, 0f);
            turns.Velocity = new V3(0f, 0f, -24f);
            KlonkClock after = StompAt(InBoxB(out _), turns);
            DangerView view = default;
            after.Fill(ref view);
            Assert.That(view.Marks[0].M, Is.LessThan(24f), "the ring lies before the fence");
            Assert.That(HighestIn(after, KlonkStage.Stomping, turns, out _), Is.EqualTo(3.2f).Within(0.01f), "metres on the way back over the fence");
        }

        /// <summary>As he takes off his legs still push. In the low hop and in the high one a runner passes below him from the same share of the way on.</summary>
        [Test]
        public void ARunnerPassesBelowBothHopsFromTheSameShareOn()
        {
            KlonkClock klonk = AtSpringBack();
            HighestIn(klonk, KlonkStage.SpringBack, At(28f, 0f), out float high);
            HighestIn(StompAt(klonk, At(40f, 0f)), KlonkStage.Stomping, At(40f, 0f), out float low);
            TestContext.WriteLine("he pushes for {0:P0} of the high hop and for {1:P0} of the low one", high, low);
            Assert.That(high, Is.InRange(0.04f, 0.12f), "share of the way over a fence in which he pushes");
            Assert.That(low, Is.InRange(0.04f, 0.12f), "share of a stomp in which he pushes");
        }

        private static KlonkClock StompAt(KlonkClock klonk, in RunnerState bait)
        {
            for (int i = 0; i < 60 * 12 && klonk.Stage != KlonkStage.Stomping; i++)
            {
                klonk.Tick(bait, Tick);
            }

            Assert.That(klonk.Stage, Is.EqualTo(KlonkStage.Stomping));
            return klonk;
        }

        // Goes through one hop: how high his boots come, and for which share of the way his legs push whoever stands beside him.
        private static float HighestIn(KlonkClock klonk, KlonkStage stage, in RunnerState tavi, out float pushes)
        {
            float highest = 0f;
            int steps = 0, pushed = 0;
            for (; steps < 60 * 4 && klonk.Stage == stage; steps++)
            {
                highest = Math.Max(highest, klonk.Lift);
                V3 body = Rig.Course.ToWorld(AreaId.Zone2, klonk.BodyM, klonk.BodyU);
                float x = body.X + 0.5f, z = body.Z, vx = 0f, vz = 0f;
                pushed += klonk.PushAside(ref x, ref z, ref vx, ref vz, 0.35f) ? 1 : 0;
                klonk.Tick(tavi, Tick);
            }

            pushes = pushed / (float)steps;
            return highest;
        }

        /// <summary>The stuck boot is the danger itself: it does not push, it knocks out whoever touches it.</summary>
        [Test]
        public void TheStuckBootDoesNotPush()
        {
            KlonkClock klonk = InBoxB(out _);
            RunnerState bait = At(40f, 0f);
            while (klonk.Stage != KlonkStage.Stuck)
            {
                klonk.Tick(bait, Tick);
            }

            klonk.Tick(bait, Tick);
            RunnerMotion runner = Rig.Runner(1, Rig.Course.ToWorld(AreaId.Zone2, klonk.BodyM - 3f, klonk.BodyU));
            runner.Bodies = new DangerClock[] { klonk };
            bool hit = false;
            for (int i = 0; i < 60 && !hit; i++)
            {
                runner.Tick(Rig.Push(), Tick);
                hit = klonk.Hits(runner.State);
            }

            Assert.That(hit, Is.True);
        }

        /// <summary>Behind Tavi he fades from full strength at 1.5 m to 30% at 3 m.</summary>
        [Test]
        public void FadesBehindTavi()
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            Assert.That(klonk.Opacity(At(10f, 0f)), Is.EqualTo(1f));
            Assert.That(klonk.Opacity(At(19.5f, 0f)), Is.EqualTo(1f));
            Assert.That(klonk.Opacity(At(20.25f, 0f)), Is.EqualTo(0.65f).Within(1e-3f));
            Assert.That(klonk.Opacity(At(25f, 0f)), Is.EqualTo(0.3f).Within(1e-3f));
        }

        /// <summary>
        /// The camera has stepped back before he is up: it is told from the first moment of a hop until the boot has stood for half a
        /// second, and only while he is near in front of Tavi. That holds for the demonstration and for an aimed hop.
        /// </summary>
        [Test]
        public void TheCameraIsToldOfAHopCloseBy()
        {
            KlonkClock klonk = InBoxB(out _);
            RunnerState near = At(klonk.BodyM - 6f, klonk.BodyU);
            int hops = 0;
            float since = 10f;
            for (int i = 0; i < 1200; i++)
            {
                klonk.Tick(near, Tick);
                since = klonk.LandedNow ? 0f : since + Tick;
                hops += klonk.LandedNow ? 1 : 0;
                if (klonk.Lift > 0.05f && klonk.Stage != KlonkStage.Demo)
                {
                    RunnerState below = At(klonk.BodyM - 6f, klonk.BodyU);
                    Assert.That(klonk.Overhead(below), Is.True, "he is " + klonk.Lift + " m up, " + klonk.Stage + ", step " + i);
                    Assert.That(klonk.Overhead(At(klonk.BodyM - 25f, 0f)), Is.False, "far in front");
                    Assert.That(klonk.Overhead(At(klonk.BodyM + 3f, 0f)), Is.False, "behind Tavi");
                }

                if (since < 0.4f)
                {
                    Assert.That(klonk.Overhead(At(klonk.BodyM - 6f, klonk.BodyU)), Is.True, "still at " + since + " s after the landing");
                }
            }

            Assert.That(hops, Is.GreaterThan(2));
            RunnerState outside = At(1f, 0f);
            outside.Area = AreaId.Plaza1;
            Assert.That(klonk.Overhead(outside), Is.False, "not on the plaza");
        }

        private static DangerView View(KlonkClock klonk)
        {
            DangerView view = default;
            klonk.Fill(ref view);
            return view;
        }

        private static RunnerState At(float m, float u, float height = 0f)
        {
            V3 ground = Rig.Course.ToWorld(AreaId.Zone2, m, u);
            return new RunnerState { Area = AreaId.Zone2, M = m, U = u, Feet = new V3(ground.X, height, ground.Z), Grounded = height <= 0f };
        }

        // Klonk after the demonstration, in the first step of his flight to spot B.
        private static KlonkClock AtSpringBack()
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            klonk.Tick(At(1f, 0f), Tick);
            for (int i = 0; i < 200; i++)
            {
                klonk.Tick(At(1f, 0f), Tick);
            }

            klonk.Tick(At(24.1f, 0f), Tick);
            Assert.That(klonk.Stage, Is.EqualTo(KlonkStage.SpringBack));
            return klonk;
        }

        // Klonk in the first step of his flight to the spot of box B, C or D. Tavi has gone through the fences before it one by one.
        private static KlonkClock AtSpringTo(int box)
        {
            KlonkClock klonk = AtSpringBack();
            BoxData[] boxes = Rig.Course.Data(AreaId.Zone2).boxes;
            for (int next = 2; next <= box; next++)
            {
                while (klonk.Stage == KlonkStage.SpringBack)
                {
                    klonk.Tick(At(boxes[next - 2].fence + 1f, 0f), Tick);
                }

                klonk.Tick(At(boxes[next - 1].fence + 0.1f, 0f), Tick);
                Assert.That(klonk.Stage, Is.EqualTo(KlonkStage.SpringBack));
            }

            Assert.That(klonk.Box, Is.EqualTo(box));
            return klonk;
        }

        // Klonk on his spot in a box, before Tavi is past its white line. In box A: when the demonstration is over.
        private static KlonkClock InBox(int box)
        {
            KlonkClock klonk;
            if (box == 0)
            {
                klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
                for (int i = 0; i < 200; i++)
                {
                    klonk.Tick(At(1f, 0f), Tick);
                }

                return klonk;
            }

            klonk = AtSpringTo(box);
            float before = Rig.Course.Data(AreaId.Zone2).boxes[box - 1].fence + 1f;
            while (klonk.Stage == KlonkStage.SpringBack)
            {
                klonk.Tick(At(before, 0f), Tick);
            }

            return klonk;
        }

        private static KlonkClock InBoxB(out int ticks)
        {
            KlonkClock klonk = AtSpringBack();
            ticks = 0;
            while (klonk.Stage == KlonkStage.SpringBack)
            {
                klonk.Tick(At(28f, 0f), Tick);
                ticks++;
            }

            Assert.That(ticks, Is.EqualTo(84), "a spring-back takes 1.4 s");
            return klonk;
        }

        // Runs from 6 m before the zone straight along the middle, through both mouths, and turns some time after the lock in box B.
        private static bool Dodge(int level, float delay, float degrees, out float distance, out float place, out float time)
        {
            var klonk = new KlonkClock(Rig.Course.Data(AreaId.Zone2), Rig.Course);
            RunnerMotion runner = Rig.Runner(level, Rig.Course.ToWorld(AreaId.Plaza1, 18f, 0f));
            int sinceLock = -1;
            int ticks = 0;
            distance = 0f;
            place = 0f;
            time = 0f;
            for (int i = 0; i < 60 * 12; i++)
            {
                klonk.Tick(runner.State, Tick);
                ticks += runner.State.Area == AreaId.Zone2 ? 1 : 0;
                DangerView view = View(klonk);
                bool turned = sinceLock >= 0 && sinceLock * Tick >= delay - 1e-4f;
                sinceLock = sinceLock >= 0 || (view.RingLocked && klonk.Stage == KlonkStage.Stomping) ? sinceLock + 1 : -1;
                runner.Tick(Rig.Push(turned ? degrees : 0f), Tick);
                bool hit = klonk.Hits(runner.State);
                place = runner.State.M;
                time = ticks * Tick;
                if (hit || (klonk.LandedNow && klonk.Stage == KlonkStage.Stuck && klonk.Box == 1))
                {
                    float dm = runner.State.M - klonk.BodyM;
                    float du = runner.State.U - klonk.BodyU;
                    distance = (float)Math.Sqrt(dm * dm + du * du);
                    return hit;
                }
            }

            return false;
        }
    }
}
