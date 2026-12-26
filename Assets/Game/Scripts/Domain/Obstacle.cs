using System;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// A fixed obstacle: a rectangle on the map whose corners are round, or a circle when the radius fills it.
    /// Every corner has a radius of at least 0.4 m, so a runner slides along it (GDD.md section 3).
    /// </summary>
    internal readonly struct Obstacle
    {
        private readonly float _x;
        private readonly float _z;
        private readonly float _coreX;
        private readonly float _coreZ;
        private readonly float _radius;
        private readonly float _top;

        /// <summary>Creates an obstacle.</summary>
        /// <param name="x">Middle, world X.</param>
        /// <param name="z">Middle, world Z.</param>
        /// <param name="halfX">Half size along X, corners included.</param>
        /// <param name="halfZ">Half size along Z, corners included.</param>
        /// <param name="radius">Radius of the corners.</param>
        /// <param name="top">Height of its top; feet above it pass.</param>
        public Obstacle(float x, float z, float halfX, float halfZ, float radius, float top)
        {
            _x = x;
            _z = z;
            _radius = Math.Min(radius, Math.Min(halfX, halfZ));
            _coreX = halfX - _radius;
            _coreZ = halfZ - _radius;
            _top = top;
        }

        /// <summary>Gets the first and the last Z of the obstacle.</summary>
        public float MinZ => _z - _coreZ - _radius;

        /// <summary>Gets the last Z of the obstacle.</summary>
        public float MaxZ => _z + _coreZ + _radius;

        /// <summary>Pushes a round runner out and takes away only the speed that points into the obstacle.</summary>
        /// <param name="x">World X, corrected in place.</param>
        /// <param name="z">World Z, corrected in place.</param>
        /// <param name="vx">Speed along X, corrected in place.</param>
        /// <param name="vz">Speed along Z, corrected in place.</param>
        /// <param name="feetY">Height of the feet.</param>
        /// <param name="radius">Radius of the runner.</param>
        /// <returns>True when the runner touched it.</returns>
        public bool PushOut(ref float x, ref float z, ref float vx, ref float vz, float feetY, float radius)
        {
            float need = radius + _radius;
            float fromX = x - _x;
            float fromZ = z - _z;
            if (feetY >= _top || Math.Abs(fromX) >= _coreX + need || Math.Abs(fromZ) >= _coreZ + need)
            {
                return false;
            }

            float dx = fromX - Math.Max(-_coreX, Math.Min(_coreX, fromX));
            float dz = fromZ - Math.Max(-_coreZ, Math.Min(_coreZ, fromZ));
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            if (distance >= need)
            {
                return false;
            }

            float nx;
            float nz;
            float depth;
            if (distance > 1e-5f)
            {
                nx = dx / distance;
                nz = dz / distance;
                depth = need - distance;
            }
            else if (_coreX - Math.Abs(fromX) < _coreZ - Math.Abs(fromZ))
            {
                // The middle of the runner is inside: leave by the nearest long side.
                nx = fromX < 0f ? -1f : 1f;
                nz = 0f;
                depth = need + _coreX - Math.Abs(fromX);
            }
            else
            {
                nx = 0f;
                nz = fromZ < 0f ? -1f : 1f;
                depth = need + _coreZ - Math.Abs(fromZ);
            }

            x += nx * depth;
            z += nz * depth;
            float into = vx * nx + vz * nz;
            if (into < 0f)
            {
                vx -= into * nx;
                vz -= into * nz;
            }

            return true;
        }
    }
}
