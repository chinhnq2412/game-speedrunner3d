#if UNITY_EDITOR
using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Constraints;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.Tests.Shared;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.TestTools.Constraints;
using Is = NUnit.Framework.Is;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// A fixed step and a frame of the game in the yard of zone 2: Tavi, all eight co-players with their brains, Klonk, the keys under
    /// every step, the marks and the snow. Nothing of it may allocate, or the garbage collector makes the phone stutter.
    /// The interface is not part of it; its own test stands with the interface.
    /// </summary>
    public sealed class FullStepTests
    {
        private const string ScenePath = "Assets/Game/Scenes/FloorLab.unity";
        private const float Dt = 1f / 60f;
        private const float Measured = 4f;
        private const float Stroll = 0.35f;

        private FloorLab _lab;
        private FootShades _shades;
        private CourseMap _course;
        private CrewDirector _crew;
        private RunnerMotion _tavi;
        private KlonkClock _klonk;
        private DangerView _danger;
        private float _way = 1f;
        private int _keys;
        private int _landings;
        private int _markSteps;

        /// <summary>Loads the lab for its floor and its snow, and brings the whole crew into the yard.</summary>
        /// <returns>The coroutine.</returns>
        [UnitySetUp]
        public IEnumerator SetUp()
        {
            yield return EditorSceneManager.LoadSceneAsyncInPlayMode(ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return null;
            _lab = Object.FindFirstObjectByType<FloorLab>();
            _shades = Object.FindFirstObjectByType<FootShades>();
            _lab.enabled = false;
            var progress = new ProgressData { level = FloorLab.MiddleLevel, runNumber = 1 };
            _course = new CourseMap(AreaReader.AllAreas());
            _klonk = new KlonkClock(_course.Data(AreaId.Zone2), _course);
            _crew = new CrewDirector(AreaReader.ReadFile<CrewData>("Crew/crew.json"), _course, () => progress, new List<DangerClock> { _klonk });
            _tavi = new RunnerMotion(RunnerMotion.MakeNumbers(), _course, () => progress.level);
            _tavi.Stepped += () => Step(_tavi, RunnerRank.Tavi);
            _tavi.Landed += full => Land(_tavi, full, RunnerRank.Tavi);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                int number = id;
                RunnerMotion motion = _crew.MotionOf(id);
                motion.Stepped += () => Step(motion, _crew.Crew[number].Rank);
                motion.Landed += full => Land(motion, full, _crew.Crew[number].Rank);
            }

            _tavi.Place(new V3(0f, 0f, 24f), 0f);
            _crew.OpenHall("S1", 1);
            Run(1f, 0f);
            _crew.BeginRun(1);
            Enter(AreaId.Zone1, 4f);
            Run(4f, 0f);
            Enter(AreaId.Plaza1, 14f);
            Run(25f, 0f);
            Enter(AreaId.Zone2, 1f);
            Run(4f, Stroll);
        }

        /// <summary>Four seconds of steps and frames in the yard, then marks, a wave, all events and the sprays one by one.</summary>
        [Test]
        public void AStepOfTheWholeGameMakesNoGarbage()
        {
            int there = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                there += _crew.Crew[id].Drawn && _crew.Crew[id].State.Area == AreaId.Zone2 ? 1 : 0;
            }

            Assert.That(there, Is.GreaterThanOrEqualTo(CrewRoster.Starters), "co-players that run in the yard");
            _keys = 0;
            _markSteps = 0;
            var wasteful = new List<string>();
            Measure("steps and frames", () => Run(Measured, Stroll), wasteful);
            Assert.That(_keys, Is.GreaterThan(40), "keys pressed");
            Assert.That(_markSteps, Is.GreaterThan(20), "steps with a mark on the floor");

            V3 place = _tavi.State.Feet;
            var none = new List<MarkArea>();
            var marks = new List<MarkArea>
            {
                new MarkArea { Area = AreaId.Zone2, M = 30f, U = 1f, Radius = 3f }, new MarkArea { Area = AreaId.Zone2, M = 36f, HalfM = 2f, HalfU = 6f }
            };
            Measure("marks", () => ShowMarks(marks, none), wasteful);
            Measure("wave", () => MakeWave(place), wasteful);
            for (int kind = 0; kind <= (int)SnowBurst.Bank; kind++)
            {
                var burst = (SnowBurst)kind;
                Measure(burst.ToString(), () => Throw(burst, place), wasteful);
            }

            Measure("sprays", () => Spray(place), wasteful);
            Debug.Log("[SpeedRunner] full step: " + there + " co-players in the yard, " + _keys + " keys pressed, " + _landings + " landings, " + _markSteps + " steps with marks");
            Assert.That(string.Join(", ", wasteful), Is.Empty);
        }

        private static void Measure(string name, TestDelegate run, List<string> wasteful)
        {
            // The first call may fill caches of the engine. Resolve() keeps the "not".
            run();
            IConstraint clean = ((IResolveConstraint)Is.Not.AllocatingGCMemory()).Resolve();
            if (!clean.ApplyTo(run).IsSuccess)
            {
                wasteful.Add(name);
            }
        }

        private void Enter(AreaId area, float m)
        {
            _tavi.Place(_course.ToWorld(area, m, 0f), 0f);
            _crew.EnterArea(area);
        }

        private void ShowMarks(IReadOnlyList<MarkArea> marks, IReadOnlyList<MarkArea> none)
        {
            Mark(marks);
            Frame();
            Mark(none);
            Frame();
        }

        private void MakeWave(V3 place)
        {
            _lab.Floor.Wave(place, 6f, 14f, 0.03f);
            Run(1f, 0f);
        }

        private void Throw(SnowBurst burst, V3 place)
        {
            _lab.Snow.Burst(burst, place, default, RunnerRank.CrewNear);
            Frame();
        }

        private void Spray(V3 place)
        {
            _lab.Snow.Spray(SnowSpray.Tyre, place, default);
            _lab.Snow.Spray(SnowSpray.SpinRing, place, default);
            Frame();
        }

        private void Run(float seconds, float push)
        {
            int count = Mathf.RoundToInt(seconds / Dt);
            for (int i = 0; i < count; i++)
            {
                // Up and down the yard, so that a long test does not end at its closed line.
                RunnerState state = _tavi.State;
                _way = state.Area != AreaId.Zone2 || state.M < 14f ? 1f : state.M > 44f ? -1f : _way;
                Tick(new RunnerInput { MoveZ = push * _way });
                Frame();
            }
        }

        // The order of UNITY_PLAN.md 3.3, without the rules of a run.
        private void Tick(in RunnerInput input)
        {
            _klonk.Tick(_tavi.State, Dt);
            _klonk.Fill(ref _danger);
            _tavi.Tick(input, Dt);
            _crew.Tick(_tavi.State, _danger, Dt);
            Mark(_danger.Marks);
            _markSteps += _danger.Marks != null && _danger.Marks.Count > 0 ? 1 : 0;
            if (_klonk.LandedNow)
            {
                _lab.Snow.Burst(SnowBurst.Stomp, _danger.Boot, default);
                _lab.Floor.Wave(_danger.Boot, 5f, 12f, 0.03f);
            }

            _lab.Floor.Tick(Dt);
        }

        private void Mark(IReadOnlyList<MarkArea> marks)
        {
            _lab.Floor.SetMarks(marks);
            _lab.Snow.SetMarks(marks);
        }

        private void Frame()
        {
            RunnerState tavi = _tavi.State;
            _shades.Begin();
            Shade(tavi);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewView view = _crew.Crew[id];
                if (view.Drawn)
                {
                    Shade(view.State);
                }
            }

            _shades.Show();
            _lab.Floor.Present(tavi.Feet, new Vector2(tavi.Velocity.X, tavi.Velocity.Z).magnitude);
            _lab.Snow.Present(new V3(tavi.Feet.X, tavi.Feet.Y + 3.5f, tavi.Feet.Z - 7f), Dt);
        }

        private void Shade(in RunnerState state)
        {
            if (_course.TryGround(state.Feet.X, state.Feet.Z, out GroundHit ground))
            {
                _shades.Add(new Vector3(state.Feet.X, ground.Y, state.Feet.Z), 0f, state.Feet.Y - ground.Y, 1f);
            }
        }

        private void Step(RunnerMotion runner, RunnerRank rank)
        {
            RunnerState state = runner.State;
            int key = _lab.Floor.FindKey(state.Area, state.Feet.X, state.Feet.Z);
            if (key >= 0)
            {
                _lab.Floor.Press(key);
                _keys++;
            }

            _lab.Snow.Step(state.Feet, new Vector2(state.Velocity.X, state.Velocity.Z).magnitude, state.Yaw, rank);
        }

        private void Land(RunnerMotion runner, bool full, RunnerRank rank)
        {
            _landings++;
            _lab.Snow.Burst(full ? SnowBurst.Land : SnowBurst.LandShort, runner.State.Feet, runner.State.Velocity, rank);
        }
    }
}
#endif
