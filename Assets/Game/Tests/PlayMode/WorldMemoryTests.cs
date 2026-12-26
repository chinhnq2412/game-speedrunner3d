using System.Collections;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// The whole game makes no garbage while it is played: steps and pictures of World.unity with rules, crew, Klonk, snow, sound,
    /// camera and interface. FullStepTests looks at the floor alone and says which part of it is wasteful.
    /// </summary>
    public sealed class WorldMemoryTests : WorldFixture
    {
        private const int WarmUp = 180, Measured = 240;

        // A new number in the interface is a new text: about one for each footfall, and one for a level or a km/h more.
        private const int Most = Measured / 8;

        /// <summary>Everybody trains, strolls and looks at shoes, and Tavi runs through the hall.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheHallMakesNoGarbage()
        {
            Session.OpenHall("S0");
            Stage.Head(0f, 0.4f);
            yield return null;
            Judge("hall");
        }

        /// <summary>A run through zone 1 with the co-players.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheWayMakesNoGarbage()
        {
            Stage.Enter(AreaId.Zone1, 1f);
            Stage.Step();
            yield return null;
            Judge("zone 1");
        }

        /// <summary>The yard, where Klonk hops at Tavi and his ring lies on the floor.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheYardMakesNoGarbage()
        {
            Stage.Enter(AreaId.Zone2, 9f);
            Stage.Step();
            yield return null;
            Judge("yard");
        }

        // The game is stepped as the engine does it: the session makes a step and shows a picture. Each kind is counted by itself, and
        // the views once more, so that the message says where the garbage comes from.
        private void Judge(string name)
        {
            RunSession session = Session;
            WorldStage stage = Stage;
            for (int i = 0; i < WarmUp; i++)
            {
                session.Advance();
                session.Present(Dt);
            }

            Recorder garbage = Recorder.Get("GC.Alloc");
            garbage.FilterToCurrentThread();
            int wastefulSteps = 0;
            int wastefulPictures = 0;
            int inSteps = 0;
            int inPictures = 0;
            int rings = 0;
            for (int i = 0; i < Measured; i++)
            {
                garbage.enabled = false;
                garbage.enabled = true;
                session.Advance();
                garbage.enabled = false;
                int step = garbage.sampleBlockCount;
                garbage.enabled = true;
                session.Present(Dt);
                garbage.enabled = false;
                int picture = garbage.sampleBlockCount;
                inSteps += step;
                inPictures += picture;
                wastefulSteps += step > 0 ? 1 : 0;
                wastefulPictures += picture > 0 ? 1 : 0;
                rings += session.Danger.RingLocked ? 1 : 0;
            }

            V3 feet = session.Tavi.Feet;
            V3 eye = stage.View.Eye;
            string parts = "floor " + CountOf(garbage, () => stage.Floor.Present(feet, 6f)) + ", snow " + CountOf(garbage, () => stage.Snow.Present(eye, Dt)) +
                           ", camera " + CountOf(garbage, () => stage.View.Present(1f, new Vector3(feet.X, feet.Y, feet.Z), Dt));
            string all = name + ": garbage in " + wastefulSteps + " of " + Measured + " steps (" + inSteps + " pieces) and in " + wastefulPictures + " pictures (" + inPictures +
                         " pieces); alone: " + parts + "; " + rings + " steps with a locked ring";
            TestContext.WriteLine(all);
            Assert.That(wastefulSteps, Is.LessThanOrEqualTo(Most), all);
            Assert.That(wastefulPictures, Is.LessThanOrEqualTo(Most), all);
        }

        private static int CountOf(Recorder garbage, System.Action run)
        {
            run();
            garbage.enabled = false;
            garbage.enabled = true;
            run();
            garbage.enabled = false;
            return garbage.sampleBlockCount;
        }
    }
}
