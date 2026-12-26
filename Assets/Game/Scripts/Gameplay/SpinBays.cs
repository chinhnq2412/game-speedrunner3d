using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The three bays of the hall. Their rollers carry a Spin Ring above the floor, so a runner in a bay stands as much higher as his
    /// ring does. Everywhere else a ring stands on the keys.
    /// </summary>
    public readonly struct SpinBays
    {
        // The axle of the rollers of spin-ring.fbx is 1.5 m high; a ring on the floor has its middle at 1.15 m.
        private const float Raise = 0.35f;
        private const float Reach = 1.2f;

        private readonly SpotData[] _bays;

        /// <summary>Creates the bays.</summary>
        /// <param name="hall">Data of the hall, whose origin is the origin of the world.</param>
        public SpinBays(AreaData hall)
        {
            _bays = hall.bays;
        }

        /// <summary>Gives how much higher a Spin Ring stands at a place.</summary>
        /// <param name="feet">World point of the runner.</param>
        /// <returns>Metres, 0 outside the bays.</returns>
        public float RaiseAt(Vector3 feet)
        {
            foreach (SpotData bay in _bays)
            {
                float dx = feet.x - bay.at[0];
                float dz = feet.z - bay.at[1];
                if (dx * dx + dz * dz < Reach * Reach)
                {
                    return Raise;
                }
            }

            return 0f;
        }
    }
}
