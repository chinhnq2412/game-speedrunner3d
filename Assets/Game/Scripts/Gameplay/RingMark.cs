using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The mark of a place on which something comes down: a coral ring that fills from its middle, and eight warn tabs round it, as round
    /// Klonk's boot. The one who throws knows the place from the start, so this ring never follows anybody.
    /// </summary>
    internal sealed class RingMark
    {
        private const int Tabs = 8;
        private const float Above = 0.04f, TabsOutside = 0.1f, FillDoneBefore = 0.1f;

        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int SizeId = Shader.PropertyToID("_Size");

        private readonly Transform[] _tabs = new Transform[Tabs];
        private readonly MeshRenderer[] _tabsShown = new MeshRenderer[Tabs];
        private readonly MeshFilter[] _forms = new MeshFilter[Tabs];
        private readonly MaterialPropertyBlock _block = new MaterialPropertyBlock();
        private readonly MeshRenderer _ring;
        private readonly Mesh[] _meshes;
        private readonly Vector4 _size;
        private readonly float _radius;
        private Vector3 _at;
        private float _rise;
        private bool _marked;
        private float _left;
        private float _length;
        private float _age;
        private float _rocks;

        /// <summary>Makes the ring and the tabs. They are not seen before the first mark.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="ring">SR_MarkRing.</param>
        /// <param name="tabs">Material with vertex colours, drawn after the snow.</param>
        /// <param name="parent">Parent, at the origin of the world.</param>
        /// <param name="radius">Radius of the place in metres.</param>
        public RingMark(PaletteData palette, Material ring, Material tabs, Transform parent, float radius)
        {
            _radius = radius;
            _size = ring.GetVector(SizeId);
            _meshes = new[]
            {
                KlonkView.MakeRing(), KlonkView.MakeTab(palette, WarnTab.Ink, WarnTab.Coral, WarnTab.Core), KlonkView.MakeTab(palette, WarnTab.ClearInk, WarnTab.ClearCoral, WarnTab.ClearCore)
            };
            _ring = SolidMesh.Place(parent, "Ring", _meshes[0], ring, false);
            _ring.enabled = false;
            for (int i = 0; i < Tabs; i++)
            {
                _tabsShown[i] = SolidMesh.Place(parent, "Warn tab", _meshes[1], tabs, false);
                _tabsShown[i].enabled = false;
                _tabs[i] = _tabsShown[i].transform;
                _forms[i] = _tabsShown[i].GetComponent<MeshFilter>();
            }
        }

        /// <summary>Gets whether the ring is on the floor.</summary>
        public bool Shown => _marked;

        /// <summary>Gets how far the tabs stand up, 0 to 1.</summary>
        public float TabsUp { get; private set; }

        /// <summary>Sets a value indicating whether the tabs have broader lines (setting "Clear dangers").</summary>
        public bool Clear
        {
            set
            {
                foreach (MeshFilter form in _forms)
                {
                    form.sharedMesh = _meshes[value ? 2 : 1];
                }
            }
        }

        /// <summary>Takes the mark away at once.</summary>
        public void Cut()
        {
            _marked = false;
            TabsUp = 0f;
        }

        /// <summary>Takes a fixed step.</summary>
        /// <param name="marked">Something is on its way to the place.</param>
        /// <param name="at">World point of the middle.</param>
        /// <param name="rise">Metres that the road climbs there for each metre of +Z: the ring lies on it, not in it.</param>
        /// <param name="left">Seconds until it is there.</param>
        /// <param name="lessMotion">Setting: the tabs stand still.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Record(bool marked, V3 at, float rise, float left, bool lessMotion, float dt)
        {
            if (marked && !_marked)
            {
                _length = left;
                _age = 0f;
                _rocks = 0f;
            }

            _marked = marked;
            _left = left;
            if (!marked)
            {
                TabsUp = Mathf.MoveTowards(Mathf.Min(1f, TabsUp), 0f, dt / WarnTab.Fold);
                return;
            }

            _at = new Vector3(at.X, at.Y, at.Z);
            _rise = rise;
            _age += dt;
            TabsUp = WarnTab.Up(_age, lessMotion);
            _rocks = WarnTab.Swings(_rocks, _age, left, lessMotion, dt);
        }

        /// <summary>Shows a picture.</summary>
        /// <param name="eye">World point of the camera. The tabs turn to it.</param>
        public void Present(Vector3 eye)
        {
            _ring.enabled = _marked;
            if (_marked)
            {
                _ring.transform.SetPositionAndRotation(_at + (Above * Vector3.up), Quaternion.Euler(-Mathf.Atan(_rise) * Mathf.Rad2Deg, 0f, 0f));
                _block.SetVector(SizeId, new Vector4(_radius, _size.y, _size.z, _size.w));
                _block.SetFloat(ProgressId, Mathf.Clamp01(1f - ((_left - FillDoneBefore) / Mathf.Max(0.01f, _length - FillDoneBefore))));
                _ring.SetPropertyBlock(_block);
            }

            bool shown = TabsUp > 0.01f;
            for (int i = 0; i < Tabs; i++)
            {
                _tabsShown[i].enabled = shown;
                if (shown)
                {
                    float angle = 2f * Mathf.PI * (i + 0.5f) / Tabs;
                    Vector3 at = _at + ((_radius + TabsOutside) * new Vector3(Mathf.Sin(angle), _rise * Mathf.Cos(angle), Mathf.Cos(angle)));
                    float facing = Mathf.Atan2(at.x - eye.x, at.z - eye.z) * Mathf.Rad2Deg;
                    _tabs[i].SetPositionAndRotation(at, Quaternion.Euler(0f, facing, WarnTab.Lean(_rocks, i % 2 == 1)));
                    _tabs[i].localScale = new Vector3(1f, TabsUp, 1f);
                }
            }
        }

        /// <summary>Frees the meshes. Call it when the owner goes.</summary>
        public void Release()
        {
            foreach (Mesh mesh in _meshes)
            {
                Object.Destroy(mesh);
            }
        }
    }
}
