using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>
    /// The light of the typed path over time (UI_DESIGN.md section 7): one key after another lights up, run after run, each run from Tavi's
    /// feet; with less motion all keys are lit steadily. It writes the look "path light" to the floor and nothing else, only when a key
    /// changes. No allocation after construction.
    /// </summary>
    public sealed class PathRun
    {
        /// <summary>Seconds from one key to the next, and from the start of one run to the next.</summary>
        public const float KeyEvery = 0.1f, RunEvery = 1.8f;

        /// <summary>Seconds in which a key lights up, stays lit and goes dark.</summary>
        public const float Rise = 0.1f, Hold = 0.3f, Fade = 0.1f;

        /// <summary>Seconds in which the whole path goes out when its reason ends or Tavi leaves it.</summary>
        public const float GoesOut = 0.2f;

        /// <summary>Light of every key with less motion.</summary>
        public const float Steady = 0.7f;

        private readonly KeyMap _map;
        private readonly KeyPath _path;
        private readonly IKeyFloor _floor;
        private readonly int[] _keys = new int[KeyPath.Most];
        private readonly float[] _light = new float[KeyPath.Most];
        private int _count;
        private PathGoal _goal;
        private float _clock;
        private float _age;
        private float _left;
        private bool _ends;

        /// <summary>Prepares the path of a loaded floor.</summary>
        /// <param name="map">The numbered keys.</param>
        /// <param name="floor">The floor that shows them.</param>
        public PathRun(KeyMap map, IKeyFloor floor)
        {
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _floor = floor ?? throw new ArgumentNullException(nameof(floor));
            _path = new KeyPath(map);
        }

        /// <summary>Gets the number of keys of the path that is shown, also while it goes out.</summary>
        public int Count => _count;

        /// <summary>A key of the path that is shown.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>Key number.</returns>
        public int KeyAt(int i)
        {
            return _keys[i];
        }

        /// <summary>Present light of a key of the path.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>0 to 1.</returns>
        public float LightAt(int i)
        {
            return _light[i];
        }

        /// <summary>Light of a key in a run.</summary>
        /// <param name="place">Its place on the path, 0 for the key in front of Tavi.</param>
        /// <param name="clock">Seconds since the run began.</param>
        /// <returns>0 to 1.</returns>
        public static float LightOf(int place, float clock)
        {
            float t = clock - (place * KeyEvery);
            return Clamp(Math.Min(t / Rise, (Rise + Hold + Fade - t) / Fade));
        }

        /// <summary>Tells whether a runner is at a goal, so that no path leads there.</summary>
        /// <param name="area">Area of the goal and the runner.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <param name="goal">The goal.</param>
        /// <returns>True there.</returns>
        public bool IsAt(AreaId area, float x, float z, in PathGoal goal)
        {
            return _path.IsAt(area, x, z, goal);
        }

        /// <summary>Moves the light on. Call it once a picture, also while the game is paused.</summary>
        /// <param name="wanted">Whether there is a reason for a path now.</param>
        /// <param name="area">Tavi's area.</param>
        /// <param name="x">World X of Tavi.</param>
        /// <param name="z">World Z of Tavi.</param>
        /// <param name="goal">Where it leads.</param>
        /// <param name="lessMotion">All keys are lit steadily.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Tick(bool wanted, AreaId area, float x, float z, in PathGoal goal, bool lessMotion, float dt)
        {
            if (_count > 0)
            {
                _clock += dt;
                _age += dt;
                _ends |= !wanted || !goal.Equals(_goal) || !_path.IsNear(_map.Find(area, x, z));
                _left -= _ends ? dt / GoesOut : 0f;
                if (_left <= 0f)
                {
                    Cut();
                }
            }

            if (_count == 0)
            {
                if (!wanted || !_path.Lay(area, x, z, goal))
                {
                    return;
                }

                _goal = goal;
                _clock = 0f;
                _age = 0f;
                _left = 1f;
                _ends = false;
                TakeOver();
            }
            else if (_clock >= RunEvery && !_ends)
            {
                _clock %= RunEvery;
                if (!_path.Lay(area, x, z, goal))
                {
                    Cut();
                    return;
                }

                TakeOver();
            }

            for (int i = 0; i < _count; i++)
            {
                Show(i, _left * (lessMotion ? Steady * Clamp(_age / Rise) : LightOf(i, _clock)));
            }
        }

        /// <summary>Puts the path out at once, for a cut of the picture.</summary>
        public void Cut()
        {
            for (int i = 0; i < _count; i++)
            {
                Show(i, 0f);
            }

            _count = 0;
            _path.Forget();
        }

        // Keys that are on the new path too keep their light; the others go dark.
        private void TakeOver()
        {
            for (int i = 0; i < _count; i++)
            {
                if (PlaceOf(_keys[i]) < 0)
                {
                    Show(i, 0f);
                }
            }

            _count = _path.Count;
            for (int i = 0; i < _count; i++)
            {
                // Never equal to a light, so that the next Show writes the key.
                _keys[i] = _path.KeyAt(i);
                _light[i] = -1f;
            }
        }

        private int PlaceOf(int key)
        {
            for (int i = 0; i < _path.Count; i++)
            {
                if (_path.KeyAt(i) == key)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Show(int i, float light)
        {
            if (light != _light[i])
            {
                _light[i] = light;
                _floor.SetVisual(_keys[i], light > 0f ? KeyVisual.PathLight : KeyVisual.Idle, light);
            }
        }

        private static float Clamp(float value)
        {
            return Math.Min(1f, Math.Max(0f, value));
        }
    }
}
