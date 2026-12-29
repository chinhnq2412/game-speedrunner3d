using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The sound of a danger as a picture, for the setting "Sound captions": a wave and the danger, beside the plate at the top on the side
    /// the sound comes from (UI_DESIGN.md sections 4 and 5). A sound from ahead shows on both sides. The chips do not fade with the HUD: some
    /// sounds come as it leaves (<see cref="CaptionHold.Leave"/>).
    /// </summary>
    internal sealed class CaptionChip
    {
        private const float IconSize = 40f, WaveMiddle = 32f, DangerMiddle = 76f;
        private const int Left = -1, Right = 1;

        // By the number of the sound in HudModel.Caption, 1 first.
        private static readonly UiIcon[] Dangers =
        {
            UiIcon.DangerRing, UiIcon.DangerTyre, UiIcon.DangerWind, UiIcon.DangerPress, UiIcon.DangerBelt, UiIcon.DangerFade, UiIcon.DangerSwing,
            UiIcon.Roller, UiIcon.BatteryEmpty, UiIcon.DangerCrown, UiIcon.Bulb, UiIcon.Snowball
        };

        private readonly UiContext _ui;
        private readonly CaptionHold _hold = new CaptionHold();
        private readonly RectTransform _left;
        private readonly RectTransform _right;
        private readonly ShapeGraphic _leftShape;
        private readonly ShapeGraphic _rightShape;
        private int _drawn;

        /// <summary>Creates both chips, hidden.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent, a layer of the whole screen.</param>
        public CaptionChip(UiContext ui, Transform parent)
        {
            _ui = ui;
            _left = Chip("CaptionLeft", parent, Left, out _leftShape);
            _right = Chip("CaptionRight", parent, Right, out _rightShape);
        }

        /// <summary>Moves the chips to their places.</summary>
        public void Place()
        {
            HudFactory.Put(_left, _ui.Layout.Caption(Left));
            HudFactory.Put(_right, _ui.Layout.Caption(Right));
        }

        /// <summary>Shows the sound of a picture for at least 0.9 s.</summary>
        /// <param name="kind">
        /// 0 none, 1 boot, 2 tyre, 3 fan, 4 press, 5 belt, 6 a road that falls away, 7 the bolsters, 8 a roller, 9 a lost bar, 10 the finish,
        /// 11 a beacon, 12 a snowball.
        /// </param>
        /// <param name="side">-1 left, 0 ahead, 1 right.</param>
        /// <param name="played">Whether the game is played and nothing lies over it.</param>
        /// <param name="leaving">Whether Tavi is knocked out, on his way back or over the last line, and no panel is open yet.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(int kind, int side, bool played, bool leaving, float dt)
        {
            if (leaving)
            {
                _hold.Leave(kind, side, dt);
            }
            else
            {
                _hold.Tick(kind, side, played, dt);
            }

            if (_hold.Kind != 0 && _hold.Kind != _drawn)
            {
                _drawn = _hold.Kind;
                _leftShape.Redraw();
                _rightShape.Redraw();
            }

            SetActive(_left, _hold.Kind != 0 && _hold.Side <= 0);
            SetActive(_right, _hold.Kind != 0 && _hold.Side >= 0);
        }

        private static void SetActive(RectTransform item, bool active)
        {
            if (item.gameObject.activeSelf != active)
            {
                item.gameObject.SetActive(active);
            }
        }

        private RectTransform Chip(string name, Transform parent, int side, out ShapeGraphic shape)
        {
            UiRect rect = _ui.Layout.Caption(side);
            RectTransform chip = HudFactory.Node(name, parent, rect);
            shape = HudFactory.Shape("Plate", chip, new UiRect(0f, 0f, rect.W, rect.H), Draw);
            CanvasGroup alone = chip.gameObject.AddComponent<CanvasGroup>();
            alone.ignoreParentGroups = true;
            alone.blocksRaycasts = false;
            chip.gameObject.SetActive(false);
            return chip;
        }

        private void Draw(ShapeMesh mesh, float w, float h)
        {
            mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Cream, 0f, 0f);
            IconSet.Draw(mesh, UiIcon.SoundWave, WaveMiddle, 0.5f * h, IconSize, UiTokens.Ink);
            UiIcon danger = Dangers[Mathf.Clamp(_drawn - 1, 0, Dangers.Length - 1)];
            IconSet.Draw(mesh, danger, DangerMiddle, 0.5f * h, IconSize, UiTokens.Ink);
        }
    }
}
