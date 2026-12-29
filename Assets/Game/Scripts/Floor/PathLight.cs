using System;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;

namespace SpeedRunner.Floor
{
    /// <summary>What a typed path can lead to.</summary>
    public enum PathEnd
    {
        /// <summary>Tavi's training bay in the hall.</summary>
        Bay,

        /// <summary>Gate 1 at the end of the hall.</summary>
        Gate,

        /// <summary>The Bank pad of a plaza.</summary>
        Pad
    }

    /// <summary>
    /// The typed path on a loaded key floor: whoever plays says where it leads, the keys light up by themselves. It costs no mesh, no material
    /// and no draw call; two texels for each key change, as with a step.
    /// </summary>
    public sealed class PathLight
    {
        private readonly PathGoal[] _goals = new PathGoal[3];
        private readonly PathRun _run;

        /// <summary>Prepares the path.</summary>
        /// <param name="floor">The key floor, already loaded. Make a new path after another <see cref="KeyFloor.Load"/>.</param>
        /// <exception cref="ArgumentException">The floor is not loaded, or has no hall or no plaza.</exception>
        public PathLight(KeyFloor floor)
        {
            if (floor == null || floor.Map == null)
            {
                throw new ArgumentException("the path needs a loaded floor", nameof(floor));
            }

            AreaData hall = floor.Map.Space.Data(AreaId.Hall);
            AreaData plaza = floor.Map.Space.Data(AreaId.Plaza1);
            if (hall == null || plaza == null)
            {
                throw new ArgumentException("the path needs the hall and a plaza", nameof(floor));
            }

            _goals[(int)PathEnd.Bay] = PathGoal.Bay(hall);
            _goals[(int)PathEnd.Gate] = PathGoal.Gate(hall);
            _goals[(int)PathEnd.Pad] = PathGoal.Pad(plaza);
            _run = new PathRun(floor.Map, floor);
        }

        /// <summary>Gets the number of keys of the path that is shown, also while it goes out.</summary>
        public int Count => _run.Count;

        /// <summary>A key of the path that is shown.</summary>
        /// <param name="i">0 to Count - 1, the first one next to Tavi.</param>
        /// <returns>Key number.</returns>
        public int KeyAt(int i)
        {
            return _run.KeyAt(i);
        }

        /// <summary>Present light of a key of the path.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>0 to 1.</returns>
        public float LightAt(int i)
        {
            return _run.LightAt(i);
        }

        /// <summary>Tells whether Tavi has arrived, so that no path leads there.</summary>
        /// <param name="end">Where it would lead.</param>
        /// <param name="tavi">Tavi, in the area of that place.</param>
        /// <returns>True there.</returns>
        public bool IsAt(PathEnd end, in RunnerState tavi)
        {
            return _run.IsAt(tavi.Area, tavi.Feet.X, tavi.Feet.Z, _goals[(int)end]);
        }

        /// <summary>Moves the light on by one picture, before <see cref="KeyFloor.Present"/>.</summary>
        /// <param name="wanted">Whether there is a reason for a path now. Without one it goes out in 0.2 s.</param>
        /// <param name="end">Where it leads.</param>
        /// <param name="tavi">Tavi, in the area of that place.</param>
        /// <param name="lessMotion">All keys are lit steadily.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Tick(bool wanted, PathEnd end, in RunnerState tavi, bool lessMotion, float dt)
        {
            _run.Tick(wanted, tavi.Area, tavi.Feet.X, tavi.Feet.Z, _goals[(int)end], lessMotion, dt);
        }

        /// <summary>Puts the path out at once, for a cut of the picture.</summary>
        public void Cut()
        {
            _run.Cut();
        }
    }
}
