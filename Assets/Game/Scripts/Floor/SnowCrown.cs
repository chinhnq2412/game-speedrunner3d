using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The wall of snow that a pressed key throws up out of its seams: torn heaps on all four sides, up within 60 ms, higher the
    /// faster the run and highest behind the heel, then they sink back. Eight crowns at most, one mesh, rewritten in fixed arrays.
    /// The crowns of co-players keep every second point around the key and five of the seven across: 448 triangles instead of 1,344.
    /// In the mesh the fine crowns stand first and the plain ones behind all eight places of those; the triangle corners of the fine
    /// ones run backwards, so that what is drawn is always one piece. No engine calls.
    /// </summary>
    public sealed class SnowCrown
    {
        /// <summary>Crowns at the same time.</summary>
        public const int Capacity = 8;

        /// <summary>Points around a key, and points across the wall.</summary>
        public const int Around = 112, Across = 7;

        /// <summary>Vertices and triangle corners of eight fine crowns.</summary>
        public const int VertexCount = Capacity * Around * Across, IndexCount = Capacity * Around * (Across - 1) * 6;

        /// <summary>Points around and across the crown of a co-player.</summary>
        public const int PlainAround = Around / 2, PlainAcross = 5;

        /// <summary>Vertices and triangle corners of eight plain crowns, and of the whole mesh.</summary>
        public const int PlainVertexCount = Capacity * PlainAround * PlainAcross, PlainIndexCount = Capacity * PlainAround * (PlainAcross - 1) * 6;

        /// <summary>See <see cref="PlainVertexCount"/>.</summary>
        public const int AllVertices = VertexCount + PlainVertexCount, AllIndices = IndexCount + PlainIndexCount;

        private const float RiseTime = 0.06f;
        private const float HoldTime = 0.14f;
        private const float Life = 0.55f;

        // Below the edge of a pressed cap, so that no gap shows between the two.
        private const float Below = -0.17f;
        private const float Corner = 0.3f;

        // Height of the highest heaps and width of the wall, in metres, at a walk and at top speed.
        private const float LeastHeight = 0.19f, MostHeight = 0.34f;
        private const float LeastWidth = 0.38f, MostWidth = 0.58f;

        // Fast feet throw the snow behind them: share of the height more behind the heel, and less before the toe.
        private const float Behind = 0.45f, Before = 0.35f;

        // Sizes of the heaps and of the round lumps they are made of.
        private const float HeapScale = 0.62f, LumpScale = 0.21f, GrainScale = 0.12f;

        // Across the wall from the key outwards: share of its width.
        private static readonly float[] Out = { 0f, 0.11f, 0.24f, 0.38f, 0.54f, 0.74f, 1f };
        private const float InnerEdge = -0.045f;

        // The points across that a plain crown keeps: both borders, the foot of the wall inside, its crest and its back.
        private static readonly int[] Kept = { 0, 1, 3, 5, 6 };

        private readonly SnowRim[] _rim = new SnowRim[Capacity];
        private readonly float[] _age = new float[Capacity];
        private readonly SurfaceVertex[] _shape = new SurfaceVertex[VertexCount];
        private readonly SurfaceVertex[] _vertices = new SurfaceVertex[AllVertices];
        private readonly bool[] _own = new bool[Capacity];
        private readonly Vector3[] _up = new Vector3[Capacity];
        private readonly Color32 _bright;
        private readonly Color32 _shade;
        private readonly Color32 _track;
        private int _count;
        private int _written;
        private int _plain;

        /// <summary>Creates the crowns.</summary>
        /// <param name="bright">Colour of lit snow.</param>
        /// <param name="shade">Colour of snow in its hollows.</param>
        /// <param name="track">Colour of the trench beside the key.</param>
        public SnowCrown(Color32 bright, Color32 shade, Color32 track)
        {
            _track = track;
            _bright = bright;
            _shade = shade;
            Clear();
        }

        /// <summary>
        /// Vertices of the crowns that stand: the fine ones from the start, the plain ones from <see cref="VertexCount"/>, both without
        /// gaps. What lies behind the last one of either kind is old.
        /// </summary>
        public SurfaceVertex[] Vertices => _vertices;

        /// <summary>Crowns that are written in <see cref="Vertices"/>.</summary>
        public int Count => _written + _plain;

        /// <summary>Vertices to upload for the fine crowns, from the start.</summary>
        public int VerticesUsed => _written * Around * Across;

        /// <summary>Vertices to upload for the plain crowns, from <see cref="VertexCount"/>.</summary>
        public int PlainVerticesUsed => _plain * PlainAround * PlainAcross;

        /// <summary>First triangle corner to draw.</summary>
        public int FirstIndex => (Capacity - _written) * Around * (Across - 1) * 6;

        /// <summary>Triangle corners to draw for all crowns that stand.</summary>
        public int IndicesUsed => (_written * Around * (Across - 1) * 6) + (_plain * PlainAround * (PlainAcross - 1) * 6);

        /// <summary>True while a crown stands.</summary>
        public bool IsActive
        {
            get
            {
                foreach (float age in _age)
                {
                    if (age < Life)
                    {
                        return true;
                    }
                }

                return false;
            }
        }

        /// <summary>Triangle corners of the full mesh; they never change.</summary>
        /// <returns>Three vertex numbers for each triangle.</returns>
        public static ushort[] Indices()
        {
            var indices = new ushort[AllIndices];
            int at = 0;
            for (int crown = Capacity - 1; crown >= 0; crown--)
            {
                at = AddWall(indices, at, crown * Around * Across, Around, Across);
            }

            for (int crown = 0; crown < Capacity; crown++)
            {
                at = AddWall(indices, at, VertexCount + (crown * PlainAround * PlainAcross), PlainAround, PlainAcross);
            }

            return indices;
        }

        /// <summary>Removes all crowns.</summary>
        public void Clear()
        {
            for (int i = 0; i < Capacity; i++)
            {
                _age[i] = Life;
            }

            _written = 0;
            _plain = 0;
        }

        /// <summary>Throws up a crown.</summary>
        /// <param name="rim">Seams of the key.</param>
        /// <param name="velocity">Way of the runner; the heaps behind the heel are higher.</param>
        /// <param name="strength">0 at a walk, 1 at top speed.</param>
        /// <param name="wall">Height for this set of snow, 1 = full.</param>
        /// <param name="own">True for the player: a fine crown, and the oldest one gives way. A co-player gets a plain one, in a free place only.</param>
        /// <returns>False when there was no place.</returns>
        public bool Add(in SnowRim rim, Vector3 velocity, float strength, float wall, bool own)
        {
            // A second step on the same key uses its crown again.
            int at = 0;
            for (int i = 0; i < Capacity; i++)
            {
                if (_age[i] < Life && (_rim[i].Centre - rim.Centre).sqrMagnitude < 0.01f)
                {
                    at = i;
                    break;
                }

                at = _age[i] > _age[at] ? i : at;
            }

            bool same = (_rim[at].Centre - rim.Centre).sqrMagnitude < 0.01f;
            if (!own && !same && _age[at] < Life)
            {
                return false;
            }

            _rim[at] = rim;
            _age[at] = 0f;
            _own[at] = own;
            Build(at, velocity.sqrMagnitude < 1e-4f ? Vector3.zero : velocity.normalized * strength, strength, wall, ++_count);
            return true;
        }

        /// <summary>Moves the crowns on and writes the vertices of those that stand.</summary>
        /// <param name="dt">Seconds.</param>
        public void Tick(float dt)
        {
            _written = 0;
            _plain = 0;
            for (int i = 0; i < Capacity; i++)
            {
                _age[i] = Math.Min(Life, _age[i] + dt);
                float lift = _age[i] >= Life ? 0f : Envelope(_age[i]);
                if (lift > 0f)
                {
                    Write(i, _own[i] ? _written++ : _plain++, lift);
                }
            }
        }

        private static float Envelope(float age)
        {
            return age < RiseTime ? age / RiseTime : 1f - SnowShape.Step(HoldTime, Life, age);
        }

        // The wall is worked out once, when the foot lands; afterwards it only rises and sinks.
        private void Build(int crown, Vector3 way, float strength, float wall, int seed)
        {
            SnowRim rim = _rim[crown];
            float halfX = rim.Right.magnitude;
            float halfZ = rim.Forward.magnitude;
            Vector3 right = rim.Right / halfX;
            Vector3 forward = rim.Forward / halfZ;
            _up[crown] = Vector3.Cross(forward, right);
            float corner = rim.Round ? Math.Min(halfX, halfZ) : Corner;
            float round = (4f * (halfX + halfZ)) - ((8f - (float)(2.0 * Math.PI)) * corner);
            float high = SnowShape.Lerp(LeastHeight, MostHeight, strength) * wall;
            float wide = SnowShape.Lerp(LeastWidth, MostWidth, strength) * (0.6f + (0.4f * wall));
            int first = crown * Around * Across;
            for (int i = 0; i < Around; i++)
            {
                Outline(round * i / Around, halfX, halfZ, corner, out Vector2 edge, out Vector2 away);
                float ahead = Vector3.Dot((right * away.x) + (forward * away.y), way);
                float tall = high * (1f - (ahead > 0f ? ahead * Before : ahead * Behind));
                for (int c = 0; c < Across; c++)
                {
                    float share = Out[c];
                    // The crest wanders, so the wall is no even band around the key.
                    float shift = (SnowShape.Value((edge.x / HeapScale) + 9f, (edge.y / HeapScale) + seed, 29) - 0.5f) * 0.16f * share * (1f - share) * 4f;
                    Vector2 flat = edge + (away * (InnerEdge + (wide * share) + shift));
                    float crease = 0f;
                    float height = c == 0 || c == Across - 1 ? Below : Height(flat, share, tall, seed, out crease);
                    _shape[first + (i * Across) + c].Position = rim.Centre + (right * flat.x) + (forward * flat.y) + (_up[crown] * height);
                    Color32 snow = Hex.Mix(_shade, _bright, 0.45f + (0.75f * crease));
                    _shape[first + (i * Across) + c].Colour = Hex.Mix(_track, snow, c == 0 ? 0f : c == 1 ? 0.7f : 1f);
                }
            }

            Smooth(first, _up[crown]);
        }

        // Height of the wall at a place: heaps with gaps between them, made of round lumps of two sizes that lie on each other.
        // open: 1 on a lump, 0 in the crease between two.
        private static float Height(Vector2 at, float share, float tall, int seed, out float open)
        {
            float heap = SnowShape.Step(0.30f, 0.70f, SnowShape.Value((at.x / HeapScale) + (seed * 3.7f), at.y / HeapScale, 82));
            float lump = SnowShape.Lumps((at.x / LumpScale) + (seed * 5f), at.y / LumpScale, 83);
            float grain = SnowShape.Lumps((at.x / GrainScale) + (seed * 7f), at.y / GrainScale, 84);
            float across = SnowShape.Step(0f, 0.30f, share) * (1f - SnowShape.Step(0.45f, 1f, share));
            open = Math.Min(1f, (0.70f * lump) + (0.45f * grain));
            return (tall * across * (0.12f + (0.88f * heap)) * (0.45f + (0.50f * lump) + (0.22f * grain))) - (0.06f * (1f - across));
        }

        // Normals from the finished surface.
        private void Smooth(int first, Vector3 up)
        {
            for (int i = 0; i < Around; i++)
            {
                int before = ((i + Around - 1) % Around) * Across;
                int after = ((i + 1) % Around) * Across;
                for (int c = 0; c < Across; c++)
                {
                    Vector3 along = _shape[first + after + c].Position - _shape[first + before + c].Position;
                    int row = first + (i * Across);
                    Vector3 across = _shape[row + Math.Min(Across - 1, c + 1)].Position - _shape[row + Math.Max(0, c - 1)].Position;
                    Vector3 normal = Vector3.Cross(along, across);
                    normal = Vector3.Dot(normal, up) < 0f ? -normal : normal;
                    int at = row + c;
                    _shape[at] = DeckMeshBuilder.Vertex(_shape[at].Position, normal.normalized, _shape[at].Colour);
                    _shape[at].NormalW = sbyte.MaxValue;
                }
            }
        }

        // Triangle corners of the wall around one key.
        private static int AddWall(ushort[] indices, int at, int first, int around, int across)
        {
            for (int i = 0; i < around; i++)
            {
                int a = first + (i * across);
                int b = first + (((i + 1) % around) * across);
                for (int c = 0; c < across - 1; c++)
                {
                    indices[at++] = (ushort)(a + c);
                    indices[at++] = (ushort)(a + c + 1);
                    indices[at++] = (ushort)(b + c + 1);
                    indices[at++] = (ushort)(a + c);
                    indices[at++] = (ushort)(b + c + 1);
                    indices[at++] = (ushort)(b + c);
                }
            }

            return at;
        }

        // place: where in the mesh among the crowns of its kind, so that those that stand lie side by side and nothing else is drawn.
        private void Write(int crown, int place, float lift)
        {
            bool own = _own[crown];
            int from = crown * Around * Across;
            int to = own ? place * Around * Across : VertexCount + (place * PlainAround * PlainAcross);
            int step = own ? 1 : Around / PlainAround;
            int across = own ? Across : PlainAcross;

            // Sinks along the normal of the road; the borders lie below the snow and stay there.
            Vector3 centre = _rim[crown].Centre;
            Vector3 up = _up[crown];
            for (int i = 0; i < Around; i += step)
            {
                for (int c = 0; c < across; c++)
                {
                    SurfaceVertex vertex = _shape[from + (i * Across) + (own ? c : Kept[c])];
                    float height = Vector3.Dot(vertex.Position - centre, up);
                    vertex.Position -= up * ((height - Below) * (1f - lift));
                    _vertices[to++] = vertex;
                }
            }
        }

        // Point of the rounded outline of the cap, a way along it from the middle of its far side, clockwise seen from above. A round pad
        // is all corner.
        private static void Outline(float at, float halfX, float halfZ, float corner, out Vector2 edge, out Vector2 away)
        {
            float quarter = (float)(Math.PI * 0.5) * corner;
            float x = halfX - corner;
            float z = halfZ - corner;
            var outward = new Vector2(0f, 1f);
            var along = new Vector2(1f, 0f);
            float rest = at + x;
            for (int side = 0; ; side++)
            {
                float straight = 2f * (side % 2 == 0 ? x : z);
                float half = 0.5f * straight;
                float reach = (side % 2 == 0 ? z : x) + corner;
                if (rest <= straight)
                {
                    edge = (outward * reach) + (along * (rest - half));
                    away = outward;
                    return;
                }

                rest -= straight;
                if (rest <= quarter)
                {
                    double turn = rest / corner;
                    away = (outward * (float)Math.Cos(turn)) + (along * (float)Math.Sin(turn));
                    edge = (outward * (reach - corner)) + (along * half) + (away * corner);
                    return;
                }

                rest -= quarter;
                Vector2 next = -outward;
                outward = along;
                along = next;
            }
        }
    }
}
