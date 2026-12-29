using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>B2 and B3: the press of a key over time, the packed state, and the strength of the letters. No engine.</summary>
    public sealed class KeyStateTests
    {
        private const float Press = 0.07f;

        /// <summary>Depth after a press: down in 50 ms, held to 150 ms, up by 300 ms.</summary>
        /// <param name="milliseconds">Time after the touch.</param>
        /// <param name="depth">Metres.</param>
        /// <param name="glow">Amber light.</param>
        [TestCase(0, 0f, 1f)]
        [TestCase(25, 0.035f, 1f)]
        [TestCase(50, 0.07f, 1f)]
        [TestCase(150, 0.07f, 1f)]
        [TestCase(300, 0f, 0.4f)]
        [TestCase(400, 0f, 0f)]
        public void PressFollowsItsEnvelope(int milliseconds, float depth, float glow)
        {
            var sim = new KeyPressSim(KeyMap.KeySpace);
            sim.Press(7, Press, true);
            sim.Tick(milliseconds / 1000f);
            Assert.That(sim.Depth(7), Is.EqualTo(depth).Within(0.0005f));
            Assert.That(sim.Glow(7), Is.EqualTo(glow).Within(0.005f));
            Assert.That(sim.Count, Is.EqualTo(milliseconds < 400 ? 1 : 0));
        }

        /// <summary>A second step presses the key on from where it is, without a jump.</summary>
        [Test]
        public void ASecondStepGoesOnFromThePresentDepth()
        {
            var sim = new KeyPressSim(KeyMap.KeySpace);
            sim.Press(7, Press, true);
            sim.Tick(0.225f);
            float before = sim.Depth(7);
            Assert.That(before, Is.EqualTo(0.035f).Within(0.001f));
            sim.Press(7, Press, true);
            Assert.That(sim.Depth(7), Is.EqualTo(before).Within(0.001f));
            sim.Tick(0.05f);
            Assert.That(sim.Depth(7), Is.EqualTo(Press).Within(0.001f));
        }

        /// <summary>A wave never takes the place of a step, and a full table names the key it lets go.</summary>
        [Test]
        public void AFullTableLetsTheOldestGoAndSaysSo()
        {
            var sim = new KeyPressSim(KeyMap.KeySpace);
            for (int i = 0; i < KeyPressSim.Capacity; i++)
            {
                Assert.That(sim.Press(i, Press, true), Is.EqualTo(-1));
                sim.Tick(0.001f);
            }

            sim.Ripple(500, Press, 0f);
            Assert.That(sim.Count, Is.EqualTo(KeyPressSim.Capacity));
            Assert.That(sim.Press(600, Press, true), Is.EqualTo(0));
            Assert.That(sim.Depth(0), Is.Zero);
        }

        /// <summary>What goes into the texture comes out again, for each kind of key.</summary>
        /// <param name="visual">Lasting look.</param>
        /// <param name="depth">Depth.</param>
        /// <param name="glow">Amber light.</param>
        [TestCase(KeyVisual.Idle, 0f, 0f)]
        [TestCase(KeyVisual.Idle, 0.07f, 1f)]
        [TestCase(KeyVisual.PathLight, 0.02f, 0f)]
        [TestCase(KeyVisual.Threat, 0.05f, 0.5f)]
        public void StateSurvivesTheTexture(KeyVisual visual, float depth, float glow)
        {
            var texels = new byte[KeyStatePacker.Bytes];
            KeyMap map = TestFloor.Map;
            for (int k = 0; k < map.CountOf(AreaId.Zone1); k++)
            {
                KeyState put = KeyStatePacker.Compose(map.LookOf(AreaId.Zone1, k), visual, 1f, depth, glow, 0.25f);
                KeyStatePacker.Write(texels, KeyMap.SlotOf(map.KeyOf(AreaId.Zone1, k)), put);
                KeyState got = KeyStatePacker.Read(texels, KeyMap.SlotOf(map.KeyOf(AreaId.Zone1, k)));
                Assert.That(got.Depth, Is.EqualTo(put.Depth).Within(0.0003f));
                Assert.That(got.Amber, Is.EqualTo(put.Amber).Within(0.01f));
                Assert.That(got.Coral, Is.EqualTo(put.Coral).Within(0.01f));
                Assert.That(got.Path, Is.EqualTo(put.Path).Within(0.01f));
                Assert.That(got.Rim, Is.EqualTo(put.Rim).Within(0.01f));
                Assert.That(got.Glyph, Is.EqualTo(put.Glyph));
                Assert.That(got.Ink, Is.EqualTo(put.Ink));
                Assert.That(got.Dwell, Is.EqualTo(put.Dwell).Within(0.01f));
            }
        }

        /// <summary>The same state twice changes nothing, so no upload follows.</summary>
        [Test]
        public void TheSameStateIsNoChange()
        {
            var texels = new byte[KeyStatePacker.Bytes];
            KeyState state = KeyStatePacker.Compose(TestFloor.Map.LookOf(AreaId.Hall, 0), KeyVisual.Idle, 0f, 0.05f, 1f, 0f);
            Assert.That(KeyStatePacker.Write(texels, 3, state), Is.True);
            Assert.That(KeyStatePacker.Write(texels, 3, state), Is.False);
        }

        /// <summary>
        /// A key of a road that falls away shakes, falls and comes back, and the texture tells the three apart: on its way back it is as far down
        /// as before, but has neither shake nor coral.
        /// </summary>
        /// <param name="shake">How strongly it shakes.</param>
        /// <param name="drop">How far it is down.</param>
        /// <param name="seen">The shake that the shader reads: a key that falls has all of it.</param>
        [TestCase(0.5f, 0f, 0.5f)]
        [TestCase(1f, 0f, 1f)]
        [TestCase(1f, 0.4f, 1f)]
        [TestCase(1f, 1f, 1f)]
        [TestCase(0f, 1f, 0f)]
        [TestCase(0f, 0.4f, 0f)]
        [TestCase(0f, 0f, 0f)]
        public void AKeyComesBackWithoutCoral(float shake, float drop, float seen)
        {
            KeyState state = KeyStatePacker.Compose(TestFloor.WholeMap.LookOf(AreaId.Zone7, 5), KeyVisual.Idle, 0f, 0f, 0f, 0f);
            state.Shake = shake;
            state.Drop = drop;
            var texels = new byte[KeyStatePacker.Bytes];
            KeyStatePacker.Write(texels, 7, state);
            KeyState read = KeyStatePacker.Read(texels, 7);
            Assert.That(read.Shake, Is.EqualTo(seen).Within(0.01f));
            Assert.That(read.Drop, Is.EqualTo(drop).Within(0.003f));
            Assert.That(read.Ink, Is.EqualTo(state.Ink));
            Assert.That(read.Glyph, Is.EqualTo(state.Glyph));
            Assert.That(read.Dwell, Is.Zero);
        }

        /// <summary>A danger wins over a guide and over the light of a step.</summary>
        [Test]
        public void ThreatWinsOverEverything()
        {
            KeyState state = KeyStatePacker.Compose(TestFloor.Map.LookOf(AreaId.Hall, 0), KeyVisual.Threat, 1f, 0f, 1f, 0f);
            Assert.That(state.Coral, Is.EqualTo(1f));
            Assert.That(state.Glyph, Is.EqualTo(KeyLook.Zigzag));
        }

        /// <summary>
        /// The light of the typed path never presses a key and never colours its top, and a step on it shows as every step does; as the amber
        /// fades the light comes back. On an arrow of the runway both share the shoulder: the stronger one is seen.
        /// </summary>
        /// <param name="milliseconds">Time after the step.</param>
        /// <param name="path">Light of the path that is left.</param>
        [TestCase(0, 0f)]
        [TestCase(150, 0f)]
        [TestCase(300, 0f)]
        [TestCase(350, 0.5f)]
        [TestCase(400, 1f)]
        public void AStepOnThePathShowsTheStep(int milliseconds, float path)
        {
            var sim = new KeyPressSim(KeyMap.KeySpace);
            sim.Press(0, Press, true);
            sim.Tick(milliseconds / 1000f);
            KeyMap map = TestFloor.Map;
            foreach (int key in new[] { map.Find(AreaId.Hall, 0f, 2f), map.Find(AreaId.Hall, 0f, 4f) })
            {
                map.TryResolve(key, out _, out int index);
                KeyLook look = map.LookOf(AreaId.Hall, index);
                KeyState plain = KeyStatePacker.Compose(look, KeyVisual.Idle, 0f, sim.Depth(0), sim.Glow(0), 0f);
                KeyState state = KeyStatePacker.Compose(look, KeyVisual.PathLight, 1f, sim.Depth(0), sim.Glow(0), 0f);
                Assert.That(state.Path, Is.EqualTo(path).Within(0.01f));
                Assert.That(state.Depth, Is.EqualTo(plain.Depth));
                Assert.That(state.Amber, Is.EqualTo(plain.Amber));
                Assert.That(state.Glyph, Is.EqualTo(plain.Glyph));
                Assert.That(state.Ink, Is.EqualTo(plain.Ink));
                var texels = new byte[KeyStatePacker.Bytes];
                KeyStatePacker.Write(texels, 5, state);
                KeyState shown = KeyStatePacker.Read(texels, 5);
                Assert.That(Math.Max(shown.Path, shown.Rim), Is.EqualTo(Math.Max(state.Path, state.Rim)).Within(0.01f));
            }
        }

        /// <summary>Letters stay readable: never below 65%.</summary>
        /// <param name="speed">Speed in m/s.</param>
        /// <param name="strength">Share of cream.</param>
        [TestCase(0f, 0.85f)]
        [TestCase(6f, 0.85f)]
        [TestCase(10.7f, 0.65f)]
        [TestCase(16f, 0.65f)]
        [TestCase(24f, 0.65f)]
        public void LettersStayReadable(float speed, float strength)
        {
            Assert.That(KeyLod.LetterStrength(speed), Is.EqualTo(strength).Within(0.002f));
        }
    }
}
