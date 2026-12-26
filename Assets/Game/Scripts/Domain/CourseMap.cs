using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The ground and the fixed obstacles of the whole road, made from the area files. UNITY_PLAN.md sections 4.3 and 6.
    /// It holds the only conversion between world axes and area coordinates: X = -u and Z = start of the area + m.
    /// </summary>
    public sealed class CourseMap : ICourse
    {
        /// <summary>Radius of every runner in metres (LEVEL_DESIGN.md 2.1).</summary>
        public const float RunnerRadius = 0.4f;

        private const int AreaCount = 7;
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

        // The runner of a training bay faces the runway, so the two sides of the hoop lie along y. 1.2 m leaves 1.6 m between the posts.
        private const float BayPostOffset = 1.2f;

        private readonly AreaData[] _data = new AreaData[AreaCount];
        private readonly float[] _startZ = new float[AreaCount];
        private readonly float[] _startY = new float[AreaCount];
        private readonly float[] _endZ = new float[AreaCount];
        private readonly float[] _halfWidth = new float[AreaCount];
        private readonly Obstacle[] _obstacles;
        private readonly OneWay[] _oneWays;
        private readonly float _hallX;
        private readonly float _hallZ;
        private readonly float _hallRadius;
        private readonly float _neckHalf;
        private readonly SpotData[] _alcoves;
        private readonly float _slopeCos = 1f;
        private readonly float _slopeSin;
        private readonly float _slopeFrom;
        private readonly float _slopeTo;
        private readonly float _slopeShare = 1f;
        private readonly float _groundEnd = float.MaxValue;

        /// <summary>Builds the course.</summary>
        /// <param name="areas">The area files hall, zone1, plaza, zone2 and zone3 in any order. A missing one leaves a hole in the road.</param>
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

            AreaData ramp = _data[(int)AreaId.Zone3];
            if (ramp != null && ramp.ramp != null && ramp.ramp.to > ramp.ramp.from)
            {
                double angle = ramp.ramp.degrees * Math.PI / 180.0;
                _slopeCos = (float)Math.Cos(angle);
                _slopeSin = (float)Math.Sin(angle);
                _slopeFrom = ramp.ramp.from;
                _slopeTo = ramp.ramp.to;
                _slopeShare = ramp.ramp.speedShare;
            }

            PlaceAreas();
            foreach (AreaId plaza in new[] { AreaId.Plaza1, AreaId.Plaza2, AreaId.Plaza3 })
            {
                _groundEnd = IsShut(plaza) ? Math.Min(_groundEnd, _endZ[(int)plaza]) : _groundEnd;
            }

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
            AddPlaza(obstacles, oneWays, AreaId.Plaza1);
            AddPlaza(obstacles, oneWays, AreaId.Plaza2);
            AddPlaza(obstacles, oneWays, AreaId.Plaza3);
            AddWalledZone(obstacles, AreaId.Zone2);
            AddWalledZone(obstacles, AreaId.Zone3);
            AddFences(obstacles, _data[(int)AreaId.Zone2]);
            _obstacles = obstacles.ToArray();
            _oneWays = oneWays.ToArray();
            Array.Sort(_obstacles, (left, right) => left.MinZ.CompareTo(right.MinZ));
        }

        /// <summary>Gives the data of an area. The three plazas share one object.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The data, or null when the file was not given.</returns>
        public AreaData Data(AreaId area)
        {
            return _data[(int)area];
        }

        /// <summary>Gives the length of an area in its own m; along the slope in zone 3.</summary>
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
            AreaData data = IsPlaza(plaza) ? _data[(int)plaza] : null;
            return data != null && data.go.shutFrom > 0 && ((int)plaza - (int)AreaId.Plaza1) / 2 + 1 >= data.go.shutFrom;
        }

        /// <summary>Tells whether an area is one of the three plazas.</summary>
        /// <param name="area">The area.</param>
        /// <returns>True for a plaza.</returns>
        public static bool IsPlaza(AreaId area)
        {
            return area == AreaId.Plaza1 || area == AreaId.Plaza2 || area == AreaId.Plaza3;
        }

        /// <summary>Gives the plaza behind a zone.</summary>
        /// <param name="zone">Number of the zone, 1 to 3.</param>
        /// <returns>The plaza.</returns>
        public static AreaId PlazaBehind(int zone)
        {
            return zone <= 1 ? AreaId.Plaza1 : zone == 2 ? AreaId.Plaza2 : AreaId.Plaza3;
        }

        /// <summary>Gives the m at which the way of a runner ends in an area: at a closed fence, at a shut gate, or where the area ends.</summary>
        /// <param name="area">The area.</param>
        /// <returns>m of the runner's middle at the fence or the gate, else the length of the area.</returns>
        public float WayEndM(AreaId area)
        {
            float closed = ClosedTouchM(area);
            return closed > 0f ? closed : IsShut(area) ? _data[(int)area].go.lineM - PostWidth() * 0.5f - RunnerRadius : LengthOf(area);
        }

        /// <summary>Tells which area a place on the road belongs to.</summary>
        /// <param name="z">World Z.</param>
        /// <returns>The area; the hall before the road starts and the last area behind its end.</returns>
        public AreaId AreaAt(float z)
        {
            int found = 0;
            for (int i = 1; i < AreaCount; i++)
            {
                if (_data[i] != null && z >= _startZ[i])
                {
                    found = i;
                }
            }

            return (AreaId)found;
        }

        /// <summary>Tells how wide the ground is at a place.</summary>
        /// <param name="area">The area.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="middle">u of the middle of the ground.</param>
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
                return m >= 0f && m <= LengthOf(area);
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

        /// <inheritdoc/>
        public bool TryGround(float x, float z, out GroundHit hit)
        {
            AreaId area = AreaAt(z);
            int index = (int)area;
            AreaData data = _data[index];
            hit = new GroundHit { Area = area, Y = _startY[index], SpeedShare = 1f };

            // Behind a shut gate nothing is built, as in AreaSpace.
            if (data == null || z > _groundEnd)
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

            if (z > _endZ[index] || Math.Abs(x) > _halfWidth[index])
            {
                return false;
            }

            if (area == AreaId.Zone3)
            {
                float rampLength = (_slopeTo - _slopeFrom) * _slopeCos;
                float onRamp = Math.Max(0f, Math.Min(rampLength, along - _slopeFrom));
                hit.Y += onRamp * _slopeSin / _slopeCos;
                if (onRamp > 0f && onRamp < rampLength)
                {
                    hit.SpeedShare = _slopeShare;
                    hit.Rise = _slopeSin / _slopeCos;
                }
            }

            return true;
        }

        /// <inheritdoc/>
        public void PushOut(ref float x, ref float z, ref float vx, ref float vz, float feetY, float radius)
        {
            // A second round settles a runner who was pushed from one obstacle into its neighbour.
            for (int round = 0; round < 2; round++)
            {
                bool touched = false;
                for (int i = 0; i < _obstacles.Length; i++)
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
                _oneWays[i].Hold(x, ref z, ref vz);
            }
        }

        /// <inheritdoc/>
        public void ToRoad(AreaId area, float x, float z, out float m, out float u)
        {
            u = -x;
            m = z - _startZ[(int)area];
            if (area != AreaId.Zone3 || m <= _slopeFrom)
            {
                return;
            }

            float rampLength = (_slopeTo - _slopeFrom) * _slopeCos;
            m = m - _slopeFrom < rampLength ? _slopeFrom + (m - _slopeFrom) / _slopeCos : _slopeTo + (m - _slopeFrom - rampLength);
        }

        /// <inheritdoc/>
        public V3 ToWorld(AreaId area, float m, float u)
        {
            float along = m;
            float y = _startY[(int)area];
            if (area == AreaId.Zone3 && m > _slopeFrom)
            {
                float onRamp = Math.Min(m, _slopeTo) - _slopeFrom;
                along = _slopeFrom + onRamp * _slopeCos + Math.Max(0f, m - _slopeTo);
                y += onRamp * _slopeSin;
            }

            return new V3(-u, y, _startZ[(int)area] + along);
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
                    break;
                case "zone1":
                    _data[(int)AreaId.Zone1] = area;
                    break;
                case "zone2":
                    _data[(int)AreaId.Zone2] = area;
                    break;
                case "zone3":
                    _data[(int)AreaId.Zone3] = area;
                    break;
                case "plaza":
                    _data[(int)AreaId.Plaza1] = area;
                    _data[(int)AreaId.Plaza2] = area;
                    _data[(int)AreaId.Plaza3] = area;
                    break;
                default:
                    throw new ArgumentException("unknown area '" + area.id + "'", nameof(area));
            }
        }

        private void PlaceAreas()
        {
            float z = 0f;
            float y = 0f;
            for (int i = 0; i < AreaCount; i++)
            {
                AreaData data = _data[i];
                if (data == null)
                {
                    _startZ[i] = z;
                    _endZ[i] = z;
                    continue;
                }

                bool plaza = IsPlaza((AreaId)i);
                _startZ[i] = plaza ? z : data.originZ;
                _startY[i] = y;
                _halfWidth[i] = data.width * 0.5f;
                float length = i == (int)AreaId.Hall ? data.deck.neckToY : data.length;
                if (i == (int)AreaId.Zone3)
                {
                    float slope = _slopeTo - _slopeFrom;
                    length += slope * _slopeCos - slope;
                    y += slope * _slopeSin;
                }

                z = _startZ[i] + length;
                _endZ[i] = data.closedAt > 0f ? _startZ[i] + data.closedAt : z;
            }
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
            oneWays.Add(new OneWay(start + plaza.backBarrierM, -half, half));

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
            oneWays.Add(new OneWay(gateZ + GateDepth, -half, half));
            if (index == AreaCount - 1 || _data[index + 1] == null)
            {
                AddWall(obstacles, -half, half, _endZ[index] + RailHalf, RailHalf, top);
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

            float half = _halfWidth[index];
            float top = _startY[index] + WallHeight * 10f;
            AddSides(obstacles, _startZ[index], _endZ[index], half, top);

            // The yard and the hill are wider than the plazas at their two ends.
            AreaData before = _data[index - 1];
            AreaData after = _data[index + 1];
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

        // A wall across the road from one X to another. A part too short for the radius of its corners is made longer outwards.
        private static void AddWall(List<Obstacle> obstacles, float fromX, float toX, float z, float halfZ, float top)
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

            public OneWay(float z, float fromX, float toX)
            {
                _z = z;
                _fromX = fromX;
                _toX = toX;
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
