using System;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// A short piece of a road that falls away, beside the first rows of that road: the only place where the player watches a whole fall from
    /// outside (zones-4-9/README.md section 4, zone 7). It has the keys and the light trays of the road, two in a row, and nobody walks on it. It
    /// shows what it is told and has a state texture of its own, so the keys of the floor know nothing of it.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FadeStrip : MonoBehaviour
    {
        /// <summary>Rows of the strip.</summary>
        public const int Rows = 15;

        /// <summary>Metres from one row to the next, and metres of the strip along the road and across it.</summary>
        public const float RowDepth = AreaParts.RowDepth, Length = Rows * RowDepth, Width = 4f;

        /// <summary>Where it begins: metres along its zone, and across from the middle of the zone, minus to the right. Not beside the plaza,
        /// for there is snow; here the road swings to the left and nothing but sky is below.</summary>
        public const float FromM = 12f, SideU = -12.5f;

        private const int Across = 2;

        // Half a narrow key of a road 4 m wide: from its edge to the middle of the seam between the two.
        private const float HalfU = 0.94f, HalfM = 0.88f;

        [Tooltip("Materials and data, written by the material builder.")]
        [SerializeField] private FloorArt _art;

        private readonly byte[] _texels = new byte[KeyStatePacker.Bytes];
        private readonly KeyLook[] _looks = new KeyLook[Rows * Across];
        private Texture2D _texture;
        private Material _material;
        private Mesh _mesh;
        private bool _dirty;

        /// <summary>Gets or sets materials and data. For the builder of the scene and for tests; set it before <see cref="Load"/>.</summary>
        public FloorArt Art
        {
            get => _art;
            set => _art = value;
        }

        /// <summary>Gets the renderer, or null before <see cref="Load"/>.</summary>
        public MeshRenderer Shown { get; private set; }

        /// <summary>Gets the number of triangles.</summary>
        public int Triangles { get; private set; }

        /// <summary>Builds the strip from a zone of the floor.</summary>
        /// <param name="floor">The floor, already built.</param>
        /// <param name="zone">The zone that falls away.</param>
        /// <param name="bridge">Its data.</param>
        public void Load(KeyFloor floor, AreaId zone, AreaData bridge)
        {
            Load(bridge, floor.Map.KeysOf(zone));
        }

        /// <summary>Builds the strip. Its first row begins at the place of this object, which looks along the road.</summary>
        /// <param name="bridge">Data of the zone that falls away.</param>
        /// <param name="keys">Its keys: the strip has the letters and the small unevenness of the first ones.</param>
        public void Load(AreaData bridge, KeyData keys)
        {
            if (_art == null || bridge == null || keys == null)
            {
                throw new InvalidOperationException("FadeStrip needs the art of the floor, the zone and its keys");
            }

            Unload();
            AreaData area = AreaOf(bridge);
            KeyData own = KeysOf(keys);
            var builder = new KeyMeshBuilder(_art.ReadKeycaps(), _art.ReadPalette());
            var lists = new MeshLists<KeyVertex>();
            for (int i = 0; i < own.count; i++)
            {
                _looks[i] = KeyLook.Of(area, own, i);
                var place = new KeyMeshBuilder.Place(area, own, i, i, _looks[i], null);
                int first = lists.Vertices.Count;
                builder.AddCap(lists, place, false, 0f);
                builder.AddSeam(lists, place, 0f, false);
                builder.AddTray(lists, place, first, false, 0f);
            }

            _texture = new Texture2D(KeyStatePacker.Width, KeyStatePacker.Height, TextureFormat.RGBA32, false, true)
            {
                name = "Key state of the strip",
                filterMode = FilterMode.Point,
                wrapMode = TextureWrapMode.Clamp,
                hideFlags = HideFlags.DontSave
            };
            _material = new Material(_art.KeyCap) { name = _art.KeyCap.name + " strip", hideFlags = HideFlags.DontSave };
            _material.SetTexture(KeyFloor.StateId, _texture);
            _material.EnableKeyword(KeyFloor.Moves);
            _mesh = MeshUpload.Keys("Fade strip", lists, true, 0f, MeshUpload.Fall);
            Triangles = lists.TriangleCount;
            Shown = MeshUpload.Child(transform, "Fade strip", _mesh, _material);
            Shown.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            Shown.receiveShadows = true;
            Shown.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            Shown.shadowCastingMode = ShadowCastingMode.Off;
            Shown.enabled = true;
            for (int row = 0; row < Rows; row++)
            {
                Drop(row, 0f, 0f);
            }

            // The texture is new, whatever the rows were before.
            _dirty = true;
            Present();
        }

        /// <summary>Tells how far a row is.</summary>
        /// <param name="row">Index from 0.</param>
        /// <param name="shake">How strongly it shakes, 0 to 1.</param>
        /// <param name="drop">Share of the fall that is over, 0 to 1.</param>
        public void Drop(int row, float shake, float drop)
        {
            for (int i = row * Across; i < (row + 1) * Across; i++)
            {
                KeyState state = KeyStatePacker.Compose(_looks[i], KeyVisual.Idle, 0f, 0f, 0f, 0f);
                state.Shake = shake;
                state.Drop = drop;
                _dirty |= KeyStatePacker.Write(_texels, i, state);
            }
        }

        /// <summary>Tells how far a row is now, as the shader reads it.</summary>
        /// <param name="row">Index from 0.</param>
        /// <returns>The state of its first key.</returns>
        public KeyState StateOf(int row)
        {
            return KeyStatePacker.Read(_texels, row * Across);
        }

        /// <summary>Hands the rows to the picture. Call it once a picture; it costs nothing while no row moves.</summary>
        public void Present()
        {
            if (_dirty && _texture != null)
            {
                _texture.GetPixelData<byte>(0).CopyFrom(_texels);
                _texture.Apply(false);
                _dirty = false;
            }
        }

        /// <summary>The strip as an area of its own. For <see cref="Load(AreaData, KeyData)"/> and for tests.</summary>
        /// <param name="bridge">Data of the zone that falls away.</param>
        /// <returns>An area with one part that fades.</returns>
        public static AreaData AreaOf(AreaData bridge)
        {
            var section = new FadeSectionData { from = 0f, to = Length };
            return new AreaData
            {
                id = bridge.id,
                length = Length,
                width = Width,
                keyFactor = bridge.keyFactor,
                palette = bridge.palette,
                parts = new[] { new PartData { m = new[] { 0f, Length }, width = Width, rows = new string('A', Rows), open = true, palette = string.Empty } },
                fade = new FadeData { wait = bridge.fade.wait, speed = bridge.fade.speed, touched = bridge.fade.touched, back = bridge.fade.back, sections = new[] { section } }
            };
        }

        /// <summary>The keys of the strip, left and right in turn: equal ones in two straight columns. For tests too.</summary>
        /// <param name="bridge">Keys of the zone that falls away, for letters and small unevenness.</param>
        /// <returns>The keys.</returns>
        public static KeyData KeysOf(KeyData bridge)
        {
            const int Count = Rows * Across;
            var keys = new KeyData
            {
                schema = bridge.schema,
                area = bridge.area,
                seed = bridge.seed,
                count = Count,
                m = new float[Count],
                u = new float[Count],
                halfM = new float[Count],
                halfU = new float[Count],
                bend = new float[Count],
                turn = new float[Count],
                tiltM = new float[Count],
                tiltU = new float[Count],
                lift = new float[Count],
                kind = new int[Count],
                glyph = new int[Count]
            };
            int from = 0;
            for (int i = 0; i < Count; i++, from++)
            {
                // Letters and unevenness of narrow keys, but not of the first row, which lies level with the plaza.
                while (bridge.kind[from] != KeyKind.Step || bridge.m[from] < AreaParts.RowDepth)
                {
                    from++;
                }

                keys.m[i] = ((i / Across) + 0.5f) * AreaParts.RowDepth;
                keys.u[i] = ((0.5f * Width) - HalfU) * (i % Across == 0 ? 1f : -1f);
                keys.halfM[i] = HalfM;
                keys.halfU[i] = HalfU;
                keys.turn[i] = bridge.turn[from];
                keys.tiltM[i] = bridge.tiltM[from];
                keys.tiltU[i] = bridge.tiltU[from];
                keys.lift[i] = bridge.lift[from];
                keys.kind[i] = bridge.kind[from];
                keys.glyph[i] = bridge.glyph[from];
            }

            return keys;
        }

        private void Unload()
        {
            if (Shown != null)
            {
                KeyFloor.Discard(Shown.gameObject);
            }

            KeyFloor.Discard(_mesh);
            KeyFloor.Discard(_material);
            KeyFloor.Discard(_texture);
        }

        private void OnDestroy()
        {
            Unload();
        }
    }
}
