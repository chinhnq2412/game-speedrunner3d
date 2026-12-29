using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>Tavi running with a trail in the large picture of the trail shop. With Less motion it stands still.</summary>
    internal sealed class TrailPreview
    {
        private const int Pieces = 12;
        private const float Loop = 1.1f, StepsASecond = 12f;
        private const int StillStep = 2;
        private const float RunnerWidth = 240f, RunnerHeight = 300f;
        private const float Growing = 0.15f, LockedAlpha = 0.3f;

        // Way of the pieces behind him and down, and the strip above the frame in which they fade away, because nothing cuts them off there.
        private const float Behind = 115f, Fall = 70f, Frame = 8f, Fading = 36f;

        private readonly UiContext _ui;
        private readonly RawImage _runner;
        private readonly ShapeGraphic[] _pieces = new ShapeGraphic[Pieces];
        private int _trail;
        private float _width, _bottom;
        private float _clock;
        private bool _locked;

        public TrailPreview(UiContext ui, Transform parent, UiPictures pictures)
        {
            _ui = ui;
            for (int i = 0; i < Pieces; i++)
            {
                int number = i;
                float size = SizeOf(i);
                _pieces[i] = HudFactory.Shape("Piece", parent, new UiRect(0f, 0f, size, size),
                    (mesh, w, h) => TrailArt.Draw(mesh, _trail, number, 0.5f * w, 0.5f * h, w));
            }

            _runner = HudFactory.Picture("Runner", parent, default, pictures.runner, UiTokens.Ink);
            _runner.enabled = pictures.runner != null;
        }

        /// <summary>Puts the runner into the middle of the picture.</summary>
        /// <param name="width">Width of the picture.</param>
        /// <param name="height">Its height.</param>
        public void Place(float width, float height)
        {
            _width = width;
            _bottom = height - Frame;
            HudFactory.Put(_runner.rectTransform, new UiRect(0.5f * (width - RunnerWidth), 6f, RunnerWidth, RunnerHeight));
        }

        /// <summary>Chooses the trail.</summary>
        /// <param name="trail">0 to 6.</param>
        /// <param name="locked">True for a trail that cannot be had yet.</param>
        public void Choose(int trail, bool locked)
        {
            _trail = trail;
            _locked = locked;
            foreach (ShapeGraphic piece in _pieces)
            {
                piece.gameObject.SetActive(trail > 0);
                piece.color = locked ? Color.black : Color.white;
                piece.Redraw();
            }
        }

        /// <summary>Moves the runner and the pieces.</summary>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(float dt)
        {
            _clock += _ui.LessMotion ? 0f : dt;
            _runner.uvRect = UiPictures.RunnerCell(_ui.LessMotion ? StillStep : (int)(_clock * StepsASecond));
            if (_trail == 0)
            {
                return;
            }

            for (int i = 0; i < Pieces; i++)
            {
                float t = Mathf.Repeat((_clock + 0.37f * i) / Loop, 1f);
                float back = i / (Pieces - 1f);
                float side = (i * 37 % 19 - 9) * (1.2f + 2.6f * back) / 100f;
                float size = SizeOf(i);
                RectTransform piece = _pieces[i].rectTransform;
                float scale = 0.7f + 0.45f * t;
                float down = 202f + Behind * back + 0.5f * size + Fall * t;
                piece.anchoredPosition = new Vector2((0.5f + side) * _width, -down);
                piece.localScale = Vector3.one * scale;
                float alpha = t < Growing ? t / Growing : 1f - (t - Growing) / (1f - Growing);
                alpha *= Mathf.Clamp01((_bottom - down - 0.5f * size * scale) / Fading);
                _pieces[i].canvasRenderer.SetAlpha(_locked ? LockedAlpha * alpha : alpha);
            }
        }

        private static float SizeOf(int piece)
        {
            return 34f + 56f * piece / (Pieces - 1f);
        }
    }
}
