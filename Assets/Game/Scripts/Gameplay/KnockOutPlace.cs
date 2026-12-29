using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Finds a free place for the camera of a knock-out. The design sets how far and how high it stands; where a fence or a post would
    /// stand in that picture, the camera goes round Tavi to the nearest place from which he, the thing that hit him and the free part
    /// of the picture are clear, and on the way to which as little as possible passes before him.
    /// </summary>
    internal static class KnockOutPlace
    {
        private const int Places = 21, Rays = 17;
        private const float StepDegrees = 12f, PerDegree = 0.01f;
        private const float Head = 1.5f, Hip = 0.6f, CauseHeight = 1f;
        private const float RayRadius = 0.12f, RayPitch = 8f;

        // The panel comes 0.6 s after the hit and covers most of what stands there: a post in that part disturbs less.
        private const float BesidePanel = 0.3f;

        // A post or a board close behind him does not hide him, but he is hard to tell from it: metres, and how much that disturbs.
        private const float Behind = 8f, BehindHim = 0.35f;

        // Klonk is 4 m wide and 6 m high: nearer than the first the camera would stand in him, nearer than the second he fills the
        // picture and his head is out of it. The best place is the one with Tavi between him and the camera.
        private const float FromCause = 3.2f, WholeCause = 8.5f, PerMetre = 1.6f;
        private const float InWall = 20f, Hidden = 4f;

        // How much a post on the way to the place disturbs, against one that stays in the picture at the end.
        private const float OnTheWay = 0.5f;

        // Places on the way round somebody who fell at which a leg of a portal is looked for: they lie 1 m apart at the most.
        private const int WayPieces = 24;

        // Metres below the deck down to which somebody who fell is to be seen.
        private const float SeenDown = 5f;

        // What stands in the picture at each place, in steps from the outermost one on the left to the outermost one on the right.
        private static readonly float[] Posts = new float[Places];

        /// <summary>Gives the way round Tavi. Call it once at the hit.</summary>
        /// <param name="view">Yaw of the camera in degrees, metres behind Tavi and metres above his feet, as the design has them.</param>
        /// <param name="tavi">Where the tumble ends.</param>
        /// <param name="cause">World point of the danger.</param>
        /// <param name="halfWidth">Tangent of half the horizontal field of view.</param>
        /// <param name="free">Where the panel begins: 0 left edge, 1 right edge.</param>
        /// <param name="tuning">Walls, and the place of Tavi in the picture.</param>
        /// <returns>Degrees round Tavi, 0 when the place of the design is free.</returns>
        public static float OrbitOf(Vector3 view, Vector3 tavi, Vector3 cause, float halfWidth, float free, CameraTuning tuning)
        {
            const int Middle = Places / 2;
            for (int i = 0; i < Places; i++)
            {
                Posts[i] = PostsAt(view + (i - Middle) * StepDegrees * Vector3.right, tavi, cause, halfWidth, free, tuning);
            }

            float best = 0f;
            float least = float.MaxValue;
            for (int i = 0; i < Places; i++)
            {
                // 0, 12, -12, 24, -24 degrees and so on: of two equal places the nearer one.
                int steps = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1);
                float orbit = steps * StepDegrees;
                float cost = Mathf.Abs(orbit) * PerDegree + Posts[Middle + steps] + WayTo(Middle, steps) + NearCause(view + orbit * Vector3.right, tavi, cause);
                if (cost < least)
                {
                    least = cost;
                    best = orbit;
                }
            }

            return best;
        }

        /// <summary>
        /// Gives the way round a runner who fell off his deck: to the nearest place from which he is seen beside it until the cloud has him.
        /// The camera stays at its height above the deck.
        /// </summary>
        /// <param name="from">Yaw of the camera in degrees, metres behind him and metres above the deck at the hit.</param>
        /// <param name="hit">Where he was at the hit, at the height of the deck.</param>
        /// <param name="view">The same as the first one at the end, as the design has it.</param>
        /// <param name="gone">Where the cloud takes him, at the height of the deck.</param>
        /// <param name="tuning">Walls.</param>
        /// <param name="swings">The room of the bolsters, which have no colliders.</param>
        /// <returns>Degrees round him, 0 when he is seen from the place of the design.</returns>
        public static float OrbitOfFall(Vector3 from, Vector3 hit, Vector3 view, Vector3 gone, CameraTuning tuning, SwingRoom swings)
        {
            float best = 0f;
            float least = float.MaxValue;
            for (int i = 0; i < Places; i++)
            {
                float orbit = (i + 1) / 2 * (i % 2 == 0 ? -1 : 1) * StepDegrees;
                Vector3 eye = EyeOf(view + orbit * Vector3.right, gone);
                float cost = Mathf.Abs(orbit) * PerDegree;
                bool free = swings.IsFree(eye, tuning.WallRadius) && !Physics.CheckSphere(eye, tuning.WallRadius, tuning.Walls, QueryTriggerInteraction.Ignore);
                cost += free ? 0f : InWall;

                // The decks are no walls for the camera, but they hide who is below them.
                Vector3 below = gone + SeenDown * Vector3.down;
                cost += swings.Hides(eye, gone) || IsHidden(eye, gone, Physics.DefaultRaycastLayers) ? Hidden : 0f;
                cost += swings.Hides(eye, below) || IsHidden(eye, below, Physics.DefaultRaycastLayers) ? Hidden : 0f;
                for (int piece = 1; piece < WayPieces; piece++)
                {
                    float share = (float)piece / WayPieces;
                    if (swings.IsLeg(EyeOf(Vector3.Lerp(from, view + orbit * Vector3.right, share), Vector3.Lerp(hit, gone, share)), tuning.WallRadius))
                    {
                        cost += Hidden;
                        break;
                    }
                }

                if (cost < least)
                {
                    least = cost;
                    best = orbit;
                }
            }

            return best;
        }

        // The camera goes through all the places between the one of the design and the last one, each for the same time.
        private static float WayTo(int middle, int steps)
        {
            float sum = 0f;
            for (int i = 0; i != steps; i += steps > 0 ? 1 : -1)
            {
                sum += Posts[middle + i];
            }

            return steps == 0 ? 0f : OnTheWay * sum / Mathf.Abs(steps);
        }

        private static Vector3 EyeOf(Vector3 view, Vector3 tavi)
        {
            return tavi + Quaternion.Euler(0f, view.x, 0f) * new Vector3(0f, view.z, -view.y);
        }

        private static float NearCause(Vector3 view, Vector3 tavi, Vector3 cause)
        {
            Vector3 toCause = cause - EyeOf(view, tavi);
            float away = new Vector2(toCause.x, toCause.z).magnitude;
            return away < FromCause ? InWall : PerMetre * Mathf.Max(0f, WholeCause - away);
        }

        private static float PostsAt(Vector3 view, Vector3 tavi, Vector3 cause, float halfWidth, float free, CameraTuning tuning)
        {
            Vector3 eye = EyeOf(view, tavi);
            float cost = Physics.CheckSphere(eye, tuning.WallRadius, tuning.Walls, QueryTriggerInteraction.Ignore) ? InWall : 0f;
            cost += IsHidden(eye, tavi + Head * Vector3.up, tuning.Walls) ? Hidden : 0f;
            cost += IsHidden(eye, tavi + Hip * Vector3.up, tuning.Walls) ? Hidden : 0f;
            cost += IsHidden(eye, cause + CauseHeight * Vector3.up, tuning.Walls) ? Hidden : 0f;

            float turn = TurnOf(view.x, eye, tavi, cause, halfWidth, free, tuning);
            for (int i = 0; i < Rays; i++)
            {
                float across = (i + 0.5f) / Rays;
                Vector3 way = Quaternion.Euler(RayPitch, view.x + turn + KnockOutFrame.AngleOf(across, halfWidth), 0f) * Vector3.forward;
                bool stands = Physics.SphereCast(eye, RayRadius, way, out RaycastHit hit, view.y + Behind, tuning.Walls, QueryTriggerInteraction.Ignore);
                cost += !stands ? 0f : (across < free ? 1f : BesidePanel) * (hit.distance <= view.y ? 1f : BehindHim);
            }

            return cost;
        }

        /// <summary>Gives the turn that puts Tavi beside the panel and keeps the danger in the picture.</summary>
        /// <param name="yaw">Yaw of the camera in degrees before the turn.</param>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="tavi">World point of Tavi.</param>
        /// <param name="cause">World point of the danger.</param>
        /// <param name="halfWidth">Tangent of half the horizontal field of view.</param>
        /// <param name="free">Where the panel begins: 0 left edge, 1 right edge.</param>
        /// <param name="tuning">The place of Tavi in the picture and the largest turn.</param>
        /// <returns>Degrees.</returns>
        public static float TurnOf(float yaw, Vector3 eye, Vector3 tavi, Vector3 cause, float halfWidth, float free, CameraTuning tuning)
        {
            float toTavi = KnockOutFrame.DirectionOf(yaw, tavi.x - eye.x, tavi.z - eye.z);
            float toCause = KnockOutFrame.DirectionOf(yaw, cause.x - eye.x, cause.z - eye.z);
            return Mathf.Clamp(KnockOutFrame.Turn(toTavi, toCause, halfWidth, tuning.KnockOutPlace, free), -tuning.KnockOutTurn, tuning.KnockOutTurn);
        }

        private static bool IsHidden(Vector3 eye, Vector3 target, int walls)
        {
            return Physics.Linecast(eye, target, walls, QueryTriggerInteraction.Ignore);
        }
    }
}
