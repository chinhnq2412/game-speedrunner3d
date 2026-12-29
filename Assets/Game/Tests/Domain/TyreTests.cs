using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>The clock of the tyres: LEVEL_DESIGN.md 4.3, GDD.md 7, and criterion 21 of the design.</summary>
    public sealed class TyreTests
    {
        private const float Tick = Rig.Step;
        private const float Loop = 7f * 3.4f;

        /// <summary>Four rows are on the ramp at the gate, the next one starts 0.767 s later and then one every 3.4 s, 30.6 m apart.</summary>
        [Test]
        public void RowsKeepTheirTimes()
        {
            string[] loop = HillTrial.Data.tyres.loop;
            Assert.That(loop, Is.EqualTo(new[] { "135", "124", "235", "145", "234", "125", "345" }));
            TyreClock clock = HillTrial.ClockAt(0f);
            float[] starts = { 38.5f, 69.1f, 99.7f, 130.3f };
            for (int i = 0; i <= 60 * 60; i++)
            {
                double time = i * (double)Tick;
                foreach (TyreBody tyre in clock.Bodies)
                {
                    double m = tyre.Row < 4 ? starts[tyre.Row] - 9.0 * time : 154.0 - 9.0 * (time - 0.767 - (tyre.Row - 4) * 3.4);
                    if (tyre.Stage == TyreStage.Rolling || tyre.Stage == TyreStage.Sinking)
                    {
                        Assert.That(tyre.M, Is.EqualTo((float)m).Within(1e-3f), "row " + tyre.Row + " at " + time);
                    }

                    Assert.That(loop[tyre.Row % 7], Does.Contain(tyre.Lane.ToString()), "row " + tyre.Row);
                    Assert.That(tyre.U, Is.EqualTo(10f - 5f * (tyre.Lane - 1)));
                    Assert.That(tyre.M, Is.LessThanOrEqualTo(154f), "nothing rolls above the launcher");
                }

                clock.Tick(HillTrial.At(0f, 0f), Tick);
            }
        }

        /// <summary>Every row leaves two lanes free, and no lane is free in more than three rows in a row.</summary>
        [Test]
        public void EveryRowLeavesTwoLanes()
        {
            TyreClock clock = HillTrial.ClockAt(6f);
            var lanes = new Dictionary<int, int>();
            foreach (TyreBody tyre in clock.Bodies)
            {
                if (tyre.Stage == TyreStage.Rolling && tyre.M > 60f)
                {
                    lanes.TryGetValue(tyre.Row, out int count);
                    lanes[tyre.Row] = count + 1;
                }
            }

            Assert.That(lanes.Count, Is.GreaterThanOrEqualTo(3));
            Assert.That(lanes.Values, Is.All.EqualTo(3));
            for (char lane = '1'; lane <= '5'; lane++)
            {
                int free = 0;
                for (int row = 0; row < 14; row++)
                {
                    free = HillTrial.Data.tyres.loop[row % 7].IndexOf(lane) < 0 ? free + 1 : 0;
                    Assert.That(free, Is.LessThanOrEqualTo(3), "lane " + lane);
                }
            }
        }

        /// <summary>No danger runs before its gate: until Tavi is in zone 3 the tyres stand, warn of nothing and hit nobody.</summary>
        [Test]
        public void WaitsForTheGate()
        {
            TyreClock clock = HillTrial.Clock();
            RunnerState before = HillTrial.At(38.5f, 0f);
            before.Area = AreaId.Plaza2;
            before.M = 21f;
            for (int i = 0; i < 600; i++)
            {
                clock.Tick(before, Tick);
                DangerView view = View(clock);
                Assert.That(clock.Started, Is.False);
                Assert.That(clock.Time, Is.EqualTo(0f));
                Assert.That(view.Marks, Is.Empty);
                Assert.That(view.Tyres, Is.Empty);
                Assert.That(clock.Hits(HillTrial.At(38.5f, 0f)), Is.False);
            }

            Assert.That(clock.Bodies, Is.Not.Empty, "the hill is not empty when Tavi sees it from the plaza");
            clock.Tick(HillTrial.At(0f, 0f), Tick);
            Assert.That(clock.Started, Is.True);
        }

        /// <summary>The loop starts anew at every gate, and equal runs see equal tyres to the last bit.</summary>
        [Test]
        public void StartsAnewAtEveryGate()
        {
            TyreClock clock = HillTrial.ClockAt(17.3f);
            clock.Restart();
            TyreClock other = HillTrial.Clock();
            for (int i = 0; i < 60 * 40; i++)
            {
                RunnerState tavi = HillTrial.At(0.1f, 0f);
                clock.Tick(tavi, Tick);
                other.Tick(tavi, Tick);
                Assert.That(Write(clock), Is.EqualTo(Write(other)));
            }
        }

        /// <summary>From m 52 on only the middle tyre of a row rolls on: the way out of the gate is easier than the way above it.</summary>
        [Test]
        public void TheGrabberTakesTheOuterTwo()
        {
            TyreClock clock = HillTrial.ClockAt(0f);
            int lifted = 0;
            for (int i = 0; i < 60 * 30; i++)
            {
                foreach (TyreBody tyre in clock.Bodies)
                {
                    if (tyre.M < 52f)
                    {
                        Assert.That(tyre.Lane.ToString()[0], Is.EqualTo(HillTrial.Data.tyres.loop[tyre.Row % 7][1]), "row " + tyre.Row);
                    }

                    if (tyre.Stage == TyreStage.Lifted)
                    {
                        lifted++;
                        Assert.That(tyre.M, Is.EqualTo(52f));
                        Assert.That(tyre.Lift, Is.InRange(0f, TyreClock.HangHeight));
                    }
                }

                Assert.That(clock.Bodies.Count, Is.LessThanOrEqualTo(15).And.LessThanOrEqualTo(TyreClock.MostTyres), "tyres to draw at once");
                clock.Tick(HillTrial.At(0f, 0f), Tick);
            }

            Assert.That(lifted, Is.GreaterThan(0));
        }

        /// <summary>
        /// Two tyres side by side leave no gap: on the seam between their lanes a runner is hit, and on the outer seam of a row too, for
        /// the band lies there.
        /// </summary>
        [Test]
        public void NobodyStandsBetweenTwoTyres()
        {
            TyreClock clock = HillTrial.ClockAt(1f);
            TyreBody tyre = Find(clock, 1, 1);
            Assert.That(Find(clock, 1, 2).U, Is.EqualTo(5f));
            Assert.That(clock.Hits(HillTrial.At(tyre.M, 7.5f)), Is.True);
            Assert.That(HillTrial.Marked(View(clock), tyre.M - 5f, 2.5f), Is.True);
            Assert.That(clock.Hits(HillTrial.At(tyre.M, 2.5f)), Is.True);
        }

        /// <summary>
        /// Wherever a tyre hits, its band has lain there without a break for 1.15 s or longer (the design asks for 0.9 s), and whoever
        /// stands beside every band is never hit. Below the grabber, where the outer bands end, the places lie 0.1 m apart.
        /// </summary>
        [Test]
        public void EveryHitIsWarnedOf()
        {
            var since = new Dictionary<float, int>();
            var last = new Dictionary<float, int>();
            float shortest = float.MaxValue;
            var places = new List<float>();
            for (float m = 6.5f; m < 154f; m += 3.5f)
            {
                places.Add(m);
            }

            for (float m = 49.2f; m < 50f; m += 0.1f)
            {
                places.Add(m);
            }

            for (float u = -11.75f; u <= 11.8f; u += 0.5f)
            {
                since.Clear();
                last.Clear();
                TyreClock clock = HillTrial.ClockAt(0f);
                for (int i = 0; i < 60 * 27; i++)
                {
                    DangerView view = View(clock);
                    foreach (float m in places)
                    {
                        bool marked = HillTrial.Marked(view, m, u);
                        since.TryGetValue(m, out int steps);
                        last.TryGetValue(m, out int ended);
                        last[m] = marked ? i : ended;
                        if (i > 100 && clock.Hits(HillTrial.At(m, u)) && !HillShelter.Covers(HillTrial.Data, m, u))
                        {
                            Assert.That(steps, Is.GreaterThan(0), "a hit without a band at m " + m + ", u " + u);
                            shortest = Math.Min(shortest, steps * Tick);
                        }

                        // The band ends under the middle of the tyre. Its back half comes over the place up to 2.3 m later.
                        since[m] = marked ? steps + 1 : i - ended <= 16 ? steps : 0;
                    }

                    clock.Tick(HillTrial.At(0f, 0f), Tick);
                }
            }

            TestContext.WriteLine("shortest warning " + shortest + " s");
            Assert.That(shortest, Is.GreaterThanOrEqualTo(1.15f), "the design asks for 0.9 s, the length of the band gives 1.2 s");
        }

        /// <summary>A band is 13.5 m long, fills its lane and never lies on a shelter or on the flat apron.</summary>
        [Test]
        public void BandsKeepOffShelters()
        {
            TyreClock clock = HillTrial.ClockAt(0f);
            float longest = 0f;
            for (int i = 0; i < 60 * 27; i++)
            {
                foreach (MarkArea mark in View(clock).Marks)
                {
                    longest = Math.Max(longest, 2f * mark.HalfM);
                    Assert.That(mark.Area, Is.EqualTo(AreaId.Zone3));
                    Assert.That(mark.HalfU, Is.EqualTo(2.5f));
                    Assert.That(mark.Radius, Is.EqualTo(0f));
                    Assert.That(mark.M - mark.HalfM, Is.GreaterThanOrEqualTo(6f - 1e-3f));
                    Assert.That(mark.M + mark.HalfM, Is.LessThanOrEqualTo(154f + 1e-3f));
                    Assert.That(mark.TimeLeft, Is.InRange(-1e-3f, 1.5f));
                    foreach (ShelterData shelter in HillTrial.Data.shelters)
                    {
                        bool lane = Math.Abs(mark.U - HillShelter.LaneU(HillTrial.Data, shelter.lane)) < 0.1f;
                        bool over = mark.M - mark.HalfM < shelter.m + shelter.length - 1e-3f && mark.M + mark.HalfM > shelter.m + 1e-3f;
                        Assert.That(lane && over, Is.False, "a band on the shelter at m " + shelter.m);
                    }
                }

                clock.Tick(HillTrial.At(0f, 0f), Tick);
            }

            Assert.That(longest, Is.EqualTo(13.5f).Within(1e-3f));
        }

        /// <summary>
        /// The body hits, not the band. On the slope the tyre leans downhill and the runner does not: in front of it the hit comes at 2.58 m,
        /// behind it the way is free from 1.82 m on. Across the road it fills its lane, and the next lane is always free.
        /// </summary>
        [Test]
        public void OnlyTheBodyHits()
        {
            TyreClock clock = HillTrial.ClockAt(1f);
            TyreBody tyre = Find(clock, 0, 3);
            foreach (float side in new[] { -2.5f, 0f, 2.5f })
            {
                Assert.That(clock.Hits(HillTrial.At(tyre.M, tyre.U + side)), Is.True, "beside " + side);
                Assert.That(clock.Hits(HillTrial.At(tyre.M - 2.55f, tyre.U + side)), Is.True, "in front");
                Assert.That(clock.Hits(HillTrial.At(tyre.M - 2.62f, tyre.U + side)), Is.False, "in front, on the band");
                Assert.That(clock.Hits(HillTrial.At(tyre.M + 1.79f, tyre.U + side)), Is.True, "behind");
                Assert.That(clock.Hits(HillTrial.At(tyre.M + 1.86f, tyre.U + side)), Is.False, "behind");
            }

            Assert.That(clock.Hits(HillTrial.At(tyre.M, tyre.U + 2.55f)), Is.False);
            Assert.That(clock.Hits(HillTrial.At(tyre.M, tyre.U - 2.55f)), Is.False);
            RunnerState lying = HillTrial.At(tyre.M, tyre.U);
            foreach (RunnerMode mode in new[] { RunnerMode.KnockedOut, RunnerMode.Scripted })
            {
                lying.Mode = mode;
                Assert.That(clock.Hits(lying), Is.False, mode.ToString());
            }
        }

        /// <summary>A jump does not carry anybody over a tyre, at any speed and wherever it begins.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(0)]
        [TestCase(8)]
        [TestCase(20)]
        [TestCase(52)]
        public void NobodyJumpsOverATyre(int level)
        {
            for (float early = 0f; early <= 12f; early += 0.5f)
            {
                TyreClock clock = HillTrial.ClockAt(0f);
                TyreBody tyre = Find(clock, 3, 4);
                RunnerMotion tavi = Rig.Runner(level, HillTrial.Hill.ToWorld(AreaId.Zone3, tyre.M - 26f, tyre.U), 0f, HillTrial.Hill);
                bool hit = false, jumped = false;
                while (!hit && tyre.M > tavi.State.M - 3f)
                {
                    clock.Tick(tavi.State, Tick);
                    tyre = Find(clock, 3, 4);
                    bool jumps = !jumped && tyre.M - tavi.State.M < 2.4f + early;
                    jumped |= jumps;
                    tavi.Tick(Rig.Push(0f, jumps, jumped), Tick);
                    hit = clock.Hits(tavi.State);
                }

                Assert.That(hit, Is.True, "level " + level + ", jump " + early + " m before the tyre");
            }
        }

        /// <summary>Whoever stands in a shelter is safe for the whole loop, while tyres ride over the roof.</summary>
        /// <param name="number">Number of the shelter.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SheltersAreSafe(int number)
        {
            ShelterData shelter = HillTrial.Data.shelters[number];
            float u = HillShelter.LaneU(HillTrial.Data, shelter.lane);
            TyreClock clock = HillTrial.ClockAt(0f);
            int over = 0;
            var before = new Dictionary<int, float>();
            for (int i = 0; i < 60 * 27; i++)
            {
                for (float m = shelter.m + 0.1f; m <= shelter.m + HillShelter.Room; m += 0.5f)
                {
                    foreach (float side in new[] { -1.6f, 0f, 1.6f })
                    {
                        Assert.That(clock.Hits(HillTrial.At(m, u + side)), Is.False, "m " + m);
                        Assert.That(HillTrial.Marked(View(clock), m, u + side), Is.False, "no band under a roof");
                    }
                }

                foreach (TyreBody tyre in clock.Bodies)
                {
                    if (tyre.Lane != shelter.lane || tyre.Stage != TyreStage.Rolling)
                    {
                        continue;
                    }

                    // It rolls over the roof and drops behind it: no jump of the picture between two steps.
                    float least = tyre.M > shelter.m && tyre.M < shelter.m + shelter.length ? 0.6f : 0f;
                    Assert.That(tyre.Lift, Is.InRange(least, HillShelter.RoofFront + 0.4f), "m " + tyre.M);
                    over += least > 0f ? 1 : 0;
                    if (before.TryGetValue(tyre.Row, out float lift))
                    {
                        Assert.That(Math.Abs(tyre.Lift - lift), Is.LessThan(0.35f), "m " + tyre.M);
                    }

                    before[tyre.Row] = tyre.Lift;
                }

                clock.Tick(HillTrial.At(0f, 0f), Tick);
            }

            Assert.That(over, Is.GreaterThan(60), "steps with a tyre on the roof");
        }

        /// <summary>
        /// A tyre that drops from a roof may hit before it is on the ground. Then it is clear of the roof, so that the picture can let it
        /// come straight down while everything else stands still.
        /// </summary>
        [Test]
        public void ATyreThatHitsInTheAirIsClearOfTheRoof()
        {
            ShelterData shelter = HillTrial.Data.shelters[0];
            float u = HillShelter.LaneU(HillTrial.Data, shelter.lane);
            float highest = 0f;
            for (float m = shelter.m - 8f; m < shelter.m; m += 0.25f)
            {
                RunnerState tavi = HillTrial.At(m, u);
                TyreClock clock = HillTrial.ClockAt(0f);
                for (int i = 0; i < 60 * 12 && !clock.Hits(tavi); i++)
                {
                    clock.Tick(tavi, Tick);
                }

                foreach (TyreBody tyre in clock.Bodies)
                {
                    if (clock.Hits(tavi) && tyre.Lane == shelter.lane && Math.Abs(tyre.M - m) < 4f && tyre.Lift > 0f)
                    {
                        Assert.That(HillShelter.IsFalling(HillTrial.Data, tyre.Lane, tyre.M), Is.True, "tyre at m " + tyre.M);
                        TestContext.WriteLine("Tavi at m " + m + " is hit from " + tyre.Lift + " m above the ramp");
                        highest = Math.Max(highest, tyre.Lift);
                    }
                }
            }

            Assert.That(highest, Is.GreaterThan(0.5f), "some are hit out of the air");
            Assert.That(HillShelter.IsFalling(HillTrial.Data, shelter.lane, shelter.m - 1f), Is.False, "still on the edge of the roof");
            Assert.That(HillShelter.IsFalling(HillTrial.Data, shelter.lane, shelter.m + 1f), Is.False, "on the roof");
            Assert.That(HillShelter.IsFalling(HillTrial.Data, shelter.lane, shelter.m - 8f), Is.False, "on the ground");
            Assert.That(HillShelter.IsFalling(HillTrial.Data, shelter.lane + 1, shelter.m - 2.5f), Is.False, "another lane has no roof");
        }

        /// <summary>
        /// LEVEL_DESIGN.md 2.3: a roof that hides Tavi gives way. Up the hill the camera of every speed sees him over the roof or in at the
        /// open end, down the hill the roof stands between them.
        /// </summary>
        /// <param name="back">Metres the camera stays behind him.</param>
        /// <param name="up">Metres it is above his feet.</param>
        [TestCase(6.5f, 3.4f)]
        [TestCase(7.36f, 3.66f)]
        [TestCase(8.5f, 4f)]
        public void ARoofGivesWayToTheCamera(float back, float up)
        {
            foreach (ShelterData shelter in HillTrial.Data.shelters)
            {
                float u = HillShelter.LaneU(HillTrial.Data, shelter.lane);
                for (float m = shelter.m - 15f; m <= shelter.m + HillShelter.Room - CourseMap.RunnerRadius; m += 0.25f)
                {
                    Assert.That(IsHidden(shelter, m, u, back, up), Is.False, "up the hill at m " + m);
                }

                foreach (float before in new[] { 2f, 0f, -2f })
                {
                    Assert.That(IsHidden(shelter, shelter.m - before, u, -back, up), Is.True, "down the hill, " + before + " m before the open end");
                }

                Assert.That(IsHidden(shelter, shelter.m - 12f, u, -back, up), Is.False, "down the hill, far below the shelter");
                Assert.That(IsHidden(shelter, shelter.m + 12f, u, -back, up), Is.False, "down the hill, still above it");
                Assert.That(IsHidden(shelter, shelter.m, u + HillTrial.Data.lanes.width, -back, up), Is.False, "in the next lane");
            }
        }

        private static bool IsHidden(ShelterData shelter, float m, float u, float back, float up)
        {
            V3 feet = HillTrial.At(m, u).Feet;
            HillTrial.Hill.ToRoad(AreaId.Zone3, feet.X, feet.Z - back, out float eyeM, out float eyeU);
            var eye = new V3(eyeU, feet.Y + up - HillTrial.Hill.ToWorld(AreaId.Zone3, eyeM, eyeU).Y, eyeM);
            return HillShelter.Hides(HillTrial.Data, shelter, eye, new V3(u, 0f, m)) || HillShelter.Hides(HillTrial.Data, shelter, eye, new V3(u, 1f, m));
        }

        /// <summary>The flat aprons at the foot and at the crest are safe, in every lane and for the whole loop.</summary>
        [Test]
        public void BothApronsAreSafe()
        {
            TyreClock clock = HillTrial.ClockAt(0f);
            for (int i = 0; i < (int)(Loop / Tick) + 300; i++)
            {
                for (float u = -12f; u <= 12f; u += 1f)
                {
                    foreach (float m in new[] { 0f, 3f, 5.95f, 154.05f, 157f })
                    {
                        Assert.That(clock.Hits(HillTrial.At(m, u)), Is.False, "m " + m + ", u " + u);
                    }
                }

                foreach (TyreBody tyre in clock.Bodies)
                {
                    Assert.That(tyre.Lift <= -2f * 1.9f || tyre.M - 1.9f >= 6f - 1e-3f, Is.True, "a tyre rolls onto the apron, m " + tyre.M);
                }

                clock.Tick(HillTrial.At(0f, 0f), Tick);
            }
        }

        /// <summary>Marks of another danger stay in the view, before the bands, and nothing piles up from step to step.</summary>
        [Test]
        public void KeepsTheMarksOfOthers()
        {
            var klonk = new KlonkClock(HillTrial.Hill.Data(AreaId.Zone2), HillTrial.Hill);
            TyreClock clock = HillTrial.ClockAt(2f);
            RunnerState box = HillTrial.At(1f, 0f);
            box.Area = AreaId.Zone2;
            DangerView view = default;
            for (int i = 0; i < 60 && !KlonkClock.TryRing(view, out _); i++)
            {
                klonk.Tick(box, Tick);
                klonk.Fill(ref view);
            }

            int bands = View(clock).Marks.Count;
            for (int i = 0; i < 5; i++)
            {
                klonk.Fill(ref view);
                clock.Fill(ref view);
                Assert.That(view.Marks.Count, Is.EqualTo(bands + 1));
                Assert.That(KlonkClock.TryRing(view, out MarkArea ring), Is.True);
                Assert.That(ring.Radius, Is.EqualTo(3f));
                Assert.That(view.Tyres.Count, Is.GreaterThan(3));
            }

            Assert.That(KlonkClock.TryRing(View(clock), out _), Is.False, "a band is no ring");
        }

        /// <summary>A tyre that Tavi has passed fades as Klonk does, so it never hides him from the camera behind him.</summary>
        [Test]
        public void FadesBehindTavi()
        {
            var tyre = new TyreBody { M = 50f };
            Assert.That(TyreClock.Opacity(HillTrial.At(40f, 0f), tyre), Is.EqualTo(1f));
            Assert.That(TyreClock.Opacity(HillTrial.At(51.5f, 0f), tyre), Is.EqualTo(1f));
            Assert.That(TyreClock.Opacity(HillTrial.At(52.25f, 0f), tyre), Is.EqualTo(0.65f).Within(1e-4f));
            Assert.That(TyreClock.Opacity(HillTrial.At(53f, 0f), tyre), Is.EqualTo(0.3f).Within(1e-4f));
            Assert.That(TyreClock.Opacity(HillTrial.At(150f, 0f), tyre), Is.EqualTo(0.3f).Within(1e-4f));
        }

        /// <summary>A row with a lane that does not exist, or in the wrong order, is a mistake in the data and stops the build of the clock.</summary>
        /// <param name="row">The row.</param>
        [TestCase("016")]
        [TestCase("136")]
        [TestCase("321")]
        [TestCase("1x5")]
        public void RefusesABrokenRow(string row)
        {
            AreaData hill = Rig.OwnCourse().Data(AreaId.Zone3);
            hill.tyres.loop[2] = row;
            Assert.Throws<ArgumentException>(() => new TyreClock(hill, HillTrial.Hill));
        }

        private static DangerView View(TyreClock clock)
        {
            DangerView view = default;
            clock.Fill(ref view);
            return view;
        }

        private static TyreBody Find(TyreClock clock, int row, int lane)
        {
            foreach (TyreBody tyre in clock.Bodies)
            {
                if (tyre.Row == row && tyre.Lane == lane)
                {
                    return tyre;
                }
            }

            throw new InvalidOperationException("no tyre of row " + row + " in lane " + lane);
        }

        private static string Write(TyreClock clock)
        {
            var text = new System.Text.StringBuilder();
            foreach (TyreBody tyre in clock.Bodies)
            {
                text.Append(tyre.Row).Append(' ').Append(tyre.Lane).Append(' ').Append(tyre.Stage).Append(' ');
                text.Append(BitConverter.ToInt32(BitConverter.GetBytes(tyre.M), 0)).Append(' ').Append(BitConverter.ToInt32(BitConverter.GetBytes(tyre.Lift), 0)).Append(';');
            }

            return text.ToString();
        }
    }
}
