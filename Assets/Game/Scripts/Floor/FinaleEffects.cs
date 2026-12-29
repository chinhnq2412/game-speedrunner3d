using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Fireworks and coloured paper at the finish, and the light of a beacon that comes on. <see cref="FinaleSource"/> decides what starts, this
    /// component draws it: one mesh, one draw, and nothing at all while nothing is in the air. Nothing is created while the game runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FinaleEffects : MonoBehaviour
    {
        // The road ends 2,374 m from the origin of the world.
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 6000f);

        [Tooltip("SR_Picture: SR/Particle with tex-vfx.png and without light.")]
        [SerializeField] private Material _picture;
        [Tooltip("Gives the colours.")]
        [SerializeField] private FloorArt _art;

        private FinaleSource _source;
        private FinaleCards _cards;
        private Mesh _mesh;
        private MeshRenderer _shown;
        private bool _lessMotion;

        /// <summary>Pieces that were drawn last.</summary>
        public int ShownPieces => _cards == null ? 0 : _cards.Count;

        /// <summary>The simulation, for tests. Null before <see cref="Prepare"/>.</summary>
        public FinaleSource Source => _source;

        /// <summary>Gets or sets the setting "Less motion": few pieces, and slow ones.</summary>
        public bool LessMotion
        {
            get => _lessMotion;
            set
            {
                _lessMotion = value;
                if (_source != null)
                {
                    _source.LessMotion = value;
                }
            }
        }

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="picture">SR_Picture.</param>
        /// <param name="art">Gives the colours.</param>
        public void Configure(Material picture, FloorArt art)
        {
            _picture = picture;
            _art = art;
        }

        /// <summary>Makes the mesh. Call it once, before the first picture, so that nothing is made in the middle of a run.</summary>
        /// <exception cref="MissingReferenceException">A reference is missing.</exception>
        public void Prepare()
        {
            if (_source != null)
            {
                return;
            }

            if (_picture == null || _art == null)
            {
                throw new MissingReferenceException("FinaleEffects needs SR_Picture and the FloorArt. Build the world again.");
            }

            _source = new FinaleSource(_art.ReadPalette()) { LessMotion = _lessMotion };
            _cards = new FinaleCards(FinaleSource.Most);
            _mesh = MeshUpload.Moving("Finish effects", FinaleSource.Most * 4, MeshUpload.CardVertices(), SnowCards.Indices(FinaleSource.Most), Everywhere);
            _shown = MeshUpload.Child(transform, "Finish effects", _mesh, _picture);
        }

        /// <summary>Sends a rocket up; at its top a firework opens.</summary>
        /// <param name="from">World point where it starts.</param>
        /// <param name="high">Metres that it rises.</param>
        public void Launch(V3 from, float high)
        {
            Prepare();
            _source.Launch(Point(from), high);
        }

        /// <summary>Lets coloured paper rain down once.</summary>
        /// <param name="at">World point on the ground in its middle.</param>
        /// <param name="half">Metres to each side of it.</param>
        public void Rain(V3 at, float half)
        {
            Prepare();
            _source.Rain(Point(at), half);
        }

        /// <summary>The light round the lamp of a beacon that comes on. Its face is switched by its LampFaces.</summary>
        /// <param name="at">World point of the middle of the lamp.</param>
        /// <param name="size">Size of the beacon, 1 beside the road.</param>
        public void Light(V3 at, float size = 1f)
        {
            Prepare();
            _source.Light(Point(at), size);
        }

        /// <summary>Fireworks one after another and rain of paper, for as long as is asked.</summary>
        /// <param name="sky">World point in the middle of the fireworks.</param>
        /// <param name="skyHalf">Metres to each side of it.</param>
        /// <param name="ground">World point on the ground in the middle of the paper.</param>
        /// <param name="groundHalf">Metres to each side of it.</param>
        /// <param name="seconds">How long new ones start.</param>
        public void Celebrate(V3 sky, float skyHalf, V3 ground, float groundHalf, float seconds)
        {
            Prepare();
            _source.Celebrate(Point(sky), skyHalf, Point(ground), groundHalf, seconds);
        }

        /// <summary>Starts nothing new any more. What is in the air stays there until its end.</summary>
        public void Rest()
        {
            _source?.Rest();
        }

        /// <summary>Removes everything at once. After Tavi was put somewhere else.</summary>
        public void Cut()
        {
            _source?.Clear();
        }

        /// <summary>Moves everything on and shows it. Call it once a picture; with 0 seconds all stands still, as in a pause.</summary>
        /// <param name="camera">World point of the camera.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(V3 camera, float dt)
        {
            if (_source == null)
            {
                return;
            }

            _source.Tick(dt);
            _cards.Write(_source.Pool, Point(camera));
            _shown.enabled = _cards.Count > 0;
            if (_cards.Count > 0)
            {
                _mesh.SetVertexBufferData(_cards.Vertices, 0, 0, _cards.Count * 4, 0, MeshUpload.Trusted);
                MeshUpload.Show(_mesh, 0, _cards.Count * 6, _cards.Count * 4, Everywhere);
            }
        }

        private static Vector3 Point(V3 at)
        {
            return new Vector3(at.X, at.Y, at.Z);
        }

        private void OnDestroy()
        {
            KeyFloor.Discard(_mesh);
        }
    }
}
