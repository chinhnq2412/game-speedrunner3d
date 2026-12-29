using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Where the pieces of the belts of Belt Town lie, from zone6.json: <see cref="WorldScenery"/> puts the models there,
    /// <see cref="BeltMeshes"/> the rollers, the faces of the lamps and the lines of light. The measures are those of picture 30.
    /// A zone with beacons has belts as one danger among others: there this plan gives no houses.
    /// </summary>
    internal sealed class BeltPlan
    {
        /// <summary>Radius of a roller. Its top is where the clock feels it.</summary>
        public const float RollerRadius = 0.62f;

        /// <summary>Metres of a lip on each side of a slot, and of the comb plate under which the keys of a belt come and go.</summary>
        public const float Lip = 0.4f, Comb = 1f;

        /// <summary>From the edge of the floor to the fronts of the houses.</summary>
        public const float ShopOut = 4.2f;

        // The houses stand side by side with a gap, and begin and end a little inside the zone.
        private const float ShopGap = 0.5f, ShopEnds = 2f;

        // Lamps over the belts: their height, and how far they stand out of the frame towards the runner.
        private const float LampHeight = 5.65f, LampOut = 0.55f;

        // One frame stands before the slot, one in the middle of the block: a helper that changes on the way has a lamp before the runner, too.
        private const float FrameBefore = 0.6f, FrameWithin = 24f;

        // From the middle of a hatch to the hinge of its lid, which lies on the side of the wall.
        private const float HingeOut = 0.64f;

        // The lines lie in the seams between two belts, one for each, and beside the outer ones.
        private const float LineBeside = 0.12f, LineShort = 0.5f;

        private const float FacesRunner = 180f;

        private readonly CourseMap _course;

        /// <summary>Reads the places.</summary>
        /// <param name="course">The course of the build.</param>
        /// <param name="area">A zone of it with belts.</param>
        public BeltPlan(CourseMap course, AreaId area)
        {
            _course = course;
            Area = area;
            AreaData town = course.Data(area);
            BeltData belts = town.belts;
            PartData road = System.Array.Find(town.parts, part => part.lanes > 0 && part.m[0] <= belts.blocks[0].m && part.m[1] > belts.blocks[0].m);
            Lanes = road.lanes;
            bool alone = !Beacons.Has(town);
            if (alone)
            {
                Row(road.width, course.LengthOf(area), 1, 0, 2, 4, 1, 3);
                Row(road.width, course.LengthOf(area), -1, 1, 3, 0, 4, 2);
            }

            foreach (float m in town.crew?.entryM ?? System.Array.Empty<float>())
            {
                for (int side = 1; side >= -1; side -= 2)
                {
                    // Plus is the left side, at X below 0: from there the middle of the road lies to the right.
                    float turn = side * 90f;
                    Hatches.Add(new Stand(PropList.BeltHatch, World(m, side * CrewDirector.HatchU), turn));
                    Lids.Add(new Stand(PropList.BeltLid, World(m, side * (CrewDirector.HatchU + HingeOut)), turn));
                }
            }

            float wide = road.width / Lanes;
            for (int block = 0; block < belts.blocks.Length; block++)
            {
                float start = belts.blocks[block].m;
                float end = start + belts.blocks[block].length;
                Rollers.Add(World(start + (0.5f * belts.slot), 0f) + ((belts.roller - RollerRadius) * Vector3.up));
                Lips.Add(new Stand(PropList.BeltLip, World(start - (0.5f * Lip), 0f), 0f));
                Lips.Add(new Stand(PropList.BeltLip, World(start + belts.slot + (0.5f * Lip), 0f), FacesRunner));
                Combs.Add(new Stand(PropList.BeltComb, World(start + belts.slot + Lip + (0.5f * Comb), 0f), 0f));
                Combs.Add(new Stand(PropList.BeltComb, World(end - (0.5f * Comb), 0f), FacesRunner));
                foreach (float m in new[] { start - FrameBefore, start + FrameWithin })
                {
                    Frames.Add(new Stand(PropList.BeltFrame, World(m, 0f), FacesRunner));
                    for (int lane = 1; lane <= Lanes; lane++)
                    {
                        float u = BeltClock.MiddleOf(lane, road.width, Lanes);
                        Lamps.Add((World(m - LampOut, u) + (LampHeight * Vector3.up), (block * Lanes) + lane - 1));
                    }
                }

                for (int lane = 1; lane <= Lanes; lane++)
                {
                    float u = BeltClock.MiddleOf(lane, road.width, Lanes);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        bool outer = lane == (side > 0 ? 1 : Lanes);
                        float edge = u + (side * ((0.5f * wide) + (outer ? LineBeside : -LineBeside)));
                        Lines.Add((edge, start + belts.slot + Lip + LineShort, end - LineShort, (block * Lanes) + lane - 1));
                    }
                }
            }
        }

        /// <summary>The zone.</summary>
        public AreaId Area { get; }

        /// <summary>The hatches in the rests, on both sides of each.</summary>
        public List<Stand> Hatches { get; } = new List<Stand>();

        /// <summary>Gives how a flat thing lies on the road at a place: it leans with it.</summary>
        /// <param name="at">World point.</param>
        /// <returns>The turn that goes on top of its own; none on a level road.</returns>
        public Quaternion LeanAt(Vector3 at)
        {
            const float Reach = 0.5f;
            float rise = _course.RoadY(at.z + Reach) - _course.RoadY(at.z - Reach);
            return Quaternion.Euler(-Mathf.Atan2(rise, 2f * Reach) * Mathf.Rad2Deg, 0f, 0f);
        }

        /// <summary>The lids of the hatches, in the same order. Each opens towards the middle of the road.</summary>
        public List<Stand> Lids { get; } = new List<Stand>();

        /// <summary>The houses on both sides of the road.</summary>
        public List<Stand> Shops { get; } = new List<Stand>();

        /// <summary>Number of belts side by side.</summary>
        public int Lanes { get; }

        /// <summary>The middle of the axle of each roller, in the order of the blocks.</summary>
        public List<Vector3> Rollers { get; } = new List<Vector3>();

        /// <summary>The coral and white lips on both sides of each slot.</summary>
        public List<Stand> Lips { get; } = new List<Stand>();

        /// <summary>The plates under which the first and the last keys of the belts come and go.</summary>
        public List<Stand> Combs { get; } = new List<Stand>();

        /// <summary>The frames that carry the lamps.</summary>
        public List<Stand> Frames { get; } = new List<Stand>();

        /// <summary>The middle of the lit face of each lamp, and the number of its belt.</summary>
        public List<(Vector3 Face, int Belt)> Lamps { get; } = new List<(Vector3 Face, int Belt)>();

        /// <summary>The lines of light: metres across the road, from where to where along it, and the number of the belt.</summary>
        public List<(float U, float From, float To, int Belt)> Lines { get; } = new List<(float U, float From, float To, int Belt)>();

        // One side of the street: the houses in turn, each beside the one before.
        private void Row(float wide, float length, int side, params int[] order)
        {
            float m = ShopEnds;
            for (int i = 0; ; i++)
            {
                int kind = order[i % order.Length];
                float front = PropList.TownShopWide[kind];
                if (m + front > length - ShopEnds)
                {
                    return;
                }

                Shops.Add(new Stand(PropList.TownShops[kind], World(m + (0.5f * front), side * ((0.5f * wide) + ShopOut)), side * 90f));
                m += front + ShopGap;
            }
        }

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
