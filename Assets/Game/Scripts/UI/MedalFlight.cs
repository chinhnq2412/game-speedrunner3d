using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The Medal of a bank on its way from the pad to the place where the result panel shows it. It leaves 0.2 s after the prize and
    /// is there at 0.7 s, when the panel comes in over it (UI_DESIGN.md section 7).
    /// </summary>
    internal sealed class MedalFlight
    {
        private const float Leaves = 0.2f, Arrives = 0.7f, Gone = Arrives + UiTokens.TapSeconds;

        // The Medal over the pad: metres above the key and metres from the rim to the tip of its wing (WorldScenery).
        private const float Height = 3.1f, Wide = 1.9f;
        private const float Rise = 150f;

        private readonly RectTransform _medal;
        private UiRect _to;
        private float _age = -1f;

        /// <summary>Creates the Medal, hidden.</summary>
        /// <param name="layer">Layer over the HUD and below the panels.</param>
        public MedalFlight(Transform layer)
        {
            _medal = HudFactory.Icon("FlyingMedal", layer, new UiRect(0f, 0f, ResultPanel.MedalWidth, ResultPanel.MedalHeight), UiIcon.Medal,
                UiTokens.Ink).rectTransform;
            _medal.gameObject.SetActive(false);
        }

        /// <summary>Metres above the Bank key at which it begins.</summary>
        public static float StartHeight => Height;

        /// <summary>Whether it is in the picture.</summary>
        public bool Visible => _medal.gameObject.activeSelf;

        /// <summary>Starts the clock: Tavi has banked.</summary>
        /// <param name="to">Where the panel will show the Medal.</param>
        public void Begin(in UiRect to)
        {
            _to = to;
            _age = 0f;
        }

        /// <summary>Takes it away at once.</summary>
        public void Stop()
        {
            _age = -1f;
            _medal.gameObject.SetActive(false);
        }

        /// <summary>Moves it.</summary>
        /// <param name="from">The Medal over the pad in the picture of this frame.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(in ScreenPoint from, float dt)
        {
            if (_age < 0f)
            {
                return;
            }

            _age += dt;
            if (_age >= Gone || !from.Visible)
            {
                Stop();
                return;
            }

            bool flies = _age >= Leaves;
            if (_medal.gameObject.activeSelf != flies)
            {
                _medal.gameObject.SetActive(flies);
            }

            if (!flies)
            {
                return;
            }

            float t = Mathf.Clamp01((_age - Leaves) / (Arrives - Leaves));
            float eased = t * t * (3f - 2f * t);
            float x = Mathf.Lerp(from.X, _to.X + 0.5f * _to.W, eased);
            float y = Mathf.Lerp(from.Y, _to.Y + 0.5f * _to.H, eased) - Rise * 4f * t * (1f - t);
            float size = Mathf.Lerp(from.Scale * Wide / ResultPanel.MedalWidth, 1f, eased);
            HudFactory.Put(_medal, UiRect.Around(x, y, ResultPanel.MedalWidth, ResultPanel.MedalHeight));
            _medal.localScale = new Vector3(size, size, 1f);
        }
    }
}
