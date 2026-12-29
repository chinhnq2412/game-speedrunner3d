using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The beacons of a zone: both lamps of a line come on when Tavi passes it for the first time in a run, those at the finish when he is over
    /// it, each with a ring of light and some stars. It shows <see cref="Battery"/> and decides nothing.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class BeaconView : ZoneView
    {
        private const int Pair = 2;

        [Tooltip("The lit faces, two for each line in the order of the road, then the two at the finish.")]
        [SerializeField] private LampFaces _faces;
        [Tooltip("World points of the middles of the lamps, in the same order.")]
        [SerializeField] private Vector3[] _lamps = System.Array.Empty<Vector3>();
        [Tooltip("Size of the two beacons at the finish against the others.")]
        [SerializeField] private float _finishSize = 1f;

        private bool[] _lit = System.Array.Empty<bool>();
        private int _passed;
        private bool _finished;

        /// <summary>Sets what draws the light round a lamp that comes on; null shows the lamps alone.</summary>
        public FinaleEffects Effects { private get; set; }

        /// <summary>Gets the number of lines with lamps, the finish too.</summary>
        public int Lines => _lit.Length;

        /// <summary>Tells whether the lamps of a line are on.</summary>
        /// <param name="line">Its number from 0; the last one is the finish.</param>
        /// <returns>True for light.</returns>
        public bool IsLit(int line)
        {
            return _lit[line];
        }

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <param name="faces">The lit faces.</param>
        /// <param name="lamps">World points of the lamps, two for each line and two for the finish.</param>
        /// <param name="finishSize">Size of the beacons at the finish.</param>
        public void Configure(int zone, LampFaces faces, Vector3[] lamps, float finishSize)
        {
            SetZone(zone);
            _faces = faces;
            _lamps = lamps;
            _finishSize = finishSize;
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            int lines = course.Data(Area).beacons.m.Length + 1;
            if (_faces == null || _lamps.Length != lines * Pair || _lamps.Length > LampFaces.Most)
            {
                throw new MissingReferenceException("BeaconView needs the faces and two lamps for each line and for the finish. Build the world again.");
            }

            _lit = new bool[lines];
            _faces.Prepare();
        }

        /// <inheritdoc/>
        public override void See(RunRules rules)
        {
            _passed = rules.Battery.Lit;
            _finished = rules.Finished;
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            for (int line = 0; line < _lit.Length; line++)
            {
                Switch(line, IsPassed(line));
            }

            _faces.Show();
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            // Lamps only come on while he runs. They go out with the cut that begins the next run, where nobody sees it.
            bool more = false;
            for (int line = 0; line < _lit.Length; line++)
            {
                if (_lit[line] || !IsPassed(line))
                {
                    continue;
                }

                more = true;
                Switch(line, true);
                for (int i = Pair * line; Effects != null && i < Pair * (line + 1); i++)
                {
                    Effects.Light(new V3(_lamps[i].x, _lamps[i].y, _lamps[i].z), IsFinish(line) ? _finishSize : 1f);
                }
            }

            if (more)
            {
                _faces.Show();
            }
        }

        /// <inheritdoc/>
        public override void Hold()
        {
        }

        /// <inheritdoc/>
        public override void Present(float share, V3 eye)
        {
        }

        private bool IsFinish(int line)
        {
            return line == _lit.Length - 1;
        }

        private bool IsPassed(int line)
        {
            return IsFinish(line) ? _finished : line < _passed;
        }

        private void Switch(int line, bool lit)
        {
            _lit[line] = lit;
            for (int i = Pair * line; i < Pair * (line + 1); i++)
            {
                _faces.Set(i, lit ? LampSign.Go : LampSign.Dark, 0f);
            }
        }
    }
}
