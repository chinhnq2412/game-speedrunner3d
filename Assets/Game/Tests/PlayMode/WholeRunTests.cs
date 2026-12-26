using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The script of UNITY_PLAN.md section 9.3 from its first step to its last one: the automatic player trains, falls, is knocked out,
    /// banks four times, buys a pair, passes the whole yard, banks on plaza 2, saves and loads. And the built scene plays the data files that the
    /// other tests read.
    /// </summary>
    public sealed class WholeRunTests : WorldFixture
    {
        private const int MostMilliseconds = 900000;

        private RunBot _bot;

        /// <summary>Takes the automatic player away.</summary>
        [TearDown]
        public void RemoveBot()
        {
            if (_bot != null)
            {
                Object.Destroy(_bot.gameObject);
            }
        }

        /// <summary>The whole script holds: every check of it, and the numbers of the plan.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        [Timeout(MostMilliseconds)]
        public IEnumerator TheAutomaticPlayerPlaysTheWholeBuild()
        {
            // The bot steers through the hub itself and needs the game on its own clock.
            Stage.Dispose();
            _bot = RunBot.Play();
            while (!_bot.Done)
            {
                yield return null;
            }

            BotTimeline seen = _bot.Timeline;
            string[] broken = seen.checks.Where(check => !check.holds).Select(check => check.name + ": " + check.found).ToArray();
            TestContext.WriteLine(seen.seconds + " s of play, " + seen.checks.Count + " checks, " + seen.events.Count + " events");
            Assert.That(seen.fault, Is.Empty, "the script stopped early");
            Assert.That(broken, Is.Empty, "checks of the script");
            Assert.That(seen.passed, Is.True);
            Assert.That(seen.checks.Count, Is.GreaterThanOrEqualTo(8), "a script without checks proves nothing");
            Assert.That(seen.knockOuts, Is.EqualTo(1), "one knock-out, on purpose");
            Assert.That(seen.falls, Is.EqualTo(1), "one fall, on purpose");
            Assert.That(seen.medalsWon, Is.EqualTo(7), "four banks behind zone 1 and one behind zone 2");
        }

        /// <summary>T13 for the built scene: it plays the data files of the project and not an old copy.</summary>
        [Test]
        public void TheSceneReadsTheDataFiles()
        {
            foreach ((AreaId area, string file) in new[]
            {
                (AreaId.Hall, "hall"), (AreaId.Zone1, "zone1"), (AreaId.Plaza1, "plaza"), (AreaId.Zone2, "zone2"), (AreaId.Plaza2, "plaza")
            })
            {
                string text = File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/Areas", file + ".json"));
                string wanted = JsonUtility.ToJson(JsonUtility.FromJson<AreaData>(text));
                Assert.That(JsonUtility.ToJson(Session.Course.Data(area)), Is.EqualTo(wanted), file);
            }
        }
    }
}
