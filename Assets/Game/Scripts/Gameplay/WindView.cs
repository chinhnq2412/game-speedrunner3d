using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The wind of Gust Alley: blades that turn, streamers that fly, ribbons and grains of snow in the air, and the lamp before each fan
    /// column. It shows <see cref="WindClock"/> and decides nothing. All columns follow one clock, so the blades and the streamers of the
    /// zone are one mesh, the lamps another one, and a shader moves them.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WindView : ZoneView
    {
        /// <summary>Seconds of the pause in which a runner of the recommended level still gets through a column. check_zones.py counts with it.</summary>
        public const float GoLasts = 0.3f;

        /// <summary>Seconds before the end of a gust from which its ribbons die down. When the lamp shows that the way is free, nothing crosses the deck any more.</summary>
        public const float DiesFrom = 0.3f;

        // Turns of a fan in a second while it blows, and while the air stands still. A fan runs down more slowly than it spins up.
        private const float FullTurns = 2.1f, IdleTurns = 0.06f, RunsDown = 1.6f;

        // They are gone so many seconds before the end.
        private const float GoneBefore = 0.05f;

        // Shares in a second: how fast the streamers rise and fall, and how fast the ribbons come and go. In the spin-up the streamers stir.
        private const float FliesUp = 8f, HangsDown = 2.6f, Comes = 9f, Goes = 5f, Stirs = 0.22f;

        // So many metres behind the last column the wind is no longer heard: a zone with other dangers goes on there.
        private const float HeardBehind = 15f;

        // Metres from the camera: further away nobody sees the ribbons, and one column behind it they still cross the picture.
        private const float RibbonsWithin = 75f, RibbonsBehind = 3f;

        private const float FullTurn = 2f * Mathf.PI;
        private const float FanBeside = 1.5f;
        private const int NoColumn = -1;

        private static readonly int TurnId = Shader.PropertyToID("_Turn");
        private static readonly int FillId = Shader.PropertyToID("_Fill");
        private static readonly int ClockId = Shader.PropertyToID("_Clock");
        private static readonly int BlowId = Shader.PropertyToID("_Blow");
        private static readonly int StillId = Shader.PropertyToID("_Still");

        [Tooltip("Meshes with the blades and streamers, SR_Wind: the first half of the zone and the second one.")]
        [SerializeField] private Renderer[] _moving = Array.Empty<Renderer>();
        [Tooltip("The lamps before the columns.")]
        [SerializeField] private LampFaces _lamps;
        [Tooltip("Ribbons and grains, one mesh for each column in the order of the data, SR_Gust.")]
        [SerializeField] private Renderer[] _ribbons = Array.Empty<Renderer>();

        private WindClock _clock;
        private WindData _wind;
        private ICourse _course;
        private float _deckHalf;
        private float _pause;
        private float[] _fromZ;
        private float[] _toZ;
        private Material _solid;
        private Material _air;
        private Air _before;
        private Air _now;
        private float _speed;
        private bool _still;
        private bool _blew;
        private bool _spun;

        /// <summary>Gets the lamps.</summary>
        public LampFaces Lamps => _lamps;

        /// <summary>Gets how strongly the ribbons are seen in the last picture, 0 to 1.</summary>
        public float Strength { get; private set; }

        /// <summary>Gets the turn of the blades in the last picture, in radians.</summary>
        public float Turn { get; private set; }

        /// <summary>Gets the number of columns whose ribbons were drawn in the last picture.</summary>
        public int RibbonsShown { get; private set; }

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="moving">Meshes with all blades and streamers.</param>
        /// <param name="lamps">The lamps.</param>
        /// <param name="ribbons">One mesh with ribbons for each column.</param>
        public void Configure(int zone, Renderer[] moving, LampFaces lamps, Renderer[] ribbons)
        {
            SetZone(zone);
            _moving = moving;
            _lamps = lamps;
            _ribbons = ribbons;
        }

        /// <summary>Gives what the lamps say.</summary>
        /// <param name="phase">What the wind does.</param>
        /// <param name="started">The wind has begun.</param>
        /// <param name="pause">Seconds between two gusts.</param>
        /// <returns>The sign.</returns>
        public static LampSign SignOf(in WindPhase phase, bool started, float pause)
        {
            // The step in which a pause begins belongs to it, whatever its last digit says.
            const float Slack = 1e-3f;
            return !started ? LampSign.Dark : phase.Blows ? LampSign.Stop : pause - phase.NextIn < GoLasts - Slack ? LampSign.Go : LampSign.Late;
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            _clock = Array.Find(dangers, danger => danger is WindClock && danger.Zone == Road.NumberOf(Area)) as WindClock;
            AreaData alley = course.Data(Area);
            if (_clock == null || _moving.Length == 0 || _lamps == null || _ribbons.Length != alley.wind.push.Length)
            {
                throw new MissingReferenceException("WindView needs the clock of the wind, the blades, the lamps and " + alley.wind.push.Length + " meshes of ribbons; it has " +
                                                    _ribbons.Length + ". Build the world again.");
            }

            _course = course;
            _wind = alley.wind;
            course.TryWidth(Area, WindClock.StartOf(_wind, 0), out _, out _deckHalf);
            _pause = _wind.calm + _wind.spin;
            _fromZ = new float[_ribbons.Length];
            _toZ = new float[_ribbons.Length];
            for (int i = 0; i < _ribbons.Length; i++)
            {
                float start = WindClock.StartOf(_wind, i);
                _fromZ[i] = course.ToWorld(Area, start, 0f).Z;
                _toZ[i] = course.ToWorld(Area, start + _wind.length, 0f).Z;
            }

            _solid = new Material(_moving[0].sharedMaterial) { name = "Fans by the clock", hideFlags = HideFlags.HideAndDontSave };
            foreach (Renderer moving in _moving)
            {
                moving.sharedMaterial = _solid;
            }

            _air = new Material(_ribbons[0].sharedMaterial) { name = "Ribbons by the clock", hideFlags = HideFlags.HideAndDontSave };
            foreach (Renderer ribbon in _ribbons)
            {
                ribbon.sharedMaterial = _air;
                ribbon.enabled = false;
            }

            _lamps.Prepare();
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            WindPhase phase = _clock.Phase;
            _speed = phase.Spin01;
            _now.Fill = phase.Blows ? 1f : Stirs * phase.Spin01;
            _now.Blow = BlowOf(phase);
            _blew = phase.Blows;
            _spun = phase.Spin01 > 0f;
            Hold();
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            Hold();
            _still = lessMotion;
            WindPhase phase = _clock.Phase;
            float passed = dt * _clock.Pace;
            _speed = Mathf.Max(phase.Spin01, _speed - (RunsDown * passed));
            _now.Turn += FullTurn * Mathf.Lerp(IdleTurns, FullTurns, _speed) * passed;
            float fill = phase.Blows ? 1f : Stirs * phase.Spin01;
            _now.Fill = Mathf.MoveTowards(_now.Fill, fill, (fill > _now.Fill ? FliesUp : HangsDown) * passed);
            float blow = BlowOf(phase);
            _now.Blow = Mathf.MoveTowards(_now.Blow, blow, (blow > _now.Blow ? Comes : Goes) * passed);
            _now.Clock += passed;
            if (_now.Turn > FullTurn)
            {
                _now.Turn -= FullTurn;
                _before.Turn -= FullTurn;
            }
        }

        /// <inheritdoc/>
        public override void Hold()
        {
            _before = _now;
        }

        /// <inheritdoc/>
        public override void Present(float share, V3 eye)
        {
            Turn = Mathf.Lerp(_before.Turn, _now.Turn, share);
            Strength = Mathf.Lerp(_before.Blow, _now.Blow, share);
            float clock = Mathf.Lerp(_before.Clock, _now.Clock, share);
            _solid.SetFloat(TurnId, Turn);
            _solid.SetFloat(FillId, Mathf.Lerp(_before.Fill, _now.Fill, share));
            _solid.SetFloat(ClockId, _still ? 0f : clock);
            _air.SetFloat(BlowId, Strength);
            _air.SetFloat(ClockId, clock);
            _air.SetFloat(StillId, _still ? 1f : 0f);
            RibbonsShown = 0;
            for (int i = 0; i < _ribbons.Length; i++)
            {
                bool shown = Strength > 0f && _toZ[i] > eye.Z - RibbonsBehind && _fromZ[i] < eye.Z + RibbonsWithin;
                RibbonsShown += shown ? 1 : 0;
                if (shown != _ribbons[i].enabled)
                {
                    _ribbons[i].enabled = shown;
                }
            }

            WindPhase phase = _clock.Phase;
            _lamps.Show(SignOf(phase, _clock.Started, _pause), phase.Blows ? LampFaces.RingAt(phase.EndsIn) : 0f);
        }

        /// <summary>The spin-up is heard before each gust and the gust itself, both from the fans that Tavi runs to next.</summary>
        /// <inheritdoc/>
        public override bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            WindPhase phase = _clock.Phase;
            bool spins = phase.Spin01 > 0f && !phase.Blows;
            bool gust = phase.Blows && !_blew;
            bool warns = spins && !_spun;
            _blew = phase.Blows;
            _spun = spins;
            bool there = tavi.Area == Area && tavi.M < WindClock.StartOf(_wind, _wind.push.Length - 1) + _wind.length + HeardBehind && tavi.Mode != RunnerMode.KnockedOut && tavi.Mode != RunnerMode.Scripted;
            if (!there || (!gust && !warns))
            {
                cue = default;
                return false;
            }

            int column = NextColumn(tavi.M);
            bool inside = _clock.ColumnAt(tavi.M) != NoColumn;
            cue = new ZoneCue
            {
                Sound = gust ? SoundBoard.WindGust : SoundBoard.FanSpin,
                Caption = SoundCaption.Fan,
                At = _course.ToWorld(Area, WindClock.StartOf(_wind, column) + (0.5f * _wind.length), -_wind.push[column] * (_deckHalf + FanBeside)),
                Seconds = gust ? SoundCaption.GustSounds : SoundCaption.SpinSounds,
                Pace = _clock.Pace,
                Pulse = gust && inside ? HapticPulse.Light : (HapticPulse?)null
            };
            return true;
        }

        // How strong the ribbons want to be. The rules push to the last moment, and so long the lamp is coral.
        private static float BlowOf(in WindPhase phase)
        {
            return phase.Blows ? Mathf.Clamp01((phase.EndsIn - GoneBefore) / (DiesFrom - GoneBefore)) : 0f;
        }

        // The column in which he stands, or the next one before him; at the end of the zone the last one.
        private int NextColumn(float m)
        {
            int column = 0;
            while (column < _wind.push.Length - 1 && m >= WindClock.StartOf(_wind, column) + _wind.length)
            {
                column++;
            }

            return column;
        }

        private void OnDestroy()
        {
            if (_solid != null)
            {
                Destroy(_solid);
            }

            if (_air != null)
            {
                Destroy(_air);
            }
        }

        // What moves in the air after a step.
        private struct Air
        {
            public float Turn, Fill, Blow, Clock;
        }
    }
}
