using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The clock of the dangers of one zone. It reads Tavi and nobody else, so every danger is the same with the crew on or off.
    /// Order of one fixed step: Tick, then the runners move, then Hits for each of them.
    /// </summary>
    public abstract class DangerClock
    {
        /// <summary>Creates the clock.</summary>
        /// <param name="area">Data of the zone.</param>
        /// <param name="course">Converts the places of the zone to world points.</param>
        protected DangerClock(AreaData area, ICourse course)
        {
            Area = area ?? throw new ArgumentNullException(nameof(area));
            Course = course ?? throw new ArgumentNullException(nameof(course));
        }

        /// <summary>Gets the data of the zone.</summary>
        protected AreaData Area { get; }

        /// <summary>Gets the course.</summary>
        protected ICourse Course { get; }

        /// <summary>Puts the danger back to its place before a new run.</summary>
        public abstract void Restart();

        /// <summary>Moves the danger by one fixed step.</summary>
        /// <param name="tavi">Tavi after the step before.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public abstract void Tick(in RunnerState tavi, float dt);

        /// <summary>Tells whether the danger knocks a runner out in this step. A mark that only warns never does.</summary>
        /// <param name="runner">Tavi or a co-player, after this step's move.</param>
        /// <returns>True when it does.</returns>
        public abstract bool Hits(in RunnerState runner);

        /// <summary>
        /// Pushes a runner out of the body of the danger where that body does not knock anybody out. A danger without such a body, as
        /// here, pushes nobody.
        /// </summary>
        /// <param name="x">World X of the runner, corrected in place.</param>
        /// <param name="z">World Z, corrected in place.</param>
        /// <param name="vx">Speed along X, corrected in place.</param>
        /// <param name="vz">Speed along Z, corrected in place.</param>
        /// <param name="radius">Radius of the runner.</param>
        /// <returns>True when the runner touched it.</returns>
        public virtual bool PushAside(ref float x, ref float z, ref float vx, ref float vz, float radius)
        {
            return false;
        }

        /// <summary>Writes what others may know of the danger.</summary>
        /// <param name="view">The view of this step.</param>
        public abstract void Fill(ref DangerView view);
    }
}
