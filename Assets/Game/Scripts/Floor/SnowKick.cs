using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The snow that bounces up under running feet. <see cref="SnowSource"/> decides what starts, this component draws it: one
    /// mesh of cards for puffs, lumps and flakes, and one for the crowns of snow around pressed keys. A step also leaves its
    /// track in the key floor. Nothing is created while the game runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SnowKick : MonoBehaviour, ISnowKick
    {
        // The snow meshes are never culled; they are switched off while they are empty.
        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 6000f);

        [Tooltip("Materials and data, written by the material builder.")]
        [SerializeField] private FloorArt _art;
        [Tooltip("Counts, sizes and speeds of the snow.")]
        [SerializeField] private SnowTuning _tuning;
        [Tooltip("The key floor under the feet: gives the seams, takes the tracks.")]
        [SerializeField] private KeyFloor _floor;

        private readonly List<MarkArea> _marks = new List<MarkArea>();
        private SnowSource _source;
        private SnowCards _cards;
        private SnowCrown _crowns;
        private Mesh _cardMesh;
        private Mesh _crownMesh;
        private MeshRenderer _cardsShown;
        private MeshRenderer _crownsShown;
        private Color32 _snow;
        private bool _lessMotion;

        /// <summary>The simulation, for tests and the lab scene. Null before the first call that needs it.</summary>
        public SnowSource Source => _source;

        /// <summary>Pieces that were drawn last, with the flakes.</summary>
        public int ShownPieces => _cards == null ? 0 : _cards.Count;

        /// <inheritdoc/>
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

                if (value && _crowns != null)
                {
                    _crowns.Clear();
                }
            }
        }

        /// <summary>Connects the parts when the component is made by code. Everything in the air is dropped.</summary>
        /// <param name="art">Materials and data.</param>
        /// <param name="tuning">Numbers of the snow.</param>
        /// <param name="floor">The key floor, or null.</param>
        public void Connect(FloorArt art, SnowTuning tuning, KeyFloor floor)
        {
            _art = art;
            _tuning = tuning;
            _floor = floor;
            Restart();
        }

        /// <summary>Starts again with the set that the tuning asset names now. Everything in the air is dropped.</summary>
        public void Restart()
        {
            Release();
            Prepare();
        }

        /// <inheritdoc/>
        public void Step(V3 foot, float speed, float yaw, RunnerRank rank)
        {
            Prepare();
            var at = new Vector3(foot.X, foot.Y, foot.Z);
            float turn = yaw * Mathf.Deg2Rad;
            var velocity = new Vector3(Mathf.Sin(turn) * speed, 0f, Mathf.Cos(turn) * speed);
            SnowRim? rim = null;
            bool travels = false;
            if (_floor != null && _floor.Map != null && _floor.Map.Space.TryFind(foot.Z, out AreaId area))
            {
                int key = _floor.FindKey(area, foot.X, foot.Z);
                if (_floor.TryGetRim(key, out SnowRim found))
                {
                    rim = found;
                    travels = _floor.Travels(key);
                    _floor.Track(key, rank);
                }
            }

            _source.Step(at, velocity, RankOf(rank), rim);
            if (rim.HasValue && !travels && !_lessMotion && rank != RunnerRank.CrewFar && _source.DistanceToMark(at) > 0f)
            {
                SnowTiersData values = _tuning.Values;
                _crowns.Add(rim.Value, velocity, Mathf.InverseLerp(values.speedLow, values.speedHigh, speed), _tuning.Active.wall, rank == RunnerRank.Tavi);
            }
        }

        /// <inheritdoc/>
        public void Burst(SnowBurst kind, V3 at, V3 velocity, RunnerRank rank = RunnerRank.Tavi)
        {
            Prepare();
            _source.Burst(kind, new Vector3(at.X, at.Y, at.Z), new Vector3(velocity.X, velocity.Y, velocity.Z), RankOf(rank));
        }

        /// <summary>One puff of a tyre, a Spin Ring or a flying snowball. Repeat it every <see cref="Every"/> seconds while the thing moves.</summary>
        /// <param name="kind">What throws the snow.</param>
        /// <param name="at">World point on the ground.</param>
        /// <param name="velocity">Its velocity.</param>
        public void Spray(SnowSpray kind, V3 at, V3 velocity)
        {
            Prepare();
            _source.Spray(kind, new Vector3(at.X, at.Y, at.Z), new Vector3(velocity.X, velocity.Y, velocity.Z));
        }

        /// <summary>A snowball bursts on the road.</summary>
        /// <param name="at">World point on the ground.</param>
        public void Shatter(V3 at)
        {
            Prepare();
            _source.Shatter(new Vector3(at.X, at.Y, at.Z));
        }

        /// <summary>Time between two puffs of a spray.</summary>
        /// <param name="kind">What throws the snow.</param>
        /// <returns>Seconds.</returns>
        public float Every(SnowSpray kind)
        {
            Prepare();
            return _source.Every(kind);
        }

        /// <inheritdoc/>
        public void SetMarks(IReadOnlyList<MarkArea> marks)
        {
            _marks.Clear();
            for (int i = 0; marks != null && i < marks.Count; i++)
            {
                _marks.Add(marks[i]);
            }

            if (_source != null)
            {
                _source.SetMarks(_marks);
            }
        }

        /// <inheritdoc/>
        public void Present(V3 camera, float dt)
        {
            Prepare();
            var eye = new Vector3(camera.X, camera.Y, camera.Z);
            if (_floor != null && _floor.Map != null)
            {
                _source.Space = _floor.Map.Space;
                _source.Tavi = _floor.Runner;
            }

            _source.Tick(eye, dt);
            _cards.Write(_source.Kick, _source.Flakes, eye, _snow);
            _cardsShown.enabled = _cards.Count > 0;
            if (_cards.Count > 0)
            {
                _cardMesh.SetVertexBufferData(_cards.Vertices, 0, 0, _cards.Count * 4, 0, MeshUpload.Trusted);
                MeshUpload.Show(_cardMesh, 0, _cards.Count * 6, _cards.Count * 4, Everywhere);
            }

            _crowns.Tick(dt);
            _crownsShown.enabled = _crowns.Count > 0;
            if (_crowns.Count > 0)
            {
                // An upload of nothing is an error for the engine.
                if (_crowns.VerticesUsed > 0)
                {
                    _crownMesh.SetVertexBufferData(_crowns.Vertices, 0, 0, _crowns.VerticesUsed, 0, MeshUpload.Trusted);
                }

                if (_crowns.PlainVerticesUsed > 0)
                {
                    _crownMesh.SetVertexBufferData(_crowns.Vertices, SnowCrown.VertexCount, SnowCrown.VertexCount, _crowns.PlainVerticesUsed, 0, MeshUpload.Trusted);
                }

                MeshUpload.Show(_crownMesh, _crowns.FirstIndex, _crowns.IndicesUsed, SnowCrown.AllVertices, Everywhere);
            }
        }

        /// <summary>Removes the meshes. The next call builds them again.</summary>
        public void Release()
        {
            KeyFloor.Discard(_cardsShown == null ? null : _cardsShown.gameObject);
            KeyFloor.Discard(_crownsShown == null ? null : _crownsShown.gameObject);
            KeyFloor.Discard(_cardMesh);
            KeyFloor.Discard(_crownMesh);
            _cardsShown = null;
            _crownsShown = null;
            _cardMesh = null;
            _crownMesh = null;
            _source = null;
            _cards = null;
            _crowns = null;
        }

        private static SnowRank RankOf(RunnerRank rank)
        {
            return rank == RunnerRank.Tavi ? SnowRank.Tavi : rank == RunnerRank.CrewNear ? SnowRank.CrewNear : SnowRank.CrewFar;
        }

        private void OnDestroy()
        {
            Release();
        }

        private void Prepare()
        {
            if (_source != null)
            {
                return;
            }

            if (_art == null || _tuning == null)
            {
                throw new InvalidOperationException("SnowKick has no FloorArt or no SnowTuning");
            }

            _art.Check();
            PaletteData palette = _art.ReadPalette();
            _snow = palette.Colour("snow");
            _source = new SnowSource(_tuning.Values, _tuning.ActiveSet) { LessMotion = _lessMotion };
            _source.SetMarks(_marks);
            if (_floor != null && _floor.Map != null)
            {
                _source.Space = _floor.Map.Space;
            }

            int most = _source.Kick.Capacity + _source.Flakes.Capacity;
            _cards = new SnowCards(most);
            _crowns = new SnowCrown(_snow, palette.Colour("snowShade"), palette.Colour("track"));
            _cardMesh = MeshUpload.Moving("Snow in the air", most * 4, MeshUpload.CardVertices(), SnowCards.Indices(most), Everywhere);
            _crownMesh = MeshUpload.Moving("Snow crowns", SnowCrown.AllVertices, MeshUpload.SurfaceVertices(), SnowCrown.Indices(), Everywhere);
            _cardsShown = MeshUpload.Child(transform, "Snow in the air", _cardMesh, _art.Puff);
            _crownsShown = MeshUpload.Child(transform, "Snow crowns", _crownMesh, _art.Snow);
        }
    }
}
