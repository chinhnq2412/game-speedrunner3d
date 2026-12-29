using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// A hill down which tyres roll, with the rows as somebody reads them: zone 3 as a whole, or the first beat of a zone with others behind it.
    /// Whoever climbs reads the same data in both.
    /// </summary>
    internal sealed class HillBeat
    {
        private readonly bool _whole;

        private HillBeat(AreaData zone, int number)
        {
            Area = Road.Zone(number);
            _whole = zone.lanes != null && zone.lanes.count > 0;
            Data = _whole ? zone : BeatOf(zone);
            Rows = new HillRows(Data, Area, !_whole);
        }

        /// <summary>Gets the zone.</summary>
        public AreaId Area { get; }

        /// <summary>Gets the hill: the data of the zone, or a copy in which it ends behind the crest.</summary>
        public AreaData Data { get; }

        /// <summary>Gets the rows. Each owner of a hill reads them for itself.</summary>
        public HillRows Rows { get; }

        /// <summary>Gets whether other beats follow behind the crest.</summary>
        public bool GoesOn => !_whole;

        /// <summary>Finds the hills of a course.</summary>
        /// <param name="course">The course.</param>
        /// <returns>One for each zone by its number, null where no tyre rolls.</returns>
        public static HillBeat[] Of(CourseMap course)
        {
            var hills = new HillBeat[Road.ZoneCount + 1];
            for (int zone = 1; zone < hills.Length; zone++)
            {
                AreaData data = course.Data(Road.Zone(zone));
                hills[zone] = data?.tyres?.loop != null && data.tyres.loop.Length > 0 ? new HillBeat(data, zone) : null;
            }

            return hills;
        }

        /// <summary>Tells whether a place of its zone lies on the hill or on one of its two aprons.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>True there.</returns>
        public bool Holds(float m)
        {
            return _whole || m < Data.length;
        }

        private static AreaData BeatOf(AreaData zone)
        {
            PartData part = Array.Find(zone.parts, one => one.m[0] <= zone.ramp.from && one.m[1] >= zone.ramp.to);
            return new AreaData
            {
                id = zone.id,
                length = part.m[1],
                width = part.width,
                ramp = zone.ramp,
                lanes = HillShelter.LanesOf(zone),
                shelters = HillShelter.SheltersOf(zone),
                tyres = zone.tyres,
                crew = new CrewPlaceData { readM = zone.crew?.readM ?? Array.Empty<float>(), entryM = Array.Empty<float>() }
            };
        }
    }
}
