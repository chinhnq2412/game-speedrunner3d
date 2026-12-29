using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Tumble Hill as a player meets it: the shelters, the way up, the knock-out, the prize and the crew that stays behind.</summary>
    public sealed class HillTests
    {
        private const float Tick = Rig.Step;

        /// <summary>
        /// T7 and V4: the automatic player gets up without a hit at the lowest level that the zone allows, at the one it is made for and
        /// far above, wherever between two rows it starts.
        /// </summary>
        /// <param name="level">Speed level.</param>
        [TestCase(4)]
        [TestCase(6)]
        [TestCase(8)]
        [TestCase(12)]
        [TestCase(20)]
        [TestCase(34)]
        [TestCase(52)]
        public void ThereIsAWayUp(int level)
        {
            for (float wait = 0f; wait < 3.4f; wait += 0.85f)
            {
                HillRun run = HillTrial.Run(level, wait);
                TestContext.WriteLine("level " + level + ", wait " + wait + ": " + run.Seconds + " s, rows " + run.Rows + ", hits " + run.Hits + ", room " + run.Nearest);
                Assert.That(run.Through, Is.True, "wait " + wait);
                Assert.That(run.Hits, Is.EqualTo(0), "wait " + wait);
            }
        }

        /// <summary>The same for a start at every place of the loop of seven rows, at the two levels that have the least room.</summary>
        /// <param name="level">Speed level.</param>
        [TestCase(4)]
        [TestCase(8)]
        public void ThereIsAWayUpAtAnyMoment(int level)
        {
            for (float wait = 3.4f; wait < 7f * 3.4f; wait += 1.7f)
            {
                HillRun run = HillTrial.Run(level, wait);
                Assert.That(run.Through, Is.True, "wait " + wait);
                Assert.That(run.Hits, Is.EqualTo(0), "wait " + wait);
            }
        }

        /// <summary>
        /// T7: level 8 meets eleven rows and needs about 23.9 s from the gate to the arch. The line of the design leads over shelter 3; this
        /// one goes round it and takes a second longer.
        /// </summary>
        [Test]
        public void LevelEightMeetsElevenRows()
        {
            HillRun run = HillTrial.Run(8);
            TestContext.WriteLine(run.Seconds + " s, rows " + run.Rows + ", room " + run.Nearest);
            Assert.That(run.Hits, Is.EqualTo(0));
            Assert.That(run.Rows, Is.EqualTo(11));
            Assert.That(run.Seconds, Is.EqualTo(23.9f).Within(1.5f));
            Assert.That(run.Nearest, Is.GreaterThan(1f), "metres between a tyre and the middle of the runner; 1.6 measured");
        }

        /// <summary>Nobody gets up by running straight ahead: no lane is free for the whole way, at any level that the game has.</summary>
        [Test]
        public void NoLaneIsFreeAllTheWay()
        {
            for (int level = 0; level <= SpeedLadder.MaxLevel; level += 4)
            {
                for (int lane = 1; lane <= 5; lane++)
                {
                    TyreClock clock = HillTrial.Clock();
                    RunnerMotion tavi = Rig.Runner(level, HillTrial.Hill.ToWorld(AreaId.Zone3, 0.05f, HillShelter.LaneU(HillTrial.Data, lane)), 0f, HillTrial.Hill);
                    bool hit = false, stuck = false;
                    for (int i = 0; i < 60 * 40 && !hit && !stuck && tavi.State.Area == AreaId.Zone3; i++)
                    {
                        clock.Tick(tavi.State, Tick);
                        tavi.Tick(Rig.Push(), Tick);
                        hit = clock.Hits(tavi.State);
                        stuck = i > 60 && HillShelter.Covers(HillTrial.Data, tavi.State.M, tavi.State.U) && Rig.SpeedOf(tavi) < 0.1f;
                    }

                    Assert.That(hit || stuck, Is.True, "level " + level + ", lane " + lane);
                }
            }
        }

        /// <summary>A shelter is open downhill only: nobody runs through its walls or its back, at any speed and from any angle.</summary>
        /// <param name="number">Number of the shelter.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        public void SheltersHoldTheirWalls(int number)
        {
            ShelterData shelter = HillTrial.Data.shelters[number];
            float middle = HillShelter.LaneU(HillTrial.Data, shelter.lane);
            foreach (int level in MotorTrial.Levels)
            {
                for (int degrees = -180; degrees < 180; degrees += 15)
                {
                    // Once out of the room under the roof, once towards the shelter from 6 m around it.
                    double angle = degrees * Math.PI / 180.0;
                    RunnerMotion inside = Rig.Runner(level, HillTrial.Hill.ToWorld(AreaId.Zone3, shelter.m + 1.2f, middle), 0f, HillTrial.Hill);
                    float m = Math.Max(0f, shelter.m + 3f - 8f * (float)Math.Cos(angle));
                    float u = Math.Max(-12f, Math.Min(12f, middle + 6f * (float)Math.Sin(angle)));
                    RunnerMotion outside = Rig.Runner(level, HillTrial.Hill.ToWorld(AreaId.Zone3, m, u), 0f, HillTrial.Hill);
                    for (int i = 0; i < 90; i++)
                    {
                        float before = inside.State.M;
                        inside.Tick(Rig.Push(degrees), Tick);
                        outside.Tick(Rig.Push(degrees), Tick);
                        bool wasIn = before > shelter.m + 0.5f;
                        Assert.That(!wasIn || Math.Abs(inside.State.U - middle) < 2f, Is.True, "through a side, level " + level + ", " + degrees);
                        Assert.That(InTheBack(outside.State, shelter, middle), Is.False, "into the back, level " + level + ", " + degrees);
                        Assert.That(inside.State.M, Is.LessThan(shelter.m + HillShelter.Room), "through the back, level " + level + ", " + degrees);
                    }
                }
            }
        }

        /// <summary>Who runs into a shelter comes to rest under its roof, high enough for the tallest of the crew.</summary>
        [Test]
        public void AShelterHasRoomToStand()
        {
            foreach (ShelterData shelter in HillTrial.Data.shelters)
            {
                float u = HillShelter.LaneU(HillTrial.Data, shelter.lane);
                RunnerMotion runner = Rig.Runner(8, HillTrial.Hill.ToWorld(AreaId.Zone3, shelter.m - 4f, u), 0f, HillTrial.Hill);
                for (int i = 0; i < 90; i++)
                {
                    runner.Tick(Rig.Push(), Tick);
                }

                float depth = runner.State.M - shelter.m;
                float roof = HillShelter.RoofFront - HillShelter.RoofThickness - (HillShelter.RoofFront - HillShelter.RoofBack) * depth / shelter.length;
                Assert.That(HillShelter.Covers(HillTrial.Data, runner.State.M, runner.State.U), Is.True);
                Assert.That(depth, Is.InRange(1.8f, HillShelter.Room));
                Assert.That(roof, Is.GreaterThan(1.8f), "metres under the roof");
            }
        }

        /// <summary>
        /// Criterion 30 at the outer corners of the shelters, on the way up and on the way down: less than 0.2 s lost, at levels 4 and 20.
        /// </summary>
        /// <param name="level">Speed level.</param>
        [TestCase(4)]
        [TestCase(20)]
        public void SlidesAlongTheShelters(int level)
        {
            for (int number = 0; number < HillTrial.Data.shelters.Length; number++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    foreach (bool down in new[] { false, true })
                    {
                        float loss = HillTrial.LossAtCorner(level, number, side, down);
                        TestContext.WriteLine("shelter " + number + ", side " + side + (down ? ", down" : ", up") + " at level " + level + ": " + loss + " s");
                        Assert.That(loss, Is.LessThan(0.2f), "shelter " + number + ", side " + side + (down ? ", down" : ", up"));
                    }
                }
            }
        }

        /// <summary>
        /// Criterion 30, second half: from outside no wall of a shelter holds a runner for 0.5 s who pushes more than 15 degrees off square to
        /// it. The room under the roof is the exception, for it is a dead end to stand in.
        /// </summary>
        /// <param name="level">Speed level.</param>
        [TestCase(4)]
        [TestCase(20)]
        public void NoShelterHoldsARunner(int level)
        {
            foreach (ShelterData shelter in HillTrial.Data.shelters)
            {
                float middle = HillShelter.LaneU(HillTrial.Data, shelter.lane);
                float above = shelter.m + shelter.length + 0.8f;
                for (float along = -1.8f; along <= 1.81f; along += 0.6f)
                {
                    foreach (float off in new[] { -70f, -40f, -16f, 16f, 40f, 70f })
                    {
                        // At the wall of the low end, from above, and at both side walls.
                        LeavesTheWall(level, above, middle + along, 180f + off, middle, shelter);
                        LeavesTheWall(level, shelter.m + 3f + along, middle + 3.4f, 90f + off, middle, shelter);
                        LeavesTheWall(level, shelter.m + 3f + along, middle - 3.4f, -90f + off, middle, shelter);
                    }
                }
            }
        }

        /// <summary>
        /// The whole run through three zones: the third arch gives a prize of 8, the gate behind it is open, and the key there pays the
        /// prize once.
        /// </summary>
        /// <param name="level">Speed level at the start of the run.</param>
        [TestCase(8)]
        [TestCase(30)]
        public void ThreeZonesPayEight(int level)
        {
            GameLoop game = Start(level, 1);
            // Below level 22 nobody gets through the yard straight ahead: this one waits for the ring.
            var bot = new TaviBot(game, TaviStyle.Resting, 1) { Banks = true, BanksFrom = AreaId.Plaza3 };
            int paid = 0, ended = 0;
            for (int i = 0; i < 60 * 240 && ended == 0; i++)
            {
                game.Tick(bot.Next());
                if ((game.Rules.Events & RunEvents.RunEnded) != 0)
                {
                    ended++;
                    paid += game.Rules.Payout;
                }
            }

            Assert.That(ended, Is.EqualTo(1), "phase " + game.Rules.Phase + " in " + game.Tavi.State.Area + " at m " + game.Tavi.State.M);
            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Plaza3));
            Assert.That(game.Rules.ClearedZone, Is.EqualTo(3));
            Assert.That(game.Rules.GateShut, Is.False);
            Assert.That(game.Rules.WasBanked, Is.True);
            Assert.That(paid, Is.EqualTo(8));
            Assert.That(game.Rules.ZoneTimes[2], Is.GreaterThan(5f));
        }

        /// <summary>
        /// A tyre ends the run without a prize. The cause is a tyre, the tyres stop, and none of them comes to stand on the runner who lies
        /// in front of them.
        /// </summary>
        /// <param name="m">Where Tavi stands.</param>
        /// <param name="lane">Lane.</param>
        /// <param name="beside">Metres beside the middle of the lane.</param>
        [TestCase(20f, 2, 0f)]
        [TestCase(60f, 3, 1.5f)]
        [TestCase(90f, 5, -2f)]
        [TestCase(150f, 1, 0f)]
        [TestCase(46.6f, 2, 0f)]
        [TestCase(86.6f, 4, 1f)]
        [TestCase(126.6f, 3, 0f)]
        public void ATyreEndsTheRun(float m, int lane, float beside)
        {
            GameLoop game = OnTheHill(8, out _);
            game.Tavi.Place(HillTrial.Hill.ToWorld(AreaId.Zone3, m, HillShelter.LaneU(HillTrial.Data, lane) + beside), 0f);
            int ended = 0;
            float since = -1f;
            for (int i = 0; i < 60 * 30 && since < 3f; i++)
            {
                game.Tick(default);
                ended += (game.Rules.Events & RunEvents.RunEnded) != 0 ? 1 : 0;
                since = since >= 0f ? since + Tick : (game.Rules.Events & RunEvents.KnockedOut) != 0 ? 0f : since;
            }

            Assert.That(game.Rules.Phase, Is.EqualTo(RunPhase.Result));
            Assert.That(game.Rules.Cause, Is.EqualTo(HitCause.Tyre));
            Assert.That(game.Rules.Payout, Is.EqualTo(0));
            Assert.That(game.Rules.ClearedZone, Is.EqualTo(2));
            Assert.That(ended, Is.EqualTo(1));
            Assert.That(game.Tavi.State.M, Is.LessThan(m + 0.1f), "thrown down the hill, or against the shelter below him");
            float time = game.Tyres.Time;
            game.Tick(default);
            Assert.That(game.Tyres.Time, Is.EqualTo(time), "the tyres stand under the panel");
            foreach (TyreBody tyre in game.Tyres.Bodies)
            {
                bool lane2 = Math.Abs(tyre.U - game.Tavi.State.U) < 2.5f;
                Assert.That(lane2 && Math.Abs(tyre.M - game.Tavi.State.M) < 2.2f, Is.False, "a tyre stands on Tavi");
            }

            game.OpenHall("S1");
            game.Tick(default);
            Assert.That(game.Tyres.Started, Is.False);
            Assert.That(game.Danger.Marks, Is.Empty, "no band is left in the view");
            Assert.That(game.Danger.Tyres, Is.Empty);
        }

        /// <summary>Criterion 21: the tyres are the same with and without the crew.</summary>
        [Test]
        public void TheCrewChangesNoTyre()
        {
            string with = Tyres(true);
            Assert.That(Tyres(false), Is.EqualTo(with));
            Assert.That(with.Length, Is.GreaterThan(1000));
        }

        /// <summary>
        /// Seven who play their ways through the tyres in their heads are the dearest rules of the game. The target of the plan is 0.3 ms a
        /// frame on the agreed phone, which only that phone can show. This limit is for a computer that does other things as well: it finds a
        /// thought that has grown many times over. 0.1 ms were measured.
        /// </summary>
        [Test]
        public void TheCrewThinksFastOnTheHill()
        {
            var steps = new List<double>();
            var watch = new System.Diagnostics.Stopwatch();
            for (int seed = 1; seed <= 3; seed++)
            {
                GameLoop game = Start(8, 2);
                game.Progress.runNumber = seed;
                var bot = new TaviBot(game, TaviStyle.Typical, seed);
                for (int i = 0; i < 60 * 400 && game.Rules.Phase != RunPhase.Result; i++)
                {
                    RunnerInput input = bot.Next();
                    watch.Restart();
                    game.Tick(input);
                    watch.Stop();
                    if (game.Tavi.State.Area == AreaId.Zone3)
                    {
                        steps.Add(watch.Elapsed.TotalMilliseconds);
                    }
                }
            }

            steps.Sort();
            double mean = 0.0;
            foreach (double step in steps)
            {
                mean += step / steps.Count;
            }

            // Whatever else the computer does falls into the dearest few. One step in a hundred comes about every other second, and a hitch
            // as often as that would be seen.
            double dear = steps[steps.Count * 99 / 100];
            TestContext.WriteLine("a step of the rules on the hill: " + mean + " ms over " + steps.Count + " steps, one in a hundred above " + dear + " ms, dearest " + steps[steps.Count - 1] + " ms");
            Assert.That(steps.Count, Is.GreaterThan(1000), "steps on the hill");
            Assert.That(mean, Is.LessThan(0.6), "ms a step");
            Assert.That(dear, Is.LessThan(8.0), "ms of the dear steps");
        }

        /// <summary>
        /// The crew runs up the hill like Tavi and goes on from the third to the seventh plaza, where some take the prize. It ends on the eighth
        /// one, where Gate 9 is shut: nobody goes on from there, and everybody who reaches it takes the prize.
        /// </summary>
        [Test]
        public void TheCrewEndsAtTheEighthPlaza()
        {
            int climbs = 0, prizes = 0, follows = 0, goes = 0, halls = 0, belts = 0;
            for (int seed = 1; seed <= 12; seed++)
            {
                GameLoop game = Start(8 + seed % 3 * 6, 2);
                game.Progress.runNumber = seed;
                var bot = new TaviBot(game, seed % 2 == 0 ? TaviStyle.Typical : TaviStyle.Resting, seed);
                bool climbed = false;
                var there = new float[CrewRoster.Count];
                for (int i = 0; i < 60 * 400 && game.Rules.Phase != RunPhase.Result; i++)
                {
                    game.Tick(bot.Next());
                    climbed |= game.Tavi.State.Area == AreaId.Zone3;
                    for (int id = 0; id < CrewRoster.Count; id++)
                    {
                        if (game.Crew.PlaceOf(id) == CrewPlace.Away)
                        {
                            continue;
                        }

                        RunnerState state = game.Crew.Crew[id].State;
                        Assert.That(state.Area, Is.LessThanOrEqualTo(AreaId.Plaza8), "seed " + seed + ", " + id);
                        there[id] = state.Area == AreaId.Plaza8 ? there[id] + Tick : 0f;
                        bool banked = game.Crew.ChoiceOf(id) == PlazaChoice.Bank;
                        Assert.That(state.Area == AreaId.Plaza8 && game.Crew.ChoiceOf(id) == PlazaChoice.Go, Is.False, "seed " + seed + ", " + id + " goes on");
                        Assert.That(there[id] < CrewRuns.ChoosesWithin || banked, Is.True, "seed " + seed + ", " + id + " has not taken the prize");
                        prizes += state.Area >= AreaId.Plaza3 && banked ? 1 : 0;
                        follows += state.Area == AreaId.Zone3 ? 1 : 0;
                        goes += state.Area == AreaId.Zone4 ? 1 : 0;
                        halls += state.Area == AreaId.Zone5 ? 1 : 0;
                        belts += state.Area == AreaId.Zone6 ? 1 : 0;
                    }
                }

                TestContext.WriteLine("seed " + seed + ": " + game.Rules.Cause + " in " + game.Tavi.State.Area);
                climbs += climbed ? 1 : 0;
            }

            Assert.That(climbs, Is.GreaterThanOrEqualTo(8), "runs that came to the hill");
            Assert.That(follows, Is.GreaterThan(0), "somebody runs up the hill");
            Assert.That(goes, Is.GreaterThan(0), "somebody runs through the alley");
            Assert.That(halls, Is.GreaterThan(0), "somebody runs under the presses");
            Assert.That(belts, Is.GreaterThan(0), "somebody runs over the belts");
            Assert.That(prizes, Is.GreaterThan(0));
        }

        /// <summary>
        /// Tavi runs at the gate of a plaza, turns round 2 m before it and takes the prize there after all. The crew has begun with the next
        /// zone already, but this plaza is still no place where its runs end: nobody is given the prize of the next zone there.
        /// </summary>
        /// <param name="at">The plaza.</param>
        [TestCase(AreaId.Plaza1)]
        [TestCase(AreaId.Plaza2)]
        public void ATurnAtTheGateGivesNobodyAPrize(AreaId at)
        {
            int watched = 0;
            int turns = 0;
            for (int seed = 1; seed <= 10; seed++)
            {
                GameLoop game = Start(seed % 3 * 4, seed);
                var bot = new TaviBot(game, TaviStyle.Typical, seed);
                AreaData plaza = game.Course.Data(at);
                V3 key = game.Course.ToWorld(at, plaza.bank.m, plaza.bank.u);
                bool turned = false;
                var before = new PlazaChoice[CrewRoster.Count];
                for (int i = 0; i < 60 * 200 && game.Rules.Phase != RunPhase.Result; i++)
                {
                    // The party opens in the step in which Tavi is paid, so the choices of the step before count.
                    for (int id = 0; id < before.Length; id++)
                    {
                        before[id] = game.Crew.ChoiceOf(id);
                    }

                    RunnerState tavi = game.Tavi.State;
                    turned |= tavi.Area == at && tavi.M > plaza.go.lineM - 2f;
                    float x = key.X - tavi.Feet.X;
                    float z = key.Z - tavi.Feet.Z;
                    float length = Math.Max(1f, (float)Math.Sqrt(x * x + z * z));
                    game.Tick(turned ? new RunnerInput { MoveX = x / length, MoveZ = z / length } : bot.Next());
                }

                if (!turned && at != AreaId.Plaza1)
                {
                    // Klonk or a jump over the fence ended this run before the plaza.
                    continue;
                }

                turns++;
                Assert.That(game.Rules.WasBanked && game.Tavi.State.Area == at, Is.True, "seed " + seed + ": Tavi banks on " + at);
                for (int i = 0; i < 60 * 6; i++)
                {
                    for (int id = 0; id < before.Length; id++)
                    {
                        if (game.Crew.PlaceOf(id) != CrewPlace.Away && game.Crew.Crew[id].State.Area == at && before[id] != PlazaChoice.Bank)
                        {
                            watched++;
                            Assert.That(game.Crew.ChoiceOf(id), Is.Not.EqualTo(PlazaChoice.Bank), "seed " + seed + ", " + id);
                        }
                    }

                    game.Tick(default);
                }
            }

            Assert.That(turns, Is.GreaterThanOrEqualTo(5), "runs in which Tavi turned round");
            Assert.That(watched, Is.GreaterThan(0), "somebody without a prize was there");
        }

        private static string Tyres(bool crew)
        {
            GameLoop game = OnTheHill(8, out TaviBot bot, crew);
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < 60 * 30 && game.Tavi.State.Area == AreaId.Zone3; i++)
            {
                game.Tick(bot.Next(), crew);
                foreach (TyreBody tyre in game.Tyres.Bodies)
                {
                    text.Append(tyre.Row).Append(' ').Append(tyre.Lane).Append(' ').Append(BitConverter.ToInt32(BitConverter.GetBytes(tyre.M), 0)).Append(';');
                }
            }

            return text.ToString();
        }

        private static GameLoop Start(int level, int run)
        {
            var progress = new ProgressData { level = level, runNumber = run };
            var game = new GameLoop(progress);
            game.OpenHall("S1");
            return game;
        }

        // Plays from the hall until Tavi has crossed the second Go gate.
        private static GameLoop OnTheHill(int level, out TaviBot bot, bool crew = true)
        {
            GameLoop game = Start(level, 1);
            bot = new TaviBot(game, TaviStyle.Resting, 1);
            for (int i = 0; i < 60 * 200 && game.Tavi.State.Area != AreaId.Zone3; i++)
            {
                game.Tick(bot.Next(), crew);
            }

            Assert.That(game.Tavi.State.Area, Is.EqualTo(AreaId.Zone3), "phase " + game.Rules.Phase);
            return game;
        }

        // Pushes from a place beside a wall and asks that the runner never stays within 0.3 m for half a second.
        private static void LeavesTheWall(int level, float m, float u, float degrees, float middle, ShelterData shelter)
        {
            RunnerMotion runner = Rig.Runner(level, HillTrial.Hill.ToWorld(AreaId.Zone3, m, u), degrees, HillTrial.Hill);
            for (int half = 0; half < 2; half++)
            {
                RunnerState before = runner.State;
                for (int i = 0; i < 30; i++)
                {
                    runner.Tick(Rig.Push(degrees), Tick);
                }

                float dm = runner.State.M - before.M;
                float du = runner.State.U - before.U;
                bool elsewhere = Math.Abs(runner.State.U) > 11.9f || HillShelter.Covers(HillTrial.Data, runner.State.M, runner.State.U);
                Assert.That(elsewhere || dm * dm + du * du > 0.09f, Is.True, "shelter " + shelter.m + ", level " + level + ", from m " + m + ", u " + (u - middle) + ", " + degrees + " degrees");
            }
        }

        private static bool InTheBack(in RunnerState state, ShelterData shelter, float middle)
        {
            return state.M > shelter.m + HillShelter.Room - 0.2f && state.M < shelter.m + shelter.length - 0.2f && Math.Abs(state.U - middle) < 2.5f;
        }
    }
}
