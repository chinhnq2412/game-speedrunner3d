using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>Lets a label or a group of the HUD come and go softly. An object that is fully faded is switched off.</summary>
    internal sealed class Fader
    {
        private readonly GameObject _item;
        private readonly CanvasGroup _group;

        public Fader(RectTransform item)
        {
            _item = item.gameObject;
            if (!_item.TryGetComponent(out _group))
            {
                _group = _item.AddComponent<CanvasGroup>();
            }

            _group.alpha = 0f;
            _item.SetActive(false);
        }

        public bool Visible => _item.activeSelf;

        /// <summary>Moves towards shown or hidden.</summary>
        /// <param name="shown">The goal.</param>
        /// <param name="seconds">Time of a whole fade.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(bool shown, float seconds, float dt)
        {
            float target = shown ? 1f : 0f;
            if (_group.alpha != target)
            {
                _group.alpha = seconds > 0f ? Mathf.MoveTowards(_group.alpha, target, dt / seconds) : target;
            }

            bool active = _group.alpha > 0f;
            if (_item.activeSelf != active)
            {
                _item.SetActive(active);
            }
        }
    }
}
