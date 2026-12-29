using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The bolsters of Swing Yard: the arms of each group, the soft shades below the pads, a short trail of light behind a fast one, the lamps in
    /// the floor before each group and the coral rows at its two ends. It shows <see cref="SwingClock"/> and decides nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class SwingView : ZoneView
    {
        /// <summary>Seconds in which a lamp says that the way has just opened: whoever starts later meets the pads on their way back.</summary>
        public const float GoLasts = 0.2f;

        // Share of the greatest speed at which the trail begins to show, and at which it has its whole light.
        private const float TrailFrom = 0.55f, TrailFull = 0.95f;

        // Metres along the road behind and before the camera in which shades and trails are drawn.
        private const float SeenBehind = 30f, SeenWithin = 100f;

        // Metres from Tavi to a group from which it is no longer heard, and how much quieter than its crossing it warns.
        private const float HeardWithin = 40f, WarnsSofter = 0.5f;

        // Metres between the arms of a group and the line from the camera to Tavi at which it is gone, and from which on it is solid; and the
        // height at which that line ends on him.
        private const float GoneWithin = 1.3f, SolidFrom = 2.5f, Chest = 1f;

        // Metres between two tries for a key across a row; the narrowest key has 2 m.
        private const float TryEvery = 0.5f;

        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");

        [Tooltip("The arms, turned round their Z. One piece for each group, or on a climb one for each bolster, in the order of the data.")]
        [SerializeField] private Transform[] _arms = Array.Empty<Transform>();
        [Tooltip("The trail of light of each piece, below its arms: behind pads that go to the right.")]
        [SerializeField] private Renderer[] _trails = Array.Empty<Renderer>();
        [Tooltip("The lamps in the floor. The number of a lamp is that of the group behind it.")]
        [SerializeField] private LampFaces _lamps;
        [Tooltip("The shades below the pads.")]
        [SerializeField] private SwingShades _shades;
        [Tooltip("SR_VertexLitFade, for a group that gives way.")]
        [SerializeField] private Material _fades;

        private SwingClock _clock;
        private SwingData _swing;
        private CourseMap _course;
        private Material[] _lights = Array.Empty<Material>();
        private Renderer[] _bodies = Array.Empty<Renderer>();
        private float[] _opacity = Array.Empty<float>();
        private Material _solid;
        private Material _fading;
        private bool[] _blocked = Array.Empty<bool>();
        private bool[] _warned = Array.Empty<bool>();
        private Pad[] _pads = Array.Empty<Pad>();
        private int _pieces;
        private V3 _start;
        private V3 _tavi;
        private float _topSpeed;
        private double _before;
        private double _now;
        private bool _still;

        /// <summary>Gets the lamps. That before a group has its number, from 0.</summary>
        public LampFaces Lamps => _lamps;

        /// <summary>Gets the shades of the last picture.</summary>
        public SwingShades Shades => _shades;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="arms">The arms, with their pivot in the axle: as many pieces for each group, one or one for each bolster.</param>
        /// <param name="trails">The trail of each piece.</param>
        /// <param name="lamps">The lamps.</param>
        /// <param name="shades">The shades.</param>
        /// <param name="fades">Material of a group that gives way.</param>
        public void Configure(int zone, Transform[] arms, Renderer[] trails, LampFaces lamps, SwingShades shades, Material fades)
        {
            SetZone(zone);
            _arms = arms;
            _trails = trails;
            _lamps = lamps;
            _shades = shades;
            _fades = fades;
        }

        /// <summary>Gives the opacity of a group in the last picture.</summary>
        /// <param name="group">Index of the group from 0.</param>
        /// <returns>0 to 1.</returns>
        public float OpacityOf(int group)
        {
            return _opacity[group];
        }

        /// <summary>Gives what the lamps before a group say.</summary>
        /// <param name="phase">What the group does.</param>
        /// <returns>The sign.</returns>
        public static LampSign SignOf(in SwingPhase phase)
        {
            // The step in which a way opens belongs to it, whatever its last digit says.
            const float Slack = 1e-3f;
            return phase.Blocked ? LampSign.Stop : phase.OpenFor < GoLasts - Slack ? LampSign.Go : LampSign.Late;
        }

        /// <summary>Gives the light of the trail behind a pad.</summary>
        /// <param name="speed">Speed of the pad across the road, in m/s.</param>
        /// <param name="top">Its greatest speed.</param>
        /// <returns>0 to 1.</returns>
        public static float TrailOf(float speed, float top)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TrailFrom * top, TrailFull * top, Mathf.Abs(speed)));
        }

        /// <summary>
        /// Gives how much of a group is left in the picture. One that swings between the camera and Tavi gives way: he has it behind him and it
        /// would cover him, and its arms sweep through the place of the camera. The group in which he is stays, for it hits him.
        /// </summary>
        /// <param name="swing">The bolsters.</param>
        /// <param name="group">Index of the group from 0.</param>
        /// <param name="phase">What it does.</param>
        /// <param name="eye">The camera: metres to the left of the middle, above the road of the group, along the zone.</param>
        /// <param name="tavi">Tavi, in the same way.</param>
        /// <returns>0 gone to 1 solid.</returns>
        public static float OpacityAt(SwingData swing, int group, in SwingPhase phase, Vector3 eye, Vector3 tavi)
        {
            float from = swing.groups[group].from, to = swing.groups[group].to;
            bool between = eye.z < tavi.z ? to > eye.z && to <= tavi.z : from < eye.z && from >= tavi.z;
            if (!between)
            {
                return 1f;
            }

            float enters = Beside(swing, phase, Vector3.Lerp(eye, tavi, (from - eye.z) / (tavi.z - eye.z)));
            float leaves = Beside(swing, phase, Vector3.Lerp(eye, tavi, (to - eye.z) / (tavi.z - eye.z)));
            float nearest = enters > 0f == leaves > 0f ? Mathf.Min(Mathf.Abs(enters), Mathf.Abs(leaves)) : 0f;
            return Mathf.InverseLerp(GoneWithin, SolidFrom, nearest);
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            _clock = Array.Find(dangers, danger => danger is SwingClock && danger.Zone == Road.NumberOf(Area)) as SwingClock;
            _swing = course.Data(Area).swing;
            int groups = _swing.groups.Length;
            if (_clock == null || _lamps == null || _shades == null || _fades == null || _arms.Length == 0 || _arms.Length % groups != 0 || _trails.Length != _arms.Length || Array.IndexOf(_arms, null) >= 0 ||
                Array.IndexOf(_trails, null) >= 0 || groups > LampFaces.Most)
            {
                throw new MissingReferenceException("SwingView needs the clock of the bolsters, arms and a trail for each group, the lamps, the shades and SR_VertexLitFade. Build the world again.");
            }

            _course = course;
            _pieces = _arms.Length / groups;
            _start = course.ToWorld(Area, 0f, 0f);
            _blocked = new bool[groups];
            _warned = new bool[groups];
            _opacity = new float[groups];
            _bodies = Array.ConvertAll(_arms, arm => arm.GetComponent<Renderer>());
            _solid = _bodies[0].sharedMaterial;
            _fading = new Material(_fades) { name = "Bolsters that give way", hideFlags = HideFlags.HideAndDontSave };
            _pads = Array.ConvertAll(_swing.groups, PadsOf);
            _topSpeed = 2f * Mathf.PI / _swing.period * _swing.arm * Mathf.Sin(_swing.degrees * Mathf.Deg2Rad);

            // Each group moves at its own beat, so its trail has a light of its own. The asset stays as it is.
            _lights = Array.ConvertAll(_trails, trail => new Material(trail.sharedMaterial) { name = "Trail by the clock", hideFlags = HideFlags.HideAndDontSave });
            Array.Fill(_opacity, 1f);
            for (int i = 0; i < _trails.Length; i++)
            {
                _trails[i].sharedMaterial = _lights[i];
                _trails[i].enabled = false;
            }

            _lamps.Prepare();
            MarkRows();
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            Record(tavi, _still, 0f);
            Hold();
            for (int i = 0; i < _blocked.Length; i++)
            {
                SwingPhase phase = _clock.PhaseOf(i);
                _blocked[i] = phase.Blocked;
                _warned[i] = phase.Warns;
            }

            // A floor that was laid again knows no marks.
            MarkRows();
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            Hold();
            _now = _clock.Time;
            _still = lessMotion;
            _tavi = tavi.Feet;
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
            float lowest = _swing.pivot - _swing.arm;
            _shades.Begin();
            for (int i = 0; i < _pads.Length; i++)
            {
                // Plus is to the left, which is -X: seen from below the axle a turn round -Z carries the pads there.
                SwingPhase phase = SwingClock.PhaseOf(_swing, time, i);
                for (int k = i * _pieces; k < (i + 1) * _pieces; k++)
                {
                    _arms[k].localRotation = Quaternion.Euler(0f, 0f, -phase.Angle);
                }

                _lamps.Set(i, SignOf(phase), phase.Blocked ? LampFaces.RingAt(phase.OpensIn) : 0f);
                Pad group = _pads[i];
                bool near = group.ToZ > eye.Z - SeenBehind && group.FromZ < eye.Z + SeenWithin;
                for (int k = 0; near && k < group.Below.Length; k++)
                {
                    _shades.Add(group.Below[k], -phase.U, phase.Height - lowest, 0.5f * _swing.length, group.DeckHalf, group.Steep);
                }

                ShowArms(i, OpacityAt(_swing, i, phase, OnRoad(eye, group), OnRoad(_tavi, group) + (Chest * Vector3.up)));
                for (int k = i * _pieces; k < (i + 1) * _pieces; k++)
                {
                    ShowTrail(k, near && !_still ? _opacity[i] * TrailOf(phase.Speed, _topSpeed) : 0f, phase.Speed);
                }
            }

            _shades.Show();
            _lamps.Show();
        }

        /// <summary>
        /// The bolsters of the group in which Tavi is, or of the next one before him, are heard as they begin to cross the road, and quietly
        /// already as they begin to warn, when he is close: that is 0.9 s before nobody gets through.
        /// </summary>
        /// <inheritdoc/>
        public override bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            cue = default;
            bool found = false;
            bool there = tavi.Area == Area && tavi.Mode != RunnerMode.KnockedOut && tavi.Mode != RunnerMode.Scripted;
            int his = SwingClock.GroupAt(_swing, tavi.M);
            his = his < 0 ? SwingClock.NextGroup(_swing, tavi.M) : his;
            for (int i = 0; i < _blocked.Length; i++)
            {
                SwingPhase phase = _clock.PhaseOf(i);
                bool begins = phase.Blocked && !_blocked[i];
                bool warns = phase.Warns && !_warned[i];
                _blocked[i] = phase.Blocked;
                _warned[i] = phase.Warns;
                float away = Mathf.Max(0f, _swing.groups[i].from - tavi.M);
                bool heard = begins ? away < HeardWithin : warns && away <= SwingClock.ThreatWithin;
                if (!heard || !there || i != his)
                {
                    continue;
                }

                // It sounds from the side from which the pads come, beside him or from the first of them.
                found = true;
                cue = new ZoneCue
                {
                    Sound = SoundBoard.SwingPass,
                    Caption = SoundCaption.Swing,
                    At = _course.ToWorld(Area, Mathf.Max(tavi.M, _swing.groups[i].from), phase.U),
                    Seconds = SoundCaption.SwingPassSounds,
                    Softer = Mathf.Lerp(begins ? 0f : WarnsSofter, 1f, away / HeardWithin),
                    Pace = _clock.Pace
                };
            }

            return found;
        }

        // The first and the last row of each swept stretch are coral with a zigzag, always: they say where the bolsters begin and end.
        private void MarkRows()
        {
            if (Floor == null)
            {
                return;
            }

            foreach (SwingGroupData group in _swing.groups)
            {
                MarkRow(group.from + 1f);
                MarkRow(group.to - 1f);
            }
        }

        private void MarkRow(float m)
        {
            _course.TryWidth(Area, m, out float middle, out float half);
            int last = -1;
            for (float u = middle + half - (0.5f * TryEvery); u > middle - half; u -= TryEvery)
            {
                V3 at = _course.ToWorld(Area, m, u);
                int key = Floor.FindKey(Area, at.X, at.Z);
                if (key >= 0 && key != last)
                {
                    Floor.SetVisual(key, KeyVisual.Threat, 1f);
                    last = key;
                }
            }
        }

        // Metres across from a place to the line through the axle and the pads, seen along the road: minus on one side of it, plus on the other.
        private static float Beside(SwingData swing, in SwingPhase phase, Vector3 place)
        {
            return ((place.x * (swing.pivot - phase.Height)) - ((swing.pivot - place.y) * phase.U)) / swing.arm;
        }

        // Metres to the left of the middle, above the road, along the zone. On a climb the road of the group goes on as straight as below it: so
        // a straight line stays one.
        private Vector3 OnRoad(V3 point, Pad group)
        {
            return new Vector3(group.Below[0].x - point.X, point.Y - group.FromY - (group.Steep * (point.Z - group.FromZ)), point.Z - _start.Z);
        }

        // No two groups give way at once: a rest between them is longer than the way from the camera to Tavi.
        private void ShowArms(int group, float opacity)
        {
            if ((opacity < 1f) != (_opacity[group] < 1f))
            {
                for (int k = group * _pieces; k < (group + 1) * _pieces; k++)
                {
                    _bodies[k].sharedMaterial = opacity < 1f ? _fading : _solid;
                }
            }

            _opacity[group] = opacity;
            if (opacity < 1f)
            {
                _fading.SetFloat(OpacityId, opacity);
            }
        }

        private void ShowTrail(int piece, float light, float speed)
        {
            bool shown = light > 0f;
            if (_trails[piece].enabled != shown)
            {
                _trails[piece].enabled = shown;
            }

            if (shown)
            {
                // The mesh lies behind pads that go to the right, which is a falling u.
                _trails[piece].transform.localScale = new Vector3(speed < 0f ? 1f : -1f, 1f, 1f);
                _lights[piece].SetFloat(OpacityId, light);
            }
        }

        private Pad PadsOf(SwingGroupData group)
        {
            _course.TryWidth(Area, group.bolsters[0], out float middle, out float half);
            V3 from = _course.ToWorld(Area, group.from, 0f);
            V3 to = _course.ToWorld(Area, group.to, 0f);
            return new Pad
            {
                Below = Array.ConvertAll(group.bolsters, m => Point(_course.ToWorld(Area, m, middle))),
                FromY = from.Y,
                FromZ = from.Z,
                ToZ = to.Z,
                Steep = (to.Y - from.Y) / (to.Z - from.Z),
                DeckHalf = half
            };
        }

        private static Vector3 Point(V3 at)
        {
            return new Vector3(at.X, at.Y, at.Z);
        }

        private void OnDestroy()
        {
            foreach (Material light in _lights)
            {
                if (light != null)
                {
                    Destroy(light);
                }
            }

            if (_fading != null)
            {
                Destroy(_fading);
            }
        }

        // The deck below the pads of a group.
        private sealed class Pad
        {
            public Vector3[] Below;
            public float FromY, FromZ, ToZ, Steep, DeckHalf;
        }
    }
}
