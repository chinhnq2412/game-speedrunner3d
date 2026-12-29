using System.Collections;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using Unity.Profiling;
using Unity.Profiling.LowLevel;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// What only a phone does: it draws everything once behind the title screen, and it keeps the picture even with fewer pixels. When it does
    /// the second one is decided by PictureRules, see PictureRulesTests.
    /// </summary>
    public sealed class PhonePictureTests : WorldFixture
    {
        // A second and a half on a phone. More would be felt by who taps RUN at once.
        private const int MostPictures = 45;

        /// <summary>The Editor and a computer have neither: every picture and every test there is as before.</summary>
        [Test]
        public void OnlyAPhoneHasThem()
        {
            Assert.That(Session.WarmUp, Is.Null);
            Assert.That(Object.FindFirstObjectByType<PictureKeeper>(FindObjectsInactive.Include), Is.Null);
        }

        /// <summary>The engine knows the three times by these names. A wrong one would give 0, and no fast phone would ever be found.</summary>
        /// <param name="name">Name of a time.</param>
        [TestCase(PictureKeeper.ChipTime)]
        [TestCase(PictureKeeper.MainTime)]
        [TestCase(PictureKeeper.RenderTime)]
        public void TheEngineKnowsTheTimes(string name)
        {
            using (ProfilerRecorder time = ProfilerRecorder.StartNew(ProfilerCategory.Render, name))
            {
                Assert.That(time.Valid, Is.True, name);
                Assert.That(time.UnitType, Is.EqualTo(ProfilerMarkerDataUnit.TimeNanoseconds), name);
            }
        }

        /// <summary>Behind the title it goes along the whole road, picture by picture, and leaves nothing changed.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator EverythingIsDrawnOnceBehindTheTitle()
        {
            Session.OpenHome();
            yield return Pictures(90);
            Camera view = Stage.View.View;
            Assert.That(Session.Phase, Is.EqualTo(RunPhase.Home));
            Assert.That(view.cullingMask, Is.Zero, "the title hides the world");
            Vector3 stands = view.transform.position;
            Quaternion looks = view.transform.rotation;
            Color fog = RenderSettings.fogColor;
            RunnerState tavi = Session.Tavi;

            PictureWarmUp round = Object.FindFirstObjectByType<GameModule>().MakeWarmUp();
            Assert.That(round.Pictures, Is.InRange(20, MostPictures));
            foreach (string late in new[] { "Snow in the air", "Snow crowns", "Trails" })
            {
                Assert.That(round.Draws(MaterialOf(late)), Is.True, late + ", which nobody sees before Tavi runs");
            }

            Session.WarmUp = round;
            float farthest = 0f;
            int count = 0;
            while (Session.WarmUp != null)
            {
                Assert.That(count, Is.LessThan(MostPictures), "it ends");
                Session.Present(Dt);
                Assert.That(view.cullingMask != 0, Is.EqualTo(count < round.Pictures), "picture " + count + " shows the world, the last one only tidies up");
                farthest = Mathf.Max(farthest, view.transform.position.z);
                count++;
                yield return null;
            }

            Assert.That(count, Is.EqualTo(round.Pictures + 1));
            Assert.That(farthest, Is.GreaterThan(Session.Course.ToWorld(AreaId.Zone9, 0f, 0f).Z), "up to the last zone");
            yield return Pictures(2);
            Assert.That(view.cullingMask, Is.Zero, "hidden again");
            Assert.That(view.transform.position, Is.EqualTo(stands));
            Assert.That(Quaternion.Angle(view.transform.rotation, looks), Is.LessThan(0.01f));
            Assert.That(RenderSettings.fogColor, Is.EqualTo(fog), "the light of the hall");
            Assert.That(Session.Tavi.Feet, Is.EqualTo(tavi.Feet));
        }

        /// <summary>Who taps RUN at once gets the hall at once. The rest is drawn behind the next title.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator RunDoesNotWaitForIt()
        {
            Session.OpenHome();
            yield return Pictures(90);
            Session.WarmUp = Object.FindFirstObjectByType<GameModule>().MakeWarmUp();
            yield return Pictures(3);
            Session.OpenHall("S0");
            yield return Pictures(60);
            Assert.That(Session.WarmUp, Is.Not.Null);
            Assert.That(Stage.View.View.cullingMask, Is.Not.Zero, "the hall is in the picture");
            Assert.That(Stage.View.View.transform.position.z, Is.LessThan(Session.Course.ToWorld(AreaId.Zone1, 0f, 0f).Z), "the camera stands in it");
            Session.OpenHome();
            yield return Pictures(150);
            Assert.That(Session.WarmUp, Is.Null);
        }

        /// <summary>Fewer pixels while the phone is slow, and at the end the pipeline has its own number again: no file changes.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ASlowPhoneDrawsFewerPixels()
        {
            int rate = Application.targetFrameRate;
            var rules = new PictureRules();
            var keeper = new GameObject("Picture keeper of the test").AddComponent<PictureKeeper>();
            keeper.Connect(Session, Object.FindFirstObjectByType<UI.GameUi>(), rules);
            float usual = keeper.Scale;
            Assert.That(GraphicsSettings.currentRenderPipeline, Is.Not.Null);
            Assert.That(usual, Is.EqualTo(0.8f).Within(0.001f), "the number of ProjectSetup");
            rules.SetScreen(90.0);
            for (int i = 1; i < 500 && rules.Step == 0; i++)
            {
                rules.Look(i % 3 == 0 ? 1f / 30f : 1f / 45f, 25f, 9f, true, false);
            }

            keeper.Apply();
            Assert.That(keeper.Scale, Is.EqualTo(0.81f * usual).Within(0.001f));
            Assert.That(Application.targetFrameRate, Is.EqualTo(PictureRules.UsualRate));
            Object.Destroy(keeper.gameObject);
            yield return null;
            var after = new GameObject("Picture keeper after it").AddComponent<PictureKeeper>();
            after.Connect(Session, Object.FindFirstObjectByType<UI.GameUi>(), new PictureRules());
            Assert.That(after.Scale, Is.EqualTo(usual), "as before");
            Assert.That(Application.targetFrameRate, Is.EqualTo(rate));
            Object.Destroy(after.gameObject);
            yield return null;
        }

        private static Material MaterialOf(string name)
        {
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                foreach (Renderer shown in root.GetComponentsInChildren<Renderer>(true))
                {
                    if (shown.name == name)
                    {
                        return shown.sharedMaterial;
                    }
                }
            }

            throw new AssertionException("nothing is called " + name);
        }

        private IEnumerator Pictures(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Session.Present(Dt);
                yield return null;
            }
        }
    }
}
