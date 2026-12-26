using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The Spin Ring around a runner: a hoop of 2.4 m with two round cream rims, twelve slim rungs with open gaps and amber lamps
    /// (ART_DIRECTION.md, concept 04). It unfolds in 0.5 s and then turns as fast as the runner runs. In a bay the base of the bay
    /// carries it; on the keys it brings two rails with rollers of its own. The meshes are made once from code.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpinHoop : MonoBehaviour
    {
        private const float Radius = 1.2f;
        private const float HalfWidth = 0.62f;
        private const float RimThick = 0.13f;
        private const float RungDeep = 0.075f, RungThick = 0.035f;
        private const float LampRadius = 0.07f;
        private const float FoldTime = 0.18f;
        private const float SunkInSnow = 0.05f;
        private const int Pieces = 28;
        private const int Rungs = 12;

        // The two rails on the floor, outside the rims, and the rollers on which these turn.
        private const float RailAside = 0.17f, RailHigh = 0.09f, RailHalf = 1.05f, RailRadius = 0.075f;
        private const float RollerAt = 0.9f, RollerHigh = 0.15f, RollerRadius = 0.12f, RollerHalf = 0.09f;

        [Tooltip("SR_VertexLit.")]
        [SerializeField] private Material _material;

        private MeshRenderer _shown;
        private MeshRenderer _stand;
        private Mesh _mesh;
        private Mesh _standMesh;
        private Vector3 _floor;
        private bool _onFloor;
        private float _open;
        private float _angle;

        /// <summary>Gets how far the hoop is open, 0 to 1.</summary>
        public float Open => _open;

        /// <summary>Sets the material. For the builder of the scene and for tests.</summary>
        /// <param name="material">Material with vertex colours.</param>
        public void Configure(Material material)
        {
            _material = material;
        }

        /// <summary>Makes the hoop. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <exception cref="MissingReferenceException">The material is missing.</exception>
        public void Prepare(PaletteData palette)
        {
            if (_material == null)
            {
                throw new MissingReferenceException(name + " needs the material SR_VertexLit.");
            }

            _mesh = MakeHoop(palette);
            _shown = SolidMesh.Place(transform, "Spin Ring", _mesh, _material, false);
            _shown.enabled = false;
            _standMesh = MakeStand(palette);
            _stand = SolidMesh.Place(transform, "Spin Ring rails", _standMesh, _material, false);
            _stand.enabled = false;
        }

        /// <summary>Shows the hoop around a runner, or folds it away.</summary>
        /// <param name="turning">The runner is in its Spin Ring.</param>
        /// <param name="ringTime">Seconds in the ring.</param>
        /// <param name="feet">World point of the runner.</param>
        /// <param name="yaw">Its heading in degrees.</param>
        /// <param name="speed">Its top speed in m/s.</param>
        /// <param name="inBay">The base of a bay carries it, so it needs no rails.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(bool turning, float ringTime, Vector3 feet, float yaw, float speed, bool inBay, float dt)
        {
            if (_shown == null || (!turning && _open <= 0f))
            {
                return;
            }

            float unfold = Mathf.Clamp01(ringTime / RunnerMotion.RingUnfold);
            _open = turning ? unfold : Mathf.MoveTowards(_open, 0f, dt / FoldTime);
            _shown.enabled = _open > 0.01f;
            if (turning)
            {
                // The floor of the hoop runs towards the camera, as a treadmill does.
                _angle = Mathf.Repeat(_angle + speed / Radius * Mathf.Rad2Deg * dt * (unfold < 1f ? 0f : 1f), 360f);
                transform.position = feet + (Radius - SunkInSnow) * Vector3.up;
                _floor = feet;
                _onFloor = !inBay;
            }

            // A little too far and back again, like a spring.
            float size = _open * (1f + 0.5f * Mathf.Sin(Mathf.PI * _open) * (1f - _open));
            Quaternion heading = Quaternion.Euler(0f, yaw, 0f);
            transform.rotation = heading * Quaternion.Euler(_angle, 0f, 0f);
            transform.localScale = Mathf.Max(0.01f, size) * Vector3.one;
            _stand.enabled = _shown.enabled && _onFloor;
            _stand.transform.SetPositionAndRotation(_floor, heading);
        }

        private static Mesh MakeHoop(PaletteData palette)
        {
            var solid = new SolidMesh();
            Color32 lamp = palette.Colour("amber");
            lamp.a = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                solid.Hoop(new Vector3(side * HalfWidth, 0f, 0f), Radius, RimThick, Pieces, palette.Colour("cream"));
            }

            for (int i = 0; i < Rungs; i++)
            {
                Quaternion turn = Quaternion.Euler(360f * i / Rungs, 0f, 0f);
                solid.Box(turn * new Vector3(0f, Radius, 0f), new Vector3(2f * HalfWidth, RungThick, RungDeep), turn, palette.Colour("indigo"));
                Vector3 between = Quaternion.Euler(360f * (i + 0.5f) / Rungs, 0f, 0f) * new Vector3(0f, Radius, 0f);
                for (int side = -1; side <= 1; side += 2)
                {
                    solid.Lamp(between + side * (HalfWidth + 0.4f * RimThick) * Vector3.right, side * Vector3.right, LampRadius, lamp);
                }
            }

            return solid.Build("Spin Ring");
        }

        // Two rails beside the rims with two rollers each, as under the rings of the bays.
        private static Mesh MakeStand(PaletteData palette)
        {
            var solid = new SolidMesh();
            for (int side = -1; side <= 1; side += 2)
            {
                float x = side * (HalfWidth + RailAside);
                solid.Rod(new Vector3(x, RailHigh, -RailHalf), new Vector3(x, RailHigh, RailHalf), RailRadius, palette.Colour("violet"));
                for (int end = -1; end <= 1; end += 2)
                {
                    float z = end * RollerAt;
                    solid.Rod(new Vector3(x, RailHigh, z), new Vector3(x - side * 0.05f, RollerHigh, z), 0.05f, palette.Colour("violet"));
                    var middle = new Vector3(side * HalfWidth, RollerHigh, z);
                    solid.Rod(middle - RollerHalf * Vector3.right, middle + RollerHalf * Vector3.right, RollerRadius, palette.Colour("amber"));
                }
            }

            return solid.Build("Spin Ring rails");
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in new[] { _mesh, _standMesh })
            {
                if (mesh != null)
                {
                    Destroy(mesh);
                }
            }
        }
    }
}
