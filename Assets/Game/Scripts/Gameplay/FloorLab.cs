using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The small session of the scene FloorLab: Tavi and two stand-ins for the crew run along a floor with the real motor, the real
    /// step clock and the real player camera, press the keys and throw up snow. Nothing is scored and nothing is saved.
    /// The Editor captures and the tests move it by hand with <see cref="Advance"/> and <see cref="Present"/>, also outside Play Mode.
    /// </summary>
    /// <remarks>
    /// In Play Mode: 1, 2, 3 choose 6, 12 and 24 m/s, N goes to the next floor, B changes between the two snow sets.
    /// The closed end of the yard is opened here, because the ramp behind it exists only on an open road.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class FloorLab : MonoBehaviour
    {
        /// <summary>Length of a fixed step in seconds.</summary>
        public const float Dt = 1f / 60f;

        /// <summary>Level with 6, 12 and 24 m/s.</summary>
        public const int SlowLevel = 0, MiddleLevel = 17, FastLevel = SpeedLadder.MaxLevel;

        private const float EndMargin = 2f;
        private const string ScarfShape = "stream";

        // The scarf hangs up to this speed and flies straight back at a sprint.
        private const float ScarfFrom = 1f, ScarfFlies = 13f;

        [Header("Data")]
        [SerializeField] private TextAsset[] _areaFiles = Array.Empty<TextAsset>();
        [SerializeField] private TextAsset[] _keyFiles = Array.Empty<TextAsset>();
        [SerializeField] private FloorArt _art;
        [SerializeField] private SnowTuning _tuning;

        [Header("Scene")]
        [SerializeField] private KeyFloor _floor;
        [SerializeField] private SnowKick _snow;
        [SerializeField] private FootShades _shades;
        [SerializeField] private AreaLight _light;
        [SerializeField] private Camera _camera;

        [Tooltip("Models of the runners; the first one is Tavi.")]
        [SerializeField] private Transform[] _bodies = Array.Empty<Transform>();
        [Tooltip("Clips for 6, 12 and 24 m/s: one loop is two steps, the left foot lands at its start.")]
        [SerializeField] private AnimationClip[] _gaits = Array.Empty<AnimationClip>();

        [Header("Start in Play Mode")]
        [SerializeField] private AreaId _area = AreaId.Zone2;
        [SerializeField] private int _level = MiddleLevel;

        private readonly CameraRules _view = new CameraRules();
        private Runner[] _runners = Array.Empty<Runner>();
        private List<AreaData> _areas;
        private PaletteData _palette;
        private CourseMap _course;
        private float _startM;
        private float _startU;

        /// <summary>The ground of the whole road, without the closed end of the yard.</summary>
        public CourseMap Course => _course;

        /// <summary>The key floor.</summary>
        public KeyFloor Floor => _floor;

        /// <summary>The snow.</summary>
        public SnowKick Snow => _snow;

        /// <summary>The snow numbers with the active set.</summary>
        public SnowTuning Tuning => _tuning;

        /// <summary>The player camera.</summary>
        public Camera View => _camera;

        /// <summary>Tavi's state after the last fixed step.</summary>
        public RunnerState Tavi => _runners[0].Motion.State;

        /// <summary>Steps of Tavi since the start.</summary>
        public int Steps => _runners[0].Steps;

        /// <summary>Fixed steps since Tavi's last footfall.</summary>
        public int TicksSinceStep => _runners[0].Since;

        /// <summary>World point of Tavi's last footfall.</summary>
        public Vector3 LastFoot => _runners[0].Foot;

        /// <summary>Key under Tavi's last footfall, -1 before the first one.</summary>
        public int LastKey => _runners[0].Key;

        /// <summary>Sets all references. For the builder of the scene.</summary>
        /// <param name="areaFiles">The eleven area files.</param>
        /// <param name="keyFiles">The eleven key files.</param>
        /// <param name="art">Materials and colours.</param>
        /// <param name="tuning">Numbers of the snow.</param>
        public void SetData(TextAsset[] areaFiles, TextAsset[] keyFiles, FloorArt art, SnowTuning tuning)
        {
            _areaFiles = areaFiles;
            _keyFiles = keyFiles;
            _art = art;
            _tuning = tuning;
        }

        /// <summary>Sets the parts of the scene. For the builder of the scene.</summary>
        /// <param name="floor">The key floor.</param>
        /// <param name="snow">The snow.</param>
        /// <param name="shades">The shades below the feet.</param>
        /// <param name="areaLight">The light.</param>
        /// <param name="view">The camera.</param>
        /// <param name="bodies">Models of the runners, Tavi first.</param>
        /// <param name="gaits">Clips for 6, 12 and 24 m/s.</param>
        public void SetScene(KeyFloor floor, SnowKick snow, FootShades shades, AreaLight areaLight, Camera view, Transform[] bodies, AnimationClip[] gaits)
        {
            _floor = floor;
            _snow = snow;
            _shades = shades;
            _light = areaLight;
            _camera = view;
            _bodies = bodies;
            _gaits = gaits;
        }

        /// <summary>Reads the data and builds the whole floor.</summary>
        public void Load()
        {
            _areas = AreaFiles.ReadAreas(_areaFiles);
            _areas.Find(area => area.id == "zone2").closedAt = 0f;
            _areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            _palette = _art.ReadPalette();
            _course = new CourseMap(_areas);
            _floor.Load(_areas, AreaFiles.ReadKeys(_keyFiles));
            _snow.Connect(_art, _tuning, _floor);
            _shades.Connect(_art);
        }

        /// <summary>Removes everything that <see cref="Load"/> made. Outside Play Mode the engine does not do it.</summary>
        public void Unload()
        {
            _snow.Release();
            _shades.Release();
            _floor.Unload();
            _runners = Array.Empty<Runner>();
        }

        /// <summary>Puts the runners on a floor, at rest and facing along the road.</summary>
        /// <param name="area">The hall or a zone.</param>
        /// <param name="m">Tavi's place along the area in metres.</param>
        /// <param name="u">Tavi's place across, plus to the left.</param>
        /// <param name="level">Level of all runners.</param>
        /// <param name="crew">For each stand-in its place from Tavi: x to the right, y along the road. Fewer places leave the rest out.</param>
        public void Begin(AreaId area, float m, float u, int level, params Vector2[] crew)
        {
            _area = area;
            _level = level;
            _startM = m;
            _startU = u;
            _runners = new Runner[Mathf.Min(_bodies.Length, 1 + crew.Length)];
            for (int i = 0; i < _bodies.Length; i++)
            {
                _bodies[i].gameObject.SetActive(i < _runners.Length);
            }

            for (int i = 0; i < _runners.Length; i++)
            {
                Vector2 from = i == 0 ? Vector2.zero : crew[i - 1];
                var runner = new Runner
                {
                    Motion = new RunnerMotion(RunnerMotion.MakeNumbers(), _course, () => _level),
                    Body = _bodies[i],
                    Rank = i == 0 ? RunnerRank.Tavi : RunnerRank.CrewNear,
                    Lane = -(u - from.x),
                    Key = -1
                };
                Dress(runner);
                runner.Motion.Stepped += () => OnStep(runner);
                runner.Motion.TookOff += () => _snow.Burst(SnowBurst.TakeOff, runner.Motion.State.Feet, runner.Motion.State.Velocity, runner.Rank);
                runner.Motion.Landed += full => _snow.Burst(full ? SnowBurst.Land : SnowBurst.LandShort, runner.Motion.State.Feet, runner.Motion.State.Velocity, runner.Rank);
                runner.Motion.Place(_course.ToWorld(area, m + from.y, u - from.x + BendAt(area, m + from.y)), 0f);
                _runners[i] = runner;
            }

            _snow.Restart();
            _light.Show(_palette, _areas.Find(data => data.id == IdOf(area)));
            _view.Snap(Tavi);
        }

        /// <summary>Moves runners and keys by one fixed step. The runners go straight ahead, follow the bends and jump over gaps.</summary>
        public void Advance()
        {
            foreach (Runner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                float lane = runner.Lane - BendAt(state.Area, state.M);
                float side = Mathf.Clamp(1.5f * (lane - state.Feet.X), -0.4f, 0.4f);
                var input = new RunnerInput { MoveX = side, MoveZ = Mathf.Sqrt(1f - side * side) };
                bool gap = !_course.TryGround(state.Feet.X, state.Feet.Z + 2f * state.Velocity.Z * Dt, out _);
                input.JumpPressed = state.Grounded && gap;
                input.JumpHeld = !state.Grounded || gap;
                runner.Since++;
                runner.Motion.Tick(input, Dt);
            }

            _floor.Tick(Dt);
        }

        /// <summary>Shows the present state: models, camera, keys and snow.</summary>
        /// <param name="dt">Seconds since the last call.</param>
        public void Present(float dt)
        {
            _shades.Begin();
            foreach (Runner runner in _runners)
            {
                Pose(runner);
                Shade(runner);
            }

            _shades.Show();

            RunnerState tavi = Tavi;
            CameraPose pose = _view.Tick(tavi, default, dt);
            Transform eye = _camera.transform;
            eye.position = new Vector3(pose.At.X, pose.At.Y, pose.At.Z);
            eye.LookAt(new Vector3(pose.LookAt.X, pose.LookAt.Y, pose.LookAt.Z));
            _camera.fieldOfView = pose.FieldOfView;
            float speed = new Vector2(tavi.Velocity.X, tavi.Velocity.Z).magnitude;
            _floor.Present(tavi.Feet, speed);
            _snow.Present(pose.At, dt);
        }

        // How far the middle of the road lies beside a straight line. Zones 1 to 3 have no bends; the islands of zone 1 only lie to and fro.
        private float BendAt(AreaId area, float m)
        {
            return Road.IsZone(area) && Road.NumberOf(area) > 3 ? _course.CentreU(area, m) : 0f;
        }

        private static string IdOf(AreaId area)
        {
            // A plaza has the light of the zone before it.
            return area == AreaId.Hall ? "hall" : "zone" + Road.NumberOf(area);
        }

        private void OnStep(Runner runner)
        {
            RunnerState state = runner.Motion.State;
            float speed = new Vector2(state.Velocity.X, state.Velocity.Z).magnitude;
            float turn = state.Yaw * Mathf.Deg2Rad;
            Vector2 sole = runner.Soles != null ? runner.Soles.At(GaitAt(speed), runner.Steps % 2 == 0) : Vector2.zero;
            float x = state.Feet.X + sole.x * Mathf.Cos(turn) + sole.y * Mathf.Sin(turn);
            float z = state.Feet.Z - sole.x * Mathf.Sin(turn) + sole.y * Mathf.Cos(turn);
            var foot = new V3(x, _course.TryGround(x, z, out GroundHit ground) ? ground.Y : state.Feet.Y, z);
            int key = _floor.FindKey(state.Area, foot.X, foot.Z);
            if (key >= 0)
            {
                _floor.Press(key);
            }

            _snow.Step(foot, speed, state.Yaw, runner.Rank);
            runner.Steps++;
            runner.Since = 0;
            runner.Key = key;
            runner.Foot = new Vector3(foot.X, foot.Y, foot.Z);
        }

        private void Pose(Runner runner)
        {
            RunnerState state = runner.Motion.State;
            runner.Body.SetPositionAndRotation(new Vector3(state.Feet.X, state.Feet.Y, state.Feet.Z), Quaternion.Euler(0f, state.Yaw, 0f));
            if (_gaits.Length == 0)
            {
                return;
            }

            float speed = new Vector2(state.Velocity.X, state.Velocity.Z).magnitude;
            AnimationClip clip = _gaits[GaitAt(speed)];

            // The foot that has just landed is the one before the count: an odd number of steps means the left foot is down.
            float loop = (runner.Steps + 1 + runner.Motion.StepFraction) % 2f * 0.5f;
            clip.SampleAnimation(runner.Body.gameObject, loop * clip.length);
            if (runner.Scarf != null)
            {
                runner.Scarf.SetBlendShapeWeight(runner.ScarfShapeIndex, 100f * Mathf.InverseLerp(ScarfFrom, ScarfFlies, speed));
            }
        }

        // The shade lies on the ground below the hips, also while the runner jumps; over a gap there is none.
        private void Shade(Runner runner)
        {
            RunnerState state = runner.Motion.State;
            if (!_course.TryGround(state.Feet.X, state.Feet.Z, out GroundHit ground))
            {
                return;
            }

            // A foot is down right after a step and halfway to the next one is in the air.
            float stride = runner.Motion.StepFraction;
            float down = state.Grounded ? Mathf.Abs((2f * stride) - 1f) : 0f;
            var below = new Vector3(state.Feet.X, ground.Y, state.Feet.Z);
            _shades.Add(below, Mathf.Atan(ground.Rise) * Mathf.Rad2Deg, state.Feet.Y - ground.Y, down);
        }

        private int GaitAt(float speed)
        {
            return speed < 9f ? 0 : speed < 18f ? Mathf.Min(1, _gaits.Length - 1) : _gaits.Length - 1;
        }

        // Finds the parts of a model that the session moves by itself.
        private void Dress(Runner runner)
        {
            runner.Soles = _gaits.Length > 0 ? new GaitFeet(runner.Body, _gaits) : null;
            foreach (SkinnedMeshRenderer part in runner.Body.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                int shape = part.sharedMesh != null ? part.sharedMesh.GetBlendShapeIndex(ScarfShape) : -1;
                if (shape < 0)
                {
                    // Some importers write the name of the shape group in front.
                    shape = part.sharedMesh != null && part.name == "Scarf" && part.sharedMesh.blendShapeCount > 0 ? 0 : -1;
                }

                if (shape >= 0)
                {
                    runner.Scarf = part;
                    runner.ScarfShapeIndex = shape;
                }
            }
        }

        private void Start()
        {
            Load();
            Restart();
        }

        private void Restart()
        {
            _startM = _area == AreaId.Hall ? -12f : _area == AreaId.Zone3 ? 8f : 2f;
            Begin(_area, _startM, _startU, _level, new Vector2(-2.6f, 2.2f), new Vector2(2.8f, 4.6f));
        }

        private void FixedUpdate()
        {
            Advance();
            RunnerState tavi = Tavi;
            float end = _area == AreaId.Hall ? 29f : _course.LengthOf(_area) - EndMargin;
            if (tavi.Area != _area || tavi.M > end || tavi.Mode == RunnerMode.Fallen)
            {
                Restart();
            }
        }

        private void Update()
        {
            ReadKeys();
            Present(Time.deltaTime);
        }

        private void ReadKeys()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            int level = keyboard.digit1Key.wasPressedThisFrame ? SlowLevel : keyboard.digit2Key.wasPressedThisFrame ? MiddleLevel
                : keyboard.digit3Key.wasPressedThisFrame ? FastLevel : _level;
            bool next = keyboard.nKey.wasPressedThisFrame;
            if (keyboard.bKey.wasPressedThisFrame)
            {
                _tuning.ActiveSet = _tuning.ActiveSet == SnowTuning.DefaultSet ? SnowTuning.SoftSet : SnowTuning.DefaultSet;
                _snow.Restart();
            }

            if (next)
            {
                _area = Road.NumberOf(_area) < _course.LastZone ? Road.Zone(Road.NumberOf(_area) + 1) : AreaId.Hall;
            }

            if (next || level != _level)
            {
                _level = level;
                Restart();
            }
        }

        private void OnDestroy()
        {
            // The asset is shared with the game: it leaves the lab with the set of the design.
            if (_tuning != null && _tuning.Values.sets != null && Application.isPlaying)
            {
                _tuning.ActiveSet = SnowTuning.DefaultSet;
            }
        }

        private sealed class Runner
        {
            public RunnerMotion Motion;
            public Transform Body;
            public GaitFeet Soles;
            public SkinnedMeshRenderer Scarf;
            public int ScarfShapeIndex;
            public RunnerRank Rank;
            public Vector3 Foot;
            public float Lane; // World X on a straight road.
            public int Steps;
            public int Since;
            public int Key;
        }
    }
}
