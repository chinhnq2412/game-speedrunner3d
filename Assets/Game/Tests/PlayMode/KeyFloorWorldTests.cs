using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Keys;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// V17: the floor the owner asked for, in the picture of the player camera in World.unity: every ordinary key shows the letter
    /// its file names, picture keys show none, the tops have the colour of their zone, and the key under the foot is down and amber.
    /// </summary>
    /// <remarks>
    /// The limits come from the pictures of the floor lab, read with the same reader: a letter that nothing covers fits at 0.80 to
    /// 0.98, a letter behind a runner at 0.64 or less, a chevron fits no letter better than 0.73.
    /// </remarks>
    public sealed class KeyFloorWorldTests : WorldFixture
    {
        private const int Width = 2400, Height = 1080;

        // On the deck of zone 4, 6 m wide with air on both sides, fewer keys lie within 12 m, and some of them carry arrows of the wind. In a
        // rest of zone 6, 8 m long, only its own keys count: those on the belts before it have gone on.
        private const int LeastKeys = 20, LeastWhereFewLie = 10;
        private const float Near = 12f, FastSpeed = 12f;
        private const float Reads = 0.75f, NoLetter = 0.8f, AsGoodAs = 0.05f;
        private const float MostColour = 12f;
        private const float Down = 0.07f;
        private const int WhenDown = 6, LeastSeen = 6;

        // Of the eight places of a key so many keep their colour: a runner's shadow or the edge of the snow may take two of them.
        private const int LeastSame = 6, LeastCompared = 8;
        private const float SameColour = 40f;

        // Places on a key of 2 x 2 m beside the letter and inside the shoulder.
        private static readonly Vector2[] Sides =
        {
            new Vector2(0.62f, 0f), new Vector2(-0.62f, 0f), new Vector2(0f, 0.62f), new Vector2(0f, -0.62f),
            new Vector2(0.55f, 0.55f), new Vector2(-0.55f, 0.55f), new Vector2(0.55f, -0.55f), new Vector2(-0.55f, -0.55f)
        };

        /// <summary>At least 20 letters can be read within 12 m, 10 on the narrow deck of zone 4 and in the rests of zone 6, each is the right one,
        /// and the tops are the owner's colour.</summary>
        /// <param name="area">Area of the picture.</param>
        /// <param name="m">Where Tavi starts.</param>
        /// <param name="seconds">How long he runs at 12 m/s; 0 when he stands. In zone 1 one second ends in the middle of island 1: nearer to its
        /// end the rows of the take-off have chevrons and there are not so many ordinary keys within 12 m. In zone 3 the light still changes
        /// up to m 8 and the beam at m 52 throws its shadow on m 12 to 19, so the foot of the ramp is no place to measure a colour. The lane at
        /// m 62 stays free while the second row of tyres rolls past on both sides, and that at m 88 for two seconds.</param>
        [TestCase(AreaId.Hall, 0f, 0f)]
        [TestCase(AreaId.Hall, -13f, 1.6f)]
        [TestCase(AreaId.Zone1, 6f, 0f)]
        [TestCase(AreaId.Zone1, 2f, 1f)]
        [TestCase(AreaId.Plaza1, 4f, 0f)]
        [TestCase(AreaId.Plaza1, 1f, 1f)]
        [TestCase(AreaId.Zone2, 6f, 0f)]
        [TestCase(AreaId.Zone2, 2f, 1f)]
        [TestCase(AreaId.Zone2, 60f, 1f)]
        [TestCase(AreaId.Zone2, 86f, 0f)]
        [TestCase(AreaId.Plaza2, 1f, 1f)]
        [TestCase(AreaId.Zone3, 62f, 0f)]
        [TestCase(AreaId.Zone3, 88f, 1f)]
        [TestCase(AreaId.Plaza3, 1f, 1f)]
        [TestCase(AreaId.Zone4, 16f, 0f)]
        [TestCase(AreaId.Zone4, 106f, 0f)]
        [TestCase(AreaId.Plaza4, 1f, 1f)]
        [TestCase(AreaId.Zone5, 24f, 0f)]
        [TestCase(AreaId.Zone5, 96f, 0f)]
        [TestCase(AreaId.Plaza5, 1f, 1f)]
        [TestCase(AreaId.Zone6, 2f, 0f)]
        [TestCase(AreaId.Zone6, 114f, 0f)]
        [TestCase(AreaId.Plaza6, 1f, 1f)]
        [TestCase(AreaId.Zone7, 140f, 0f)]
        [TestCase(AreaId.Plaza7, 1f, 1f)]
        [TestCase(AreaId.Zone8, 38f, 0f)]
        [TestCase(AreaId.Plaza8, 1f, 1f)]
        public void EveryKeyShowsItsLetterInItsColour(AreaId area, float m, float seconds)
        {
            NeedPictures();
            Alone(area);
            Go(area, m, LaneOf(area, m), seconds);
            Still picture = Shoot();
            PictureEye eye = Eye();
            PaletteData palette = Palette();
            LetterReader reader = Reader();
            RunnerState tavi = Session.Tavi;
            KeyMap map = Stage.Floor.Map;
            var wrong = new List<string>();
            var off = new[] { new List<float>(), new List<float>(), new List<float>() };
            int letters = 0;
            float closest = 1f;
            string worst = "none";
            for (AreaId part = AreaId.Hall; part <= Road.Behind(Session.Course.LastZone); part++)
            {
                KeyData keys = map.KeysOf(part);
                AreaData road = Session.Course.Data(part);
                BeltData belts = road.belts;
                for (int k = 0; k < map.CountOf(part); k++)
                {
                    // A key on a belt is somewhere else by now.
                    if (belts != null && belts.blocks != null && BeltClock.BlockAt(belts, keys.m[k]) >= 0)
                    {
                        continue;
                    }

                    Color32 top = Parse(palette.Group(AreaParts.PaletteAt(road, keys.m[k])).top);
                    V3 at = Session.Course.ToWorld(part, keys.m[k], keys.u[k]);
                    KeyState state = StateOf(map.KeyOf(part, k));
                    if (Flat(at, tavi.Feet) > Near || state.Depth > 0.01f || state.Amber > 0f || state.Coral > 0f)
                    {
                        continue;
                    }

                    KeyLook look = map.LookOf(part, k);
                    var middle = new Vector3(at.X, at.Y + keys.lift[k], at.Z);
                    Vector3 along = Along(part, keys.m[k]);
                    LetterMatch match = reader.Read(picture.Pixels, eye, middle, along, keys.turn[k], top, Parse(palette, "cream"), keys.glyph[k]);
                    string name = part + " key " + k + " (cell " + keys.glyph[k] + ")";
                    if (look.Glyph < 0 || look.Signal)
                    {
                        // The target of the practice ring is round like an O: what counts is that its own picture fits better, dot and all.
                        if (match.Inside && match.Best >= NoLetter && match.Own <= match.Best)
                        {
                            wrong.Add(name + " is no letter and looks like cell " + match.BestCell + ": " + match.Best + " and not like itself: " + match.Own);
                        }

                        continue;
                    }

                    if (match.Inside && match.Best >= Reads)
                    {
                        letters++;
                        if (match.Own - match.Best < closest)
                        {
                            closest = match.Own - match.Best;
                            worst = name + " fits its own letter at " + match.Own + " and cell " + match.BestCell + " at " + match.Best;
                        }

                        if (match.Own < match.Best - AsGoodAs)
                        {
                            wrong.Add(name + " looks like cell " + match.BestCell + ": " + match.Best + " and not " + match.Own);
                        }
                    }

                    if (part == area && keys.kind[k] == KeyKind.Step)
                    {
                        Compare(picture, eye, middle, along, top, off);
                    }
                }
            }

            TestContext.WriteLine(area + " from m " + m + ": " + letters + " letters read; the worst: " + worst);
            Assert.That(wrong, Is.Empty);
            Assert.That(letters, Is.GreaterThanOrEqualTo(area == AreaId.Zone4 || area == AreaId.Zone6 ? LeastWhereFewLie : LeastKeys), "letters that can be read within 12 m");
            Assert.That(off[0].Count, Is.GreaterThan(60), "places at which the colour was measured");
            for (int channel = 0; channel < 3; channel++)
            {
                Assert.That(Median(off[channel]), Is.EqualTo(0f).Within(MostColour), "channel " + channel + " of the tops against the owner's colour, of 255");
            }

            Assert.That(Stage.Speed, seconds > 0f ? Is.GreaterThanOrEqualTo(FastSpeed - 0.01f) : Is.LessThan(0.01f), "speed of the picture");
        }

        /// <summary>The key under the last footfall is 7 cm down and shows amber where its zone colour was.</summary>
        /// <param name="area">Area of the step.</param>
        /// <param name="m">Where Tavi starts.</param>
        [TestCase(AreaId.Hall, -13f)]
        [TestCase(AreaId.Zone1, 2f)]
        [TestCase(AreaId.Plaza1, 1f)]
        [TestCase(AreaId.Zone2, 2f)]
        [TestCase(AreaId.Zone3, 88f)]
        public void ThePressedKeyIsDownAndAmber(AreaId area, float m)
        {
            NeedPictures();
            Alone(area);
            Go(area, m, LaneOf(area, m), area == AreaId.Plaza1 ? 0.2f : 0.6f);
            PaletteData palette = Palette();
            KeyMap map = Stage.Floor.Map;
            int index = -1;
            for (int tries = 0; tries < 12 && index < 0; tries++)
            {
                long before = Session.Steps;
                Assert.That(Stage.RunUntil(() => Session.Steps > before, 1f), Is.GreaterThan(0f), "he makes a step");
                Stage.Step(WhenDown);
                Assert.That(map.TryResolve(Session.LastKey, out AreaId stepped, out int k), Is.True, "there is a key under his foot");

                // A foot that lands on the far edge of a key leaves most of it behind him, below the picture. In the middle of a lane of the
                // hill all keys are wide ones.
                KeyData all = map.KeysOf(stepped);
                bool fits = stepped == area && (all.kind[k] == KeyKind.Step || all.kind[k] == KeyKind.Wide) && !map.LookOf(stepped, k).Signal && SeenOf(area, k) >= LeastSeen;
                index = fits ? k : -1;
            }

            Assert.That(index, Is.GreaterThanOrEqualTo(0), "one of twelve steps goes on an ordinary key that is in the picture");
            KeyState state = StateOf(Session.LastKey);
            Assert.That(state.Depth, Is.EqualTo(Down).Within(0.004f), "metres down");
            Assert.That(state.Amber, Is.GreaterThan(0.6f), "share of amber");

            // The snow of this step lies before the key; the floor below it is what is asked for.
            Stage.Snow.gameObject.SetActive(false);
            Still picture = Shoot();
            Stage.Snow.gameObject.SetActive(true);
            PictureEye eye = Eye();
            KeyData keys = map.KeysOf(area);
            V3 at = Session.Course.ToWorld(area, keys.m[index], keys.u[index]);
            var middle = new Vector3(at.X, at.Y + keys.lift[index] - state.Depth, at.Z);
            Vector3 along = Along(area, keys.m[index]);
            Color32 zone = Parse(palette.Group(Session.Course.Data(area).palette).top);
            Color32 amber = Parse(palette, "amber");
            int shown = 0;
            int lit = 0;
            foreach (Vector2 side in Sides)
            {
                if (eye.TryProject(PlaceOn(middle, along, side), out Vector2 pixel))
                {
                    Color32 seen = picture.At((int)pixel.x, (int)pixel.y);
                    shown++;
                    lit += Far(seen, amber) < Far(seen, zone) && Far(seen, amber) < 90f ? 1 : 0;
                }
            }

            Assert.That(shown, Is.GreaterThanOrEqualTo(LeastSeen), "the key is in the picture");
            Assert.That(lit, Is.GreaterThanOrEqualTo(shown / 2), "places of the key that are amber, of " + shown);
        }

        /// <summary>
        /// The belts move no key that lies on none of them. On the way to zone 9 he has come through zone 6, whose blocks count their keys from the
        /// same number: the ramp of zone 9 and the rests before the rollers of both zones look as they do without any belt.
        /// </summary>
        /// <param name="area">Area of the picture.</param>
        /// <param name="m">Where Tavi stands.</param>
        [TestCase(AreaId.Zone6, 3f)]
        [TestCase(AreaId.Zone6, 59f)]
        [TestCase(AreaId.Zone9, 14f)]
        [TestCase(AreaId.Zone9, 60f)]
        [TestCase(AreaId.Zone9, 200f)]
        [TestCase(AreaId.Zone9, 252f)]
        public void TheBeltsMoveNoOtherKey(AreaId area, float m)
        {
            const string OfTheFloor = "_SRBelts";
            NeedPictures();
            Alone(area);
            Stage.Enter(AreaId.Zone6, 3f);
            Stage.Draw();
            Stage.Enter(area, m);
            Stage.Draw();
            Still moved = Shoot();
            Vector4[] belts = Shader.GetGlobalVectorArray(OfTheFloor);
            Assert.That(System.Array.Exists(belts, vector => vector != Vector4.zero), Is.True, "belts that he has come past");
            Shader.SetGlobalVectorArray(OfTheFloor, new Vector4[belts.Length]);
            Still still = Shoot();
            Shader.SetGlobalVectorArray(OfTheFloor, belts);
            PictureEye eye = Eye();
            KeyData keys = Stage.Floor.Map.KeysOf(area);
            BeltData data = Session.Course.Data(area).belts;
            var gone = new List<string>();
            int compared = 0;
            for (int k = 0; k < keys.count; k++)
            {
                V3 at = Session.Course.ToWorld(area, keys.m[k], keys.u[k]);
                if (BeltClock.BlockAt(data, keys.m[k]) >= 0 || Flat(at, Session.Tavi.Feet) > Near || SeenOf(area, k) < Sides.Length)
                {
                    continue;
                }

                int same = 0;
                foreach (Vector2 side in Sides)
                {
                    eye.TryProject(PlaceOn(new Vector3(at.X, at.Y + keys.lift[k], at.Z), Along(area, keys.m[k]), side), out Vector2 pixel);
                    same += Far(moved.At((int)pixel.x, (int)pixel.y), still.At((int)pixel.x, (int)pixel.y)) < SameColour ? 1 : 0;
                }

                compared++;
                if (same < LeastSame)
                {
                    gone.Add("key " + k + " at m " + keys.m[k] + ", u " + keys.u[k] + ": " + same + " places");
                }
            }

            TestContext.WriteLine(area + " at m " + m + ": " + compared + " keys compared, " + gone.Count + " moved");
            Assert.That(gone, Is.Empty);
            Assert.That(compared, Is.GreaterThanOrEqualTo(LeastCompared), "keys in the picture");
        }

        // How many of the eight places of a key are inside the picture.
        private int SeenOf(AreaId area, int k)
        {
            KeyData keys = Stage.Floor.Map.KeysOf(area);
            V3 at = Session.Course.ToWorld(area, keys.m[k], keys.u[k]);
            var middle = new Vector3(at.X, at.Y + keys.lift[k] - Down, at.Z);
            Vector3 along = Along(area, keys.m[k]);
            PictureEye eye = Eye();
            int seen = 0;
            foreach (Vector2 side in Sides)
            {
                seen += eye.TryProject(PlaceOn(middle, along, side), out _) ? 1 : 0;
            }

            return seen;
        }

        // Direction of the road at a key: level everywhere but on the ramp of zone 3.
        private Vector3 Along(AreaId area, float m)
        {
            V3 below = Session.Course.ToWorld(area, m - 0.5f, 0f);
            V3 above = Session.Course.ToWorld(area, m + 0.5f, 0f);
            return new Vector3(above.X - below.X, above.Y - below.Y, above.Z - below.Z).normalized;
        }

        private static Vector3 PlaceOn(Vector3 middle, Vector3 along, Vector2 side)
        {
            return middle + side.x * Vector3.right + side.y * along;
        }

        // Nobody else on the floor, and Tavi at the speed at which the letters begin to fade. The ramp makes him slower.
        private void Alone(AreaId area)
        {
            Session.Progress.ApplySettings(data => data.crew = 0);
            RampData ramp = Session.Course.Data(AreaId.Zone3).ramp;
            float share = area == AreaId.Zone3 ? ramp.speedShare * Mathf.Cos(ramp.degrees * Mathf.Deg2Rad) : 1f;
            int level = 0;
            while (SpeedLadder.TopSpeed(level) * share < FastSpeed)
            {
                level++;
            }

            Stage.HeldLevel = level;
        }

        // The middle of the road, but above m 80 of the hill lane 4, past its shelter: its first tyre from above is still far away there.
        private static float LaneOf(AreaId area, float m)
        {
            return area == AreaId.Zone3 && m > 80f ? -5f : 0f;
        }

        private void Go(AreaId area, float m, float u, float seconds)
        {
            Stage.Enter(area, m, u);
            if (seconds <= 0f)
            {
                Stage.Run(1f);
                return;
            }

            Stage.Head(0f);
            Stage.Run(seconds);
        }

        private Still Shoot()
        {
            using (var camera = new StillCapture(Stage.View.View))
            {
                // The first picture after a change may show shaders that are not ready.
                camera.Shoot(Width, Height, false);
                return camera.Shoot(Width, Height, false);
            }
        }

        private PictureEye Eye()
        {
            Camera view = Stage.View.View;
            Transform place = view.transform;
            return new PictureEye
            {
                At = place.position, Right = place.right, Up = place.up, Forward = place.forward,
                Tangent = Mathf.Tan(0.5f * view.fieldOfView * Mathf.Deg2Rad), Width = Width, Height = Height
            };
        }

        private static void Compare(Still picture, in PictureEye eye, Vector3 middle, Vector3 along, Color32 top, List<float>[] off)
        {
            foreach (Vector2 side in Sides)
            {
                if (eye.TryProject(PlaceOn(middle, along, side), out Vector2 pixel))
                {
                    Color32 seen = picture.At((int)pixel.x, (int)pixel.y);
                    off[0].Add(seen.r - top.r);
                    off[1].Add(seen.g - top.g);
                    off[2].Add(seen.b - top.b);
                }
            }
        }

        private static LetterReader Reader()
        {
            var atlas = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            Assert.That(atlas.LoadImage(File.ReadAllBytes(Path.Combine(Application.dataPath, "Game/Art/Textures/tex-key-legends.png"))), Is.True);
            var reader = new LetterReader(atlas.GetPixels32(), atlas.width);
            Object.Destroy(atlas);
            return reader;
        }

        private static PaletteData Palette()
        {
            return JsonUtility.FromJson<PaletteData>(File.ReadAllText(Path.Combine(Application.dataPath, "Game/Data/Art/sr-palette.json")));
        }

        private static Color32 Parse(PaletteData palette, string id)
        {
            foreach (PaletteColour colour in palette.colours)
            {
                if (colour.id == id)
                {
                    return Parse(colour.hex);
                }
            }

            throw new AssertionException("sr-palette.json has no colour " + id);
        }

        private static Color32 Parse(string hex)
        {
            Assert.That(ColorUtility.TryParseHtmlString(hex, out Color colour), Is.True, hex);
            return colour;
        }

        private static float Far(Color32 a, Color32 b)
        {
            return new Vector3(a.r - b.r, a.g - b.g, a.b - b.b).magnitude;
        }

        private static float Median(List<float> values)
        {
            values.Sort();
            return values[values.Count / 2];
        }
    }
}
