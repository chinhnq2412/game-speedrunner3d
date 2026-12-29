using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The ground and the fixed obstacles of the whole road, made from the area files. UNITY_PLAN.md sections 4.3 and 6.
    /// It holds the only conversion between world axes and area coordinates: X = -u and Z = start of the area + m.
    /// The road ends where a file is missing or a Go gate is shut: what lies behind there is not on this road, even when its file was given.
    /// </summary>
    public sealed class CourseMap : ICourse
    {
        /// <summary>Radius of every runner in metres (LEVEL_DESIGN.md 2.1).</summary>
        public const float RunnerRadius = 0.4f;

        private const float RailHalf = 0.4f;
        private const float CornerRadius = 0.4f;
        private const float WallHeight = 6f;
        private const float RailLength = 0.8f;
        private const float OneWayDepth = 0.21f;
        private const float LongestStep = 1f / 50f;
        private const float StepSlack = 0.002f;
        private const float GateDepth = 0.2f;
        private const float GapToClose = 1.6f;
        private const float KeyWidth = 2f;
        private const float KeyShift = 0.3f;
        private const int KeyShifts = 8;
        private const float ReturnMargin = 0.7f;

        // From the border of a wider part to a runner who passes beside the wall across its end: the wall, the runner, and a little air.
        private const float PastWall = 1.25f;

        // The runner of a training bay faces the runway, so the two sides of the hoop lie along y. 1.2 m leaves 1.6 m between the posts.
        private const float BayPostOffset = 1.2f;

        // Far more than the last bits of a float on this road, so that the search below never leaves out an obstacle that is touched.
        private const float SearchSlack = 0.01f;

        private readonly AreaData[] _data = new AreaData[Road.AreaCount];
        private readonly float[] _startZ = new float[Road.AreaCount];
        private readonly float[] _startY = new float[Road.AreaCount];
        private readonly float[] _endZ = new float[Road.AreaCount];
        private readonly float[] _halfWidth = new float[Road.AreaCount];
        private readonly RampSlope[] _slopes = new RampSlope[Road.AreaCount];
        private readonly ProfileData[] _climbs = new ProfileData[Road.AreaCount];
        private readonly PartDeck[] _decks = new PartDeck[Road.AreaCount];

        // What takes the ground of an area away for a time; null for most.
        private FadeClock[] _fades = new FadeClock[Road.AreaCount];

        // In the order of their first Z; and the last Z that any obstacle up to this one reaches, which never falls.
        private readonly Obstacle[] _obstacles;
        private readonly float[] _reach;
        private readonly OneWay[] _oneWays;
        private readonly float _hallX;
        private readonly float _hallZ;
        private readonly float _hallRadius;
        private readonly float _neckHalf;
        private readonly SpotData[] _alcoves;

        /// <summary>Builds the course.</summary>
        /// <param name="areas">
        /// The area files hall, plaza, zone1 to zone9 and crown in any order. A missing zone leaves a hole in the road, and nothing lies behind it.
        /// </param>
        public CourseMap(IReadOnlyList<AreaData> areas)
        {
            if (areas == null)
            {
                throw new ArgumentNullException(nameof(areas));
            }

            foreach (AreaData area in areas)
            {
                Assign(area);
            }

            EndRoad();
            LastZone = CountZones();
            PlaceAreas();
            AreaData hall = _data[(int)AreaId.Hall];
            _alcoves = hall != null && hall.alcoves != null ? hall.alcoves : new SpotData[0];
            if (hall != null)
            {
                _hallX = hall.deck.centre[0];
                _hallZ = hall.deck.centre[1];
                _hallRadius = hall.deck.radius;
                _neckHalf = hall.deck.neckHalfWidth;
            }

            var obstacles = new List<Obstacle>();
            var oneWays = new List<OneWay>();
            AddHall(obstacles, hall);
            for (int zone = 1; zone < Road.ZoneCount; zone++)
            {
                AddPlaza(obstacles, oneWays, Road.Behind(zone));
            }

            for (int zone = 2; zone <= Road.ZoneCount; zone++)
            {
                AddWalledZone(obstacles, Road.Zone(zone));
            }

            AddCrown(obstacles, oneWays);
            AddFences(obstacles, _data[(int)AreaId.Zone2]);
            AddShelters(obstacles, _data[(int)AreaId.Zone3]);

            // Those that begin at the same place keep the order in which they were added. A runner in a corner is pushed out by one after the
            // other, and a longer road behind it must not change that: Array.Sort alone would.
            _obstacles = obstacles.OrderBy(obstacle => obstacle.MinZ).ToArray();
            _oneWays = oneWays.ToArray();
            _reach = new float[_obstacles.Length];
            float reach = float.MinValue;
            for (int i = 0; i < _reach.Length; i++)
            {
                reach = Math.Max(reach, _obstacles[i].MaxZ);
                _reach[i] = reach;
            }
        }

        /// <summary>
        /// Gets the number of the last zone a runner can reach: 1 to 9. The count stops at a zone without a file, at one that is closed by a
        /// fence, and at a shut Go gate.
        /// </summary>
        public int LastZone { get; }

        /// <summary>Gives the data of an area. The plazas share one object.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The data, or null when the area is not on this road: its file was not given, or a Go gate before it is shut.</returns>
        public AreaData Data(AreaId area)
        {
            return _data[(int)area];
        }

        /// <summary>Gives the length of an area in its own m; along the slope in zones 3 and 9.</summary>
        /// <param name="area">The area.</param>
        /// <returns>Metres; where the build closes the area with a fence, the m of that fence.</returns>
        public float LengthOf(AreaId area)
        {
            AreaData data = _data[(int)area];
            if (data == null)
            {
                return 0f;
            }

            return data.closedAt > 0f ? data.closedAt : area == AreaId.Hall ? data.deck.neckToY : data.length;
        }

        /// <summary>Gives the m at which a runner touches the fence that closes an area in this build.</summary>
        /// <param name="area">The area.</param>
        /// <returns>m of the runner's middle at the fence, or 0 when the area is open to its end.</returns>
        public float ClosedTouchM(AreaId area)
        {
            AreaData data = _data[(int)area];
            if (data == null || data.closedAt <= 0f)
            {
                return 0f;
            }

            return data.closedAt - FenceHalf(data) - RunnerRadius;
        }

        /// <summary>
        /// Tells whether the Go gate of a plaza is shut because this build has no zone behind it. Nobody gets past a shut gate, and
        /// the run ends on the Bank key in front of it.
        /// </summary>
        /// <param name="plaza">The plaza.</param>
        /// <returns>True for a plaza with a shut gate; false for every other area.</returns>
        public bool IsShut(AreaId plaza)
        {
            AreaData data = Road.IsPlaza(plaza) ? _data[(int)plaza] : null;
            return data != null && data.go.shutFrom > 0 && Road.NumberOf(plaza) >= data.go.shutFrom;
        }

        /// <summary>Tells whether an area is a plaza, as <see cref="Road.IsPlaza"/> does.</summary>
        /// <param name="area">The area.</param>
        /// <returns>True for a plaza.</returns>
        public static bool IsPlaza(AreaId area)
        {
            return Road.IsPlaza(area);
        }

        /// <summary>Gives the area behind a zone, as <see cref="Road.Behind"/> does, and plaza 1 for whoever has not begun a zone.</summary>
        /// <param name="zone">Number of the zone, 1 to 9; 0 for none.</param>
        /// <returns>The plaza, or the Crown.</returns>
        public static AreaId PlazaBehind(int zone)
        {
            return Road.Behind(Math.Max(1, zone));
        }

        /// <summary>Gives the m at which the way of a runner ends in an area: at a closed fence, at a shut gate, at the steps of the Crown, or where the area ends.</summary>
        /// <param name="area">The area.</param>
        /// <returns>m of the runner's middle at the fence, the gate or the steps, else the length of the area.</returns>
        public float WayEndM(AreaId area)
        {
            float closed = ClosedTouchM(area);
            if (HasSteps(_data[(int)area]))
            {
                return _data[(int)area].steps.m - RunnerRadius;
            }

            return closed > 0f ? closed : IsShut(area) ? _data[(int)area].go.lineM - PostWidth() * 0.5f - RunnerRadius : LengthOf(area);
        }

        /// <summary>Tells which area a place on the road belongs to.</summary>
        /// <param name="z">World Z.</param>
        /// <returns>The area; the hall before the road starts and the last area behind its end.</returns>
        public AreaId AreaAt(float z)
        {
            int found = Road.AreaCount - 1;
            while (found > 0 && (_data[found] == null || !(z >= _startZ[found])))
            {
                found--;
            }

            return (AreaId)found;
        }

        /// <summary>
        /// Gives the height of the road at a place, over a gap and beside the deck too. What stands along the road stands at this height.
        /// </summary>
        /// <param name="z">World Z.</param>
        /// <returns>World Y: 0 up to the foot of the ramp of zone 3, and from there on what the ramps and the climbs before it have risen.</returns>
        public float RoadY(float z)
        {
            int index = (int)AreaAt(z);
            float along = z - _startZ[index];
            float climbed = _slopes[index].Exists ? _slopes[index].OnMap(along) * _slopes[index].Sin / _slopes[index].Cos : 0f;
            if (_climbs[index] != null)
            {
                climbed += RoadLine.At(_climbs[index], AlongRoad(index, along));
            }

            return _startY[index] + climbed;
        }

        /// <summary>
        /// Gives the smooth centre line of the road, which cameras, crew and guides follow. The ground itself lies in rows that jump sideways
        /// by up to 0.85 m; <see cref="TryWidth"/> knows them.
        /// </summary>
        /// <param name="area">The area.</param>
        /// <param name="m">Along the road.</param>
        /// <returns>u of the line; 0 on a straight road and over a gap of zone 1, where each island has its own.</returns>
        public float CentreU(AreaId area, float m)
        {
            PartDeck deck = _decks[(int)area];
            if (deck != null)
            {
                return deck.CentreU(m);
            }

            return area == AreaId.Zone1 && TryWidth(area, m, out float middle, out _) ? middle : 0f;
        }

        /// <summary>Tells whether nothing stands at the sides of the road.</summary>
        /// <param name="area">The area.</param>
        /// <param name="m">Along the road.</param>
        /// <returns>True where who leaves the deck sideways falls: in all of zone 1, and in the open parts of zones 4 to 9.</returns>
        public bool IsOpen(AreaId area, float m)
        {
            if (_data[(int)area] == null || !(m >= 0f && m <= LengthOf(area)))
            {
                return false;
            }

            PartDeck deck = _decks[(int)area];
            return deck != null ? deck.IsOpen(m) : area == AreaId.Zone1;
        }

        /// <summary>Tells how wide the road is at a place. A hole in a row does not make it narrower.</summary>
        /// <param name="area">The area.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="middle">u of the middle of the ground: of the island in zone 1, of the row in zones 4 to 9.</param>
        /// <param name="half">Half of its width in metres.</param>
        /// <returns>False over a gap and outside the area.</returns>
        public bool TryWidth(AreaId area, float m, out float middle, out float half)
        {
            middle = 0f;
            half = _halfWidth[(int)area];
            AreaData data = _data[(int)area];
            if (data == null || area == AreaId.Hall)
            {
                return false;
            }

            if (area != AreaId.Zone1)
            {
                bool there = m >= 0f && m <= LengthOf(area);
                if (there && _decks[(int)area] != null)
                {
                    _decks[(int)area].Width(m, out middle, out half);
                }

                return there;
            }

            int island = IslandAt(data, m);
            if (island < 0)
            {
                return false;
            }

            middle = data.islands[island].u;
            half = data.islands[island].width * 0.5f;
            return true;
        }

        /// <summary>
        /// Gives the point beside an open road at which somebody has left it who is thrown off sideways: straight beside him, and a little
        /// along the road where the end of a wall stands there, before and behind a wider part.
        /// </summary>
        /// <param name="area">The area.</param>
        /// <param name="m">Where he is along the road.</param>
        /// <param name="side">1 to the left, -1 to the right.</param>
        /// <returns>World point at the height of the road, clear of its edge.</returns>
        public V3 BesideRoad(AreaId area, float m, float side)
        {
            PartData[] parts = _data[(int)area].parts;
            for (int i = 0; parts != null && i < parts.Length; i++)
            {
                if (parts[i].open && m >= parts[i].m[0] && m < parts[i].m[1])
                {
                    m = Math.Max(parts[i].m[0] + PastWall, Math.Min(parts[i].m[1] - PastWall, m));
                    break;
                }
            }

            TryWidth(area, m, out float middle, out float half);
            return ToWorld(area, m, middle + (side * (half + RunnerRadius)));
        }

        /// <inheritdoc/>
        public bool TryGround(float x, float z, out GroundHit hit)
        {
            AreaId area = AreaAt(z);
            int index = (int)area;
            AreaData data = _data[index];
            hit = new GroundHit { Area = area, Y = _startY[index], SpeedShare = 1f };

            if (data == null)
            {
                return false;
            }

            if (area == AreaId.Hall)
            {
                return OnHall(x, z);
            }

            float along = z - _startZ[index];
            if (area == AreaId.Zone1)
            {
                int island = IslandAt(data, along);
                if (island < 0 || Math.Abs(-x - data.islands[island].u) > data.islands[island].width * 0.5f)
                {
                    return false;
                }

                hit.Deck = island;
                return true;
            }

            if (z > _endZ[index])
            {
                return false;
            }

            PartDeck deck = _decks[index];
            if (deck != null ? !deck.Holds(AlongRoad(index, along), -x) : Math.Abs(x) > _halfWidth[index])
            {
                return false;
            }

            if (_fades[index] != null && _fades[index].IsGone(AlongRoad(index, along), -x))
            {
                return false;
            }

            if (_slopes[index].Exists)
            {
                RampSlope slope = _slopes[index];
                float rampLength = (slope.To - slope.From) * slope.Cos;
                float onRamp = slope.OnMap(along);
                hit.Y += onRamp * slope.Sin / slope.Cos;
                if (onRamp > 0f && onRamp < rampLength)
                {
                    hit.SpeedShare = slope.Share;
                    hit.Rise = slope.Sin / slope.Cos;
                }
            }

            if (_climbs[index] != null)
            {
                // A climb lifts the ground and slows nobody, so it does not tell its rise.
                hit.Y += RoadLine.At(_climbs[index], AlongRoad(index, along));
            }

            return true;
        }

        /// <inheritdoc/>
        public void PushOut(ref float x, ref float z, ref float vx, ref float vz, float feetY, float radius)
        {
            float fromX = x;
            float fromZ = z;

            // A second round settles a runner who was pushed from one obstacle into its neighbour.
            for (int round = 0; round < 2; round++)
            {
                bool touched = false;
                for (int i = FirstNear(z - radius - SearchSlack); i < _obstacles.Length; i++)
                {
                    if (_obstacles[i].MinZ > z + radius)
                    {
                        break;
                    }

                    if (_obstacles[i].MaxZ > z - radius)
                    {
                        touched |= _obstacles[i].PushOut(ref x, ref z, ref vx, ref vz, feetY, radius);
                    }
                }

                touched |= KeepInHall(ref x, ref z, ref vx, ref vz, radius);
                if (!touched)
                {
                    break;
                }
            }

            for (int i = 0; i < _oneWays.Length; i++)
            {
                _oneWays[i].Corner(fromX, fromZ, ref x, ref z, ref vx, ref vz);
                _oneWays[i].Hold(x, ref z, ref vz);
            }
        }

        /// <inheritdoc/>
        public void ToRoad(AreaId area, float x, float z, out float m, out float u)
        {
            u = -x;
            m = AlongRoad((int)area, z - _startZ[(int)area]);
        }

        /// <inheritdoc/>
        public V3 ToWorld(AreaId area, float m, float u)
        {
            int index = (int)area;
            RampSlope slope = _slopes[index];
            float along = m;
            float y = _startY[index];
            if (slope.Exists && m > slope.From)
            {
                float onRamp = Math.Min(m, slope.To) - slope.From;
                along = slope.From + onRamp * slope.Cos + Math.Max(0f, m - slope.To);
                y += onRamp * slope.Sin;
            }

            if (_climbs[index] != null)
            {
                y += RoadLine.At(_climbs[index], m);
            }

            return new V3(-u, y, _startZ[index] + along);
        }

        /// <inheritdoc/>
        public V3 ReturnPoint(int deck, float m)
        {
            float[] point = ReturnKey(deck, m);
            return ToWorld(AreaId.Zone1, point[0], point[1]);
        }

        /// <summary>
        /// Gives the place where a co-player climbs out, chosen so that Tavi's strip stays free: in the row of the return key,
        /// on the key beside it, moved outwards as far as needed. The side on which it fell comes first, so that its way out does not cross
        /// the strip either.
        /// </summary>
        /// <param name="deck">Number of the island, from 0.</param>
        /// <param name="m">Where the runner left the island.</param>
        /// <param name="fromU">u where the runner is now.</param>
        /// <param name="taviU">Tavi's line.</param>
        /// <param name="feet">World point.</param>
        /// <returns>False when no such place is outside the strip.</returns>
        public bool TryClearReturn(int deck, float m, float fromU, float taviU, out V3 feet)
        {
            return TryClearReturn(deck, m, fromU, taviU, ReturnMargin, out feet);
        }

        /// <summary>The same with a wish for more room: who comes up while Tavi is still far off does not know its line yet.</summary>
        /// <param name="deck">Number of the island, from 0.</param>
        /// <param name="m">Where the runner left the island.</param>
        /// <param name="fromU">u where the runner is now.</param>
        /// <param name="taviU">Tavi's line.</param>
        /// <param name="margin">Metres beside the strip that are worth a way outwards.</param>
        /// <param name="feet">World point.</param>
        /// <returns>False when no such place is outside the strip.</returns>
        internal bool TryClearReturn(int deck, float m, float fromU, float taviU, float margin, out V3 feet)
        {
            IslandData island = _data[(int)AreaId.Zone1].islands[deck];
            float[] key = ReturnKey(deck, m);
            float room = island.width * 0.5f - 1f;
            float strip = CrewSight.StripHalfOn(island);
            float best = 0f;
            float widest = -1f;
            float side = fromU >= taviU ? 1f : -1f;
            for (int i = 0; i < 2 * KeyShifts && (i != KeyShifts || widest <= strip); i++)
            {
                float u = key[1] + (i < KeyShifts ? side : -side) * (KeyWidth + i % KeyShifts * KeyShift);
                float clear = Math.Min(strip + margin, Math.Abs(u - taviU));
                if (Math.Abs(u - island.u) <= room && clear > widest)
                {
                    widest = clear;
                    best = u;
                }
            }

            feet = ToWorld(AreaId.Zone1, key[0], best);
            return widest > strip;
        }

        private static int IslandAt(AreaData zone, float m)
        {
            for (int i = 0; i < zone.islands.Length; i++)
            {
                if (m >= zone.islands[i].m[0] && m <= zone.islands[i].m[1])
                {
                    return i;
                }
            }

            return -1;
        }

        private static bool HasSteps(AreaData area)
        {
            return area != null && area.steps != null && area.steps.count > 0;
        }

        private static float FenceHalf(AreaData yard)
        {
            return yard.fence != null && yard.fence.thickness > 0f ? yard.fence.thickness * 0.5f : RailHalf;
        }

        private float[] ReturnKey(int deck, float m)
        {
            IslandData[] islands = _data[(int)AreaId.Zone1].islands;
            IslandData island = islands[Math.Max(0, Math.Min(islands.Length - 1, deck))];
            return m >= island.returnKey[0] ? island.returnKey : island.earlyReturn;
        }

        private void Assign(AreaData area)
        {
            switch (area.id)
            {
                case "hall":
                    _data[(int)AreaId.Hall] = area;
                    return;
                case "crown":
                    _data[(int)AreaId.Crown] = area;
                    return;
                case "plaza":
                    for (int zone = 1; zone < Road.ZoneCount; zone++)
                    {
                        _data[(int)Road.Behind(zone)] = area;
                    }

                    return;
            }

            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                if (area.id == "zone" + zone.ToString(CultureInfo.InvariantCulture))
                {
                    _data[(int)Road.Zone(zone)] = area;
                    return;
                }
            }

            throw new ArgumentException("unknown area '" + area.id + "'", nameof(area));
        }

        // Takes away what no runner can come to: the area behind a zone whose file was not given, and all behind the first shut Go gate.
        private void EndRoad()
        {
            bool shut = false;
            for (int zone = 1; zone <= Road.ZoneCount; zone++)
            {
                int index = (int)Road.Zone(zone);
                _data[index] = shut ? null : _data[index];
                _data[index + 1] = _data[index] == null ? null : _data[index + 1];
                shut |= IsShut(Road.Behind(zone));
            }
        }

        private int CountZones()
        {
            int last = 0;
            bool goesOn = true;
            while (goesOn && last < Road.ZoneCount && _data[(int)Road.Zone(last + 1)] != null)
            {
                last++;
                goesOn = _data[(int)Road.Zone(last)].closedAt <= 0f && !IsShut(Road.Behind(last));
            }

            return last;
        }

        // An area that is missing stands where it would begin, with a length of 0.
        private void PlaceAreas()
        {
            float z = 0f;
            float y = 0f;
            for (int i = 0; i < Road.AreaCount; i++)
            {
                AreaData data = _data[i];
                _startZ[i] = z;
                _startY[i] = y;
                _endZ[i] = z;
                if (data == null)
                {
                    continue;
                }

                // The plazas share a file, so it cannot name a place; the area behind a zone begins where the zone ends.
                bool ownPlace = i == (int)AreaId.Hall || Road.IsZone((AreaId)i);
                _startZ[i] = ownPlace ? data.originZ : z;
                _halfWidth[i] = data.width * 0.5f;
                _slopes[i] = new RampSlope(data.ramp);
                _climbs[i] = RoadLine.Exists(data.climb) ? data.climb : null;
                _decks[i] = PartDeck.Fits(data) ? new PartDeck(data) : null;
                float length = i == (int)AreaId.Hall ? data.deck.neckToY : data.length;
                if (_slopes[i].Exists)
                {
                    float slope = _slopes[i].To - _slopes[i].From;
                    length += slope * _slopes[i].Cos - slope;
                    y += slope * _slopes[i].Sin;
                }

                if (_climbs[i] != null)
                {
                    y += RoadLine.At(_climbs[i], float.MaxValue);
                }

                z = _startZ[i] + length;
                _endZ[i] = data.closedAt > 0f ? _startZ[i] + data.closedAt : z;
            }
        }

        // The m of a place so many metres on the map behind the start of an area.
        private float AlongRoad(int index, float along)
        {
            RampSlope slope = _slopes[index];
            if (!slope.Exists || along <= slope.From)
            {
                return along;
            }

            float rampLength = (slope.To - slope.From) * slope.Cos;
            return along - slope.From < rampLength ? slope.From + (along - slope.From) / slope.Cos : slope.To + (along - slope.From - rampLength);
        }

        // Number of the first obstacle that a runner may touch who reaches back to this Z. All before it end in front of him.
        private int FirstNear(float z)
        {
            int low = 0;
            int high = _reach.Length;
            while (low < high)
            {
                int middle = (low + high) / 2;
                if (_reach[middle] > z)
                {
                    high = middle;
                }
                else
                {
                    low = middle + 1;
                }
            }

            return low;
        }

        private bool OnHall(float x, float z)
        {
            float dx = x - _hallX;
            float dz = z - _hallZ;
            if (dx * dx + dz * dz <= _hallRadius * _hallRadius || (Math.Abs(dx) <= _neckHalf && dz > 0f))
            {
                return true;
            }

            for (int i = 0; i < _alcoves.Length; i++)
            {
                float ax = x - _alcoves[i].at[0];
                float az = z - _alcoves[i].at[1];
                if (ax * ax + az * az <= _alcoves[i].radius * _alcoves[i].radius)
                {
                    return true;
                }
            }

            return false;
        }

        // The rim rail: a runner stays inside the disc, the neck or one of the two alcoves.
        private bool KeepInHall(ref float x, ref float z, ref float vx, ref float vz, float radius)
        {
            if (_hallRadius <= 0f || z >= _startZ[(int)AreaId.Zone1])
            {
                return false;
            }

            float dx = x - _hallX;
            float dz = z - _hallZ;
            float squared = dx * dx + dz * dz;
            float limit = _hallRadius - radius;
            if (squared <= limit * limit || (dz > 0f && Math.Abs(dx) <= _neckHalf))
            {
                return false;
            }

            float distance = (float)Math.Sqrt(squared);
            float nearest = distance - limit;
            float nx = -dx / distance;
            float nz = -dz / distance;
            for (int i = 0; i < _alcoves.Length; i++)
            {
                float ax = x - _alcoves[i].at[0];
                float az = z - _alcoves[i].at[1];
                float away = (float)Math.Sqrt(ax * ax + az * az);
                float outside = away - (_alcoves[i].radius - radius);
                if (outside <= 0f)
                {
                    return false;
                }

                if (outside < nearest)
                {
                    nearest = outside;
                    nx = -ax / away;
                    nz = -az / away;
                }
            }

            x += nx * nearest;
            z += nz * nearest;
            float into = vx * nx + vz * nz;
            if (into < 0f)
            {
                vx -= into * nx;
                vz -= into * nz;
            }

            return true;
        }

        private void AddHall(List<Obstacle> obstacles, AreaData hall)
        {
            if (hall == null)
            {
                return;
            }

            foreach (SpotData stand in hall.stands)
            {
                AddCircle(obstacles, stand.at[0], stand.at[1], Blocker(hall, "stand"));
            }

            float post = Blocker(hall, "bay-post");
            foreach (SpotData bay in hall.bays)
            {
                AddCircle(obstacles, bay.at[0], bay.at[1] - BayPostOffset, post);
                AddCircle(obstacles, bay.at[0], bay.at[1] + BayPostOffset, post);
            }

            foreach (SpotData prop in hall.props)
            {
                AddProp(obstacles, prop, Blocker(hall, prop.id));
            }

            float end = hall.deck.neckToY;
            AddGate(obstacles, hall.gate.at[0], hall.gate.at[1], hall.gate.opening, hall.gate.post, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                float x = _hallX + side * (_neckHalf + RailHalf);
                obstacles.Add(new Obstacle(x, end - RailLength * 0.5f, RailHalf, RailLength * 0.5f, CornerRadius, WallHeight));

                // The slit between a gate post and the rail beside it is closed.
                float inner = hall.gate.opening * 0.5f + hall.gate.post * 0.5f;
                float middle = side * (inner + _neckHalf + RailHalf) * 0.5f;
                float half = (_neckHalf + RailHalf - inner) * 0.5f;
                obstacles.Add(new Obstacle(hall.gate.at[0] + middle, hall.gate.at[1], half, hall.gate.post * 0.5f, CornerRadius, WallHeight));
            }
        }

        // A prop that stands nearly at the rim would leave a slit where a runner gets wedged. It is joined to the rail:
        // the same front, with the middle of the circle on the rail itself.
        private void AddProp(List<Obstacle> obstacles, SpotData prop, float radius)
        {
            float dx = prop.at[0] - _hallX;
            float dz = prop.at[1] - _hallZ;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            float slit = _hallRadius - distance - radius;
            if (distance >= _hallRadius || slit >= GapToClose)
            {
                AddCircle(obstacles, prop.at[0], prop.at[1], radius);
                return;
            }

            float scale = _hallRadius / distance;
            AddCircle(obstacles, _hallX + dx * scale, _hallZ + dz * scale, radius + _hallRadius - distance);
        }

        private void AddPlaza(List<Obstacle> obstacles, List<OneWay> oneWays, AreaId area)
        {
            int index = (int)area;
            AreaData plaza = _data[index];
            if (plaza == null)
            {
                return;
            }

            float start = _startZ[index];
            float top = _startY[index] + WallHeight;
            float half = _halfWidth[index];
            AddSides(obstacles, start, _endZ[index], half, top);
            oneWays.Add(new OneWay(start + plaza.backBarrierM, -half, half, false));

            // The Go gate: two posts, and a rail that closes the rest of the line up to the sides of the plaza.
            float post = PostWidth();
            float gateZ = start + plaza.go.lineM;
            if (IsShut(area))
            {
                // One flat front from side to side: the shutter fills the opening in line with the posts and the rail.
                AddWall(obstacles, -half, half, gateZ, post * 0.5f, top);
                return;
            }

            float gateX = -plaza.go.u;
            AddGate(obstacles, gateX, gateZ, plaza.go.opening, post, _startY[index]);
            float outer = plaza.go.opening * 0.5f + post;
            AddWall(obstacles, -half, gateX - outer, gateZ, post * 0.5f, top);
            AddWall(obstacles, gateX + outer, half, gateZ, post * 0.5f, top);
            float deckHalf = half;
            if (_data[index + 1] == null)
            {
                AddWall(obstacles, -half, half, _endZ[index] + RailHalf, RailHalf, top);
            }
            else if (_decks[index + 1] != null)
            {
                _decks[index + 1].Width(0f, out _, out deckHalf);
            }

            bool entrance = deckHalf < half;
            oneWays.Add(new OneWay(gateZ + GateDepth, -half, half, entrance));
            if (entrance)
            {
                PartWalls.AddEntrance(obstacles, _endZ[index], deckHalf, top);
            }
        }

        private void AddWalledZone(List<Obstacle> obstacles, AreaId area)
        {
            int index = (int)area;
            AreaData zone = _data[index];
            if (zone == null)
            {
                return;
            }

            AreaData before = _data[index - 1];
            AreaData after = _data[index + 1];
            if (_decks[index] != null)
            {
                PartWalls.Add(obstacles, this, area, _decks[index], _halfWidth[index - 1], _halfWidth[index + 1]);
                if (after == null || zone.closedAt > 0f)
                {
                    // The road ends here: at a fence on its line, or at a wall behind the last row.
                    float line = zone.closedAt > 0f ? _endZ[index] : _endZ[index] + RailHalf;
                    AddWall(obstacles, -_halfWidth[index], _halfWidth[index], line, FenceHalf(zone), RoadY(line) + WallHeight);
                }

                return;
            }

            float half = _halfWidth[index];
            float top = _startY[index] + WallHeight * 10f;
            AddSides(obstacles, _startZ[index], _endZ[index], half, top);

            // The yard and the hill are wider than the plazas at their two ends.
            float narrow = before != null ? before.width * 0.5f : 0f;
            if (narrow > 0f && narrow < half)
            {
                AddWall(obstacles, -half, -narrow, _startZ[index] - RailHalf, RailHalf, top);
                AddWall(obstacles, narrow, half, _startZ[index] - RailHalf, RailHalf, top);
            }

            narrow = after != null ? after.width * 0.5f : 0f;
            if (zone.closedAt <= 0f && narrow > 0f && narrow < half)
            {
                AddWall(obstacles, -half, -narrow, _endZ[index] + RailHalf, RailHalf, top);
                AddWall(obstacles, narrow, half, _endZ[index] + RailHalf, RailHalf, top);
            }
        }

        // The end of the road: wider than zone 9, nobody goes back over the line, and the steps stand like a wall across its whole width. The
        // ground goes on below them.
        private void AddCrown(List<Obstacle> obstacles, List<OneWay> oneWays)
        {
            const int index = (int)AreaId.Crown;
            AreaData crown = _data[index];
            if (crown == null)
            {
                return;
            }

            float start = _startZ[index];
            float half = _halfWidth[index];
            float top = _startY[index] + WallHeight;
            float before = _halfWidth[index - 1];
            _decks[index - 1]?.Width(LengthOf(AreaId.Zone9), out _, out before);
            AddSides(obstacles, start, _endZ[index], half, top);
            AddWall(obstacles, -half, -before, start - RailHalf, RailHalf, top);
            AddWall(obstacles, before, half, start - RailHalf, RailHalf, top);
            AddWall(obstacles, -half, half, (HasSteps(crown) ? start + crown.steps.m : _endZ[index]) + RailHalf, RailHalf, top);
            oneWays.Add(new OneWay(start + crown.backBarrierM, -half, half, false));
        }

        private void AddFences(List<Obstacle> obstacles, AreaData yard)
        {
            if (yard == null || yard.boxes == null)
            {
                return;
            }

            float start = _startZ[(int)AreaId.Zone2];
            float half = _halfWidth[(int)AreaId.Zone2];
            float thick = FenceHalf(yard);
            foreach (BoxData box in yard.boxes)
            {
                if (yard.closedAt > 0f && box.fence >= yard.closedAt)
                {
                    continue;
                }

                AddWall(obstacles, -half, -box.mouth[1], start + box.fence, thick, WallHeight);
                AddWall(obstacles, -box.mouth[0], half, start + box.fence, thick, WallHeight);
            }

            if (yard.closedAt > 0f)
            {
                AddWall(obstacles, -half, half, start + yard.closedAt, thick, WallHeight);
            }
        }

        // Two side walls on the seams of the lane, and the back from where the roof is too low to stand under it. Nobody gets onto a roof.
        private void AddShelters(List<Obstacle> obstacles, AreaData hill)
        {
            if (hill == null || hill.shelters == null)
            {
                return;
            }

            float top = _startY[(int)AreaId.Zone3] + WallHeight * 10f;
            float half = hill.lanes.width * 0.5f;
            foreach (ShelterData shelter in hill.shelters)
            {
                V3 mouth = ToWorld(AreaId.Zone3, shelter.m, HillShelter.LaneU(hill, shelter.lane));
                float back = ToWorld(AreaId.Zone3, shelter.m + HillShelter.Room, 0f).Z;
                float end = ToWorld(AreaId.Zone3, shelter.m + shelter.length, 0f).Z;
                for (int side = -1; side <= 1; side += 2)
                {
                    obstacles.Add(new Obstacle(mouth.X + side * half, (mouth.Z + end) * 0.5f, RailHalf, (end - mouth.Z) * 0.5f, CornerRadius, top));
                }

                AddWall(obstacles, mouth.X - half - RailHalf, mouth.X + half + RailHalf, (back + end) * 0.5f, (end - back) * 0.5f, top);
            }
        }

        private static void AddGate(List<Obstacle> obstacles, float x, float z, float opening, float post, float floorY)
        {
            float offset = (opening + post) * 0.5f;
            obstacles.Add(new Obstacle(x - offset, z, post * 0.5f, post * 0.5f, CornerRadius, floorY + WallHeight));
            obstacles.Add(new Obstacle(x + offset, z, post * 0.5f, post * 0.5f, CornerRadius, floorY + WallHeight));
        }

        private static void AddSides(List<Obstacle> obstacles, float from, float to, float half, float top)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                obstacles.Add(new Obstacle(side * (half + RailHalf), (from + to) * 0.5f, RailHalf, (to - from) * 0.5f, CornerRadius, top));
            }
        }

        /// <summary>
        /// Gives the same road for another game that runs at the same time: only the clocks that take its ground away are not shared.
        /// </summary>
        /// <returns>A course on which all ground is there.</returns>
        public CourseMap Copy()
        {
            var copy = (CourseMap)MemberwiseClone();
            copy._fades = new FadeClock[Road.AreaCount];
            return copy;
        }

        /// <summary>Lets a clock take the ground of its zone away. The one that did so before counts no more.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="clock">Its clock.</param>
        internal void Fades(AreaId zone, FadeClock clock)
        {
            _fades[(int)zone] = clock;
        }

        /// <summary>Gives the clock that takes the ground of an area away.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The clock; null where the road stays.</returns>
        internal FadeClock FadeOf(AreaId area)
        {
            return _fades[(int)area];
        }

        /// <summary>Gives the key at a place of a zone that is made of parts, counted from the left end of its row.</summary>
        /// <param name="zone">The zone.</param>
        /// <param name="m">Along it.</param>
        /// <param name="u">Across it.</param>
        /// <returns>Its place in the row from 0.</returns>
        internal int KeyAt(AreaId zone, float m, float u)
        {
            return _decks[(int)zone].KeyAt(m, u);
        }

        /// <summary>Adds a wall across the road. One too short for the radius of its corners is made longer on both sides.</summary>
        /// <param name="obstacles">The list to add to.</param>
        /// <param name="fromX">World X of its left end.</param>
        /// <param name="toX">World X of its right end. Nothing is added when that is not to the right of the other.</param>
        /// <param name="z">World Z of its middle.</param>
        /// <param name="halfZ">Half of its thickness.</param>
        /// <param name="top">Height of its top.</param>
        internal static void AddWall(List<Obstacle> obstacles, float fromX, float toX, float z, float halfZ, float top)
        {
            if (toX - fromX <= 0f)
            {
                return;
            }

            float half = Math.Max((toX - fromX) * 0.5f, CornerRadius);
            obstacles.Add(new Obstacle((fromX + toX) * 0.5f, z, half, halfZ, CornerRadius, top));
        }

        private static void AddCircle(List<Obstacle> obstacles, float x, float z, float radius)
        {
            obstacles.Add(new Obstacle(x, z, radius, radius, radius, WallHeight));
        }

        private static float Blocker(AreaData hall, string kind)
        {
            foreach (SpotData blocker in hall.blockers)
            {
                if (blocker.id == kind)
                {
                    return Math.Max(CornerRadius, blocker.radius);
                }
            }

            throw new ArgumentException("the hall has no blocker radius for '" + kind + "'", nameof(hall));
        }

        private float PostWidth()
        {
            AreaData hall = _data[(int)AreaId.Hall];
            return hall != null ? hall.gate.post : 1.4f;
        }

        /// <summary>A line across the road that lets a runner pass forward only.</summary>
        private readonly struct OneWay
        {
            private readonly float _z;
            private readonly float _fromX;
            private readonly float _toX;
            private readonly bool _entrance;

            public OneWay(float z, float fromX, float toX, bool entrance)
            {
                _z = z;
                _fromX = fromX;
                _toX = toX;
                _entrance = entrance;
            }

            /// <summary>
            /// Stops a runner whom the round corner of an entrance has just pushed back over the line of its gate. He comes to stand on the
            /// line, beside the corner. Every other line leaves him where he is.
            /// </summary>
            /// <param name="fromX">World X before the push.</param>
            /// <param name="fromZ">World Z before the push.</param>
            /// <param name="x">World X after it.</param>
            /// <param name="z">World Z after it.</param>
            /// <param name="vx">Speed along X.</param>
            /// <param name="vz">Speed along Z.</param>
            public void Corner(float fromX, float fromZ, ref float x, ref float z, ref float vx, ref float vz)
            {
                float dx = x - fromX;
                float dz = z - fromZ;
                if (!_entrance || fromZ < _z || z >= _z || Math.Abs(dx) < 0.25f * Math.Abs(dz) || x < _fromX || x > _toX)
                {
                    // Not over the line; or pushed straight back, by a front beside which there is no room to stand.
                    return;
                }

                // Along the front of the obstacle, which lies across the push, back to the line.
                x += (z - _z) * dz / dx;
                z = _z;
                vz = Math.Max(0f, vz);
                vx = vx * dx < 0f ? 0f : vx;
            }

            public void Hold(float x, ref float z, ref float vz)
            {
                // The motor moves at most 0.2 m between two calls, so a runner who comes back is met inside this strip. One who is
                // deeper in it than its speed can have carried it has never been through, and may turn round.
                float way = Math.Min(OneWayDepth, -vz * LongestStep + StepSlack);
                if (vz < 0f && z < _z && z > _z - way && x >= _fromX && x <= _toX)
                {
                    z = _z;
                    vz = 0f;
                }
            }
        }
    }
}
