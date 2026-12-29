using System;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using UnityEngine;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Klonk is 6 m high and lands beside a slow runner whose camera is 7 m away. While he comes down his face has to be in the picture as
    /// often as the camera of the design allows: a landing without a face is only a pair of boots.
    /// </summary>
    public sealed class KlonkFaceTests : WorldFixture
    {
        private const float Narrow = 1920f / 1080f;

        // The last part of a hop, in which a person looks at him and not at the way.
        private const float LooksAtHim = 0.7f;

        // His face in the model as it stands, metres from the ground and in front of the middle; sr_klonk.py.
        private const float EyesUp = 5.42f, MouthUp = 5f, FaceAhead = 0.95f;

        // The hop of the first version, against which the gain is written down.
        private const float HopBefore = 3.2f;

        /// <summary>The share of the pictures before a landing in which his eyes and his mouth are in the picture.</summary>
        /// <param name="level">Tavi's level, held.</param>
        /// <param name="least">
        /// The least share, a little below the 59, 58, 49 and 16 percent that the game reaches with the camera that looks along the road. At level
        /// 52 Tavi has run past him before he lands: most of the hop is over him or behind him, and only another camera would show more.
        /// </param>
        [TestCase(5, 0.5f)]
        [TestCase(12, 0.5f)]
        [TestCase(24, 0.45f)]
        [TestCase(52, 0.12f)]
        public void HisFaceIsInThePictureBeforeALanding(int level, float least)
        {
            Stage.HeldLevel = level;
            Stage.View.View.aspect = Narrow;
            Transform model = Stage.Klonk.GetComponentInChildren<Animator>(true).transform;
            Transform head = Array.Find(model.GetComponentsInChildren<Transform>(true), bone => bone.name == "Head");
            Assert.That(head, Is.Not.Null, "the bone of his head");
            Stage.Enter(AreaId.Plaza1, 18f);
            Stage.Step();
            Vector3 eyes = head.InverseTransformPoint(model.TransformPoint(new Vector3(0f, EyesUp, FaceAhead)));
            Vector3 mouth = head.InverseTransformPoint(model.TransformPoint(new Vector3(0f, MouthUp, FaceAhead)));
            Assert.That(model.InverseTransformPoint(head.position).y, Is.EqualTo(4.6f).Within(0.2f), "he stands, and his head is where the face was measured");

            var pilot = new RunPilot(Session.Course) { Yard = YardPlan.StopAndPass, Banks = true, BanksFrom = AreaId.Plaza2 };
            pilot.Begin();
            int pictures = 0, faces = 0, eyesOnly = 0, before = 0;
            float took = Stage.Drive(pilot, () =>
            {
                DangerView danger = Session.Danger;
                KlonkClock klonk = Session.Klonk;
                bool comes = klonk.Stage == KlonkStage.Stomping || klonk.Stage == KlonkStage.SpringBack;
                if (klonk.Box > 0 && comes && danger.Marks.Count > 0 && danger.Marks[0].TimeLeft <= LooksAtHim && klonk.Overhead(Session.Tavi))
                {
                    pictures++;
                    Vector3 up = head.TransformPoint(eyes);
                    bool sees = InPicture(up);
                    eyesOnly += sees ? 1 : 0;
                    faces += sees && InPicture(head.TransformPoint(mouth)) ? 1 : 0;
                    before += InPicture(Upright(model, klonk, EyesUp)) && InPicture(Upright(model, klonk, MouthUp)) ? 1 : 0;
                }

                return Session.Phase == RunPhase.Result || Session.Phase == RunPhase.KnockOut;
            }, 60f);
            Assert.That(took, Is.GreaterThan(0f), "the run ends");
            Assert.That(pictures, Is.GreaterThan(40), "pictures before a landing");
            float share = faces / (float)pictures;
            TestContext.WriteLine("level " + level + ": face in " + share.ToString("P0") + " of " + pictures + " pictures before a landing, eyes in " +
                (eyesOnly / (float)pictures).ToString("P0") + "; upright and with a hop of 3.2 m it was " + (before / (float)pictures).ToString("P0"));
            Assert.That(share, Is.GreaterThan(least), "share of the pictures with his face");
            Assert.That(faces, Is.GreaterThan(before), "more than with the high hop");
        }

        private bool InPicture(Vector3 point)
        {
            return WorldSight.InFrame(Stage.View.View, Narrow, point, out float depth) && depth > 0f;
        }

        // The same place of his face without the lean and with the old height of a stomp.
        private static Vector3 Upright(Transform model, KlonkClock klonk, float height)
        {
            float more = klonk.Stage == KlonkStage.Stomping ? klonk.Lift * (HopBefore / KlonkClock.StompHeight - 1f) : 0f;
            return model.position + Quaternion.Euler(0f, model.eulerAngles.y, 0f) * new Vector3(0f, height + more, FaceAhead);
        }
    }
}
