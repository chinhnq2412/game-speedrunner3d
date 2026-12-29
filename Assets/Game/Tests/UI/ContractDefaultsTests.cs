using NUnit.Framework;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Tests.UI
{
    /// <summary>The settings the interface shows survive being written and read. Needs the engine.</summary>
    public sealed class ContractDefaultsTests
    {
        /// <summary>Settings and zone records keep their values through JsonUtility.</summary>
        [Test]
        public void SettingsSurviveARoundTrip()
        {
            var before = new ProgressData { language = "vi", crew = 1, lessMotion = true, sound = 0.5f };
            before.zones[2].visits = 4;
            ProgressData after = JsonUtility.FromJson<ProgressData>(JsonUtility.ToJson(before));
            Assert.That(after.language, Is.EqualTo("vi"));
            Assert.That(after.crew, Is.EqualTo(1));
            Assert.That(after.lessMotion, Is.True);
            Assert.That(after.nameTags, Is.True);
            Assert.That(after.sound, Is.EqualTo(0.5f));
            Assert.That(after.zones[2].visits, Is.EqualTo(4));
        }

        /// <summary>A game that was saved before a setting existed begins with the usual value of that setting.</summary>
        [Test]
        public void AnOldSaveGetsTheUsualSettings()
        {
            ProgressData old = JsonUtility.FromJson<ProgressData>("{\"level\":12,\"medals\":7,\"language\":\"vi\",\"calmCamera\":true}");
            Assert.That(new object[] { old.level, old.medals, old.language, old.calmCamera }, Is.EqualTo(new object[] { 12, 7, "vi", true }));
            Assert.That(old.vibration, Is.True, "the phone answers");
            Assert.That(new[] { old.textSize, old.buttonSize, old.jumpSide, old.tips, old.overdriveNotice }, Is.All.EqualTo(0));
            Assert.That(new[] { old.safetyBar, old.calmDangers, old.clearDangers, old.soundCaptions, old.dragged }, Is.All.False);
        }
    }
}
