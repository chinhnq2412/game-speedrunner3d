using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Gameplay
{
    /// <summary>The fixed scenery of one area.</summary>
    [Serializable]
    public struct AreaRoot
    {
        /// <summary>The area.</summary>
        public AreaId Area;

        /// <summary>Parent of everything that stands there. Not the key floor, which lives for the whole road.</summary>
        public GameObject Root;
    }

    /// <summary>A piece of scenery with a plain copy that takes its place from far, so that rails and pines behind a zone cost little. A thing
    /// that nobody sees from far, such as a shadow on the snow, has no copy and is only switched off.</summary>
    [Serializable]
    public struct FarPair
    {
        /// <summary>The piece with all its detail.</summary>
        public Renderer Near;

        /// <summary>The plain copy, or null. Never drawn together with <see cref="Near"/>.</summary>
        public Renderer Far;

        /// <summary>World Z where the piece starts and ends.</summary>
        public float FromZ, ToZ;

        /// <summary>Metres along the road from the camera to the piece from which the copy is shown, or nothing.</summary>
        public float Away;
    }

    /// <summary>
    /// Takes the light along the road: over the last 10 m before a gate and the first 10 m behind it one area fades into the next,
    /// so that the keys of the new zone come up in their own light. A plaza keeps the light of the zone before it. Scenery that lies
    /// behind the fog is switched off, and the horizon from <see cref="HorizonEnds"/> on. The letters and the detail of the keys fade by themselves, see <see cref="KeyFloor"/>.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AreaStreamer : MonoBehaviour
    {
        /// <summary>Metres before and behind a gate in which the light changes.</summary>
        public const float FadeLength = 10f;

        /// <summary>Share of the climb of the road by which the horizon rises. A little, so that the town sinks below the hill.
        /// sr_backdrop_layout.py counts with the same number.</summary>
        public const float FarRises = 0.35f;

        /// <summary>
        /// The horizon ends where this area begins; before that it melts into the fog. From the bridge on the road is so high and so open that hills
        /// and houses that rise with it only a little would hang below it like toys on a tray, by day in the middle of the night.
        /// sr_backdrop_layout.py counts with the same area.
        /// </summary>
        public const AreaId HorizonEnds = AreaId.Zone7;

        private const float SmallChange = 1e-4f;
        private const float RootMargin = 12f;
        private const float PairMargin = 2f;

        // The veil from which the horizon goes through holes: its last 4 m. The sky behind it is not quite the colour of the fog.
        private const float HolesFrom = 0.9f;
        private const string Holes = "_SR_FADES";

        private static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        private static readonly int ZenithId = Shader.PropertyToID("_Zenith");
        private static readonly int HorizonId = Shader.PropertyToID("_Horizon");
        private static readonly int BelowId = Shader.PropertyToID("_Below");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");
        private static readonly int MistId = Shader.PropertyToID("_BelowPower");
        private static readonly int MoonId = Shader.PropertyToID("_Moon");
        private static readonly int StarsId = Shader.PropertyToID("_Stars");
        private static readonly int SoftenId = Shader.PropertyToID("_SRSoften");
        private static readonly int VeilId = Shader.PropertyToID("_Veil");

        [Tooltip("The only light of the scene.")]
        [SerializeField] private Light _sun;
        [Tooltip("Material with the gradient sky, shader SR/Sky. The colours are written into a copy.")]
        [SerializeField] private Material _sky;
        [Tooltip("Scenery of each area.")]
        [SerializeField] private AreaRoot[] _roots = Array.Empty<AreaRoot>();
        [Tooltip("Hills and hall roofs on the horizon. They go along the road with the camera.")]
        [SerializeField] private Transform _far;
        [Tooltip("Rails and pines with a plain copy for far away.")]
        [SerializeField] private FarPair[] _pairs = Array.Empty<FarPair>();
        [Tooltip("The dynamo of the hall with its padlock.")]
        [SerializeField] private GameObject[] _dynamo = Array.Empty<GameObject>();
        [Tooltip("The dynamo without its padlock and with an amber lamp: an Overdrive is ready.")]
        [SerializeField] private GameObject _dynamoReady;

        private CourseMap _course;
        private LightMood[] _moods = Array.Empty<LightMood>();
        private float[] _gates = Array.Empty<float>();
        private float[] _rootFrom = Array.Empty<float>();
        private float[] _rootTo = Array.Empty<float>();
        private Material _shownSky;
        private Renderer[] _farParts = Array.Empty<Renderer>();
        private Material _farVeil;
        private bool _farHoles;
        private float _farEnds;
        private float _fogTo;
        private bool _shown;

        /// <summary>Gets the number of the light the way starts from: 0 the hall, then the zones.</summary>
        public int From { get; private set; }

        /// <summary>Gets how far the next light has come in, 0 to 1.</summary>
        public float Weight { get; private set; }

        /// <summary>Gets the share of the colour that a knock-out has taken away.</summary>
        public float Softness { get; private set; }

        /// <summary>Gets the metres ahead of the camera at which the fog has covered everything in the last picture.</summary>
        public float FogEnd => _fogTo;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="sun">The directional light.</param>
        /// <param name="sky">Material with the gradient sky.</param>
        /// <param name="roots">Scenery of each area; may be empty.</param>
        /// <param name="far">Parent of the horizon, or null.</param>
        public void Configure(Light sun, Material sky, AreaRoot[] roots, Transform far)
        {
            _sun = sun;
            _sky = sky;
            _roots = roots ?? Array.Empty<AreaRoot>();
            _far = far;
        }

        /// <summary>Gets the pieces that have a plain copy.</summary>
        public IReadOnlyList<FarPair> Pairs => _pairs;

        /// <summary>Sets the pieces that have a plain copy. For the builder of the scene and for tests.</summary>
        /// <param name="pairs">The pieces with their copies.</param>
        public void SetPairs(FarPair[] pairs)
        {
            _pairs = pairs ?? Array.Empty<FarPair>();
        }

        /// <summary>Gets what the world tells about Overdrive. Null before <see cref="Prepare"/>.</summary>
        public OverdriveSigns Overdrive { get; private set; }

        /// <summary>Sets the two looks of the dynamo in the hall. For the builder of the scene and for tests.</summary>
        /// <param name="locked">The parts that show it with its padlock.</param>
        /// <param name="ready">The one that shows it ready.</param>
        public void SetDynamo(GameObject[] locked, GameObject ready)
        {
            _dynamo = locked ?? Array.Empty<GameObject>();
            _dynamoReady = ready;
        }

        /// <summary>Gives the share of the next light at a place.</summary>
        /// <param name="z">World Z of Tavi.</param>
        /// <param name="gate">World Z of the gate.</param>
        /// <returns>0 until 10 m before the gate, 1 from 10 m behind it, soft at both ends.</returns>
        public static float ShareAt(float z, float gate)
        {
            float share = Mathf.Clamp01((z - gate + FadeLength) / (2f * FadeLength));
            return share * share * (3f - 2f * share);
        }

        /// <summary>Reads the lights of all areas. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="course">The road.</param>
        /// <exception cref="MissingReferenceException">The sun or the sky is missing.</exception>
        public void Prepare(PaletteData palette, CourseMap course)
        {
            if (_sun == null || _sky == null)
            {
                throw new MissingReferenceException("AreaStreamer needs the sun and the sky material.");
            }

            // Behind the last zone that a runner can reach there is no light that could come in.
            _course = course;
            _moods = new LightMood[course.LastZone + 1];
            _gates = new float[course.LastZone];
            _moods[0] = LightMood.Of(palette, course.Data(AreaId.Hall));
            for (int zone = 1; zone <= course.LastZone; zone++)
            {
                AreaId before = Road.Behind(zone - 1);
                _moods[zone] = LightMood.Of(palette, course.Data(Road.Zone(zone)));
                _gates[zone - 1] = zone == 1 ? course.ToWorld(AreaId.Zone1, 0f, 0f).Z : course.ToWorld(before, course.Data(before).go.lineM, 0f).Z;
            }

            _farEnds = course.LastZone >= Road.NumberOf(HorizonEnds) ? course.ToWorld(HorizonEnds, 0f, 0f).Z : float.PositiveInfinity;
            _farParts = _far == null ? Array.Empty<Renderer>() : _far.GetComponentsInChildren<Renderer>(true);
            _rootFrom = new float[_roots.Length];
            _rootTo = new float[_roots.Length];
            for (int i = 0; i < _roots.Length; i++)
            {
                AreaId area = _roots[i].Area;
                AreaData hall = course.Data(AreaId.Hall);
                _rootFrom[i] = area == AreaId.Hall ? hall.deck.centre[1] - hall.deck.radius : course.ToWorld(area, 0f, 0f).Z;
                _rootTo[i] = area == AreaId.Hall ? hall.deck.neckToY : course.ToWorld(area, course.LengthOf(area), 0f).Z;
            }

            Overdrive = new OverdriveSigns(palette.Colour("amber"), _dynamo, _dynamoReady, DistrictLight.TiersUpTo(course.LastZone));
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            _shown = false;
        }

        /// <summary>Lights a picture.</summary>
        /// <param name="taviZ">World Z of Tavi.</param>
        /// <param name="eyeZ">World Z of the camera.</param>
        /// <param name="softness">Share of the colour that a knock-out takes away, 0 to 1.</param>
        public void Present(float taviZ, float eyeZ, float softness)
        {
            int from = 0;
            while (from < _gates.Length - 1 && taviZ >= _gates[from] + FadeLength)
            {
                from++;
            }

            float weight = ShareAt(taviZ, _gates[from]);
            bool same = _shown && from == From && Mathf.Abs(weight - Weight) < SmallChange && Mathf.Abs(softness - Softness) < SmallChange;
            if (!same)
            {
                From = from;
                Weight = weight;
                Softness = softness;
                _shown = true;
                Light(LightMood.Mix(_moods[from], _moods[from + 1], weight), softness);
            }

            ShowRoots(eyeZ);
            ShowPairs(eyeZ);
            if (_far != null)
            {
                // In the same picture as the camera: a constraint of the engine comes one picture later, and after a cut the hill from
                // behind the old place would lie across the road.
                _far.position = new Vector3(0f, FarRises * _course.RoadY(eyeZ), eyeZ);
                ShowFar(HorizonVeil(taviZ, _farEnds));
            }
        }

        /// <summary>Tells how far the horizon has melted into the fog.</summary>
        /// <param name="z">World Z of Tavi.</param>
        /// <param name="end">World Z from which it is gone.</param>
        /// <returns>0 until 20 m before the end, 1 from the end on.</returns>
        public static float HorizonVeil(float z, float end)
        {
            return ShareAt(z, end - FadeLength);
        }

        private void ShowFar(float veil)
        {
            bool shown = veil < 1f;
            foreach (Renderer part in _farParts)
            {
                if (part.enabled != shown)
                {
                    part.enabled = shown;
                }
            }

            if (!shown || (_farVeil == null && veil <= 0f) || _farParts.Length == 0)
            {
                return;
            }

            if (_farVeil == null)
            {
                // The town beside the road wears the same material and stays clear.
                Material solid = _farParts[0].sharedMaterial;
                _farVeil = new Material(solid) { name = "Horizon in the fog", hideFlags = HideFlags.HideAndDontSave };
                foreach (Renderer part in _farParts)
                {
                    if (part.sharedMaterial == solid)
                    {
                        part.sharedMaterial = _farVeil;
                    }
                }
            }

            // Only so long: a shader that may cut holes takes the early depth test from a phone.
            bool holes = veil > HolesFrom;
            if (holes != _farHoles)
            {
                _farHoles = holes;
                if (holes)
                {
                    _farVeil.EnableKeyword(Holes);
                }
                else
                {
                    _farVeil.DisableKeyword(Holes);
                }
            }

            _farVeil.SetFloat(VeilId, veil);
            _farVeil.SetFloat(OpacityId, holes ? (1f - veil) / (1f - HolesFrom) : 1f);
        }

        private void Light(in LightMood mood, float softness)
        {
            _sun.transform.rotation = Quaternion.LookRotation(-mood.TowardsSun);
            _sun.color = mood.Sun;
            _sun.intensity = mood.Strength;
            RenderSettings.ambientSkyColor = mood.Up;
            RenderSettings.ambientEquatorColor = mood.Side;
            RenderSettings.ambientGroundColor = mood.Down;
            RenderSettings.fogColor = mood.Fog;
            RenderSettings.fogStartDistance = mood.FogFrom;
            RenderSettings.fogEndDistance = mood.FogTo;
            _fogTo = mood.FogTo;

            // Our shaders soften the finished colour, the fog included; the sky gets its colours softened already.
            Shader.SetGlobalFloat(SoftenId, softness);
            if (_shownSky == null)
            {
                _shownSky = new Material(_sky) { name = "Sky of the area", hideFlags = HideFlags.HideAndDontSave };
                RenderSettings.skybox = _shownSky;
            }

            _shownSky.SetColor(ZenithId, LightMood.Soften(mood.Zenith, softness));
            _shownSky.SetColor(HorizonId, LightMood.Soften(mood.Horizon, softness));
            _shownSky.SetColor(BelowId, LightMood.Soften(mood.Fog, softness));
            _shownSky.SetFloat(ReachId, mood.Reach);
            _shownSky.SetFloat(MistId, mood.Mist);
            _shownSky.SetVector(MoonId, mood.Moon);
            _shownSky.SetFloat(StarsId, mood.Stars);
        }

        private void ShowRoots(float eyeZ)
        {
            for (int i = 0; i < _roots.Length; i++)
            {
                GameObject root = _roots[i].Root;
                if (root == null)
                {
                    continue;
                }

                float away = Mathf.Max(_rootFrom[i] - eyeZ, eyeZ - _rootTo[i]);
                bool shown = away < _fogTo + (root.activeSelf ? RootMargin : 0f);
                if (shown != root.activeSelf)
                {
                    root.SetActive(shown);
                }
            }
        }

        private void ShowPairs(float eyeZ)
        {
            for (int i = 0; i < _pairs.Length; i++)
            {
                FarPair pair = _pairs[i];
                float away = Mathf.Max(pair.FromZ - eyeZ, eyeZ - pair.ToZ);
                bool far = away > pair.Away - (pair.Near.enabled ? 0f : PairMargin);
                if (far == pair.Near.enabled)
                {
                    pair.Near.enabled = !far;
                }

                if (pair.Far != null && pair.Far.enabled != far)
                {
                    pair.Far.enabled = far;
                }
            }
        }

        private void OnDestroy()
        {
            Shader.SetGlobalFloat(SoftenId, 0f);
            Overdrive?.Release();
            if (_shownSky != null)
            {
                Destroy(_shownSky);
            }

            if (_farVeil != null)
            {
                Destroy(_farVeil);
            }
        }
    }
}
