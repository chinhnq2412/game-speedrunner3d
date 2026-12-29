using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>What a timing lamp says. The numbers are those of the shader SR/Lamp.</summary>
    public enum LampSign
    {
        /// <summary>Its danger has not begun.</summary>
        Dark = 0,

        /// <summary>Aqua with a tick: a runner of the recommended level who enters now gets through.</summary>
        Go = 1,

        /// <summary>Amber with an hourglass: open, but too late to start.</summary>
        Late = 2,

        /// <summary>Coral with a cross: the danger acts.</summary>
        Stop = 3,

        /// <summary>Aqua with a double chevron: this belt carries a runner on.</summary>
        Helps = 4,

        /// <summary>Amber with a double chevron: this belt helps next.</summary>
        HelpsNext = 5
    }

    /// <summary>
    /// The faces of the timing lamps of a zone. They lie in one mesh, so they cost one draw, and they mean the same in every zone. Lamps with
    /// the same number say the same. In the last half second of coral an aqua ring fills round them, so that the player can start on the beat.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class LampFaces : MonoBehaviour
    {
        /// <summary>Seconds before the way opens in which the ring fills.</summary>
        public const float RingLasts = 0.5f;

        /// <summary>Most numbers that the shader knows.</summary>
        public const int Most = 12;

        // The sign and the ring go to the shader as one number: a full ring must not make the next sign of it.
        private const float FullRing = 0.99f;

        private static readonly int SaysId = Shader.PropertyToID("_Says");
        private static readonly int SaysTooId = Shader.PropertyToID("_SaysToo");
        private static readonly int SaysLastId = Shader.PropertyToID("_SaysLast");

        [Tooltip("Mesh with the faces, SR_Lamp.")]
        [SerializeField] private Renderer _faces;

        private readonly LampSign[] _signs = new LampSign[Most];
        private readonly float[] _rings = new float[Most];
        private Material _shown;

        /// <summary>Gets what the first lamp says.</summary>
        public LampSign Sign => _signs[0];

        /// <summary>Gets how full the ring of the first lamp is, 0 to 1.</summary>
        public float Ring01 => _rings[0];

        /// <summary>Sets the renderer. For the builder of the scene and for tests.</summary>
        /// <param name="faces">Mesh with the faces.</param>
        public void Configure(Renderer faces)
        {
            _faces = faces;
        }

        /// <summary>Gives what a lamp says.</summary>
        /// <param name="lamp">Its number from 0.</param>
        /// <returns>The sign.</returns>
        public LampSign SignOf(int lamp)
        {
            return _signs[lamp];
        }

        /// <summary>Gives how full the ring of a lamp is.</summary>
        /// <param name="lamp">Its number from 0.</param>
        /// <returns>0 to 1.</returns>
        public float RingOf(int lamp)
        {
            return _rings[lamp];
        }

        /// <summary>Gives how full the ring is.</summary>
        /// <param name="endsIn">Seconds until the way opens.</param>
        /// <returns>0 to 1.</returns>
        public static float RingAt(float endsIn)
        {
            return Mathf.Clamp01(1f - (endsIn / RingLasts));
        }

        /// <summary>Makes a material of their own, so that the asset stays as it is.</summary>
        public void Prepare()
        {
            _shown = new Material(_faces.sharedMaterial) { name = "Lamps by the clock", hideFlags = HideFlags.HideAndDontSave };
            _faces.sharedMaterial = _shown;
            for (int i = 0; i < Most; i++)
            {
                Set(i, LampSign.Dark, 0f);
            }

            Show();
        }

        /// <summary>Shows a state of the lamps with number 0, in a zone where all of them follow one clock.</summary>
        /// <param name="sign">What the lamps say.</param>
        /// <param name="ring01">How full the ring is, 0 to 1.</param>
        public void Show(LampSign sign, float ring01)
        {
            Set(0, sign, ring01);
            Show();
        }

        /// <summary>Notes the state of a lamp. <see cref="Show()"/> shows it.</summary>
        /// <param name="lamp">Its number from 0.</param>
        /// <param name="sign">What it says.</param>
        /// <param name="ring01">How full its ring is, 0 to 1.</param>
        public void Set(int lamp, LampSign sign, float ring01)
        {
            _signs[lamp] = sign;
            _rings[lamp] = ring01;
        }

        /// <summary>Shows what was noted.</summary>
        public void Show()
        {
            _shown.SetVector(SaysId, new Vector4(SaidBy(0), SaidBy(1), SaidBy(2), SaidBy(3)));
            _shown.SetVector(SaysTooId, new Vector4(SaidBy(4), SaidBy(5), SaidBy(6), SaidBy(7)));
            _shown.SetVector(SaysLastId, new Vector4(SaidBy(8), SaidBy(9), SaidBy(10), SaidBy(11)));
        }

        private float SaidBy(int lamp)
        {
            return (float)_signs[lamp] + (FullRing * _rings[lamp]);
        }

        private void OnDestroy()
        {
            if (_shown != null)
            {
                Destroy(_shown);
            }
        }
    }
}
