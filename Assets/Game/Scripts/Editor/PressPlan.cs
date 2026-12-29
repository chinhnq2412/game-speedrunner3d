using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Where the pieces of Press Hall stand, from zone5.json: <see cref="WorldScenery"/> puts the models there, <see cref="PressMeshes"/> the
    /// heads, the tabs, the faces of the lamps and the shutter. The measures are those of picture 29.
    /// A zone with beacons has presses as one danger among others. There they stand in the open: gantries on their own posts between low
    /// walls, no hall and no shutter, and all leans with the climb.
    /// </summary>
    internal sealed class PressPlan
    {
        /// <summary>From the middle of a head across the road to each of its two pistons.</summary>
        public const float PistonOut = 3f;

        /// <summary>Points of a piston above this height belong to the gantry and stay where they are.</summary>
        public const float RodStays = 6f;

        /// <summary>From the edge of the floor to the walls of the hall.</summary>
        public const float WallOut = 1.2f;

        private const float FacesRunner = 180f;

        // The tabs stand in the snow along the walls, in the middle of every second row.
        // Between low walls they stand before the face of the wall.
        private const float TabEvery = 4f, TabOut = 0.04f, TabIn = 0.32f;

        // The lamps stand before the ribs of a rest, which reach 1.4 m back from its end and would hide half of a face.
        // Behind a low wall they stand farther out.
        private const float LampOut = 0.55f, LampBefore = 1.9f, LampBehindWall = 0.95f;

        // The wall with the portal stands before the first head and behind the last one, for they rise higher than the portal. The first
        // lamps stand on its outer side.
        private const float FrontOut = 0.9f, FirstLampBefore = 1.5f;

        private readonly CourseMap _course;

        /// <summary>Reads the places.</summary>
        /// <param name="course">The course of the build.</param>
        /// <param name="area">A zone of it with presses.</param>
        public PressPlan(CourseMap course, AreaId area)
        {
            _course = course;
            Area = area;
            Data = course.Data(area);
            Length = course.LengthOf(area);
            InHall = !Beacons.Has(Data);
            PressData press = Data.press;
            course.TryWidth(area, press.from, out _, out float half);
            Half = half;
            for (int zone = 1; zone < Road.NumberOf(area); zone++)
            {
                PressData before = course.Data(Road.Zone(zone))?.press;
                FirstHead += before != null ? before.count * before.heads : 0;
            }

            float head = press.length / press.heads;
            for (int pair = 0; pair < press.count; pair++)
            {
                float start = PressClock.StartOf(press, pair);
                float end = start + press.length;
                float next = pair + 1 < press.count ? PressClock.StartOf(press, pair + 1) : Length;
                if (InHall)
                {
                    Bays.Add(new Stand(PropList.HallBay, World(0.5f * (start + end), 0f), 0f));
                }

                if (InHall && next > end)
                {
                    Vector3 middle = World(0.5f * (end + next), 0f);
                    Rests.Add(new Stand(PropList.HallRest, middle, 0f));
                    Shafts.Add(new Stand(PropList.HallShaft, middle, FacesRunner));
                    for (int side = -1; side <= 1; side += 2)
                    {
                        Gears.Add(new Stand(PropList.HallGears, World(0.5f * (end + next), side * (Half + WallOut)), side * 90f));
                    }
                }

                for (int i = 0; i < press.heads; i++)
                {
                    float m = start + ((i + 0.5f) * head);
                    Heads.Add(new Stand(PropList.PressHead, World(m, 0f), FacesRunner, RoadSlope.SteepAt(course, area, m)));
                    Gantries.Add(new Stand(PropList.PressGantry, World(m, 0f), 0f));
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    // Both lamps before a pair say the same, so they have its number.
                    Lamps.Add((new Stand(PropList.BeatLamp, World(start - (InHall && pair == 0 ? FirstLampBefore : LampBefore), side * (Half + (InHall ? LampOut : LampBehindWall))), FacesRunner), pair));
                    for (float m = 0.5f * TabEvery; m < press.length; m += TabEvery)
                    {
                        Tabs.Add((new Stand(PropList.PressTab, World(start + m, side * (Half + (InHall ? TabOut : -TabIn))), FacesRunner), FirstHead + (pair * press.heads) + (int)(m / head)));
                    }
                }
            }

            if (press.shutter)
            {
                Shutter = new Stand(PropList.PressShutter, World(press.from, 0f), FacesRunner);
            }

            if (InHall)
            {
                Fronts.Add(new Stand(PropList.HallFront, World(-FrontOut, 0f), FacesRunner));
                Fronts.Add(new Stand(PropList.HallFront, World(Length + FrontOut, 0f), 0f));
            }
        }

        /// <summary>The zone.</summary>
        public AreaId Area { get; }

        /// <summary>Tells whether the presses stand in their hall, or in the open among other dangers.</summary>
        public bool InHall { get; }

        /// <summary>Number of the first head in the list of the shader, which is one for the whole game: the zones before have the lower ones.</summary>
        public int FirstHead { get; }

        /// <summary>The data of the zone.</summary>
        public AreaData Data { get; }

        /// <summary>Half of the width of the floor below the heads.</summary>
        public float Half { get; }

        /// <summary>Length of the zone.</summary>
        public float Length { get; }

        /// <summary>The heads as they lie on the floor, in the order of the clock: the pairs, and in each pair along the road.</summary>
        public List<Stand> Heads { get; } = new List<Stand>();

        /// <summary>The gantries from which the heads hang.</summary>
        public List<Stand> Gantries { get; } = new List<Stand>();

        /// <summary>The walls and the closed ceiling over each pair.</summary>
        public List<Stand> Bays { get; } = new List<Stand>();

        /// <summary>The walls and the skylight over each rest.</summary>
        public List<Stand> Rests { get; } = new List<Stand>();

        /// <summary>The gears on both walls of each rest.</summary>
        public List<Stand> Gears { get; } = new List<Stand>();

        /// <summary>The evening light that falls through each skylight.</summary>
        public List<Stand> Shafts { get; } = new List<Stand>();

        /// <summary>The lamps on both sides before each pair, with its number.</summary>
        public List<(Stand Post, int Pair)> Lamps { get; } = new List<(Stand Post, int Pair)>();

        /// <summary>The tabs that stand up along both walls while a pair shakes, with the number of their head in the list of the shader.</summary>
        public List<(Stand Tab, int Head)> Tabs { get; } = new List<(Stand Tab, int Head)>();

        /// <summary>The bar before the first pair, or null.</summary>
        public Stand? Shutter { get; }

        /// <summary>The walls with the portals towards the plazas before and behind the hall.</summary>
        public List<Stand> Fronts { get; } = new List<Stand>();

        /// <summary>Gives a place of the zone in the world.</summary>
        /// <param name="m">Metres along it.</param>
        /// <param name="u">Metres across it, to the left.</param>
        /// <returns>The point at the height of the road.</returns>
        public Vector3 World(float m, float u)
        {
            V3 at = _course.ToWorld(Area, m, u);
            return new Vector3(at.X, at.Y, at.Z);
        }
    }
}
