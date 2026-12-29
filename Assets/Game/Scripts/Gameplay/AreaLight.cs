using System;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Gives an area its light: one sun, three ambient colours, linear fog and the sky. The colours and the strength of the sun come
    /// from sr-palette.json, which balances them so that a key top in the sun shows the colour the owner chose; the place of the
    /// sun and the sky colour come from the area file.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AreaLight : MonoBehaviour
    {
        private static readonly int ZenithId = Shader.PropertyToID("_Zenith");
        private static readonly int HorizonId = Shader.PropertyToID("_Horizon");
        private static readonly int BelowId = Shader.PropertyToID("_Below");
        private static readonly int ReachId = Shader.PropertyToID("_Reach");
        private static readonly int MistId = Shader.PropertyToID("_BelowPower");
        private static readonly int MoonId = Shader.PropertyToID("_Moon");
        private static readonly int StarsId = Shader.PropertyToID("_Stars");

        [Tooltip("The only light of the scene.")]
        [SerializeField] private Light _sun;
        [Tooltip("Material with the gradient sky, shader SR/Sky. The colours are written into a copy.")]
        [SerializeField] private Material _sky;

        private Material _shownSky;

        /// <summary>Sets the references. For the builder of a scene and for tests.</summary>
        /// <param name="sun">The directional light.</param>
        /// <param name="sky">Material with the gradient sky.</param>
        public void Configure(Light sun, Material sky)
        {
            _sun = sun;
            _sky = sky;
        }

        /// <summary>Direction from the ground to the sun.</summary>
        /// <param name="height">Degrees above the horizon.</param>
        /// <param name="turn">Degrees from straight ahead (+Z), plus to the left.</param>
        /// <returns>A unit vector.</returns>
        public static Vector3 TowardsSun(float height, float turn)
        {
            return Quaternion.Euler(-height, -turn, 0f) * Vector3.forward;
        }

        /// <summary>Lights the scene for an area at once.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="area">Area with a light block: the hall or a zone. A plaza keeps the light of the zone before it.</param>
        /// <exception cref="ArgumentException">The area has no light of its own.</exception>
        public void Show(PaletteData palette, AreaData area)
        {
            PaletteLight light = Array.Find(palette.lights, entry => entry.id == area.id);
            if (light == null || area.light == null || string.IsNullOrEmpty(area.light.sky))
            {
                throw new ArgumentException("no light for " + area.id, nameof(area));
            }

            _sun.transform.rotation = Quaternion.LookRotation(-TowardsSun(area.light.height, area.light.turn));
            _sun.color = Hex.Parse(light.sun);
            _sun.intensity = light.sunStrength;
            RenderSettings.sun = _sun;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = Hex.Parse(light.ambientUp);
            RenderSettings.ambientEquatorColor = Hex.Parse(light.ambientSide);
            RenderSettings.ambientGroundColor = Hex.Parse(light.ambientDown);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = Hex.Parse(light.fog);
            RenderSettings.fogStartDistance = light.fogFrom;
            RenderSettings.fogEndDistance = light.fogTo;
            ShowSky(Hex.Parse(area.light.sky), Hex.Parse(light.horizon), Hex.Parse(light.fog), light.skyReach);
            _shownSky.SetFloat(MistId, light.mist);
            _shownSky.SetVector(MoonId, LightMood.MoonOf(light));
            _shownSky.SetFloat(StarsId, light.stars);
        }

        private void ShowSky(Color zenith, Color horizon, Color below, float reach)
        {
            if (_shownSky == null)
            {
                _shownSky = new Material(_sky) { name = "Sky of the area", hideFlags = HideFlags.HideAndDontSave };
            }

            _shownSky.SetColor(ZenithId, zenith);
            _shownSky.SetColor(HorizonId, horizon);
            _shownSky.SetColor(BelowId, below);
            _shownSky.SetFloat(ReachId, reach);
            RenderSettings.skybox = _shownSky;
        }

        private void OnDestroy()
        {
            if (_shownSky != null)
            {
                DestroyImmediate(_shownSky);
            }
        }
    }
}
