using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The key floor of the whole road with the snow around it. <see cref="Load"/> builds the meshes once, in Play Mode and for
    /// captures alike; they are never saved. Afterwards only a small texture changes: two texels for each key that moves.
    /// It shows; it never decides anything. A key number holds until the next <see cref="Load"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KeyFloor : MonoBehaviour, IKeyFloor
    {
        private const float BankRiseTime = 0.15f;

        /// <summary>Metres that the Bank pad sinks while a runner stands on it.</summary>
        public const float BankDepth = 0.07f;

        private const float TrackSteps = 24f;
        private const int NoKey = -1;

        private static readonly string[] LevelNames = { " close", " near", " middle" };
        private static readonly int StateId = Shader.PropertyToID("_SRKeyState");
        private static readonly int RunnerId = Shader.PropertyToID("_SRRunner");
        private static readonly int LetterId = Shader.PropertyToID("_SRLetter");

        [Tooltip("Materials and data, written by the material builder.")]
        [SerializeField] private FloorArt _art;
        [Tooltip("Also build the open snow and the drifts around the road.")]
        [SerializeField] private bool _buildGround = true;

        private readonly Group[] _groups = new Group[KeyMap.GroupCount];
        private readonly List<Piece> _pieces = new List<Piece>();
        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private readonly TrackMarks _tracks = new TrackMarks();
        private readonly KeyVisual[] _visual = new KeyVisual[KeyMap.KeySpace];
        private readonly float[] _strength = new float[KeyMap.KeySpace];
        private readonly bool[] _threat = new bool[KeyMap.KeySpace];
        private readonly float[] _dwell = new float[AreaSpace.AreaCount];
        private readonly float[] _dwellGoal = new float[AreaSpace.AreaCount];
        private readonly List<int> _threats = new List<int>();
        private readonly List<int> _found = new List<int>();
        private readonly List<float> _distances = new List<float>();
        private KeyPressSim _sim;
        private KeyMap _map;
        private float _trackClock;

        /// <summary>Materials and data. Set it before <see cref="Load"/> when the component is made by code.</summary>
        public FloorArt Art
        {
            get => _art;
            set => _art = value;
        }

        /// <summary>Whether <see cref="Load"/> also builds the open snow and the drifts around the road.</summary>
        public bool BuildGround
        {
            get => _buildGround;
            set => _buildGround = value;
        }

        /// <summary>Setting "Less motion": a stomp sends no wave through the keys. Steps still press and light their key.</summary>
        public bool LessMotion { get; set; }

        /// <summary>The numbered keys, or null before <see cref="Load"/>.</summary>
        public KeyMap Map => _map;

        /// <summary>World point of Tavi at the last <see cref="Present"/>.</summary>
        public Vector3 Runner { get; private set; }

        /// <summary>Triangles of all key chunks that are switched on now, without the strip. For tests and captures.</summary>
        public int ShownTriangles { get; private set; }

        /// <inheritdoc/>
        public void Load(IReadOnlyList<AreaData> areas, IReadOnlyList<KeyData> keys)
        {
            if (_art == null)
            {
                throw new InvalidOperationException("KeyFloor has no FloorArt");
            }

            _art.Check();
            Unload();
            PaletteData palette = _art.ReadPalette();
            _map = new KeyMap(new AreaSpace(areas), keys);
            _sim = new KeyPressSim(KeyMap.KeySpace);
            var plan = new FloorPlan(_map, _art.ReadKeycaps(), palette);
            BuildGroups();
            BuildKeys(plan);
            BuildDecks(palette);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                for (int k = 0; k < _map.CountOf((AreaId)i); k++)
                {
                    Show(_map.KeyOf((AreaId)i, k));
                }
            }

            Present(default, 0f);
        }

        /// <inheritdoc/>
        public int FindKey(AreaId area, float x, float z)
        {
            return _map == null ? NoKey : _map.Find(area, x, z);
        }

        /// <inheritdoc/>
        public void Press(int key, float depth = 0.07f, bool glow = true)
        {
            if (_map == null || !_map.TryResolve(key, out _, out _))
            {
                return;
            }

            int gaveWay = _sim.Press(key, depth, glow);
            Show(gaveWay);
            Show(key);
        }

        /// <summary>Leaves the track of a step around a key. Call it together with <see cref="Press"/> for a step on the ground.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="rank">Whose step it is.</param>
        public void Track(int key, RunnerRank rank)
        {
            if (_map == null || !_map.TryResolve(key, out AreaId area, out int index) || _map.LookOf(area, index).Paint == CapPaint.Bank)
            {
                return;
            }

            Show(_tracks.Add(key, rank == RunnerRank.Tavi));
            Show(key);
        }

        /// <inheritdoc/>
        public void SetVisual(int key, KeyVisual visual, float strength)
        {
            if (_map == null || !_map.TryResolve(key, out _, out _))
            {
                return;
            }

            _visual[key] = visual;
            _strength[key] = Mathf.Clamp01(strength);
            Show(key);
        }

        /// <inheritdoc/>
        public void SetMarks(IReadOnlyList<MarkArea> marks)
        {
            if (_map == null)
            {
                return;
            }

            _found.Clear();
            for (int i = 0; marks != null && i < marks.Count; i++)
            {
                MarkArea mark = marks[i];
                _map.Collect(mark, _found);
            }

            // Only keys that enter or leave a mark are written again.
            foreach (int key in _threats)
            {
                _threat[key] = false;
            }

            foreach (int key in _found)
            {
                _threat[key] = true;
            }

            foreach (int key in _threats)
            {
                Show(key);
            }

            foreach (int key in _found)
            {
                Show(key);
            }

            _threats.Clear();
            _threats.AddRange(_found);
        }

        /// <inheritdoc/>
        public void SetDwell(AreaId plaza, float progress)
        {
            _dwellGoal[(int)plaza] = Mathf.Clamp01(progress);
        }

        /// <inheritdoc/>
        public void Wave(V3 centre, float radius, float speed, float depth)
        {
            if (_map == null || LessMotion || speed <= 0f || !_map.Space.TryFind(centre.Z, out AreaId area))
            {
                return;
            }

            _found.Clear();
            _distances.Clear();
            _map.Within(area, centre.X, centre.Z, radius, _found, _distances);
            for (int i = 0; i < _found.Count; i++)
            {
                _sim.Ripple(_found[i], depth * (1f - (0.5f * _distances[i] / radius)), _distances[i] / speed);
            }
        }

        /// <inheritdoc/>
        public void Tick(float dt)
        {
            if (_map == null)
            {
                return;
            }

            _sim.Tick(dt);
            for (int i = 0; i < _sim.EndedCount; i++)
            {
                Show(_sim.EndedAt(i));
            }

            for (int i = 0; i < _sim.Count; i++)
            {
                Show(_sim.KeyAt(i));
            }

            TickBanks(dt);
            _tracks.Tick(dt);

            // A track fades over seconds; writing it a few times a second is enough.
            _trackClock += dt;
            if (_trackClock >= TrackMarks.OwnLife / TrackSteps)
            {
                _trackClock = 0f;
                for (int i = 0; i < _tracks.Count; i++)
                {
                    Show(_tracks.KeyAt(i));
                }

                _tracks.Sweep();
            }
        }

        /// <inheritdoc/>
        public void Present(V3 runner, float runnerSpeed)
        {
            Runner = new Vector3(runner.X, runner.Y, runner.Z);
            Shader.SetGlobalVector(RunnerId, Runner);
            Shader.SetGlobalVector(LetterId, new Vector4(KeyLod.LetterStrength(runnerSpeed), KeyLod.LettersFadeFrom, KeyLod.LettersFadeTo, 0f));
            int firstFar = _pieces.Count;
            ShownTriangles = 0;
            for (int i = 0; i < _pieces.Count; i++)
            {
                Piece piece = _pieces[i];
                int level = piece.Chunk.LevelFor(runner.X, runner.Z);
                piece.Show(level);
                ShownTriangles += level == KeyLod.Strip ? 0 : piece.Triangles[level];
                firstFar = level == KeyLod.Strip && i < firstFar ? i : firstFar;
            }

            foreach (Group group in _groups)
            {
                group?.Present(firstFar);
            }
        }

        /// <summary>Middle and half sides of a key as world vectors, for snow that comes out of its seams.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="rim">The key's rectangle.</param>
        /// <returns>False when there is no such key.</returns>
        public bool TryGetRim(int key, out SnowRim rim)
        {
            rim = default;
            if (_map == null || !_map.TryResolve(key, out AreaId area, out int index))
            {
                return false;
            }

            KeyData keys = _map.KeysOf(area);
            AreaSpace space = _map.Space;
            space.ToWorld(area, keys.m[index], keys.u[index], out float x, out float y, out float z);
            Quaternion turn = Quaternion.Euler(-space.Slope(area, keys.m[index]), OutwardYaw(space.Data(area), keys, index), 0f);
            rim.Centre = transform.TransformPoint(new Vector3(x, y, z));
            rim.Right = transform.rotation * turn * new Vector3(keys.halfU[index], 0f, 0f);
            rim.Forward = transform.rotation * turn * new Vector3(0f, 0f, keys.halfM[index]);
            rim.Round = keys.kind[index] == KeyKind.Bank;
            return true;
        }

        /// <summary>The texture that tells the shader how the keys of a group stand. For tests and the lab scene.</summary>
        /// <param name="group">0 hall, 1 to 3 the zones with their plazas.</param>
        /// <returns>The texture, or null when the group is not built.</returns>
        public Texture2D StateTexture(int group)
        {
            return _groups[group]?.Texture;
        }

        /// <summary>Removes everything that <see cref="Load"/> made.</summary>
        public void Unload()
        {
            foreach (UnityEngine.Object made in _made)
            {
                Discard(made);
            }

            _made.Clear();
            _pieces.Clear();
            _threats.Clear();
            _tracks.Clear();
            Array.Clear(_groups, 0, _groups.Length);
            Array.Clear(_visual, 0, _visual.Length);
            Array.Clear(_strength, 0, _strength.Length);
            Array.Clear(_threat, 0, _threat.Length);
            Array.Clear(_dwell, 0, _dwell.Length);
            Array.Clear(_dwellGoal, 0, _dwellGoal.Length);
            _map = null;
        }

        /// <summary>Removes an object that was made by code, in Play Mode and outside it.</summary>
        /// <param name="made">The object, or null.</param>
        internal static void Discard(UnityEngine.Object made)
        {
            if (made == null)
            {
                return;
            }

            if (Application.isPlaying)
            {
                Destroy(made);
            }
            else
            {
                DestroyImmediate(made);
            }
        }

        private static float OutwardYaw(AreaData area, KeyData keys, int index)
        {
            if (keys.bend[index] <= 0f)
            {
                return 0f;
            }

            return Mathf.Atan2(-keys.u[index] - area.deck.centre[0], keys.m[index] - area.deck.centre[1]) * Mathf.Rad2Deg;
        }

        private void OnDestroy()
        {
            Unload();
        }

        // ---------------------------------------------------------------- building

        private void BuildGroups()
        {
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                int g = KeyMap.GroupOf((AreaId)i);
                if (_map.CountOf((AreaId)i) > 0 && _groups[g] == null)
                {
                    _groups[g] = new Group(g, _art.KeyCap);
                    _made.Add(_groups[g].Material);
                    _made.Add(_groups[g].Texture);
                }
            }
        }

        private void BuildKeys(FloorPlan plan)
        {
            foreach (FloorPlan.Chunk chunk in plan.Chunks)
            {
                AreaSpace space = _map.Space;
                var place = new Vector3(0f, 0f, 0f);
                float slope = 0f;
                if (chunk.Area != AreaId.Hall)
                {
                    space.ToWorld(chunk.Area, chunk.FromM, 0f, out float x, out float y, out float z);
                    place = new Vector3(x, y, z);
                    slope = space.Slope(chunk.Area, chunk.FromM + 0.01f);
                }

                var piece = new Piece(chunk);
                for (int level = 0; level < KeyLod.MeshLevels; level++)
                {
                    MeshLists<KeyVertex> lists = plan.Build(chunk, level);
                    string label = "Keys " + chunk.Area + " " + (chunk.Area == AreaId.Hall ? chunk.FromZ : chunk.FromM).ToString("0") + LevelNames[level];
                    MeshRenderer shown = Child(label, MeshUpload.Keys(label, lists, true), _groups[KeyMap.GroupOf(chunk.Area)].Material);
                    shown.transform.SetLocalPositionAndRotation(place, Quaternion.Euler(-slope, 0f, 0f));
                    piece.Put(level, shown, lists.TriangleCount);
                }

                _pieces.Add(piece);
            }

            for (int g = 0; g < _groups.Length; g++)
            {
                if (_groups[g] == null)
                {
                    continue;
                }

                var starts = new List<int>();
                MeshLists<KeyVertex> strip = plan.BuildStrip(g, starts);
                Mesh mesh = MeshUpload.Keys("Keys strip " + g, strip, false);
                _groups[g].SetStrip(mesh, Child("Keys strip " + g, mesh, _groups[g].Material), starts, strip.Triangles.Count);
            }
        }

        private void BuildDecks(PaletteData palette)
        {
            var decks = new DeckMeshBuilder(_map, palette);
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                if (_map.Space.Has((AreaId)i))
                {
                    string label = "Deck " + (AreaId)i;
                    Child(label, MeshUpload.Surface(label, decks.Build((AreaId)i)), _art.Snow);
                }
            }

            if (!_buildGround)
            {
                return;
            }

            var ground = new GroundMeshBuilder(_map.Space, palette);
            List<float> borders = ground.Borders();
            for (int i = 0; i < borders.Count - 1; i++)
            {
                string label = "Snow " + borders[i].ToString("0");
                Child(label, MeshUpload.Surface(label, ground.Build(borders[i], borders[i + 1])), _art.Snow);
            }
        }

        private MeshRenderer Child(string label, Mesh mesh, Material material)
        {
            var child = new GameObject(label) { hideFlags = HideFlags.DontSave, layer = gameObject.layer };
            child.transform.SetParent(transform, false);
            child.AddComponent<MeshFilter>().sharedMesh = mesh;
            var shown = child.AddComponent<MeshRenderer>();
            shown.sharedMaterial = material;
            shown.shadowCastingMode = ShadowCastingMode.Off;
            shown.receiveShadows = true;
            shown.lightProbeUsage = LightProbeUsage.Off;
            shown.reflectionProbeUsage = ReflectionProbeUsage.Off;
            shown.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
            _made.Add(child);
            _made.Add(mesh);
            return shown;
        }

        // ---------------------------------------------------------------- state

        private void Show(int key)
        {
            if (key < 0 || !_map.TryResolve(key, out AreaId area, out int index))
            {
                return;
            }

            KeyLook look = _map.LookOf(area, index);
            bool threatened = _threat[key];
            KeyVisual visual = threatened ? KeyVisual.Threat : _visual[key];
            float strength = threatened ? 1f : _strength[key];
            bool bank = look.Paint == CapPaint.Bank;
            float depth = _sim.Depth(key);
            float extra = _tracks.Strength(key);
            if (bank)
            {
                extra = _dwell[(int)area];
                depth = Mathf.Max(depth, extra * BankDepth);
            }

            _groups[KeyMap.GroupOf(key)].Write(key, KeyStatePacker.Compose(look, visual, strength, depth, _sim.Glow(key), extra));
        }

        // The key follows the dwell down; when the runner leaves early it comes back up in 0.15 s.
        private void TickBanks(float dt)
        {
            for (int i = 0; i < _dwell.Length; i++)
            {
                if (Mathf.Approximately(_dwell[i], _dwellGoal[i]))
                {
                    continue;
                }

                _dwell[i] = _dwellGoal[i] > _dwell[i] ? _dwellGoal[i] : Mathf.MoveTowards(_dwell[i], _dwellGoal[i], dt / BankRiseTime);
                int last = _map.CountOf((AreaId)i) - 1;
                if (last >= 0 && _map.LookOf((AreaId)i, last).Paint == CapPaint.Bank)
                {
                    Show(_map.KeyOf((AreaId)i, last));
                }
            }
        }

        // Keys that share a material: the hall, or a zone with the plaza behind it.
        private sealed class Group
        {
            private readonly byte[] _texels = new byte[KeyStatePacker.Bytes];
            private Mesh _strip;
            private MeshRenderer _stripShown;
            private List<int> _starts;
            private int _corners;
            private int _start = -1;
            private bool _dirty = true;

            public Group(int number, Material material)
            {
                Texture = new Texture2D(KeyStatePacker.Width, KeyStatePacker.Height, TextureFormat.RGBA32, false, true)
                {
                    name = "Key state " + number,
                    filterMode = FilterMode.Point,
                    wrapMode = TextureWrapMode.Clamp,
                    hideFlags = HideFlags.DontSave
                };
                Material = new Material(material) { name = material.name + " " + number, hideFlags = HideFlags.DontSave };
                Material.SetTexture(StateId, Texture);
            }

            public Material Material { get; }

            public Texture2D Texture { get; }

            public void SetStrip(Mesh mesh, MeshRenderer shown, List<int> starts, int corners)
            {
                _strip = mesh;
                _stripShown = shown;
                _starts = starts;
                _corners = corners;
            }

            public void Write(int key, in KeyState state)
            {
                _dirty |= KeyStatePacker.Write(_texels, KeyMap.SlotOf(key), state);
            }

            // At most one upload a frame. The strip starts at the first chunk that is not drawn in detail.
            public void Present(int firstFar)
            {
                if (_dirty)
                {
                    // Not SetPixelData with the array: that makes garbage at every call.
                    Texture.GetPixelData<byte>(0).CopyFrom(_texels);
                    Texture.Apply(false);
                    _dirty = false;
                }

                int start = firstFar < _starts.Count ? _starts[firstFar] : _corners;
                if (start == _start)
                {
                    return;
                }

                _start = start;
                _stripShown.enabled = start < _corners;
                if (start < _corners)
                {
                    MeshUpload.Show(_strip, start, _corners - start, _strip.vertexCount, _strip.bounds);
                }
            }
        }

        // One chunk in its three details.
        private sealed class Piece
        {
            private readonly MeshRenderer[] _shown = new MeshRenderer[KeyLod.MeshLevels];
            private int _level = -1;

            public Piece(FloorPlan.Chunk chunk)
            {
                Chunk = chunk;
            }

            public FloorPlan.Chunk Chunk { get; }

            public int[] Triangles { get; } = new int[KeyLod.MeshLevels];

            public void Put(int level, MeshRenderer shown, int triangles)
            {
                _shown[level] = shown;
                Triangles[level] = triangles;
            }

            public void Show(int level)
            {
                if (level == _level)
                {
                    return;
                }

                _level = level;
                for (int i = 0; i < _shown.Length; i++)
                {
                    _shown[i].enabled = i == level;
                }
            }
        }
    }
}
