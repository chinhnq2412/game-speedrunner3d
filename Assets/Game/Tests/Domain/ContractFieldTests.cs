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
                              "klonk ramp lanes shelters tyres gantriesM crew light")]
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
            Assert.That(string.Join(" ", Enum.GetNames(typeof(AreaId))), Is.EqualTo("Hall Zone1 Plaza1 Zone2 Plaza2 Zone3 Plaza3"));
        }

        /// <summary>A new save starts with the first pair of sneakers, the full crew and three empty records.</summary>
        [Test]
        public void NewProgressHasTheAgreedDefaults()
        {
            var progress = new ProgressData();
            Assert.That(progress.sneakers, Is.EqualTo(1));
            Assert.That(progress.crew, Is.EqualTo(2));
            Assert.That(progress.zones.Length, Is.EqualTo(3));
            Assert.That(progress.language, Is.EqualTo("en"));
        }
    }
}
