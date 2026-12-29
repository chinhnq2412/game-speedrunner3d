using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Beacons and battery of the last zone, GDD.md section 7: three bars, a hit takes one and leads back to the last beacon, the third one ends
    /// the run; and the help option "Safety bar" is a fourth one.
    /// </summary>
    public sealed class BeaconTests
    {
        private const float Step = GrandTrial.Step;

        /// <summary>A beacon lights as he passes between its pillars, one after the other, and tells it once.</summary>
        [Test]
        public void TheBeaconsLightAsHePasses()
        {
            var game = new GrandTrial(44);
            Assert.That(game.Rules.Battery.Runs, Is.False, "not before his first step into the zone");
            var lit = new List<float>();
            game.PlayUntil(() =>
            {
                if ((game.Rules.Events & RunEvents.BeaconLit) != 0)
                {
                    lit.Add(game.Tavi.State.M);
                    Assert.That(game.Rules.Battery.Lit, Is.EqualTo(lit.Count));
                }

                return game.Rules.Phase != RunPhase.Zone;
            });
            Assert.That(lit.Skip(1), Is.EqualTo(new[] { 100f, 200f, 300f, 400f }).Within(0.5f));
            Assert.That(lit, Has.Count.EqualTo(5).And.Property("Count").EqualTo(game.Rules.Battery.Beacons));
            Assert.That(lit[0], Is.LessThan(3f), "the first one at the start");
        }

        /// <summary>It stays lit when he runs back, and he comes back to it and not to the one that he is near.</summary>
        [Test]
        public void ABeaconStaysLit()
        {
            var game = new GrandTrial(44);
            game.Put(204f);
            game.Tick(default);
            Assert.That(game.Rules.Battery.Lit, Is.EqualTo(3));
            game.Put(110f);
            for (int i = 0; i < 60 * 10 && game.Hits.Count == 0; i++)
            {
                game.Tick(default);
                Assert.That(game.Rules.Events & RunEvents.BeaconLit, Is.EqualTo(RunEvents.None));
            }

            Assert.That(game.Hits.Single().Cause, Is.EqualTo(HitCause.Press));
            Assert.That(game.Rules.Battery.Lit, Is.EqualTo(3));
            game.UntilControl();
            Assert.That(game.Tavi.State.M, Is.EqualTo(199f).Within(0.05f));
        }

        /// <summary>
        /// Three bars, two, one, out. The first two hits show no panel and pay nothing; with the last one the run ends as after any knock-out, with
        /// the panel after 0.6 s, without medals, and the zone is not cleared.
        /// </summary>
        [Test]
        public void ThreeBarsAndOut()
        {
            var game = new GrandTrial(44);
            game.Tick(Rig.Push());
            game.Tick(Rig.Push());
            Assert.That(game.Rules.Battery.Runs, Is.True);
            Assert.That(game.Rules.Battery.AtStart, Is.EqualTo(3));
            for (int left = 2; left >= 0; left--)
            {
                game.Fail(left);
                Assert.That(game.Rules.Battery.Bars, Is.EqualTo(left));
                Assert.That(game.Rules.Returns, Is.EqualTo(left > 0));
                RunEvents end = left > 0 ? RunEvents.None : RunEvents.RunEnded;
                Assert.That(game.Rules.Events & (RunEvents.BarLost | RunEvents.KnockedOut | RunEvents.RunEnded), Is.EqualTo(RunEvents.BarLost | RunEvents.KnockedOut | end));
                if (left > 0)
                {
                    game.UntilControl();
                    Assert.That(game.Panels, Is.EqualTo(0));
                    Assert.That(game.Paid, Is.Empty);
                }
            }

            int steps = 1;
            for (; game.Panels == 0 && steps < 200; steps++)
            {
                game.Tick(Rig.Push());
            }

            Assert.That(steps * Step, Is.EqualTo(KnockOutTimeline.Panel).Within(1.5f * Step));
            Assert.That(game.Paid, Is.EqualTo(new[] { 0 }));
            Assert.That(game.Progress.medals, Is.EqualTo(0));
            Assert.That(game.Progress.zones[8].cleared, Is.False);
            Assert.That(game.Progress.openRun, Is.False);
            Assert.That(game.Rules.Finished, Is.False);
        }

        /// <summary>
        /// The whole way back takes 1.35 s with the usual tumble of 0.6 s, a fall and a sweep included, with Less motion too: within the 1.5 s of
        /// the design. He stands on the middle of the road before the beacon and looks along it.
        /// </summary>
        /// <param name="beacon">Index of the beacon.</param>
        /// <param name="still">With Less motion.</param>
        [TestCase(0, false)]
        [TestCase(1, false)]
        [TestCase(2, false)]
        [TestCase(3, false)]
        [TestCase(4, false)]
        [TestCase(1, true)]
        [TestCase(3, true)]
        public void HeHasControlWithinASecondAndAHalf(int beacon, bool still)
        {
            var game = new GrandTrial(44, still: still);
            game.Fail(beacon);
            float half = 0f;
            int steps = 1, cut = 0;
            for (; game.Rules.Phase != RunPhase.Zone && steps < 200; steps++)
            {
                game.Tick(Rig.Push());
                cut = (game.Rules.Events & RunEvents.FreeReturn) != 0 ? steps : cut;
                RunnerState tavi = game.Tavi.State;
                Assert.That(tavi.Area, Is.EqualTo(AreaId.Zone9));
                if (beacon != 3 || cut > 0)
                {
                    game.Course.TryWidth(tavi.Area, tavi.M, out _, out half);
                    Assert.That(Math.Abs(tavi.U - game.Course.CentreU(tavi.Area, tavi.M)), Is.LessThan(half), "he never lies in a wall");
                }
            }

            Assert.That(steps * Step, Is.LessThan(1.5f).And.EqualTo(1.35f).Within(2.5f * Step));
            Assert.That(cut * Step, Is.EqualTo(0.72f).Within(2.5f * Step));
            RunnerState back = game.Tavi.State;
            Assert.That(back.M, Is.EqualTo(game.Data.beacons.back[beacon]).Within(0.05f));
            Assert.That(back.U - game.Course.CentreU(back.Area, back.M), Is.EqualTo(0f).Within(0.01f));
            Assert.That(back.Yaw, Is.EqualTo(0f));
            Assert.That(back.Mode, Is.EqualTo(RunnerMode.Run));
        }

        /// <summary>However long he stands beside a beacon, no clock of the zone runs and nothing hits him; as he leaves it they all start.</summary>
        /// <param name="beacon">Index of the beacon.</param>
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [TestCase(4)]
        public void TheClocksWaitForHim(int beacon)
        {
            var game = new GrandTrial(44);
            game.Fail(beacon);
            game.UntilControl();
            for (int i = 0; i < 60 * 12; i++)
            {
                game.Tick(default);
            }

            Assert.That(game.Hits, Has.Count.EqualTo(1));
            Assert.That(Times(game), Is.All.EqualTo(0.0));
            Assert.That(game.Tavi.State.Grounded, Is.True, "the deck is there");
            float left = Beacons.LeftAt(game.Data.beacons, beacon);
            while (game.Tavi.State.M < left)
            {
                Assert.That(Times(game), Is.All.EqualTo(0.0), "at " + game.Tavi.State.M);
                game.Tick(Rig.Push());
            }

            for (int i = 0; i < 6; i++)
            {
                game.Tick(Rig.Push());
            }

            Assert.That(game.Clock<TyreClock>().Started && game.Clock<WindClock>().Started, Is.True);
            Assert.That(Times(game).Count(time => time > 0.0), Is.EqualTo(new[] { 0, 1, 1, 2, 3 }[beacon]), "presses, bolsters and Klonk; the belts wait for his first step onto them");
        }

        /// <summary>He has a run-up before each pair of pillars, long enough for the speed of the highest level: 60 m/s² make 24.2 m/s in 4.9 m.</summary>
        [Test]
        public void HeLeavesABeaconWithARunUp()
        {
            BeaconData data = new GrandTrial(44).Data.beacons;
            Assert.That(data.bars, Is.EqualTo(3));
            Assert.That(data.m, Is.EqualTo(new[] { 0f, 100f, 200f, 300f, 400f }));
            for (int i = 0; i < data.m.Length; i++)
            {
                float left = Beacons.LeftAt(data, i);
                Assert.That(left, Is.GreaterThanOrEqualTo(data.m[i]).And.GreaterThan(data.back[i]));
                Assert.That(Beacons.IsAtOne(data, data.back[i]), Is.True);
                Assert.That(Beacons.IsAtOne(data, left), Is.False);
                Assert.That(Beacons.Before(data, left), Is.EqualTo(i));
            }

            Assert.That(Beacons.Before(data, -0.1f), Is.EqualTo(-1));
            Assert.That(Beacons.Before(data, 559f), Is.EqualTo(4));
        }

        /// <summary>
        /// The Safety bar is a fourth bar here and is used last: four hits, every time back to the beacon and never to the start of the zone. With
        /// the last bar the option counts as used.
        /// </summary>
        [Test]
        public void TheSafetyBarIsTheFourthBar()
        {
            var game = new GrandTrial(44, safety: true);
            game.Put(204f);
            game.Tick(default);
            Assert.That(game.Rules.Battery.AtStart, Is.EqualTo(4));
            for (int left = 3; left >= 0; left--)
            {
                Assert.That(game.Rules.Safety, Is.EqualTo(1), "still there with " + (left + 1));
                game.Fail(2);
                Assert.That(game.Rules.Battery.Bars, Is.EqualTo(left));
                Assert.That(game.Rules.Battery.OnSpare, Is.EqualTo(left == 1));
                if (left == 0)
                {
                    break;
                }

                game.UntilControl();
                Assert.That(game.Tavi.State.M, Is.EqualTo(199f).Within(0.05f));
                if (left == 1)
                {
                    Assert.That(game.Rules.Safety, Is.EqualTo(2), "used");
                    Assert.That(game.Fail(2), Is.EqualTo(HitCause.Roller));
                    break;
                }
            }

            Assert.That(game.Rules.Battery.Bars, Is.EqualTo(0));
            Assert.That(game.Rules.Events & RunEvents.RunEnded, Is.EqualTo(RunEvents.RunEnded));
            Assert.That(game.Hits, Has.Count.EqualTo(4));
        }

        /// <summary>Whoever has used the Safety bar before this zone has three bars in it; whoever has not has four.</summary>
        /// <param name="used">A hit in zone 8 first.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void ASafetyBarThatIsUsedIsNoFourthBar(bool used)
        {
            var game = new GrandTrial(44, safety: true, zone: 8);
            if (used)
            {
                AreaId yard = AreaId.Zone8;
                game.Tick(Rig.Push());
                game.Tavi.Place(game.Course.ToWorld(yard, 11f, 2f), 0f);
                for (int i = 0; i < 60 * 10 && game.Hits.Count == 0; i++)
                {
                    game.Tick(default);
                }

                Assert.That(game.Rules.Battery.Runs, Is.False, "no battery there");
                Assert.That(game.Rules.Events & RunEvents.BarLost, Is.EqualTo(RunEvents.None));
                Assert.That(game.Rules.Safety, Is.EqualTo(2));
                game.UntilControl();
                Assert.That(game.Tavi.State.M, Is.LessThan(3f), "back to the start of that zone");
            }

            game.Pilot.Begin();
            game.PlayUntil(() => game.Rules.Battery.Runs, 90f);
            Assert.That(game.Rules.Battery.AtStart, Is.EqualTo(used ? 3 : 4));
        }

        /// <summary>The number of bars is fixed at the first step into the zone; turning the option on or off there changes nothing.</summary>
        /// <param name="before">The option at the start.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void TheOptionCountsAtTheFirstStep(bool before)
        {
            var game = new GrandTrial(44, safety: before);
            game.Put(204f);
            game.Tick(default);
            game.Progress.safetyBar = !before;
            for (int i = 0; i < 10; i++)
            {
                game.Tick(default);
            }

            Assert.That(game.Rules.Battery.Bars, Is.EqualTo(before ? 4 : 3));
        }

        /// <summary>A new run begins with a full battery and dark beacons.</summary>
        [Test]
        public void ANewRunBeginsWithAFullBattery()
        {
            var game = new GrandTrial(44);
            game.Fail(4);
            game.UntilControl();
            game.Fail(4);
            game.UntilControl();
            game.Fail(4);
            Assert.That(game.Rules.Battery.Lit, Is.EqualTo(5));
            game.Progress.medals = GearTable.HeadStartFee(GrandTrial.Zone);
            game.StartAt(GrandTrial.Zone);
            Assert.That(game.Rules.Battery.Runs, Is.False);
            Assert.That(game.Rules.Battery.Lit, Is.EqualTo(0));
            game.PlayUntil(() => game.Rules.Battery.Lit == 2);
            Assert.That(game.Rules.Battery.Bars, Is.EqualTo(3));
        }

        /// <summary>Zones without beacons know no battery: a hit ends the run there as before.</summary>
        [Test]
        public void OtherZonesHaveNone()
        {
            var game = new GrandTrial(44, zone: 8);
            for (int zone = 1; zone < GrandTrial.Zone; zone++)
            {
                Assert.That(Beacons.Has(game.Course.Data(Road.Zone(zone))), Is.False, "zone " + zone);
            }

            Assert.That(Beacons.Has(new AreaData { beacons = new BeaconData() }), Is.False, "as the reader of the game fills an empty block");
            game.Tick(Rig.Push());
            game.Tavi.Place(game.Course.ToWorld(AreaId.Zone8, 11f, 2f), 0f);
            for (int i = 0; i < 60 * 10 && game.Hits.Count == 0; i++)
            {
                game.Tick(default);
            }

            Assert.That(game.Rules.Events & (RunEvents.RunEnded | RunEvents.BarLost), Is.EqualTo(RunEvents.RunEnded));
        }

        // The times of the clocks: presses, belts, bolsters and Klonk.
        private static double[] Times(GrandTrial game)
        {
            return new[] { game.Clock<PressClock>().Time, game.Clock<BeltClock>().Time, game.Clock<SwingClock>().Time, game.Chase.Time };
        }
    }
}
