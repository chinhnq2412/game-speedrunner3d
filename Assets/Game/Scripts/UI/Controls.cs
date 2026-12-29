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
        // Sizes and places inside the normal controls. Large ones have everything in them larger by the same factor.
        private const float StickSize = 304f, KnobSize = 136f, KnobTravel = 120f;
        private const float JumpSize = 236f, JumpIcon = 84f, JumpIconY = 97f, JumpLabelY = 157f, JumpLabelWidth = 200f;
        private const float RingSize = 168f, RingIcon = 60f, RingIconY = 66f, RingLabelY = 112f, RingLabelWidth = 150f;
        private const float LabelHeight = 46f;

        // A label in larger letters goes down by this part of what it grows, away from the icon above it.
        private const float LabelSinks = 0.3f;
        private const float PauseSize = 124f;
        private const float RestOpacity = 0.6f;
        private const float ReturnSeconds = 0.15f;
        private const float JumpPressed = 0.94f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly RectTransform _stick;
        private readonly ShapeGraphic _stickBase;
        private readonly ShapeGraphic _knobShape;
        private readonly RectTransform _knob;
        private readonly CanvasGroup _stickGroup;
        private readonly RectTransform _jump;
        private readonly RectTransform _jumpFace;
        private readonly ShapeGraphic _jumpPlate;
        private readonly ShapeGraphic _jumpIcon;
        private readonly Text _jumpText;
        private readonly RectTransform _pause;
        private readonly RectTransform _pauseFace;
        private readonly UiButton _pauseButton;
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
            _root = HudFactory.Layer("Controls", parent);

            _stick = HudFactory.Node("Stick", _root, default);
            _stickGroup = _stick.gameObject.AddComponent<CanvasGroup>();
            _stickGroup.blocksRaycasts = false;
            _stickBase = HudFactory.Shape("Base", _stick, default, DrawStick);
            _knobShape = HudFactory.Shape("Knob", _stick, default, (mesh, w, h) => DrawRound(mesh, w, UiTokens.Cream, UiTokens.Drop));
            _knob = _knobShape.rectTransform;

            _jump = HudFactory.Node("Jump", _root, default);
            _jumpFace = HudFactory.Node("Face", _jump, default);
            _jumpPlate = HudFactory.Shape("Plate", _jumpFace, default, (mesh, w, h) => DrawRound(mesh, w, UiTokens.Amber, UiTokens.Drop));
            _jumpIcon = HudFactory.Icon("Icon", _jumpFace, default, UiIcon.Jump, UiTokens.Ink);
            _jumpText = HudFactory.Label(ui, "Label", _jumpFace, default, UiTokens.Label, UiTokens.Ink, TextAnchor.MiddleCenter);

            _pause = HudFactory.Node("Pause", _root, default);
            _pause.gameObject.AddComponent<KitHitArea>();
            _pauseButton = _pause.gameObject.AddComponent<UiButton>();
            _pauseFace = HudFactory.Node("Face", _pause, default);
            ShapeGraphic pausePlate = HudFactory.Shape("Plate", _pauseFace, new UiRect(0f, 0f, PauseSize, PauseSize),
                (mesh, w, h) => DrawRound(mesh, w, UiTokens.Indigo, _pauseButton.Pressed ? 2f : UiTokens.Drop));
            HudFactory.Icon("Icon", _pauseFace, UiRect.Around(0.5f * PauseSize, 0.5f * PauseSize, 64f, 64f), UiIcon.Pause, UiTokens.Cream);
            _pauseButton.Configure(ui, _pauseFace, pausePlate, pause);

            _ring = HudFactory.Node("SpinRing", _root, default);
            _ring.gameObject.AddComponent<KitHitArea>();
            _ringButton = _ring.gameObject.AddComponent<UiButton>();
            _ringFace = HudFactory.Node("Face", _ring, default);
            _ringPlate = HudFactory.Shape("Plate", _ringFace, default, DrawRing);
            _ringIcon = HudFactory.Shape("Icon", _ringFace, default,
                (mesh, w, h) => IconSet.Draw(mesh, _ringLocked ? UiIcon.Lock : UiIcon.Spin, 0.5f * w, 0.5f * h, h, RingInk));
            _ringText = HudFactory.Label(ui, "Label", _ringFace, default, UiTokens.Label, UiTokens.Cream, TextAnchor.MiddleCenter);
            _ringButton.Configure(ui, _ringFace, _ringPlate, ring);
            Place();
        }

        private uint RingInk => _ringLocked ? UiTokens.LockInk : _ringOn ? UiTokens.Ink : UiTokens.Cream;

        // How much larger than normal the controls are drawn; the layout knows it from the setting "Button size".
        private float Factor => _ui.Layout.Stick.W / StickSize;

        /// <summary>Puts everything on its place, in the size of the setting "Button size" and on the sides of "Jump side".</summary>
        public void Place()
        {
            HudLayout layout = _ui.Layout;
            float factor = Factor;
            HudFactory.Put(_stick, layout.Stick);
            HudFactory.Put(_stickBase.rectTransform, Inside(layout.Stick));
            HudFactory.Put(_knob, UiRect.Around(0.5f * layout.Stick.W, 0.5f * layout.Stick.H, factor * KnobSize, factor * KnobSize));
            HudFactory.Put(_jump, layout.Jump);
            HudFactory.Put(_jumpFace, Inside(layout.Jump));
            HudFactory.Put(_jumpPlate.rectTransform, Inside(layout.Jump));
            HudFactory.Put(_jumpIcon.rectTransform, UiRect.Around(0.5f * layout.Jump.W, factor * JumpIconY, factor * JumpIcon, factor * JumpIcon));

            // Only the place that a finger meets grows: a larger pause button would reach into the Medals.
            HudFactory.Put(_pause, layout.PauseTouch);
            HudFactory.Put(_pauseFace, UiRect.Around(0.5f * layout.PauseTouch.W, 0.5f * layout.PauseTouch.H, PauseSize, PauseSize));
            _pauseButton.FaceMoved();
            HudFactory.Put(_ring, layout.Ring);
            HudFactory.Put(_ringFace, Inside(layout.Ring));
            _ringButton.FaceMoved();
            HudFactory.Put(_ringPlate.rectTransform, Inside(layout.Ring));
            HudFactory.Put(_ringIcon.rectTransform, UiRect.Around(0.5f * layout.Ring.W, factor * RingIconY, factor * RingIcon, factor * RingIcon));
            _stickBase.Redraw();
            _knobShape.Redraw();
            _jumpPlate.Redraw();
            _jumpIcon.Redraw();
            Translate();
        }

        public void Translate()
        {
            WriteLabel(_jumpText, TextIds.Jump, _ui.Layout.Jump.W, JumpLabelY, JumpLabelWidth);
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
                // The kit counts from the bottom left of the safe area, in the same pixels as this canvas. It knows the stick at the left
                // only: with the jump button there the fingers are told to it in the mirror, and its answer is mirrored back here.
                float side = layout.JumpLeft ? -1f : 1f;
                middle = new Vector2((layout.JumpLeft ? layout.Safe.Right : layout.Safe.X) + side * touch.BaseX, layout.Safe.Bottom - touch.BaseY);
                knob = new Vector2(side * (touch.KnobX - touch.BaseX), touch.BaseY - touch.KnobY);
                held = touch.StickActive;
                jumpHeld = touch.JumpHeld;
            }
            else
            {
                middle = new Vector2(layout.Stick.CentreX, layout.Stick.CentreY);
                knob = new Vector2(x, -y) * (Factor * KnobTravel);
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
            WriteLabel(_ringText, id, _ui.Layout.Ring.W, RingLabelY, RingLabelWidth);
            _ringPlate.Redraw();
            _ringIcon.Redraw();
        }

        // The letters follow the setting "Text size" alone; a large button gives them more room.
        private void WriteLabel(Text text, string id, float button, float middle, float width)
        {
            float factor = Factor;
            HudFactory.Fit(text, _ui.Text.Get(id), UiTokens.Label, factor * width);
            float down = LabelSinks * (text.fontSize - UiTokens.Label) / factor;
            HudFactory.Put(text.rectTransform, UiRect.Around(0.5f * button, factor * (middle + down), factor * width, LabelHeight));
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
