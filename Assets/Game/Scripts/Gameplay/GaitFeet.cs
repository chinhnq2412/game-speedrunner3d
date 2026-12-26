using System;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Where the clips of a runner put the soles down, measured on the model itself. A foot lands ahead of the body, so the key
    /// that sinks and the snow must lie there and not under the hips.
    /// </summary>
    public sealed class GaitFeet
    {
        // From the ankle to the middle of the sole.
        private const float AnkleToSole = 0.07f;
        private const string LeftFoot = "LeftFoot", RightFoot = "RightFoot";

        private readonly Vector2[] _places;

        /// <summary>Measures. Poses the model for that; the next pose of the game overwrites it.</summary>
        /// <param name="body">Root of the model.</param>
        /// <param name="gaits">Clips of one loop with two steps each: the left foot lands at the start, the right one in the middle.</param>
        /// <exception cref="InvalidOperationException">The model has no feet.</exception>
        public GaitFeet(Transform body, AnimationClip[] gaits)
        {
            Transform left = Find(body, LeftFoot);
            Transform right = Find(body, RightFoot);
            if (left == null || right == null)
            {
                throw new InvalidOperationException(body.name + " has no bones " + LeftFoot + " and " + RightFoot + ".");
            }

            _places = new Vector2[gaits.Length * 2];
            for (int i = 0; i < gaits.Length; i++)
            {
                gaits[i].SampleAnimation(body.gameObject, 0f);
                _places[i * 2] = Place(body, left);
                gaits[i].SampleAnimation(body.gameObject, gaits[i].length * 0.5f);
                _places[(i * 2) + 1] = Place(body, right);
            }
        }

        /// <summary>Place of a sole at the moment it lands.</summary>
        /// <param name="gait">Number of the clip.</param>
        /// <param name="left">The left foot, else the right one.</param>
        /// <returns>Metres from the runner's place: x to the right, y ahead.</returns>
        public Vector2 At(int gait, bool left)
        {
            return _places[(gait * 2) + (left ? 0 : 1)];
        }

        private static Vector2 Place(Transform body, Transform foot)
        {
            Vector3 local = Quaternion.Inverse(body.rotation) * (foot.position - body.position);
            return new Vector2(local.x, local.z + AnkleToSole);
        }

        private static Transform Find(Transform from, string bone)
        {
            if (from.name == bone)
            {
                return from;
            }

            for (int i = 0; i < from.childCount; i++)
            {
                Transform found = Find(from.GetChild(i), bone);
                if (found != null)
                {
                    return found;
                }
            }

            return null;
        }
    }
}
