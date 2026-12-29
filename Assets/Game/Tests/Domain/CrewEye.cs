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
        private readonly List<V3> _roofs = new List<V3>();
        private readonly double _rise;
        private readonly double _slant;
        private readonly float _yardHalf;
        private readonly float _yardFrom;
        private readonly AreaData _town;
        private readonly AreaData _last;
        private readonly float _townY;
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
            AddPosts(new V3(gate.at[0], 0f, gate.at[1]), gate.opening, gate.post, gate.header);
            foreach (AreaId plaza in new[] { AreaId.Plaza1, AreaId.Plaza2, AreaId.Plaza3, AreaId.Plaza4, AreaId.Plaza5, AreaId.Plaza6, AreaId.Plaza7, AreaId.Plaza8 })
            {
                if (course.Data(plaza) == null || course.Data(plaza + 1) == null)
                {
                    continue;
                }

                GoData go = course.Data(plaza).go;
                AddPosts(course.ToWorld(plaza, go.lineM, go.u), go.opening, gate.post, go.header);
            }

            AddHuts(AreaId.Zone4);
            AddHuts(AreaId.Zone7);
            AddHuts(AreaId.Zone8);
            AddFences(course.Data(AreaId.Zone2));
            AreaData hill = course.Data(AreaId.Zone3);
            _rise = Math.Tan(hill.ramp.degrees * Math.PI / 180.0);
            _slant = Math.Cos(hill.ramp.degrees * Math.PI / 180.0);
            foreach (ShelterData shelter in hill.shelters)
            {
                _roofs.Add(course.ToWorld(AreaId.Zone3, shelter.m, hill.lanes.firstU - (shelter.lane - 1) * hill.lanes.width));
            }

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
            _town = course.Data(AreaId.Zone6);
            _last = course.Data(AreaId.Zone9);
            _townY = _town == null ? 0f : course.ToWorld(AreaId.Zone6, 0f, 0f).Y;
            ReadFog();
        }

        /// <summary>Gets or sets the presses whose heads stand in the way too; null without them.</summary>
        public PressClock Presses { get; set; }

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

            // Under the floor of Belt Town, in a hatch, and under the one of the last zone.
            if (_town != null && Math.Abs(feet.X) < _town.width * 0.5f && feet.Z > _town.originZ && feet.Z < _town.originZ + _town.length && feet.Y + height <= _townY)
            {
                return false;
            }

            if (_last != null && Math.Abs(feet.X) < _last.width * 0.5f && feet.Z > _last.originZ && feet.Z < _last.originZ + _last.length && feet.Y + height <= _course.RoadY(feet.Z))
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
            if (Presses != null && BehindHeads(eye, x, y, z))
            {
                return true;
            }

            foreach (Box box in _solid)
            {
                if (box.Cuts(eye, x, y, z))
                {
                    return true;
                }
            }

            foreach (V3 roof in _roofs)
            {
                if (BehindShelter(roof, eye, x, y, z))
                {
                    return true;
                }
            }

            return false;
        }

        // The heads as s_press.py makes them: for each pair two bodies of 11.2 x 9.75 x 2.7 m on pads of 10.8 x 9.3 x 0.5 m, at the height of this
        // step. One can see over a head that is down, under one that is up, and beside both along the walls.
        private bool BehindHeads(V3 eye, double x, double y, double z)
        {
            const float Deep = 10f, BodyDeep = 9.75f, PadDeep = 9.3f, BodyHalfX = 5.6f, PadHalfX = 5.4f, BodyFrom = 0.25f, BodyTo = 2.95f, PadTo = 0.5f;
            AreaId zone = Road.Zone(Presses.Zone);
            PressData press = _course.Data(zone).press;
            for (int head = 0; head < press.count * press.heads; head++)
            {
                int pair = head / press.heads;
                V3 floor = _course.ToWorld(zone, PressClock.StartOf(press, pair) + (Deep * ((head % press.heads) + 0.5f)), 0f);
                float low = floor.Y + Presses.PhaseOf(pair).Height;
                var body = new Box(floor.X - BodyHalfX, floor.X + BodyHalfX, low + BodyFrom, low + BodyTo, floor.Z - (BodyDeep * 0.5f), floor.Z + (BodyDeep * 0.5f));
                var pad = new Box(floor.X - PadHalfX, floor.X + PadHalfX, low, low + PadTo, floor.Z - (PadDeep * 0.5f), floor.Z + (PadDeep * 0.5f));
                if (body.Cuts(eye, x, y, z) || pad.Cuts(eye, x, y, z))
                {
                    return true;
                }
            }

            return false;
        }

        // The shelters of the hill as sr_hill_props.py makes them: a roof 0.3 m thick from 3.2 m at the open end to 0.65 m at the low one, two
        // walls of 0.34 m under it, and a low back. It walks along the line of sight in steps of 5 cm and asks each point.
        private bool BehindShelter(V3 mouth, V3 eye, double x, double y, double z)
        {
            const double Around = 9.0, Step = 0.05;
            double way = Math.Sqrt((x - eye.X) * (x - eye.X) + (y - eye.Y) * (y - eye.Y) + (z - eye.Z) * (z - eye.Z));
            for (double gone = 0.0; gone < way; gone += Step)
            {
                double share = gone / way;
                double pz = eye.Z + (z - eye.Z) * share - mouth.Z;
                if (Math.Abs(pz) > Around)
                {
                    gone += Math.Abs(pz) - Around;
                    continue;
                }

                double across = Math.Abs(eye.X + (x - eye.X) * share - mouth.X);
                double over = eye.Y + (y - eye.Y) * share - mouth.Y - pz * _rise;
                double high = over * _slant;
                double up = pz / _slant + over * _slant * _rise;
                if (across > 2.74 || up < 0.0 || up > 6.4 || high < 0.0)
                {
                    continue;
                }

                double top = up > 6.0 ? 0.65 : 3.2 - 2.55 * up / 6.0;
                bool roof = high <= top && high >= top - 0.3 && up <= 6.0;
                bool wall = across >= 2.33 && across <= 2.67 && high < top;
                bool back = up >= 6.0 && high <= top;
                if (roof || wall || back)
                {
                    return true;
                }
            }

            return false;
        }

        private void AddPosts(V3 line, float opening, float post, float height)
        {
            float inner = opening * 0.5f;
            _solid.Add(new Box(line.X + inner, line.X + inner + post, line.Y, line.Y + height, line.Z - post * 0.5f, line.Z + post * 0.5f));
            _solid.Add(new Box(line.X - inner - post, line.X - inner, line.Y, line.Y + height, line.Z - post * 0.5f, line.Z + post * 0.5f));
        }

        // The snow huts of a zone, a little smaller than they are: three walls and a roof. The side towards the road is all doorway.
        private void AddHuts(AreaId zone)
        {
            const float Half = 0.8f, Wall = 0.1f, High = 2f;
            HutData[] huts = _course.Data(zone)?.huts;
            for (int i = 0; huts != null && i < huts.Length; i++)
            {
                V3 floor = _course.ToWorld(zone, huts[i].m, huts[i].u);
                float back = floor.X + (Math.Sign(floor.X) * Half);
                _solid.Add(new Box(floor.X - Half, floor.X + Half, floor.Y, floor.Y + High, floor.Z - Half, floor.Z - Half + Wall));
                _solid.Add(new Box(floor.X - Half, floor.X + Half, floor.Y, floor.Y + High, floor.Z + Half - Wall, floor.Z + Half));
                _solid.Add(new Box(back - Wall, back + Wall, floor.Y, floor.Y + High, floor.Z - Half, floor.Z + Half));
                _solid.Add(new Box(floor.X - Half, floor.X + Half, floor.Y + High - Wall, floor.Y + High, floor.Z - Half, floor.Z + Half));
            }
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
