using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A button for a finger: it goes down at once, answers when the finger leaves it on the button, and can ignore taps for a
    /// moment after its panel opened.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class UiButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerClickHandler
    {
        private const float PressedScale = 0.97f;
        private const float PressedDrop = 4f;

        private RectTransform _face;
        private ShapeGraphic _plate;
        private UiContext _ui;
        private Action _clicked;
        private Vector2 _rest;
        private float _guard;
        private float _depth;
        private bool _held;
        private bool _landed;

        /// <summary>False: the button looks as its owner draws it and does nothing.</summary>
        public bool Interactable { get; set; } = true;

        /// <summary>True while a finger holds it down. The plate reads it to pull its ink edge in.</summary>
        public bool Pressed => _held && Interactable;

        /// <summary>Connects the button.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="face">What moves when it is pressed; a child of this object.</param>
        /// <param name="plate">What is drawn again when it is pressed, or null.</param>
        /// <param name="clicked">What it does.</param>
        public void Configure(UiContext ui, RectTransform face, ShapeGraphic plate, Action clicked)
        {
            _ui = ui;
            _face = face;
            _plate = plate;
            _clicked = clicked;
            _rest = face.anchoredPosition;
        }

        /// <summary>Tells the button that its face was moved by the layout.</summary>
        public void FaceMoved()
        {
            _rest = _face.anchoredPosition;
        }

        /// <summary>
        /// Ignores taps for some seconds of <see cref="UiClock"/>, by which its panel comes in too. A finger that is on the button already, or
        /// lands on it in this time, does not count either, however late it leaves: it was meant for what stood there before.
        /// </summary>
        public void Guard(float seconds)
        {
            _guard = seconds;
            _landed = false;
        }

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData eventData)
        {
            _landed = Interactable && _guard <= 0f;
            Hold(_landed);
        }

        /// <inheritdoc/>
        public void OnPointerUp(PointerEventData eventData)
        {
            Hold(false);
        }

        /// <inheritdoc/>
        public void OnPointerClick(PointerEventData eventData)
        {
            bool landed = _landed;
            _landed = false;
            if (landed && Interactable && _guard <= 0f)
            {
                _ui.Tap();
                _clicked?.Invoke();
            }
        }

        private void Hold(bool held)
        {
            if (_held != held)
            {
                _held = held;
                if (_plate != null)
                {
                    _plate.Redraw();
                }
            }
        }

        private void OnDisable()
        {
            _landed = false;
            Hold(false);
            _depth = 0f;
            Apply();
        }

        private void Update()
        {
            _guard -= _guard > 0f ? UiClock.Dt : 0f;
            float target = Pressed && !_ui.LessMotion ? 1f : 0f;
            if (_depth != target)
            {
                _depth = Mathf.MoveTowards(_depth, target, UiClock.Dt / UiTokens.TapSeconds);
                Apply();
            }
        }

        private void Apply()
        {
            if (_face != null)
            {
                _face.anchoredPosition = _rest + new Vector2(0f, -PressedDrop * _depth);
                _face.localScale = Vector3.one * Mathf.Lerp(1f, PressedScale, _depth);
            }
        }
    }
}
