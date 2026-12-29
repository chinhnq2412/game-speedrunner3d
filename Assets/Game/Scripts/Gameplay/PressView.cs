using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The presses of a zone: heads with their pistons, tabs that stand up along the walls while a pair shakes, the lamps before each
    /// pair and the shutter before the first one. It shows <see cref="PressClock"/> and decides nothing. All heads lie in one mesh, for they
    /// follow one clock, and the shader SR/Press moves them.
    /// </summary>
    /// <remarks>
    /// The camera runs 6.5 to 8.5 m behind Tavi and passes under the heads. One that has come down between it and him would cover him, so it
    /// gives way. A head that may still land on him never does; once it has knocked him out it gives way too, for he lies beside it.
    /// </remarks>
    [DisallowMultipleComponent]
    public sealed class PressView : ZoneView
    {
        /// <summary>Most heads that the shader knows, in all zones together.</summary>
        public const int MostHeads = 18;

        /// <summary>Seconds in which a lamp says that the way has just opened. check_zones.py counts with it.</summary>
        public const float GoLasts = 0.45f;

        /// <summary>Tilt of a head that shakes, in degrees round the axis of the road.</summary>
        public const float Tilt = 1.6f;

        /// <summary>Height of the ceiling of the hall over the floor.</summary>
        public const float Ceiling = 11.2f;

        // The walls stand this far beside the floor, with their ribs; and the metres in which the light of a skylight fades at its edges.
        private const float WallsOut = 2f, LightFades = 3f;

        // Swings in a second while it shakes, and the seconds in which the tabs stand up.
        private const float Shakes = 12f, TabsRise = 0.15f;

        // Metres from the height of the camera up to the pad: at the first one the head has given way, for from there on it covers something,
        // and at the second it is still solid.
        private const float PadGone = 0.05f, PadSolid = 0.65f;

        // How far the shutter goes up, and in which time.
        private const float ShutterUp = 5f, ShutterLasts = 0.45f;

        // Metres from Tavi within which a landing is heard and felt, and within which the next pair is heard.
        private const float Near = 12f, HeardWithin = 40f;

        // Metres between a lane of snow at the edge of a pair and the pad.
        private const float PuffBeside = 0.3f;

        private static readonly int HeadsId = Shader.PropertyToID("_SRHeads");
        private static readonly int HallId = Shader.PropertyToID("_SRHall");
        private static readonly int BaysId = Shader.PropertyToID("_SRHallBays");

        // The list of the shader is one for the whole game, and setting it writes all of it.
        private static readonly Vector4[] All = new Vector4[MostHeads];

        [Tooltip("Mesh with all heads, pistons and tabs, SR_Press.")]
        [SerializeField] private Renderer _heads;
        [Tooltip("The lamps before the pairs. The number of a lamp is that of its pair.")]
        [SerializeField] private LampFaces _lamps;
        [Tooltip("The bar before the first pair, or nothing where the presses have none.")]
        [SerializeField] private Transform _shutter;
        [Tooltip("Number of the first head in the list of the shader, which is one for all zones.")]
        [SerializeField] private int _firstHead;

        private PressClock _clock;
        private PressData _press;
        private CourseMap _course;
        private AreaId _plazaBefore;
        private float _fromZ;
        private bool _inHall;
        private Renderer[] _bars = Array.Empty<Renderer>();
        private PressStep[] _steps = Array.Empty<PressStep>();
        private Vector3 _shutterAt;
        private double _before;
        private double _now;
        private float _taviM;
        private bool _out;
        private bool _still;

        /// <summary>Gets the lamps.</summary>
        public LampFaces Lamps => _lamps;

        /// <summary>Gets how far the shutter has gone up in the last picture, 0 to 1.</summary>
        public float ShutterOpen { get; private set; }

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="firstHead">Number of the first head in the list of the shader.</param>
        /// <param name="heads">Mesh with all heads, pistons and tabs.</param>
        /// <param name="lamps">The lamps.</param>
        /// <param name="shutter">The bar before the first pair, or null.</param>
        public void Configure(int zone, int firstHead, Renderer heads, LampFaces lamps, Transform shutter)
        {
            SetZone(zone);
            _firstHead = firstHead;
            _heads = heads;
            _lamps = lamps;
            _shutter = shutter;
        }

        /// <summary>Gives the metres of a head above the floor in the last picture.</summary>
        /// <param name="head">Number of the head from 0: the zones, in each the pairs, and in each pair along the road.</param>
        /// <returns>Metres.</returns>
        public static float HeightOf(int head)
        {
            return All[head].x;
        }

        /// <summary>Gives the tilt of a head in the last picture.</summary>
        /// <param name="head">Number of the head from 0.</param>
        /// <returns>Metres up for each metre across the road.</returns>
        public static float TiltOf(int head)
        {
            return All[head].y;
        }

        /// <summary>Gives the opacity of a head in the last picture.</summary>
        /// <param name="head">Number of the head from 0.</param>
        /// <returns>0 to 1.</returns>
        public static float OpacityOf(int head)
        {
            return All[head].z;
        }

        /// <summary>Gives how far the tabs beside a head stand up in the last picture.</summary>
        /// <param name="head">Number of the head from 0.</param>
        /// <returns>0 to 1.</returns>
        public static float TabsOf(int head)
        {
            return All[head].w;
        }

        /// <summary>Gives what the lamp before a pair says.</summary>
        /// <param name="press">The presses.</param>
        /// <param name="phase">What the pair does.</param>
        /// <param name="shut">The shutter is down, and this is the pair behind it.</param>
        /// <returns>The sign.</returns>
        public static LampSign SignOf(PressData press, in PressPhase phase, bool shut)
        {
            // The step in which a pair opens belongs to it, whatever its last digit says.
            const float Slack = 1e-3f;
            if (shut || phase.Step == PressStep.Down || phase.Step == PressStep.Drop)
            {
                return LampSign.Stop;
            }

            bool opened = phase.Step == PressStep.Open && press.open - phase.EndsIn < GoLasts - Slack;
            return opened ? LampSign.Go : LampSign.Late;
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            _clock = Array.Find(dangers, danger => danger is PressClock && danger.Zone == Road.NumberOf(Area)) as PressClock;
            _press = course.Data(Area).press;
            if (_clock == null || _heads == null || _lamps == null || (_shutter == null && _press.shutter) || _press.count > LampFaces.Most || _firstHead + (_press.count * _press.heads) > MostHeads)
            {
                throw new MissingReferenceException("PressView needs the clock of the presses, the heads, the lamps, the shutter, and not more heads than SR/Press knows. Build the world again.");
            }

            _course = course;
            _plazaBefore = Road.Behind(Road.NumberOf(Area) - 1);
            _steps = new PressStep[_press.count];
            if (_shutter != null)
            {
                _shutterAt = _shutter.localPosition;
                _bars = _shutter.GetComponentsInChildren<Renderer>(true);
            }

            _lamps.Prepare();
            V3 begins = course.ToWorld(Area, _press.from, 0f);
            _fromZ = begins.Z;

            // The sun shines into the hall through the skylights over the rests only. The presses of a zone with several dangers stand in the open.
            _inHall = !Beacons.Has(course.Data(Area));
            if (!_inHall)
            {
                return;
            }

            Shader.SetGlobalVector(HallId, new Vector4(begins.Z, course.LengthOf(Area) - _press.from, begins.Y + Ceiling, (0.5f * course.Data(Area).width) + WallsOut));
            Shader.SetGlobalVector(BaysId, new Vector4(_press.every, _press.length, LightFades, 1f / _press.every));
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            Record(tavi, _still, 0f);
            Hold();
            for (int pair = 0; pair < _press.count; pair++)
            {
                _steps[pair] = _clock.PhaseOf(pair).Step;
            }
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            Hold();
            _now = _clock.Time;
            _still = lessMotion;
            _out = tavi.Mode == RunnerMode.KnockedOut;
            _taviM = tavi.Area == Area ? tavi.M : tavi.Area < Area ? float.MinValue : float.MaxValue;
        }

        /// <inheritdoc/>
        public override void Hold()
        {
            _before = _now;
        }

        /// <inheritdoc/>
        public override void Present(float share, V3 eye)
        {
            // Begun anew: there is no way back to the start.
            double time = _now < _before ? _now : _before + ((_now - _before) * share);
            bool started = _clock.Started;
            float eyeM = _press.from + eye.Z - _fromZ;
            float eyeUp = eye.Y - _course.RoadY(eye.Z);
            float length = _press.length / _press.heads;
            for (int pair = 0; pair < _press.count; pair++)
            {
                PressPhase phase = PressClock.PhaseOf(_press, time, pair);
                bool shakes = started && phase.Step == PressStep.Shake;
                float swing = !shakes ? 0f : _still ? 1f : Mathf.Sin(2f * Mathf.PI * Shakes * phase.EndsIn);
                float tabs = shakes ? Mathf.Clamp01((_press.shake - phase.EndsIn) / TabsRise) : phase.Step == PressStep.Drop ? 1f : 0f;
                for (int i = 0; i < _press.heads; i++)
                {
                    int head = (pair * _press.heads) + i;
                    float from = PressClock.StartOf(_press, pair) + (length * i);
                    float tilt = Mathf.Tan(Tilt * Mathf.Deg2Rad) * swing * (i % 2 == 0 ? 1f : -1f);
                    All[_firstHead + head] = new Vector4(phase.Height, tilt, 1f - GivesWay(from, from + length, phase.Height, eyeM, eyeUp), tabs);
                }

                bool shut = pair == 0 && PressClock.IsShut(_press, time);
                float opens = shut ? (float)(PressClock.CycleOf(_press) - time) : phase.OpensIn;
                LampSign sign = started ? SignOf(_press, phase, shut) : LampSign.Dark;
                _lamps.Set(pair, sign, sign == LampSign.Stop ? LampFaces.RingAt(opens) : 0f);
            }

            Shader.SetGlobalVectorArray(HeadsId, All);
            _lamps.Show();
            ShowShutter(time);
        }

        /// <summary>
        /// A pair is heard as it begins to shake, as it lands and as it lifts: the one in which Tavi is or the next one before him; and each
        /// one that lands near him. That begins at the shutter, which holds him on the plaza for a whole cycle.
        /// </summary>
        /// <inheritdoc/>
        public override bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            cue = default;
            bool found = false;
            bool waits = _press.shutter && tavi.Area == _plazaBefore;
            bool there = _clock.Started && (waits || tavi.Area == Area) && tavi.Mode != RunnerMode.KnockedOut && tavi.Mode != RunnerMode.Scripted;
            float m = waits ? tavi.M - _course.LengthOf(_plazaBefore) : tavi.M;
            int his = PressClock.PairAt(_press, m);
            his = his < 0 ? PressClock.NextPair(_press, m) : his;
            for (int pair = 0; pair < _press.count; pair++)
            {
                PressStep step = _clock.PhaseOf(pair).Step;
                bool turns = step != _steps[pair];
                _steps[pair] = step;
                if (!turns || !there || found || step == PressStep.Drop)
                {
                    continue;
                }

                // The edge of the pair that is nearer to him: there the snow flies, and from there it sounds.
                float from = PressClock.StartOf(_press, pair);
                float to = from + _press.length;
                float edge = m < 0.5f * (from + to) ? from - PuffBeside : to + PuffBeside;
                bool lands = step == PressStep.Down;
                bool near = Mathf.Max(from - m, m - to) < Near;
                if (lands ? !near : pair != his || from - m > HeardWithin)
                {
                    continue;
                }

                found = true;
                cue = new ZoneCue
                {
                    Sound = lands ? SoundBoard.PressLand : step == PressStep.Shake ? SoundBoard.PressShake : SoundBoard.PressLift,
                    Caption = SoundCaption.Press,
                    At = _course.ToWorld(Area, Mathf.Clamp(edge, 0f, _course.LengthOf(Area)), 0f),
                    Seconds = lands ? SoundCaption.PressLandSounds : step == PressStep.Shake ? SoundCaption.PressShakeSounds : SoundCaption.PressLiftSounds,
                    Pace = _clock.Pace,
                    Lands = lands,
                    Pulse = lands ? HapticPulse.Light : (HapticPulse?)null
                };
            }

            return found;
        }

        private void OnDestroy()
        {
            if (_inHall)
            {
                Shader.SetGlobalVector(HallId, Vector4.zero);
            }
        }

        // 0 solid, 1 gone: it lies between the camera and Tavi, he is not under it, and it hangs so low that it covers something. When a finger
        // turns the camera round it stands before him, and the heads between them are those ahead of him. It comes and goes with its height,
        // never at once: he does not get out from under a head that is low.
        private float GivesWay(float from, float to, float height, float eyeM, float eyeUp)
        {
            bool between = eyeM < _taviM ? to > eyeM && (_out ? from < _taviM : to <= _taviM) : from < eyeM && (_out ? to > _taviM : from >= _taviM);
            return between ? 1f - Mathf.InverseLerp(PadGone, PadSolid, height - eyeUp) : 0f;
        }

        private void ShowShutter(double time)
        {
            ShutterOpen = _press.shutter ? Mathf.Clamp01((float)(time - PressClock.CycleOf(_press)) / ShutterLasts) : 1f;
            if (_shutter == null)
            {
                return;
            }

            _shutter.localPosition = _shutterAt + (ShutterUp * Mathf.SmoothStep(0f, 1f, ShutterOpen) * Vector3.up);
            foreach (Renderer bar in _bars)
            {
                bool shown = ShutterOpen < 1f;
                if (bar.enabled != shown)
                {
                    bar.enabled = shown;
                }
            }
        }
    }
}
