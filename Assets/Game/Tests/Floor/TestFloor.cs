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
        private static FloorPlan _plan;
        private static KeycapsData _caps;
        private static PaletteData _palette;

        /// <summary>Ids of the key files.</summary>
        public static readonly string[] Ids = { "hall", "zone1", "plaza", "zone2", "zone3" };

        /// <summary>All keys of the road.</summary>
        public static KeyMap Map
        {
            get
            {
                return _map = _map ?? MapOf(AreaReader.AllAreas());
            }
        }

        /// <summary>All keys of a road with its own area files.</summary>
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

        /// <summary>Cap shapes.</summary>
        public static KeycapsData Caps => _caps = _caps ?? AreaReader.ReadFile<KeycapsData>("Art/keycaps.json");

        /// <summary>Colours.</summary>
        public static PaletteData Palette => _palette = _palette ?? AreaReader.ReadFile<PaletteData>("Art/sr-palette.json");

        /// <summary>Chunks of the whole road.</summary>
        public static FloorPlan Plan => _plan = _plan ?? new FloorPlan(Map, Caps, Palette);

        /// <summary>New object each time, so a test may change it.</summary>
        /// <returns>Numbers of the snow.</returns>
        public static SnowTiersData Snow()
        {
            return AreaReader.ReadFile<SnowTiersData>("Art/snow-tiers.json");
        }
    }
}
