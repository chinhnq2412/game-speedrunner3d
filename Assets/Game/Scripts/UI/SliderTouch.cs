using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The place of a slider that a finger meets. The value jumps to the finger at once and follows it until it lifts, also beyond the ends
    /// of the slider.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class SliderTouch : MonoBehaviour, IInitializePotentialDragHandler, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        private RectTransform _place;
        private float _inset;
        private Action<float> _moved;
        private Action _pressed;
        private float _guard;
        private int _finger;

        /// <summary>True while a finger is on the slider.</summary>
        public bool Held { get; private set; }

        /// <summary>Connects the slider.</summary>
        /// <param name="inset">From the edge of the place to the end of the way of the knob.</param>
        /// <param name="moved">Called with the share of the way, 0 to 1.</param>
        /// <param name="pressed">Called when a finger lands or lifts.</param>
        public void Configure(float inset, Action<float> moved, Action pressed)
        {
            _place = (RectTransform)transform;
            _inset = inset;
            _moved = moved;
            _pressed = pressed;
        }

        /// <summary>Ignores fingers that land within the next seconds of <see cref="UiClock"/>.</summary>
        /// <param name="seconds">How long.</param>
        public void Guard(float seconds)
        {
            _guard = seconds;
        }

        /// <inheritdoc/>
        public void OnInitializePotentialDrag(PointerEventData eventData)
        {
            // Without it the first 10 pixels of a drag are lost, and a small change cannot be made.
            eventData.useDragThreshold = false;
        }

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData eventData)
        {
            if (Held || _guard > 0f)
            {
                return;
            }

            _finger = eventData.pointerId;
            Hold(true);
            Follow(eventData);
        }

        /// <inheritdoc/>
        public void OnDrag(PointerEventData eventData)
        {
            if (Held && eventData.pointerId == _finger)
            {
                Follow(eventData);
            }
        }

        /// <inheritdoc/>
        public void OnPointerUp(PointerEventData eventData)
        {
            if (eventData.pointerId == _finger)
            {
                Hold(false);
            }
        }

        private void Follow(PointerEventData eventData)
        {
            if (RectTransformUtility.ScreenPointToLocalPointInRectangle(_place, eventData.position, eventData.pressEventCamera, out Vector2 at))
            {
                Rect place = _place.rect;
                _moved(Mathf.InverseLerp(place.xMin + _inset, place.xMax - _inset, at.x));
            }
        }

        private void Hold(bool held)
        {
            if (Held != held)
            {
                Held = held;
                _pressed();
            }
        }

        private void OnDisable()
        {
            Hold(false);
        }

        private void Update()
        {
            _guard -= _guard > 0f ? UiClock.Dt : 0f;
        }
    }
}
