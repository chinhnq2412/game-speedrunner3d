using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Klonk, his ring on the floor and the eight warn tabs around it. It shows <see cref="KlonkClock"/> and decides nothing: the clock
    /// also says which part of which clip is on, so the boot comes down in the very step in which it hits. Snow never covers him:
    /// danger is drawn after the snow.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class KlonkView : MonoBehaviour
    {
        /// <summary>States of the controller, named like the clips in clips.json: the six of zone 2, then those of the chase in zone 9.</summary>
        public static readonly string[] StateNames =
        {
            "klonk-stand", "klonk-walk", "klonk-lift", "klonk-stomp", "klonk-stuck", "klonk-spring",
            Sit, Drop, Run, Throw, Cheer
        };

        /// <summary>The clips of zone 9: he sits on the last portal, drops onto the road, runs, throws while he runs, and cheers at the Crown.</summary>
        public const string Sit = "klonk-sit", Drop = "klonk-drop", Run = "klonk-run", Throw = "klonk-throw", Cheer = "klonk-cheer";

        /// <summary>
        /// Lengths of those clips in seconds. He leaves the portal and is down on the road at the two times of "drop"; the ball leaves his
        /// hand in "throw"; "run" goes over the ground at this speed, with two steps in a round.
        /// </summary>
        public const float SitLength = 2f, DropLength = 1f, DropLeaves = 0.2f, DropLands = 1f, RunLength = 16f / 30f, ThrowLength = 32f / 30f, ThrowLeaves = 0.4f, CheerLength = 40f / 30f,
            RunSpeed = 19f;

        private const int Tabs = 8;

        // Places in the list of meshes; the ring is the first.
        private const int PlainTab = 1, ClearTab = 2;
        private const float TabRadius = 3.1f;
        private const float RingAbove = 0.04f, RingHalf = 3.4f, ThinRing = 0.16f, ThinFill = 0.06f;
        private const float FillDoneBefore = 0.15f;
        private const float SeenFrom = 110f;
        private const float TurnRate = 300f;
        private const float LongestWay = 1.5f;
        private const float HiddenBelow = 0.5f;

        // Degrees by which he leans back in the middle of a stomp: his face comes down towards the picture and looks at the player.
        private const float LeansBack = 20f;

        // Metres from the camera to the box round a part of him.
        private const float GoneWithin = 0.2f, SolidFrom = 1.4f;
        private const int AfterSnow = 3060;

        // Lengths of the clips in seconds, when the boot is down in "stomp", and how fast "walk" goes over the ground.
        private const float LiftLength = 0.6f, StompLength = 0.5f, BootDownAt = 0.3f, SpringLength = 1.4f, WalkSpeed = 6.8f;
        private const float Blend = 0.1f, LongestAdvance = 0.25f, StandsAfter = 0.12f;
        private static readonly float[] Loops = { 2f, 20f / 30f, 0f, 0f, 0.8f, 0f };

        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int ProgressId = Shader.PropertyToID("_Progress");
        private static readonly int SizeId = Shader.PropertyToID("_Size");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int[] StateIds = Array.ConvertAll(StateNames, Animator.StringToHash);

        [Tooltip("SR_VertexLitFade.")]
        [SerializeField] private Material _solid;
        [Tooltip("SR_MarkRing.")]
        [SerializeField] private Material _ring;
        [Tooltip("SR_Klonk with his controller; the pivot is on the ground, below the right boot while it is down.")]
        [SerializeField] private Animator _model;
        [Tooltip("Everything but the right boot.")]
        [SerializeField] private Renderer _body;
        [Tooltip("The right boot, the one that hits.")]
        [SerializeField] private Renderer _boot;

        private readonly Transform[] _tabs = new Transform[Tabs];
        private readonly MeshRenderer[] _tabsShown = new MeshRenderer[Tabs];
        private readonly MeshFilter[] _tabForms = new MeshFilter[Tabs];
        private bool _clear;
        private ICourse _course;
        private Material _late;
        private Mesh[] _meshes = Array.Empty<Mesh>();
        private MeshRenderer _ringShown;
        private MaterialPropertyBlock _ringBlock;
        private MaterialPropertyBlock _figureBlock;
        private Vector4 _ringSize;
        private float _ringFill;
        private float _radius;
        private float _lockTime;
        private float _demoLand;
        private float _springBack;
        private bool _fades;
        private float _opacityShown = 1f;
        private float _bootShown = 1f;
        private bool _hit;
        private Vector3 _before;
        private Vector3 _now;
        private Vector3 _ringAt;
        private Vector3 _eye;
        private bool _seen;
        private float _yawBefore;
        private float _yaw;
        private float _leanBefore;
        private float _lean;
        private KlonkStage _stage;
        private float _timeBefore;
        private float _timeNow;
        private float _walkedBefore;
        private float _walkedNow;
        private float _still = StandsAfter;
        private float _stood;
        private Motion _motion;
        private float _shownAt;
        private bool _started;
        private bool _rests;
        private bool _calm;
        private float _left;
        private float _lockLength;
        private float _lockAge;
        private float _rockPhase;
        private bool _locked;
        private bool _marked;
        private bool _near;
        private float _opacity = 1f;

        // In the order of StateNames; those of zone 9 are not among them.
        private enum Motion
        {
            Stand,
            Walk,
            Lift,
            Stomp,
            Stuck,
            Spring
        }

        /// <summary>Gets whether the ring is on the floor.</summary>
        public bool RingShown => _marked;

        /// <summary>Gets how far the warn tabs stand up, 0 to 1.</summary>
        public float TabsUp { get; private set; }

        /// <summary>Gets how strongly Klonk is drawn by his place behind Tavi, 0.3 to 1. Ring and tabs never fade.</summary>
        public float Opacity => _opacity;

        /// <summary>Gets or sets whether the warn tabs have broader lines (setting "Clear dangers"). Set it after <see cref="Prepare"/>.</summary>
        public bool ClearDangers
        {
            get => _clear;
            set
            {
                _clear = value;
                foreach (MeshFilter form in _tabForms)
                {
                    form.sharedMesh = _meshes[value ? ClearTab : PlainTab];
                }
            }
        }

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="solid">Material with vertex colours that can fade.</param>
        /// <param name="ring">Material of the coral ring.</param>
        /// <param name="model">The model with its controller.</param>
        /// <param name="body">Everything but the right boot.</param>
        /// <param name="boot">The right boot.</param>
        public void Configure(Material solid, Material ring, Animator model, Renderer body, Renderer boot)
        {
            _solid = solid;
            _ring = ring;
            _model = model;
            _body = body;
            _boot = boot;
        }

        /// <summary>Makes the ring and the tabs and takes over the model. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="yard">Data of zone 2.</param>
        /// <param name="course">The road.</param>
        /// <exception cref="MissingReferenceException">A material or a part of the model is missing.</exception>
        public void Prepare(PaletteData palette, AreaData yard, ICourse course)
        {
            if (_solid == null || _ring == null || _model == null || _body == null || _boot == null)
            {
                throw new MissingReferenceException("KlonkView needs SR_VertexLitFade, SR_MarkRing and the model with its body and its boot.");
            }

            _course = course;
            _radius = yard.klonk.ring;
            _lockTime = yard.klonk.lockTime;
            _demoLand = yard.klonk.demoLand;
            _springBack = yard.klonk.springBack;
            _late = new Material(_solid) { name = "Danger after the snow", hideFlags = HideFlags.HideAndDontSave, renderQueue = AfterSnow };
            _meshes = new[]
            {
                MakeRing(), MakeTab(palette, WarnTab.Ink, WarnTab.Coral, WarnTab.Core), MakeTab(palette, WarnTab.ClearInk, WarnTab.ClearCoral, WarnTab.ClearCore)
            };
            _ringBlock = new MaterialPropertyBlock();
            _figureBlock = new MaterialPropertyBlock();
            _ringSize = _ring.GetVector(SizeId);
            _ringFill = _ring.GetFloat(FillId);
            _ringShown = SolidMesh.Place(transform, "Ring", _meshes[0], _ring, false);
            _ringShown.enabled = false;
            for (int i = 0; i < Tabs; i++)
            {
                _tabsShown[i] = SolidMesh.Place(transform, "Warn tab", _meshes[PlainTab], _late, false);
                _tabsShown[i].enabled = false;
                _tabs[i] = _tabsShown[i].transform;
                _tabForms[i] = _tabsShown[i].GetComponent<MeshFilter>();
            }

            _body.sharedMaterial = _late;
            _boot.sharedMaterial = _late;
            _fades = _late.HasProperty(OpacityId);
            _model.applyRootMotion = false;
            _model.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            _model.Rebind();

            // From here on only this component moves it.
            _model.enabled = false;
        }

        /// <summary>Starts at the place of the clock without a way to it.</summary>
        /// <param name="clock">Klonk's clock.</param>
        public void Cut(KlonkClock clock)
        {
            _now = BodyOf(clock);
            _before = _now;
            _yaw = 0f;
            _yawBefore = 0f;
            _lean = LeanOf(clock);
            _leanBefore = _lean;
            _stage = clock.Stage;
            _timeNow = clock.StageTime;
            _timeBefore = _timeNow;
            _walkedBefore = 0f;
            _walkedNow = 0f;
            _still = StandsAfter;
            _started = false;
            _rests = false;
            _hit = false;
            _locked = false;
            _marked = false;
            _opacity = 1f;
            TabsUp = 0f;
        }

        /// <summary>Takes a fixed step. Only call it in steps in which the clock ticked.</summary>
        /// <param name="clock">Klonk's clock.</param>
        /// <param name="danger">The dangers of the step.</param>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="rests">His clock stands: he waits on his feet for the player's answer to a result panel.</param>
        /// <param name="lessMotion">Setting: the tabs stand still and Klonk does not tug at his boot.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Record(KlonkClock clock, in DangerView danger, in RunnerState tavi, bool rests, bool lessMotion, float dt)
        {
            _rests = rests;
            _before = _now;
            _now = BodyOf(clock);
            _leanBefore = _lean;
            _lean = LeanOf(clock);
            if ((_now - _before).sqrMagnitude > LongestWay * LongestWay)
            {
                _before = _now;
                _leanBefore = _lean;
            }

            _near = _now.z - tavi.Feet.Z < SeenFrom;
            _opacity = clock.Opacity(tavi);
            _hit = tavi.Mode == RunnerMode.KnockedOut;
            _calm = lessMotion;
            Count(clock, dt);
            Turn(clock, tavi, dt);
            Mark(danger, lessMotion, dt);
        }

        /// <summary>Lets a fixed step pass in which he holds still.</summary>
        public void Hold()
        {
            _before = _now;
            _yawBefore = _yaw;
            _leanBefore = _lean;
            _timeBefore = _timeNow;
            _walkedBefore = _walkedNow;
        }

        /// <summary>Shows Klonk in a picture.</summary>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="dt">Seconds since the last picture; 0 holds everything.</param>
        /// <param name="eye">World point of the camera. The tabs turn to it, so they are read from every side.</param>
        public void Present(float share, float dt, V3 eye)
        {
            _eye = new Vector3(eye.X, eye.Y, eye.Z);
            _seen = true;
            ShowRing();
            ShowTabs(new Vector3(eye.X, 0f, eye.Z));
            if (_near)
            {
                var turned = Quaternion.Euler(-Mathf.Lerp(_leanBefore, _lean, share), Mathf.LerpAngle(_yawBefore, _yaw, share), 0f);
                _model.transform.SetPositionAndRotation(Vector3.Lerp(_before, _now, share), turned);
                Animate(share, dt);
            }

            ShowFigure(_eye);
        }

        private static Vector3 BodyOf(KlonkClock clock)
        {
            V3 at = clock.Body;
            return new Vector3(at.X, at.Y + clock.Lift, at.Z);
        }

        // Nothing while a boot is on the ground, so a landing is as it was. The way back over a fence is no stomp.
        private static float LeanOf(KlonkClock clock)
        {
            return clock.Stage == KlonkStage.SpringBack ? 0f : LeansBack * Mathf.Clamp01(clock.Lift / KlonkClock.StompHeight);
        }

        private void Count(KlonkClock clock, float dt)
        {
            float time = clock.StageTime;
            _timeBefore = clock.Stage == _stage && time >= _timeNow ? _timeNow : Mathf.Max(0f, time - dt);
            _timeNow = time;
            _stage = clock.Stage;
            float way = new Vector2(_now.x - _before.x, _now.z - _before.z).magnitude;
            _still = way > 1e-3f ? 0f : _still + dt;

            // The steps follow the ground he covers, so a boot on the ground does not slide.
            _walkedBefore = _walkedNow;
            _walkedNow += way / WalkSpeed;
            if (_walkedBefore > Loops[(int)Motion.Walk])
            {
                _walkedBefore -= Loops[(int)Motion.Walk];
                _walkedNow -= Loops[(int)Motion.Walk];
            }
        }

        // He shows his back until somebody comes in, and looks where he looked while the boot is stuck. In a hop he turns to the player, not to
        // the runner below him: so his face is in the picture when he lands beside Tavi and stays in it.
        private void Turn(KlonkClock clock, in RunnerState tavi, float dt)
        {
            _yawBefore = _yaw;
            if (clock.Stage == KlonkStage.Stuck || _rests)
            {
                return;
            }

            bool hops = _seen && clock.Lift > 0f && tavi.Area == AreaId.Zone2;
            float x = hops ? _eye.x : tavi.Feet.X;
            float z = hops ? _eye.z : tavi.Feet.Z;
            float goal = clock.Stage == KlonkStage.Waiting ? 0f : Mathf.Atan2(x - _now.x, z - _now.z) * Mathf.Rad2Deg;
            _yaw = Mathf.MoveTowardsAngle(_yaw, goal, TurnRate * dt);
        }

        private void Animate(float share, float dt)
        {
            if (_started && dt <= 0f)
            {
                return;
            }

            _stood = Mathf.Repeat(_stood + dt, Loops[(int)Motion.Stand]);
            Motion motion = MotionAt(share, out float at);
            int state = StateIds[(int)motion];
            float ahead = at - _shownAt;
            float loop = Loops[(int)motion];
            if (loop > 0f && ahead < 0f)
            {
                ahead += loop;
            }

            if (!_started || (motion == _motion && (ahead < 0f || ahead > LongestAdvance)))
            {
                _model.PlayInFixedTime(state, 0, at);
                ahead = 0f;
            }
            else if (motion != _motion)
            {
                _model.CrossFadeInFixedTime(state, Blend, 0, at);
                ahead = 0f;
            }

            _model.Update(ahead);
            _motion = motion;
            _shownAt = at;
            _started = true;
        }

        // The table of README-town.md: every stage of the clock with the part of the clip that belongs to it.
        private Motion MotionAt(float share, out float at)
        {
            float time = Mathf.Lerp(_timeBefore, _timeNow, share);
            switch (_rests ? KlonkStage.Waiting : _stage)
            {
                case KlonkStage.Demo:
                    return Threat(time, _demoLand, out at);
                case KlonkStage.Stomping:
                    return Threat(time, _lockTime, out at);
                case KlonkStage.Stuck:
                    if (_calm || time < StompLength - BootDownAt)
                    {
                        at = Mathf.Min(StompLength, BootDownAt + time);
                        return Motion.Stomp;
                    }

                    at = Mathf.Repeat(time - (StompLength - BootDownAt), Loops[(int)Motion.Stuck]);
                    return Motion.Stuck;
                case KlonkStage.SpringBack:
                    at = Mathf.Min(1f, time / _springBack) * SpringLength;
                    return Motion.Spring;
                case KlonkStage.Walking when _still < StandsAfter:
                    at = Mathf.Repeat(Mathf.Lerp(_walkedBefore, _walkedNow, share), Loops[(int)Motion.Walk]);
                    return Motion.Walk;
                default:
                    at = _stood;
                    return Motion.Stand;
            }
        }

        // The boot goes up as long as there is time and comes down in the last 0.3 s.
        private static Motion Threat(float time, float whole, out float at)
        {
            float left = whole - time;
            if (left > BootDownAt)
            {
                at = LiftLength * Mathf.Clamp01(time / (whole - BootDownAt));
                return Motion.Lift;
            }

            at = BootDownAt - Mathf.Max(0f, left);
            return Motion.Stomp;
        }

        private void Mark(in DangerView danger, bool lessMotion, float dt)
        {
            _marked = KlonkClock.TryRing(danger, out MarkArea mark);
            if (_marked)
            {
                V3 at = _course.ToWorld(mark.Area, mark.M, mark.U);
                _ringAt = new Vector3(at.X, at.Y, at.Z);
                _left = mark.TimeLeft;
            }

            bool locked = _marked && danger.RingLocked;
            if (locked && !_locked)
            {
                _lockLength = _left;
                _lockAge = 0f;
                _rockPhase = 0f;
            }

            _locked = locked;
            if (locked)
            {
                _lockAge += dt;
                TabsUp = WarnTab.Up(_lockAge, lessMotion);
                _rockPhase = WarnTab.Swings(_rockPhase, _lockAge, _left, lessMotion, dt);
            }
            else
            {
                TabsUp = Mathf.MoveTowards(Mathf.Min(1f, TabsUp), 0f, dt / WarnTab.Fold);
            }
        }

        private void ShowRing()
        {
            _ringShown.enabled = _marked;
            if (!_marked)
            {
                return;
            }

            // Thin while it follows; full with teeth, and filling from the middle, from the lock on.
            float width = _locked ? _ringSize.y : ThinRing;
            float progress = _locked ? Mathf.Clamp01(1f - (_left - FillDoneBefore) / Mathf.Max(0.01f, _lockLength - FillDoneBefore)) : 0f;
            _ringShown.transform.position = _ringAt + RingAbove * Vector3.up;
            _ringBlock.SetVector(SizeId, new Vector4(_radius, width, _ringSize.z, _ringSize.w));
            _ringBlock.SetFloat(FillId, _locked ? _ringFill : ThinFill);
            _ringBlock.SetFloat(ProgressId, progress);
            _ringShown.SetPropertyBlock(_ringBlock);
        }

        private void ShowTabs(Vector3 eye)
        {
            bool shown = TabsUp > 0.01f;
            for (int i = 0; i < Tabs; i++)
            {
                _tabsShown[i].enabled = shown;
                if (!shown)
                {
                    continue;
                }

                float angle = 2f * Mathf.PI * (i + 0.5f) / Tabs;
                Vector3 at = _ringAt + TabRadius * new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle));
                float facing = Mathf.Atan2(at.x - eye.x, at.z - eye.z) * Mathf.Rad2Deg;
                _tabs[i].SetPositionAndRotation(at, Quaternion.Euler(0f, facing, WarnTab.Lean(_rockPhase, i % 2 == 1)));
                _tabs[i].localScale = new Vector3(1f, TabsUp, 1f);
            }
        }

        // The boot is the danger itself: it stays solid when the rest of him fades behind Tavi. But the camera runs 6.5 m behind Tavi, where
        // Klonk comes along as well: what of him touches it goes away, or it would cover the road. After a hit the camera keeps clear of him.
        private void ShowFigure(Vector3 eye)
        {
            float body = _hit ? _opacity : Mathf.Min(_opacity, ClearOf(_body, eye));
            float boot = _hit ? 1f : ClearOf(_boot, eye);
            Fade(_body, body, ref _opacityShown);
            Fade(_boot, boot, ref _bootShown);
        }

        private static float ClearOf(Renderer part, Vector3 eye)
        {
            return Mathf.InverseLerp(GoneWithin, SolidFrom, Mathf.Sqrt(part.bounds.SqrDistance(eye)));
        }

        private void Fade(Renderer part, float opacity, ref float shown)
        {
            part.enabled = _near && opacity > (_fades ? 0f : HiddenBelow);
            if (_fades && Mathf.Abs(opacity - shown) > 0.004f)
            {
                shown = opacity;
                _figureBlock.SetFloat(OpacityId, opacity);
                part.SetPropertyBlock(opacity < 0.995f ? _figureBlock : null);
            }
        }

        /// <summary>Makes a square on the floor whose first texture coordinate is the place in metres, as SR/Mark wants it.</summary>
        /// <returns>The mesh. It belongs to the caller.</returns>
        internal static Mesh MakeRing()
        {
            var points = new Vector3[4];
            var places = new Vector2[4];
            for (int i = 0; i < 4; i++)
            {
                places[i] = new Vector2(i < 2 ? -RingHalf : RingHalf, i == 0 || i == 3 ? -RingHalf : RingHalf);
                points[i] = new Vector3(places[i].x, 0f, places[i].y);
            }

            var mesh = new Mesh { name = "Ring", hideFlags = HideFlags.HideAndDontSave, vertices = points, uv = places };
            mesh.colors32 = new[] { new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255), new Color32(255, 255, 255, 255) };
            mesh.triangles = new[] { 0, 1, 2, 0, 2, 3 };
            mesh.RecalculateBounds();
            mesh.UploadMeshData(true);
            return mesh;
        }

        /// <summary>
        /// Makes a rounded zigzag as in concept 06: ink edge, coral, white core. One mesh for all eight. Coral and white glow by themselves, so
        /// the side in the shade warns as well as the side in the sun.
        /// </summary>
        /// <param name="palette">All colours.</param>
        /// <param name="ink">Half width of the edge.</param>
        /// <param name="body">Half width of the coral line.</param>
        /// <param name="core">Half width of the white line.</param>
        /// <returns>The mesh. It belongs to the caller.</returns>
        internal static Mesh MakeTab(PaletteData palette, float ink, float body, float core)
        {
            Color32 coral = palette.Colour("coral");
            Color32 white = palette.Colour("white");
            coral.a = 0;
            white.a = 0;
            return new SolidMesh()
                .Stroke(WarnTab.Line, ink, 0.02f, palette.Colour("ink"))
                .Stroke(WarnTab.Line, body, 0.03f, coral)
                .Stroke(WarnTab.Line, core, 0.04f, white)
                .Build("Warn tab");
        }

        private void OnDestroy()
        {
            foreach (Mesh mesh in _meshes)
            {
                Destroy(mesh);
            }

            if (_late != null)
            {
                Destroy(_late);
            }
        }
    }
}
