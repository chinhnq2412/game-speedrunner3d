using System;
using System.Linq;
using GameFactory.GameKit.EditorTools;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// The flat colliders of the world (UNITY_PLAN.md section 4.3): one box for each island, plaza and yard, a disc for the hall, and boxes
    /// and posts for rails, fences, gates and stands. All come from the area files. They serve the camera and the fallback motor;
    /// no rule of the game reads them, because the ground of the game is CourseMap. <see cref="Audit"/> compares the two.
    /// </summary>
    /// <remarks>
    /// Ground and everything lower than <see cref="TallFrom"/> lies on the layer Default, higher walls on CameraBlocker
    /// (DevTools/world-wiring.md section 6). A wall is as high as what the player sees there, not as high as the obstacle of CourseMap,
    /// or a rail would stop the camera that looks over it.
    /// </remarks>
    internal sealed class WorldColliders
    {
        /// <summary>Height of a rail and of the fences of a plaza in metres.</summary>
        public const float RailHeight = 1.1f;

        // Nothing sees over the houses of Belt Town: the lowest one is 7.2 m high.
        private const float HouseHigh = 7f;

        /// <summary>From this height on a wall keeps the camera out.</summary>
        public const float TallFrom = 1.2f;

        /// <summary>Lower and upper edge of the header of a gate, from its middle (README-props.md: 5.05 m to 6.65 m).</summary>
        public const float HeaderBelow = 1.15f, HeaderAbove = 0.45f;

        private const float SlabDepth = 1f;
        private const float DiscHeight = 0.02f;
        private const float RailThickness = 0.8f;
        private const float RailPiece = 1.25f;
        private const float StandHeight = 1.3f;
        private const float BayPostHeight = 0.6f;
        private const float BayPostOffset = 1.2f;
        private const float PropHeight = 2.6f;
        private const float SlitToClose = 1.6f;

        // The corner beside a narrow deck: its radius, the length of its front, and how far that leans back, in degrees.
        private const float EntranceCorner = 2f, EntranceFront = 1.8f, EntranceLean = 20f;

        // The built-in cylinder has 20 sides. This much larger, its sides lie as far inside the circle as its corners lie outside: 0.15 m at the deck.
        private const float RoundOut = 1.0062f;

        private readonly CourseMap _course;
        private readonly RoadSlope _road;
        private readonly int _wallLayer;
        private Transform _ground;
        private Transform _walls;

        /// <summary>Creates the builder.</summary>
        /// <param name="course">The course of this build.</param>
        public WorldColliders(CourseMap course)
        {
            _course = course;
            _road = new RoadSlope(course);
            _wallLayer = KitProjectSettings.RequireLayer(KitProjectSettings.CameraBlockerLayer);
        }

        /// <summary>Number of colliders made so far.</summary>
        public int Count { get; private set; }

        /// <summary>Builds the colliders of one area.</summary>
        /// <param name="area">The area.</param>
        /// <param name="parent">Root of the area, at the origin of the world.</param>
        public void Build(AreaId area, Transform parent)
        {
            _ground = Folder("Ground", parent);
            _walls = Folder("Walls", parent);
            switch (area)
            {
                case AreaId.Hall:
                    Hall(_course.Data(AreaId.Hall));
                    break;
                case AreaId.Zone1:
                    foreach (IslandData island in _course.Data(AreaId.Zone1).islands)
                    {
                        Slab("island " + island.id, _course.ToWorld(area, island.m[0], island.u), _course.ToWorld(area, island.m[1], island.u), island.width);
                    }

                    break;
                case AreaId plaza when Road.IsPlaza(plaza):
                    Plaza(area, _course.Data(area));
                    break;
                case AreaId.Zone2:
                    Yard(area, _course.Data(area));
                    break;
                case AreaId.Zone5:
                    Street(area, _course.Data(area), PressPlan.WallOut, PressView.Ceiling);
                    break;
                case AreaId.Zone6:
                    Street(area, _course.Data(area), BeltPlan.ShopOut, HouseHigh);
                    break;
                case AreaId.Zone7:
                    Bridge(area, _course.Data(area));
                    break;
                case AreaId.Zone3:
                    Hill(area, _course.Data(area));
                    break;
                case AreaId.Zone4:
                    Alley(new AlleyPlan(_course, area));
                    break;
                case AreaId.Zone8:
                    Swings(area, _course.Data(area));
                    break;
                case AreaId.Zone9:
                    Grand(area, _course.Data(area));
                    break;
                case AreaId.Crown:
                    Crown(area, _course.Data(area));
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(area), area, "this build has no colliders for it");
            }
        }

        private void Hall(AreaData hall)
        {
            float x = hall.deck.centre[0];
            float z = hall.deck.centre[1];
            Disc("deck", x, z, hall.deck.radius);
            foreach (SpotData alcove in hall.alcoves)
            {
                Disc("alcove " + (alcove.at[0] < x ? "left" : "right"), alcove.at[0], alcove.at[1], alcove.radius);
            }

            Slab("neck", new V3(x, 0f, z), new V3(x, 0f, hall.deck.neckToY), 2f * hall.deck.neckHalfWidth);

            // The rail goes round the deck and round the two alcoves, and leaves out the neck and the places where they join.
            Rail("rail", x, z, hall.deck.radius, (px, pz) => (Mathf.Abs(px - x) < hall.deck.neckHalfWidth && pz > z) || InAlcove(hall, px, pz));
            foreach (SpotData alcove in hall.alcoves)
            {
                Rail("alcove rail", alcove.at[0], alcove.at[1], alcove.radius, (px, pz) => new Vector2(px - x, pz - z).magnitude < hall.deck.radius);
            }

            GateData gate = hall.gate;
            Gate("gate 1", gate.at[0], gate.at[1], gate.opening, gate.post, gate.header);
            float inner = 0.5f * gate.opening + 0.5f * gate.post;
            float outer = hall.deck.neckHalfWidth + RailThickness;
            for (int side = -1; side <= 1; side += 2)
            {
                Wall("neck rail", x + side * (hall.deck.neckHalfWidth + 0.5f * RailThickness), hall.deck.neckToY - 0.5f * RailThickness, 0.5f * RailThickness, 0.5f * RailThickness, RailHeight);
                Wall("gate side", gate.at[0] + side * 0.5f * (inner + outer), gate.at[1], 0.5f * (outer - inner), 0.5f * gate.post, RailHeight);
            }

            foreach (SpotData stand in hall.stands)
            {
                Post("stand " + stand.id, stand.at[0], stand.at[1], Blocker(hall, "stand"), StandHeight);
            }

            // The two sides of a Spin Ring lie along the road: its runner looks at the runway.
            foreach (SpotData bay in hall.bays)
            {
                Post("bay " + bay.id, bay.at[0], bay.at[1] - BayPostOffset, Blocker(hall, "bay-post"), BayPostHeight);
                Post("bay " + bay.id, bay.at[0], bay.at[1] + BayPostOffset, Blocker(hall, "bay-post"), BayPostHeight);
            }

            foreach (SpotData prop in hall.props)
            {
                float radius = Blocker(hall, prop.id);
                var away = new Vector2(prop.at[0] - x, prop.at[1] - z);
                float slit = hall.deck.radius - away.magnitude - radius;
                bool free = away.magnitude >= hall.deck.radius || slit >= SlitToClose;

                // A prop close to the rim is joined to the rail, as in CourseMap: no runner gets wedged behind it.
                Vector2 at = free ? away : away.normalized * hall.deck.radius;
                Post(prop.id, x + at.x, z + at.y, free ? radius : radius + hall.deck.radius - away.magnitude, PropHeight);
            }
        }

        private void Plaza(AreaId area, AreaData plaza)
        {
            V3 from = _course.ToWorld(area, 0f, 0f);
            V3 to = _course.ToWorld(area, _course.LengthOf(area), 0f);
            Slab("deck", from, to, plaza.width);
            Sides(from.Z, to.Z, 0.5f * plaza.width);
            float post = _course.Data(AreaId.Hall).gate.post;
            V3 gate = _course.ToWorld(area, plaza.go.lineM, plaza.go.u);
            Gate("go gate", gate.X, gate.Z, plaza.go.opening, post, plaza.go.header);
            float outer = 0.5f * plaza.go.opening + post;
            Across("gate side", -0.5f * plaza.width, gate.X - outer, gate.Z, 0.5f * post, RailHeight);
            Across("gate side", gate.X + outer, 0.5f * plaza.width, gate.Z, 0.5f * post, RailHeight);
            if (_course.IsShut(area))
            {
                Across("shut gate", gate.X - 0.5f * plaza.go.opening, gate.X + 0.5f * plaza.go.opening, gate.Z, 0.5f * post, _course.Data(AreaId.Zone2).fence.height);
            }
            else if (_course.Data((AreaId)((int)area + 1)).parts?.Length > 0)
            {
                Entrance(to.Z, 0.5f * _course.Data((AreaId)((int)area + 1)).parts[0].width, 0.5f * plaza.width);
            }
        }

        // The round corners on both sides of a deck that is narrower than the plaza before it, as in PartWalls.AddEntrance; Audit compares
        // the two. Behind them the wall goes on to the side of the plaza.
        private void Entrance(float endZ, float deck, float half)
        {
            if (deck >= half)
            {
                return;
            }

            Quaternion lean = Quaternion.Euler(0f, EntranceLean, 0f);
            for (int side = -1; side <= 1; side += 2)
            {
                float corner = deck + EntranceCorner;
                Vector3 way = lean * new Vector3(EntranceFront, 0f, 0f);
                Post("entrance", side * corner, endZ, EntranceCorner, RailHeight);
                Post("entrance", side * (corner + way.x), endZ + way.z, EntranceCorner, RailHeight);
                BoxCollider front = Wall("entrance front", side * (corner + (0.5f * way.x)), endZ + (0.5f * way.z), 0.5f * EntranceFront, EntranceCorner, RailHeight);
                front.transform.rotation = Quaternion.Euler(0f, side * EntranceLean, 0f);
            }
        }

        // Nothing stands beside an open part: the wind pushes a runner off the deck there.
        private void Alley(AlleyPlan plan)
        {
            V3 from = _course.ToWorld(AreaId.Zone4, 0f, 0f);
            V3 to = _course.ToWorld(AreaId.Zone4, _course.LengthOf(AreaId.Zone4), 0f);
            Slab("deck", from, to, 2f * plan.Half);
            foreach ((float start, float end) in plan.Closed)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    Along("low wall", side * (plan.Half + (0.5f * RailThickness)), from.Z + start, from.Z + end, 0.5f * RailThickness, RailHeight);
                }
            }
        }

        // Decks of two widths. Low walls stand beside the closed parts, and across the corners where a rest is wider than the deck before and
        // behind it. The bolsters are not colliders: SwingClock knows whom they meet, and SwingView lets them give way to the camera.
        private void Swings(AreaId area, AreaData yard)
        {
            float open = yard.parts.Min(part => part.width);
            foreach (PartData part in yard.parts)
            {
                if (part.open)
                {
                    Slab("deck", _course.ToWorld(area, part.m[0], 0f), _course.ToWorld(area, part.m[1], 0f), part.width);
                }
                else
                {
                    Rest(area, part, open, open);
                }
            }
        }

        // One box for each row in the air, as its keys lie, and the island. A row that has fallen keeps its box: the ground of the game is
        // CourseMap, and the camera never comes that low.
        private void Bridge(AreaId area, AreaData bridge)
        {
            Rows(area, bridge, part => part.open);
            for (int i = 1; i < bridge.parts.Length - 1; i++)
            {
                if (!bridge.parts[i].open)
                {
                    Rest(area, bridge.parts[i], bridge.parts[i - 1].width, bridge.parts[i + 1].width);
                }
            }
        }

        private void Rows(AreaId area, AreaData road, Predicate<PartData> these)
        {
            foreach (PartRow row in AreaParts.RowsOf(road).Where(row => these(row.Part)))
            {
                float middle = 0.5f * (row.Left + row.Right);
                Slab("row", _course.ToWorld(area, row.Near, middle), _course.ToWorld(area, row.Far, middle), row.Left - row.Right);
            }
        }

        // A road of parts that climbs and bends. Where it goes straight on, one slab reaches from a change of the slope to the next; where it
        // bends, and where it hangs in the air, each row has its own, as its keys lie. The low walls beside the closed parts follow the smooth
        // middle, as in PartWalls. Heads, belts and bolsters are not colliders: the clocks know whom they meet.
        private void Grand(AreaId area, AreaData road)
        {
            bool Bends(PartData part) => Array.Exists(road.bends.m, m => m > part.m[0] && m < part.m[1]);
            Rows(area, road, part => part.open || Bends(part));
            for (int i = 0; i < road.parts.Length; i++)
            {
                PartData part = road.parts[i];
                if (part.open)
                {
                    continue;
                }

                float half = 0.5f * part.width;
                float[] cuts = road.bends.m.Concat(road.climb.m).Concat(new[] { road.ramp.from, road.ramp.to, part.m[0], part.m[1] })
                    .Where(m => m >= part.m[0] && m <= part.m[1]).Distinct().OrderBy(m => m).ToArray();
                for (int k = 0; k + 1 < cuts.Length; k++)
                {
                    float near = _course.CentreU(area, cuts[k]);
                    float far = _course.CentreU(area, cuts[k + 1]);
                    if (!Bends(part))
                    {
                        Slab("deck", _course.ToWorld(area, cuts[k], near), _course.ToWorld(area, cuts[k + 1], far), part.width);
                    }

                    for (int side = -1; side <= 1; side += 2)
                    {
                        float beside = side * (half + (0.5f * RailThickness));
                        Between("low wall", _course.ToWorld(area, cuts[k], near + beside), _course.ToWorld(area, cuts[k + 1], far + beside));
                    }
                }

                float before = 0.5f * (i > 0 ? road.parts[i - 1].width : _course.Data(area - 1).width);
                float after = 0.5f * (i + 1 < road.parts.Length ? road.parts[i + 1].width : _course.Data(area + 1).width);
                Ends("low wall", _course.ToWorld(area, part.m[0], 0f).Z - (0.5f * RailThickness), before, half);
                Ends("low wall", _course.ToWorld(area, part.m[1], 0f).Z + (0.5f * RailThickness), after, half);
            }
        }

        // The steps of the Crown stand across the whole deck like a wall, as low as they are.
        private void Crown(AreaId area, AreaData crown)
        {
            float half = 0.5f * crown.width;
            V3 from = _course.ToWorld(area, 0f, 0f);
            V3 to = _course.ToWorld(area, _course.LengthOf(area), 0f);
            Slab("deck", from, to, crown.width);
            Sides(from.Z, to.Z, half);
            _course.TryWidth(area - 1, _course.LengthOf(area - 1), out _, out float before);
            Ends("front", from.Z - (0.5f * RailThickness), before, half);
            Across("steps", -half, half, _course.ToWorld(area, crown.steps.m, 0f).Z + (0.5f * RailThickness), 0.5f * RailThickness, crown.steps.count * crown.steps.rise);
        }

        // A closed part between two decks in the air: low walls beside it, and across the corners where it is wider than the deck before or
        // behind it.
        private void Rest(AreaId area, PartData part, float before, float after)
        {
            float half = 0.5f * part.width;
            V3 from = _course.ToWorld(area, part.m[0], 0f);
            V3 to = _course.ToWorld(area, part.m[1], 0f);
            Slab("rest", from, to, part.width);
            for (int side = -1; side <= 1; side += 2)
            {
                Along("low wall", side * (half + (0.5f * RailThickness)), from.Z, to.Z, 0.5f * RailThickness, RailHeight);
                Across("low wall", side > 0 ? 0.5f * before : -half, side > 0 ? half : -0.5f * before, from.Z - (0.5f * RailThickness), 0.5f * RailThickness, RailHeight);
                Across("low wall", side > 0 ? 0.5f * after : -half, side > 0 ? half : -0.5f * after, to.Z + (0.5f * RailThickness), 0.5f * RailThickness, RailHeight);
            }
        }

        // Walls on both sides and nothing else: heads that are down and the shutter are not colliders, because PressClock.PushAside stops
        // everybody at them, and the camera runs under the heads.
        // A zone between two walls: those of Press Hall or the houses of Belt Town. The camera stays between them when a finger turns it to the side.
        private void Street(AreaId area, AreaData zone, float wallOut, float high)
        {
            float half = 0.5f * zone.width;
            V3 from = _course.ToWorld(area, 0f, 0f);
            V3 to = _course.ToWorld(area, _course.LengthOf(area), 0f);
            Slab("deck", from, to, zone.width);
            Sides(from.Z, to.Z, half);
            Ends("front", from.Z - 0.5f * RailThickness, half);
            Ends("back", to.Z + 0.5f * RailThickness, half);
            for (int side = -1; side <= 1; side += 2)
            {
                Along("wall", side * (half + wallOut + (0.5f * RailThickness)), from.Z, to.Z, 0.5f * RailThickness, high);
            }
        }

        private void Yard(AreaId area, AreaData yard)
        {
            float half = 0.5f * yard.width;
            V3 from = _course.ToWorld(area, 0f, 0f);
            V3 to = _course.ToWorld(area, _course.LengthOf(area), 0f);
            Slab("deck", from, to, yard.width);
            Sides(from.Z, to.Z, half);

            Ends("front", from.Z - 0.5f * RailThickness, half);
            if (yard.closedAt <= 0f)
            {
                Ends("back", to.Z + 0.5f * RailThickness, half);
            }

            float thick = 0.5f * yard.fence.thickness;
            foreach (BoxData box in yard.boxes)
            {
                if (yard.closedAt > 0f && box.fence >= yard.closedAt)
                {
                    continue;
                }

                Across("fence " + box.id, -half, -box.mouth[1], from.Z + box.fence, thick, yard.fence.height);
                Across("fence " + box.id, -box.mouth[0], half, from.Z + box.fence, thick, yard.fence.height);
            }

            if (yard.closedAt > 0f)
            {
                Across("closed fence", -half, half, from.Z + yard.closedAt, thick, yard.fence.height);
            }
        }

        // The shelters have low walls only. Their roofs need none: up the hill the camera is higher above the ramp than any of them, or sees
        // the runner through the open end, and a roof that hides him fades out (TyreView).
        private void Hill(AreaId area, AreaData hill)
        {
            float half = 0.5f * hill.width;
            V3 from = _course.ToWorld(area, 0f, 0f);
            V3 to = _course.ToWorld(area, _course.LengthOf(area), 0f);
            foreach ((float start, float end) in _road.Straight(from.Z, to.Z))
            {
                Slab("deck", new V3(0f, _road.At(start), start), new V3(0f, _road.At(end), end), hill.width);
            }

            Sides(from.Z, to.Z, half);
            Ends("front", from.Z - 0.5f * RailThickness, half);
            Ends("back", to.Z + 0.5f * RailThickness, half);
            foreach (ShelterData shelter in hill.shelters)
            {
                V3 mouth = _course.ToWorld(area, shelter.m, HillShelter.LaneU(hill, shelter.lane));
                float back = _course.ToWorld(area, shelter.m + HillShelter.Room, 0f).Z;
                float end = _course.ToWorld(area, shelter.m + shelter.length, 0f).Z;
                float side = 0.5f * hill.lanes.width;
                for (int hand = -1; hand <= 1; hand += 2)
                {
                    // A post stands upright and a wall leans with the ramp. The wall alone would jut out before the mouth, where the
                    // course and the model have nothing.
                    float x = mouth.X + (hand * side);
                    Wall("shelter post", x, mouth.Z + (0.5f * RailThickness), 0.5f * RailThickness, 0.5f * RailThickness, RailHeight);
                    Along("shelter side", x, mouth.Z + (0.5f * RailThickness), end, 0.5f * RailThickness, RailHeight);
                }

                Along("shelter back", mouth.X, back, end, side + 0.5f * RailThickness, RailHeight);
            }
        }

        // A zone is wider than the plazas at its two ends.
        private void Ends(string title, float z, float half)
        {
            Ends(title, z, 0.5f * _course.Data(AreaId.Plaza1).width, half);
        }

        // Nothing when the road beside this one is as wide or wider.
        private void Ends(string title, float z, float narrow, float half)
        {
            Across(title, -half, -narrow, z, 0.5f * RailThickness, RailHeight);
            Across(title, narrow, half, z, 0.5f * RailThickness, RailHeight);
        }

        private static bool InAlcove(AreaData hall, float x, float z)
        {
            return Array.Exists(hall.alcoves, alcove => new Vector2(x - alcove.at[0], z - alcove.at[1]).magnitude < alcove.radius);
        }

        private static float Blocker(AreaData hall, string kind)
        {
            SpotData blocker = Array.Find(hall.blockers, entry => entry.id == kind);
            return blocker != null ? Mathf.Max(CourseMap.RunnerRadius, blocker.radius) : throw new ArgumentException("the hall has no blocker radius for " + kind, nameof(kind));
        }

        private static Transform Folder(string name, Transform parent)
        {
            Transform folder = new GameObject(name).transform;
            folder.SetParent(parent, false);
            return folder;
        }

        private void Sides(float fromZ, float toZ, float half)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                foreach ((float from, float to) in _road.Straight(fromZ, toZ))
                {
                    Along("side rail", side * (half + 0.5f * RailThickness), from, to, 0.5f * RailThickness, RailHeight);
                }
            }
        }

        // A wall that runs along the road and climbs with it. It must not lie across the foot or the crest of the ramp.
        private void Along(string title, float x, float fromZ, float toZ, float halfX, float height)
        {
            var way = new Vector3(0f, _road.At(toZ) - _road.At(fromZ), toZ - fromZ);
            BoxCollider wall = Wall(title, x, 0.5f * (fromZ + toZ), halfX, 0.5f * way.magnitude, height);
            if (way.y > 0f)
            {
                wall.transform.rotation = Quaternion.LookRotation(way);
            }
        }

        // A wall from one point of the road to another, across a bend and up a climb.
        private void Between(string title, V3 from, V3 to)
        {
            var way = new Vector3(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
            BoxCollider wall = Wall(title, 0.5f * (from.X + to.X), 0.5f * (from.Z + to.Z), 0.5f * RailThickness, 0.5f * way.magnitude, RailHeight);
            wall.transform.rotation = Quaternion.LookRotation(way);
        }

        private void Gate(string title, float x, float z, float opening, float post, float height)
        {
            float offset = 0.5f * (opening + post);
            Wall(title + " post", x - offset, z, 0.5f * post, 0.5f * post, height);
            Wall(title + " post", x + offset, z, 0.5f * post, 0.5f * post, height);
            BoxCollider header = Wall(title + " header", x, z, 0.5f * opening, 0.5f * post, HeaderBelow + HeaderAbove);
            header.transform.position += (height - HeaderBelow) * Vector3.up;
        }

        // From one X to another; nothing when the two meet.
        private void Across(string title, float fromX, float toX, float z, float halfZ, float height)
        {
            if (toX > fromX)
            {
                Wall(title, 0.5f * (fromX + toX), z, Mathf.Max(0.5f * (toX - fromX), CourseMap.RunnerRadius), halfZ, height);
            }
        }

        // Straight pieces round a circle whose inner sides touch it.
        private void Rail(string title, float x, float z, float radius, Func<float, float, bool> open)
        {
            int pieces = Mathf.RoundToInt(2f * Mathf.PI * radius / RailPiece);
            float step = 2f * Mathf.PI / pieces;
            float half = (radius + RailThickness) * Mathf.Tan(0.5f * step);
            for (int i = 0; i < pieces; i++)
            {
                float angle = (i + 0.5f) * step;
                var outwards = new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                if (open(x + radius * outwards.x, z + radius * outwards.z))
                {
                    continue;
                }

                float middle = radius + 0.5f * RailThickness;
                BoxCollider box = Wall(title, x + middle * outwards.x, z + middle * outwards.z, half, 0.5f * RailThickness, RailHeight);
                box.transform.rotation = Quaternion.LookRotation(outwards);
            }
        }

        private void Slab(string title, V3 from, V3 to, float width)
        {
            var start = new Vector3(from.X, from.Y, from.Z);
            Vector3 way = new Vector3(to.X, to.Y, to.Z) - start;
            var box = new GameObject(title).AddComponent<BoxCollider>();
            box.transform.SetParent(_ground, false);
            box.transform.SetPositionAndRotation(start + 0.5f * way, Quaternion.LookRotation(way));
            box.center = new Vector3(0f, -0.5f * SlabDepth, 0f);
            box.size = new Vector3(width, SlabDepth, way.magnitude);
            Count++;
        }

        private void Disc(string title, float x, float z, float radius)
        {
            var disc = new GameObject(title).AddComponent<MeshCollider>();
            disc.transform.SetParent(_ground, false);
            disc.sharedMesh = Resources.GetBuiltinResource<Mesh>("New-Cylinder.fbx");
            disc.transform.localScale = new Vector3(2f * RoundOut * radius, 0.5f * DiscHeight, 2f * RoundOut * radius);
            disc.transform.position = new Vector3(x, -0.5f * DiscHeight, z);
            Count++;
        }

        private BoxCollider Wall(string title, float x, float z, float halfX, float halfZ, float height)
        {
            var box = new GameObject(title) { layer = LayerOf(height) }.AddComponent<BoxCollider>();
            box.transform.SetParent(_walls, false);
            box.transform.position = new Vector3(x, _road.At(z), z);
            box.center = new Vector3(0f, 0.5f * height, 0f);
            box.size = new Vector3(2f * halfX, height, 2f * halfZ);
            Count++;
            return box;
        }

        private int LayerOf(float height)
        {
            return height >= TallFrom ? _wallLayer : 0;
        }

        // An upright post: the round lower end lies in the ground, so the post has its full radius from the floor on.
        private void Post(string title, float x, float z, float radius, float height)
        {
            var post = new GameObject(title) { layer = LayerOf(height) }.AddComponent<CapsuleCollider>();
            post.transform.SetParent(_walls, false);
            post.transform.position = new Vector3(x, _road.At(z), z);
            post.radius = radius;
            post.height = height + 2f * radius;
            post.center = new Vector3(0f, 0.5f * height, 0f);
            Count++;
        }
    }
}
