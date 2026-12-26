using NUnit.Framework;
using SpeedRunner.Contracts;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>Every area file is imported as text and can be read by JsonUtility. Needs the engine.</summary>
    public sealed class AreaFileTests
    {
        private const string Folder = "Assets/Game/Data/Areas/";

        /// <summary>The file names itself, has the schema and its main part.</summary>
        /// <param name="id">Name of the file and id inside it.</param>
        /// <param name="originZ">World Z where the area starts.</param>
        /// <param name="parts">Number of spawns, islands, plaza rows, boxes or shelters.</param>
        [TestCase("hall", 0f, 3)]
        [TestCase("zone1", 31f, 6)]
        [TestCase("plaza", 0f, 12)]
        [TestCase("zone2", 235f, 4)]
        [TestCase("zone3", 369f, 3)]
        public void AreaFileParses(string id, float originZ, int parts)
        {
            AreaData area = Read(id);
            Assert.That(area.schema, Is.EqualTo("speedrunner.area/1"));
            Assert.That(area.id, Is.EqualTo(id));
            Assert.That(area.originZ, Is.EqualTo(originZ));
            int found = id == "hall" ? area.spawns.Length
                : id == "zone1" ? area.islands.Length
                : id == "plaza" ? area.rows.Length
                : id == "zone2" ? area.boxes.Length
                : area.shelters.Length;
            Assert.That(found, Is.EqualTo(parts));
        }

        /// <summary>Numbers inside nested parts arrive, not only the first level.</summary>
        [Test]
        public void NestedNumbersArrive()
        {
            Assert.That(Read("hall").keys.loop.count, Is.EqualTo(64));
            Assert.That(Read("zone1").islands[4].tall[0], Is.EqualTo(2.5f));
            Assert.That(Read("zone2").klonk.stuck, Is.EqualTo(1.8f));
            Assert.That(Read("zone2").closedAt, Is.EqualTo(0f), "the yard is open to its arch");
            Assert.That(Read("plaza").go.shutFrom, Is.EqualTo(2), "the build ends at the second plaza");
            Assert.That(Read("zone3").tyres.loop.Length, Is.EqualTo(7));
        }

        private static AreaData Read(string id)
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + id + ".json");
            Assert.That(text, Is.Not.Null, "missing " + Folder + id + ".json");
            return JsonUtility.FromJson<AreaData>(text.text);
        }
    }
}
