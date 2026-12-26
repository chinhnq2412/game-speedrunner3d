using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The eye of the watcher: tells whether a body stands in the picture of a 20:9 phone. It shares no line with the sight test of
    /// the game. It takes the real pose of the camera with its height, pitch and field of view, looks at nine points of the body, and
    /// reaches as far as the fog lets anybody look. Posts, fences, islands, the powder and the snow field hide what is behind or below them.
    /// </summary>
    public sealed class CrewEye
    {
        /// <summary>Width of the widest picture against its height.</summary>
        public const double Aspect = 20.0 / 9.0;

        // Nearer to the camera than this no co-player is drawn. AI_CO_PLAYERS.md section 7.
        private const double DrawnFrom = 4.0;

        // From here on it is drawn whole; nearer it is a pattern of dots.
        private const double SolidFrom = 7.0;
        private const double HalfHeight = 540.0;

        // At this share of fog and beyond a body of a few pixels has the colour of the fog.
        private const double FogHides = 0.9;
        private const double BodyHalf = 0.3;
        private const double Lowest = 0.1;
        private const double CompanyHeight = 1.6;
        private const double CompanyPixels = 24.0;
        private const double Chest = 0.8;
        private const double Head = 1.5;
        private const float DeckThickness = 0.3f;

        // The open snow field beside the yard: SURFACE_AND_CREW.md section 2.
        private const float SnowField = -0.22f;
        private const string PaletteFile = "Art/sr-palette.json";

        // UI_DESIGN.md section 4, as left, top, right and bottom. This assembly does not know the interface; CrewWorldTests asks the real one.
        private static readonly double[][] Hud =
        {
            new[] { 36.0, 24.0, 540.0, 360.0 }, new[] { 810.0, 24.0, 1590.0, 132.0 }, new[] { 1908.0, 48.0, 2196.0, 144.0 },
            new[] { 2240.0, 24.0, 2364.0, 148.0 }, new[] { 112.0, 680.0, 416.0, 984.0 }, new[] { 2052.0, 734.0, 2288.0, 970.0 }
        };

        private readonly CourseMap _course;
        private readonly List<Box> _solid = new List<Box>();
        private readonly float _yardHalf;
        private readonly float _yardFrom;
        private readonly float _basinY;
        private readonly float _basinFrom;
        private readonly float _basinTo;
        private readonly double[] _reach = new double[Enum.GetValues(typeof(AreaId)).Length];

        /// <summary>Creates the eye.</summary>
        /// <param name="course">The course whose posts, fences and islands stand in the way.</param>
        public CrewEye(CourseMap course)
        {
            _course = course ?? throw new ArgumentNullException(nameof(course));
            GateData gate = course.Data(AreaId.Hall).gate;
            AddPosts(gate.at[0], gate.at[1], gate.opening, gate.post, gate.header);
            GoData go = course.Data(AreaId.Plaza1).go;
            V3 line = course.ToWorld(AreaId.Plaza1, go.lineM, go.u);
            AddPosts(line.X, line.Z, go.opening, gate.post, go.header);
            AddFences(course.Data(AreaId.Zone2));
            foreach (IslandData island in course.Data(AreaId.Zone1).islands)
            {
                V3 from = course.ToWorld(AreaId.Zone1, island.m[0], island.u);
                float half = island.width * 0.5f;
                _solid.Add(new Box(from.X - half, from.X + half, -DeckThickness, 0f, from.Z, from.Z + island.m[1] - island.m[0]));
            }

            _basinY = -course.Data(AreaId.Zone1).basinDepth;
            _basinFrom = course.ToWorld(AreaId.Zone1, 0f, 0f).Z;
            _basinTo = course.ToWorld(AreaId.Plaza1, 0f, 0f).Z;
            _yardHalf = course.Data(AreaId.Zone2).width * 0.5f;
            _yardFrom = course.ToWorld(AreaId.Zone2, 0f, 0f).Z;
            ReadFog();
        }

        /// <summary>Gives how far one can look from an area before the fog has nearly swallowed everything.</summary>
        /// <param name="area">Area Tavi is in; its light has the fog.</param>
        /// <returns>Metres.</returns>
        public double ReachOf(AreaId area)
        {
            return _reach[(int)area];
        }

        /// <summary>Tells whether any part of a body is in the picture.</summary>
        /// <param name="camera">Pose of the camera.</param>
        /// <param name="feet">World point under the body.</param>
        /// <param name="height">Height of the body in metres.</param>
        /// <returns>True when the player could see it.</returns>
        public bool Sees(in CameraPose camera, V3 feet, float height)
        {
            double fromX = feet.X - camera.At.X;
            double fromZ = feet.Z - camera.At.Z;
            double distance = Math.Sqrt(fromX * fromX + fromZ * fromZ);
            if (distance < DrawnFrom || distance > ReachOf(_course.AreaAt(camera.LookAt.Z)))
            {
                return false;
            }

            if (feet.Z > _basinFrom && feet.Z < _basinTo && feet.Y + height <= _basinY)
            {
                return false;
            }

            if (Math.Abs(feet.X) > _yardHalf && feet.Z > _yardFrom && feet.Y + height <= SnowField)
            {
                return false;
            }

            // The body is a board that faces the camera.
            double sideX = fromZ / distance * BodyHalf;
            double sideZ = -fromX / distance * BodyHalf;
            for (int i = -1; i <= 1; i++)
            {
                for (int k = 0; k <= 2; k++)
                {
                    double x = feet.X + sideX * i;
                    double y = feet.Y + Lowest + (height - Lowest) * k * 0.5;
                    double z = feet.Z + sideZ * i;
                    if (InFrame(camera, x, y, z) && !Hidden(camera.At, x, y, z))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        /// <summary>
        /// Tells whether the player is not alone because of this body: chest and head are in the picture, nothing stands before them, no
        /// part of the interface lies over them, the body is no longer fading in near the camera, and it is at least 24 pixels high on a
        /// screen of 1080. The play mode test of the crew counts the same way.
        /// </summary>
        /// <param name="camera">Pose of the camera.</param>
        /// <param name="feet">World point under the body.</param>
        /// <returns>True when it is company.</returns>
        public bool SeesWell(in CameraPose camera, V3 feet)
        {
            double yaw = camera.Yaw * Math.PI / 180.0;
            double fromX = feet.X - camera.At.X;
            double fromZ = feet.Z - camera.At.Z;
            double depth = fromX * Math.Sin(yaw) + fromZ * Math.Cos(yaw);
            double pixels = CompanyHeight * 540.0 / (Math.Tan(camera.FieldOfView * 0.5 * Math.PI / 180.0) * Math.Max(0.1, depth));
            return pixels >= CompanyPixels && fromX * fromX + fromZ * fromZ >= SolidFrom * SolidFrom
                && InFrame(camera, feet.X, feet.Y + Chest, feet.Z, out double chestX, out double chestY) && !UnderHud(chestX, chestY)
                && InFrame(camera, feet.X, feet.Y + Head, feet.Z, out double headX, out double headY) && !UnderHud(headX, headY)
                && !Hidden(camera.At, feet.X, feet.Y + Chest, feet.Z);
        }

        // The Speedo, the plate at the top, the Medals, the pause button, the stick and JUMP on a picture of 2400 x 1080.
        private static bool UnderHud(double x, double y)
        {
            foreach (double[] part in Hud)
            {
                if (x >= part[0] && x <= part[2] && y >= part[1] && y <= part[3])
                {
                    return true;
                }
            }

            return false;
        }

        private static bool InFrame(in CameraPose camera, double x, double y, double z)
        {
            return InFrame(camera, x, y, z, out _, out _);
        }

        // Also gives the point in pixels from the top left, on a picture of 2400 x 1080.
        private static bool InFrame(in CameraPose camera, double x, double y, double z, out double pixelX, out double pixelY)
        {
            double yaw = camera.Yaw * Math.PI / 180.0;
            double pitch = camera.Pitch * Math.PI / 180.0;
            double dx = x - camera.At.X;
            double dy = y - camera.At.Y;
            double dz = z - camera.At.Z;
            double level = dx * Math.Sin(yaw) + dz * Math.Cos(yaw);
            double right = dx * Math.Cos(yaw) - dz * Math.Sin(yaw);
            double ahead = level * Math.Cos(pitch) - dy * Math.Sin(pitch);
            double up = level * Math.Sin(pitch) + dy * Math.Cos(pitch);
            double tangent = Math.Tan(camera.FieldOfView * 0.5 * Math.PI / 180.0);
            pixelX = HalfHeight * (Aspect + right / Math.Max(0.01, ahead * tangent));
            pixelY = HalfHeight * (1.0 - up / Math.Max(0.01, ahead * tangent));
            return ahead > 0.0 && Math.Abs(up) <= ahead * tangent && Math.Abs(right) <= ahead * tangent * Aspect;
        }

        private bool Hidden(V3 eye, double x, double y, double z)
        {
            foreach (Box box in _solid)
            {
                if (box.Cuts(eye, x, y, z))
                {
                    return true;
                }
            }

            return false;
        }

        private void AddPosts(float x, float z, float opening, float post, float height)
        {
            float inner = opening * 0.5f;
            _solid.Add(new Box(x + inner, x + inner + post, 0f, height, z - post * 0.5f, z + post * 0.5f));
            _solid.Add(new Box(x - inner - post, x - inner, 0f, height, z - post * 0.5f, z + post * 0.5f));
        }

        private void AddFences(AreaData yard)
        {
            float half = yard.width * 0.5f;
            float thick = yard.fence.thickness * 0.5f;
            foreach (BoxData box in yard.boxes)
            {
                if (yard.closedAt > 0f && box.fence >= yard.closedAt)
                {
                    continue;
                }

                float z = _course.ToWorld(AreaId.Zone2, box.fence, 0f).Z;
                _solid.Add(new Box(-half, -box.mouth[1], 0f, yard.fence.height, z - thick, z + thick));
                _solid.Add(new Box(-box.mouth[0], half, 0f, yard.fence.height, z - thick, z + thick));
            }
        }

        // The linear fog of the lights. A plaza keeps the light of the zone before it.
        private void ReadFog()
        {
            string text = File.ReadAllText(Path.Combine(AreaReader.DataFolder(), PaletteFile));
            double last = 0.0;
            for (int i = 0; i < _reach.Length; i++)
            {
                AreaData area = _course.Data((AreaId)i);
                Match light = Regex.Match(text, "\\{[^{}]*\"id\"\\s*:\\s*\"" + (area != null ? area.id : "none") + "\"[^{}]*\"fogFrom\"\\s*:\\s*([0-9.]+)[^{}]*\"fogTo\"\\s*:\\s*([0-9.]+)");
                if (light.Success)
                {
                    double from = double.Parse(light.Groups[1].Value, CultureInfo.InvariantCulture);
                    double to = double.Parse(light.Groups[2].Value, CultureInfo.InvariantCulture);
                    last = from + (to - from) * FogHides;
                }

                _reach[i] = last;
            }

            if (_reach[0] <= 0.0 || _reach[(int)AreaId.Zone1] == _reach[0])
            {
                throw new FormatException(PaletteFile + ": the fog of the hall or of zone 1 was not found");
            }
        }

        private readonly struct Box
        {
            private readonly double _x0, _x1, _y0, _y1, _z0, _z1;

            public Box(double x0, double x1, double y0, double y1, double z0, double z1)
            {
                _x0 = x0;
                _x1 = x1;
                _y0 = y0;
                _y1 = y1;
                _z0 = z0;
                _z1 = z1;
            }

            // Whether the line of sight to a point goes through the box.
            public bool Cuts(V3 eye, double x, double y, double z)
            {
                double from = 0.0;
                double to = 1.0;
                return Clip(eye.X, x - eye.X, _x0, _x1, ref from, ref to) && Clip(eye.Y, y - eye.Y, _y0, _y1, ref from, ref to)
                    && Clip(eye.Z, z - eye.Z, _z0, _z1, ref from, ref to);
            }

            private static bool Clip(double start, double way, double low, double high, ref double from, ref double to)
            {
                if (Math.Abs(way) < 1e-9)
                {
                    return start >= low && start <= high;
                }

                double one = (low - start) / way;
                double two = (high - start) / way;
                from = Math.Max(from, Math.Min(one, two));
                to = Math.Min(to, Math.Max(one, two));
                return from <= to;
            }
        }
    }
}
