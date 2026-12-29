using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Tavi as the player sees him, with the things that belong to him alone: the mound of a return, the drift and the snow cap of
    /// an arrival, and the Spin Ring. It reads the timelines and moves nothing in the rules.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class TaviView : MonoBehaviour
    {
        // Only the fin and the scarf show above a drift of 0.6 m.
        private const float SunkInDrift = 1.05f;
        private const float SinkFrom = ArrivalTimeline.Dropped - 0.07f;
        private const float ShakeTurns = 3.5f;
        private const float MoundSize = 1.15f;

        // On the helmet beside the fin; Tavi is 1.65 m high without it (Data/Art/characters.json).
        private const float HelmetTop = 1.6f;

        // Degrees past the camera to which he looks under a panel, seconds he cheers, and when he has the Medal (UI_DESIGN.md section 7).
        private const float Aside = 18f, CheersFor = 2.4f, PrizeTaken = 0.2f;

        [SerializeField] private RunnerAnimator _body;
        [Tooltip("snow-drift-m, 2.4 m wide: the drift of an arrival and the mound of a return. May be missing.")]
        [SerializeField] private Transform _drift;
        [Tooltip("A small lump of snow on the helmet, for an arrival without a drop. May be missing.")]
        [SerializeField] private Transform _cap;
        [SerializeField] private SpinHoop _hoop;
        [Tooltip("The ring that waits under snow in his bay of the hall. It makes room for the one that turns.")]
        [SerializeField] private GameObject[] _waiting = System.Array.Empty<GameObject>();
        [Tooltip("The Medal over the Bank key. It is gone once he has it.")]
        [SerializeField] private GameObject[] _prize = System.Array.Empty<GameObject>();
        [Tooltip("The pair he wears, on his feet and on the stands.")]
        [SerializeField] private ShoeRack _shoes;

        private Vector3 _capSize = Vector3.one;
        private SpinBays _bays;
        private bool _inBay;
        private bool _taken;

        /// <summary>Gets the body.</summary>
        public RunnerAnimator Body => _body;

        /// <summary>Gets the world point of the feet in the last picture.</summary>
        public Vector3 Position { get; private set; }

        /// <summary>Gets whether he has taken the Medal that hangs over the Bank key.</summary>
        public bool HasPrize => _taken;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="body">The model of Tavi.</param>
        /// <param name="drift">The drift, or null.</param>
        /// <param name="cap">The snow cap, or null.</param>
        /// <param name="hoop">The Spin Ring.</param>
        public void Configure(RunnerAnimator body, Transform drift, Transform cap, SpinHoop hoop)
        {
            _body = body;
            _drift = drift;
            _cap = cap;
            _hoop = hoop;
        }

        /// <summary>Sets the ring that waits in his bay. For the builder of the scene.</summary>
        /// <param name="parts">Its parts in the scene.</param>
        public void SetBay(GameObject[] parts)
        {
            _waiting = parts;
        }

        /// <summary>Sets the Medal over the Bank key, which he takes when he banks. For the builder of the scene.</summary>
        /// <param name="parts">Its parts in the scene.</param>
        public void SetPrize(GameObject[] parts)
        {
            _prize = parts;
        }

        /// <summary>Gets the pair he wears.</summary>
        public ShoeRack Shoes => _shoes;

        /// <summary>Sets the shoes on his feet and on the stands. For the builder of the scene.</summary>
        /// <param name="shoes">The shoes.</param>
        public void SetShoes(ShoeRack shoes)
        {
            _shoes = shoes;
        }

        /// <summary>Prepares the parts. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="bays">The bays of the hall.</param>
        /// <exception cref="MissingReferenceException">The body, the hoop or the shoes are missing.</exception>
        public void Prepare(PaletteData palette, SpinBays bays)
        {
            _bays = bays;
            if (_body == null || _hoop == null || _shoes == null)
            {
                throw new MissingReferenceException("TaviView needs the body, the Spin Ring and the shoes.");
            }

            _shoes.Prepare(palette);
            _body.Prepare(true);
            _hoop.Prepare(palette);
            Show(_drift, false);
            if (_cap != null)
            {
                _capSize = _cap.localScale;
                Show(_cap, false);
            }
        }

        /// <summary>Shows Tavi in a picture.</summary>
        /// <param name="look">Tavi between the last two steps.</param>
        /// <param name="rules">The rules with their timelines.</param>
        /// <param name="eye">World point of the camera in the last picture.</param>
        /// <param name="dt">Seconds since the last picture; 0 holds everything.</param>
        public void Present(RunnerLook look, RunRules rules, V3 eye, float dt)
        {
            Position = look.Feet;
            ArrivalTimeline arrival = rules.Arrival;
            if (arrival.DriftShown)
            {
                look.Feet.y -= SunkInDrift * Mathf.Clamp01((arrival.Elapsed - SinkFrom) / (ArrivalTimeline.Dropped - SinkFrom));
            }

            if (arrival.Shake01 > 0f)
            {
                float swing = Mathf.Sin(2f * Mathf.PI * ShakeTurns * (1f - arrival.Shake01));
                look.Lean = Mathf.Clamp(look.Lean + swing * arrival.Shake01, -1f, 1f);
            }

            FaceThePlayer(ref look, rules, eye);
            float raise = _bays.RaiseAt(look.Feet);
            _hoop.Present(look.State.Mode == RunnerMode.Ring, look.RingTime, look.Feet + raise * Vector3.up, look.Yaw, look.TopSpeed, raise > 0f, dt);
            look.Feet.y += raise * _hoop.Open;
            _body.Present(look, RunnerRank.Tavi, IsGone(rules.KnockOut) ? 0f : 1f, dt);
            ShowWaiting(raise > 0f && _hoop.Open > 0f);
            ShowSnow(rules);
            ShowCap(arrival.Cap01, look);
            ShowPrize(rules);
        }

        // Who fell off a deck is in the cloud from this moment on.
        private static bool IsGone(KnockOutTimeline knockOut)
        {
            return knockOut.Active && knockOut.Falling && knockOut.Elapsed >= knockOut.GoneAt;
        }

        // Under a result panel the player looks at his face, not at his back: he turns on the way through the air, or before he cheers. Who
        // falls into the cloud turns by himself.
        private static void FaceThePlayer(ref RunnerLook look, RunRules rules, V3 eye)
        {
            if (rules.Finished && rules.PhaseBelow == RunPhase.Result)
            {
                // There the camera stands before him, and he stays in the middle of the picture.
                look.Yaw = Mathf.LerpAngle(look.Yaw, Mathf.Atan2(eye.X - look.Feet.x, eye.Z - look.Feet.z) * Mathf.Rad2Deg, FinishWalk.Turned01(rules.SincePrize));
                look.Emote = FinishWalk.Cheers(rules.SincePrize, rules.StillReturn) ? CrewEmote.Cheer : look.Emote;
                return;
            }

            float tumbles = rules.KnockOut.Falling ? 0f : Mathf.SmoothStep(0f, 1f, rules.KnockOut.Tumble01);
            float turned = Mathf.Max(rules.Prize01, tumbles);
            if (turned <= 0f)
            {
                return;
            }

            float towards = Mathf.Atan2(eye.X - look.Feet.x, eye.Z - look.Feet.z) * Mathf.Rad2Deg + Aside;
            look.Yaw = Mathf.LerpAngle(look.Yaw, towards, turned);
            look.Emote = rules.Prize01 > 0f && rules.SincePrize < CheersFor ? CrewEmote.Cheer : look.Emote;
        }

        // From the moment the Medal of the interface rises, the one over the pad is gone.
        private void ShowPrize(RunRules rules)
        {
            bool taken = rules.Prize01 > 0f && !rules.AtFence && !rules.Finished && rules.SincePrize >= PrizeTaken;
            if (taken == _taken)
            {
                return;
            }

            _taken = taken;
            foreach (GameObject part in _prize)
            {
                part.SetActive(!taken);
            }
        }

        private void ShowWaiting(bool inBay)
        {
            if (inBay == _inBay)
            {
                return;
            }

            _inBay = inBay;
            foreach (GameObject part in _waiting)
            {
                part.SetActive(!inBay);
            }
        }

        private void ShowSnow(RunRules rules)
        {
            if (_drift == null)
            {
                return;
            }

            // The same snow serves both: it never happens that Tavi arrives and returns at once.
            float mound = rules.Return.Mound01;
            bool drift = rules.Arrival.DriftShown;
            Show(_drift, drift || mound > 0f);
            if (drift)
            {
                V3 at = rules.Arrival.Drift;
                _drift.position = new Vector3(at.X, at.Y, at.Z);
                _drift.localScale = Vector3.one;
            }
            else if (mound > 0f)
            {
                // The powder rises around the sunk runner, whose feet are 0.9 m deep.
                _drift.position = Position + 0.85f * Vector3.up;
                _drift.localScale = new Vector3(MoundSize, 0.2f + 1.5f * mound, MoundSize);
            }
        }

        private void ShowCap(float share, in RunnerLook look)
        {
            if (_cap == null)
            {
                return;
            }

            Show(_cap, share > 0f);
            if (share > 0f)
            {
                _cap.SetPositionAndRotation(look.Feet + HelmetTop * Vector3.up, Quaternion.Euler(0f, look.Yaw, 0f));
                _cap.localScale = share * _capSize;
            }
        }

        private static void Show(Transform part, bool shown)
        {
            if (part != null && part.gameObject.activeSelf != shown)
            {
                part.gameObject.SetActive(shown);
            }
        }
    }
}
