using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using Unity.Profiling;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Measures the pictures of a phone and does what <see cref="PictureRules"/> decides: it draws the world with fewer pixels while the phone is
    /// too slow, and asks a fast one for all pictures of its screen. The interface keeps every pixel. Only a phone has one, never the Editor.
    /// </summary>
    /// <remarks>
    /// The number of pixels belongs to the pipeline asset. A player holds that in memory only, and it gets its own value back at the end, so
    /// that no file of the project changes when a test lets this run in the Editor.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class PictureKeeper : MonoBehaviour
    {
        /// <summary>Names of the engine for the times of the graphics chip and of the two threads, in <see cref="ProfilerCategory.Render"/>.</summary>
        public const string ChipTime = "GPU Frame Time", MainTime = "CPU Main Thread Frame Time", RenderTime = "CPU Render Thread Frame Time";

        private const float ScreenEvery = 1f;
        private const double MsPerNs = 1e-6;

        private PictureRules _rules;
        private RunSession _session;
        private IGameUi _interface;
        private UniversalRenderPipelineAsset _pipeline;
        private ProfilerRecorder _chip;
        private ProfilerRecorder _main;
        private ProfilerRecorder _render;
        private float _usualScale;
        private int _usualRate;
        private float _sinceScreen;

        /// <summary>Gets or sets whether everything stays as it is now. For tools that try things out on a phone.</summary>
        public static bool Holds { get; set; }

        /// <summary>Gets the share of the width and height of the screen in which the world is drawn.</summary>
        public float Scale => _pipeline != null ? _pipeline.renderScale : 1f;

        /// <summary>Gets that share as the project has chosen it, for a phone that is fast enough.</summary>
        public float UsualScale => _usualScale;

        /// <summary>Starts to watch.</summary>
        /// <param name="session">Tells what is played.</param>
        /// <param name="gameUi">Tells whether a screen hides the world.</param>
        /// <param name="rules">The rules, with the present state of the picture.</param>
        public void Connect(RunSession session, IGameUi gameUi, PictureRules rules)
        {
            _session = session != null ? session : throw new ArgumentNullException(nameof(session));
            _interface = gameUi ?? throw new ArgumentNullException(nameof(gameUi));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _pipeline = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            _usualScale = Scale;
            _usualRate = Application.targetFrameRate;
            _rules.SetScreen(Screen.currentResolution.refreshRateRatio.value);

            // On OpenGL ES the chip is slowed down by being timed; the rules do without its time then.
            if (SystemInfo.graphicsDeviceType != GraphicsDeviceType.OpenGLES3)
            {
                _chip = ProfilerRecorder.StartNew(ProfilerCategory.Render, ChipTime);
            }

            _main = ProfilerRecorder.StartNew(ProfilerCategory.Render, MainTime);
            _render = ProfilerRecorder.StartNew(ProfilerCategory.Render, RenderTime);
        }

        /// <summary>Gives the pipeline and the engine what the rules have decided.</summary>
        public void Apply()
        {
            if (_pipeline != null)
            {
                _pipeline.renderScale = _usualScale * _rules.Fineness;
            }

            Application.targetFrameRate = _rules.Rate;
        }

        private void Update()
        {
            if (_rules == null || Holds)
            {
                return;
            }

            float seconds = Time.unscaledDeltaTime;
            _sinceScreen += seconds;
            int rate = _rules.Rate;
            if (_sinceScreen >= ScreenEvery)
            {
                _sinceScreen = 0f;
                _rules.SetScreen(Screen.currentResolution.refreshRateRatio.value);
            }

            RunPhase phase = _session.Phase;
            bool shown = phase != RunPhase.Loading && phase != RunPhase.Home && phase != RunPhase.Paused && !_interface.CoversWorld;
            bool quiet = phase == RunPhase.Hall || phase == RunPhase.Plaza || phase == RunPhase.Result;
            if (_rules.Look(seconds, Ms(_chip), Mathf.Max(Ms(_main), Ms(_render)), shown, quiet) || rate != _rules.Rate)
            {
                Apply();
            }
        }

        private void OnDestroy()
        {
            _chip.Dispose();
            _main.Dispose();
            _render.Dispose();
            if (_rules == null)
            {
                return;
            }

            Application.targetFrameRate = _usualRate;
            if (_pipeline != null)
            {
                _pipeline.renderScale = _usualScale;
            }
        }

        private static float Ms(ProfilerRecorder time)
        {
            return time.Valid ? (float)(time.LastValue * MsPerNs) : 0f;
        }
    }
}
