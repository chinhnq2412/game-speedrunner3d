using System;
using UnityEngine;
using UnityEngine.EventSystems;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Notices a short tap on an area that also belongs to the stick (UI_DESIGN.md section 4): released within 300 ms and moved
    /// less than 24 px. The game gets the same finger, so the area never blocks steering.
    /// </summary>
    [DisallowMultipleComponent]
    internal sealed class TapArea : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        private const float LongestTap = 0.3f;
        private const float LargestMove = 24f;

        private Action _tapped;
        private float _downAt;

        /// <summary>Sets what a tap does.</summary>
        public void Configure(Action tapped)
        {
            _tapped = tapped;
        }

        /// <inheritdoc/>
        public void OnPointerDown(PointerEventData eventData)
        {
            _downAt = Time.unscaledTime;
        }

        /// <inheritdoc/>
        public void OnPointerUp(PointerEventData eventData)
        {
            float move = (eventData.position - eventData.pressPosition).magnitude * HudLayout.Height / Mathf.Max(1, Screen.height);
            if (Time.unscaledTime - _downAt <= LongestTap && move < LargestMove)
            {
                _tapped?.Invoke();
            }
        }
    }
}
