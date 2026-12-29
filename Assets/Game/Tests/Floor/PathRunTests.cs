using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>V12, the light of the typed path over time: UI_DESIGN.md section 7. The floor is a list of what was asked of it.</summary>
    public sealed class PathRunTests
    {
        private const float Frame = 1f / 60f;

        private PathRun _run;
        private Paper _floor;

        /// <summary>A new path on a floor of paper.</summary>
        [SetUp]
        public void SetUp()
        {
            _floor = new Paper();
            _run = new PathRun(TestFloor.Map, _floor);
        }

        /// <summary>A key lights up in 100 ms, stays lit for 300 and goes dark in 100; the next one follows 100 ms later.</summary>
        /// <param name="place">Place on the path.</param>
        /// <param name="milliseconds">Time since the run began.</param>
        /// <param name="light">Its light.</param>
        [TestCase(0, 0, 0f)]
        [TestCase(0, 50, 0.5f)]
        [TestCase(0, 100, 1f)]
        [TestCase(0, 400, 1f)]
        [TestCase(0, 450, 0.5f)]
        [TestCase(0, 500, 0f)]
        [TestCase(1, 100, 0f)]
        [TestCase(1, 200, 1f)]
        [TestCase(1, 550, 0.5f)]
        [TestCase(11, 1100, 0f)]
        [TestCase(11, 1500, 1f)]
        [TestCase(11, 1600, 0f)]
        [TestCase(11, 1799, 0f)]
        public void AKeyFollowsItsTimes(int place, int milliseconds, float light)
        {
            Assert.That(PathRun.LightOf(place, milliseconds / 1000f), Is.EqualTo(light).Within(0.002f));
        }

        /// <summary>One key after another lights up, never more than five at once, all are dark again before the next run, and then it begins anew.</summary>
        [Test]
        public void KeysLightOneAfterAnother()
        {
            var first = new List<int>();
            int most = 0;
            for (float clock = 0f; clock < 1.78f; clock += Frame)
            {
                Tick(true, 0f, 0f, clock > 0f ? Frame : 0f);
                most = Math.Max(most, _floor.Lit.Count);
                foreach (int key in _floor.Lit.Keys)
                {
                    if (!first.Contains(key))
                    {
                        first.Add(key);
                    }
                }
            }

            Assert.That(first.Count, Is.EqualTo(12));
            Assert.That(most, Is.EqualTo(5), "half a second of light, a key every tenth");
            Assert.That(_floor.Lit, Is.Empty, "between two runs");
            for (int i = 0; i < 12; i++)
            {
                Assert.That(first[i], Is.EqualTo(_run.KeyAt(i)), "place " + i);
            }

            Tick(true, 0f, 0f, 0.1f);
            Assert.That(_floor.Lit.Keys, Is.EquivalentTo(new[] { _run.KeyAt(0) }), "the next run");
        }

        /// <summary>The next run begins at Tavi's feet.</summary>
        [Test]
        public void TheNextRunBeginsAtHisFeet()
        {
            Play(true, 0f, 0f, 1f);
            Play(true, 0f, 6f, 0.7f);
            Assert.That(_run.KeyAt(0), Is.EqualTo(TestFloor.Map.Find(AreaId.Hall, 0f, 2f)), "within a run it stays");
            Play(true, 0f, 6f, 0.2f);
            Assert.That(_run.KeyAt(0), Is.EqualTo(TestFloor.Map.Find(AreaId.Hall, 0f, 8f)));
        }

        /// <summary>When Tavi leaves the path it goes out in 0.2 s and is laid again from where he is.</summary>
        [Test]
        public void ItIsLaidAgainWhenTaviLeavesIt()
        {
            Play(true, 0f, 0f, 0.5f);
            int key = _run.KeyAt(0);
            Play(true, 2f, 4f, 0.3f);
            Assert.That(_run.KeyAt(0), Is.EqualTo(key), "one key beside it");
            Play(true, 6f, 10f, 0.1f);
            Assert.That(_run.KeyAt(0), Is.EqualTo(key), "it is going out");
            Play(true, 6f, 10f, 0.15f);
            Assert.That(_run.KeyAt(0), Is.EqualTo(TestFloor.Map.Find(AreaId.Hall, 4f, 12f)), "in front of him");
            foreach (int lit in _floor.Lit.Keys)
            {
                Assert.That(lit, Is.EqualTo(_run.KeyAt(0)).Or.EqualTo(_run.KeyAt(1)), "nothing is left of the old one");
            }
        }

        /// <summary>When its reason ends it goes out evenly in 0.2 s, with less motion too, and nothing stays lit.</summary>
        /// <param name="lessMotion">The setting.</param>
        [TestCase(false)]
        [TestCase(true)]
        public void ItGoesOutWhenItsReasonEnds(bool lessMotion)
        {
            Play(true, 0f, 0f, 0.4f, lessMotion);
            float before = Brightest();
            Tick(false, 0f, 0f, 0.1f, lessMotion);
            Assert.That(Brightest(), Is.EqualTo(0.5f * before).Within(0.01f));
            Tick(false, 0f, 0f, 0.11f, lessMotion);
            Assert.That(_floor.Lit, Is.Empty);
            Assert.That(_run.Count, Is.Zero);
            Play(false, 0f, 0f, 3f, lessMotion);
            Assert.That(_floor.Lit, Is.Empty, "it stays out");
        }

        /// <summary>With less motion all keys are lit at 70% and never flicker, over many runs.</summary>
        [Test]
        public void WithLessMotionAllKeysAreLitSteadily()
        {
            Play(true, 0f, 0f, 0.15f, true);
            for (float clock = 0f; clock < 6f; clock += Frame)
            {
                Tick(true, 0f, 0f, Frame, true);
                Assert.That(_floor.Lit.Count, Is.EqualTo(12));
                Assert.That(Brightest(), Is.EqualTo(0.7f).Within(0.001f));
                Assert.That(Darkest(), Is.EqualTo(0.7f).Within(0.001f));
            }

            Assert.That(_floor.Darkened, Is.Zero, "no key was dark in between");
        }

        /// <summary>With less motion the keys behind Tavi go dark at the next run, the others stay lit.</summary>
        [Test]
        public void WithLessMotionTheKeysBehindHimGoDark()
        {
            Play(true, 0f, 0f, 1f, true);
            Play(true, 0f, 6f, 1f, true);
            Assert.That(_floor.Lit.Keys, Has.No.Member(TestFloor.Map.Find(AreaId.Hall, 0f, 2f)));
            Assert.That(_floor.Lit.Keys, Has.No.Member(TestFloor.Map.Find(AreaId.Hall, 0f, 6f)));
            Assert.That(_floor.Lit.Keys, Has.Member(TestFloor.Map.Find(AreaId.Hall, 0f, 8f)));
            Assert.That(_floor.Darkened, Is.EqualTo(3), "only the keys that he has passed");
        }

        /// <summary>A cut leaves nothing lit, and a key that does not change is not written again.</summary>
        [Test]
        public void ACutLeavesNothingAndStillKeysAreNotWritten()
        {
            Play(true, 0f, 0f, 1f, true);
            int writes = _floor.Writes;
            Play(true, 0f, 0f, 0.5f, true);
            Assert.That(_floor.Writes, Is.EqualTo(writes));
            _run.Cut();
            Assert.That(_floor.Lit, Is.Empty);
            Assert.That(_run.Count, Is.Zero);
        }

        /// <summary>At the goal there is no path.</summary>
        [Test]
        public void AtTheGoalThereIsNoPath()
        {
            Play(true, 0f, 30f, 1f);
            Assert.That(_floor.Writes, Is.Zero);
            Assert.That(_run.IsAt(AreaId.Hall, 0f, 30f, Gate), Is.True);
            Assert.That(_run.IsAt(AreaId.Hall, 0f, 24f, Gate), Is.False);
        }

        /// <summary>
        /// A minute with a path that is laid again and again makes no garbage. The count takes in all of Unity, which now and then takes a block
        /// of 4 KB of its own; one object of the smallest size in every picture would be 57 KB.
        /// </summary>
        [Test]
        public void ThePathMakesNoGarbage()
        {
            var mute = new Mute();
            var run = new PathRun(TestFloor.Map, mute);
            PathGoal goal = Gate;
            Walk(run, goal, 600);
            long before = GC.GetTotalMemory(true);
            Walk(run, goal, 3600);
            Assert.That(GC.GetTotalMemory(false) - before, Is.LessThan(32 * 1024));
            Assert.That(mute.Writes, Is.GreaterThan(1000));
        }

        private static PathGoal Gate => PathGoal.Gate(TestFloor.Map.Space.Data(AreaId.Hall));

        private static void Walk(PathRun run, in PathGoal goal, int frames)
        {
            for (int i = 0; i < frames; i++)
            {
                run.Tick(i % 500 < 450, AreaId.Hall, 6f * (float)Math.Sin(i * 0.01f), i % 280 * 0.1f, goal, false, Frame);
            }
        }

        private void Play(bool wanted, float x, float z, float seconds, bool lessMotion = false)
        {
            for (int i = 0; i < (int)Math.Round(seconds / Frame); i++)
            {
                Tick(wanted, x, z, Frame, lessMotion);
            }
        }

        private void Tick(bool wanted, float x, float z, float dt, bool lessMotion = false)
        {
            _run.Tick(wanted, AreaId.Hall, x, z, Gate, lessMotion, dt);
        }

        private float Brightest()
        {
            float most = 0f;
            foreach (float light in _floor.Lit.Values)
            {
                most = Math.Max(most, light);
            }

            return most;
        }

        private float Darkest()
        {
            float least = 1f;
            foreach (float light in _floor.Lit.Values)
            {
                least = Math.Min(least, light);
            }

            return least;
        }

        // Keeps the lit keys.
        private sealed class Paper : Mute
        {
            public Dictionary<int, float> Lit { get; } = new Dictionary<int, float>();

            public int Darkened { get; private set; }

            public override void SetVisual(int key, KeyVisual visual, float strength)
            {
                base.SetVisual(key, visual, strength);
                Assert.That(visual, Is.EqualTo(strength > 0f ? KeyVisual.PathLight : KeyVisual.Idle));
                if (strength > 0f)
                {
                    Lit[key] = strength;
                }
                else if (Lit.Remove(key))
                {
                    Darkened++;
                }
            }
        }

        private class Mute : IKeyFloor
        {
            public int Writes { get; private set; }

            public virtual void SetVisual(int key, KeyVisual visual, float strength)
            {
                Writes++;
            }

            public void Load(IReadOnlyList<AreaData> areas, IReadOnlyList<KeyData> keys)
            {
            }

            public int FindKey(AreaId area, float x, float z)
            {
                return -1;
            }

            public void Press(int key, float depth = 0.07f, bool glow = true)
            {
            }

            public void SetMarks(IReadOnlyList<MarkArea> marks)
            {
            }

            public void SetDwell(AreaId plaza, float progress)
            {
            }

            public void Wave(V3 centre, float radius, float speed, float depth)
            {
            }

            public void Carry(AreaId area, int block, int lane, double metres, bool helps, float behind)
            {
            }

            public void Drop(int key, float shake, float drop)
            {
            }

            public void Tick(float dt)
            {
            }

            public void Present(V3 runner, float runnerSpeed)
            {
            }
        }
    }
}
