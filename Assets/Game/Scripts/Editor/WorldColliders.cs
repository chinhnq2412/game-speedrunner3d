using System;
using GameFactory.GameKit.EditorTools;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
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

        // The built-in cylinder has 20 sides. This much larger, its sides lie as far inside the circle as its corners lie outside: 0.15 m at the deck.
        private const float RoundOut = 1.0062f;

        private readonly CourseMap _course;
        private readonly int _wallLayer;
        private Transform _ground;
        private Transform _walls;

        /// <summary>Creates the builder.</summary>
        /// <param name="course">The course of this build.</param>
        public WorldColliders(CourseMap course)
        {
            _course = course;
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
                case AreaId.Plaza1:
                case AreaId.Plaza2:
                    Plaza(area, _course.Data(area));
                    break;
                case AreaId.Zone2:
                    Yard(area, _course.Data(area));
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
        }

        private void Yard(AreaId area, AreaData yard)
        {
            float half = 0.5f * yard.width;
            V3 from = _course.ToWorld(area, 0f, 0f);
            V3 to = _course.ToWorld(area, _course.LengthOf(area), 0f);
            Slab("deck", from, to, yard.width);
            Sides(from.Z, to.Z, half);

            // The yard is wider than the plazas at its two ends.
            float narrow = 0.5f * _course.Data(AreaId.Plaza1).width;
            Across("front", -half, -narrow, from.Z - 0.5f * RailThickness, 0.5f * RailThickness, RailHeight);
            Across("front", narrow, half, from.Z - 0.5f * RailThickness, 0.5f * RailThickness, RailHeight);
            if (yard.closedAt <= 0f)
            {
                Across("back", -half, -narrow, to.Z + 0.5f * RailThickness, 0.5f * RailThickness, RailHeight);
                Across("back", narrow, half, to.Z + 0.5f * RailThickness, 0.5f * RailThickness, RailHeight);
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
                Wall("side rail", side * (half + 0.5f * RailThickness), 0.5f * (fromZ + toZ), 0.5f * RailThickness, 0.5f * (toZ - fromZ), RailHeight);
            }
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
            box.transform.position = new Vector3(x, 0f, z);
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
            post.transform.position = new Vector3(x, 0f, z);
            post.radius = radius;
            post.height = height + 2f * radius;
            post.center = new Vector3(0f, 0.5f * height, 0f);
            Count++;
        }
    }
}
