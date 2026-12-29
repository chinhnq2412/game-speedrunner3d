using System.IO;
using NUnit.Framework;
using SpeedRunner.Floor;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>
    /// The setting "Clear dangers": thicker outlines and stronger patterns on ring, band, keys and warn tabs. The looks themselves are
    /// seen only in the engine, see FloorHelpTests of the Play Mode tests.
    /// </summary>
    public sealed class ClearDangerTests
    {
        /// <summary>Without the setting a warn tab keeps the widths that were approved; with it the edge and the zigzag are clearly broader.</summary>
        [Test]
        public void TheWarnTabGetsBroaderLines()
        {
            Assert.That(new[] { WarnTab.Ink, WarnTab.Coral, WarnTab.Core }, Is.EqualTo(new[] { 0.13f, 0.095f, 0.034f }), "approved with the yard");
            Assert.That(WarnTab.ClearInk - WarnTab.ClearCoral, Is.GreaterThanOrEqualTo(1.9f * (WarnTab.Ink - WarnTab.Coral)), "the dark edge");
            Assert.That(WarnTab.ClearCore, Is.GreaterThanOrEqualTo(1.5f * WarnTab.Core), "the white line");
            Assert.That(WarnTab.ClearCoral - WarnTab.ClearCore, Is.GreaterThan(0.05f), "and coral is left between them");
        }

        /// <summary>
        /// Keys and marks read the one value that KeyFloor sends to all shaders. A value of a material or of a renderer would take them out
        /// of their batches.
        /// </summary>
        /// <param name="file">The shader.</param>
        [TestCase("SRKeyCap.shader")]
        [TestCase("SRMark.shader")]
        public void TheShadersReadOneValueForAll(string file)
        {
            string folder = Path.Combine(AreaReader.DataFolder(), "..", "Shaders");
            Assert.That(File.ReadAllText(Path.Combine(folder, file)), Does.Contain("paint.clear = _SRClear;"));
            Assert.That(File.ReadAllText(Path.Combine(folder, "SRUrp.hlsl")), Does.Contain("half _SRClear;"));
        }

        /// <summary>The shades below the bolsters, which have no red, get a quarter stronger with it; those below the runners stay as they are.</summary>
        [Test]
        public void TheShadeOfADangerGetsStronger()
        {
            string shader = File.ReadAllText(Path.Combine(AreaReader.DataFolder(), "..", "Shaders", "SRShade.shader"));
            Assert.That(shader, Does.Contain("input.colour.a * (half(1.0) + half(0.25) * _SRClear * (half(1.0) - input.colour.r))"));
        }
    }
}
