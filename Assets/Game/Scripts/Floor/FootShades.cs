using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The soft shades below the feet of all runners, in one mesh and one draw. The sun shadow of a runner falls behind the body;
    /// this shade shows where it touches the ground, tighter while a foot is down and wider and paler in the air.
    /// Once a rendered frame: <see cref="Begin"/>, <see cref="Add"/> for each drawn runner, <see cref="Show"/>.
    /// Nothing is created while the game runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FootShades : MonoBehaviour
    {
        /// <summary>Tavi, eight co-players and Klonk behind them.</summary>
        public const int Capacity = 10;

        private const float HalfSize = 0.72f;
        private const float AboveGround = 0.015f;
        private const float HighestJump = 3f;
        private const float WiderInAir = 0.35f;

        // The road ends 2,350 m from the origin of the world.
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 6000f);

        [Tooltip("Materials, written by the material builder.")]
        [SerializeField] private FloorArt _art;

        private readonly CardVertex[] _cards = new CardVertex[Capacity * 4];
        private Mesh _mesh;
        private MeshRenderer _shown;

        /// <summary>Shades of this frame.</summary>
        public int Count { get; private set; }

        /// <summary>Corners of the shades, four for each.</summary>
        public CardVertex[] Cards => _cards;

        /// <summary>Connects the materials when the component is made by code.</summary>
        /// <param name="art">Materials.</param>
        public void Connect(FloorArt art)
        {
            Release();
            _art = art;
        }

        /// <summary>Starts a frame without shades.</summary>
        public void Begin()
        {
            Count = 0;
        }

        /// <summary>Adds the shade of one runner. More than <see cref="Capacity"/> are left out.</summary>
        /// <param name="ground">World point of the ground below the runner.</param>
        /// <param name="slope">Climb of the road there in degrees.</param>
        /// <param name="above">Height of the feet above that point in metres.</param>
        /// <param name="footDown">1 when a foot is on the ground, 0 in the middle of a stride.</param>
        /// <param name="size">How many times as large as a runner the one is who casts it.</param>
        public void Add(Vector3 ground, float slope, float above, float footDown, float size = 1f)
        {
            float air = Math.Min(1f, Math.Max(0f, above / HighestJump));
            if (Count >= Capacity || air >= 1f)
            {
                return;
            }

            double climb = slope * Math.PI / 180.0;
            float half = size * HalfSize * (1f + (WiderInAir * air));
            Vector3 middle = ground + new Vector3(0f, AboveGround, 0f);
            var right = new Vector3(half, 0f, 0f);
            var along = new Vector3(0f, (float)Math.Sin(climb) * half, (float)Math.Cos(climb) * half);
            var colour = new Color32(255, 255, 255, (byte)(255f * (1f - air) * (1f - air)));
            ushort down = Pack.Half(Math.Min(1f, Math.Max(0f, footDown)) * (1f - air));
            int first = Count++ * 4;
            _cards[first] = Corner(middle - right - along, colour, 0f, 0f, down);
            _cards[first + 1] = Corner(middle - right + along, colour, 0f, 1f, down);
            _cards[first + 2] = Corner(middle + right + along, colour, 1f, 1f, down);
            _cards[first + 3] = Corner(middle + right - along, colour, 1f, 0f, down);
        }

        /// <summary>Draws the shades that were added.</summary>
        /// <exception cref="InvalidOperationException">There are no materials.</exception>
        public void Show()
        {
            Prepare();
            _shown.enabled = Count > 0;
            if (Count > 0)
            {
                _mesh.SetVertexBufferData(_cards, 0, 0, Count * 4, 0, MeshUpload.Trusted);
                MeshUpload.Show(_mesh, 0, Count * 6, Count * 4, Everywhere);
            }
        }

        /// <summary>Removes the mesh. The next <see cref="Show"/> builds it again.</summary>
        public void Release()
        {
            KeyFloor.Discard(_shown == null ? null : _shown.gameObject);
            KeyFloor.Discard(_mesh);
            _shown = null;
            _mesh = null;
            Count = 0;
        }

        private static CardVertex Corner(Vector3 at, Color32 colour, float u, float v, ushort down)
        {
            return new CardVertex { Position = at, Colour = colour, U = Pack.Half(u), V = Pack.Half(v), Seed = down };
        }

        private void OnDestroy()
        {
            Release();
        }

        private void Prepare()
        {
            if (_mesh != null)
            {
                return;
            }

            if (_art == null || _art.Shade == null)
            {
                throw new InvalidOperationException("FootShades has no FloorArt with a shade material");
            }

            _mesh = MeshUpload.Moving("Shades below the feet", Capacity * 4, MeshUpload.CardVertices(), SnowCards.Indices(Capacity), Everywhere);
            _shown = MeshUpload.Child(transform, "Shades below the feet", _mesh, _art.Shade);
        }
    }
}
