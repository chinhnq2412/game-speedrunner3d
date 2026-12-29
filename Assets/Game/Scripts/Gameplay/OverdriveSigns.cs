using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// What the world tells about Overdrive: the dynamo in the hall is unlocked and its lamp is amber once a tier is ready, and every tier
    /// that was taken gives its district of the city amber windows (UI_DESIGN.md section 7). It only reads the saved game.
    /// </summary>
    public sealed class OverdriveSigns
    {
        // The beacons light the four lower districts; the last one waits for the finish. Seconds in which a district lights up.
        private const int ByBeacons = DistrictLight.Districts - 1;
        private const float DistrictTakes = 0.8f;

        private static readonly int CityId = Shader.PropertyToID("_SRCity");

        private readonly DistrictLight _city = new DistrictLight();
        private readonly GameObject[] _locked;
        private readonly GameObject _ready;
        private readonly Color _amber;
        private readonly int _tiers;
        private bool _known;
        private float _climbed;
        private float _sent;

        /// <summary>Takes the parts. A scene that was built before there were any has none, and then the dynamo stays as it is.</summary>
        /// <param name="amber">Colour of the windows.</param>
        /// <param name="locked">The dynamo with its padlock; may be empty.</param>
        /// <param name="ready">The dynamo without it and with an amber lamp, or null.</param>
        /// <param name="tiers">Tiers that this build offers.</param>
        public OverdriveSigns(Color32 amber, GameObject[] locked, GameObject ready, int tiers)
        {
            _amber = amber;
            _tiers = tiers;
            _locked = ready != null && locked != null ? locked : Array.Empty<GameObject>();
            _ready = ready;
            Send();
        }

        /// <summary>Gets whether the dynamo shows that a tier can be taken.</summary>
        public bool Ready { get; private set; }

        /// <summary>Gets the step up to which the city is lit, see <see cref="DistrictLight.Lit"/>.</summary>
        /// <remarks>Two numbers at a time: Mathf.Max makes an array of three, and this is asked in every picture.</remarks>
        public float Lit => Mathf.Max(Mathf.Max(_city.Lit, _climbed), Festive01 > 0f ? Mathf.Lerp(DistrictLight.StepOf(ByBeacons), DistrictLight.LastStep, Festive01) : 0f);

        /// <summary>
        /// Gets or sets how many beacons of the last zone are lit, 0 anywhere else. From the second one on each lights the district beside the road
        /// behind it, whatever tiers were taken, as long as he is there.
        /// </summary>
        public int Beacons { get; set; }

        /// <summary>
        /// Gets or sets how much of the whole city is lit for the finish of the game, whatever tiers were taken: 0 nothing, 1 everything. It ends
        /// with the finish, for after that the windows speak of Overdrive again.
        /// </summary>
        public float Festive01 { get; set; }

        /// <summary>Shows a picture. Costs nothing while all stays the same. Call it when the saved game is there, not before.</summary>
        /// <param name="save">The saved game.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(ProgressData save, float dt)
        {
            _city.Tick(save.overdrive, dt);

            // Only the newest district fades in: those before it were lit by the beacons before.
            int target = Beacons > 1 ? DistrictLight.StepOf(Mathf.Min(Beacons, ByBeacons)) : 0;
            _climbed = target > 0 ? Mathf.Min(target, Mathf.Max(_climbed, target - 1) + (dt / DistrictTakes)) : 0f;
            if (Lit != _sent)
            {
                Send();
            }

            bool ready = IsReady(save);
            if (!_known || ready != Ready)
            {
                _known = true;
                Ready = ready;
                foreach (GameObject part in _locked)
                {
                    part.SetActive(!ready);
                }

                if (_ready != null)
                {
                    _ready.SetActive(ready);
                }
            }
        }

        /// <summary>Puts the lights out when the scene goes: the value belongs to all shaders, and the next scene starts without it.</summary>
        public void Release()
        {
            Shader.SetGlobalVector(CityId, Vector4.zero);
        }

        // The dynamo is unlocked when Tavi has the level of the next tier and the interface has said so. It says it when he stands in the hall
        // and nothing else is open, so the player sees the padlock go. When every tier has been taken nothing is locked any more.
        private bool IsReady(ProgressData save)
        {
            int asked = ProgressRules.NextOverdriveLevel(save, _tiers);
            return asked > 0 ? save.level >= asked && save.overdriveNotice > save.overdrive : save.overdrive > 0;
        }

        // One value for all shaders, so the town stays in its batches. The colour goes as a vector: nobody turns it into linear light before
        // the shader does, as with every vertex colour.
        private void Send()
        {
            _sent = Lit;
            Shader.SetGlobalVector(CityId, new Vector4(_amber.r, _amber.g, _amber.b, _sent));
        }
    }
}
