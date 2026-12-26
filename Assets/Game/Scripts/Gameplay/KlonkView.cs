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
        /// <summary>States of the controller, named like the clips in clips.json.</summary>
        public static readonly string[] StateNames = { "klonk-stand", "klonk-walk", "klonk-lift", "klonk-stomp", "klonk-stuck", "klonk-spring" };

        private const int Tabs = 8;
        private const float TabRadius = 3.1f, TabInk = 0.13f, TabCore = 0.034f;
        private const float TabRise = 0.1f, TabFold = 0.08f, TabOvershoot = 0.1f, TabRock = 8f;
        private const float RockRate = 2f, HurriedRate = 4f, HurriedFor = 0.4f;
        private const float RingAbove = 0.04f, RingHalf = 3.4f, ThinRing = 0.16f, ThinFill = 0.06f;
        private const float FillDoneBefore = 0.15f;
        private const float SeenFrom = 110f;
        private const float TurnRate = 300f;
        private const float LongestWay = 1.5f;
        private const float HiddenBelow = 0.5f;

        // Metres from the camera to the box round a part of him.
        private const float GoneWithin = 0.2f, SolidFrom = 1.4f;
        private const int AfterSnow = 3060;

        // Lengths of the clips in seconds, when the boot is down in "stomp", and how fast "walk" goes over the ground.
        private const float LiftLength = 0.6f, StompLength = 0.5f, BootDownAt = 0.3f, SpringLength = 1.4f, WalkSpeed = 6.8f;
        private const float Blend = 0.1f, LongestAdvance = 0.25f, StandsAfter = 0.12f;
        private static readonly float[] Loops = { 2f, 20f / 30f, 0f, 0f, 0.8f, 0f };

        // Middle line of a warn tab in metres. With its ink edge the tab is 0.8 m high.
        private static readonly Vector2[] Zigzag =
        {
            new Vector2(0.12f, 0.08f), new Vector2(-0.11f, 0.23f), new Vector2(0.12f, 0.38f), new Vector2(-0.12f, 0.53f), new Vector2(0.10f, 0.67f)
        };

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

        // In the order of StateNames.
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
            _meshes = new[] { MakeRing(), MakeTab(palette) };
            _ringBlock = new MaterialPropertyBlock();
            _figureBlock = new MaterialPropertyBlock();
            _ringSize = _ring.GetVector(SizeId);
            _ringFill = _ring.GetFloat(FillId);
            _ringShown = SolidMesh.Place(transform, "Ring", _meshes[0], _ring, false);
            _ringShown.enabled = false;
            for (int i = 0; i < Tabs; i++)
            {
                _tabsShown[i] = SolidMesh.Place(transform, "Warn tab", _meshes[1], _late, false);
                _tabsShown[i].enabled = false;
                _tabs[i] = _tabsShown[i].transform;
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
            if ((_now - _before).sqrMagnitude > LongestWay * LongestWay)
            {
                _before = _now;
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
                _model.transform.SetPositionAndRotation(Vector3.Lerp(_before, _now, share), Quaternion.Euler(0f, Mathf.LerpAngle(_yawBefore, _yaw, share), 0f));
                Animate(share, dt);
            }

            ShowFigure(_eye);
        }

        private static Vector3 BodyOf(KlonkClock clock)
        {
            V3 at = clock.Body;
            return new Vector3(at.X, at.Y + clock.Lift, at.Z);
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
            _marked = danger.Marks.Count > 0;
            if (_marked)
            {
                MarkArea mark = danger.Marks[0];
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
                float rise = Mathf.Clamp01(_lockAge / TabRise);
                TabsUp = lessMotion ? rise : rise * (1f + TabOvershoot * 4f * rise * (1f - rise));
                _rockPhase = lessMotion || rise < 1f ? 0f : _rockPhase + (_left < HurriedFor ? HurriedRate : RockRate) * dt;
            }
            else
            {
                TabsUp = Mathf.MoveTowards(Mathf.Min(1f, TabsUp), 0f, dt / TabFold);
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
                float rock = TabRock * Mathf.Sin(2f * Mathf.PI * _rockPhase) * (i % 2 == 0 ? 1f : -1f);
                _tabs[i].SetPositionAndRotation(at, Quaternion.Euler(0f, facing, rock));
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

        // A square on the floor whose first texture coordinate is the place in metres, as SR/Mark wants it.
        private static Mesh MakeRing()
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

        // A rounded zigzag as in concept 06: ink edge, coral, white core. One mesh for all eight. Coral and white glow by themselves, so the
        // side in the shade warns as well as the side in the sun.
        private static Mesh MakeTab(PaletteData palette)
        {
            Color32 coral = palette.Colour("coral");
            Color32 white = palette.Colour("white");
            coral.a = 0;
            white.a = 0;
            return new SolidMesh()
                .Stroke(Zigzag, TabInk, 0.02f, palette.Colour("ink"))
                .Stroke(Zigzag, TabInk - 0.035f, 0.03f, coral)
                .Stroke(Zigzag, TabCore, 0.04f, white)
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
