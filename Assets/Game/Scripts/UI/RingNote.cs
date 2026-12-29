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
        private const float TextLeft = 124f, TextWidth = 362f, Margins = 32f, Gap = 6f;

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
            _text = HudFactory.Paragraph(ui, "Text", _root, new UiRect(TextLeft, 12f, TextWidth, 108f), UiTokens.Label, UiTokens.Ink);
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

        /// <summary>Puts the note on its place. How high it may get and where its pointer stands follow from the layout.</summary>
        public void Place()
        {
            Translate();
        }

        public void Translate()
        {
            HudLayout layout = _ui.Layout;

            // At the left the line under the Speedo stands above it, at the right only the pause button.
            float room = layout.RingNote.Bottom - (layout.JumpLeft ? layout.Multiplier.Bottom : layout.PauseTouch.Bottom) - Gap;
            float text = HudFactory.Wrap(_text, _ui.Text.Get(TextIds.RingNote), UiTokens.Label, TextWidth, room - Margins);
            _height = Mathf.Max(layout.RingNote.H, text + Margins);
            HudFactory.Put(_root, Box);
            HudFactory.Put(_plate.rectTransform, new UiRect(0f, 0f, Box.W, _height));
            HudFactory.Put(_padlock, UiRect.Around(66f, 0.5f * _height, 84f, 84f));
            HudFactory.Put(_text.rectTransform, new UiRect(TextLeft, 0.5f * (_height - text), TextWidth, text));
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

        private void DrawPlate(ShapeMesh mesh, float w, float h)
        {
            // The pointer at the bottom shows at the Spin Ring button.
            float x = _ui.Layout.Ring.CentreX - Box.X;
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
