using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The warnings of the tyres on the ramp: the coral band down the lane from each tyre, and the warn tabs on the two seams of the lane.
    /// All bands are one mesh and one draw, all tabs another one. It reads the marks of the dangers and decides nothing. A tab has a fixed
    /// place on the hill; it stands up when a band reaches it and folds before the tyre is there, or for a runner who comes along.
    /// Nothing is created while the game runs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TyreMarks : MonoBehaviour
    {
        /// <summary>Most bands, and most tabs of one picture. More are left out, the far ones first.</summary>
        public const int MostBands = 28, MostTabs = 96;

        /// <summary>Metres from tab to tab up the hill, and how far from the camera the last ones stand.</summary>
        public const float TabEvery = 4f, TabsWithin = 62f;

        /// <summary>
        /// Metres up the hill from the camera over which the farthest tyres and their bands fade in. From the yard, whose picture is full
        /// already, the first rows of the hill are seen; on the hill nobody meets a tyre before it has come much nearer.
        /// </summary>
        public const float SeenFrom = 130f, WholeFrom = 110f;

        // The square of a band is a little larger than the band, so that its edge is soft on both sides.
        private const float Skirt = 0.1f;
        private const float AboveGround = 0.04f;
        private const float ShortestBand = 0.1f;
        private const float SameEnd = 0.01f;

        // The outer seams lie at the rails and the others at the walls of the shelters: no tab stands in one of them.
        private const float FromRail = 0.4f, FromShelter = 0.6f;

        // For a runner who is so close, in seconds and metres, a tab folds.
        private const float FoldsBefore = 0.25f, FoldsBeside = 0.6f;

        // From line to line towards the camera.
        private const float Layer = 0.015f;
        private const float SharpestCorner = 1.5f;
        private const float Folded = 0.01f;

        private static readonly Bounds Everywhere = new Bounds(Vector3.zero, Vector3.one * 6000f);

        private readonly CardVertex[] _cards = new CardVertex[MostBands * 4];
        private readonly MarkArea[] _bands = new MarkArea[MostBands];
        private readonly List<Corner> _plain = new List<Corner>();
        private readonly List<Corner> _clear = new List<Corner>();
        private readonly List<ushort> _triangles = new List<ushort>();
        private List<Corner> _shape;
        private SurfaceVertex[] _solid = Array.Empty<SurfaceVertex>();
        private Tab[] _tabs = Array.Empty<Tab>();
        private ICourse _course;
        private AreaData _hill;
        private AreaId _area;
        private LaneData _lanes;
        private int _perSeam;
        private Mesh _bandMesh;
        private Mesh _tabMesh;
        private MeshRenderer _bandsShown;
        private MeshRenderer _tabsShown;

        /// <summary>Gets the bands of the last step, and the tabs of the last picture.</summary>
        public int BandCount { get; private set; }

        /// <summary>Gets the tabs of the last picture.</summary>
        public int TabCount { get; private set; }

        /// <summary>Gets the triangles of one tab.</summary>
        public int TabTriangles => _triangles.Count / 3;

        /// <summary>Gets or sets whether the tabs have broader lines (setting "Clear dangers"). Set it after <see cref="Prepare"/>.</summary>
        public bool ClearDangers
        {
            get => _shape == _clear;
            set => _shape = value ? _clear : _plain;
        }

        /// <summary>Makes the two meshes. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="hill">Data of a zone with tyres.</param>
        /// <param name="lanes">The lanes in which they roll.</param>
        /// <param name="course">The road.</param>
        /// <param name="band">SR_MarkBand.</param>
        /// <param name="tab">Material with vertex colours that is drawn after the snow.</param>
        public void Prepare(PaletteData palette, AreaData hill, LaneData lanes, ICourse course, Material band, Material tab)
        {
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _hill = hill ?? throw new ArgumentNullException(nameof(hill));
            _area = Enum.Parse<AreaId>(hill.id, true);
            _lanes = lanes ?? throw new ArgumentNullException(nameof(lanes));
            PlaceTabs();
            _shape = _clear;
            Draw(palette, WarnTab.ClearInk, WarnTab.ClearCoral, WarnTab.ClearCore);
            _shape = _plain;
            Draw(palette, WarnTab.Ink, WarnTab.Coral, WarnTab.Core);
            _solid = new SurfaceVertex[MostTabs * _shape.Count];
            var indices = new ushort[MostTabs * _triangles.Count];
            for (int i = 0; i < indices.Length; i++)
            {
                indices[i] = (ushort)(i / _triangles.Count * _shape.Count + _triangles[i % _triangles.Count]);
            }

            _bandMesh = MeshUpload.Moving("Bands of the tyres", _cards.Length, MeshUpload.CardVertices(), SnowCards.Indices(MostBands), Everywhere);
            _tabMesh = MeshUpload.Moving("Warn tabs of the tyres", _solid.Length, MeshUpload.SurfaceVertices(), indices, Everywhere);
            _bandsShown = MeshUpload.Child(transform, "Bands", _bandMesh, band);
            _tabsShown = MeshUpload.Child(transform, "Warn tabs", _tabMesh, tab);
        }

        /// <summary>Folds all tabs at once. After everybody was put somewhere.</summary>
        public void Cut()
        {
            BandCount = 0;
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Age = -1f;
                _tabs[i].Up = 0f;
            }
        }

        /// <summary>Takes a fixed step. Do not call it while the tyres stand still: then the bands and the tabs stay as they are.</summary>
        /// <param name="danger">The dangers of the step.</param>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="lessMotion">Setting: the tabs stand still.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Record(in DangerView danger, in RunnerState tavi, bool lessMotion, float dt)
        {
            for (int i = 0; i < _tabs.Length; i++)
            {
                _tabs[i].Left = -1f;
            }

            BandCount = 0;
            for (int i = 0; danger.Marks != null && i < danger.Marks.Count; i++)
            {
                // Presses and snowballs mark the road, too, but none of them the ramp.
                if (danger.Marks[i].Area == _area && danger.Marks[i].Radius <= 0f && danger.Marks[i].M < _hill.tyres.spawnM && BandCount < MostBands)
                {
                    _bands[BandCount++] = danger.Marks[i];
                    Reach(danger.Marks[i]);
                }
            }

            for (int i = 0; i < _tabs.Length; i++)
            {
                Tab tab = _tabs[i];
                if (tab.Left > WarnTab.Fold && !Comes(tavi, tab.At))
                {
                    tab.Age = tab.Age < 0f ? dt : tab.Age + dt;
                    tab.Up = WarnTab.Up(tab.Age, lessMotion);
                    tab.Swings = WarnTab.Swings(tab.Swings, tab.Age, tab.Left, lessMotion, dt);
                }
                else
                {
                    tab.Age = -1f;
                    tab.Up = Math.Max(0f, Math.Min(1f, tab.Up) - dt / WarnTab.Fold);
                }

                _tabs[i] = tab;
            }
        }

        /// <summary>Shows a picture.</summary>
        /// <param name="behind">Metres that the tyres of the picture are behind those of the last step.</param>
        /// <param name="eye">World point of the camera. The tabs turn to it.</param>
        /// <param name="yaw">Where the camera looks, in degrees; 0 is up the hill.</param>
        public void Present(float behind, Vector3 eye, float yaw)
        {
            for (int i = 0; i < BandCount; i++)
            {
                Write(_bands[i], i * 4, behind, eye.z);
            }

            _bandsShown.enabled = BandCount > 0;
            if (BandCount > 0)
            {
                _bandMesh.SetVertexBufferData(_cards, 0, 0, BandCount * 4, 0, MeshUpload.Trusted);
                MeshUpload.Show(_bandMesh, 0, BandCount * 6, BandCount * 4, Everywhere);
            }

            WriteTabs(eye, yaw * Math.PI / 180.0);
            _tabsShown.enabled = TabCount > 0;
            if (TabCount > 0)
            {
                _tabMesh.SetVertexBufferData(_solid, 0, 0, TabCount * _shape.Count, 0, MeshUpload.Trusted);
                MeshUpload.Show(_tabMesh, 0, TabCount * _triangles.Count, TabCount * _shape.Count, Everywhere);
            }
        }

        /// <summary>Tells how far the tab nearest to a place stands up.</summary>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across the road.</param>
        /// <returns>0 to 1, for a moment a little more.</returns>
        public float UpAt(float m, float u)
        {
            V3 place = _course.ToWorld(_area, m, u);
            var at = new Vector3(place.X, place.Y, place.Z);
            float nearest = float.MaxValue;
            float up = 0f;
            foreach (Tab tab in _tabs)
            {
                float away = (tab.At - at).sqrMagnitude;
                if (away < nearest)
                {
                    nearest = away;
                    up = tab.Up;
                }
            }

            return up;
        }

        // Only what lies before the camera. Up the hill the nearest tabs come first in each seam, for a full mesh leaves out the last ones.
        private void WriteTabs(Vector3 eye, double yaw)
        {
            TabCount = 0;
            int seams = _tabs.Length / _perSeam;
            float lookX = (float)Math.Sin(yaw);
            float lookZ = (float)Math.Cos(yaw);
            for (int row = 0; row < _perSeam; row++)
            {
                for (int seam = 0; seam < seams && TabCount < MostTabs; seam++)
                {
                    Tab tab = _tabs[seam * _perSeam + row];
                    float ahead = (tab.At.x - eye.x) * lookX + (tab.At.z - eye.z) * lookZ;
                    if (tab.Stands && tab.Up > Folded && ahead > 0f && ahead < TabsWithin)
                    {
                        Write(tab, TabCount++ * _shape.Count, (seam + row) % 2 == 1, eye);
                    }
                }
            }
        }

        // Seam s lies left of lane s + 1. A tab in the wall of a shelter does not stand at all.
        private void PlaceTabs()
        {
            LaneData lanes = _lanes;
            float first = (float)Math.Ceiling(_hill.ramp.from / TabEvery) * TabEvery;
            _perSeam = (int)((_hill.tyres.spawnM - first) / TabEvery) + 1;
            _tabs = new Tab[(lanes.count + 1) * _perSeam];
            float outer = lanes.count * lanes.width * 0.5f - FromRail;
            for (int seam = 0; seam <= lanes.count; seam++)
            {
                float u = Math.Max(-outer, Math.Min(outer, lanes.firstU + (0.5f - seam) * lanes.width));
                for (int row = 0; row < _perSeam; row++)
                {
                    float m = first + row * TabEvery;
                    V3 at = _course.ToWorld(_area, m, u);
                    bool free = _hill.shelters == null || !Array.Exists(_hill.shelters, shelter => (shelter.lane == seam || shelter.lane == seam + 1)
                        && m > shelter.m - FromShelter && m < shelter.m + shelter.length + FromShelter);
                    _tabs[seam * _perSeam + row] = new Tab { M = m, At = new Vector3(at.X, at.Y, at.Z), Stands = free, Age = -1f, Left = -1f };
                }
            }
        }

        // Notes for every tab beside a band how soon the front of the tyre is there.
        private void Reach(in MarkArea band)
        {
            float tyre = band.M + band.HalfM + band.TimeLeft * _hill.tyres.speed;
            float front = tyre - 0.5f * _hill.tyres.diameter;
            int lane = (int)Math.Round((_lanes.firstU - band.U) / _lanes.width);
            for (int seam = lane; seam <= lane + 1; seam++)
            {
                for (int i = seam * _perSeam; i < (seam + 1) * _perSeam; i++)
                {
                    float left = (front - _tabs[i].M) / _hill.tyres.speed;
                    if (Math.Abs(_tabs[i].M - band.M) <= band.HalfM && left > 0f && (_tabs[i].Left < 0f || left < _tabs[i].Left))
                    {
                        _tabs[i].Left = left;
                    }
                }
            }
        }

        private bool Comes(in RunnerState tavi, Vector3 tab)
        {
            if (tavi.Area != _area)
            {
                return false;
            }

            float wayX = tavi.Velocity.X * FoldsBefore;
            float wayZ = tavi.Velocity.Z * FoldsBefore;
            float x = tab.x - tavi.Feet.X;
            float z = tab.z - tavi.Feet.Z;
            float way = wayX * wayX + wayZ * wayZ;
            float share = way > 0f ? Math.Max(0f, Math.Min(1f, (x * wayX + z * wayZ) / way)) : 0f;
            x -= share * wayX;
            z -= share * wayZ;
            return x * x + z * z < FoldsBeside * FoldsBeside;
        }

        // The end at the tyre and the far one move with it between two steps; an end at a shelter, the grabber or the foot stays. No band is
        // seen before its tyre.
        private void Write(in MarkArea band, int first, float behind, float eyeZ)
        {
            float from = band.M - band.HalfM;
            float to = band.M + band.HalfM;
            float tyre = to + band.TimeLeft * _hill.tyres.speed;
            if (Math.Abs(tyre - _hill.tyres.bandLength - from) < SameEnd)
            {
                from += behind;
            }

            if (tyre - to < SameEnd && to < _hill.tyres.spawnM - SameEnd)
            {
                to += behind;
            }

            float halfM = 0.5f * Math.Max(ShortestBand, to - from);
            float middle = 0.5f * (from + to);
            float y = halfM + Skirt;
            float x = band.HalfU + Skirt;
            V3 low = _course.ToWorld(_area, middle - y, band.U);
            V3 high = _course.ToWorld(_area, middle + y, band.U);
            ushort halfU = Pack.Half(band.HalfU);
            ushort half = Pack.Half(halfM);
            float away = _course.ToWorld(_area, tyre, band.U).Z - eyeZ;
            var shown = new Color32(255, 255, 255, (byte)(255f * Mathf.InverseLerp(SeenFrom, WholeFrom, away)));
            _cards[first] = Card(low, -x, -y, halfU, half, shown);
            _cards[first + 1] = Card(high, -x, y, halfU, half, shown);
            _cards[first + 2] = Card(high, x, y, halfU, half, shown);
            _cards[first + 3] = Card(low, x, -y, halfU, half, shown);
        }

        private static CardVertex Card(V3 at, float x, float y, ushort halfU, ushort halfM, Color32 shown)
        {
            return new CardVertex
            {
                Position = new Vector3(at.X + x, at.Y + AboveGround, at.Z), Colour = shown,
                U = Pack.Half(x), V = Pack.Half(y), Seed = halfU, Age = halfM
            };
        }

        private void Write(in Tab tab, int first, bool mirrored, Vector3 eye)
        {
            var away = new Vector3(tab.At.x - eye.x, 0f, tab.At.z - eye.z);
            away /= Math.Max(0.01f, away.magnitude);
            var right = new Vector3(away.z, 0f, -away.x);
            double lean = WarnTab.Lean(tab.Swings, mirrored) * Math.PI / 180.0;
            float cos = (float)Math.Cos(lean);
            float sin = (float)Math.Sin(lean);
            sbyte normalX = Pack.Normal(-away.x);
            sbyte normalZ = Pack.Normal(-away.z);
            for (int i = 0; i < _shape.Count; i++)
            {
                Corner corner = _shape[i];
                float y = corner.At.y * tab.Up;
                Vector3 at = tab.At + (corner.At.x * cos - y * sin) * right - corner.Front * away;
                at.y += corner.At.x * sin + y * cos;
                _solid[first + i] = new SurfaceVertex { Position = at, NormalX = normalX, NormalZ = normalZ, Colour = corner.Colour };
            }
        }

        // The three lines of the zigzag. Coral and white glow by themselves, alpha 0, so the side in the shade warns as well. The corners and
        // triangles are the same for every width, so both shapes fit into one mesh.
        private void Draw(PaletteData palette, float ink, float body, float core)
        {
            Color32 coral = palette.Colour("coral");
            Color32 white = palette.Colour("white");
            coral.a = 0;
            white.a = 0;
            _shape.Clear();
            _triangles.Clear();
            Stroke(ink, 0f, palette.Colour("ink"), true);
            Stroke(body, Layer, coral, true);
            Stroke(core, 2f * Layer, white, false);
        }

        // Two corners for each corner of the line, and a point at both ends. Clockwise as the camera sees it.
        private void Stroke(float half, float front, Color32 colour, bool pointed)
        {
            IReadOnlyList<Vector2> line = WarnTab.Line;
            int first = _shape.Count;
            int last = line.Count - 1;
            for (int i = 0; i <= last; i++)
            {
                Vector2 before = (line[Math.Max(1, i)] - line[Math.Max(1, i) - 1]).normalized;
                Vector2 after = (line[Math.Min(last, i + 1)] - line[Math.Min(last, i + 1) - 1]).normalized;
                Vector2 side = (Left(before) + Left(after)).normalized;
                Vector2 edge = half * Math.Min(SharpestCorner, 1f / Vector2.Dot(side, Left(after))) * side;
                Add(line[i] + edge, front, colour);
                Add(line[i] - edge, front, colour);
                if (i > 0)
                {
                    int left = first + 2 * i;
                    Triangle(left - 2, left, left + 1);
                    Triangle(left - 2, left + 1, left - 1);
                }
            }

            if (pointed)
            {
                Triangle(first + 1, _shape.Count, first);
                Add(line[0] - half * (line[1] - line[0]).normalized, front, colour);
                Triangle(first + 2 * last, _shape.Count, first + 2 * last + 1);
                Add(line[last] + half * (line[last] - line[last - 1]).normalized, front, colour);
            }
        }

        private static Vector2 Left(Vector2 way)
        {
            return new Vector2(-way.y, way.x);
        }

        private void Add(Vector2 at, float front, Color32 colour)
        {
            _shape.Add(new Corner { At = at, Front = front, Colour = colour });
        }

        private void Triangle(int a, int b, int c)
        {
            _triangles.Add((ushort)a);
            _triangles.Add((ushort)b);
            _triangles.Add((ushort)c);
        }

        private void OnDestroy()
        {
            KeyFloor.Discard(_bandMesh);
            KeyFloor.Discard(_tabMesh);
        }

        private struct Corner
        {
            public Vector2 At;
            public float Front;
            public Color32 Colour;
        }

        // Left: seconds until a tyre is there, below 0 for none. Age: seconds since it began to rise, below 0 while it folds.
        private struct Tab
        {
            public Vector3 At;
            public float M, Left, Age, Up, Swings;
            public bool Stands;
        }
    }
}
