using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>Counts 3, 2, 1 above the runner after a pause in a run; then the game goes on.</summary>
    internal sealed class Countdown
    {
        private const float SecondsPerNumber = 0.7f;
        private const int From = 3;

        private readonly RectTransform _root;
        private readonly Text _text;
        private Action _finished;
        private float _left;
        private int _shown;

        public Countdown(UiContext ui, Transform parent)
        {
            _root = HudFactory.Node("Countdown", parent, new UiRect(0f, 0f, 300f, 180f));
            _text = HudFactory.Label(ui, "Number", _root, new UiRect(0f, 0f, 300f, 180f), UiTokens.Display, UiTokens.Cream,
                TextAnchor.MiddleCenter);
            _text.gameObject.AddComponent<InkOutline>().Configure(8f);
            _root.gameObject.SetActive(false);
        }

        public bool Running => _left > 0f;

        public void Start(Action finished)
        {
            _finished = finished;
            _left = From * SecondsPerNumber;
            _shown = 0;
            _root.gameObject.SetActive(true);
        }

        public void Stop()
        {
            _left = 0f;
            _finished = null;
            _root.gameObject.SetActive(false);
        }

        public void Tick(Vector2 above, float dt)
        {
            if (!Running)
            {
                return;
            }

            _left -= dt;
            if (_left <= 0f)
            {
                Action finished = _finished;
                Stop();
                finished?.Invoke();
                return;
            }

            int number = Mathf.CeilToInt(_left / SecondsPerNumber);
            if (number != _shown)
            {
                _shown = number;
                _text.text = NumberText.Whole(number, false);
            }

            HudFactory.Put(_root, UiRect.Around(above.x, above.y, 300f, 180f));
        }
    }
}
