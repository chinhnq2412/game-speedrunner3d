using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;
using SpeedRunner.EditorTools;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>Each batch of the scene has a name of its own, for its name is the file of its mesh.</summary>
    public sealed class BatchNamesTests
    {
        /// <summary>A second batch of the same name would wipe the mesh of the first one, so the build stops there.</summary>
        [Test]
        public void ASecondBatchOfTheSameNameIsRefused()
        {
            var names = new BatchNames();
            names.Take("zone9-road-1");
            names.Take("zone9-road-1-far");
            names.Take("zone9-road-2");
            Assert.That(() => names.Take("zone9-road-1"), Throws.InvalidOperationException.With.Message.Contains("zone9-road-1"));
            Assert.That(() => names.Take("Zone9-Road-1-far"), Throws.InvalidOperationException, "the disk does not tell capitals");
        }

        /// <summary>The next build may use all names again.</summary>
        [Test]
        public void TheNextBuildStartsAnew()
        {
            new BatchNames().Take("zone9-road-1");
            Assert.That(() => new BatchNames().Take("zone9-road-1"), Throws.Nothing);
        }

        /// <summary>The town names its own batches (backdrop.json), and none of them may be one that WorldScenery makes out of its pieces.</summary>
        [Test]
        public void TheTownTakesNoNameOfTheBuilder()
        {
            string source = File.ReadAllText(Path.Combine(AreaReader.DataFolder(), "..", "Scripts", "Editor", "WorldScenery.cs"));
            string places = File.ReadAllText(Path.Combine(AreaReader.DataFolder(), "Art", "backdrop.json"));
            string[] own = Regex.Matches(source, @"_batches\.(?:Merge|Make|Shade)\((name \+ )?""([a-z0-9-]+)""").Cast<Match>()
                .Select(found => (found.Groups[1].Success ? "plaza[0-9]" : string.Empty) + found.Groups[2].Value).ToArray();
            Assert.That(own, Has.Member("zone9-road").And.Member("crown-finish").And.Member("plaza[0-9]-rail"), "names in the builder");
            var taken = new Regex("^(" + string.Join("|", own) + ")(-?[0-9]+)*(-far)?$");
            string[] town = Regex.Matches(places, @"""batch"": ?""([^""]+)""").Cast<Match>().Select(found => found.Groups[1].Value).Distinct().ToArray();
            Assert.That(town.Length, Is.GreaterThan(100));
            Assert.That(town.SelectMany(name => new[] { name, name + "-far", name + "-shade" }).Where(name => taken.IsMatch(name)), Is.Empty);
        }
    }
}
