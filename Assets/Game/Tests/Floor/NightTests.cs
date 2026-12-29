using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Tests.Floor
{
    /// <summary>The night of the last zones: the ground is darker than the keys, the zones before keep their snow, and stars stand in the last two skies. No engine.</summary>
    public sealed class NightTests
    {
        private static readonly string[] Dyes = { "snowNight", "cloudNight", "townNight", "woodNight" };

        /// <summary>No point of the ground in the night is as bright as the top of a key, else the snow would outshine the road.</summary>
        /// <param name="area">The place.</param>
        [TestCase(AreaId.Plaza8)]
        [TestCase(AreaId.Zone9)]
        [TestCase(AreaId.Crown)]
        public void TheGroundIsDarkerThanTheKeys(AreaId area)
        {
            const float Most = 0.9f;
            PaletteData palette = TestFloor.Palette;
            AreaSpace space = TestFloor.WholeMap.Space;
            double top = ContrastTests.Light(Hex.Parse(palette.Group(space.Data(area).palette).top));
            space.ToWorld(area, 0f, 0f, out _, out _, out float from);
            space.ToWorld(area, space.OpenLength(area), 0f, out _, out _, out float to);
            var ground = new GroundMeshBuilder(space, palette);
            double brightest = 0;
            int points = 0;
            foreach (Vector2 piece in ground.Pieces())
            {
                if (piece.y <= from || piece.x >= to)
                {
                    continue;
                }

                foreach (SurfaceVertex vertex in ground.Build(piece.x, piece.y).Vertices)
                {
                    if (vertex.Position.z >= from && vertex.Position.z <= to)
                    {
                        brightest = Math.Max(brightest, ContrastTests.Light(vertex.Colour));
                        points++;
                    }
                }
            }

            Console.WriteLine(area + ": " + points + " points, the brightest " + brightest + ", the top of a key " + top);
            Assert.That(points, Is.GreaterThan(100));
            Assert.That(brightest, Is.LessThan(Most * top));
        }

        /// <summary>The snow of the zones up to the seventh does not know whether the night comes: it falls behind zone 8, which hangs in the air.</summary>
        [Test]
        public void TheOtherZonesKeepTheirSnow()
        {
            List<AreaData> shut = TestFloor.WholeAreas();
            shut.Find(area => area.id == "plaza").go.shutFrom = 7;
            AreaSpace space = TestFloor.WholeMap.Space;
            var whole = new GroundMeshBuilder(space, TestFloor.Palette);
            var before = new GroundMeshBuilder(new AreaSpace(shut), TestFloor.Palette);
            space.ToWorld(AreaId.Zone7, 0f, 0f, out _, out _, out float until);
            int pieces = 0;
            foreach (Vector2 piece in whole.Pieces())
            {
                if (piece.y > until)
                {
                    break;
                }

                List<SurfaceVertex> now = whole.Build(piece.x, piece.y).Vertices;
                List<SurfaceVertex> then = before.Build(piece.x, piece.y).Vertices;
                Assert.That(now.Count, Is.EqualTo(then.Count), "the piece from z " + piece.x);
                for (int i = 0; i < now.Count; i++)
                {
                    Assert.That(now[i].Colour, Is.EqualTo(then[i].Colour), "at " + now[i].Position);
                }

                pieces++;
            }

            Assert.That(pieces, Is.GreaterThan(10));
        }

        /// <summary>What stands beside the night road is dyed: a dye takes light away from every colour and never adds some.</summary>
        [Test]
        public void ADyeOnlyTakesLight()
        {
            PaletteData palette = TestFloor.Palette;
            Color32 white = palette.Colour("white");
            Color32 snow = palette.Colour("snow");
            foreach (string id in Dyes)
            {
                Color32 dye = palette.Colour(id);
                Color32 dyed = Hex.Times(white, dye);
                Assert.That(new[] { dyed.r, dyed.g, dyed.b }, Is.EqualTo(new[] { dye.r, dye.g, dye.b }), id + " on white");
                Assert.That(ContrastTests.Light(Hex.Times(snow, dye)), Is.LessThan(0.3 * ContrastTests.Light(snow)), id + " on snow");
            }
        }

        /// <summary>Stars belong to the night: all of them over zone 9, the first over zone 8 as in picture 32, none by day.</summary>
        [Test]
        public void StarsStandInTheLastTwoSkies()
        {
            foreach (PaletteLight light in TestFloor.Palette.lights)
            {
                float most = light.id == "zone9" ? 1f : light.id == "zone8" ? 0.7f : 0f;
                Assert.That(light.stars, most > 0f ? Is.InRange(most - 0.2f, most) : Is.EqualTo(0f), light.id);
            }
        }
    }
}
