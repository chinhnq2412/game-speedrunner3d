using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// What is painted into the picture as light. The light over the Bank key hangs above the heads: it leads the eye to the Medal and must
    /// not lie over Tavi and the runners who stand on the key or beside it, on none of the three plazas, which lie at different heights. The
    /// curtain in the head-start gate of the hall is there from the floor on.
    /// </summary>
    public sealed class BankLightTests : WorldFixture
    {
        private const float Wide = 2400f / 1080f;
        private const int Width = 1200, Height = 540;
        private const float Canvas = 1080f;
        private const string Light = "SR_MarkLight", Curtain = "SR_MarkFlat";

        // Metres before the key: the whole light is in the picture, and Tavi does not bank.
        private const float Before = 4.5f;
        private const float Side = 1.7f;

        // Metres before the gate, and half the width of its curtain without the posts.
        private const float BeforeGate = 5f, CurtainSide = 0.8f;

        /// <summary>The same picture with and without the light differs above the heads and nowhere below.</summary>
        /// <param name="plaza">The plaza.</param>
        [TestCase(AreaId.Plaza1)]
        [TestCase(AreaId.Plaza2)]
        [TestCase(AreaId.Plaza3)]
        [TestCase(AreaId.Plaza4)]
        [TestCase(AreaId.Plaza5)]
        [TestCase(AreaId.Plaza6)]
        [TestCase(AreaId.Plaza7)]
        [TestCase(AreaId.Plaza8)]
        public void TheLightPaintsNobody(AreaId plaza)
        {
            NeedPictures();
            Stage.View.View.aspect = Wide;
            BankData bank = Session.Course.Data(plaza).bank;
            Stage.Enter(plaza, bank.m - Before, bank.u);
            Stage.Run(1.5f);
            Shoot(PartsWith(Light), out Still with, out Still without);
            V3 key = Session.Course.ToWorld(plaza, bank.m, bank.u);
            float below = Difference(with, without, key, Side, 0.2f, 1.6f);
            float above = Difference(with, without, key, Side, 2.9f, 3.9f);
            TestContext.WriteLine(plaza + " at " + key.Y + " m: the light changes the picture by " + below + " of 255 below the heads and by " + above + " above them");
            Assert.That(below, Is.LessThan(1f), "below the heads");
            Assert.That(above, Is.GreaterThan(3f), "above the heads");
        }

        /// <summary>Whoever stands before the head-start gate sees its curtain, from the knees up to the bar.</summary>
        [Test]
        public void TheCurtainOfTheHeadStartGateCanBeSeen()
        {
            NeedPictures();
            Stage.View.View.aspect = Wide;
            AreaData hall = Session.Course.Data(AreaId.Hall);
            float[] at = Array.Find(hall.props, prop => prop.id == "head-start-gate").at;
            var gate = new Vector3(at[0], 0f, at[1]);
            Vector3 back = (new Vector3(hall.deck.centre[0], 0f, hall.deck.centre[1]) - gate).normalized;
            Vector3 feet = gate + BeforeGate * back;
            Session.Motion.Place(new V3(feet.x, 0f, feet.z), Mathf.Atan2(-back.x, -back.z) * Mathf.Rad2Deg);
            Stage.Step();
            Stage.Cut();
            Shoot(PartsWith(Curtain), out Still with, out Still without);
            var foot = new V3(gate.x, 0f, gate.z);
            float low = Difference(with, without, foot, CurtainSide, 0.5f, 1.2f);
            float high = Difference(with, without, foot, CurtainSide, 1.2f, 1.9f);
            TestContext.WriteLine("the curtain changes the picture by " + low + " of 255 in its lower half and by " + high + " in its upper one");
            Assert.That(low, Is.GreaterThan(5f), "the lower half");
            Assert.That(high, Is.GreaterThan(5f), "the upper half");
        }

        private static Renderer[] PartsWith(string material)
        {
            Renderer[] parts = Array.FindAll(UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None),
                part => part.enabled && part.sharedMaterial != null && part.sharedMaterial.name == material);
            Assert.That(parts, Is.Not.Empty, "renderers with " + material);
            return parts;
        }

        // The same picture twice: with these parts and without them.
        private void Shoot(Renderer[] parts, out Still with, out Still without)
        {
            using (var camera = new StillCapture(Stage.View.View))
            {
                camera.Shoot(Width, Height, false);
                with = camera.Shoot(Width, Height, false);
                Array.ForEach(parts, part => part.enabled = false);
                without = camera.Shoot(Width, Height, false);
                Array.ForEach(parts, part => part.enabled = true);
            }
        }

        // Mean difference of the strongest colour over a field round a place, between two heights in metres.
        private float Difference(Still one, Still other, V3 place, float side, float low, float high)
        {
            Assert.That(Stage.View.TryProject(new V3(place.X - side, place.Y + low, place.Z), out float left, out float bottom, out _), Is.True);
            Assert.That(Stage.View.TryProject(new V3(place.X + side, place.Y + high, place.Z), out float right, out float top, out _), Is.True);
            float scale = Height / Canvas;
            int count = 0;
            long sum = 0;
            for (int y = Mathf.Max(0, (int)(bottom * scale)); y < Mathf.Min(Height, top * scale); y++)
            {
                for (int x = Mathf.Max(0, (int)(left * scale)); x < Mathf.Min(Width, right * scale); x++)
                {
                    Color32 a = one.Pixels[y * Width + x];
                    Color32 b = other.Pixels[y * Width + x];
                    sum += Mathf.Max(Mathf.Abs(a.r - b.r), Mathf.Max(Mathf.Abs(a.g - b.g), Mathf.Abs(a.b - b.b)));
                    count++;
                }
            }

            Assert.That(count, Is.GreaterThan(1000), "pixels between " + low + " and " + high + " m");
            return sum / (float)count;
        }
    }
}
