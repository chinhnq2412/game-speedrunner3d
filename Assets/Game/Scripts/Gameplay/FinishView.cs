using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The finish of the game: the Crown and its beam light up, the windows of the whole city follow, a Medal floats over Tavi, and fireworks
    /// and paper fill the air (concept 12). It shows <see cref="RunRules.Finished"/> with the seconds since then and decides nothing. The light
    /// of the beacons on the way uses the same effects, so it draws them in every picture.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FinishView : MonoBehaviour
    {
        // Seconds since the finish at which something begins, and at which it is all there.
        private const float LightsFrom = 0.2f, LightsFull = 1f, BeamAt = 1f, CityFrom = 0.8f, CityFull = 2.2f, FireAt = 0.6f, MedalFrom = 0.9f, MedalFull = 1.2f;

        // How long new fireworks start: a little longer than the longest credits.
        private const float Celebrates = 60f;

        // Middle of the fireworks: metres behind the line, height, half width; and where paper comes down, far enough from the camera, and half its width.
        private const float SkyM = 62f, SkyHigh = 17f, SkyHalf = 45f, PaperM = 13.5f, PaperHalf = 6.5f;

        // The Medal over his head: height of its middle, how far and how often it floats up and down, how much larger it is for a moment.
        private const float MedalHigh = 2.5f, Floats = 0.07f, FloatsEvery = 2.6f, Overshoot = 0.18f;

        private static readonly int GlowId = Shader.PropertyToID("_Glow");

        [Tooltip("Fireworks, paper and the light of a beacon.")]
        [SerializeField] private FinaleEffects _effects;
        [Tooltip("Rings, points and great lamp of the Crown, SR_CrownLights.")]
        [SerializeField] private Renderer _lights;
        [Tooltip("The beam over the great lamp.")]
        [SerializeField] private Renderer _beam;
        [Tooltip("The Medal that he has won, with its pivot in the middle.")]
        [SerializeField] private Transform _medal;

        private Material _lit;
        private float _dark;
        private float _glow;
        private Vector3 _medalSize = Vector3.one;
        private V3 _sky;
        private V3 _paper;
        private bool _fires;

        /// <summary>Gets the effects.</summary>
        public FinaleEffects Effects => _effects;

        /// <summary>Gets how much of the lights of the Crown is on, 0 to 1.</summary>
        public float Lit01 { get; private set; }

        /// <summary>Gets how much of the city is lit, 0 to 1.</summary>
        public float City01 { get; private set; }

        /// <summary>Gets whether the Medal floats over Tavi.</summary>
        public bool MedalShown => _medal.gameObject.activeSelf;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="effects">Fireworks, paper and light.</param>
        /// <param name="lights">The lights of the Crown.</param>
        /// <param name="beam">The beam over it.</param>
        /// <param name="medal">The Medal.</param>
        public void Configure(FinaleEffects effects, Renderer lights, Renderer beam, Transform medal)
        {
            _effects = effects;
            _lights = lights;
            _beam = beam;
            _medal = medal;
        }

        /// <summary>Gets everything ready. Call it once, before the first picture.</summary>
        /// <param name="course">A road with the Crown.</param>
        /// <exception cref="MissingReferenceException">A part is missing.</exception>
        public void Prepare(CourseMap course)
        {
            if (_effects == null || _lights == null || _beam == null || _medal == null)
            {
                throw new MissingReferenceException("FinishView needs the effects, the lights and the beam of the Crown and the Medal. Build the world again.");
            }

            _effects.Prepare();

            // The asset stays as it is.
            _lit = new Material(_lights.sharedMaterial) { name = "Lights of the Crown now", hideFlags = HideFlags.HideAndDontSave };
            _lights.sharedMaterial = _lit;
            _dark = _lit.GetFloat(GlowId);
            _glow = _dark;
            _medalSize = _medal.localScale;
            _paper = course.ToWorld(AreaId.Crown, PaperM, 0f);
            V3 line = course.ToWorld(AreaId.Crown, 0f, 0f);
            _sky = new V3(line.X, line.Y + SkyHigh, line.Z + SkyM);
            Cut();
        }

        /// <summary>Puts everything out at once: Tavi was put somewhere else.</summary>
        public void Cut()
        {
            _fires = false;
            _effects.Cut();
            Show(0f, false);
            City01 = 0f;
            _medal.gameObject.SetActive(false);
        }

        /// <summary>Shows a picture.</summary>
        /// <param name="rules">The rules of the run.</param>
        /// <param name="tavi">World point of Tavi's feet in this picture.</param>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="lessMotion">Setting: few and slow pieces, and the Medal stands still.</param>
        /// <param name="dt">Seconds since the last picture; 0 holds everything.</param>
        public void Present(RunRules rules, Vector3 tavi, V3 eye, bool lessMotion, float dt)
        {
            _effects.LessMotion = lessMotion;
            if (rules.Finished)
            {
                float now = rules.SincePrize;
                Show(lessMotion ? 1f : Mathf.InverseLerp(LightsFrom, LightsFull, now), lessMotion || now >= BeamAt);
                City01 = Mathf.InverseLerp(CityFrom, CityFull, now);
                ShowMedal(now, tavi, eye, lessMotion);
                if (!_fires && now >= FireAt)
                {
                    _fires = true;
                    _effects.Celebrate(_sky, SkyHalf, _paper, PaperHalf, Celebrates);
                }
            }

            _effects.Present(eye, dt);
        }

        private void Show(float lit, bool beam)
        {
            Lit01 = lit;
            float glow = Mathf.Lerp(_dark, 1f, lit);
            if (glow != _glow)
            {
                _glow = glow;
                _lit.SetFloat(GlowId, glow);
            }

            if (_beam.enabled != beam)
            {
                _beam.enabled = beam;
            }
        }

        // It pops up over his head and turns its front to the player.
        private void ShowMedal(float now, Vector3 tavi, V3 eye, bool still)
        {
            bool shown = now >= MedalFrom;
            if (MedalShown != shown)
            {
                _medal.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            float share = still ? 1f : Mathf.InverseLerp(MedalFrom, MedalFull, now);
            float floats = still ? 0f : Floats * Mathf.Sin(2f * Mathf.PI * (now - MedalFrom) / FloatsEvery);
            _medal.SetPositionAndRotation(tavi + ((MedalHigh + floats) * Vector3.up), Quaternion.Euler(0f, Mathf.Atan2(eye.X - tavi.x, eye.Z - tavi.z) * Mathf.Rad2Deg, 0f));
            _medal.localScale = share * (1f + (Overshoot * 4f * share * (1f - share))) * _medalSize;
        }

        private void OnDestroy()
        {
            if (_lit != null)
            {
                Destroy(_lit);
            }
        }
    }
}
