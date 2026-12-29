using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The real data files of the floor, read once for all tests. No engine.</summary>
    internal static class TestFloor
    {
        private static KeyMap _map;
        private static KeyMap _wholeMap;
        private static FloorPlan _plan;
        private static FloorPlan _wholePlan;
        private static KeycapsData _caps;
        private static PaletteData _palette;

        /// <summary>Ids of the key files of the road that ends at plaza 3.</summary>
        public static readonly string[] Ids = { "hall", "zone1", "plaza", "zone2", "zone3" };

        /// <summary>The zones that are made of parts.</summary>
        public static readonly AreaId[] PartZones = { AreaId.Zone4, AreaId.Zone5, AreaId.Zone6, AreaId.Zone7, AreaId.Zone8, AreaId.Zone9 };

        /// <summary>All keys of the road that ends at plaza 3.</summary>
        public static KeyMap Map
        {
            get
            {
                return _map = _map ?? MapOf(AreaReader.FirstAreas());
            }
        }

        /// <summary>All keys of the road of all twelve files with every Go gate open.</summary>
        public static KeyMap WholeMap
        {
            get
            {
                return _wholeMap = _wholeMap ?? new KeyMap(new AreaSpace(WholeAreas()), WholeKeys());
            }
        }

        /// <summary>All keys of a road with its own area files, hall to zone 3.</summary>
        /// <param name="areas">The areas.</param>
        /// <returns>A new map.</returns>
        public static KeyMap MapOf(IReadOnlyList<AreaData> areas)
        {
            var keys = new List<KeyData>();
            foreach (string id in Ids)
            {
                keys.Add(AreaReader.Keys(id));
            }

            return new KeyMap(new AreaSpace(areas), keys);
        }

        /// <summary>All twelve area files with every Go gate open.</summary>
        /// <returns>New objects each time, so a test may change them.</returns>
        public static List<AreaData> WholeAreas()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(a => a.id == "plaza").go.shutFrom = 0;
            return areas;
        }

        /// <summary>The key files of all eleven areas.</summary>
        /// <returns>New objects each time, so a test may change them.</returns>
        public static List<KeyData> WholeKeys()
        {
            var keys = new List<KeyData>();
            foreach (string id in AreaReader.Ids)
            {
                keys.Add(AreaReader.Keys(id));
            }

            return keys;
        }

        /// <summary>Cap shapes.</summary>
        public static KeycapsData Caps => _caps = _caps ?? AreaReader.ReadFile<KeycapsData>("Art/keycaps.json");

        /// <summary>Colours.</summary>
        public static PaletteData Palette => _palette = _palette ?? AreaReader.ReadFile<PaletteData>("Art/sr-palette.json");

        /// <summary>Chunks of the road that ends at plaza 3.</summary>
        public static FloorPlan Plan => _plan = _plan ?? new FloorPlan(Map, Caps, Palette);

        /// <summary>Chunks of the road of all eleven files.</summary>
        public static FloorPlan WholePlan => _wholePlan = _wholePlan ?? new FloorPlan(WholeMap, Caps, Palette);

        /// <summary>New object each time, so a test may change it.</summary>
        /// <returns>Numbers of the snow.</returns>
        public static SnowTiersData Snow()
        {
            return AreaReader.ReadFile<SnowTiersData>("Art/snow-tiers.json");
        }
    }
}
