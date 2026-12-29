using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Tells where the road lies in the snow and where it hangs in the air. Zones 4, 7 and 8 hang as a whole, with their walled places
    /// too; zone 9 hangs at its fourth beat only. Beside zone 4 stands a mountain; below every other hanging road there is nothing.
    /// </summary>
    internal static class Footing
    {
        /// <summary>Asks whether a hanging area runs along a mountain: snow on its hill side, below it and on its sky side only air.</summary>
        /// <param name="area">The area.</param>
        /// <returns>True for zone 4.</returns>
        public static bool HasMountain(AreaId area)
        {
            return area == AreaId.Zone4;
        }

        /// <summary>Asks whether a place of the road hangs in the air.</summary>
        /// <param name="space">Where the areas lie.</param>
        /// <param name="area">A built area.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>
        /// True in a zone with more than one open part, on the only open part of a zone, and on a plaza between two zones that hang there.
        /// </returns>
        public static bool Hangs(AreaSpace space, AreaId area, float m)
        {
            AreaData data = space.Data(area);
            if (AreaParts.Has(data))
            {
                return Hangs(data, m);
            }

            if (!Road.IsPlaza(area))
            {
                return false;
            }

            AreaData before = space.Data(area - 1);
            AreaData behind = space.Data(area + 1);
            return AreaParts.Has(before) && AreaParts.Has(behind) && Hangs(before, before.length) && Hangs(behind, 0f);
        }

        /// <summary>Asks whether a place of a zone of parts hangs in the air.</summary>
        /// <param name="zone">File of the zone.</param>
        /// <param name="m">Metres along the road.</param>
        /// <returns>True there.</returns>
        public static bool Hangs(AreaData zone, float m)
        {
            int open = 0;
            foreach (PartData part in zone.parts)
            {
                open += part.open ? 1 : 0;
            }

            return open > 1 || (open == 1 && AreaParts.RowAt(zone, m).Part.open);
        }
    }
}
