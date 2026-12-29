#if UNITY_EDITOR
using System.Collections;
using System.IO;
using GameFactory.GameKit.Playtest;
using NUnit.Framework;
using SpeedRunner.Playtest;
using UnityEditor;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The pictures of the milestone (UNITY_PLAN.md section 9.4), taken while the automatic player goes through its whole script. The
    /// same tour as Capture.Run, for a run of Unity that ends by itself. Measures outside the plan are written to the log: the owner
    /// decides about them with the pictures.
    /// </summary>
    public sealed class CaptureTourTests
    {
        private const string Pictures = "artifacts/speed-runner-unity/u2", Concepts = "docs/designs/speed-runner/concepts";
        private const int MostMilliseconds = 1400000;

        /// <summary>The tour ends without an error and leaves its pictures.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        [Timeout(MostMilliseconds)]
        public IEnumerator TheTourEndsAndLeavesItsPictures()
        {
            if (!StillCapture.HasDevice)
            {
                Assert.Ignore("NOT VERIFIED: no graphics device, run without -nographics");
            }

            string repository = PlaytestRecorder.FindRepositoryRoot();
            bool async = ShaderUtil.allowAsyncCompilation;

            // A shader that is still being compiled is drawn as a plain colour.
            ShaderUtil.allowAsyncCompilation = false;
            CaptureTour tour = CaptureTour.Play(Path.Combine(repository, Pictures), Path.Combine(repository, Concepts), Resize);
            while (!tour.Done)
            {
                yield return null;
            }

            ShaderUtil.allowAsyncCompilation = async;
            string fault = tour.Fault;
            int count = tour.Pictures.Count;
            int expected = tour.Expected;
            Debug.Log("[SpeedRunner] capture: " + count + " pictures, " + tour.Misses.Count + " measures outside the plan");
            Object.Destroy(tour.gameObject);
            Assert.That(fault, Is.Null.Or.Empty, "after " + count + " pictures");
            Assert.That(count, Is.EqualTo(expected),"pictures of a complete tour");
            foreach (string picture in tour.Pictures)
            {
                Assert.That(File.Exists(picture), Is.True, picture);
            }

            // Not a fault of the game: a person looks at these with the pictures.
            foreach (string miss in tour.Misses)
            {
                TestContext.WriteLine("outside the plan: " + miss);
            }
        }

        private static void Resize(int width, int height)
        {
            PlayModeWindow.SetCustomRenderingResolution((uint)width, (uint)height, "Speed Runner " + width + " x " + height);
        }
    }
}
#endif
