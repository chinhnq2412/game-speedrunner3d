using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The stretches of zones 4 to 9 on which the crew runs in file, because nobody can let anybody pass there: the open decks under 7 m
    /// with the way onto the first of them, and the bends of the chase, where Tavi's strip sweeps over the whole road. Between them lie the
    /// places to wait: pockets, rests, the island and the plazas. It also knows the line to run on. Everything is in world Z.
    /// </summary>
    internal sealed class CrewFiles
    {
        /// <summary>First zone with such stretches.</summary>
        public const int FirstZone = 4;

        // On the plaza before a narrow deck: where the file begins, where the block beside the deck begins, and the line between the two
        // in the middle of what the Go gate and the deck have in common.
        private const float PlazaFrom = 14f, PlazaNeck = 20.5f, EntranceU = -1f;

        // Behind the way in there is room again. A shorter place than this between two files is none to wait at.
        private const float EntranceTo = 3f, LeastRoom = 7f;

        // Who comes off a deck needs so many metres behind Tavi to get to the side.
        private const float ExitRoom = 6f;

        // Beside a hole the ground is 2.9 m wide, and its middle lies 0.8 to 1.2 m beside that of the road. The line stays a little nearer to
        // the hole, because who turns round behind it swings outwards. It goes over on the metres before the hole and comes back behind it,
        // the same way for one who runs back before Tavi.
        private const float BesideHole = 0.75f, RoundHole = 9f;

        private readonly CourseMap _map;
        private readonly List<Stretch> _files = new List<Stretch>();
        private readonly List<Hole> _holes = new List<Hole>();

        // Where the wind columns between railings end. They are no stretch, but nobody waits in one.
        private readonly List<float> _windEnds = new List<float>();

        /// <summary>Finds the stretches of a course.</summary>
        /// <param name="map">The course.</param>
        public CrewFiles(CourseMap map)
        {
            _map = map;
            for (int zone = FirstZone; zone <= Road.ZoneCount && map.Data(Road.Zone(zone)) != null; zone++)
            {
                AddZone(zone);
            }
        }

        /// <summary>Tells whether a road at a plaza or in a zone is narrow where it begins.</summary>
        /// <param name="map">The course.</param>
        /// <param name="zone">The zone.</param>
        /// <returns>True when the zone is on this course and less than 7 m wide at its start.</returns>
        public static bool BeginsNarrow(CourseMap map, AreaId zone)
        {
            return (int)zone >= (int)Road.Zone(FirstZone) && map.TryWidth(zone, 0f, out _, out float half) && half * 2f < CrewSight.NarrowRoad;
        }

        /// <summary>Gives the stretch that holds a place, or the next one behind it.</summary>
        /// <param name="z">World Z.</param>
        /// <param name="room">World Z at which the place to wait before it begins.</param>
        /// <returns>The stretch; one that begins at the end of the world when none is left.</returns>
        public Stretch At(float z, out float room)
        {
            room = float.MinValue;
            foreach (Stretch file in _files)
            {
                if (z < file.To)
                {
                    foreach (float end in _windEnds)
                    {
                        room = end <= file.From && end > room ? end : room;
                    }

                    return file;
                }

                room = file.To;
            }

            return new Stretch(float.MaxValue, float.MaxValue, float.MaxValue);
        }

        /// <summary>
        /// Tells whether one who comes behind Tavi finds room beside him: he is on a plaza, on a rest or on the island, and some metres
        /// away from the end of the deck he came from.
        /// </summary>
        /// <param name="tavi">Tavi.</param>
        /// <returns>True when the road is wide where he is and on the metres before it.</returns>
        public bool HasRoom(in RunnerState tavi)
        {
            return IsWide(tavi.Feet.Z) && IsWide(tavi.Feet.Z - ExitRoom);
        }

        /// <summary>Gives the line on which the crew runs in file: the middle of the road, beside the holes, and through a gate onto its deck.</summary>
        /// <param name="z">World Z.</param>
        /// <returns>u of the line.</returns>
        public float LineU(float z)
        {
            AreaId area = _map.AreaAt(z);
            if (Road.IsPlaza(area))
            {
                return EntranceU;
            }

            _map.ToRoad(area, 0f, z, out float m, out _);
            float u = _map.CentreU(area, m);
            if (m < EntranceTo && BeginsNarrow(_map, area))
            {
                u += (EntranceU - u) * (1f - (m / EntranceTo));
            }

            foreach (Hole hole in _holes)
            {
                if (z > hole.From - RoundHole && z < hole.To + RoundHole)
                {
                    float away = System.Math.Max(0f, System.Math.Max(hole.From - z, z - hole.To)) / RoundHole;
                    return u + (hole.Side * BesideHole * System.Math.Min(1f, 2f * (1f - away)));
                }
            }

            return u;
        }

        private bool IsWide(float z)
        {
            AreaId area = _map.AreaAt(z);
            _map.ToRoad(area, 0f, z, out float m, out _);
            return _map.TryWidth(area, m, out _, out float half) && half * 2f >= CrewSight.NarrowRoad;
        }

        private void AddZone(int zone)
        {
            AreaId area = Road.Zone(zone);
            AreaData data = _map.Data(area);
            if (BeginsNarrow(_map, area))
            {
                AreaId plaza = Road.Behind(zone - 1);
                Add(ZOf(plaza, PlazaFrom), ZOf(plaza, PlazaNeck), ZOf(area, EntranceTo));
            }

            for (int i = 0; zone == FirstZone && data.wind != null && i < data.wind.railed; i++)
            {
                _windEnds.Add(ZOf(area, WindClock.StartOf(data.wind, i) + data.wind.length));
            }

            foreach (PartData part in data.parts)
            {
                float end = System.Math.Min(part.m[1], _map.LengthOf(area));
                if (part.open && part.width < CrewSight.NarrowRoad)
                {
                    Add(ZOf(area, part.m[0]), ZOf(area, part.m[0]), ZOf(area, end));
                }
                else
                {
                    AddBends(area, data.bends, part.m[0], end);
                }

                for (int row = 0; row < part.rows.Length; row++)
                {
                    if (part.rows[row] == 'p' || part.rows[row] == 'q')
                    {
                        float m = part.m[0] + (row * PartDeck.RowDepth);
                        AddHole(ZOf(area, m), ZOf(area, m + PartDeck.RowDepth), part.rows[row] == 'q' ? 1 : -1);
                    }
                }
            }
        }

        // Every piece of the centre line that goes sideways, inside a wide part.
        private void AddBends(AreaId area, ProfileData bends, float from, float to)
        {
            for (int i = 0; RoadLine.Exists(bends) && i + 1 < bends.m.Length; i++)
            {
                float first = System.Math.Max(from, bends.m[i]);
                float last = System.Math.Min(to, bends.m[i + 1]);
                if (bends.value[i] != bends.value[i + 1] && last > first)
                {
                    Add(ZOf(area, first), ZOf(area, first), ZOf(area, last));
                }
            }
        }

        private void Add(float from, float neck, float to)
        {
            int last = _files.Count - 1;
            if (last >= 0 && from - _files[last].To < LeastRoom)
            {
                _files[last] = new Stretch(_files[last].From, _files[last].Neck, System.Math.Max(to, _files[last].To));
                return;
            }

            _files.Add(new Stretch(from, neck, to));
        }

        private void AddHole(float from, float to, int side)
        {
            int last = _holes.Count - 1;
            if (last >= 0 && _holes[last].Side == side && from - _holes[last].To < PartDeck.RowDepth * 0.5f)
            {
                _holes[last] = new Hole(_holes[last].From, to, side);
                return;
            }

            _holes.Add(new Hole(from, to, side));
        }

        private float ZOf(AreaId area, float m)
        {
            return _map.ToWorld(area, m, 0f).Z;
        }

        /// <summary>A stretch without room to pass.</summary>
        internal readonly struct Stretch
        {
            /// <summary>World Z of its beginning, of the place from which on there is no room beside its line, and of its end.</summary>
            public readonly float From, Neck, To;

            /// <summary>Creates a stretch.</summary>
            /// <param name="from">World Z of its beginning.</param>
            /// <param name="neck">World Z from which on there is no room beside the line.</param>
            /// <param name="to">World Z of its end.</param>
            public Stretch(float from, float neck, float to)
            {
                From = from;
                Neck = neck;
                To = to;
            }
        }

        // Rows without ground on one side. Side: 1 when the ground lies on the side with the greater u.
        private readonly struct Hole
        {
            public readonly float From, To;
            public readonly int Side;

            public Hole(float from, float to, int side)
            {
                From = from;
                To = to;
                Side = side;
            }
        }
    }
}
