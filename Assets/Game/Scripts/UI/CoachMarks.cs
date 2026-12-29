using GameFactory.GameKit.UI;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Draws the coach mark that <see cref="CoachGuide"/> wants: a cream plate with an icon, a line and, where a control is meant, a pointer
    /// to it (UI_DESIGN.md sections 5 and 6.11). It takes no touches: the player drags and taps through it.
    /// </summary>
    internal sealed class CoachMarks
    {
        private const float IconMiddle = 66f, DiscSize = 84f, IconSize = 52f;
        private const float TextLeft = 124f, TextWidth = 362f, TextMargin = 10f, TightRight = 36f;
        private const float PointerHalf = 32f, PointerOut = 28f, PointerInset = 12f;

        // The gap between the Speedo and the plate under it is 12 px: a shorter pointer ends at the foot of the dial.
        private const float ShortPointer = 20f;

        private readonly UiContext _ui;
        private readonly CoachGuide _guide = new CoachGuide();
        private readonly RectTransform _root;
        private readonly ShapeGraphic _shape;
        private readonly Text _text;
        private readonly KitPop _pop;
        private UiRect _box;
        private int _slot = CoachSlots.Nowhere;
        private int _written;
        private bool _steers;
        private bool _ticked;
        private float _width;
        private float _height;
        private float _pointerX;
        private int _pointer;

        /// <summary>Creates the mark, hidden.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent, a layer of the whole screen.</param>
        public CoachMarks(UiContext ui, Transform parent)
        {
            _ui = ui;
            _root = HudFactory.Node("CoachMark", parent, default);
            _shape = HudFactory.Shape("Plate", _root, default, Draw);
            _text = HudFactory.Paragraph(ui, "Text", _root, default, UiTokens.Label, UiTokens.Ink);
            _pop = _root.gameObject.AddComponent<KitPop>();
            _root.gameObject.SetActive(false);
        }

        /// <summary>True while a mark is on the screen.</summary>
        public bool Visible => _root.gameObject.activeSelf;

        /// <summary>The mark on the canvas.</summary>
        public UiRect Box => _box;

        /// <summary>The mark that the game is at, or CoachGuide.None. It is not on the screen while its place is taken.</summary>
        public int Mark => _guide.Mark;

        /// <summary>Marks that ended in the last picture, bit 0 for mark 1.</summary>
        public int Ended => _guide.Ended;

        /// <summary>Writes the text again and looks for a new place, after the language or the screen has changed.</summary>
        public void Translate()
        {
            _written = CoachGuide.None;
            _slot = CoachSlots.Nowhere;
        }

        /// <summary>Lets all marks come again.</summary>
        public void Restart()
        {
            _guide.Restart();
            Translate();
            Hide();
        }

        /// <summary>Follows the game and shows its mark.</summary>
        /// <param name="model">State of the game.</param>
        /// <param name="save">The saved game, or null.</param>
        /// <param name="free">The game is played and no panel lies over it.</param>
        /// <param name="taken">Areas of the canvas that are in use.</param>
        /// <param name="count">Number of these areas.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(in HudModel model, ProgressData save, bool free, UiRect[] taken, int count, float dt)
        {
            _guide.Tick(model, save, free, !Visible, dt);
            int mark = _guide.Mark;
            if (mark == CoachGuide.None)
            {
                Hide();
                return;
            }

            bool other = mark != _written;
            bool rewritten = other || save.autoRun != _steers;
            if (rewritten)
            {
                _steers = save.autoRun;
                _slot = other ? CoachSlots.Nowhere : _slot;
                Write(mark);
            }

            int slot = CoachSlots.Find(_ui.Layout, mark, _slot, _width, _height, taken, count, out UiRect box);
            if (slot == CoachSlots.Nowhere)
            {
                Hide();
                return;
            }

            if (slot != _slot || rewritten || !Visible || _ticked != _guide.Done)
            {
                _ticked = _guide.Done;
                _slot = slot;
                Place(mark, box);
                Appear(other);
            }
        }

        private static string IdOf(int mark, bool steers)
        {
            switch (mark)
            {
                case CoachGuide.Run:
                    return steers ? TextIds.TipSteer : TextIds.TipRun;
                case CoachGuide.Steps:
                    return TextIds.TipSteps;
                case CoachGuide.Spin:
                    return TextIds.TipSpin;
                case CoachGuide.Jump:
                    return TextIds.TipJump;
                case CoachGuide.Bank:
                    return TextIds.TipBank;
                default:
                    return TextIds.TipLook;
            }
        }

        private static UiIcon IconOf(int mark)
        {
            switch (mark)
            {
                case CoachGuide.Run:
                    return UiIcon.Drag;
                case CoachGuide.Steps:
                    return UiIcon.Spark;
                case CoachGuide.Spin:
                    return UiIcon.Spin;
                case CoachGuide.Jump:
                    return UiIcon.Jump;
                case CoachGuide.Bank:
                    return UiIcon.Medal;
                default:
                    return UiIcon.Look;
            }
        }

        private void Hide()
        {
            if (Visible)
            {
                _root.gameObject.SetActive(false);
            }
        }

        // Two lines are meant. The Vietnamese line about the sparks needs a third one, and the plate grows for it.
        private void Write(int mark)
        {
            _written = mark;
            UiRect slot = _ui.Layout.CoachLeft;
            float text = HudFactory.Wrap(_text, _ui.Text.Get(IdOf(mark, _steers)), UiTokens.Label, TextWidth, slot.H - 2f * TextMargin);
            _height = text + 2f * TextMargin;

            // Mark 1 is only as wide as its text, so that Spin bay 1 stays in view beside it.
            float line = _text.preferredWidth;
            _width = mark == CoachGuide.Run && line < TextWidth ? TextLeft + Mathf.Ceil(line) + TightRight : slot.W;
        }

        private void Place(int mark, in UiRect box)
        {
            _box = box;
            HudFactory.Put(_root, box);
            HudFactory.Put(_shape.rectTransform, new UiRect(0f, 0f, box.W, box.H));
            float text = _text.preferredHeight;
            float width = Mathf.Min(TextWidth, box.W - TextLeft - TextMargin);
            HudFactory.Put(_text.rectTransform, new UiRect(TextLeft, 0.5f * (box.H - text), width, text));
            _pointer = PointerOf(mark, box, out float x);
            _pointerX = Mathf.Clamp(x - box.X, PointerHalf + UiTokens.RadiusPlate, box.W - PointerHalf - UiTokens.RadiusPlate);
            _shape.Redraw();
        }

        // 1 points down, -1 up, 0 nowhere. The level stands in the Speedo at the left also when stick and buttons have changed sides.
        private int PointerOf(int mark, in UiRect box, out float x)
        {
            HudLayout layout = _ui.Layout;
            x = 0f;
            switch (mark)
            {
                case CoachGuide.Run:
                    x = layout.Stick.CentreX;
                    return 1;
                case CoachGuide.Steps:
                    x = layout.Speedo.CentreX;
                    return x > box.X && x < box.Right && box.Y < layout.Toast.Bottom ? -1 : 0;
                case CoachGuide.Spin:
                    x = layout.Ring.CentreX;
                    return 1;
                case CoachGuide.Jump:
                    x = layout.Jump.CentreX;
                    return 1;
                default:
                    return 0;
            }
        }

        private void Appear(bool pops)
        {
            bool wasThere = Visible;
            _root.gameObject.SetActive(true);
            if (!pops && wasThere)
            {
                return;
            }

            _pop.Configure(_ui.LessMotion ? 1f : 0.6f, _ui.LessMotion ? 0f : UiTokens.PopSeconds);
            _pop.enabled = false;
            _pop.enabled = true;
        }

        private void Draw(ShapeMesh mesh, float w, float h)
        {
            if (_pointer != 0)
            {
                DrawPointer(mesh, h, PointerHalf, PointerInset, _pointer > 0 ? PointerOut : ShortPointer, UiTokens.Ink);
            }

            mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Cream, UiTokens.Drop, 0f);
            if (_pointer != 0)
            {
                DrawPointer(mesh, h, PointerHalf - 10f, PointerInset - 5f, (_pointer > 0 ? PointerOut : ShortPointer) - 11f, UiTokens.Cream);
            }

            float middle = 0.5f * h;
            mesh.Disc(IconMiddle, middle, 0.5f * DiscSize, UiTokens.Ink);
            mesh.Disc(IconMiddle, middle, 0.5f * DiscSize - UiTokens.Stroke, _ticked ? UiTokens.Aqua : UiTokens.Amber);
            IconSet.Draw(mesh, _ticked ? UiIcon.Tick : IconOf(_written), IconMiddle, middle, IconSize, UiTokens.Ink);
        }

        private void DrawPointer(ShapeMesh mesh, float h, float half, float inside, float outside, uint colour)
        {
            float foot = _pointer > 0 ? h - inside : inside;
            float tip = _pointer > 0 ? h + outside : -outside;
            mesh.Begin();
            mesh.To(_pointerX - half, foot);
            mesh.To(_pointerX + half, foot);
            mesh.To(_pointerX, tip);
            mesh.Fill(colour);
        }
    }
}
