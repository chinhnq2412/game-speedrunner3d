using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Builds the open snow around the decks as one height field: level with the road beside it, rising to soft hills farther
    /// out, five metres deep under the islands of zone 1, with loose drifts along the edges. Every piece uses the same columns
    /// and the same height rule, so the pieces meet without a gap. Where the road hangs in the air there is no ground at all: it ends at the
    /// start of such a stretch and goes on behind it. Only beside zone 4 a mountain stands: its snow rises on the hill side from below the
    /// clouds to a little above the road. Plain numbers, no engine calls.
    /// </summary>
    public sealed class GroundMeshBuilder
    {
        /// <summary>First area beside which the snow has its colour of the night. It goes on to the end of the road. Before it the road hangs in the air.</summary>
        public const AreaId Night = AreaId.Plaza8;

        private const float RowStep = 5f;
        private const float NearStep = 3f;
        private const float NearHalf = 30f;
        private const float FarHalf = 150f;
        private const float Growth = 1.45f;
        private const float BehindHall = 90f;
        private const float BeyondEnd = 150f;

        // Each piece in the picture is a draw of its own, and from the hall the fog ends at 200 m: three pieces lie before it. The mountain
        // has more triangles in a metre, so its pieces are shorter and leave the picture sooner.
        private const float PieceLength = 84f, MountainPiece = 60f;
        private const float Hidden = -2f;
        private const float NormalReach = 0.7f;
        private const float LowRise = 0.5f;

        // The hill beside the road falls and its humps grow with the height of the road up to here, a little above plaza 3. Farther up the hill
        // only moves up with the road, or the humps beside zone 9 would be as high as houses.
        private const float HighestHill = 45f;

        // The mountain, in metres above the road and to the hill side of its middle: the foot of its slope lies below the clouds, its crest a
        // little above the road. Farther back it goes over into the hills that lie behind every road.
        private const float FootHeight = -34f, CrestHeight = 4f;
        private const float FootAt = 12f, CrestAt = 58f;
        private const float BackFrom = 75f, BackTo = 140f;
        private const float MountainHumps = 0.6f;

        // Below this height nothing is built: the clouds cover it.
        private const float Clouds = -33f;

        // At both ends of its zone the snow of the plaza falls away: nowhere in the first metre, so that the pieces beside the plaza stay as
        // they are without a mountain, and everywhere within 20 m, a little earlier here and later there.
        private const float EdgeFrom = 1f, EdgeWander = 5f, EdgeLength = 14f;
        private const float SteepStep = 2.5f;

        // Where the road goes out into the air the snow breaks off, within a few metres: only the first keys lie over it, and what falls from
        // the road falls past it.
        private const float CliffWander = 2.5f, CliffLength = 9f, CliffPiece = 14f;

        // Share of that fall which its light shows. With all of it the edge would turn from the low sun and go blue.
        private const float EdgeLight = 0.35f;

        // In the night the road is the brightest thing. The dye of the snow comes on over so many metres before the first area of the night.
        private const float DuskLength = 30f;

        // How much less white the snow is where the slope is steepest.
        private const float SlopeShade = 0.4f;

        private readonly AreaSpace _space;
        private readonly PaletteData _palette;
        private readonly List<DeckBox> _decks = new List<DeckBox>();

        // First and last world Z of every stretch of road with nothing below it, in the order of the road.
        private readonly List<Vector2> _air = new List<Vector2>();
        private readonly List<float> _columns = new List<float>();
        private readonly Color32 _snow;
        private readonly Color32 _golden;
        private readonly Color32 _night;
        private readonly Color32 _track;
        private readonly float _basinFrom = float.MaxValue;
        private readonly float _basinTo = float.MinValue;
        private readonly float _basinDepth;
        private readonly float _mountainFrom = float.MaxValue;
        private readonly float _mountainTo = float.MinValue;
        private readonly float _nightFrom = float.MaxValue;
        private readonly bool _hall;
        private readonly float _firstZ;
        private readonly float _lastZ;

        /// <summary>Creates a builder.</summary>
        /// <param name="space">Where the areas lie.</param>
        /// <param name="palette">Checked colours.</param>
        public GroundMeshBuilder(AreaSpace space, PaletteData palette)
        {
            _space = space ?? throw new ArgumentNullException(nameof(space));
            _palette = palette ?? throw new ArgumentNullException(nameof(palette));
            _snow = palette.Colour("snow");
            _golden = palette.Colour("snowGolden");
            _night = palette.Colour("snowNight");
            _track = palette.Colour("track");
            _firstZ = float.MaxValue;
            _lastZ = float.MinValue;
            for (int i = 0; i < AreaSpace.AreaCount; i++)
            {
                var area = (AreaId)i;
                if (!space.Has(area))
                {
                    continue;
                }

                AreaData data = space.Data(area);
                float near = area == AreaId.Hall ? data.deck.centre[1] - data.deck.radius : 0f;
                space.ToWorld(area, near, 0f, out _, out _, out float from);
                space.ToWorld(area, space.OpenLength(area), 0f, out _, out _, out float to);
                if (area >= Night)
                {
                    _nightFrom = Math.Min(_nightFrom, from);
                }

                _firstZ = Math.Min(_firstZ, from);
                _lastZ = Math.Max(_lastZ, to);
                if (area == AreaId.Hall)
                {
                    _hall = true;
                    float half = data.deck.neckHalfWidth;
                    _decks.Add(new DeckBox { X0 = -half, X1 = half, Z0 = data.deck.centre[1], Z1 = to });
                }
                else if (data.islands != null && data.islands.Length > 0)
                {
                    _basinFrom = from;
                    _basinTo = to;
                    _basinDepth = data.basinDepth;
                    foreach (IslandData island in data.islands)
                    {
                        float middle = -island.u;
                        _decks.Add(new DeckBox { X0 = middle - (island.width / 2f), X1 = middle + (island.width / 2f), Z0 = from + island.m[0], Z1 = from + island.m[1] });
                    }
                }
                else if (AreaParts.Has(data))
                {
                    if (Footing.HasMountain(area))
                    {
                        _mountainFrom = from;
                        _mountainTo = to;
                    }

                    AddParts(area, data);
                }
                else
                {
                    AddDeck(Footing.Hangs(space, area, 0f), -data.width / 2f, data.width / 2f, from, to);
                }
            }

            SetColumns();
        }

        /// <summary>
        /// Splits the ground into pieces of about 84 m that can leave the view one by one: from behind the hall to beyond the last area,
        /// without the stretches where the road hangs in the air: there only the snow that breaks off at both ends, a short piece each. The
        /// mountain has pieces of its own, of about 60 m.
        /// </summary>
        /// <returns>World Z where each piece starts (x) and ends (y), rising.</returns>
        public List<Vector2> Pieces()
        {
            var pieces = new List<Vector2>();
            float from = _firstZ - BehindHall;
            foreach (Vector2 air in _air)
            {
                AddStretch(pieces, from, air.x);
                pieces.Add(new Vector2(air.x, air.x + CliffPiece));
                pieces.Add(new Vector2(air.y - CliffPiece, air.y));
                from = air.y;
            }

            if (from < _lastZ)
            {
                AddStretch(pieces, from, _lastZ + BeyondEnd);
            }

            return pieces;
        }

        /// <summary>Builds one piece.</summary>
        /// <param name="fromZ">World Z where it starts, from <see cref="Pieces"/>.</param>
        /// <param name="toZ">World Z where it ends.</param>
        /// <returns>The mesh in world space.</returns>
        public MeshLists<SurfaceVertex> Build(float fromZ, float toZ)
        {
            var mesh = new MeshLists<SurfaceVertex>();
            float middle = (fromZ + toZ) / 2f;
            if ((middle > _mountainFrom && middle < _mountainTo) || IsInAir(middle))
            {
                AddSteep(mesh, fromZ, toZ, ShadeAt(middle));
                return mesh;
            }

            int rows = Math.Max(1, (int)Math.Ceiling((toZ - fromZ) / RowStep));
            int width = _columns.Count;
            Color32 shade = ShadeAt(middle);
            for (int r = 0; r <= rows; r++)
            {
                float z = fromZ + ((toZ - fromZ) * r / rows);
                foreach (float x in _columns)
                {
                    mesh.Vertices.Add(GroundVertex(x, z, shade));
                }
            }

            for (int r = 0; r < rows; r++)
            {
                float z0 = fromZ + ((toZ - fromZ) * r / rows);
                float z1 = fromZ + ((toZ - fromZ) * (r + 1) / rows);
                for (int c = 0; c < width - 1; c++)
                {
                    if (IsHidden(_columns[c], _columns[c + 1], z0, z1))
                    {
                        continue;
                    }

                    int a = (r * width) + c;
                    mesh.Quad(a, a + width, a + width + 1, a + 1);
                }
            }

            AddDrifts(mesh, fromZ, toZ, shade);
            return mesh;
        }

        /// <summary>Height of the open snow.</summary>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>World Y. Under a deck it lies a little lower, out of sight.</returns>
        public float Height(float x, float z)
        {
            return Height(x, z, MountainShare(x, z), CliffShare(x, z));
        }

        // How much of the height of the road the hill beside it has lost: slowly at first, at a different distance everywhere.
        private static float Shoulder(float x, float z, float outside)
        {
            float shift = 26f * (SnowShape.Layers((x * 0.017f) + 5f, z * 0.02f, 8) - 0.5f);
            return 0.8f * SnowShape.Step(12f, 118f, outside + shift);
        }

        // Height of the slope of the mountain above the road, without its waves and humps.
        private static float Slope(float x)
        {
            return SnowShape.Lerp(FootHeight, CrestHeight, SnowShape.Step(FootAt, CrestAt, -x));
        }

        private static void AddPieces(List<Vector2> pieces, float from, float to, float length = PieceLength)
        {
            if (to <= from)
            {
                return;
            }

            int count = Math.Max(1, (int)Math.Round((to - from) / length));
            float start = from;
            for (int i = 1; i <= count; i++)
            {
                float end = from + ((to - from) * i / count);
                pieces.Add(new Vector2(start, end));
                start = end;
            }
        }

        // The snow before and behind the mountain keeps the borders that it has without it.
        private void AddStretch(List<Vector2> pieces, float from, float to)
        {
            if (_mountainTo > _mountainFrom && _mountainFrom >= from && _mountainTo <= to)
            {
                AddPieces(pieces, from, _mountainFrom);
                AddPieces(pieces, _mountainFrom, _mountainTo, MountainPiece);
                from = _mountainTo;
            }

            AddPieces(pieces, from, to);
        }

        // Which part of the snow is mountain: 0 beside the plazas and far behind the crest, 1 along the zone.
        private float MountainShare(float x, float z)
        {
            float inside = Math.Min(z - _mountainFrom, _mountainTo - z);
            if (inside <= EdgeFrom)
            {
                return 0f;
            }

            float end = z - _mountainFrom < _mountainTo - z ? 2.5f : 7.5f;
            float edge = EdgeFrom + (EdgeWander * SnowShape.Value((x * 0.07f) + 17f, end, 12));
            return SnowShape.Step(edge, edge + EdgeLength, inside) * (1f - SnowShape.Step(BackFrom, BackTo, -x));
        }

        // How far the snow has broken off where the road hangs in the air: 0 at both ends and outside, 1 a few metres in.
        private float CliffShare(float x, float z)
        {
            foreach (Vector2 air in _air)
            {
                float inside = Math.Min(z - air.x, air.y - z);
                if (inside > 0f)
                {
                    float edge = CliffWander * SnowShape.Value((x * 0.09f) + 31f, z - air.x < air.y - z ? 2.5f : 7.5f, 12);
                    return SnowShape.Step(edge, edge + CliffLength, inside);
                }
            }

            return 0f;
        }

        private bool IsInAir(float z)
        {
            foreach (Vector2 air in _air)
            {
                if (z > air.x && z < air.y)
                {
                    return true;
                }
            }

            return false;
        }

        private float Height(float x, float z, float mountain, float cliff)
        {
            float outside = DeckDistance(x, z);
            float road = RoadHeight(z);
            float high = Math.Min(HighestHill, road);
            float beside = (high * (1f - Shoulder(x, z, outside))) + (road - high);
            float free = SnowShape.Step(0f, 4f, outside);
            float along = SnowShape.Layers((x * 0.03f) + 3f, z * 0.024f, 6);
            float waves = 0.36f * (SnowShape.Layers(x * 0.16f, z * 0.11f, 3) - 0.42f) * (0.25f + (0.75f * free));
            float hills = SnowShape.Step(9f, 75f, outside) * (1.2f + (11f * Math.Max(0f, SnowShape.Layers((x * 0.021f) + 7f, z * 0.016f, 5) - 0.28f)));

            // Beside the high road the hill is no table: humps of different height stand on its shoulder.
            hills += high * SnowShape.Step(5f, 26f, outside) * (0.42f * Math.Max(0f, along - 0.34f));
            float height = beside + DeckMeshBuilder.GroundHeight + waves + hills;
            height -= 0.45f * Math.Min(1f, Math.Max(0f, (-outside / 0.5f) + 0.25f));
            if (mountain > 0f)
            {
                // The humps grow with the slope: none of them looks out of the clouds on the sky side.
                float humps = MountainHumps * hills * SnowShape.Step(FootAt, CrestAt, -x);
                height = SnowShape.Lerp(height, road + DeckMeshBuilder.GroundHeight + Slope(x) + waves + humps, mountain);
            }

            if (cliff > 0f)
            {
                height = SnowShape.Lerp(height, road + DeckMeshBuilder.GroundHeight + FootHeight + waves, cliff);
            }

            float basin = SnowShape.Step(_basinFrom + 1.5f, _basinFrom + 8f, z) * (1f - SnowShape.Step(_basinTo - 8f, _basinTo - 1.5f, z))
                * (1f - SnowShape.Step(9f, 24f, Math.Abs(x)));
            if (_basinTo > _basinFrom && basin > 0f)
            {
                height = SnowShape.Lerp(height, road - _basinDepth + (0.9f * (SnowShape.Layers(x * 0.2f, z * 0.17f, 9) - 0.5f)), basin);
            }

            return height;
        }

        private void AddParts(AreaId area, AreaData zone)
        {
            foreach (PartSlab slab in PartSlab.Of(zone))
            {
                _space.ToWorld(area, slab.Near, 0f, out _, out _, out float from);
                _space.ToWorld(area, slab.Far, 0f, out _, out _, out float to);
                AddDeck(slab.Hangs && !Footing.HasMountain(area), -slab.Left, -slab.Right, from, to);
            }
        }

        // A deck in the snow or along the mountain has ground beside it; one in the air only leaves the ground out.
        private void AddDeck(bool hangs, float x0, float x1, float from, float to)
        {
            if (!hangs)
            {
                _decks.Add(new DeckBox { X0 = x0, X1 = x1, Z0 = from, Z1 = to });
                return;
            }

            int last = _air.Count - 1;
            if (last >= 0 && from <= _air[last].y + 0.01f)
            {
                _air[last] = new Vector2(_air[last].x, to);
            }
            else
            {
                _air.Add(new Vector2(from, to));
            }
        }

        private void SetColumns()
        {
            var right = new List<float>();
            float step = NearStep;
            for (float x = 0f; x < FarHalf; x += step)
            {
                right.Add(x);
                step = x >= NearHalf ? step * Growth : NearStep;
            }

            right.Add(FarHalf);
            for (int i = right.Count - 1; i > 0; i--)
            {
                _columns.Add(-right[i]);
            }

            _columns.AddRange(right);
        }

        // Closer rows than beside the other roads, because the snow falls away steeply at both ends of the zone. A vertex is made when the first
        // face needs it: most of the grid lies below the clouds.
        private void AddSteep(MeshLists<SurfaceVertex> mesh, float fromZ, float toZ, Color32 shade)
        {
            int rows = Math.Max(1, (int)Math.Ceiling((toZ - fromZ) / SteepStep));
            int width = _columns.Count;
            var deep = new bool[(rows + 1) * width];
            var made = new int[deep.Length];
            for (int i = 0; i < deep.Length; i++)
            {
                float z = fromZ + ((toZ - fromZ) * (i / width) / rows);
                deep[i] = Height(_columns[i % width], z) < RoadHeight(z) + Clouds;
                made[i] = -1;
            }

            for (int i = 0; i < rows * width; i++)
            {
                if (i % width == width - 1 || (deep[i] && deep[i + 1] && deep[i + width] && deep[i + width + 1]))
                {
                    continue;
                }

                mesh.Quad(Corner(i), Corner(i + width), Corner(i + width + 1), Corner(i + 1));
            }

            int Corner(int i)
            {
                if (made[i] < 0)
                {
                    made[i] = mesh.Vertices.Count;
                    mesh.Vertices.Add(GroundVertex(_columns[i % width], fromZ + ((toZ - fromZ) * (i / width) / rows), shade));
                }

                return made[i];
            }
        }

        private SurfaceVertex GroundVertex(float x, float z, Color32 shade)
        {
            float height = Height(x, z);
            Vector3 normal = NormalAt(x, z);
            return DeckMeshBuilder.Vertex(new Vector3(x, height, z), normal, Tint(shade, x, z, height));
        }

        // The climb of the road is left out, as with the keys: beside the ramp the snow would turn from the low sun and go blue.
        private Vector3 NormalAt(float x, float z)
        {
            float before = RoadHeight(z - NormalReach);
            float behind = RoadHeight(z + NormalReach);
            float climb = Math.Min(HighestHill, behind) - Math.Min(HighestHill, before);
            float above = behind - before - climb;
            float beside = 1f - Shoulder(x, z, DeckDistance(x, z));
            float along = Height(x, z - NormalReach) - Height(x, z + NormalReach) + (climb * beside) + above;
            float across = Height(x - NormalReach, z) - Height(x + NormalReach, z);
            float mountain = MountainShare(x, z);
            float cliff = CliffShare(x, z);
            if (mountain > 0f || cliff > 0f)
            {
                // The same snow without the edges at which the mountain begins and ends, or at which it breaks off.
                along = SnowShape.Lerp(Height(x, z - NormalReach, mountain, cliff) - Height(x, z + NormalReach, mountain, cliff), along, EdgeLight);
                across = SnowShape.Lerp(Height(x - NormalReach, z, mountain, cliff) - Height(x + NormalReach, z, mountain, cliff), across, EdgeLight);
            }

            return SnowShape.Up(across, along, 2f * NormalReach);
        }

        // Hollows are bluish, crests are bright; the deep basin is a little darker so the islands stand out.
        private Color32 Tint(Color32 shade, float x, float z, float height)
        {
            float depth = RoadHeight(z) - height;
            float share = 0.80f + (0.3f * (SnowShape.Layers(x * 0.13f, z * 0.13f, 17) - 0.5f)) - (0.08f * Math.Min(4f, Math.Max(0f, depth - 0.6f)));

            float mountain = MountainShare(x, z);
            if (mountain > 0f)
            {
                // The mountain is no hollow. Only where its slope is steep it is less white: it faces the low sun there and would burn out.
                float rise = SnowShape.Step(FootAt, CrestAt, -x);
                share += mountain * ((0.08f * Math.Min(4f, Math.Max(0f, depth - 0.6f))) - (SlopeShade * 4f * rise * (1f - rise)));
            }
            else
            {
                // Under the gaps of zone 1 the floor lies in the shade of the islands.
                share -= 0.9f * SnowShape.Step(2.5f, 4f, depth) * (1f - SnowShape.Step(3f, 11f, Math.Abs(x)));
            }

            // The snow of the slope has the warm colour of the low sun.
            Color32 snow = mountain > 0f ? Hex.Mix(_snow, _golden, mountain) : _snow;
            Color32 colour = share < 0f ? Hex.Mix(shade, _track, -share) : Hex.Mix(shade, snow, share);
            colour.a = 255;
            return AtNight(colour, z);
        }

        // The light of the night is for the keys: under it white snow would stay white and outshine them.
        private Color32 AtNight(Color32 colour, float z)
        {
            float share = _nightFrom < float.MaxValue ? SnowShape.Step(_nightFrom - DuskLength, _nightFrom, z) : 0f;
            return share > 0f ? Hex.Mix(colour, Hex.Times(colour, _night), share) : colour;
        }

        private Color32 ShadeAt(float z)
        {
            string id = _space.TryFind(z, out AreaId area) ? _space.Data(area).palette : "hall";
            return Hex.Parse(_palette.Group(id).snowShade);
        }

        private float RoadHeight(float z)
        {
            float inside = Math.Min(_lastZ, Math.Max(_firstZ, z));
            if (!_space.TryFind(inside, out AreaId area))
            {
                return 0f;
            }

            _space.ToRoad(area, 0f, inside, out float m, out _);
            _space.ToWorld(area, m, 0f, out _, out float y, out _);
            return y;
        }

        private float DeckDistance(float x, float z)
        {
            float least = float.MaxValue;
            foreach (DeckBox box in _decks)
            {
                float oz = Math.Max(box.Z0 - z, z - box.Z1);
                if (oz > least)
                {
                    // Too far along the road already. The rows of a winding road are many boxes.
                    continue;
                }

                float ox = Math.Max(box.X0 - x, x - box.X1);
                float outside = (float)Math.Sqrt((Math.Max(0f, ox) * Math.Max(0f, ox)) + (Math.Max(0f, oz) * Math.Max(0f, oz))) + Math.Min(0f, Math.Max(ox, oz));
                least = Math.Min(least, outside);
            }

            if (_hall)
            {
                DeckData deck = _space.Data(AreaId.Hall).deck;
                float dx = x - deck.centre[0];
                float dz = z - deck.centre[1];
                least = Math.Min(least, (float)Math.Sqrt((dx * dx) + (dz * dz)) - deck.radius);
            }

            return least;
        }

        private bool IsHidden(float x0, float x1, float z0, float z1)
        {
            bool overBasin = z1 > _basinFrom && z0 < _basinTo;
            return !overBasin && DeckDistance(x0, z0) < Hidden && DeckDistance(x1, z0) < Hidden && DeckDistance(x0, z1) < Hidden && DeckDistance(x1, z1) < Hidden;
        }

        // Drifts outside the banks: a low one on each side for every eight metres, and here and there a large one farther out.
        private void AddDrifts(MeshLists<SurfaceVertex> mesh, float fromZ, float toZ, Color32 shade)
        {
            const float Every = 8f;
            for (int i = (int)Math.Ceiling(fromZ / Every); i * Every < toZ; i++)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float chance = SnowShape.Hash(i, side, 71);
                    float z = (i * Every) + (SnowShape.Hash(i, side, 72) * 6f);
                    float size = SnowShape.Hash(i, side, 73);
                    float away = SnowShape.Hash(i, side, 74);
                    if (chance > 0.35f)
                    {
                        AddDriftAt(mesh, side, z, new Vector2(0.9f + (1.3f * size), 1.4f + (2.2f * size)), 0.16f + (0.24f * chance), away * 4f, shade);
                    }

                    if (chance < 0.45f)
                    {
                        AddDriftAt(mesh, side, z + 3f, new Vector2(3f + (2.5f * size), 4.5f + (4f * size)), 0.7f + (0.9f * away), 3f + (9f * away), shade);
                    }
                }
            }
        }

        // Beside the deck, so far away that the feet of the drift stay behind the bank. None hangs over the edge where the snow falls away.
        private void AddDriftAt(MeshLists<SurfaceVertex> mesh, int side, float z, Vector2 half, float rise, float farther, Color32 shade)
        {
            float x = side * (2f + half.x);
            while (Math.Abs(x) < NearHalf && DeckDistance(x, z) < 2.3f + half.x)
            {
                x += side;
            }

            x += side * farther;
            float reach = 1.25f * half.y;
            if (MountainShare(x, z - reach) + MountainShare(x, z + reach) + CliffShare(x, z - reach) + CliffShare(x, z + reach) <= 0f)
            {
                AddDrift(mesh, x, z, half, rise, shade);
            }
        }

        // half: size to the side and along the road. The wind piles snow slowly and drops it steeply: the crest lies off the middle.
        private void AddDrift(MeshLists<SurfaceVertex> mesh, float x, float z, Vector2 half, float rise, Color32 shade)
        {
            // A low one is a ripple of a hand's height beside the road: half the points show it as well.
            int sides = rise < LowRise ? 10 : 12;
            int rings = rise < LowRise ? 3 : 4;
            const float Crest = 0.28f;
            int seed = (int)(x * 7f) + (int)z;
            float lean = SnowShape.Hash(seed, 3, 75) > 0.5f ? Crest : -Crest;
            var middle = new Vector3(x + (half.x * lean), 0f, z - (half.y * Crest * 0.5f));
            int top = mesh.Vertices.Count;
            for (int ring = 0; ring <= rings; ring++)
            {
                float share = ring / (float)rings;
                for (int i = 0; i < (ring == 0 ? 1 : sides); i++)
                {
                    double a = Math.PI * 2.0 * i / sides;
                    var away = new Vector3((float)Math.Sin(a), 0f, (float)Math.Cos(a));
                    float edge = 0.78f + (0.44f * SnowShape.Value(away.x * 1.4f, away.z * 1.4f, seed));
                    Vector3 rim = new Vector3(x + (away.x * half.x * edge), 0f, z + (away.z * half.y * edge));
                    Vector3 at = middle + ((rim - middle) * share);

                    // It starts level at its feet and ends level on its crest, so the ground runs into it without an outline.
                    float bell = (1f - (share * share)) * (1f - (share * share));
                    float slope = 4f * share * (1f - (share * share)) * rise / Math.Max(0.1f, (rim - middle).magnitude);
                    at.y = Height(at.x, at.z) + (rise * bell) - (ring == rings ? 0.05f : 0f);
                    Vector3 fall = (rim - middle).normalized;
                    Vector3 normal = (NormalAt(at.x, at.z) + (fall * slope)).normalized;
                    Color32 ground = Tint(shade, at.x, at.z, Height(at.x, at.z));
                    mesh.Vertices.Add(DeckMeshBuilder.Vertex(at, normal, Hex.Mix(ground, AtNight(_snow, at.z), 0.4f * bell)));
                }
            }

            for (int i = 0; i < sides; i++)
            {
                int next = (i + 1) % sides;
                mesh.Triangle(top, top + 1 + i, top + 1 + next);
                for (int ring = 0; ring < rings - 1; ring++)
                {
                    int inner = top + 1 + (ring * sides);
                    int outer = inner + sides;
                    mesh.Quad(inner + i, outer + i, outer + next, inner + next);
                }
            }
        }

        private struct DeckBox
        {
            public float X0;
            public float X1;
            public float Z0;
            public float Z1;
        }
    }
}
