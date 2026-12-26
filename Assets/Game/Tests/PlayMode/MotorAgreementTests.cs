using System;
using System.Collections;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using GameFactory.GameKit.Runtime;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Tests.Shared;
using UnityEngine;
using UnityEngine.TestTools;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>
    /// Test P1 of UNITY_PLAN.md: the runner of this game moves on deck shapes without the physics engine; on flat ground at the
    /// kit's own speed it must move like the kit's CharacterMotor, so that it keeps the feel the kit was tested with.
    /// </summary>
    public sealed class MotorAgreementTests
    {
        private const float Dt = 1f / 60f;
        private const float Seconds = 10f;
        private const float Allowed = 0.02f;

        private readonly List<UnityEngine.Object> _made = new List<UnityEngine.Object>();
        private CharacterMotor _kit;
        private RunnerMotion _runner;

        /// <summary>Puts both motors on the yard of zone 2, the kit's one on a flat collider.</summary>
        [SetUp]
        public void SetUp()
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "zone2").closedAt = 0f;
            var course = new CourseMap(areas);
            V3 start = course.ToWorld(AreaId.Zone2, 10f, 0f);

            var ground = new GameObject("flat ground").AddComponent<BoxCollider>();
            ground.size = new Vector3(400f, 1f, 400f);
            ground.transform.position = new Vector3(start.X, start.Y - 0.5f, start.Z);
            _made.Add(ground.gameObject);

            var body = new GameObject("kit motor");
            _made.Add(body);
            body.transform.position = new Vector3(start.X, start.Y, start.Z);
            body.layer = LayerMask.NameToLayer("Player");
            body.AddComponent<CharacterController>();
            _kit = body.AddComponent<CharacterMotor>();
            _kit.Configure(null, 1 << ground.gameObject.layer);
            _kit.Initialize(RunnerMotion.MakeNumbers());

            _runner = new RunnerMotion(RunnerMotion.MakeNumbers(), course, () => 0);
            _runner.Place(start, 0f);
            Physics.SyncTransforms();
        }

        /// <summary>Removes the objects.</summary>
        [TearDown]
        public void TearDown()
        {
            foreach (UnityEngine.Object made in _made)
            {
                UnityEngine.Object.Destroy(made);
            }

            _made.Clear();
        }

        /// <summary>Straight runs, stops, turns by a small and by a large angle and a slalom: at most 2 cm apart after 10 s.</summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator RunAndTurnLikeTheKit()
        {
            yield return Compare("run and turn", (tick, time) =>
            {
                float heading = time < 2f ? 0f : time < 3f ? 40f : time < 4.5f ? -70f : time < 6f ? 180f : 60f * Mathf.Sin(time * 3f);
                float push = time > 1.5f && time < 1.8f ? 0f : 1f;
                return Stick(heading, push);
            });
        }

        /// <summary>Taps and held jumps in a run and on the spot: at most 2 cm apart after 10 s, also in height.</summary>
        /// <returns>The test coroutine.</returns>
        [UnityTest]
        public IEnumerator JumpLikeTheKit()
        {
            yield return Compare("jump", (tick, time) =>
            {
                RunnerInput input = Stick(time < 5f ? 0f : 180f, time > 4f && time < 5f ? 0f : 1f);
                int phase = tick % 90;
                input.JumpPressed = phase == 10;
                input.JumpHeld = phase >= 10 && phase < (tick / 90 % 2 == 0 ? 70 : 13);
                return input;
            });
        }

        private static RunnerInput Stick(float heading, float push)
        {
            float turn = heading * Mathf.Deg2Rad;
            return new RunnerInput { MoveX = push * Mathf.Sin(turn), MoveZ = push * Mathf.Cos(turn) };
        }

        private IEnumerator Compare(string title, Func<int, float, RunnerInput> play)
        {
            float worst = 0f, worstHeight = 0f, worstAt = 0f, way = 0f;
            int steps = Mathf.RoundToInt(Seconds / Dt);
            V3 last = _runner.State.Feet;
            for (int tick = 0; tick < steps; tick++)
            {
                RunnerInput input = play(tick, tick * Dt);
                _kit.Step(Dt, new Vector2(input.MoveX, input.MoveZ), input.JumpPressed, input.JumpHeld);
                _runner.Tick(input, Dt);
                V3 feet = _runner.State.Feet;
                float apart = new Vector2(_kit.Feet.x - feet.X, _kit.Feet.z - feet.Z).magnitude;
                float high = Mathf.Abs(_kit.Feet.y - feet.Y);
                if (apart > worst)
                {
                    worst = apart;
                    worstAt = tick * Dt;
                }

                worstHeight = Mathf.Max(worstHeight, high);
                way += new Vector2(feet.X - last.X, feet.Z - last.Z).magnitude;
                last = feet;
                if (tick % 60 == 0)
                {
                    yield return null;
                }
            }

            string found = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0}: way {1:0.0} m in {2:0} s, apart at most {3:0.0000} m (at {4:0.00} s), in height at most {5:0.0000} m", title, way, Seconds, worst, worstAt, worstHeight);
            TestContext.WriteLine(found);
            Debug.Log("[SpeedRunner] P1 " + found);
            Assert.That(way, Is.GreaterThan(30f), "the runner really ran");
            Assert.That(worst, Is.LessThanOrEqualTo(Allowed), found);
            Assert.That(worstHeight, Is.LessThanOrEqualTo(Allowed), found);
        }
    }
}
