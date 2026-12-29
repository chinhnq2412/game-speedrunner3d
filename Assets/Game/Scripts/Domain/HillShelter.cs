using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Lanes and roofed shelters of a hill with tyres. LEVEL_DESIGN.md 4.3: a wedge, open at its downhill end and low at the uphill one, so that a
    /// tyre rides over it. Rules, collision and model read the same numbers here. Heights are above the ramp.
    /// </summary>
    public static class HillShelter
    {
        /// <summary>Height of the top of the roof at the open end and at the low end (s_hill.py, shelter).</summary>
        public const float RoofFront = 3.2f, RoofBack = 0.65f;

        /// <summary>Thickness of the roof.</summary>
        public const float RoofThickness = 0.3f;

        /// <summary>Metres from the open end to the back wall. Behind it the roof is lower than a runner.</summary>
        public const float Room = 2.6f;

        /// <summary>How fast a tyre drops behind the open end, in m/s². It looks like a heavy toy and lands about 4 m further down.</summary>
        public const float Drop = 30f;

        // So near to the camera a roof gives way before it cuts through the picture, and so far beyond its edges it still hides something.
        private const float RoofClear = 0.6f, RoofEdge = 0.2f;

        private static readonly ShelterData[] NoShelters = new ShelterData[0];

        /// <summary>Gives the lanes in which the tyres of a zone roll: those of zone 3, or those of the part on which the ramp of a zone of parts lies.</summary>
        /// <param name="hill">Data of a zone with tyres.</param>
        /// <returns>The lanes; a new object for a zone of parts, so ask once.</returns>
        /// <exception cref="ArgumentException">The ramp has no lanes.</exception>
        public static LaneData LanesOf(AreaData hill)
        {
            if (hill.lanes != null && hill.lanes.count > 0)
            {
                return hill.lanes;
            }

            PartData part = hill.parts == null ? null : Array.Find(hill.parts, p => p.lanes > 0 && p.m[0] <= hill.ramp.from && p.m[1] >= hill.ramp.to);
            float width = part == null ? throw new ArgumentException("no lanes on the ramp", nameof(hill)) : part.width / part.lanes;
            return new LaneData { count = part.lanes, width = width, seam = part.seam, firstU = (part.width - width) * 0.5f };
        }

        /// <summary>Gives the middle of a lane.</summary>
        /// <param name="lanes">The lanes, see <see cref="LanesOf"/>.</param>
        /// <param name="lane">Number of the lane from 1, lane 1 on the left.</param>
        /// <returns>u in metres.</returns>
        public static float LaneU(LaneData lanes, int lane)
        {
            return lanes.firstU - (lane - 1) * lanes.width;
        }

        /// <summary>Gives the shelters of a zone.</summary>
        /// <param name="hill">Data of a zone with tyres.</param>
        /// <returns>The shelters; none on a hill that has no.</returns>
        public static ShelterData[] SheltersOf(AreaData hill)
        {
            return hill.shelters ?? NoShelters;
        }

        /// <summary>Gives the middle of a lane.</summary>
        /// <param name="hill">Data of zone 3.</param>
        /// <param name="lane">Number of the lane from 1, lane 1 on the left.</param>
        /// <returns>u in metres.</returns>
        public static float LaneU(AreaData hill, int lane)
        {
            return LaneU(hill.lanes, lane);
        }

        /// <summary>Tells whether a place is under the roof of a shelter.</summary>
        /// <param name="hill">Data of zone 3.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across the road.</param>
        /// <returns>True under one of the roofs.</returns>
        public static bool Covers(AreaData hill, float m, float u)
        {
            foreach (ShelterData shelter in SheltersOf(hill))
            {
                if (m >= shelter.m && m <= shelter.m + shelter.length && Math.Abs(u - LaneU(hill, shelter.lane)) <= hill.lanes.width * 0.5f)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// Tells whether the roof of a shelter hides a place from the camera or lies right at the camera. LEVEL_DESIGN.md 2.3: then it fades
        /// out. Up the hill the camera looks over the roof or in at the open end; down the hill the roof stands before it.
        /// </summary>
        /// <param name="hill">Data of zone 3.</param>
        /// <param name="shelter">The shelter.</param>
        /// <param name="eye">The camera: u in X, metres above the ramp in Y, m in Z.</param>
        /// <param name="place">The place, written in the same way.</param>
        /// <returns>True when the roof has to give way.</returns>
        public static bool Hides(AreaData hill, ShelterData shelter, in V3 eye, in V3 place)
        {
            float from = AboveRoof(shelter, eye);
            float to = AboveRoof(shelter, place);
            if (Math.Abs(from) < RoofClear && IsAtRoof(hill, shelter, eye.X, eye.Z))
            {
                return true;
            }

            float share = from * to < 0f ? from / (from - to) : -1f;
            return share >= 0f && IsAtRoof(hill, shelter, eye.X + share * (place.X - eye.X), eye.Z + share * (place.Z - eye.Z));
        }

        /// <summary>Tells whether a tyre is in the air behind the open end of a shelter and clear of its roof, so that it can drop straight down.</summary>
        /// <param name="hill">Data of zone 3.</param>
        /// <param name="lane">Lane of the tyre.</param>
        /// <param name="m">m of the middle of the tyre.</param>
        /// <returns>True in the air.</returns>
        public static bool IsFalling(AreaData hill, int lane, float m)
        {
            foreach (ShelterData shelter in SheltersOf(hill))
            {
                if (shelter.lane == lane && m < shelter.m - 0.5f * hill.tyres.diameter && RideOver(shelter, m, hill.tyres) > 0f)
                {
                    return true;
                }
            }

            return false;
        }

        // From the middle of the roof, whose line goes on beyond both ends.
        private static float AboveRoof(ShelterData shelter, in V3 at)
        {
            return at.Y - (RoofFront - 0.5f * RoofThickness) + (RoofFront - RoofBack) * (at.Z - shelter.m) / shelter.length;
        }

        private static bool IsAtRoof(AreaData hill, ShelterData shelter, float u, float m)
        {
            return m > shelter.m - RoofEdge && m < shelter.m + shelter.length + RoofEdge
                && Math.Abs(u - LaneU(hill, shelter.lane)) < 0.5f * hill.lanes.width + RoofEdge;
        }

        /// <summary>
        /// Gives how high a tyre is lifted by the shelters of its lane: up the low end, along the roof, and down behind the open end.
        /// </summary>
        /// <param name="hill">Data of zone 3.</param>
        /// <param name="lane">Lane of the tyre.</param>
        /// <param name="m">m of the middle of the tyre.</param>
        /// <returns>Metres above its place on the ramp; 0 away from a shelter.</returns>
        public static float RideOver(AreaData hill, int lane, float m)
        {
            float lift = 0f;
            foreach (ShelterData shelter in SheltersOf(hill))
            {
                if (shelter.lane == lane)
                {
                    lift = Math.Max(lift, RideOver(shelter, m, hill.tyres));
                }
            }

            return lift;
        }

        private static float RideOver(ShelterData shelter, float m, TyreData tyre)
        {
            float radius = tyre.diameter * 0.5f;
            if (m < shelter.m)
            {
                float seconds = (shelter.m - m) / tyre.speed;
                return Math.Max(0f, RoofFront - 0.5f * Drop * seconds * seconds);
            }

            // A circle on a line that rises towards the open end touches it a little before its own middle, else it hangs on an edge.
            float end = shelter.m + shelter.length;
            float steep = (RoofFront - RoofBack) / shelter.length;
            float slant = (float)Math.Sqrt(1f + steep * steep);
            float touch = m - radius * steep / slant;
            if (touch < shelter.m)
            {
                return OnEdge(m - shelter.m, RoofFront, radius);
            }

            return touch <= end ? RoofBack + steep * (end - m) + radius * (slant - 1f) : OnEdge(m - end, RoofBack, radius);
        }

        private static float OnEdge(float beside, float height, float radius)
        {
            return beside >= radius ? 0f : Math.Max(0f, height + (float)Math.Sqrt(radius * radius - beside * beside) - radius);
        }
    }
}
