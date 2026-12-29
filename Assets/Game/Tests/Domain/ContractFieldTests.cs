using System;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.Contracts;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>Holds the names of the wire classes: a renamed field would be read as empty without any error.</summary>
    public sealed class ContractFieldTests
    {
        /// <summary>The fields of a wire class are exactly the names the JSON files use.</summary>
        /// <param name="type">Class in SpeedRunner.Contracts.</param>
        /// <param name="names">All field names, separated by blanks.</param>
        [TestCase("KeyData", "schema area seed count m u halfM halfU bend turn tiltM tiltU lift kind glyph")]
        [TestCase("AreaData", "schema id palette rows keyFactor originZ length width basinDepth returnTime threshold firstRowM bayRadius backBarrierM closedAt " +
                              "deck alcoves spawns bays stands props blockers gate keys islands bank go chevronRows chevronU practice leaveOut boxes fence " +
                              "klonk ramp lanes shelters tyres gantriesM wind huts press belts fade swing crew light parts bends climb " +
                              "beacons chase steps")]
        [TestCase("PressData", "open shake drop down lag from every length count heads shutter")]
        [TestCase("BeltData", "forward back period warn slot roller blocks")]
        [TestCase("BeltBlockData", "m length order")]
        [TestCase("FadeData", "wait speed touched back sections")]
        [TestCase("FadeSectionData", "from to")]
        [TestCase("SwingData", "period arm pivot degrees length thick half first lag warn groups")]
        [TestCase("SwingGroupData", "from to bolsters")]
        [TestCase("WindData", "speed gust calm spin first from every length push railed")]
        [TestCase("BeaconData", "m back bars")]
        [TestCase("ChaseData", "from behind speed stride throws flight ring glove arc")]
        [TestCase("StepsData", "m depth rise count")]
        [TestCase("HutData", "m u")]
        [TestCase("PartData", "m width rows lanes seam open palette")]
        [TestCase("ProfileData", "m value")]
        [TestCase("IslandData", "id m tall returnKey earlyReturn u width rows landing takeoff hook")]
        [TestCase("GoData", "lineM u opening header barM barU shutFrom")]
        [TestCase("KlonkData", "demoLock demoLand demoFree walk walkSpeed follow lockTime stuck springBack ring bootRadius clampU height keepFromArch ringFromArch")]
        [TestCase("TyreData", "diameter width speed period spacing spawnM firstSpawn grabM bandLength startM loop")]
        [TestCase("LightData", "height turn sun fill sky")]
        public void WireClassHasTheAgreedFields(string type, string names)
        {
            Type wire = typeof(AreaData).Assembly.GetType("SpeedRunner.Contracts." + type, true);
            string[] found = wire.GetFields(BindingFlags.Public | BindingFlags.Instance).Select(field => field.Name).OrderBy(name => name, StringComparer.Ordinal).ToArray();
            string[] expected = names.Split(' ').OrderBy(name => name, StringComparer.Ordinal).ToArray();
            Assert.That(string.Join(" ", found), Is.EqualTo(string.Join(" ", expected)));
        }

        /// <summary>The areas keep the order of the road, because saved and packed values use their numbers.</summary>
        [Test]
        public void AreasAreInTheOrderOfTheRoad()
        {
            const string all = "Hall Zone1 Plaza1 Zone2 Plaza2 Zone3 Plaza3 Zone4 Plaza4 Zone5 Plaza5 Zone6 Plaza6 Zone7 Plaza7 Zone8 Plaza8 Zone9 Crown";
            Assert.That(string.Join(" ", Enum.GetNames(typeof(AreaId))), Is.EqualTo(all));
            Assert.That(Road.AreaCount, Is.EqualTo(all.Split(' ').Length));
        }

        /// <summary>The numbers of the road and the names of the areas belong together.</summary>
        [Test]
        public void TheRoadIsCountedInZones()
        {
            foreach (AreaId area in (AreaId[])Enum.GetValues(typeof(AreaId)))
            {
                string name = area.ToString();
                Assert.That(Road.IsZone(area), Is.EqualTo(name.StartsWith("Zone", StringComparison.Ordinal)), name);
                Assert.That(Road.IsPlaza(area), Is.EqualTo(name.StartsWith("Plaza", StringComparison.Ordinal)), name);
                int number = area == AreaId.Hall ? 0 : area == AreaId.Crown ? 9 : name[name.Length - 1] - '0';
                Assert.That(Road.NumberOf(area), Is.EqualTo(number), name);
                Assert.That(Road.IsZone(area) ? Road.Zone(number) : Road.Behind(number), Is.EqualTo(area), name);
            }
        }

        /// <summary>A new save starts with the first pair of sneakers, the full crew and nine empty records.</summary>
        [Test]
        public void NewProgressHasTheAgreedDefaults()
        {
            var progress = new ProgressData();
            Assert.That(progress.sneakers, Is.EqualTo(1));
            Assert.That(progress.crew, Is.EqualTo(2));
            Assert.That(progress.zones.Length, Is.EqualTo(Road.ZoneCount));
            Assert.That(progress.zones, Has.None.Null);
            Assert.That(progress.language, Is.EqualTo("en"));
        }
    }
}
