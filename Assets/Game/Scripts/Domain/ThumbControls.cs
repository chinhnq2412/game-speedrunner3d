using System;
using GameFactory.GameKit.Domain;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The settings Button size and Jump side for the fingers (UI_DESIGN.md section 8). The kit knows a stick at the left and one size only:
    /// for the jump button at the left every finger is told to it in the mirror, and for large buttons the numbers it reads are changed.
    /// </summary>
    /// <remarks>
    /// <c>HudLayout</c> draws the same sizes and centres. The two assemblies do not know each other: a number that changes here changes
    /// there too.
    /// </remarks>
    public sealed class ThumbControls
    {
        /// <summary>Size of the controls with the setting Button size: Large.</summary>
        public const float LargeFactor = 1.2f;

        /// <summary>
        /// Centre of the large jump button from the edge of the safe area. It moves outwards, so that the large Spin Ring beside it still fits.
        /// </summary>
        public const float LargeJumpFromEdge = 178f;

        private readonly TouchControls _controls;
        private readonly InputNumbers _numbers;
        private readonly InputNumbers _normal;

        /// <summary>Creates the controls in their normal size, with the jump button at the right.</summary>
        /// <param name="controls">Stick and jump button of the kit.</param>
        /// <param name="numbers">
        /// The numbers that <paramref name="controls"/> reads. Large buttons change them, so they have to be a copy (see <see cref="Copy"/>) and
        /// not the asset of the project.
        /// </param>
        public ThumbControls(TouchControls controls, InputNumbers numbers)
        {
            _controls = controls ?? throw new ArgumentNullException(nameof(controls));
            _numbers = numbers ?? throw new ArgumentNullException(nameof(numbers));
            _normal = Copy(numbers);
        }

        /// <summary>Gets whether the controls have 120% of their size.</summary>
        public bool Large { get; private set; }

        /// <summary>Gets whether the jump button is at the left and the stick at the right.</summary>
        public bool JumpLeft { get; private set; }

        /// <summary>Gets the stick on x in [-1, 1]; positive is right on the screen, wherever the stick is.</summary>
        public float MoveX => JumpLeft ? -_controls.MoveX : _controls.MoveX;

        /// <summary>Gets the stick on y in [-1, 1]; positive is up on the screen.</summary>
        public float MoveY => _controls.MoveY;

        /// <summary>Copies the numbers of the project, so that they can be changed for this player.</summary>
        /// <param name="from">The numbers.</param>
        /// <returns>The copy.</returns>
        public static InputNumbers Copy(InputNumbers from)
        {
            if (from == null)
            {
                throw new ArgumentNullException(nameof(from));
            }

            return new InputNumbers
            {
                ReferenceWidth = from.ReferenceWidth,
                ReferenceHeight = from.ReferenceHeight,
                StickZoneFraction = from.StickZoneFraction,
                StickBaseDiameter = from.StickBaseDiameter,
                StickKnobDiameter = from.StickKnobDiameter,
                StickTravel = from.StickTravel,
                StickDeadZone = from.StickDeadZone,
                StickFullAt = from.StickFullAt,
                StickRestX = from.StickRestX,
                StickRestY = from.StickRestY,
                StickRestOpacity = from.StickRestOpacity,
                StickBaseInset = from.StickBaseInset,
                StickReturnTime = from.StickReturnTime,
                JumpDiameter = from.JumpDiameter,
                JumpZoneSize = from.JumpZoneSize,
                JumpCentreFromRight = from.JumpCentreFromRight,
                JumpCentreFromBottom = from.JumpCentreFromBottom,
                JumpPressedScale = from.JumpPressedScale,
                PauseDiameter = from.PauseDiameter,
                PauseHitSize = from.PauseHitSize,
                PauseLeft = from.PauseLeft,
                PauseTop = from.PauseTop
            };
        }

        /// <summary>Follows the settings. A change lets go of every finger: the control under it is no longer there.</summary>
        /// <param name="large">Setting Button size: Large.</param>
        /// <param name="jumpLeft">Setting Jump side: Left.</param>
        /// <returns>True when something changed.</returns>
        public bool Follow(bool large, bool jumpLeft)
        {
            if (large == Large && jumpLeft == JumpLeft)
            {
                return false;
            }

            Large = large;
            JumpLeft = jumpLeft;
            float factor = large ? LargeFactor : 1f;
            _numbers.StickBaseDiameter = factor * _normal.StickBaseDiameter;
            _numbers.StickKnobDiameter = factor * _normal.StickKnobDiameter;
            _numbers.StickTravel = factor * _normal.StickTravel;
            _numbers.StickBaseInset = factor * _normal.StickBaseInset;
            _numbers.JumpDiameter = factor * _normal.JumpDiameter;
            _numbers.JumpZoneSize = factor * _normal.JumpZoneSize;
            _numbers.JumpCentreFromRight = large ? LargeJumpFromEdge : _normal.JumpCentreFromRight;
            _controls.DropAll();
            return true;
        }

        /// <summary>A finger lands.</summary>
        /// <param name="finger">Its id.</param>
        /// <param name="x">Distance from the left edge of the safe area.</param>
        /// <param name="y">Distance from the bottom edge of the safe area.</param>
        /// <returns>What it landed on.</returns>
        public TouchZone Began(int finger, float x, float y)
        {
            return _controls.TouchBegan(finger, FromStickSide(x), y);
        }

        /// <summary>A finger moves.</summary>
        /// <param name="finger">Its id.</param>
        /// <param name="x">Distance from the left edge of the safe area.</param>
        /// <param name="y">Distance from the bottom edge of the safe area.</param>
        public void Moved(int finger, float x, float y)
        {
            _controls.TouchMoved(finger, FromStickSide(x), y);
        }

        private float FromStickSide(float x)
        {
            return JumpLeft ? _controls.Width - x : x;
        }
    }
}
