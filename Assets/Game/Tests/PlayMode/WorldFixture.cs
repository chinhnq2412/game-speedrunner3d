using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Keys;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Loads World.unity with a new saved game in a folder of its own before each test and takes it over, so that a test makes every
    /// fixed step itself and gets the same result on a slow and on a fast computer.
    /// </summary>
    public abstract class WorldFixture
    {
        /// <summary>Length of a fixed step in seconds.</summary>
        protected const float Dt = WorldStage.Dt;

        private const string Folder = "SpeedRunner.Tests";
        private const int DeleteTries = 120;
        private int _captureRate;

        /// <summary>Gets the scene, moved by hand.</summary>
        protected WorldStage Stage { get; private set; }

        /// <summary>Gets the session of the scene.</summary>
        protected RunSession Session => Stage.Session;

        /// <summary>Gets the saved game as everybody sees it.</summary>
        protected ProgressData Saved => Session.Progress.Current;

        /// <summary>Gets the folder of this test's saved game.</summary>
        protected string SaveFolder { get; private set; }

        /// <summary>Loads the scene.</summary>
        /// <returns>The coroutine.</returns>
        [UnitySetUp]
        public IEnumerator LoadWorld()
        {
            _captureRate = Time.captureFramerate;
            Time.captureFramerate = 60;
            SaveFolder = Path.Combine(Application.temporaryCachePath, Folder, Guid.NewGuid().ToString("N"));
            IEnumerator open = Open();
            while (open.MoveNext())
            {
                yield return open.Current;
            }
        }

        /// <summary>Gives the game back, leaves the scene and removes the saved game of the test.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTearDown]
        public IEnumerator LeaveWorld()
        {
            Stage?.Dispose();
            Stage = null;
            Time.captureFramerate = _captureRate;
            Scene world = SceneManager.GetActiveScene();
            if (world.path == WorldStage.ScenePath)
            {
                SceneManager.SetActiveScene(SceneManager.CreateScene("After " + Guid.NewGuid().ToString("N")));
                AsyncOperation unload = SceneManager.UnloadSceneAsync(world);
                while (unload != null && !unload.isDone)
                {
                    yield return null;
                }
            }

            GameModule.SaveFolder = null;

            // A write that has begun when the game is left still ends, on a worker: the folder can only go after it.
            for (int i = 0; i < DeleteTries && !Deleted(SaveFolder, i == DeleteTries - 1); i++)
            {
                yield return null;
            }
        }

        private static bool Deleted(string folder, bool last)
        {
            try
            {
                if (Directory.Exists(folder))
                {
                    Directory.Delete(folder, true);
                }

                return true;
            }
            catch (IOException) when (!last)
            {
                return false;
            }
        }

        /// <summary>Loads the scene once more with the same saved game.</summary>
        /// <returns>The coroutine. Move it to its end, one item a frame.</returns>
        protected IEnumerator Open()
        {
            Stage?.Dispose();
            Stage = null;
            return WorldStage.Load(SaveFolder, (services, session) => Stage = WorldStage.TakeOver(services, session));
        }

        /// <summary>Goes to a place in the yard behind the lines and stands there.</summary>
        /// <param name="m">Along the yard.</param>
        /// <param name="u">Across, plus on the left.</param>
        protected void StandInYard(float m, float u = 0f)
        {
            Stage.Enter(AreaId.Zone2, m, u);
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Zone), "Tavi is in the run");
        }

        /// <summary>Reads what the shader gets: how deep a key is.</summary>
        /// <param name="key">Number of the key.</param>
        /// <returns>Metres.</returns>
        protected float DepthOf(int key)
        {
            return StateOf(key).Depth;
        }

        /// <summary>Reads what the shader gets of a key.</summary>
        /// <param name="key">Number of the key.</param>
        /// <returns>Depth and colours.</returns>
        protected KeyState StateOf(int key)
        {
            Texture2D states = Stage.Floor.StateTexture(KeyMap.GroupOf(key));
            return KeyStatePacker.Read(states.GetRawTextureData(), KeyMap.SlotOf(key));
        }

        /// <summary>Distance of two points on the map.</summary>
        /// <param name="a">One point.</param>
        /// <param name="b">The other.</param>
        /// <returns>Metres.</returns>
        protected static float Flat(V3 a, V3 b)
        {
            return Mathf.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));
        }

        /// <summary>
        /// Gives the screen a size, because the interface is laid out for the screen. Where the Editor keeps another shape the test ends
        /// as not verified.
        /// </summary>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        /// <returns>The coroutine. Move it to its end, one item a frame.</returns>
        protected static IEnumerator Resize(int width, int height)
        {
#if UNITY_EDITOR
            try
            {
                UnityEditor.PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Speed Runner " + width + " x " + height);
            }
            catch (Exception error)
            {
                TestContext.WriteLine("the game view keeps its size: " + error.Message);
            }
#endif
            for (int i = 0; i < 12 && !(i > 1 && StillCapture.ScreenFits(width, height)); i++)
            {
                yield return null;
            }

            if (!StillCapture.ScreenFits(width, height))
            {
                Assert.Ignore("NOT VERIFIED: the screen is " + Screen.width + " x " + Screen.height + " and not " + width + " x " + height);
            }
        }

        /// <summary>Shows pictures of the standing game until the interface has counted some seconds. It uses the clock of the engine.</summary>
        /// <param name="seconds">Seconds of the interface.</param>
        /// <returns>The coroutine. Move it to its end, one item a frame.</returns>
        protected IEnumerator Settle(float seconds)
        {
            float until = Stage.InterfaceSeconds + seconds;
            while (Stage.InterfaceSeconds < until)
            {
                yield return null;
                Stage.Draw();
            }
        }

        /// <summary>Makes one coroutine of a script that waits for others, because a test cannot do that itself.</summary>
        /// <param name="script">The script; what it yields may be a coroutine again.</param>
        /// <returns>The coroutine for the test.</returns>
        protected static IEnumerator Through(IEnumerator script)
        {
            var open = new Stack<IEnumerator>();
            open.Push(script);
            while (open.Count > 0)
            {
                if (!open.Peek().MoveNext())
                {
                    open.Pop();
                }
                else if (open.Peek().Current is IEnumerator inner)
                {
                    open.Push(inner);
                }
                else
                {
                    yield return open.Peek().Current;
                }
            }
        }

        /// <summary>Puts Tavi on the Bank key of the first plaza until he has the prize. The panel comes 0.7 s later.</summary>
        protected void Bank()
        {
            BankData bank = Session.Course.Data(AreaId.Plaza1).bank;
            Stage.Enter(AreaId.Plaza1, bank.m, bank.u);
            Assert.That(Stage.RunUntil(() => Session.Phase == RunPhase.Result, 2f), Is.GreaterThan(0f), "he banks");
        }

        /// <summary>Ends a test that needs a picture where there is no graphics device. It then counts as not verified, not as passed.</summary>
        protected static void NeedPictures()
        {
            if (!StillCapture.HasDevice)
            {
                Assert.Ignore("NOT VERIFIED: no graphics device, run without -nographics");
            }
        }
    }
}
