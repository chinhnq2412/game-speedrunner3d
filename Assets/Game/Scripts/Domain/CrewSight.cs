using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Where Tavi's camera looks, seen from the rules: what the player can see, and which strip of the road belongs to Tavi.
    /// The follow camera stands behind Tavi; its numbers are those of <see cref="CameraRules"/>. AI_CO_PLAYERS.md section 7.
    /// </summary>
    public static class CrewSight
    {
        /// <summary>A co-player nearer to the camera than this is not drawn; from there to FadeTo it fades in.</summary>
        public const float HiddenWithin = 4f, FadeTo = 7f;

        /// <summary>Range along the road in which a co-player counts as in view, metres ahead of Tavi.</summary>
        public const float ViewFrom = -0.5f, ViewTo = 30f;

        /// <summary>Tavi's strip: how far ahead it reaches and half of its width, on the road and where it is less than 7 m wide.</summary>
        public const float StripAhead = 15f, StripHalf = 2.5f, NarrowStripHalf = 1.6f;

        /// <summary>
        /// Farther from the camera than this nobody is seen: the fog of every area has taken at least nine tenths of the colour, and
        /// a co-player is under 10 px tall on a 1080 px screen. The fog reaches farthest in the hall, 46 to 200 m.
        /// </summary>
        public const float FarLimit = 185f;

        /// <summary>A road less wide than this is narrow: Tavi's strip is smaller there, and the crew runs in file.</summary>
        internal const float NarrowRoad = 7f;

        private const float WideScreen = 20f / 9f;
        private const float CommonScreen = 16f / 9f;
        private const float Behind = 6.5f;
        private const float BehindFast = 2f;

        // The camera follows with a delay and stands 2 m farther back on a plaza. The picture is counted from the place farthest
        // back with the widest view, which holds every picture the camera can have around the same heading.
        private const float FarthestBack = Behind + BehindFast + 2f;
        private const float WidestView = 60f;

        // On a plaza the camera also moves up to 2 m towards the middle of the road.
        private const float SideMargin = 2.5f;

        /// <summary>Gives the distance of a point from the camera on the map.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="viewYaw">Heading of the camera, degrees.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>Metres.</returns>
        public static float FromCamera(in RunnerState tavi, float viewYaw, float x, float z)
        {
            Local(tavi, viewYaw, x, z, out float ahead, out float side);
            return (float)Math.Sqrt(ahead * ahead + side * side);
        }

        /// <summary>
        /// Tells whether a co-player is in view as the design counts it: from 0.5 m behind Tavi to 30 m ahead and inside a frame
        /// of 16:9.
        /// </summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="viewYaw">Heading of the camera, degrees.</param>
        /// <param name="runner">The co-player.</param>
        /// <returns>True when the player sees it well.</returns>
        public static bool InView(in RunnerState tavi, float viewYaw, in RunnerState runner)
        {
            Local(tavi, viewYaw, runner.Feet.X, runner.Feet.Z, out float ahead, out float side);
            float back = BackOf(tavi);
            return ahead >= back + ViewFrom && ahead <= back + ViewTo && Math.Abs(side) <= ahead * HalfTangent(tavi, CommonScreen);
        }

        /// <summary>
        /// Tells whether a point can be inside the picture, on the widest screen, wherever the camera is on its way. Posts, fences
        /// and the powder are not counted: <see cref="CrewCover"/> knows them.
        /// </summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="viewYaw">Heading of the camera, degrees.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>False behind the camera, too near to it to be drawn, beside the frame and in the fog.</returns>
        public static bool CouldSee(in RunnerState tavi, float viewYaw, float x, float z)
        {
            Local(tavi, viewYaw, x, z, out float ahead, out float side);
            ahead += FarthestBack - BackOf(tavi);
            float squared = ahead * ahead + side * side;
            if (ahead <= 0f || squared < HiddenWithin * HiddenWithin || squared > FarLimit * FarLimit)
            {
                return false;
            }

            return Math.Abs(side) <= ahead * Tangent(WidestView) * WideScreen + SideMargin;
        }

        /// <summary>
        /// Tells whether a drawn co-player is in Tavi's strip: from where it is drawn to 15 m ahead of Tavi, along the road.
        /// </summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="runner">The co-player.</param>
        /// <param name="course">The course.</param>
        /// <returns>True inside the strip.</returns>
        public static bool InStrip(in RunnerState tavi, in RunnerState runner, CourseMap course)
        {
            float ahead = runner.Feet.Z - tavi.Feet.Z;
            float half = StripHalfAt(course, runner);
            return ahead <= StripAhead && Math.Abs(runner.Feet.X - tavi.Feet.X) < half
                && ahead >= HiddenWithin - BackOf(tavi);
        }

        /// <summary>Gives half of the width of Tavi's strip where a runner is.</summary>
        /// <param name="course">The course.</param>
        /// <param name="runner">The runner.</param>
        /// <returns>Metres.</returns>
        public static float StripHalfAt(CourseMap course, in RunnerState runner)
        {
            if (runner.Area != AreaId.Zone1)
            {
                return course.TryWidth(runner.Area, runner.M, out _, out float half) && half * 2f < NarrowRoad ? NarrowStripHalf : StripHalf;
            }

            // By its place, not by its deck: on the way out of the powder it has not touched the next island yet.
            IslandData[] islands = course.Data(AreaId.Zone1).islands;
            int island = 0;
            while (island < islands.Length - 1 && runner.M > islands[island].m[1])
            {
                island++;
            }

            return StripHalfOn(islands[island]);
        }

        /// <summary>Gives half of the width of Tavi's strip on an island.</summary>
        /// <param name="island">The island.</param>
        /// <returns>Metres.</returns>
        internal static float StripHalfOn(IslandData island)
        {
            return island.width < NarrowRoad ? NarrowStripHalf : StripHalf;
        }

        /// <summary>Gives the distance of the camera behind Tavi.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <returns>Metres.</returns>
        internal static float BackOf(in RunnerState tavi)
        {
            return Behind + BehindFast * CameraRules.ShareOf(SpeedOf(tavi));
        }

        private static float SpeedOf(in RunnerState runner)
        {
            return (float)Math.Sqrt(runner.Velocity.X * runner.Velocity.X + runner.Velocity.Z * runner.Velocity.Z);
        }

        private static float HalfTangent(in RunnerState tavi, float aspect)
        {
            return Tangent(50f + 10f * CameraRules.ShareOf(SpeedOf(tavi))) * aspect;
        }

        private static float Tangent(float fieldOfView)
        {
            return (float)Math.Tan(fieldOfView * Math.PI / 360.0);
        }

        // Metres in front of the camera and to its side.
        private static void Local(in RunnerState tavi, float viewYaw, float x, float z, out float ahead, out float side)
        {
            double yaw = viewYaw * Math.PI / 180.0;
            float sin = (float)Math.Sin(yaw);
            float cos = (float)Math.Cos(yaw);
            float dx = x - tavi.Feet.X;
            float dz = z - tavi.Feet.Z;
            ahead = dx * sin + dz * cos + BackOf(tavi);
            side = dx * cos - dz * sin;
        }
    }
}
