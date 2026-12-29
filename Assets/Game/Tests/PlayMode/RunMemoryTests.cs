using System;
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.Playtest;
using UnityEngine;
using UnityEngine.Profiling;
using UnityEngine.TestTools;
using TouchPhase = UnityEngine.InputSystem.TouchPhase;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Memory while the game is really played: a pilot runs, jumps, falls, dodges and banks in World.unity. WorldMemoryTests looks at a Tavi
    /// who stands. Steps, pictures and the scripts of the interface make no garbage, and run after run nothing stays behind.
    /// Each measure is taken a second time with something wasteful added, and has to find it.
    /// </summary>
    public sealed class RunMemoryTests : WorldFixture
    {
        private const int WarmUp = 120, Measured = 360;

        // So many of the 360 steps, and of the pictures, may leave something: a list that grows once, a number that is new in the interface.
        // Measured are 0 to 2, with up to 8 pieces in all; 6 with 80 pieces while fingers play and the pause panel opens.
        private const int Most = 8, MostPieces = 100;

        // While fingers play the game is saved once, 10 s after his first step: that is 5 pictures and 84 pieces more.
        private const int MostWithSave = 13, MostPiecesWithSave = 220;

        // What is wasteful on purpose comes at each footfall, 15 to 18 in the measured time, or in every so many pictures.
        private const int WastefulEvery = 20;

        // Bytes that may stay behind after each run. The whole Editor is counted; measured is nothing at all.
        private const long KeptPerRun = 32 * 1024;

        // Of the pictures with a finger the last ones show the pause panel.
        private const int PausedPictures = 120;

        private readonly int[] _pieces = new int[4], _found = new int[4];
        private int _pictures, _allPieces;
        private float _way;
        private bool _open;
        private Recorder _garbage;
        private Fingers _fingers;
        private object _kept;

        // One entry for each picture with garbage: its number, how often the game has been saved by then, the level, the coach marks that
        // are over, and the pieces in the four parts.
        private readonly List<string> _where = new List<string>();
        private RunSession _watched;
        private Action _think;

        // The parts of a picture in which the scripts of the scene run.
        private enum Round
        {
            Step,
            Update,
            LateUpdate,
            Drawing
        }

        /// <summary>Takes away what listens to the game and to the engine, and the touch screen.</summary>
        [TearDown]
        public void StopWatching()
        {
            if (_think != null)
            {
                _watched.Stepped -= _think;
                _watched = null;
                _think = null;
            }

            Canvas.preWillRenderCanvases -= OpenRound;
            Canvas.willRenderCanvases -= WasteWhileDrawing;
            Canvas.willRenderCanvases -= CloseDrawing;
            _fingers?.Dispose();
            _fingers = null;
        }

        /// <summary>The way through an area, with everybody else on it.</summary>
        /// <param name="area">The area.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator ARunMakesNoGarbage([Values(AreaId.Zone1, AreaId.Zone2, AreaId.Zone3, AreaId.Zone4, AreaId.Zone5, AreaId.Zone6, AreaId.Zone7, AreaId.Zone8)]
            AreaId area)
        {
            RunPilot pilot = Begin(area);
            yield return null;
            Garbage own = Measure(pilot, null, null);
            TestContext.WriteLine(area + ": " + own);
            Assert.That(own.Way, Is.GreaterThan(15f), "metres that he ran");
            Assert.That(own.Steps, Is.LessThanOrEqualTo(Most), "steps with garbage. " + own);
            Assert.That(own.Pictures, Is.LessThanOrEqualTo(Most), "pictures with garbage. " + own);
            Assert.That(own.Pieces, Is.LessThanOrEqualTo(MostPieces), "pieces of garbage. " + own);

            // One small array at each footfall, as a forgotten list would make it.
            var kept = new object[1];
            long footfalls = Session.Steps;
            void WasteAtFootfall()
            {
                if (Session.Steps != footfalls)
                {
                    footfalls = Session.Steps;
                    kept[0] = new byte[32];
                }
            }

            pilot = Begin(area);
            yield return null;
            Garbage step = Measure(pilot, WasteAtFootfall, null);
            TestContext.WriteLine(area + " with a wasteful footfall: " + step);
            Assert.That(step.Steps, Is.GreaterThan(Most), "the measure finds a wasteful footfall. " + step);

            // One more now and then in a picture, as a number that is written although it is the same.
            int pictures = 0;
            void WasteInPicture()
            {
                if (++pictures % WastefulEvery == 0)
                {
                    kept[0] = new byte[32];
                }
            }

            pilot = Begin(area);
            yield return null;
            Garbage picture = Measure(pilot, null, WasteInPicture);
            TestContext.WriteLine(area + " with a wasteful picture: " + picture);
            Assert.That(picture.Pictures, Is.GreaterThan(Most), "the measure finds a wasteful picture. " + picture);
        }

        /// <summary>
        /// The engine itself drives the game. Counted is what every script of the scene leaves in its steps and pictures, also those that the
        /// test above does not call, and what is done to draw the interface anew: once while the pilot runs through zone 1, and once while a
        /// finger on the touch screen runs and jumps in the hall and then lies there while the pause panel is open.
        /// </summary>
        /// <param name="finger">With the finger.</param>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator TheWholeSceneMakesNoGarbage([Values] bool finger)
        {
            return Through(Script());

            IEnumerator Script()
            {
                yield return Watch(finger, false);
                string all = Seen();
                TestContext.WriteLine("whole pictures: " + all);
                Assert.That(_way, Is.GreaterThan(10f), "metres that he ran");
                Assert.That(_pictures, Is.LessThanOrEqualTo(finger ? MostWithSave : Most), "pictures with garbage. " + all);
                Assert.That(_allPieces, Is.LessThanOrEqualTo(finger ? MostPiecesWithSave : MostPieces), "pieces of garbage. " + all);

                yield return Watch(finger, true);
                TestContext.WriteLine("whole pictures with wasteful scripts: " + Seen());
                foreach (Round round in Enum.GetValues(typeof(Round)))
                {
                    Assert.That(_found[(int)round], Is.GreaterThan(Most), "the measure finds waste in: " + round + ". " + Seen());
                }
            }
        }

        /// <summary>Six runs from the hall to a prize on plaza 1, a fall in each: afterwards there is as much in memory as after the second one.</summary>
        /// <returns>The coroutine.</returns>
        [UnityTest]
        public IEnumerator RunAfterRunNothingStaysBehind()
        {
            const int runs = 4;
            Stage.HeldLevel = 1;
            RunOnce();
            RunOnce();
            yield return null;
            Kept before = Count();
            for (int i = 0; i < runs; i++)
            {
                RunOnce();
                yield return null;
            }

            Kept after = Count();
            TestContext.WriteLine("after two runs " + before + "; after " + runs + " more " + after);
            Assert.That(after.Objects - before.Objects, Is.LessThan(runs), "objects of the engine that stay behind");
            Assert.That(after.Managed - before.Managed, Is.LessThan(runs * KeptPerRun), "bytes that stay behind");

            // One mesh and a list of a run that nobody takes away. Counted anew before it: what an old place on the stack still held goes late.
            after = Count();
            var leak = new List<object>();
            for (int i = 0; i < runs; i++)
            {
                leak.Add(new Mesh { name = "left behind" });
                leak.Add(new byte[2 * KeptPerRun]);
            }

            Kept leaking = Count();
            GC.KeepAlive(leak);
            foreach (object item in leak)
            {
                if (item is Mesh mesh)
                {
                    UnityEngine.Object.DestroyImmediate(mesh);
                }
            }

            Assert.That(leaking.Objects - after.Objects, Is.GreaterThanOrEqualTo(runs), "the count finds objects that stay behind");
            Assert.That(leaking.Managed - after.Managed, Is.GreaterThan(runs * KeptPerRun), "the count finds bytes that stay behind");
        }

        private RunPilot Begin(AreaId area)
        {
            Stage.HeldLevel = -1;
            Stage.LetGo();

            // Nobody gets through Press Hall or what comes after it slowly, and at the start of the hall he would stand under a head: there he begins in the first rest.
            bool hall = area == AreaId.Zone5;
            Stage.SetLevel(area >= AreaId.Zone5 ? QuickEnough(area) : 4);
            Stage.Enter(area, hall ? 28f : 1f);
            RunPilot pilot = Stage.Pilot();
            pilot.Yard = YardPlan.StopAndPass;
            pilot.Begin();
            return pilot;
        }

        private void RunOnce()
        {
            Session.OpenHall("S1");
            RunPilot pilot = Stage.Pilot();
            pilot.FallAtGap = 2;
            pilot.Banks = true;
            pilot.BanksFrom = AreaId.Plaza1;
            pilot.Begin();
            Assert.That(Stage.Drive(pilot, () => Session.Phase == RunPhase.Result, 90f), Is.GreaterThan(0f), "the run ends");
            Assert.That(Session.Rules.WasBanked, Is.True, "with a prize");
            Stage.LetGo();
            Stage.Run(2f);
        }

        // The game is stepped as the engine does it: the session makes a step and shows a picture. What the pilot thinks is not counted.
        private Garbage Measure(RunPilot pilot, Action inStep, Action inPicture)
        {
            RunSession session = Session;
            for (int i = 0; i < WarmUp; i++)
            {
                Stage.Follow(pilot.Next(session.Tavi, session.Danger, Dt));
                session.Advance();
                session.Present(Dt);
            }

            Recorder garbage = NewRecorder();
            if (inStep != null)
            {
                session.Stepped += inStep;
            }

            var found = new Garbage();
            V3 last = session.Tavi.Feet;
            for (int i = 0; i < Measured; i++)
            {
                Stage.Follow(pilot.Next(session.Tavi, session.Danger, Dt));
                garbage.enabled = false;
                garbage.enabled = true;
                session.Advance();
                garbage.enabled = false;
                int step = garbage.sampleBlockCount;
                garbage.enabled = true;
                session.Present(Dt);
                if (inPicture != null)
                {
                    inPicture();
                }

                garbage.enabled = false;
                found.Add(step, garbage.sampleBlockCount, Flat(session.Tavi.Feet, last));
                last = session.Tavi.Feet;
            }

            if (inStep != null)
            {
                session.Stepped -= inStep;
            }

            return found;
        }

        // The same with the engine's own steps and pictures: from the first to the last script of each round, and the drawing of the interface.
        private IEnumerator Watch(bool finger, bool wasteful)
        {
            StopWatching();
            yield return OpenNew();
            RunPilot pilot = null;
            if (finger)
            {
                Stage.Put(AreaId.Hall, -15f, 0f, 0f);
                Stage.Step();
                _fingers = new Fingers(Stage);
            }
            else
            {
                pilot = Begin(AreaId.Zone1);
            }

            _garbage = NewRecorder();
            _garbage.enabled = false;
            _open = false;
            var watch = new GameObject("watch");
            watch.AddComponent<FirstScript>().Runs = OpenRound;
            watch.AddComponent<LastScript>().Runs = CloseRound;
            if (wasteful)
            {
                watch.AddComponent<WastefulScript>();
                Canvas.willRenderCanvases += WasteWhileDrawing;
            }

            Canvas.preWillRenderCanvases += OpenRound;
            Canvas.willRenderCanvases += CloseDrawing;
            if (pilot != null)
            {
                _watched = Session;
                _think = () =>
                {
                    CloseRound(Round.Step);
                    Stage.Follow(pilot.Next(Session.Tavi, Session.Danger, Dt));
                    OpenRound();
                };
                _watched.Stepped += _think;
            }

            Session.Manual = false;
            V3 last = Session.Tavi.Feet;
            for (int i = -WarmUp; i < Measured; i++)
            {
                if (i == 0)
                {
                    Array.Clear(_found, 0, _found.Length);
                    _pictures = 0;
                    _allPieces = 0;
                    _way = 0f;
                    _where.Clear();
                }

                Array.Clear(_pieces, 0, _pieces.Length);
                if (finger)
                {
                    Play(i + WarmUp);
                }

                yield return null;
                int pieces = 0;
                for (int round = 0; round < _pieces.Length; round++)
                {
                    _found[round] += _pieces[round] > 0 ? 1 : 0;
                    pieces += _pieces[round];
                }

                _pictures += pieces > 0 ? 1 : 0;
                _allPieces += pieces;
                if (pieces > 0)
                {
                    int saves = ((ProgressService)Session.Progress).Writes;
                    _where.Add(i + WarmUp + " (" + saves + " saves, level " + Saved.level + ", marks " + Saved.tips + "): " + string.Join("/", _pieces));
                }

                _way += Flat(Session.Tavi.Feet, last);
                last = Session.Tavi.Feet;
            }

            Session.Manual = true;
            Assert.That(Session.Phase, Is.EqualTo(finger ? RunPhase.Paused : RunPhase.Zone));
            Assert.That(UiProbe.Find("Popups/Pause").gameObject.activeInHierarchy, Is.EqualTo(finger), "the pause panel is open");
            StopWatching();
        }

        // What the finger does before a picture: it lands on the stick, runs in bends, and a second one taps on the jump button now and then.
        private void Play(int picture)
        {
            Vector2 stick = Fingers.Centre("Controls/Stick");
            Vector2 at = picture == 0 ? stick : stick + new Vector2(80f * Mathf.Sin(0.05f * picture), -100f);
            _fingers.Touch(1, picture == 0 ? TouchPhase.Began : TouchPhase.Moved, at);
            int beat = picture % 60;
            if (beat == 30 || beat == 33)
            {
                _fingers.Touch(2 + picture / 60, beat == 30 ? TouchPhase.Began : TouchPhase.Ended, Fingers.Centre("Controls/Jump"));
            }

            if (picture == WarmUp + Measured - PausedPictures)
            {
                Session.Command(UiCommand.Pause, 0);
            }
        }

        private void OpenRound()
        {
            _open = true;
            _garbage.enabled = false;
            _garbage.enabled = true;
        }

        private void CloseRound(Round round)
        {
            if (_open)
            {
                _garbage.enabled = false;
                _pieces[(int)round] += _garbage.sampleBlockCount;
                _open = false;
            }
        }

        private void CloseDrawing()
        {
            CloseRound(Round.Drawing);
        }

        private void WasteWhileDrawing()
        {
            if (Time.frameCount % WastefulEvery == 0)
            {
                _kept = new byte[32];
            }
        }

        private string Seen()
        {
            return "garbage in " + _pictures + " of " + Measured + " pictures, " + _allPieces + " pieces; in steps " + _found[0] + ", Update " + _found[1] + ", LateUpdate " +
                _found[2] + ", drawing the interface " + _found[3] + "; " + _way + " m; picture and pieces: " + string.Join(", ", _where);
        }

        private static Recorder NewRecorder()
        {
            Recorder garbage = Recorder.Get("GC.Alloc");
            garbage.FilterToCurrentThread();
            return garbage;
        }

        // What a finalizer or the end of another object sets free goes in the next round only: until a round finds nothing more.
        private static Kept Count()
        {
            const int mostRounds = 8;
            long managed = long.MaxValue;
            for (int round = 0; round < mostRounds; round++)
            {
                GC.Collect();
                GC.WaitForPendingFinalizers();
                long now = GC.GetTotalMemory(true);
                if (now >= managed)
                {
                    break;
                }

                managed = now;
            }

            return new Kept { Managed = managed, Objects = Resources.FindObjectsOfTypeAll<UnityEngine.Object>().Length };
        }

        private struct Garbage
        {
            public int Steps, Pictures, Pieces;
            public float Way;

            public void Add(int inStep, int inPicture, float way)
            {
                Steps += inStep > 0 ? 1 : 0;
                Pictures += inPicture > 0 ? 1 : 0;
                Pieces += inStep + inPicture;
                Way += way;
            }

            public override string ToString()
            {
                return "garbage in " + Steps + " of " + Measured + " steps and in " + Pictures + " pictures, " + Pieces + " pieces, " + Way + " m";
            }
        }

        private struct Kept
        {
            public long Managed;
            public int Objects;

            public override string ToString()
            {
                return Managed / 1024 + " KB and " + Objects + " objects";
            }
        }

        // Runs before every other script in each round of the engine.
        [DefaultExecutionOrder(-32000)]
        private sealed class FirstScript : MonoBehaviour
        {
            public Action Runs { get; set; }

            private void FixedUpdate()
            {
                Runs();
            }

            private void Update()
            {
                Runs();
            }

            private void LateUpdate()
            {
                Runs();
            }
        }

        // Runs after every other script.
        [DefaultExecutionOrder(32000)]
        private sealed class LastScript : MonoBehaviour
        {
            public Action<Round> Runs { get; set; }

            private void FixedUpdate()
            {
                Runs(Round.Step);
            }

            private void Update()
            {
                Runs(Round.Update);
            }

            private void LateUpdate()
            {
                Runs(Round.LateUpdate);
            }
        }

        // A script that makes something new now and then in every round although nothing has changed.
        private sealed class WastefulScript : MonoBehaviour
        {
            public object Kept { get; private set; }

            private void FixedUpdate()
            {
                Waste();
            }

            private void Update()
            {
                Waste();
            }

            private void LateUpdate()
            {
                Waste();
            }

            private void Waste()
            {
                if (Time.frameCount % WastefulEvery == 0)
                {
                    Kept = new byte[32];
                }
            }
        }
    }
}
