using System;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// A fixed obstacle: a rectangle on the map whose corners are round, a circle when the radius fills it, or a wall with round ends from
    /// one point to another, which may stand askew. Every corner has a radius of at least 0.4 m, so a runner slides along it
    /// (GDD.md section 3).
    /// </summary>
    internal readonly struct Obstacle
    {
        private readonly float _x;
        private readonly float _z;
        private readonly float _coreX;
        private readonly float _coreZ;
        private readonly float _radius;
        private readonly float _top;

        // Only a wall between two points has a direction: cosine and sine of the angle from world X to it. The others keep 0 and 0.
        private readonly float _cos;
        private readonly float _sin;
        private readonly float _cutZ;

        /// <summary>Creates an obstacle that stands square to the road.</summary>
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
            _cos = 0f;
            _sin = 0f;
            _cutZ = float.MaxValue;
        }

        /// <summary>Creates a wall with round ends between two points.</summary>
        /// <param name="fromX">World X of the middle of its first end.</param>
        /// <param name="fromZ">World Z of the middle of its first end.</param>
        /// <param name="toX">World X of the middle of its other end.</param>
        /// <param name="toZ">World Z of the middle of its other end.</param>
        /// <param name="radius">Half of its thickness.</param>
        /// <param name="top">Height of its top; feet above it pass.</param>
        /// <param name="cutZ">World Z at which it is cut off: nothing of it stands behind there.</param>
        public Obstacle(float fromX, float fromZ, float toX, float toZ, float radius, float top, float cutZ)
        {
            float dx = toX - fromX;
            float dz = toZ - fromZ;
            float length = (float)Math.Sqrt(dx * dx + dz * dz);
            _x = (fromX + toX) * 0.5f;
            _z = (fromZ + toZ) * 0.5f;
            _radius = radius;
            _coreX = length * 0.5f;
            _coreZ = 0f;
            _top = top;
            _cos = dx / length;
            _sin = dz / length;
            _cutZ = cutZ;
        }

        /// <summary>Gets the first Z of the obstacle.</summary>
        public float MinZ => HasDirection ? _z - Math.Abs(_sin) * _coreX - _radius : _z - _coreZ - _radius;

        /// <summary>Gets the last Z of the obstacle.</summary>
        public float MaxZ => HasDirection ? Math.Min(_cutZ, _z + Math.Abs(_sin) * _coreX + _radius) : _z + _coreZ + _radius;

        private bool HasDirection => _cos != 0f || _sin != 0f;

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
            bool turned = HasDirection;
            if (turned)
            {
                // Measured along the wall and across it; the push is turned back below.
                float across = fromZ * _cos - fromX * _sin;
                fromX = fromX * _cos + fromZ * _sin;
                fromZ = across;
            }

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

            if (turned)
            {
                float worldX = nx * _cos - nz * _sin;
                nz = nx * _sin + nz * _cos;
                nx = worldX;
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
