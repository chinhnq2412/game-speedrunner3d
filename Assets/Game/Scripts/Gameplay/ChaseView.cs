using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Klonk at the end of the road: he sits on the last portal, jumps down behind Tavi, runs after him, throws snowballs, and cheers with
    /// everybody at the Crown. It shows <see cref="ChaseClock"/> and decides nothing. He is a body of his own beside the Klonk of zone 2, whose
    /// view follows another clock.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ChaseView : ZoneView
    {
        // The beam on which he sits lies this high over the road; his clip drops him by as much.
        private const float SeatHigh = 14.35f;

        // He is down on the road with this step, counted from the beacon. Until then he is in the air and his clock already runs below him.
        private const int LandsWithStep = 4;

        private const int AfterSnow = 3060;
        private const float SeenFrom = 110f, Blend = 0.1f, LongestAdvance = 0.25f, TurnRate = 300f, StandLength = 2f;

        // Metres from the camera to the box round a part of him, and how much of him is left while he runs between the camera and Tavi.
        private const float GoneWithin = 0.2f, SolidFrom = 1.4f, Between = 0.35f, BetweenFrom = -1.5f, BetweenTo = 1.5f;

        // Middle of the snowball in his mitt, in the space of the bone of that arm (sr_klonk.py, BALL); it shows from here on in the clip of
        // the throw. On its way it leaves the mitt for the line of the clock within this share of it, and turns so fast.
        private const string Arm = "RightArm";
        private const float BallShownFrom = 0.1f, LeavesHand = 0.35f, BallTurns = 420f;
        private static readonly Vector3 InHand = new Vector3(0f, -3.05f, 0.1f);

        // Metres along the road at which his steps are felt, and at which they are nearly silent.
        private const float FeltWithin = 12f, HeardWithin = 45f, Quietest = 0.75f;
        private const float StepSounds = 0.26f, ThrowSounds = 0.6f, BurstSounds = 0.8f;

        // His shade against that of a runner: it reaches round both boots.
        private const float ShadeSize = 2.2f;

        // Behind the line he runs on to his place beside the steps of the Crown: u, m and heading there, m/s² with which he slows down. He passes
        // the line on the right, for the camera of the finish stands in the middle.
        private const float CheersU = -6.2f, CheersM = 16.5f, CheersYaw = 206f, PassesU = -4.4f, PassesM = 1f, Brakes = 14f, Slowest = 1f, There = 0.05f;

        private static readonly int StandId = Animator.StringToHash(KlonkView.StateNames[0]);
        private static readonly int SitId = Animator.StringToHash(KlonkView.Sit);
        private static readonly int DropId = Animator.StringToHash(KlonkView.Drop);
        private static readonly int RunId = Animator.StringToHash(KlonkView.Run);
        private static readonly int ThrowId = Animator.StringToHash(KlonkView.Throw);
        private static readonly int CheerId = Animator.StringToHash(KlonkView.Cheer);
        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        [Tooltip("SR_VertexLitFade.")]
        [SerializeField] private Material _solid;
        [Tooltip("SR_MarkRing.")]
        [SerializeField] private Material _ring;
        [Tooltip("SR_Klonk with his controller.")]
        [SerializeField] private Animator _model;
        [Tooltip("Everything but the right boot, and the right boot.")]
        [SerializeField] private Renderer[] _parts = Array.Empty<Renderer>();
        [Tooltip("The snowball, with its pivot in the middle.")]
        [SerializeField] private Renderer _ball;
        [Tooltip("World point on the snow of the beam on which he sits.")]
        [SerializeField] private Vector3 _seat;

        private CourseMap _course;
        private ChaseClock _clock;
        private ChaseData _chase;
        private Transform _arm;
        private Material _late;
        private MaterialPropertyBlock _block;
        private RingMark _mark;
        private float[] _shownParts = Array.Empty<float>();
        private Pose _before;
        private Pose _now;
        private Snowball _ballBefore;
        private Snowball _ballNow;
        private Vector3 _hand;
        private Vector3 _fromHand;
        private bool _wasInHand;
        private bool _flew;
        private int _thrown;
        private float _throw = -1f;
        private float _idle;
        private float _after;
        private bool _near;
        private float _round;
        private bool _calm;
        private bool _started;
        private int _state;
        private float _shownAt;
        private int _heardSteps;
        private int _heardThrows;
        private bool _heardBall;

        /// <summary>Gets the world point of his feet in the last picture.</summary>
        public Vector3 Position => _model.transform.position;

        /// <summary>Gets whether a ball is seen, in his mitt or in the air.</summary>
        public bool BallShown => _ball.enabled;

        /// <summary>Gets whether the ring of a ball is on the road.</summary>
        public bool RingShown => _mark != null && _mark.Shown;

        /// <summary>Gets how strongly he is drawn, 0 to 1.</summary>
        public float Opacity { get; private set; } = 1f;

        /// <inheritdoc/>
        public override bool ClearDangers
        {
            set => _mark.Clear = value;
        }

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="solid">Material with vertex colours that can fade.</param>
        /// <param name="ring">Material of the coral ring.</param>
        /// <param name="model">The model with its controller.</param>
        /// <param name="parts">His renderers.</param>
        /// <param name="ball">The snowball.</param>
        /// <param name="seat">World point on the beam on which he sits.</param>
        public void Configure(int zone, Material solid, Material ring, Animator model, Renderer[] parts, Renderer ball, Vector3 seat)
        {
            SetZone(zone);
            _solid = solid;
            _ring = ring;
            _model = model;
            _parts = parts;
            _ball = ball;
            _seat = seat;
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            _clock = Array.Find(dangers, danger => danger is ChaseClock && danger.Zone == Road.NumberOf(Area)) as ChaseClock;
            _arm = _model == null ? null : Array.Find(_model.GetComponentsInChildren<Transform>(true), bone => bone.name == Arm);
            if (_clock == null || _solid == null || _ring == null || _arm == null || _ball == null || _parts.Length == 0 || Array.IndexOf(_parts, null) >= 0)
            {
                throw new MissingReferenceException("ChaseView needs the clock of the chase, SR_VertexLitFade, SR_MarkRing, the model with the bone " + Arm + " and the snowball. Build the world again.");
            }

            _course = course;
            _chase = course.Data(Area).chase;
            _late = new Material(_solid) { name = "Klonk after the snow", hideFlags = HideFlags.HideAndDontSave, renderQueue = AfterSnow };
            _block = new MaterialPropertyBlock();
            _shownParts = new float[_parts.Length];
            Array.Fill(_shownParts, 1f);
            foreach (Renderer part in _parts)
            {
                part.sharedMaterial = _late;
            }

            _ball.sharedMaterial = _late;
            _ball.enabled = false;
            _mark = new RingMark(palette, _ring, _late, transform, _chase.ring);
            _model.applyRootMotion = false;
            _model.cullingMode = AnimatorCullingMode.AlwaysAnimate;

            // From here on only this component moves it.
            _model.enabled = false;
        }

        /// <summary>
        /// Only for whom he has caught does the camera go round, and not with "Less motion" or a calm camera. After a snowball he still stands between
        /// it and Tavi. The rules forget the hit with the tap on a button, the old picture stays until its cut.
        /// </summary>
        /// <inheritdoc/>
        public override void See(RunRules rules)
        {
            if (rules.KnockOut.Active)
            {
                _round = rules.Cause == HitCause.Caught && !rules.StillReturn ? rules.KnockOut.Camera01 : 0f;
            }
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            _after = 0f;
            _throw = -1f;
            _wasInHand = false;
            _flew = false;
            _thrown = _clock.Thrown;
            _heardThrows = _clock.Thrown;
            _heardSteps = _clock.Steps;
            _heardBall = _clock.Ball.Flies;
            _round = 0f;
            _started = false;
            _now = PoseOf(tavi, 0f);
            _before = _now;
            _ballNow = _clock.Ball;
            _ballBefore = _ballNow;
            _mark.Cut();
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            _calm = lessMotion;
            _before = _now;
            _now = PoseOf(tavi, dt);
            _ballBefore = _ballNow;
            _ballNow = _clock.Ball;
            _near = _now.At.z - tavi.Feet.Z < SeenFrom && tavi.Feet.Z - _now.At.z < SeenFrom;
            Snowball ball = _ballNow;
            float rise = ball.Flies && _course.TryGround(ball.To.X, ball.To.Z, out GroundHit ground) ? ground.Rise : 0f;
            _mark.Record(ball.Flies, ball.To, rise, _chase.flight * (1f - ball.Share), lessMotion, dt);
        }

        /// <inheritdoc/>
        public override void Hold()
        {
            _before = _now;
            _ballBefore = _ballNow;
        }

        /// <inheritdoc/>
        public override void AddShades(FootShades shades, float share)
        {
            Vector3 feet = Vector3.Lerp(_before.At, _now.At, share);
            if (!_near || !_course.TryGround(feet.x, feet.z, out GroundHit ground))
            {
                return;
            }

            // Two steps in a turn of the clip, and a foot is down at the start of each.
            float down = _now.State == RunId ? Mathf.Abs(Mathf.Cos(2f * Mathf.PI * _now.Clip / KlonkView.RunLength)) : 1f;
            shades.Add(new Vector3(feet.x, ground.Y, feet.z), Mathf.Atan(ground.Rise) * Mathf.Rad2Deg, feet.y - ground.Y, down, ShadeSize);
        }

        /// <inheritdoc/>
        public override void Present(float share, V3 eye)
        {
            var camera = new Vector3(eye.X, eye.Y, eye.Z);
            if (_near && isActiveAndEnabled)
            {
                _model.transform.SetPositionAndRotation(Vector3.Lerp(_before.At, _now.At, share), Quaternion.Euler(0f, Mathf.LerpAngle(_before.Yaw, _now.Yaw, share), 0f));
                Animate(share);
            }
            else
            {
                // An animator that is not in the scene keeps no pose.
                _started = false;
            }

            ShowBall(share);
            ShowFigure(camera);
            _mark.Present(camera);
        }

        /// <summary>
        /// He is heard with every step, louder the nearer he is, and so are a throw and a burst. Of two at once the rarer one is heard. He steps
        /// four times in a second: as long as a ball flies its picture stays, on the side on which it will land.
        /// </summary>
        /// <inheritdoc/>
        public override bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            bool stepped = _clock.Steps > _heardSteps && _clock.Steps >= LandsWithStep;
            bool landed = stepped && _heardSteps < LandsWithStep;
            bool threw = _clock.Thrown > _heardThrows;
            Snowball ball = _clock.Ball;
            bool burst = _heardBall && !ball.Flies && _clock.LandedNow;
            _heardSteps = _clock.Steps;
            _heardThrows = _clock.Thrown;
            _heardBall = ball.Flies;
            cue = new ZoneCue { Caption = burst || ball.Flies ? SessionEffects.BallCaption : SoundCaption.Boot, Pace = _clock.Pace };
            if (burst)
            {
                cue.Sound = SoundBoard.BallBurst;
                cue.At = ball.To;
                cue.Seconds = BurstSounds;
                cue.Pulse = HapticPulse.Light;
                return true;
            }

            float away = Mathf.Max(0f, tavi.M - _clock.BodyM);
            cue.At = ball.Flies && !landed ? ball.To : _clock.Body;
            cue.Softer = landed ? 0f : Quietest * Mathf.Clamp01(away / HeardWithin);
            if (threw)
            {
                cue.Sound = SoundBoard.BallThrow;
                cue.Seconds = ThrowSounds;
                cue.Softer = 0f;
                return true;
            }

            cue.Sound = SoundBoard.KlonkRun;
            cue.Seconds = StepSounds;
            cue.Lands = landed;
            cue.Pulse = landed || away < FeltWithin ? HapticPulse.Light : (HapticPulse?)null;
            return stepped;
        }

        // Where he is and which part of which clip belongs to it.
        private Pose PoseOf(in RunnerState tavi, float dt)
        {
            float time = (float)_clock.Time;
            float lands = LandsWithStep * _chase.stride / _chase.speed;
            _idle = Mathf.Repeat(_idle + dt, StandLength);
            if (_clock.Stage == ChaseStage.Waiting)
            {
                return new Pose { At = _seat, Yaw = 180f, State = SitId, Clip = _calm ? 0f : _idle, Loop = KlonkView.SitLength };
            }

            if (_clock.Stage == ChaseStage.Over)
            {
                return AfterTheLine(dt);
            }

            V3 body = _clock.Body;
            var road = new Vector3(body.X, body.Y, body.Z);
            if (time < lands)
            {
                float clip = Mathf.Max(0f, time - lands + KlonkView.DropLands);
                float fallen = Mathf.Clamp01((clip - KlonkView.DropLeaves) / (KlonkView.DropLands - KlonkView.DropLeaves));
                Vector3 at = Vector3.Lerp(_seat - (SeatHigh * Vector3.up), road, fallen);
                at.y += SeatHigh * (1f - (fallen * fallen));
                return new Pose { At = at, Yaw = Mathf.SmoothStep(180f, 0f, fallen), State = DropId, Clip = clip };
            }

            var pose = new Pose { At = road, Yaw = _now.Yaw, State = RunId, Clip = Mathf.Repeat(time, KlonkView.RunLength), Loop = KlonkView.RunLength };
            Vector3 way = road - _now.At;
            bool moves = dt > 0f && way.z > 1e-3f;
            if (moves)
            {
                pose.Yaw = Mathf.MoveTowardsAngle(_now.Yaw, Mathf.Atan2(way.x, way.z) * Mathf.Rad2Deg, TurnRate * dt);
            }

            Throw(tavi, dt);
            if (dt > 0f && !moves)
            {
                // Tavi is down, and he stands beside him.
                pose.State = StandId;
                pose.Clip = _calm ? 0f : _idle;
                pose.Loop = StandLength;
            }
            else if (_throw >= 0f)
            {
                pose.State = ThrowId;
                pose.Clip = _throw;
                pose.Loop = 0f;
            }

            return pose;
        }

        // His arm begins so long before the throw that the ball leaves the mitt in the very step of the clock. Whoever slows down makes him wait
        // with the ball over his shoulder.
        private void Throw(in RunnerState tavi, float dt)
        {
            if (_clock.Thrown > _thrown)
            {
                _thrown = _clock.Thrown;
                _throw = KlonkView.ThrowLeaves;
            }
            else if (_throw >= KlonkView.ThrowLeaves)
            {
                _throw += dt * _clock.Pace;
                _throw = _throw >= KlonkView.ThrowLength ? -1f : _throw;
            }

            if (_throw < KlonkView.ThrowLeaves && _clock.TryNextThrow(tavi, out float seconds) && seconds * _clock.Pace <= KlonkView.ThrowLeaves)
            {
                _throw = Mathf.Max(_throw, KlonkView.ThrowLeaves - (seconds * _clock.Pace) - 1e-4f);
            }
        }

        // Tavi is over the line. Klonk runs on past him, turns round beside the steps and is glad with him.
        private Pose AfterTheLine(float dt)
        {
            _throw = -1f;
            V3 place = _course.ToWorld(AreaId.Crown, CheersM, CheersU);
            V3 line = _course.ToWorld(AreaId.Crown, PassesM, PassesU);
            Pose pose = _now;
            float left = new Vector2(place.X - pose.At.x, place.Z - pose.At.z).magnitude;
            if (left > There)
            {
                V3 next = pose.At.z < line.Z - There ? line : place;
                var way = new Vector2(next.X - pose.At.x, next.Z - pose.At.z);
                float step = Mathf.Min(way.magnitude, dt * Mathf.Clamp(Mathf.Sqrt(2f * Brakes * left), Slowest, _chase.speed));
                pose.At += step / way.magnitude * new Vector3(way.x, 0f, way.y);
                pose.At.y = _course.TryGround(pose.At.x, pose.At.z, out GroundHit ground) ? ground.Y : place.Y;
                pose.Yaw = Mathf.MoveTowardsAngle(pose.Yaw, Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg, TurnRate * dt);
                pose.Clip = Mathf.Repeat((pose.State == RunId ? pose.Clip : 0f) + (step / KlonkView.RunSpeed), KlonkView.RunLength);
                pose.State = RunId;
                pose.Loop = KlonkView.RunLength;
                return pose;
            }

            _after += dt;
            pose.Yaw = Mathf.MoveTowardsAngle(pose.Yaw, CheersYaw, TurnRate * dt);
            bool stands = _calm && _after > KlonkView.CheerLength;
            pose.State = stands ? StandId : CheerId;
            pose.Loop = stands ? StandLength : KlonkView.CheerLength;
            pose.Clip = stands ? 0f : Mathf.Repeat(_after, KlonkView.CheerLength);
            return pose;
        }

        private void Animate(float share)
        {
            // Within one clip the picture lies between the two steps; the way to the start of a loop goes forwards.
            float at = _now.Clip;
            if (_before.State == _now.State)
            {
                float from = _now.Loop > 0f && _before.Clip > at ? _before.Clip - _now.Loop : _before.Clip;
                at = from > at ? at : Mathf.Lerp(from, at, share);
                at = at < 0f ? at + _now.Loop : at;
            }

            float ahead = at - _shownAt;
            ahead += _now.Loop > 0f && ahead < 0f ? _now.Loop : 0f;
            if (!_started || (_state == _now.State && (ahead < 0f || ahead > LongestAdvance)))
            {
                _model.PlayInFixedTime(_now.State, 0, at);
                ahead = 0f;
            }
            else if (_state != _now.State)
            {
                _model.CrossFadeInFixedTime(_now.State, Blend, 0, at);
                ahead = 0f;
            }

            _model.Update(ahead);
            _state = _now.State;
            _shownAt = at;
            _started = true;
        }

        private void ShowBall(float share)
        {
            bool inHand = _started && _throw >= BallShownFrom && _throw < KlonkView.ThrowLeaves;
            bool flies = _ballNow.Flies;
            if (inHand)
            {
                _hand = _arm.TransformPoint(InHand);
                _ball.transform.position = _hand;
            }
            else if (flies)
            {
                if (!_flew)
                {
                    // The clock lets it go over the middle of the road, his mitt is beside that.
                    _fromHand = _wasInHand ? _hand - Point(_ballNow.From) : Vector3.zero;
                }

                Vector3 at = _ballBefore.Flies ? Vector3.Lerp(Point(_ballBefore.At), Point(_ballNow.At), share) : Point(_ballNow.At);
                at += (1f - Mathf.SmoothStep(0f, 1f, _ballNow.Share / LeavesHand)) * _fromHand;
                _ball.transform.SetPositionAndRotation(at, Quaternion.Euler(BallTurns * _chase.flight * _ballNow.Share, 0f, 0f));
            }

            _wasInHand = inHand;
            _flew = flies;
            _ball.enabled = inHand || flies;
        }

        // What of him touches the camera goes away, or it would cover the road, and between the camera and Tavi only a part of him is left.
        // As the camera goes round to show whom he has caught, he becomes solid.
        private void ShowFigure(Vector3 eye)
        {
            float between = _clock.Stage == ChaseStage.Running ? Mathf.InverseLerp(BetweenFrom, BetweenTo, _model.transform.position.z - eye.z) : 0f;
            Opacity = Mathf.Lerp(Mathf.Lerp(1f, Between, between), 1f, _round);
            for (int i = 0; i < _parts.Length; i++)
            {
                float near = Mathf.InverseLerp(GoneWithin, SolidFrom, Mathf.Sqrt(_parts[i].bounds.SqrDistance(eye)));
                float opacity = Mathf.Min(Opacity, Mathf.Lerp(near, 1f, _round));
                _parts[i].enabled = _near && opacity > 0f;
                if (Mathf.Abs(opacity - _shownParts[i]) > 0.004f)
                {
                    _shownParts[i] = opacity;
                    _block.SetFloat(OpacityId, opacity);
                    _parts[i].SetPropertyBlock(opacity < 0.995f ? _block : null);
                }
            }
        }

        private static Vector3 Point(V3 at)
        {
            return new Vector3(at.X, at.Y, at.Z);
        }

        private void OnDestroy()
        {
            _mark?.Release();
            if (_late != null)
            {
                Destroy(_late);
            }
        }

        // He after a step: place, heading, the state of the controller with the time in its clip, and the length of a clip that begins again.
        private struct Pose
        {
            public Vector3 At;
            public float Yaw, Clip, Loop;
            public int State;
        }
    }
}
