using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Makes the clocks of a zone from what its file says: one for each kind of danger with content. A block that the reader of the game has
    /// filled with nothing makes none. Klonk in his yard is not among them.
    /// </summary>
    public static class DangerClocks
    {
        /// <summary>Makes the clocks of a zone.</summary>
        /// <param name="course">The course.</param>
        /// <param name="zone">Number of the zone.</param>
        /// <returns>Its clocks in the order in which Tavi meets the dangers; none when the course has no such zone.</returns>
        public static List<DangerClock> OfZone(CourseMap course, int zone)
        {
            var clocks = new List<DangerClock>();
            AreaData data = course.Data(Road.Zone(zone));
            if (data == null)
            {
                return clocks;
            }

            Add(clocks, data.tyres?.loop != null && data.tyres.loop.Length > 0 ? new TyreClock(data, course) : null);
            Add(clocks, data.wind?.push != null && data.wind.push.Length > 0 ? new WindClock(data, course) : null);
            Add(clocks, data.press != null && data.press.count > 0 ? new PressClock(data, course) : null);
            Add(clocks, data.belts?.blocks != null && data.belts.blocks.Length > 0 ? new BeltClock(data, course) : null);
            Add(clocks, data.fade?.sections != null && data.fade.sections.Length > 0 ? new FadeClock(data, course) : null);
            Add(clocks, data.swing?.groups != null && data.swing.groups.Length > 0 ? new SwingClock(data, course) : null);
            Add(clocks, data.chase != null && data.chase.speed > 0f ? new ChaseClock(data, course) : null);
            return clocks;
        }

        private static void Add(List<DangerClock> clocks, DangerClock clock)
        {
            if (clock != null)
            {
                clocks.Add(clock);
            }
        }
    }
}
