using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// What Tavi and the camera do by themselves once he is over the line: he runs on before the steps of the Crown, turns round and cheers,
    /// while the camera goes ahead under the banner and stands there, so that he, the crew and the fireworks are in one picture
    /// (concept 12). Everything follows from the seconds since the finish; nothing is kept here.
    /// </summary>
    public static class FinishWalk
    {
        /// <summary>m on the Crown at which he stops, on the key in the middle of the road.</summary>
        public const float StopsAtM = 11f;

        // The clip "cheer" (sr_runner_clips.py): seconds of a round, and when the feet come down in it.
        private const float HopRound = 1.2f, FirstLands = 0.5f, SecondLands = 1.1f;
        private const int HopsInRound = 2;

        // Whole rounds are not exact in floats.
        private const float Slack = 1e-3f;

        // m/s² with which he slows down, and metres from his place at which that is good enough.
        private const float Brakes = 30f, There = 0.15f;

        // He turns to the camera in this time, and cheers in waves: the first one as he turns.
        private const float TurnsFrom = 0.6f, Turned = 1.2f, CheersFrom = 0.8f, CheerLasts = 2.4f, CheersEvery = 4.8f;

        // The camera is there after so many seconds. Where: m on the Crown, height, degrees that it looks down, field of view. Tavi is about a third
        // as high as the picture, Klonk beside the steps is whole, and the feet of those in front of Tavi are on it.
        private const float CameraTakes = 1.5f, CameraM = 5f, CameraHigh = 2.4f, LooksDown = 4.5f, FieldOfView = 52f;

        /// <summary>Gives the stick with which he runs to his place and stops there.</summary>
        /// <param name="tavi">Tavi, on the Crown.</param>
        /// <param name="course">The road.</param>
        /// <param name="topSpeed">Top speed of his level.</param>
        /// <returns>The input of a step.</returns>
        public static RunnerInput Steer(in RunnerState tavi, CourseMap course, float topSpeed)
        {
            V3 place = course.ToWorld(AreaId.Crown, StopsAtM, 0f);
            float dx = place.X - tavi.Feet.X;
            float dz = place.Z - tavi.Feet.Z;
            float left = (float)Math.Sqrt((dx * dx) + (dz * dz));
            if (left < There)
            {
                return default;
            }

            float share = Math.Min(1f, (float)Math.Sqrt(2f * Brakes * left) / topSpeed);
            return new RunnerInput { MoveX = share * dx / left, MoveZ = share * dz / left };
        }

        /// <summary>Gives how far he has turned to the player.</summary>
        /// <param name="seconds">Seconds since the finish.</param>
        /// <returns>0 to 1.</returns>
        public static float Turned01(float seconds)
        {
            return Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(TurnsFrom, Turned, seconds));
        }

        /// <summary>Tells whether he cheers.</summary>
        /// <param name="seconds">Seconds since the finish.</param>
        /// <param name="still">Settings "Less motion" or "Calm camera": once is enough.</param>
        /// <returns>True for a cheer.</returns>
        public static bool Cheers(float seconds, bool still)
        {
            float since = seconds - CheersFrom;
            return since >= 0f && (still ? since : Mathf.Repeat(since, CheersEvery)) < CheerLasts;
        }

        /// <summary>Gives how often he has come down from a hop while he cheers.</summary>
        /// <param name="seconds">Seconds since the finish.</param>
        /// <param name="still">Settings "Less motion" or "Calm camera": once is enough.</param>
        /// <returns>Landings since the finish.</returns>
        public static int Landings(float seconds, bool still)
        {
            float since = seconds - CheersFrom;
            return LandingsIn(still ? Math.Min(since, CheerLasts) : since, CheerLasts, CheersEvery);
        }

        /// <summary>Gives how often somebody who cheers in waves has come down from a hop.</summary>
        /// <param name="since">Seconds since the first wave began; below 0 there is none yet.</param>
        /// <param name="lasts">Seconds of a wave: whole rounds of the clip.</param>
        /// <param name="every">Seconds from wave to wave.</param>
        /// <returns>Landings since then.</returns>
        public static int LandingsIn(float since, float lasts, float every)
        {
            if (since < 0f)
            {
                return 0;
            }

            float wave = Mathf.Floor(since / every);
            float now = Math.Min(lasts, since - (wave * every));
            float round = Mathf.Floor((now + Slack) / HopRound);
            float rest = now - (round * HopRound);
            int hops = (rest >= FirstLands ? 1 : 0) + (rest >= SecondLands ? 1 : 0);
            return (HopsInRound * ((int)wave * Mathf.RoundToInt(lasts / HopRound))) + (HopsInRound * (int)round) + hops;
        }

        /// <summary>Gives how far the camera is on its way to its own place.</summary>
        /// <param name="seconds">Seconds since the finish.</param>
        /// <param name="still">Settings "Less motion" or "Calm camera": it cuts.</param>
        /// <returns>0 behind Tavi, 1 there.</returns>
        public static float Camera01(float seconds, bool still)
        {
            return still ? 1f : Mathf.SmoothStep(0f, 1f, seconds / CameraTakes);
        }

        /// <summary>Gives the place of the camera: between the banner and him, on the middle of the road, nearly level.</summary>
        /// <param name="course">The road.</param>
        /// <returns>The place.</returns>
        public static CameraStand Stand(CourseMap course)
        {
            V3 at = course.ToWorld(AreaId.Crown, CameraM, 0f);
            return new CameraStand { At = new Vector3(at.X, at.Y + CameraHigh, at.Z), Yaw = 0f, Pitch = LooksDown, FieldOfView = FieldOfView };
        }
    }
}
