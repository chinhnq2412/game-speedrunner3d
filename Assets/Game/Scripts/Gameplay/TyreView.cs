using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The tyres of a hill with their bands and warn tabs. It shows <see cref="TyreClock"/> and decides nothing. Like Klonk the tyres
    /// are drawn after the snow: snow never covers a danger. A shelter that hides Tavi from the camera fades out as well.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TyreView : MonoBehaviour
    {
        private const int AfterSnow = 3060;

        // New rubber shines more than the rest of the town.
        private const float Gloss = 0.5f;

        // Metres from the camera to the box round a tyre: what of it touches the camera goes away, or it would cover the road.
        private const float GoneWithin = 0.2f, SolidFrom = 1.4f;

        // No two tyres of the picture show their white bars at the same angle.
        private const float TurnPerRow = 0.7f, TurnPerLane = 1.1f;

        // What is left of a shelter that has given way, how much of it changes in a second, and the height of Tavi's chest.
        private const float RoofLeft = 0.25f, RoofPerSecond = 5f, Chest = 1f;

        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int GlossId = Shader.PropertyToID("_Gloss");
        private static readonly int FlowId = Shader.PropertyToID("_Flow");
        private static readonly int PhaseId = Shader.PropertyToID("_Phase");

        [Tooltip("SR_VertexLitFade.")]
        [SerializeField] private Material _solid;
        [Tooltip("SR_MarkBand.")]
        [SerializeField] private Material _band;
        [Tooltip("tumble-tyre; its axle lies along X and its pivot is in its middle.")]
        [SerializeField] private GameObject _prefab;
        [Tooltip("The shelters of the ramp in the order of the data.")]
        [SerializeField] private Renderer[] _shelters = Array.Empty<Renderer>();

        private readonly Shown[] _before = new Shown[TyreClock.MostTyres];
        private readonly Shown[] _now = new Shown[TyreClock.MostTyres];
        private readonly Transform[] _bodies = new Transform[TyreClock.MostTyres];
        private readonly Renderer[] _parts = new Renderer[TyreClock.MostTyres];
        private readonly float[] _opacity = new float[TyreClock.MostTyres];
        private int _countBefore;
        private int _count;
        private float _wayPerSecond;
        private float _timeBefore;
        private float _time;
        private float _fallen;
        private float _flow;
        private bool _still;
        private bool _jumps;
        private float[] _roofs = Array.Empty<float>();
        private AreaData _hill;
        private ICourse _course;
        private AreaId _area;
        private Material _late;
        private Material _tabs;
        private Material _bands;
        private Material _roof;
        private MaterialPropertyBlock _block;
        private TyreMarks _marks;

        /// <summary>Gets the number of tyres in the last picture.</summary>
        public int Drawn { get; private set; }

        /// <summary>Gets the bands and the warn tabs. Their setting "Clear dangers" is set there.</summary>
        public TyreMarks Marks => _marks;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="solid">Material with vertex colours that can fade.</param>
        /// <param name="band">Material of the coral band.</param>
        /// <param name="prefab">The model of a tyre.</param>
        public void Configure(Material solid, Material band, GameObject prefab)
        {
            _solid = solid;
            _band = band;
            _prefab = prefab;
        }

        /// <summary>Sets the shelters. For the builder of the scene.</summary>
        /// <param name="shelters">One renderer for each shelter, in the order of the data.</param>
        public void SetShelters(Renderer[] shelters)
        {
            _shelters = shelters;
        }

        /// <summary>Gives how much of a shelter is seen.</summary>
        /// <param name="shelter">Its number in the data, from 0.</param>
        /// <returns>1, or less while it gives way to the camera.</returns>
        public float ShelterOpacity(int shelter)
        {
            return _roofs[shelter];
        }

        /// <summary>Gets how far the chevrons of the bands have run, 0 to 1.</summary>
        public float ChevronPhase => _bands.GetFloat(PhaseId);

        /// <summary>Makes all tyres and the marks. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="hill">Data of a zone with tyres.</param>
        /// <param name="course">The road.</param>
        /// <exception cref="MissingReferenceException">A material or the model is missing.</exception>
        public void Prepare(PaletteData palette, AreaData hill, ICourse course)
        {
            if (_solid == null || _band == null || _prefab == null)
            {
                throw new MissingReferenceException("TyreView needs SR_VertexLitFade, SR_MarkBand and the model of the tyre.");
            }

            int shelters = hill.shelters?.Length ?? 0;
            if (_shelters.Length != shelters)
            {
                throw new MissingReferenceException("TyreView has " + _shelters.Length + " shelters, the data " + shelters + ". Build the world again.");
            }

            _hill = hill;
            _area = Enum.Parse<AreaId>(hill.id, true);
            _course = course;
            _wayPerSecond = hill.tyres.speed;
            _roof = _shelters.Length > 0 ? _shelters[0].sharedMaterial : null;
            _roofs = new float[_shelters.Length];
            Array.Fill(_roofs, 1f);

            // The chevrons run with the clock of the tyres and not with that of the engine: they stand still when the tyres do.
            _flow = _band.GetFloat(FlowId);
            _bands = new Material(_band) { name = "Bands by the clock", hideFlags = HideFlags.HideAndDontSave };
            _bands.SetFloat(FlowId, 0f);
            _late = new Material(_solid) { name = "Tyres after the snow", hideFlags = HideFlags.HideAndDontSave, renderQueue = AfterSnow };
            _late.SetFloat(GlossId, Gloss);
            _tabs = new Material(_solid) { name = "Warn tabs after the snow", hideFlags = HideFlags.HideAndDontSave, renderQueue = AfterSnow };
            _block = new MaterialPropertyBlock();
            for (int i = 0; i < _bodies.Length; i++)
            {
                GameObject body = Instantiate(_prefab, transform);
                body.name = "Tyre";
                body.hideFlags = HideFlags.DontSave;
                _bodies[i] = body.transform;
                _parts[i] = body.GetComponentInChildren<Renderer>();
                _parts[i].sharedMaterial = _late;
                _parts[i].enabled = false;
                _opacity[i] = 1f;
            }

            _marks = new GameObject("Marks") { hideFlags = HideFlags.DontSave, layer = gameObject.layer }.AddComponent<TyreMarks>();
            _marks.transform.SetParent(transform, false);
            _marks.Prepare(palette, hill, HillShelter.LanesOf(hill), course, _bands, _tabs);
        }

        /// <summary>Starts at the places of the clock without a way to them.</summary>
        /// <param name="clock">The clock of the tyres.</param>
        /// <param name="tavi">Tavi.</param>
        public void Cut(TyreClock clock, in RunnerState tavi)
        {
            _fallen = 0f;
            _jumps = true;
            Take(clock, tavi);
            Hold();
            _marks.Cut();
        }

        /// <summary>
        /// Takes a fixed step. After a knock-out the clock stands still, and with it the tyres, the bands and the tabs. Only a tyre that was
        /// in the air behind a shelter still drops to the ground: it would hang there under the panel.
        /// </summary>
        /// <param name="clock">The clock of the tyres.</param>
        /// <param name="danger">The dangers of the step.</param>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="lessMotion">Setting: tabs and chevrons do not move by themselves.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Record(TyreClock clock, in DangerView danger, in RunnerState tavi, bool lessMotion, float dt)
        {
            bool rests = clock.Time > 0f && clock.Time == _time;
            _fallen = rests ? _fallen + dt : 0f;
            _still = lessMotion;
            Hold();
            Take(clock, tavi);
            if (!rests)
            {
                _marks.Record(danger, tavi, lessMotion, dt);
            }
        }

        /// <summary>Lets a fixed step pass in which all tyres hold still.</summary>
        public void Hold()
        {
            Array.Copy(_now, _before, _count);
            _countBefore = _count;
            _timeBefore = _time;
        }

        /// <summary>Shows a picture.</summary>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="yaw">Where the camera looks, in degrees; 0 is up the hill.</param>
        /// <param name="feet">World point of Tavi's feet.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(float share, V3 eye, float yaw, V3 feet, float dt)
        {
            var from = new Vector3(eye.X, eye.Y, eye.Z);
            Drawn = 0;
            for (int i = 0; i < _bodies.Length; i++)
            {
                float ahead = i < _count ? _now[i].At.z - eye.Z : TyreMarks.SeenFrom;
                bool shown = ahead < TyreMarks.SeenFrom && _now[i].Opacity > 0f;
                if (shown)
                {
                    Place(i, share);
                    float close = Mathf.InverseLerp(GoneWithin, SolidFrom, Mathf.Sqrt(_parts[i].bounds.SqrDistance(from)));
                    float opacity = Mathf.Min(_now[i].Opacity, Mathf.Min(close, Mathf.InverseLerp(TyreMarks.SeenFrom, TyreMarks.WholeFrom, ahead)));
                    shown = opacity > 0f;
                    Fade(i, opacity);
                }

                _parts[i].enabled = shown;
                Drawn += shown ? 1 : 0;
            }

            _bands.SetFloat(PhaseId, _still ? 0f : Mathf.Repeat(Mathf.Lerp(_timeBefore, _time, share) * _flow, 1f));
            _marks.Present((1f - share) * (_time - _timeBefore) * _wayPerSecond, from, yaw);
            GiveWay(OnRamp(eye), OnRamp(feet), _jumps ? 1f : dt);
            _jumps = false;
        }

        private void GiveWay(V3 eye, V3 feet, float dt)
        {
            var chest = new V3(feet.X, feet.Y + Chest, feet.Z);
            for (int i = 0; i < _shelters.Length; i++)
            {
                bool hides = HillShelter.Hides(_hill, _hill.shelters[i], eye, feet) || HillShelter.Hides(_hill, _hill.shelters[i], eye, chest);
                float seen = Mathf.MoveTowards(_roofs[i], hides ? RoofLeft : 1f, dt * RoofPerSecond);
                if (seen == _roofs[i])
                {
                    continue;
                }

                _roofs[i] = seen;
                _shelters[i].sharedMaterial = seen < 1f ? _solid : _roof;
                _block.SetFloat(OpacityId, seen);
                _shelters[i].SetPropertyBlock(seen < 1f ? _block : null);
            }
        }

        // u, height above the ramp and m, as HillShelter wants them.
        private V3 OnRamp(V3 at)
        {
            _course.ToRoad(_area, at.X, at.Z, out float m, out float u);
            return new V3(u, at.Y - _course.ToWorld(_area, m, u).Y, m);
        }

        private void Take(TyreClock clock, in RunnerState tavi)
        {
            IReadOnlyList<TyreBody> bodies = clock.Bodies;
            _time = clock.Time;
            _count = Mathf.Min(bodies.Count, _now.Length);
            for (int i = 0; i < _count; i++)
            {
                TyreBody body = bodies[i];
                if (_fallen > 0f && body.Stage == TyreStage.Rolling && HillShelter.IsFalling(_hill, body.Lane, body.M))
                {
                    body.Lift = Mathf.Max(0f, body.Lift - 0.5f * HillShelter.Drop * _fallen * _fallen);
                }

                V3 at = clock.MiddleOf(body);
                _now[i] = new Shown
                {
                    Row = body.Row, Lane = body.Lane, At = new Vector3(at.X, at.Y, at.Z), Rolled = body.Rolled, Opacity = clock.OpacityOf(tavi, body)
                };
            }
        }

        // The list gets shorter at its front and longer at its end, so a tyre is found by its name and not by its place.
        private void Place(int index, float share)
        {
            Shown now = _now[index];
            Vector3 at = now.At;
            float rolled = now.Rolled;
            for (int i = 0; i < _countBefore; i++)
            {
                if (_before[i].Row == now.Row && _before[i].Lane == now.Lane)
                {
                    at = Vector3.Lerp(_before[i].At, at, share);
                    rolled = Mathf.Lerp(_before[i].Rolled, rolled, share);
                    break;
                }
            }

            float turned = rolled + now.Row * TurnPerRow + now.Lane * TurnPerLane;
            _bodies[index].SetPositionAndRotation(at, Quaternion.Euler(-Mathf.Repeat(turned, 2f * Mathf.PI) * Mathf.Rad2Deg, 0f, 0f));
        }

        private void Fade(int index, float opacity)
        {
            if (Mathf.Abs(opacity - _opacity[index]) > 0.004f)
            {
                _opacity[index] = opacity;
                _block.SetFloat(OpacityId, opacity);
                _parts[index].SetPropertyBlock(opacity < 0.995f ? _block : null);
            }
        }

        private void OnDestroy()
        {
            if (_late != null)
            {
                Destroy(_late);
            }

            if (_tabs != null)
            {
                Destroy(_tabs);
            }

            if (_bands != null)
            {
                Destroy(_bands);
            }
        }

        // One tyre after a step.
        private struct Shown
        {
            public int Row, Lane;
            public Vector3 At;
            public float Rolled, Opacity;
        }
    }
}
