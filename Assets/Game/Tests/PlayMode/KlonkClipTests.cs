using System;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Gameplay;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>The clips of Klonk in clips.json are those that his view counts with. Without the scene.</summary>
    public sealed class KlonkClipTests
    {
        private const string Klonk = "klonk-";

        /// <summary>Every state has a clip and every clip a state, those of the chase behind the six of zone 2.</summary>
        [Test]
        public void EveryStateHasItsClip()
        {
            Assert.That(Clips().Select(clip => clip.name), Is.EqualTo(KlonkView.StateNames));
            Assert.That(KlonkView.StateNames.Skip(6), Is.EqualTo(new[] { KlonkView.Sit, KlonkView.Drop, KlonkView.Run, KlonkView.Throw, KlonkView.Cheer }));
        }

        /// <summary>The lengths that a view needs for a pose at a time are those of the file.</summary>
        /// <param name="name">The clip.</param>
        /// <param name="seconds">Its length in the view.</param>
        /// <param name="loops">It goes on from its start.</param>
        [TestCase(KlonkView.Sit, KlonkView.SitLength, true)]
        [TestCase(KlonkView.Drop, KlonkView.DropLength, false)]
        [TestCase(KlonkView.Run, KlonkView.RunLength, true)]
        [TestCase(KlonkView.Throw, KlonkView.ThrowLength, false)]
        [TestCase(KlonkView.Cheer, KlonkView.CheerLength, true)]
        public void TheLengthsAreThoseOfTheFile(string name, float seconds, bool loops)
        {
            Clip clip = Array.Find(Clips(), entry => entry.name == name);
            Assert.That((clip.lastFrame - clip.firstFrame) / 30f, Is.EqualTo(seconds).Within(0.001f));
            Assert.That(clip.loop == 1, Is.EqualTo(loops));
        }

        /// <summary>He runs as fast as the rules let him, and his boots come down as often as they count steps.</summary>
        [Test]
        public void HeRunsAsFastAsTheRulesSay()
        {
            var chase = AreaReader.Area("zone9").chase;
            Clip run = Array.Find(Clips(), clip => clip.name == KlonkView.Run);
            Assert.That(run.speed, Is.EqualTo(KlonkView.RunSpeed));
            Assert.That(chase.speed, Is.EqualTo(KlonkView.RunSpeed));
            Assert.That(0.5f * KlonkView.RunLength * KlonkView.RunSpeed, Is.EqualTo(chase.stride).Within(0.35f), "metres between two steps");
        }

        private static Clip[] Clips()
        {
            return AreaReader.ReadFile<ClipFile>("Art/clips.json").clips.Where(clip => clip.name.StartsWith(Klonk, StringComparison.Ordinal)).ToArray();
        }

        /// <summary>Wire class of clips.json.</summary>
        public sealed class ClipFile
        {
            /// <summary>Schema and skeleton.</summary>
            public string schema, skeleton;

            /// <summary>Frames in a second, and number of clips.</summary>
            public int framesPerSecond, count;

            /// <summary>The clips.</summary>
            public Clip[] clips;
        }

        /// <summary>One clip.</summary>
        public sealed class Clip
        {
            /// <summary>Name, file and face.</summary>
            public string name, file, face;

            /// <summary>Frames, and 1 for a loop.</summary>
            public int firstFrame, lastFrame, loop, additive, leftStep, rightStep;

            /// <summary>Speed over the ground in m/s, and the share of the scarf.</summary>
            public float speed, scarf;
        }
    }
}
