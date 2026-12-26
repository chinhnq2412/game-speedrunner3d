using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The things a co-player can stand behind without being seen: the posts of the gates, the fences of the yard and the powder
    /// under the islands. A newcomer starts behind one of them and comes out by its own steps. UNITY_PLAN.md section 5.1.
    /// </summary>
    internal sealed class CrewCover
    {
        // The camera is 6.5 to 8.5 m behind Tavi, 2 m more on a plaza, and it follows with a delay. What hides a body from the
        // nearest and from the farthest place hides it from every place between them.
        private const float NearestBack = 6.5f;
        private const float FarthestBack = 10.5f;

        // As high as a finger can lift it to; from lower down a fence hides more.
        private const float HighestUp = 6f;
        private const float BodyHalf = 0.35f;
        private const float BehindPost = 0.6f;
        private const float IntoTheOpening = 0.23f;

        private readonly List<Wall> _walls = new List<Wall>();
        private readonly float _post;
        private readonly float _powder;
        private readonly float _powderFrom;
        private readonly float _powderTo;

        /// <summary>Creates the covers of a course.</summary>
        /// <param name="course">The course.</param>
        public CrewCover(CourseMap course)
        {
            GateData gate = course.Data(AreaId.Hall).gate;
            _post = gate.post;
            AddPosts(gate.at[0], gate.at[1], gate.opening, gate.header);
            for (int zone = 1; zone <= 2; zone++)
            {
                AreaId place = CourseMap.PlazaBehind(zone);
                AreaData plaza = course.Data(place);
                if (plaza != null && !course.IsShut(place))
                {
                    V3 line = course.ToWorld(place, plaza.go.lineM, plaza.go.u);
                    AddPosts(line.X, line.Z, plaza.go.opening, plaza.go.header);
                }
            }

            AddFences(course);
            AreaData islands = course.Data(AreaId.Zone1);
            if (islands != null)
            {
                _powder = -islands.basinDepth;
                _powderFrom = course.ToWorld(AreaId.Zone1, 0f, 0f).Z;
                _powderTo = course.ToWorld(AreaId.Zone1, islands.length, 0f).Z;
            }
        }

        /// <summary>Tells whether something hides a body that stands inside the picture.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="viewYaw">Heading of the camera in degrees.</param>
        /// <param name="feet">World point under the body.</param>
        /// <param name="height">Height of the body in metres.</param>
        /// <returns>True when no part of it can be seen from where the camera may be.</returns>
        public bool Hides(in RunnerState tavi, float viewYaw, V3 feet, float height)
        {
            if (feet.Z > _powderFrom && feet.Z < _powderTo && feet.Y + height <= _powder)
            {
                return true;
            }

            double yaw = viewYaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(yaw);
            float cos = (float)Math.Cos(yaw);
            var near = new V3(tavi.Feet.X - NearestBack * sin, tavi.Feet.Y + HighestUp, tavi.Feet.Z - NearestBack * cos);
            var far = new V3(tavi.Feet.X - FarthestBack * sin, tavi.Feet.Y + HighestUp, tavi.Feet.Z - FarthestBack * cos);
            foreach (Wall wall in _walls)
            {
                if (wall.Hides(near, feet, height) && wall.Hides(far, feet, height))
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Gives the place behind a post of a gate from which a runner comes out into the opening.</summary>
        /// <param name="gateX">World X of the middle of the gate.</param>
        /// <param name="gateZ">World Z of its line.</param>
        /// <param name="opening">Clear width of the gate.</param>
        /// <param name="side">1 for the post on the right, -1 for the one on the left.</param>
        /// <returns>The place. Ask <see cref="Hides"/> whether the post hides it now.</returns>
        public V3 PostPlace(float gateX, float gateZ, float opening, int side)
        {
            return new V3(gateX + side * ((opening + _post) * 0.5f - IntoTheOpening), 0f, gateZ + _post * 0.5f + BehindPost);
        }

        private void AddPosts(float x, float z, float opening, float height)
        {
            for (int side = -1; side <= 1; side += 2)
            {
                float middle = x + side * (opening + _post) * 0.5f;
                _walls.Add(new Wall(middle - _post * 0.5f, middle + _post * 0.5f, z - _post * 0.5f, height));
            }
        }

        private void AddFences(CourseMap course)
        {
            AreaData yard = course.Data(AreaId.Zone2);
            if (yard == null || yard.boxes == null)
            {
                return;
            }

            foreach (BoxData box in yard.boxes)
            {
                if (yard.closedAt > 0f && box.fence >= yard.closedAt)
                {
                    continue;
                }

                float z = course.ToWorld(AreaId.Zone2, box.fence, 0f).Z - yard.fence.thickness * 0.5f;
                float half = yard.width * 0.5f;
                _walls.Add(new Wall(-half, -box.mouth[1], z, yard.fence.height));
                _walls.Add(new Wall(-box.mouth[0], half, z, yard.fence.height));
            }
        }

        /// <summary>The front of a post or of a piece of fence: a rectangle that stands across the road.</summary>
        private readonly struct Wall
        {
            private readonly float _left;
            private readonly float _right;
            private readonly float _z;
            private readonly float _top;

            public Wall(float left, float right, float z, float top)
            {
                _left = left;
                _right = right;
                _z = z;
                _top = top;
            }

            // The lines from the camera to both sides of the head go through the rectangle, so those to the rest of the body do too.
            public bool Hides(V3 camera, V3 feet, float height)
            {
                float whole = feet.Z - camera.Z;
                if (camera.Z >= _z || feet.Z <= _z || whole <= 0f)
                {
                    return false;
                }

                float share = (_z - camera.Z) / whole;
                float middle = camera.X + (feet.X - camera.X) * share;
                float half = BodyHalf * share;
                float head = camera.Y + (feet.Y + height - camera.Y) * share;
                return middle - half >= _left && middle + half <= _right && head <= _top;
            }
        }
    }
}
