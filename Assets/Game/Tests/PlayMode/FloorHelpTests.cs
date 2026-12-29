using System.IO;
using GameFactory.GameKit.Playtest;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Keys;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The help that the floor gives in World.unity: the typed path to the next useful thing, and the marks of the dangers with the setting
    /// "Clear dangers".
    /// </summary>
    public sealed class FloorHelpTests : WorldFixture
    {
        private const string Pictures = "artifacts/speed-runner-unity/u3/marks";
        private const int Width = 1200, Height = 540, Square = 12;
        private const float Clearly = 12f;

        /// <summary>A new player sees the path in the hall; it goes out when a panel opens, and in a zone there is none.</summary>
        [Test]
        public void TheTypedPathShowsInTheHallOnly()
        {
            Session.OpenHall("S0");
            Assert.That(Stage.RunUntil(() => LitKeys(AreaId.Hall) >= 3, 3f), Is.GreaterThan(0f), "keys of the path are lit");
            Assert.That(LitKeys(AreaId.Hall), Is.LessThanOrEqualTo(12));
            Session.Command(UiCommand.Pause, 0);
            for (int i = 0; i < 30; i++)
            {
                Stage.Draw(Dt);
            }

            Assert.That(LitKeys(AreaId.Hall), Is.Zero, "behind the panel");
            Session.Command(UiCommand.Resume, 0);
            Stage.Enter(AreaId.Zone1, 6f);
            for (int i = 0; i < 180; i++)
            {
                Stage.Step();
                Assert.That(LitKeys(AreaId.Zone1) + LitKeys(AreaId.Hall), Is.Zero, "in the zone");
            }
        }

        /// <summary>The setting reaches the floor, Klonk and the tyres with the next step, and goes again.</summary>
        [Test]
        public void TheSettingReachesAllMarks()
        {
            foreach (bool clear in new[] { true, false })
            {
                Session.Progress.ApplySettings(data => data.clearDangers = clear);
                Stage.Step();
                Assert.That(Stage.Floor.ClearDangers, Is.EqualTo(clear), "keys, ring and bands");
                Assert.That(Stage.Klonk.ClearDangers, Is.EqualTo(clear), "Klonk's tab");
                Assert.That(Stage.Tyres.Marks.ClearDangers, Is.EqualTo(clear), "tabs of the tyres");
                Assert.That(Shader.GetGlobalFloat("_SRClear"), Is.EqualTo(clear ? 1f : 0f));
            }
        }

        /// <summary>The same moment three times: with the setting the marks differ clearly, and without it again every one of them is as before.</summary>
        /// <param name="area">The yard with Klonk's ring, or the hill with the tyres.</param>
        /// <param name="m">Where Tavi stands.</param>
        [TestCase(AreaId.Zone2, 4f)]
        [TestCase(AreaId.Zone3, 2f)]
        public void OnlyTheSettingChangesTheMarks(AreaId area, float m)
        {
            NeedPictures();
            Stage.Enter(area, m);
            Assert.That(Stage.RunUntil(() => area == AreaId.Zone2 ? Session.Danger.RingLocked : Session.Danger.Marks.Count > 0, 12f), Is.GreaterThanOrEqualTo(0f),
                "a mark lies on the floor");
            Stage.Run(0.2f);
            Still before, with, after;
            using (var camera = new StillCapture(Stage.View.View))
            {
                before = Picture(false, "before");
                with = Picture(true, "with");
                after = Picture(false, "after");

                // A picture shows meshes that were written after the one before it, so the first one of each look is thrown away.
                Still Picture(bool clear, string name)
                {
                    Clear(clear);
                    camera.Shoot(Width, Height, false);
                    return camera.Shoot(Width, Height, false, Path.Combine(PlaytestRecorder.FindRepositoryRoot(), Pictures, area + "-" + name + ".png"));
                }
            }

            // Two pictures of one moment differ in single pixels at the edges of the keys, whatever is set; the mean of a small square does not.
            int bolder = 0;
            float stays = 0f;
            for (int y = 0; y + Square <= Height; y += Square)
            {
                for (int x = 0; x + Square <= Width; x += Square)
                {
                    if (Apart(with, before, x, y) >= Clearly)
                    {
                        bolder++;
                        stays = Mathf.Max(stays, Apart(after, before, x, y));
                    }
                }
            }

            TestContext.WriteLine(area + ": the setting changes " + bolder + " squares; without it they come back to within " + stays + " of 255");
            Assert.That(bolder, Is.GreaterThanOrEqualTo(8), "with it the marks are bolder");
            Assert.That(stays, Is.LessThan(4f), "without it they are as before");
        }

        // How far the mean colours of a square of two pictures lie apart, in the channel that differs most, 0 to 255.
        private static float Apart(Still one, Still other, int left, int below)
        {
            var sum = Vector3Int.zero;
            for (int y = below; y < below + Square; y++)
            {
                for (int x = left; x < left + Square; x++)
                {
                    Color32 a = one.Pixels[y * Width + x], b = other.Pixels[y * Width + x];
                    sum += new Vector3Int(a.r - b.r, a.g - b.g, a.b - b.b);
                }
            }

            return Mathf.Max(Mathf.Abs(sum.x), Mathf.Abs(sum.y), Mathf.Abs(sum.z)) / (float)(Square * Square);
        }

        private void Clear(bool on)
        {
            Stage.Floor.ClearDangers = on;
            Stage.Klonk.ClearDangers = on;
            Stage.Tyres.Marks.ClearDangers = on;
            Stage.Draw();
        }

        private int LitKeys(AreaId area)
        {
            KeyMap map = Stage.Floor.Map;
            int lit = 0;
            for (int i = 0; i < map.CountOf(area); i++)
            {
                KeyState state = StateOf(map.KeyOf(area, i));
                lit += state.Path > 0.02f ? 1 : 0;
            }

            return lit;
        }
    }
}
