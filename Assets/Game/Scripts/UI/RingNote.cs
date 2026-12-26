using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>Tells why the Spin Ring is locked in a zone: for 2.4 s after a tap on it, at most every 10 s.</summary>
    internal sealed class RingNote
    {
        private const float Shown = 2.4f;
        private const float Pause = 10f;
        private const float PointerInset = 398f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly Text _text;
        private readonly ShapeGraphic _plate;
        private readonly RectTransform _padlock;
        private float _height;
        private readonly KitPop _pop;
        private float _left;
        private float _wait;

        public RingNote(UiContext ui, Transform parent)
        {
            _ui = ui;
            UiRect rect = ui.Layout.RingNote;
            _root = HudFactory.Node("RingNote", parent, rect);
            _plate = HudFactory.Shape("Plate", _root, default, DrawPlate);
            _padlock = HudFactory.Shape("Padlock", _root, UiRect.Around(66f, 66f, 84f, 84f), DrawLock).rectTransform;
            _text = HudFactory.Paragraph(ui, "Text", _root, new UiRect(124f, 12f, 362f, 108f), UiTokens.Label, UiTokens.Ink);
            _pop = _root.gameObject.AddComponent<KitPop>();
            _root.gameObject.SetActive(false);
        }

        public bool Visible => _left > 0f;

        /// <summary>The note on the canvas. It grows upwards when its text needs a third line.</summary>
        public UiRect Box
        {
            get
            {
                UiRect rect = _ui.Layout.RingNote;
                return UiRect.FromEdges(rect.X, rect.Bottom - _height, rect.Right, rect.Bottom);
            }
        }

        public void Place()
        {
            HudFactory.Put(_root, Box);
        }

        public void Translate()
        {
            _text.text = _ui.Text.Get(TextIds.RingNote);
            float text = _text.preferredHeight;
            _height = Mathf.Max(_ui.Layout.RingNote.H, text + 32f);
            Place();
            HudFactory.Put(_plate.rectTransform, new UiRect(0f, 0f, Box.W, _height));
            HudFactory.Put(_padlock, UiRect.Around(66f, 0.5f * _height, 84f, 84f));
            HudFactory.Put(_text.rectTransform, new UiRect(124f, 0.5f * (_height - text), 362f, text));
            _plate.Redraw();
        }

        /// <summary>Opens the note unless it was open a short time ago.</summary>
        public void Open()
        {
            if (_wait > 0f)
            {
                return;
            }

            _left = Shown;
            _wait = Pause;
            _pop.Configure(_ui.LessMotion ? 1f : 0.6f, _ui.LessMotion ? 0f : UiTokens.PopSeconds);
            _root.gameObject.SetActive(true);
        }

        /// <summary>Lets time pass; a note that may not show closes at once.</summary>
        public void Tick(bool allowed, float dt)
        {
            _wait -= dt;
            if (_left > 0f)
            {
                _left = allowed ? _left - dt : 0f;
                if (_left <= 0f)
                {
                    _root.gameObject.SetActive(false);
                }
            }
        }

        private static void DrawPlate(ShapeMesh mesh, float w, float h)
        {
            // The pointer at the bottom shows at the Spin Ring button.
            float x = w - PointerInset - 25f;
            mesh.Begin();
            mesh.To(x - 32f, h - 12f);
            mesh.To(x + 32f, h - 12f);
            mesh.To(x, h + 28f);
            mesh.Fill(UiTokens.Ink);
            mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Cream, UiTokens.Drop, 0f);
            mesh.Begin();
            mesh.To(x - 22f, h - 7f);
            mesh.To(x + 22f, h - 7f);
            mesh.To(x, h + 17f);
            mesh.Fill(UiTokens.Cream);
        }

        private static void DrawLock(ShapeMesh mesh, float w, float h)
        {
            mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w, UiTokens.Ink);
            mesh.Disc(0.5f * w, 0.5f * h, 0.5f * w - UiTokens.Stroke, UiTokens.Amber);
            IconSet.Draw(mesh, UiIcon.Lock, 0.5f * w, 0.5f * h - 2f, 46f, UiTokens.Ink);
        }
    }
}
