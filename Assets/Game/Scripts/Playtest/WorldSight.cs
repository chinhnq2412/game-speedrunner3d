using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.UI;
using UnityEngine;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Which co-players a person would see in the picture of a camera. It asks the camera of the scene and the colliders of the walls,
    /// not the sight rule of the crew itself, so it can check that rule.
    /// </summary>
    public static class WorldSight
    {
        /// <summary>From this speed on a co-player counts as moving, in m/s.</summary>
        public const float Moves = 0.6f;

        private const float Chest = 0.8f, Head = 1.5f;
        private const float Smallest = 24f;
        private const string Walls = "CameraBlocker";
        private const string Wire = "fence";

        // Nearer to the camera a co-player is a pattern of dots: CrewView3D.
        private const float Solid = 7f;

        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static HudLayout _hud;

        /// <summary>Whether a co-player moves; the Spin Ring counts, because it is seen running.</summary>
        /// <param name="mate">The co-player.</param>
        /// <returns>True when it moves.</returns>
        public static bool IsMoving(in CrewView mate)
        {
            V3 velocity = mate.State.Velocity;
            return mate.Drawn && (mate.State.Mode == RunnerMode.Ring || velocity.X * velocity.X + velocity.Z * velocity.Z > Moves * Moves);
        }

        /// <summary>
        /// Whether a co-player is in a picture: chest and head inside the frame, no wall before it and no part of the interface over it,
        /// no longer fading in near the camera, and at least 24 of 1080 pixels tall.
        /// </summary>
        /// <param name="camera">The camera.</param>
        /// <param name="aspect">Width of the picture divided by its height.</param>
        /// <param name="mate">The co-player at the place where it is drawn.</param>
        /// <returns>True when a person would see it.</returns>
        public static bool IsSeen(Camera camera, float aspect, in CrewView mate)
        {
            if (!mate.Drawn)
            {
                return false;
            }

            var feet = new Vector3(mate.State.Feet.X, mate.State.Feet.Y, mate.State.Feet.Z);
            Vector3 chest = feet + Chest * Vector3.up;
            Vector3 eye = camera.transform.position;
            return InFrame(camera, aspect, chest, out float depth) && InFrame(camera, aspect, feet + Head * Vector3.up, out _) &&
                   Tall(camera, depth) >= Smallest && depth < RenderSettings.fogEndDistance && (feet - eye).sqrMagnitude >= Solid * Solid &&
                   !UnderHud(camera, aspect, chest) && !UnderHud(camera, aspect, feet + Head * Vector3.up) && !Hidden(eye, chest);
        }

        // The parts of the interface that are always there while he runs.
        private static bool UnderHud(Camera camera, float aspect, Vector3 point)
        {
            float width = HudLayout.Height * aspect;
            if (_hud == null || !Mathf.Approximately(_hud.Width, width))
            {
                _hud = new HudLayout(width);
            }

            Vector3 local = camera.transform.InverseTransformPoint(point);
            float pixels = 0.5f * HudLayout.Height / (Mathf.Tan(0.5f * camera.fieldOfView * Mathf.Deg2Rad) * local.z);
            float x = 0.5f * width + local.x * pixels;
            float y = 0.5f * HudLayout.Height - local.y * pixels;
            return _hud.Speedo.Contains(x, y) || _hud.TopPlate.Contains(x, y) || _hud.Medals.Contains(x, y) || _hud.Pause.Contains(x, y) ||
                   _hud.Stick.Contains(x, y) || _hud.Jump.Contains(x, y);
        }

        // Posts, stands and headers hide a runner. The fences of the yard are of wire, and a person sees him through them.
        private static bool Hidden(Vector3 eye, Vector3 chest)
        {
            Vector3 way = chest - eye;
            int count = Physics.RaycastNonAlloc(eye, way, Hits, way.magnitude, LayerMask.GetMask(Walls), QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (Hits[i].collider.name.IndexOf(Wire, StringComparison.Ordinal) < 0)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>Counts the co-players in a picture.</summary>
        /// <param name="camera">The camera.</param>
        /// <param name="aspect">Width of the picture divided by its height.</param>
        /// <param name="crew">All co-players at the places where they are drawn.</param>
        /// <returns>Number of co-players.</returns>
        public static int CountSeen(Camera camera, float aspect, IReadOnlyList<CrewView> crew)
        {
            int seen = 0;
            for (int i = 0; i < crew.Count; i++)
            {
                seen += IsSeen(camera, aspect, crew[i]) ? 1 : 0;
            }

            return seen;
        }

        /// <summary>Gives the distance of the nearest drawn co-player from a ring's middle.</summary>
        /// <param name="mark">The ring.</param>
        /// <param name="crew">All co-players.</param>
        /// <param name="without">Who does not count; null when everybody does.</param>
        /// <returns>Metres, or a very large number when nobody is in that area.</returns>
        public static float NearestTo(in MarkArea mark, IReadOnlyList<CrewView> crew, Predicate<CrewView> without = null)
        {
            float nearest = float.MaxValue;
            for (int i = 0; i < crew.Count; i++)
            {
                RunnerState state = crew[i].State;
                if (crew[i].Drawn && state.Area == mark.Area && (without == null || !without(crew[i])))
                {
                    nearest = Mathf.Min(nearest, Mathf.Sqrt((state.M - mark.M) * (state.M - mark.M) + (state.U - mark.U) * (state.U - mark.U)));
                }
            }

            return nearest;
        }

        /// <summary>Whether a world point lies inside the frame of a camera, whatever its present target is.</summary>
        /// <param name="camera">The camera.</param>
        /// <param name="aspect">Width of the picture divided by its height.</param>
        /// <param name="point">World point.</param>
        /// <param name="depth">Metres in front of the camera.</param>
        /// <returns>True inside.</returns>
        public static bool InFrame(Camera camera, float aspect, Vector3 point, out float depth)
        {
            Vector3 local = camera.transform.InverseTransformPoint(point);
            float half = Mathf.Tan(0.5f * camera.fieldOfView * Mathf.Deg2Rad) * local.z;
            depth = local.z;
            return local.z > camera.nearClipPlane && Mathf.Abs(local.y) <= half && Mathf.Abs(local.x) <= half * aspect;
        }

        /// <summary>
        /// The part of a picture in which the snow of a step is looked for: 5 m wide, from 2 m above the feet to 3.6 m below them. At
        /// 24 m/s the snow flies towards the camera, so most of it lies below the feet in the picture.
        /// </summary>
        /// <param name="camera">The camera.</param>
        /// <param name="width">Width of the picture in pixels.</param>
        /// <param name="height">Height of the picture in pixels.</param>
        /// <param name="feet">World point of the feet.</param>
        /// <returns>Pixels, y from below; empty when the feet are not in the picture.</returns>
        public static RectInt AroundFeet(Camera camera, int width, int height, V3 feet)
        {
            Vector3 local = camera.transform.InverseTransformPoint(new Vector3(feet.X, feet.Y, feet.Z));
            if (local.z <= camera.nearClipPlane)
            {
                return default;
            }

            float metre = 0.5f * height / (Mathf.Tan(0.5f * camera.fieldOfView * Mathf.Deg2Rad) * local.z);
            float x = 0.5f * width + local.x * metre;
            float y = 0.5f * height + local.y * metre;
            return new RectInt(Mathf.RoundToInt(x - 2.5f * metre), Mathf.RoundToInt(y - 3.6f * metre), Mathf.RoundToInt(5f * metre), Mathf.RoundToInt(5.6f * metre));
        }

        // Height of a co-player in a picture of 1080 rows.
        private static float Tall(Camera camera, float depth)
        {
            return 1.6f * 540f / (Mathf.Tan(0.5f * camera.fieldOfView * Mathf.Deg2Rad) * depth);
        }
    }
}
