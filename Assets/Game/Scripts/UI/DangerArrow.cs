using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The coral arrow on an ellipse around the middle of the picture: it points at a danger that is outside the view and grows
    /// when the danger comes closer.
    /// </summary>
    internal sealed class DangerArrow
    {
        private const float RadiusX = 620f;
        private const float RadiusY = 380f;
        private const float Size = 120f;
        private const float SmallScale = 96f / 120f;
        private const float LargeScale = 144f / 120f;
        private const float FarMetres = 12f;
        private const float NearMetres = 4f;
        private const float Period = 0.5f;
        private const float DimAlpha = 0.55f;

        private readonly RectTransform _root;
        private readonly CanvasGroup _group;
        private readonly UiContext _ui;
        private float _time;

        public DangerArrow(UiContext ui, Transform parent)
        {
            _ui = ui;
            _root = HudFactory.Icon("DangerArrow", parent, new UiRect(0f, 0f, Size, Size), UiIcon.Arrow, UiTokens.Coral).rectTransform;
            _group = _root.gameObject.AddComponent<CanvasGroup>();
            _group.blocksRaycasts = false;
            _root.gameObject.SetActive(false);
        }

        public bool Visible => _root.gameObject.activeSelf;

        /// <summary>The place of the arrow, for the labels that must not touch it.</summary>
        public UiRect Box { get; private set; }

        public void Hide()
        {
            if (Visible)
            {
                _root.gameObject.SetActive(false);
            }
        }

        /// <summary>Shows the arrow.</summary>
        /// <param name="direction">Direction to the danger on the canvas, x to the right and y downwards.</param>
        /// <param name="metres">Distance from Tavi to the danger.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(Vector2 direction, float metres, float dt)
        {
            if (!Visible)
            {
                _root.gameObject.SetActive(true);
                _time = 0f;
            }

            _time += dt;
            Vector2 way = direction.sqrMagnitude > 1e-6f ? direction.normalized : Vector2.down;
            float x = 0.5f * _ui.Layout.Width + way.x * RadiusX;
            float y = 0.5f * HudLayout.Height + way.y * RadiusY;
            float scale = Mathf.Lerp(LargeScale, SmallScale, Mathf.InverseLerp(NearMetres, FarMetres, metres));
            HudFactory.Put(_root, UiRect.Around(x, y, Size, Size));
            _root.localScale = Vector3.one * scale;
            _root.localRotation = Quaternion.Euler(0f, 0f, -Mathf.Atan2(way.x, -way.y) * Mathf.Rad2Deg);
            _group.alpha = _ui.LessMotion || _time % Period < 0.5f * Period ? 1f : DimAlpha;
            Box = UiRect.Around(x, y, Size * scale, Size * scale);
        }
    }
}
