using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The things a co-player can stand behind without being seen: the posts of the gates, the fences of the yard, the shelters of the
    /// hill, the snow huts and the powder under the islands. A newcomer starts behind one of them and comes out by its own steps.
    /// UNITY_PLAN.md section 5.1.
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

        // The box inside the picture of a press that lies on the floor: how far it reaches beside the middle of the road, and its height.
        private const float HeadHalf = 5.4f, HeadTop = 2.9f, HeadDown = 0.01f;

        private readonly List<Wall> _walls = new List<Wall>();
        private readonly List<Wedge> _shelters = new List<Wedge>();
        private readonly List<Hut> _huts = new List<Hut>();
        private readonly float _post;
        private readonly float _powder;
        private readonly float _powderFrom;
        private readonly float _powderTo;
        private readonly CourseMap _course;
        private readonly PressClock[] _presses;

        /// <summary>Creates the covers of a course.</summary>
        /// <param name="course">The course.</param>
        /// <param name="presses">The clocks of the presses, null where a zone has none: heads that are down hide what is behind them.</param>
        public CrewCover(CourseMap course, PressClock[] presses = null)
        {
            _course = course;
            _presses = presses ?? Array.Empty<PressClock>();
            GateData gate = course.Data(AreaId.Hall).gate;
            _post = gate.post;
            AddPosts(gate.at[0], gate.at[1], gate.opening, gate.header);
            for (int zone = 1; zone < Road.ZoneCount; zone++)
            {
                AreaId place = Road.Behind(zone);
                if (course.Data(place) != null && course.Data(Road.Zone(zone + 1)) != null)
                {
                    GoData go = course.Data(place).go;
                    V3 line = course.ToWorld(place, go.lineM, go.u);
                    AddPosts(line.X, line.Z, go.opening, line.Y + go.header);
                }
            }

            AddFences(course);
            AreaData hill = course.Data(AreaId.Zone3);
            for (int i = 0; hill != null && hill.shelters != null && i < hill.shelters.Length; i++)
            {
                ShelterData shelter = hill.shelters[i];
                _shelters.Add(new Wedge(hill, shelter, course.ToWorld(AreaId.Zone3, shelter.m, HillShelter.LaneU(hill, shelter.lane))));
            }

            for (int zone = CrewFiles.FirstZone; zone <= Road.ZoneCount; zone++)
            {
                HutData[] huts = course.Data(Road.Zone(zone))?.huts;
                for (int i = 0; huts != null && i < huts.Length; i++)
                {
                    _huts.Add(new Hut(course.ToWorld(Road.Zone(zone), huts[i].m, huts[i].u), course.CentreU(Road.Zone(zone), huts[i].m) < huts[i].u ? 1 : -1));
                }
            }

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
            if ((feet.Z > _powderFrom && feet.Z < _powderTo && feet.Y + height <= _powder) || UnderHatch(feet, height))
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

            foreach (Wedge shelter in _shelters)
            {
                if (shelter.Hides(near, feet, height) && shelter.Hides(far, feet, height))
                {
                    return true;
                }
            }

            foreach (Hut hut in _huts)
            {
                if (hut.Hides(near, feet, height) && hut.Hides(far, feet, height))
                {
                    return true;
                }
            }

            foreach (PressClock clock in _presses)
            {
                if (clock != null && HeadsHide(clock, near, far, feet, height))
                {
                    return true;
                }
            }

            return false;
        }

        // Under the floor of a road with belts, where the hatches are. The camera is always above it.
        private bool UnderHatch(V3 feet, float height)
        {
            AreaId area = _course.AreaAt(feet.Z);
            if (!Road.IsZone(area) || _course.Data(area)?.belts == null || feet.Y + height > _course.RoadY(feet.Z))
            {
                return false;
            }

            _course.ToRoad(area, feet.X, feet.Z, out float m, out float u);
            return _course.TryWidth(area, m, out float middle, out float half) && Math.Abs(u - middle) < half;
        }

        // The back of a pair that is down, with nothing between it and the body but the floor.
        private bool HeadsHide(PressClock clock, V3 near, V3 far, V3 feet, float height)
        {
            AreaId zone = Road.Zone(clock.Zone);
            PressData press = _course.Data(zone).press;
            for (int pair = 0; pair < press.count; pair++)
            {
                V3 back = _course.ToWorld(zone, PressClock.StartOf(press, pair) + press.length, 0f);
                if (feet.Z <= back.Z || near.Z >= back.Z)
                {
                    continue;
                }

                PressPhase phase = clock.PhaseOf(pair);
                var head = new Wall(back.X - HeadHalf, back.X + HeadHalf, back.Z, back.Y + HeadTop);
                if (phase.Step == PressStep.Down && phase.Height <= HeadDown && head.Hides(near, feet, height) && head.Hides(far, feet, height))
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
        /// <param name="floorY">World Y of the ground there.</param>
        /// <returns>The place. Ask <see cref="Hides"/> whether the post hides it now.</returns>
        public V3 PostPlace(float gateX, float gateZ, float opening, int side, float floorY = 0f)
        {
            return new V3(gateX + side * ((opening + _post) * 0.5f - IntoTheOpening), floorY, gateZ + _post * 0.5f + BehindPost);
        }

        // The height is the world Y of the top.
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

        /// <summary>
        /// A snow hut beside the road, as the box that lies inside its picture. The whole side towards the road counts as its doorway: what
        /// one sees through there is not hidden.
        /// </summary>
        private readonly struct Hut
        {
            private const float Half = 0.8f, Top = 2f;

            private readonly V3 _floor;
            private readonly float _door;

            // Side 1: the hut stands on the hill side, so its doorway looks towards greater X.
            public Hut(V3 floor, int side)
            {
                _floor = floor;
                _door = floor.X + side * Half;
            }

            public bool Hides(V3 camera, V3 feet, float height)
            {
                if (Math.Abs(feet.X - _floor.X) > Half - BodyHalf || Math.Abs(feet.Z - _floor.Z) > Half - BodyHalf || feet.Y + height > _floor.Y + Top)
                {
                    return false;
                }

                for (int corner = 0; corner < 8; corner++)
                {
                    float x = feet.X + ((corner & 1) == 0 ? -BodyHalf : BodyHalf);
                    float z = feet.Z + ((corner & 2) == 0 ? -BodyHalf : BodyHalf);
                    float y = feet.Y + ((corner & 4) == 0 ? 0f : height);
                    float door = Enters(camera.X, x, Math.Min(_door, 2f * _floor.X - _door), Math.Max(_door, 2f * _floor.X - _door));
                    float other = Math.Max(Enters(camera.Z, z, _floor.Z - Half, _floor.Z + Half), Enters(camera.Y, y, _floor.Y, _floor.Y + Top));
                    if (other <= 0f || other <= door)
                    {
                        return false;
                    }
                }

                return true;
            }

            // Where the line of sight to a point inside comes between two planes, as a share of the line; 0 when it begins there.
            private static float Enters(float from, float to, float low, float high)
            {
                return from < low ? (low - from) / (to - from) : from > high ? (from - high) / (from - to) : 0f;
            }
        }

        /// <summary>
        /// A shelter of the hill: a wedge that is open at its lower end. It hides what stands above it on the hill, and in its room what one
        /// cannot see through the opening.
        /// </summary>
        private readonly struct Wedge
        {
            // The picture of the roof is a little rounder than these planes.
            private const float Rounded = 0.1f;

            private readonly V3 _mouth;
            private readonly float _half;
            private readonly float _length;
            private readonly float _front;
            private readonly float _fall;
            private readonly float _cos;
            private readonly float _sin;

            public Wedge(AreaData hill, ShelterData shelter, V3 mouth)
            {
                double angle = hill.ramp.degrees * Math.PI / 180.0;
                _mouth = mouth;
                _half = hill.lanes.width * 0.5f;
                _length = shelter.length;
                _front = HillShelter.RoofFront - Rounded;
                _fall = (HillShelter.RoofFront - HillShelter.RoofBack) / shelter.length;
                _cos = (float)Math.Cos(angle);
                _sin = (float)Math.Sin(angle);
            }

            // The wedge has no dent, so what hides the four corners of a body hides all of it.
            public bool Hides(V3 camera, V3 feet, float height)
            {
                for (int side = -1; side <= 1; side += 2)
                {
                    float x = feet.X + side * BodyHalf;
                    if (!Hides(camera, new V3(x, feet.Y, feet.Z)) || !Hides(camera, new V3(x, feet.Y + height, feet.Z)))
                    {
                        return false;
                    }
                }

                return true;
            }

            // Where the line of sight comes into the wedge: by the roof or a wall it ends there, by the opening it ends at the back wall.
            private bool Hides(V3 camera, V3 point)
            {
                V3 from = Local(camera);
                V3 to = Local(point);
                float enters = 0f;
                float leaves = 1f;
                bool cuts = Clip(-from.Z, -to.Z, ref enters, ref leaves);
                float mouth = enters;
                cuts &= Clip(from.X - _half, to.X - _half, ref enters, ref leaves) && Clip(-from.X - _half, -to.X - _half, ref enters, ref leaves)
                    && Clip(from.Z - _length, to.Z - _length, ref enters, ref leaves)
                    && Clip(from.Y + _fall * from.Z - _front, to.Y + _fall * to.Z - _front, ref enters, ref leaves);
                return cuts && (enters > mouth || leaves < 1f);
            }

            // One plane of the wedge: how far outside it both ends lie.
            private static bool Clip(float from, float to, ref float enters, ref float leaves)
            {
                if (from > 0f && to > 0f)
                {
                    return false;
                }

                if (from > 0f)
                {
                    enters = Math.Max(enters, from / (from - to));
                }
                else if (to > 0f)
                {
                    leaves = Math.Min(leaves, from / (from - to));
                }

                return enters < leaves;
            }

            // X across the road, Y above the ramp, Z up the hill from the opening.
            private V3 Local(V3 at)
            {
                float y = at.Y - _mouth.Y;
                float z = at.Z - _mouth.Z;
                return new V3(at.X - _mouth.X, y * _cos - z * _sin, z * _cos + y * _sin);
            }
        }
    }
}
