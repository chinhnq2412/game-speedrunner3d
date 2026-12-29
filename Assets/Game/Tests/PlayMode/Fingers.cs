using System;
using GameFactory.GameKit.Playtest;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// A touch screen for a test, in place of the stage's own hands: a finger goes the whole way that it goes on a phone. Let a few
    /// pictures and steps pass before the first touch.
    /// </summary>
    /// <remarks>An event of one picture is read in the next one.</remarks>
    public sealed class Fingers : IDisposable
    {
        /// <summary>Height of the canvas in which places are given.</summary>
        public const float Canvas = 1080f;

        private readonly GameViewInputRouting _routing;
        private readonly Touchscreen _screen;

        /// <summary>Gives the game a touch screen.</summary>
        /// <param name="stage">The stage, whose hands the game no longer feels.</param>
        public Fingers(WorldStage stage)
        {
            _routing = new GameViewInputRouting();
            _screen = InputSystem.AddDevice<Touchscreen>();
            _screen.MakeCurrent();
            stage.Hub.SetOverride(stage.Services.Resolve<GameInput>());
        }

        /// <summary>Finds the middle of a control.</summary>
        /// <param name="part">Its path in the HUD.</param>
        /// <returns>The place on the canvas, from the top left corner.</returns>
        public static Vector2 Centre(string part)
        {
            return UiProbe.PlaceOf(UiProbe.Find(UiProbe.Hud + "/" + part)).center;
        }

        /// <summary>Does something with a finger.</summary>
        /// <param name="id">Number of the finger, from 1. A new touch takes a new number.</param>
        /// <param name="phase">What it does.</param>
        /// <param name="at">Where, on the canvas from the top left corner.</param>
        public void Touch(int id, TouchPhase phase, Vector2 at)
        {
            float scale = Screen.height / Canvas;
            InputSystem.QueueStateEvent(_screen, new TouchState
            {
                touchId = id,
                phase = phase,
                position = new Vector2(at.x * scale, Screen.height - at.y * scale),
                pressure = phase == TouchPhase.Ended ? 0f : 1f
            });
        }

        /// <summary>Takes the touch screen away.</summary>
        public void Dispose()
        {
            if (_screen.added)
            {
                InputSystem.RemoveDevice(_screen);
            }

            _routing.Dispose();
        }
    }
}
