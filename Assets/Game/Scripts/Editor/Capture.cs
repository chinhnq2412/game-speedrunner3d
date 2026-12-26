using System;
using System.IO;
using System.Linq;
using GameFactory.GameKit.Playtest;
using SpeedRunner.Playtest;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Takes the pictures of the build (UNITY_PLAN.md section 9.4): opens World.unity, enters Play Mode, lets
    /// <see cref="CaptureTour"/> do its work, and ends a batch run with code 0 or 2.
    /// </summary>
    /// <remarks>
    /// Entering Play Mode loads all code again, so this class wakes up twice: it remembers in SessionState that a tour is due. The step
    /// needs a graphics device and must not be started with -quit, because Play Mode begins only after the method has returned. The
    /// same tour can be started as the PlayMode test CaptureTourTests.
    /// </remarks>
    [InitializeOnLoad]
    public static class Capture
    {
        /// <summary>Folder of the pictures, from the root of the repository.</summary>
        public const string Folder = "artifacts/speed-runner-unity/u2";

        /// <summary>Folder of the concept pictures, from the root of the repository. They are only read.</summary>
        public const string ConceptFolder = "docs/designs/speed-runner/concepts";

        private const string DueKey = "SpeedRunner.Capture.Due", SinceKey = "SpeedRunner.Capture.Since";
        private const string StepName = "Capture.Run";
        private const float MostSeconds = 1400f, EnterSeconds = 180f;

        private static CaptureTour _tour;

        static Capture()
        {
            if (SessionState.GetBool(DueKey, false))
            {
                EditorApplication.update += Watch;
            }
        }

        /// <summary>Starts the tour. The result comes later: "[SpeedRunner] Capture.Run: done" or "FAILED". Editor main thread only.</summary>
        public static void Run()
        {
            ArtFiles.Run("Capture.Start", Begin);
        }

        /// <summary>Gives the full path of a folder of the repository.</summary>
        /// <param name="folder">Path from the root of the repository.</param>
        /// <returns>The full path.</returns>
        internal static string FromRepository(string folder)
        {
            return Path.Combine(PlaytestRecorder.FindRepositoryRoot(), folder);
        }

        private static void Begin()
        {
            if (!StillCapture.HasDevice)
            {
                throw new InvalidOperationException("pictures need a graphics device: run without -nographics");
            }

            if (Application.isBatchMode && Environment.GetCommandLineArgs().Contains("-quit"))
            {
                throw new InvalidOperationException("-quit ends the Editor before Play Mode begins: run without it, or run the PlayMode test CaptureTourTests");
            }

            EditorSceneManager.OpenScene(ProjectSetup.WorldScenePath, OpenSceneMode.Single);
            SessionState.SetBool(DueKey, true);
            SessionState.SetFloat(SinceKey, (float)EditorApplication.timeSinceStartup);
            EditorApplication.update += Watch;
            EditorApplication.EnterPlaymode();
        }

        private static void Watch()
        {
            float waited = (float)EditorApplication.timeSinceStartup - SessionState.GetFloat(SinceKey, 0f);
            if (!EditorApplication.isPlaying)
            {
                if (waited > EnterSeconds)
                {
                    Finish("Play Mode did not begin within " + EnterSeconds + " s");
                }

                return;
            }

            if (_tour == null)
            {
                // A shader that is still being compiled is drawn as a plain colour.
                ShaderUtil.allowAsyncCompilation = false;
                _tour = CaptureTour.Play(FromRepository(Folder), FromRepository(ConceptFolder), Resize);
            }
            else if (_tour.Done)
            {
                foreach (string miss in _tour.Misses)
                {
                    Debug.LogWarning("[SpeedRunner] capture, outside the plan: " + miss);
                }

                Debug.Log("[SpeedRunner] capture: " + _tour.Pictures.Count + " pictures in " + Folder + ", " + _tour.Misses.Count + " measures outside the plan");
                Finish(_tour.Fault);
            }
            else if (waited > MostSeconds)
            {
                Finish("the tour did not end within " + MostSeconds + " s; " + _tour.Pictures.Count + " pictures are there");
            }
        }

        /// <summary>Sets the size of the game view, so that the interface fits the pictures.</summary>
        /// <param name="width">Width in pixels.</param>
        /// <param name="height">Height in pixels.</param>
        internal static void Resize(int width, int height)
        {
            try
            {
                PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Speed Runner " + width + " x " + height);
            }
            catch (Exception error)
            {
                // The tour sees that the screen has another shape and says so for each picture.
                Debug.LogWarning("[SpeedRunner] the game view keeps its size: " + error.Message);
            }
        }

        private static void Finish(string fault)
        {
            SessionState.EraseBool(DueKey);
            EditorApplication.update -= Watch;
            ShaderUtil.allowAsyncCompilation = true;
            if (fault == null)
            {
                Debug.Log("[SpeedRunner] " + StepName + ": done");
            }
            else
            {
                Debug.LogError("[SpeedRunner] " + StepName + ": FAILED " + fault);
            }

            if (Application.isBatchMode)
            {
                EditorApplication.Exit(fault == null ? 0 : 2);
            }
            else if (EditorApplication.isPlaying)
            {
                EditorApplication.ExitPlaymode();
            }
        }
    }
}
