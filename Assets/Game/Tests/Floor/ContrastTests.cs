using System;
using NUnit.Framework;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.Tests.Shared;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>
    /// T12: contrast of the letters and the marks in the world, with the colours the game is built from. The least values are those of
    /// ART_DIRECTION.md (key colours by zone) and SURFACE_AND_CREW.md 2.4, which the owner has seen in the pictures of the key floor.
    /// </summary>
    public sealed class ContrastTests
    {
        // A mixed colour is rounded to whole steps of 1/255.
        private const double Rounding = 0.02;

        // The hall and its plazas, and the nine zones.
        private static readonly string[] Places = { "hall", "zone1", "zone2", "zone3", "zone4", "zone5", "zone6", "zone7", "zone8", "zone9" };

        /// <summary>
        /// The keys of each group stand out from snow in light and in shade, and their letters from the keys, slow and fast. Below 3:1 are
        /// only the letters at a run and the green keys in the shade: the design has them with their skirt and at their size.
        /// </summary>
        /// <param name="group">Key colours of a place.</param>
        /// <param name="onSnow">Top on lit snow.</param>
        /// <param name="inShade">Top on shaded snow.</param>
        /// <param name="slow">Letter near the runner.</param>
        /// <param name="fast">Letter at a run.</param>
        /// <param name="lit">Letter of a key that is walked on, against the keys around it.</param>
        [TestCase("hall", 5.04, 3.48, 4.08, 3.07, 4.15)]
        [TestCase("zone1", 4.32, 2.99, 3.51, 2.67, 3.56)]
        [TestCase("zone2", 4.15, 2.88, 3.39, 2.60, 3.42)]
        [TestCase("zone3", 4.49, 3.11, 3.65, 2.77, 3.70)]
        [TestCase("zone4", 4.53, 3.14, 3.66, 2.77, 3.73)]
        [TestCase("zone5", 4.54, 3.14, 3.72, 2.87, 3.74)]
        [TestCase("zone6", 4.54, 3.14, 3.64, 2.71, 3.73)]
        [TestCase("zone7", 4.54, 3.14, 3.74, 2.87, 3.74)]
        [TestCase("zone8", 4.55, 3.15, 3.73, 2.85, 3.74)]
        [TestCase("zone9", 4.57, 3.16, 3.71, 2.83, 3.76)]
        public void KeysAndLettersKeepTheirContrast(string group, double onSnow, double inShade, double slow, double fast, double lit)
        {
            PaletteData palette = TestFloor.Palette;
            Color32 top = Hex.Parse(palette.Group(group).top);
            Color32 cream = palette.Colour("cream");
            Assert.That(Ratio(top, palette.Colour("snow")), Is.EqualTo(onSnow).Within(Rounding), "top on snow");
            Assert.That(Ratio(top, palette.Colour("snowShade")), Is.EqualTo(inShade).Within(Rounding), "top on snow in the shade");
            Assert.That(Ratio(Over(top, cream, KeyLod.LetterStrength(0f)), top), Is.EqualTo(slow).Within(Rounding), "letter");
            Assert.That(Ratio(Over(top, cream, KeyLod.LetterStrength(14f)), top), Is.EqualTo(fast).Within(Rounding), "letter at a run");
            Assert.That(Ratio(palette.Colour("letterLit"), top), Is.EqualTo(lit).Within(Rounding), "lit letter");
            Assert.That(Ratio(palette.Colour("skirt"), palette.Colour("snowShade")), Is.GreaterThanOrEqualTo(7.0), "the edge of a key");
        }

        /// <summary>
        /// Coral alone is seen on no key (1.4 to 1.7). So each threat has a white core on its coral and an ink edge around it, and one of
        /// the two reaches 3:1 on every key and on every snow.
        /// </summary>
        [Test]
        public void AThreatIsSeenOnEveryGround()
        {
            PaletteData palette = TestFloor.Palette;
            Color32 white = palette.Colour("white");
            Color32 ink = palette.Colour("ink");
            Assert.That(Ratio(white, palette.Colour("coral")), Is.GreaterThanOrEqualTo(3.0), "core on coral");
            Assert.That(Ratio(ink, palette.Colour("coral")), Is.GreaterThanOrEqualTo(3.0), "edge on coral");
            foreach (string group in Places)
            {
                Color32 top = Hex.Parse(palette.Group(group).top);
                Assert.That(Math.Max(Ratio(white, top), Ratio(ink, top)), Is.GreaterThanOrEqualTo(3.0), group);
                Assert.That(Ratio(palette.Colour("coral"), top), Is.InRange(1.35, 1.70), "coral on " + group);
            }

            foreach (string snow in new[] { "snow", "snowShade", "snowSoft" })
            {
                Assert.That(Ratio(ink, palette.Colour(snow)), Is.GreaterThanOrEqualTo(3.0), snow);
            }
        }

        /// <summary>Amber and aqua are weak on every key (2.2 to 2.7): their pictures have a cream edge, which is not.</summary>
        [Test]
        public void TheEdgeOfAPictureCarriesIt()
        {
            PaletteData palette = TestFloor.Palette;
            foreach (string group in Places)
            {
                Color32 top = Hex.Parse(palette.Group(group).top);
                Assert.That(Ratio(palette.Colour("cream"), top), Is.GreaterThanOrEqualTo(4.0), group);
                Assert.That(Ratio(palette.Colour("amber"), top), Is.GreaterThanOrEqualTo(2.2), "amber on " + group);
                Assert.That(Ratio(palette.Colour("aqua"), top), Is.GreaterThanOrEqualTo(2.2), "aqua on " + group);
            }
        }

        /// <summary>Every top is as dark as the others: the relative luminance 0.14 to 0.19 of LEVEL_DESIGN.md 5, on which all numbers above rest.</summary>
        [Test]
        public void EveryTopHasTheSameDepth()
        {
            foreach (string group in Places)
            {
                Assert.That(Light(Hex.Parse(TestFloor.Palette.Group(group).top)), Is.InRange(0.14, 0.19), group);
            }
        }

        /// <summary>In the light of every place a key top shows its own colour: sun and sky together are 1.00 within 0.05 (DevTools/formats.md 5).</summary>
        [Test]
        public void EveryLightLeavesTheKeysTheirColour()
        {
            foreach (string place in Places)
            {
                PaletteLight light = Array.Find(TestFloor.Palette.lights, entry => entry.id == place);
                double share = light.sunStrength * Math.Sin(AreaReader.Area(place).light.height * Math.PI / 180.0);
                Color32 sun = Hex.Parse(light.sun);
                Color32 sky = Hex.Parse(light.ambientUp);
                Assert.That((share * Linear(sun.r)) + Linear(sky.r), Is.EqualTo(1.0).Within(0.05), place + " red");
                Assert.That((share * Linear(sun.g)) + Linear(sky.g), Is.EqualTo(1.0).Within(0.05), place + " green");
                Assert.That((share * Linear(sun.b)) + Linear(sky.b), Is.EqualTo(1.0).Within(0.05), place + " blue");
            }
        }

        // The design mixes a letter with its key in display values, as contrast.py does.
        private static Color32 Over(Color32 ground, Color32 colour, float share)
        {
            return new Color32(Mix(ground.r, colour.r, share), Mix(ground.g, colour.g, share), Mix(ground.b, colour.b, share), 255);
        }

        private static byte Mix(byte a, byte b, float share)
        {
            return (byte)Math.Round(a + ((b - a) * share));
        }

        private static double Ratio(Color32 a, Color32 b)
        {
            double one = Light(a) + 0.05;
            double other = Light(b) + 0.05;
            return Math.Max(one, other) / Math.Min(one, other);
        }

        /// <summary>Relative luminance.</summary>
        /// <param name="colour">Colour (sRGB).</param>
        /// <returns>0 to 1.</returns>
        internal static double Light(Color32 colour)
        {
            return (0.2126 * Linear(colour.r)) + (0.7152 * Linear(colour.g)) + (0.0722 * Linear(colour.b));
        }

        private static double Linear(byte value)
        {
            double share = value / 255.0;
            return share <= 0.04045 ? share / 12.92 : Math.Pow((share + 0.055) / 1.055, 2.4);
        }
    }
}
