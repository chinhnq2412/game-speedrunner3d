using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The soft dark shades on the deck below the bolsters that swing across it, in one mesh and one draw. They are the cue for the jump of a
    /// runner: right under a pad, wider and paler the higher it hangs, and cut off at the edges of the deck, for nothing lies beside it.
    /// Once a rendered frame: <see cref="Begin"/>, <see cref="Add"/> for each pad, <see cref="Show"/>.
    /// Nothing is created while the game runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SwingShades : MonoBehaviour
    {
        /// <summary>Six groups of four pads.</summary>
        public const int Capacity = 24;

        // A round end, the straight middle and the other round end.
        private const int Pieces = 3;

        // Half of the width of a shade below a pad at its lowest, how much wider it is at the height where it is gone, and that height above
        // the lowest one.
        private const float HalfWidth = 1.3f, WiderAbove = 0.6f, GoneAbove = 6f;

        // The round ends begin inside the pad and reach a little beyond it.
        private const float EndInside = 0.7f, EndBeyond = 0.45f;

        private const float AboveGround = 0.02f, Strongest = 0.8f;

        // The road ends 2,350 m from the origin of the world.
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 6000f);

        [Tooltip("Materials, written by the material builder.")]
        [SerializeField] private FloorArt _art;

        private readonly CardVertex[] _cards = new CardVertex[Capacity * Pieces * 4];
        private float _steep;
        private Mesh _mesh;
        private MeshRenderer _shown;

        /// <summary>Gets the number of shades of this frame.</summary>
        public int Count { get; private set; }

        /// <summary>Gets the corners of the shades, twelve for each.</summary>
        public CardVertex[] Cards => _cards;

        /// <summary>Connects the materials. For the builder of the scene and for tests.</summary>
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

        /// <summary>Adds the shade of one pad. One that hangs beside the deck or too high has none.</summary>
        /// <param name="road">World point of the middle of the deck below the axle, at the middle of the pad.</param>
        /// <param name="across">Metres from there to the pad along world X.</param>
        /// <param name="above">Metres of the pad above its lowest place.</param>
        /// <param name="halfAlong">Half of the length of the pad.</param>
        /// <param name="deckHalf">Half of the width of the deck.</param>
        /// <param name="steep">Metres that the deck goes up for each metre along world Z.</param>
        public void Add(Vector3 road, float across, float above, float halfAlong, float deckHalf, float steep = 0f)
        {
            float high = Math.Min(1f, Math.Max(0f, above / GoneAbove));
            float half = HalfWidth * (1f + (WiderAbove * high));
            float left = Math.Max(-deckHalf, across - half);
            float right = Math.Min(deckHalf, across + half);
            if (Count >= Capacity || high >= 1f || right <= left)
            {
                return;
            }

            // No red: it belongs to a danger, and SR/Shade makes it stronger with the setting "Clear dangers".
            var colour = new Color32(0, 255, 255, (byte)(255f * Strongest * (1f - high)));
            ushort tight = Pack.Half(1f - high);
            ushort fromU = Pack.Half((left - across + half) / (2f * half));
            ushort toU = Pack.Half((right - across + half) / (2f * half));
            Vector3 ground = road + new Vector3(0f, AboveGround, 0f);
            _steep = steep;
            float end = halfAlong + EndBeyond;
            float inside = halfAlong - EndInside;
            int first = Count * Pieces * 4;
            Piece(first, ground, left, right, -end, -inside, fromU, toU, 0f, 0.5f, colour, tight);
            Piece(first + 4, ground, left, right, -inside, inside, fromU, toU, 0.5f, 0.5f, colour, tight);
            Piece(first + 8, ground, left, right, inside, end, fromU, toU, 0.5f, 1f, colour, tight);
            Count++;
        }

        /// <summary>Draws the shades that were added.</summary>
        /// <exception cref="InvalidOperationException">There are no materials.</exception>
        public void Show()
        {
            Prepare();
            _shown.enabled = Count > 0;
            if (Count > 0)
            {
                int cards = Count * Pieces;
                _mesh.SetVertexBufferData(_cards, 0, 0, cards * 4, 0, MeshUpload.Trusted);
                MeshUpload.Show(_mesh, 0, cards * 6, cards * 4, Everywhere);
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

        private void Piece(int first, Vector3 ground, float left, float right, float near, float far, ushort fromU, ushort toU, float fromV, float toV, Color32 colour, ushort tight)
        {
            _cards[first] = Corner(ground, left, near, fromU, fromV, colour, tight);
            _cards[first + 1] = Corner(ground, left, far, fromU, toV, colour, tight);
            _cards[first + 2] = Corner(ground, right, far, toU, toV, colour, tight);
            _cards[first + 3] = Corner(ground, right, near, toU, fromV, colour, tight);
        }

        private CardVertex Corner(Vector3 ground, float x, float z, ushort u, float v, Color32 colour, ushort tight)
        {
            return new CardVertex { Position = ground + new Vector3(x, _steep * z, z), Colour = colour, U = u, V = Pack.Half(v), Seed = tight };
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
                throw new InvalidOperationException("SwingShades has no FloorArt with a shade material");
            }

            _mesh = MeshUpload.Moving("Shades below the bolsters", Capacity * Pieces * 4, MeshUpload.CardVertices(), SnowCards.Indices(Capacity * Pieces), Everywhere);
            _shown = MeshUpload.Child(transform, "Shades below the bolsters", _mesh, _art.Shade);
        }
    }
}
