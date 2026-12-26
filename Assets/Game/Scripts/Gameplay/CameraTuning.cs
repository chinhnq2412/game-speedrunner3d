using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The feel of the camera that a person may turn in the Inspector: the picture at a knock-out, the shake at a stomp and the way
    /// it keeps out of walls. Distance, height, field of view and the steps on a plaza and at an arrival are design numbers and
    /// stay in <see cref="Domain.CameraRules"/>, where tests hold them.
    /// </summary>
    [CreateAssetMenu(menuName = "Speed Runner/Camera Tuning", fileName = "SR_CameraTuning")]
    public sealed class CameraTuning : ScriptableObject
    {
        [Header("Aim")]
        [Tooltip("Metres above the keys of the point at which the camera looks. The pitch never leaves the 10 to 35 degrees of the design.")]
        [SerializeField, Range(0f, 2f)] private float _aimHeight = 1.2f;

        [Header("Drag")]
        [Tooltip("Factor on top of the camera speed of the settings.")]
        [SerializeField, Range(0.25f, 3f)] private float _dragFactor = 1f;

        [Header("Knock-out")]
        [Tooltip("Where Tavi lies in the picture: 0 is the left edge, 1 the right one.")]
        [SerializeField, Range(0.2f, 0.5f)] private float _knockOutPlace = 1f / 3f;
        [Tooltip("Width of the result panel with its margin, in pixels of the 1080 high canvas. The cause stays left of it.")]
        [SerializeField, Range(0f, 1200f)] private float _panelWidth = 996f;
        [Tooltip("Largest turn in degrees.")]
        [SerializeField, Range(0f, 90f)] private float _knockOutTurn = 60f;

        [Header("Stomp")]
        [Tooltip("Way of the shake in metres right beside the boot.")]
        [SerializeField, Range(0f, 0.4f)] private float _shakeSize = 0.12f;
        [SerializeField, Range(0.05f, 1f)] private float _shakeSeconds = 0.25f;
        [Tooltip("From this distance on nothing shakes.")]
        [SerializeField, Range(1f, 60f)] private float _shakeReach = 24f;

        [Header("Walls")]
        [Tooltip("Things the camera does not go through.")]
        [SerializeField] private LayerMask _walls;
        [SerializeField, Range(0.05f, 1f)] private float _wallRadius = 0.3f;
        [Tooltip("Seconds until the camera is back at its place behind a wall.")]
        [SerializeField, Range(0f, 2f)] private float _wallReturn = 0.45f;

        /// <summary>Gets the metres above the keys of the point at which the camera looks.</summary>
        public float AimHeight => _aimHeight;

        /// <summary>Gets the factor of a drag.</summary>
        public float DragFactor => _dragFactor;

        /// <summary>Gets the place of Tavi in the picture of a knock-out, from the left.</summary>
        public float KnockOutPlace => _knockOutPlace;

        /// <summary>Gets the width of the result panel in canvas pixels.</summary>
        public float PanelWidth => _panelWidth;

        /// <summary>Gets the largest turn at a knock-out in degrees.</summary>
        public float KnockOutTurn => _knockOutTurn;

        /// <summary>Gets the way of the shake in metres.</summary>
        public float ShakeSize => _shakeSize;

        /// <summary>Gets the length of the shake in seconds.</summary>
        public float ShakeSeconds => _shakeSeconds;

        /// <summary>Gets the distance from which on nothing shakes.</summary>
        public float ShakeReach => _shakeReach;

        /// <summary>Gets the layers the camera does not go through.</summary>
        public int Walls => _walls;

        /// <summary>Gets the radius of the camera against walls.</summary>
        public float WallRadius => _wallRadius;

        /// <summary>Gets the seconds the camera needs to come back from a wall.</summary>
        public float WallReturn => _wallReturn;

        // A new asset gets the layer of the project settings; its number is not known to the initializer above.
        private void OnEnable()
        {
            if (_walls == 0)
            {
                _walls = LayerMask.GetMask("CameraBlocker");
            }
        }
    }
}
