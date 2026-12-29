using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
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
        /// <param name="parts">Number of spawns, islands, plaza rows, boxes or shelters; from zone 4 on of its parts.</param>
        [TestCase("hall", 0f, 3)]
        [TestCase("zone1", 31f, 6)]
        [TestCase("plaza", 0f, 12)]
        [TestCase("zone2", 235f, 4)]
        [TestCase("zone3", 369f, 3)]
        [TestCase("zone4", 546.533f, 17)]
        [TestCase("zone5", 750.533f, 1)]
        [TestCase("zone6", 974.533f, 8)]
        [TestCase("zone7", 1222.533f, 3)]
        [TestCase("zone8", 1526.533f, 13)]
        [TestCase("zone9", 1790.533f, 8)]
        [TestCase("crown", 2346.863f, 1)]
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
                : id == "zone3" ? area.shelters.Length
                : area.parts.Length;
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
            Assert.That(Read("plaza").go.shutFrom, Is.EqualTo(0), "every gate is open, and the road goes on to the Crown");
            Assert.That(Read("zone3").tyres.loop.Length, Is.EqualTo(7));
            Assert.That(Read("zone4").wind.push.Length, Is.EqualTo(10));
            Assert.That(Read("zone4").huts[1].m, Is.EqualTo(107f));
            Assert.That(Read("zone9").beacons.m, Is.EqualTo(new[] { 0f, 100f, 200f, 300f, 400f }));
            Assert.That(Read("zone9").chase.throws, Is.EqualTo(new[] { 440f, 490f, 525f }));
            Assert.That(Read("crown").steps.count, Is.EqualTo(3));
        }

        /// <summary>
        /// The walls of the alley follow from its open parts. The number of columns with a railing says the same once more, for the reader of the
        /// file, and must not say something else. Each hut stands beside a pocket.
        /// </summary>
        [Test]
        public void TheRailedColumnsAreTheClosedOnes()
        {
            AreaData alley = Read("zone4");
            for (int i = 0; i < alley.wind.push.Length; i++)
            {
                float middle = alley.wind.from + (i * alley.wind.every) + (0.5f * alley.wind.length);
                PartData part = Array.Find(alley.parts, piece => piece.m[0] <= middle && middle < piece.m[1]);
                Assert.That(part.open, Is.EqualTo(i >= alley.wind.railed), "column " + (i + 1));
            }

            foreach (HutData hut in alley.huts)
            {
                float along = (hut.m - alley.wind.from) % alley.wind.every;
                Assert.That(along, Is.InRange(alley.wind.length + 1f, alley.wind.every - 1f), "the hut at m " + hut.m);
            }
        }

        /// <summary>The parts and lines of the later zones arrive, and what a file leaves out counts as nothing, whatever JsonUtility makes of it.</summary>
        [Test]
        public void PartsAndLinesArrive()
        {
            AreaData ridge = Read("zone7");
            Assert.That(ridge.parts[1].palette, Is.EqualTo("hall"));
            Assert.That(AreaParts.CentreU(ridge, 35f), Is.EqualTo(6.35f));
            Assert.That(ridge.climb.value[3], Is.EqualTo(25f));
            Assert.That(AreaSpace.HasRamp(ridge), Is.False);
            Assert.That(Read("zone9").parts[0].lanes, Is.EqualTo(5));
            Assert.That(AreaSpace.HasRamp(Read("zone9")));
            Assert.That(AreaParts.Has(Read("zone3")), Is.False);
            Assert.That(AreaParts.CentreU(Read("zone5"), 100f), Is.Zero);
            Assert.That(AreaSpace.Folds(Read("zone5")), Is.Empty);
        }

        private static AreaData Read(string id)
        {
            var text = AssetDatabase.LoadAssetAtPath<TextAsset>(Folder + id + ".json");
            Assert.That(text, Is.Not.Null, "missing " + Folder + id + ".json");
            return JsonUtility.FromJson<AreaData>(text.text);
        }
    }
}
