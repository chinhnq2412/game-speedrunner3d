using System;
using GameFactory.GameKit.Domain;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.InputSystem.Utilities;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Fingers, keys and controller of this game, as the one source of the kit's input hub. A finger belongs to what it lands on and
    /// stays with it until it lifts: first a button of the interface, then the stick, the jump button, and last the camera. The kit's
    /// own touch source does not know the buttons of the interface, so it is not used.
    /// </summary>
    /// <remarks>
    /// Fingers are followed by touch id from one poll to the next, as in the kit, so a tap between two polls still counts.
    /// Create and dispose on the main thread.
    /// </remarks>
    public sealed class GameInput : IInputSource, IDisposable
    {
        private const int NoFinger = int.MinValue;

        private readonly TouchControls _controls;
        private readonly InputNumbers _numbers;
        private readonly LookNumbers _look;
        private readonly IGameUi _interface;
        private readonly ActionsInputSource _keys;
        private readonly ThumbControls _thumbs;
        private readonly Func<ProgressData> _settings;
        private Touchscreen _screen;
        private int[] _ids = Array.Empty<int>();
        private bool[] _down = Array.Empty<bool>();
        private int _viewFinger = NoFinger;
        private Vector2 _viewAt;
        private Vector2 _turned;

        /// <summary>Creates the source.</summary>
        /// <param name="controls">Stick and jump button; the interface draws the same instance.</param>
        /// <param name="numbers">
        /// Sizes of the controls, borrowed: the ones that <paramref name="controls"/> reads. With settings they are changed for large buttons,
        /// so give a copy of the project's numbers (<see cref="ThumbControls.Copy"/>) to both.
        /// </param>
        /// <param name="look">Degrees of a drag, borrowed.</param>
        /// <param name="actions">Keys and controller, or null.</param>
        /// <param name="gameUi">Owner of the buttons.</param>
        /// <param name="settings">Gives the settings, for Button size and Jump side; null keeps the normal controls.</param>
        public GameInput(TouchControls controls, InputNumbers numbers, LookNumbers look, InputActionAsset actions, IGameUi gameUi,
            Func<ProgressData> settings = null)
        {
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
            _look = look ?? throw new ArgumentNullException(nameof(look));
            _interface = gameUi ?? throw new ArgumentNullException(nameof(gameUi));
            _keys = new ActionsInputSource(actions, look);
            _thumbs = new ThumbControls(controls, numbers);
            _settings = settings;
        }

        /// <summary>Gets whether a finger turns the camera.</summary>
        public bool ViewTurns => _viewFinger != NoFinger;

        /// <inheritdoc/>
        public Vector2 Move
        {
            get
            {
                var touch = new Vector2(_thumbs.MoveX, _thumbs.MoveY);
                Vector2 keys = _keys.Move;
                return touch.sqrMagnitude >= keys.sqrMagnitude ? touch : keys;
            }
        }

        /// <inheritdoc/>
        public bool JumpHeld => _controls.JumpHeld || _keys.JumpHeld;

        /// <inheritdoc/>
        public void Poll(bool active)
        {
            _keys.Poll(active);
            Touchscreen screen = Touchscreen.current;
            if (screen != _screen)
            {
                Follow(screen);
            }

            // The zones are measured inside the safe area, in pixels of a canvas that is 1080 high.
            Rect safe = Screen.safeArea;
            float scale = TouchInputSource.ReferenceScale(_numbers);
            _controls.SetSafeAreaSize(safe.width * scale, safe.height * scale);
            FollowSettings();
            if (screen == null)
            {
                return;
            }

            if (!active)
            {
                ReleaseAll();
            }

            ReadOnlyArray<TouchControl> touches = screen.touches;
            for (int i = 0; i < _ids.Length && i < touches.Count; i++)
            {
                Read(i, touches[i], active);
            }
        }

        /// <inheritdoc/>
        public void BeforeStep(int step)
        {
        }

        /// <inheritdoc/>
        public bool ConsumeJumpPressed()
        {
            bool touch = _controls.ConsumeJumpPressed();
            bool keys = _keys.ConsumeJumpPressed();
            return touch || keys;
        }

        /// <inheritdoc/>
        public bool ConsumePausePressed()
        {
            return _keys.ConsumePausePressed();
        }

        /// <inheritdoc/>
        public Vector2 ConsumeLook()
        {
            Vector2 turned = _turned + _keys.ConsumeLook();
            _turned = Vector2.zero;
            return turned;
        }

        /// <inheritdoc/>
        public void Drop()
        {
            ReleaseAll();
            _keys.Drop();
        }

        /// <summary>Gives the actions of keys and controller back.</summary>
        public void Dispose()
        {
            _keys.Dispose();
        }

        // The interface draws the controls by the same two settings; a finger that is down while they move has to land again.
        private void FollowSettings()
        {
            ProgressData settings = _settings?.Invoke();
            if (settings != null && _thumbs.Follow(settings.buttonSize > 0, settings.jumpSide > 0))
            {
                ReleaseAll();
            }
        }

        // Another device: nothing that was followed exists on it. A touch that ended before it was first read is no tap.
        private void Follow(Touchscreen screen)
        {
            _screen = screen;
            ReleaseAll();
            int count = screen != null ? screen.touches.Count : 0;
            if (_ids.Length != count)
            {
                _ids = new int[count];
                _down = new bool[count];
            }

            for (int i = 0; i < count; i++)
            {
                TouchControl touch = screen.touches[i];
                _ids[i] = HasEnded(touch.phase.ReadValue()) ? touch.touchId.ReadValue() : 0;
                _down[i] = false;
            }
        }

        private void Read(int slot, TouchControl touch, bool active)
        {
            TouchPhase phase = touch.phase.ReadValue();
            int id = touch.touchId.ReadValue();
            bool down = phase == TouchPhase.Began || phase == TouchPhase.Moved || phase == TouchPhase.Stationary;
            if (!active)
            {
                // Remembered, so that this finger stays without effect until it lands again.
                _ids[slot] = id;
                _down[slot] = down;
                return;
            }

            if (down && _down[slot] && _ids[slot] == id)
            {
                Moved(id, touch.position.ReadValue());
                return;
            }

            if (_down[slot])
            {
                Ended(_ids[slot]);
                _down[slot] = false;
            }

            if (down)
            {
                Began(id, touch.position.ReadValue());
                _down[slot] = true;
                _ids[slot] = id;
            }
            else if (HasEnded(phase) && id != 0 && id != _ids[slot])
            {
                // It landed and lifted between two polls: one whole tap.
                Began(id, touch.position.ReadValue());
                Ended(id);
                _ids[slot] = id;
            }
        }

        private void Began(int finger, Vector2 screen)
        {
            if (_interface.OwnsTouch(screen.x, screen.y))
            {
                return;
            }

            Vector2 at = TouchInputSource.ScreenToReference(_numbers, screen);
            TouchZone zone = _thumbs.Began(finger, at.x, at.y);
            bool inside = at.x >= 0f && at.y >= 0f && at.x <= _controls.Width && at.y <= _controls.Height;
            if (zone == TouchZone.None && inside && _viewFinger == NoFinger)
            {
                _viewFinger = finger;
                _viewAt = at;
            }
        }

        private void Moved(int finger, Vector2 screen)
        {
            Vector2 at = TouchInputSource.ScreenToReference(_numbers, screen);
            _thumbs.Moved(finger, at.x, at.y);
            if (finger == _viewFinger)
            {
                _turned += (at - _viewAt) * _look.DegreesPerReferencePixel;
                _viewAt = at;
            }
        }

        private void Ended(int finger)
        {
            _controls.TouchEnded(finger);
            if (finger == _viewFinger)
            {
                _viewFinger = NoFinger;
            }
        }

        private void ReleaseAll()
        {
            _controls.DropAll();
            _viewFinger = NoFinger;
            _turned = Vector2.zero;
        }

        private static bool HasEnded(TouchPhase phase)
        {
            return phase == TouchPhase.Ended || phase == TouchPhase.Canceled;
        }
    }
}
