using System;
using GameFactory.GameKit.Domain;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The controls under the thumbs and the pause button. Stick and Jump only show what the kit's input reads; Pause and the
    /// Spin Ring are buttons of the interface.
    /// </summary>
    internal sealed class Controls
    {
        private const float KnobSize = 136f;
        private const float KnobTravel = 120f;
        private const float RestOpacity = 0.6f;
        private const float ReturnSeconds = 0.15f;
        private const float JumpPressed = 0.94f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly RectTransform _stick;
        private readonly RectTransform _knob;
        private readonly CanvasGroup _stickGroup;
        private readonly RectTransform _jump;
        private readonly RectTransform _jumpFace;
        private readonly Text _jumpText;
        private readonly RectTransform _pause;
        private readonly RectTransform _ring;
        private readonly RectTransform _ringFace;
        private readonly ShapeGraphic _ringPlate;
        private readonly ShapeGraphic _ringIcon;
        private readonly Text _ringText;
        private readonly UiButton _ringButton;
        private bool _ringOn;
        private bool _ringLocked;

        public Controls(UiContext ui, Transform parent, Action pause, Action ring)
        {
            _ui = ui;
            HudLayout layout = ui.Layout;
            _root = HudFactory.Layer("Controls", parent);

            _stick = HudFactory.Node("Stick", _root, layout.Stick);
            _stickGroup = _stick.gameObject.AddComponent<CanvasGroup>();
            _stickGroup.blocksRaycasts = false;
            HudFactory.Shape("Base", _stick, new UiRect(0f, 0f, layout.Stick.W, layout.Stick.H), DrawStick);
            _knob = HudFactory.Shape("Knob", _stick, UiRect.Around(0.5f * layout.Stick.W, 0.5f * layout.Stick.H, KnobSize, KnobSize),
                (mesh, w, h) => DrawRound(mesh, w, UiTokens.Cream, UiTokens.Drop)).rectTransform;

            _jump = HudFactory.Node("Jump", _root, layout.Jump);
            UiRect jumpBox = Inside(layout.Jump);
            _jumpFace = HudFactory.Node("Face", _jump, jumpBox);
            HudFactory.Shape("Plate", _jumpFace, jumpBox, (mesh, w, h) => DrawRound(mesh, w, UiTokens.Amber, UiTokens.Drop));
            HudFactory.Icon("Icon", _jumpFace, UiRect.Around(118f, 97f, 84f, 84f), UiIcon.Jump, UiTokens.Ink);
            _jumpText = HudFactory.Label(ui, "Label", _jumpFace, new UiRect(18f, 134f, 200f, 46f), UiTokens.Label, UiTokens.Ink,
                TextAnchor.MiddleCenter);

            _pause = HudFactory.Node("Pause", _root, layout.PauseTouch);
            _pause.gameObject.AddComponent<KitHitArea>();
            UiButton pauseButton = _pause.gameObject.AddComponent<UiButton>();
            RectTransform pauseFace = HudFactory.Node("Face", _pause, new UiRect(10f, 10f, 124f, 124f));
            ShapeGraphic pausePlate = HudFactory.Shape("Plate", pauseFace, new UiRect(0f, 0f, 124f, 124f),
                (mesh, w, h) => DrawRound(mesh, w, UiTokens.Indigo, pauseButton.Pressed ? 2f : UiTokens.Drop));
            HudFactory.Icon("Icon", pauseFace, UiRect.Around(62f, 62f, 64f, 64f), UiIcon.Pause, UiTokens.Cream);
            pauseButton.Configure(ui, pauseFace, pausePlate, pause);

            _ring = HudFactory.Node("SpinRing", _root, layout.Ring);
            _ring.gameObject.AddComponent<KitHitArea>();
            _ringButton = _ring.gameObject.AddComponent<UiButton>();
            UiRect ringBox = Inside(layout.Ring);
            _ringFace = HudFactory.Node("Face", _ring, ringBox);
            _ringPlate = HudFactory.Shape("Plate", _ringFace, ringBox, DrawRing);
            _ringIcon = HudFactory.Shape("Icon", _ringFace, UiRect.Around(84f, 66f, 60f, 60f),
                (mesh, w, h) => IconSet.Draw(mesh, _ringLocked ? UiIcon.Lock : UiIcon.Spin, 0.5f * w, 0.5f * h, h, RingInk));
            _ringText = HudFactory.Label(ui, "Label", _ringFace, new UiRect(9f, 90f, 150f, 44f), UiTokens.Label, UiTokens.Cream,
                TextAnchor.MiddleCenter);
            _ringButton.Configure(ui, _ringFace, _ringPlate, ring);
        }

        private uint RingInk => _ringLocked ? UiTokens.LockInk : _ringOn ? UiTokens.Ink : UiTokens.Cream;

        public void Place()
        {
            HudLayout layout = _ui.Layout;
            HudFactory.Put(_jump, layout.Jump);
            HudFactory.Put(_pause, layout.PauseTouch);
            HudFactory.Put(_ring, layout.Ring);
        }

        public void Translate()
        {
            HudFactory.Fit(_jumpText, _ui.Text.Get(TextIds.Jump), UiTokens.Label, 200f);
            WriteRing();
        }

        /// <summary>Shows the state of the Spin Ring. Locked: a padlock on grey; a tap then tells the reason.</summary>
        public void ShowRing(bool on, bool locked)
        {
            if (on != _ringOn || locked != _ringLocked)
            {
                _ringOn = on;
                _ringLocked = locked;
                WriteRing();
            }
        }

        /// <summary>Moves the stick and the jump button.</summary>
        /// <param name="touch">The kit's controls when the game shares them, else null.</param>
        /// <param name="x">Stick to the right, -1 to 1.</param>
        /// <param name="y">Stick upwards, -1 to 1.</param>
        /// <param name="held">A finger is on the stick.</param>
        /// <param name="jumpHeld">The jump button is held.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void ShowInput(TouchControls touch, float x, float y, bool held, bool jumpHeld, float dt)
        {
            HudLayout layout = _ui.Layout;
            Vector2 middle;
            Vector2 knob;
            if (touch != null)
            {
                // The kit counts from the bottom left of the safe area, in the same pixels as this canvas.
                middle = new Vector2(layout.Safe.X + touch.BaseX, layout.Safe.Bottom - touch.BaseY);
                knob = new Vector2(touch.KnobX - touch.BaseX, touch.BaseY - touch.KnobY);
                held = touch.StickActive;
                jumpHeld = touch.JumpHeld;
            }
            else
            {
                middle = new Vector2(layout.Stick.CentreX, layout.Stick.CentreY);
                knob = new Vector2(x, -y) * KnobTravel;
            }

            HudFactory.Put(_stick, UiRect.Around(middle.x, middle.y, layout.Stick.W, layout.Stick.H));
            _knob.anchoredPosition = new Vector2(0.5f * layout.Stick.W + knob.x, -0.5f * layout.Stick.H - knob.y);
            float opacity = held ? 1f : RestOpacity;
            _stickGroup.alpha = Mathf.MoveTowards(_stickGroup.alpha, opacity, (1f - RestOpacity) * dt / ReturnSeconds);
            float scale = jumpHeld ? JumpPressed : 1f;
            _jumpFace.localScale = Vector3.one * Mathf.MoveTowards(_jumpFace.localScale.x, scale, (1f - JumpPressed) * dt / UiTokens.TapSeconds);
        }

        private void WriteRing()
        {
            string id = _ringOn && !_ringLocked ? TextIds.Stop : TextIds.Spin;
            _ringText.color = HudFactory.ColourOf(RingInk);
            HudFactory.Fit(_ringText, _ui.Text.Get(id), UiTokens.Label, 150f);
            _ringPlate.Redraw();
            _ringIcon.Redraw();
        }

        private void DrawRing(ShapeMesh mesh, float w, float h)
        {
            if (!_ringLocked)
            {
                DrawRound(mesh, w, _ringOn ? UiTokens.Amber : UiTokens.Indigo, _ringButton.Pressed ? 2f : UiTokens.Drop);
                return;
            }

            // Locked: grey with a dashed edge, so the state shows without colour.
            const int Dashes = 26;
            float half = 0.5f * w;
            mesh.Disc(half, half, half - 3f, UiTokens.Lock);
            for (int i = 0; i < Dashes; i++)
            {
                float from = 360f * i / Dashes;
                mesh.ArcBand(half, half, half - 3f, UiTokens.Stroke, from, from + 210f / Dashes, UiTokens.Ink);
            }
        }

        private static UiRect Inside(in UiRect rect)
        {
            return new UiRect(0f, 0f, rect.W, rect.H);
        }

        private static void DrawRound(ShapeMesh mesh, float size, uint fill, float drop)
        {
            float half = 0.5f * size;
            mesh.Disc(half, half + drop, half, UiTokens.Ink);
            mesh.Disc(half, half, half, UiTokens.Ink);
            mesh.Disc(half, half, half - UiTokens.Stroke, fill);
        }

        private static void DrawStick(ShapeMesh mesh, float w, float h)
        {
            float half = 0.5f * w;
            mesh.Disc(half, half, half - 6f, UiTokens.WithAlpha(UiTokens.Ink, 0.34f));
            mesh.ArcBand(half, half, half - 3f, 6f, 0f, 360f, UiTokens.WithAlpha(UiTokens.Cream, 0.8f));
            mesh.ArcBand(half, half, half + 3f, 6f, 0f, 360f, UiTokens.Ink);
            IconSet.Draw(mesh, UiIcon.StickArrows, half, half, w - 36f, UiTokens.WithAlpha(UiTokens.Cream, 0.75f));
        }
    }
}
