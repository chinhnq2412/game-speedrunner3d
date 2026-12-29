using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>A place at which the camera stands without following anybody.</summary>
    public struct CameraStand
    {
        /// <summary>World point.</summary>
        public Vector3 At;

        /// <summary>Yaw and pitch in degrees, plus looks down, and the vertical field of view.</summary>
        public float Yaw, Pitch, FieldOfView;
    }

    /// <summary>
    /// The player camera. <see cref="CameraRules"/> gives the numbers once a fixed step; this component draws the place between two
    /// steps, turns the picture at a knock-out, shakes at a stomp and keeps out of walls. It also tells the interface where a world
    /// point lies in the picture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SpeedCamera : MonoBehaviour, IScreenMap
    {
        private const float CanvasHeight = 1080f;
        private const float HeadHeight = 1.5f;
        private const float ShakeRate = 28f;
        private const float FogMargin = 0.5f, SmallReach = 0.25f;
        private const int Layers = 32;

        // Where the camera of a knock-out ends, GDD.md section 3; CameraRules moves it there.
        private const float KnockOutCloser = 1.8f, KnockOutLower = 0.9f;

        // A fall beside an island: by how many degrees the camera turns to the side at least, in what steps it looks for a free place, how
        // much room that needs, and how many metres down it has to be there. CameraRules says how fast it goes down and comes up.
        private const float FallTurn = 70f, FallTurnStep = 10f, FallRoom = 0.9f, FallTurnDepth = 3f;

        // Seconds for which he goes on in his direction after he has left the keys, and at most how many metres; the middle of an island's
        // body, metres below its keys.
        private const float FallsOn = 0.25f, FarthestFall = 2f, InTheIsland = 0.5f;

        // Degrees a second of that turn on the way out and at most on the way back, which ends softly.
        private const float FallOutRate = 260f, FallBackRate = 175f, FallBackSlowest = 60f, FallBackEase = 6f;

        // Degrees that it can turn back like this before he has control again, also when the player has pulled it down with a finger.
        private const float FallBackMost = 80f;

        // Metres below its old height at which the camera counts as back up.
        private const float Settled = 0.02f;

        // A fall off a deck into the cloud: metres below the deck from which on the camera looks after him, as the motor counts a fall, and
        // the degrees it looks down at most: his feet stay in the picture until the cloud has closed, also when he was slow and it stands near.
        private const float FallenFrom = 0.5f, LooksDownMost = 33f;

        // Tavi with his hair in metres, and the degrees between it and the upper edge of the picture while the camera looks up after him.
        private const float TallTavi = 1.75f, OverHead = 3f;

        [Tooltip("The camera of the scene.")]
        [SerializeField] private Camera _camera;
        [SerializeField] private CameraTuning _tuning;

        private readonly CameraRules _rules = new CameraRules();
        private readonly float[] _reach = new float[Layers];
        private SwingRoom _swings;
        private CameraPose _before;
        private CameraPose _now;
        private float _turnBefore;
        private float _fallTurn;
        private float _fallShown;
        private float _fallYaw;
        private bool _falls;
        private bool _comesBack;
        private bool _thrown;
        private float _stood;
        private float _sunk;
        private float _down;
        private float _downBefore;
        private CameraStand _stand;
        private float _stands;
        private float _standsBefore;
        private bool _knockedOut;
        private bool _fellOff;
        private V3 _hit;
        private V3 _rest;
        private V3 _cause;
        private float _orbit;
        private float _shakeLeft;
        private float _shakeSize;
        private float _shakeClock;
        private float _lost;
        private bool _covered;
        private bool _glances;
        private int _seen;
        private Vector3 _eye;
        private Quaternion _toCamera = Quaternion.identity;
        private float _pixels = CanvasHeight;

        /// <summary>Gets the Unity camera.</summary>
        public Camera View => _camera;

        /// <summary>Gets the yaw in degrees that the stick is read against. A knock-out does not change it.</summary>
        public float Yaw => _rules.Yaw;

        /// <summary>Gets the numbers of the last fixed step.</summary>
        public CameraPose Pose => _now;

        /// <summary>Gets the degrees by which a knock-out or a prize has turned the picture.</summary>
        public float Turn { get; private set; }

        /// <summary>Gets the world point of the camera in the last picture.</summary>
        public V3 Eye => new V3(_eye.x, _eye.y, _eye.z);

        /// <summary>
        /// Sets a value indicating whether a screen hides the whole picture. Then nothing of the world is drawn; the camera stays on, because
        /// the interface still needs one picture a frame.
        /// </summary>
        public bool Covered
        {
            set
            {
                if (value == _covered && !_glances)
                {
                    return;
                }

                _seen = _covered ? _seen : _camera.cullingMask;
                _covered = value;
                _glances = false;
                _camera.cullingMask = value ? 0 : _seen;
            }
        }

        // Left edge of the result panel: 0 is the left edge of the picture, 1 the right one.
        private float PanelFrom => 1f - _tuning.PanelWidth / (CanvasHeight * _camera.aspect);

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="view">The camera of the scene.</param>
        /// <param name="tuning">The values a person may turn.</param>
        public void Configure(Camera view, CameraTuning tuning)
        {
            _camera = view;
            _tuning = tuning;
        }

        /// <summary>Checks the references once, before the first step.</summary>
        /// <param name="course">The road.</param>
        /// <exception cref="MissingReferenceException">The camera or its tuning is missing.</exception>
        public void Prepare(CourseMap course)
        {
            if (_camera == null || _tuning == null)
            {
                throw new MissingReferenceException("SpeedCamera needs a camera and SR_CameraTuning.");
            }

            _swings = new SwingRoom(course);
        }

        /// <summary>Turns the camera with a finger. Call it before the stick of the step is read.</summary>
        /// <param name="degrees">Way of the finger in degrees at a camera speed of 100%: x clockwise, y up.</param>
        /// <param name="cameraSpeed">Setting, 1 for 100%.</param>
        public void Drag(Vector2 degrees, float cameraSpeed)
        {
            _rules.Drag(degrees.x / CameraRules.DegreesPerPixel, degrees.y / CameraRules.DegreesPerPixel, cameraSpeed * _tuning.DragFactor);
        }

        /// <summary>Puts the camera behind Tavi at once: a cut.</summary>
        /// <param name="tavi">Tavi at the new place.</param>
        /// <param name="cues">What the camera has to know there.</param>
        public void Cut(in RunnerState tavi, in CameraCues cues)
        {
            _knockedOut = false;
            _fellOff = false;
            _fallTurn = 0f;
            _fallShown = 0f;
            _falls = false;
            _comesBack = false;
            _thrown = false;
            _sunk = 0f;
            _rules.Snap(tavi);
            _now = _rules.Tick(tavi, cues, 0f);
            _before = _now;
            Turn = 0f;
            _turnBefore = 0f;
            _down = 0f;
            _downBefore = 0f;
            _stands = 0f;
            _standsBefore = 0f;
            _shakeLeft = 0f;
            _lost = 0f;
        }

        /// <summary>Begins the picture of a knock-out.</summary>
        /// <param name="hit">Tavi's feet at the hit.</param>
        /// <param name="rest">Where the tumble ends. The camera goes there and then holds still.</param>
        /// <param name="cause">World point of the danger; after a fall the place where he stood last.</param>
        /// <param name="fell">He fell off the deck. The camera stays up there and looks after him.</param>
        public void KnockOut(V3 hit, V3 rest, V3 cause, bool fell)
        {
            _knockedOut = true;
            _fellOff = fell;
            _hit = fell ? OnDeck(hit) : hit;
            _rest = fell ? OnDeck(rest) : rest;
            _cause = cause;
            var view = new Vector3(_now.Yaw, _now.Back - KnockOutCloser, _now.Up - KnockOutLower);
            _orbit = fell
                ? KnockOutPlace.OrbitOfFall(new Vector3(_now.Yaw, _now.Back, _now.Up), Point(_hit), view, Point(_rest), _tuning, _swings)
                : KnockOutPlace.OrbitOf(view, Point(rest), Point(cause), HalfWidth(_now.FieldOfView), PanelFrom, _tuning);
        }

        /// <summary>Moves the numbers by one fixed step.</summary>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="cues">Plaza, timelines and settings.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Step(in RunnerState tavi, in CameraCues cues, float dt)
        {
            Hold();
            bool still = cues.CalmCamera || cues.LessMotion;

            // Only zone 1 has powder to land in. Beside every other deck there is a cloud and nothing to go down to: for the camera he is
            // still in the air above the edge.
            _fellOff = _knockedOut ? _fellOff : tavi.Mode == RunnerMode.Fallen && tavi.Area != AreaId.Zone1;
            V3 at = _knockedOut ? Between(_hit, _rest, still ? 0f : cues.KnockOut01) : _fellOff ? OnDeck(tavi.Feet) : tavi.Feet;
            RunnerState seen = tavi;
            seen.Feet = at;
            seen.Mode = _fellOff && !_knockedOut ? RunnerMode.Air : tavi.Mode;
            float ground = _rules.Ground;
            if (ground >= _rules.Deck && (_fallTurn == 0f || (_sunk < Settled && _fallShown == 0f)))
            {
                // It stands on the keys as before a fall.
                _fallTurn = 0f;
                _comesBack = false;
                _stood = _rules.Height - _rules.Deck;
            }

            // Only the powder of zone 1 throws him. In the hall, and behind it with the Safety bar, he drops into a drift.
            bool thrown = tavi.Mode == RunnerMode.Scripted && tavi.Area == AreaId.Zone1;
            if (thrown && !_thrown && _fallTurn != 0f)
            {
                FaceBack(tavi.Yaw);
            }

            _thrown = thrown;
            _now = _rules.Tick(seen, cues, dt);
            _comesBack = _rules.Ground > ground || (_comesBack && _rules.Ground >= ground);
            _sunk = Mathf.Max(_rules.Deck - _rules.Ground, _stood - (_rules.Height - _rules.Deck));
            bool moves = _knockedOut && !still;
            if (moves && _orbit != 0f)
            {
                _now = Around(_now, at, cues.KnockOut01 * _orbit);
            }

            if (!_knockedOut)
            {
                // Behind him is the island he fell from: the camera would go down through its keys. So it goes round to the open side
                // while it is still above them, sees him in the powder beside the island, and comes back the same way. The camera reaches
                // the height of CameraRules.Ground a little later. The lower of the two decides: so it turns away as soon as he falls,
                // before the edge can hide him. The side is a heading of the world: the camera goes on turning after a runner who left the
                // island sideways, and would come round into it. On the way back it stays there until it is above the keys, because the
                // corner of the island would come before him, and then turns slowly enough to be followed with the eyes. Every fall has a side
                // of its own, also one that comes before the camera is back from the last one. All that is for the islands of zone 1: on a
                // slope he is lower than he took off after every jump down. A quiet camera waits up there and does not turn.
                bool falls = !still && !thrown && !tavi.Grounded && tavi.Area == AreaId.Zone1 && _rules.Ground < _rules.Deck;
                bool begins = falls && !_falls;
                _falls = falls;
                if (begins)
                {
                    _fallTurn = OpenSide(tavi);
                    _fallYaw = _now.Yaw + _fallTurn;
                }
                else if (_fallTurn != 0f && !_comesBack)
                {
                    _fallTurn += Mathf.DeltaAngle(_now.Yaw + _fallTurn, _fallYaw);
                }

                bool below = _now.At.Y < _rules.Deck;
                float goal = !_comesBack ? _fallTurn * Mathf.SmoothStep(0f, 1f, _sunk / FallTurnDepth) : below ? _fallShown : 0f;
                float rate = _comesBack ? Mathf.Min(FallBackRate, FallBackSlowest + FallBackEase * Mathf.Abs(_fallShown)) : FallOutRate;
                _fallShown = Mathf.MoveTowards(_fallShown, goal, rate * dt);
                _now = _fallShown == 0f ? _now : Around(_now, at, _fallShown);
            }

            // The panel of a prize covers the right half as well: Tavi and the pad go to the left of it.
            Turn = moves ? cues.KnockOut01 * TurnOf(_now, _rest, _cause) : !still && cues.Prize01 > 0f ? cues.Prize01 * TurnOf(_now, at, at) : 0f;

            // He falls faster than the camera sinks, and the powder throws him up faster than it rises: it looks after him both ways, up only
            // as far as his hair needs it. That is measured from where the camera really is, because a finger can have pulled it up or down.
            bool looks = !_knockedOut && !still && (tavi.Mode == RunnerMode.Fallen || thrown);
            float under = _rules.Ground - at.Y;
            _down = !looks ? 0f : under > 0f ? Mathf.Atan2(under, _now.Back) * Mathf.Rad2Deg : -Mathf.Max(0f, OverTheEdge(_now, at));
            if (_fellOff)
            {
                // The edge he left stays in the picture above him, and the cloud closes low in it.
                float sunk = Mathf.Max(0f, _rules.Deck - FallenFrom - tavi.Feet.Y);
                _down = still ? 0f : Mathf.Min(LooksDownMost, Mathf.Atan2(sunk, _now.Back) * Mathf.Rad2Deg);
            }
        }

        /// <summary>
        /// Leads the camera away from Tavi to a place of its own, for the picture of the finish. Call it after <see cref="Step"/>, in every step;
        /// a <see cref="Cut"/> brings it back behind him.
        /// </summary>
        /// <param name="stand">The place.</param>
        /// <param name="share">0 behind Tavi, 1 there. Who begins with 1 cuts to it.</param>
        public void StandAt(in CameraStand stand, float share)
        {
            _stand = stand;
            _standsBefore = _stands == 0f && share >= 1f ? 1f : _standsBefore;
            _stands = share;
        }

        /// <summary>Lets a step pass without a move, while the old picture waits for a cut.</summary>
        public void Hold()
        {
            _before = _now;
            _turnBefore = Turn;
            _downBefore = _down;
            _standsBefore = _stands;
        }

        /// <summary>Shakes the picture a little, less with the distance.</summary>
        /// <param name="distance">Metres from Tavi to the thing that hit the ground.</param>
        public void Shake(float distance)
        {
            _shakeSize = _tuning.ShakeSize * Mathf.Clamp01(1f - distance / _tuning.ShakeReach);
            _shakeLeft = _shakeSize > 0f ? _tuning.ShakeSeconds : 0f;
            _shakeClock = 0f;
        }

        /// <summary>Places the Unity camera for a picture.</summary>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="tavi">Tavi's feet in this picture.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(float share, Vector3 tavi, float dt)
        {
            Vector3 at = Vector3.Lerp(Point(_before.At), Point(_now.At), share);
            float yaw = Mathf.LerpAngle(_before.Yaw, _now.Yaw, share) + Mathf.Lerp(_turnBefore, Turn, share);
            float pitch = Mathf.Lerp(PitchOf(_before) + _downBefore, PitchOf(_now) + _down, share);
            float field = Mathf.Lerp(_before.FieldOfView, _now.FieldOfView, share);
            Vector3 middle = _fellOff ? new Vector3(tavi.x, _rules.Deck, tavi.z) : tavi;
            at = InFrontOfWalls(middle + HeadHeight * Vector3.up, at, dt);
            float stands = Mathf.Lerp(_standsBefore, _stands, share);
            if (stands > 0f)
            {
                at = Vector3.Lerp(at, _stand.At, stands);
                yaw = Mathf.LerpAngle(yaw, _stand.Yaw, stands);
                pitch = Mathf.Lerp(pitch, _stand.Pitch, stands);
                field = Mathf.Lerp(field, _stand.FieldOfView, stands);
            }

            Quaternion turned = Quaternion.Euler(pitch, yaw, 0f);
            if (_shakeLeft > 0f)
            {
                _shakeClock += dt;
                _shakeLeft -= dt;
                float size = 2f * _shakeSize * Mathf.Clamp01(_shakeLeft / _tuning.ShakeSeconds);
                at += turned * new Vector3(size * Noise(0.17f), size * Noise(7.31f), 0f);
            }

            _camera.transform.SetPositionAndRotation(at, turned);
            _camera.fieldOfView = field;
            _eye = at;
            _toCamera = Quaternion.Inverse(turned);
            _pixels = 0.5f * CanvasHeight / Mathf.Tan(0.5f * field * Mathf.Deg2Rad);
        }

        /// <summary>
        /// Draws the world from a place of its own in this one picture, although a screen hides it. The next <see cref="Present"/> and the next
        /// <see cref="Covered"/> take both back.
        /// </summary>
        /// <param name="at">World point of the camera.</param>
        /// <param name="turned">Its direction.</param>
        public void Glance(Vector3 at, Quaternion turned)
        {
            _camera.transform.SetPositionAndRotation(at, turned);
            _camera.cullingMask = _covered ? _seen : _camera.cullingMask;
            _glances = _covered;
        }

        /// <summary>Leaves out of the picture what lies wholly behind the fog: it would be drawn in the colour of the sky behind it.</summary>
        /// <param name="metres">Metres ahead of the camera at which the fog covers everything.</param>
        public void SeeUntil(float metres)
        {
            float until = metres + _camera.nearClipPlane + FogMargin;
            if (Mathf.Abs(until - _reach[0]) < SmallReach)
            {
                return;
            }

            for (int i = 0; i < _reach.Length; i++)
            {
                _reach[i] = until;
            }

            // Measured along the view, as the fog is.
            _camera.layerCullDistances = _reach;
        }

        /// <inheritdoc/>
        public bool TryProject(V3 point, out float x, out float y, out float pixelsPerMetre)
        {
            Vector3 local = _toCamera * (new Vector3(point.X, point.Y, point.Z) - _eye);
            if (local.z <= _camera.nearClipPlane)
            {
                x = 0f;
                y = 0f;
                pixelsPerMetre = 0f;
                return false;
            }

            pixelsPerMetre = _pixels / local.z;
            x = 0.5f * CanvasHeight * _camera.aspect + local.x * pixelsPerMetre;
            y = 0.5f * CanvasHeight + local.y * pixelsPerMetre;
            return true;
        }

        // The least turn round the place where he comes down after which no floor lies below the camera and no island between it and him; of
        // two equal ones the one to the nearer edge of the road. Under an island nothing is clear, and there only the floor counts.
        private float OpenSide(in RunnerState tavi)
        {
            Vector3 on = Vector3.ClampMagnitude(FallsOn * new Vector3(tavi.Velocity.X, 0f, tavi.Velocity.Z), FarthestFall);
            Vector3 keys = Point(tavi.Feet) + on;
            keys.y = _rules.Deck - InTheIsland;
            on = Physics.CheckSphere(keys, SmallReach, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore) ? Vector3.zero : on;
            V3 at = Moved(tavi.Feet, on);
            CameraPose there = _now;
            there.At = Moved(_now.At, on);
            return TryOpenSide(there, at, true, out float turn) || TryOpenSide(there, at, false, out turn) ? turn : 180f;
        }

        private bool TryOpenSide(in CameraPose pose, V3 at, bool clear, out float degrees)
        {
            float side = at.X > 0f ? -1f : 1f;
            for (float turn = FallTurn; turn < 180f; turn += FallTurnStep)
            {
                for (int hand = 0; hand < 2; hand++)
                {
                    degrees = hand == 0 ? side * turn : -side * turn;
                    V3 eye = Around(pose, at, degrees).At;
                    if (HasRoom(eye) && (!clear || IsClear(eye, at)))
                    {
                        return true;
                    }
                }
            }

            degrees = 180f;
            return false;
        }

        // He has no control while the powder throws him up, and looks along the road then. The stick is read against that from now on, and
        // the picture is turned by the difference: so it does not move, and it is nearly straight when he runs again. Where that is farther
        // than it can turn in time, the stick is read against the view it reaches, and the camera follows him from there as ever.
        private void FaceBack(float yaw)
        {
            float seen = _rules.Yaw + _fallShown;
            float back = Mathf.Clamp(Mathf.DeltaAngle(seen, yaw), -FallBackMost, FallBackMost);
            float by = _rules.Yaw - seen - back;
            _rules.Face(seen + back);
            _fallTurn = Mathf.DeltaAngle(0f, _fallTurn + by);
            _fallShown = -back;
        }

        // A place at the height of the floor on which he stood last.
        private V3 OnDeck(V3 point)
        {
            return new V3(point.X, _rules.Deck, point.Z);
        }

        private static V3 Moved(V3 point, Vector3 by)
        {
            return new V3(point.X + by.x, point.Y + by.y, point.Z + by.z);
        }

        // Whether no island lies between two places at the height of its body.
        private bool IsClear(V3 eye, V3 tavi)
        {
            float height = _rules.Deck - InTheIsland;
            return !Physics.Linecast(new Vector3(eye.X, height, eye.Z), new Vector3(tavi.X, height, tavi.Z), Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        // Whether no island is where the camera passes the height of the keys.
        private bool HasRoom(V3 place)
        {
            var middle = new Vector3(place.X, _rules.Deck, place.Z);
            return !Physics.CheckSphere(middle, FallRoom, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
        }

        private float TurnOf(in CameraPose pose, V3 tavi, V3 beside)
        {
            return KnockOutPlace.TurnOf(pose.Yaw, Point(pose.At), Point(tavi), Point(beside), HalfWidth(pose.FieldOfView), PanelFrom, _tuning);
        }

        private float HalfWidth(float field)
        {
            return Mathf.Tan(0.5f * field * Mathf.Deg2Rad) * _camera.aspect;
        }

        // The whole picture goes round a point on the map.
        private static CameraPose Around(CameraPose pose, V3 middle, float degrees)
        {
            Quaternion turn = Quaternion.AngleAxis(degrees, Vector3.up);
            Vector3 centre = Point(middle);
            Vector3 at = centre + turn * (Point(pose.At) - centre);
            Vector3 look = centre + turn * (Point(pose.LookAt) - centre);
            pose.At = new V3(at.x, at.y, at.z);
            pose.LookAt = new V3(look.x, look.y, look.z);
            pose.Yaw += degrees;
            return pose;
        }

        // Degrees by which the hair of a Tavi at this place is too high in the picture; minus while there is room above it.
        private float OverTheEdge(in CameraPose pose, V3 at)
        {
            float x = at.X - pose.At.X, z = at.Z - pose.At.Z;
            float hair = Mathf.Atan2(at.Y + TallTavi - pose.At.Y, Mathf.Sqrt(x * x + z * z)) * Mathf.Rad2Deg;
            return hair - (0.5f * pose.FieldOfView - PitchOf(pose) - OverHead);
        }

        // The design gives the place of the camera and how far ahead it aims, not how high. It aims at chest height, not at the keys:
        // so Tavi stands low in the picture and the name over a gate stays below the plate at the top. The full drag of a player keeps
        // its lower end.
        private float PitchOf(in CameraPose pose)
        {
            float natural = Mathf.Atan2(pose.Up, pose.Back + pose.Aim) * Mathf.Rad2Deg;
            float lifted = Mathf.Atan2(pose.Up - _tuning.AimHeight, pose.Back + pose.Aim) * Mathf.Rad2Deg;
            float share = 1f - Mathf.InverseLerp(natural, CameraRules.HighestPitch, pose.Pitch);
            return Mathf.Max(CameraRules.LowestPitch, pose.Pitch - share * (natural - lifted));
        }

        // A wall between Tavi and the camera pulls the camera in at once and lets it out again slowly.
        private Vector3 InFrontOfWalls(Vector3 head, Vector3 at, float dt)
        {
            Vector3 way = at - head;
            float full = way.magnitude;
            if (_tuning.Walls == 0 || full < 0.01f)
            {
                return at;
            }

            bool blocked = Physics.SphereCast(head, _tuning.WallRadius, way / full, out RaycastHit hit, full, _tuning.Walls, QueryTriggerInteraction.Ignore);
            float back = _tuning.WallReturn > 0f ? dt / _tuning.WallReturn : 1f;
            _lost = Mathf.Max(blocked ? full - hit.distance : 0f, Mathf.MoveTowards(_lost, 0f, full * back));
            return head + way * (1f - Mathf.Min(1f, _lost / full));
        }

        private float Noise(float row)
        {
            return Mathf.PerlinNoise(_shakeClock * ShakeRate, row) - 0.5f;
        }

        private static V3 Between(V3 from, V3 to, float share)
        {
            return new V3(from.X + (to.X - from.X) * share, from.Y + (to.Y - from.Y) * share, from.Z + (to.Z - from.Z) * share);
        }

        private static Vector3 Point(V3 value)
        {
            return new Vector3(value.X, value.Y, value.Z);
        }
    }
}
