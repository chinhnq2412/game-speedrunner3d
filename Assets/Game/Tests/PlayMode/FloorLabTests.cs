#if UNITY_EDITOR
using System.Collections;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Gameplay;
using SpeedRunner.Keys;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>The scene FloorLab in Play Mode: it runs without an error, keys go down under the foot and snow flies.</summary>
    public sealed class FloorLabTests
    {
        private const string ScenePath = "Assets/Game/Scenes/FloorLab.unity";
        private FloorLab _lab;

        /// <summary>Loads the scene and waits for its first frame.</summary>
        /// <returns>The coroutine.</returns>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _lab = Object.FindFirstObjectByType<FloorLab>();
        }

        /// <summary>
        /// Two seconds at each speed: three steps a second. At every step the feet throw at least 16 new pieces of snow, not counting the
        /// flakes that always fall, and the key under the foot goes down 7 cm within 0.1 s and comes back up.
        /// </summary>
        /// <param name="level">Level of the runners.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator StepsPressKeysAndThrowSnow([Values(FloorLab.SlowLevel, FloorLab.MiddleLevel, FloorLab.FastLevel)] int level)
        {
            _lab.enabled = false;
            _lab.Begin(AreaId.Zone2, 4f, 0f, level, new Vector2(2.7f, 4.8f));
            float speed = SpeedRunner.Domain.SpeedLadder.TopSpeed(level);
            int steps = 0;
            float down = 0f;
            for (int i = 0; i < 120; i++)
            {
                int before = _lab.Steps;
                int inAir = _lab.Snow.Source.Kick.Count;
                _lab.Advance();
                if (_lab.Steps > before)
                {
                    steps++;
                    Assert.That(_lab.LastKey, Is.GreaterThanOrEqualTo(0), "a key under step " + _lab.Steps);
                    Assert.That(_lab.Snow.Source.Kick.Count - inAir, Is.GreaterThanOrEqualTo(16), "new pieces of snow at step " + _lab.Steps);
                    down = 0f;
                }

                _lab.Present(FloorLab.Dt);
                if (_lab.Steps > 0)
                {
                    float depth = DepthOf(_lab.LastKey);
                    down = Mathf.Max(down, depth);
                    if (_lab.TicksSinceStep == 6)
                    {
                        Assert.That(down, Is.EqualTo(0.07f).Within(0.004f), "the key 0.1 s after step " + _lab.Steps);
                    }
                    else if (_lab.TicksSinceStep == 19)
                    {
                        Assert.That(depth, Is.LessThan(0.005f), "the key 0.32 s after step " + _lab.Steps);
                    }
                }

                if (i % 10 == 0)
                {
                    yield return null;
                }
            }

            RunnerState tavi = _lab.Tavi;
            Assert.That(new Vector2(tavi.Velocity.X, tavi.Velocity.Z).magnitude, Is.EqualTo(speed).Within(0.05f));
            Assert.That(steps, Is.EqualTo(6).Within(1));
            LogAssert.NoUnexpectedReceived();
        }

        /// <summary>The flat colliders lie where the ground of the game is: islands, yard, ramp and plazas.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator CollidersLieUnderTheGround()
        {
            yield return new WaitForFixedUpdate();
            int points = 0;
            for (float z = -16f; z < 545f; z += 0.93f)
            {
                for (float x = -11.7f; x < 12f; x += 2.6f)
                {
                    if (!_lab.Course.TryGround(x, z, out GroundHit ground))
                    {
                        continue;
                    }

                    bool hit = Physics.Raycast(new Vector3(x, ground.Y + 3f, z), Vector3.down, out RaycastHit found, 6f);
                    Assert.That(hit, Is.True, "a collider at " + x + ", " + z + " in " + ground.Area);
                    Assert.That(found.point.y, Is.EqualTo(ground.Y).Within(0.02f), "its height at " + x + ", " + z + " in " + ground.Area);
                    points++;
                }
            }

            Assert.That(points, Is.GreaterThan(3000));
        }

        // Depth in metres that the shader reads for a key.
        private float DepthOf(int key)
        {
            Texture2D states = _lab.Floor.StateTexture(KeyMap.GroupOf(key));
            return KeyStatePacker.Read(states.GetRawTextureData(), KeyMap.SlotOf(key)).Depth;
        }
    }
}
#endif
