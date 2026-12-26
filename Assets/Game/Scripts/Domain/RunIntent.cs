using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Turns the stick and the button into a RunnerInput. The stick is read relative to the camera; with Auto-run forward is the
    /// direction of the road. GDD.md section 3. The keyboard and the automatic play go through it as well.
    /// </summary>
    public static class RunIntent
    {
        /// <summary>Share of the level's speed just outside the dead zone of the stick.</summary>
        public const float SlowestShare = 0.25f;

        /// <summary>Largest angle to each side that Auto-run steers, in degrees.</summary>
        public const float AutoRunTurn = 60f;

        private const float DeadLength = 1e-3f;
        private const float BrakeFrom = 0.5f;

        /// <summary>Reads one fixed step of input.</summary>
        /// <param name="stickX">Stick to the right, -1 to 1, as the kit gives it: 0 inside the dead zone, 1 from 85% of the way on.</param>
        /// <param name="stickY">Stick away from the player, -1 to 1.</param>
        /// <param name="jumpPressed">The jump button went down in this step.</param>
        /// <param name="jumpHeld">The jump button is down.</param>
        /// <param name="cameraYaw">Yaw of the camera in degrees, 0 = +Z.</param>
        /// <returns>What the runner gets.</returns>
        public static RunnerInput FromStick(float stickX, float stickY, bool jumpPressed, bool jumpHeld, float cameraYaw)
        {
            var input = new RunnerInput { JumpPressed = jumpPressed, JumpHeld = jumpHeld };
            float length = (float)Math.Sqrt(stickX * stickX + stickY * stickY);
            if (length <= DeadLength)
            {
                return input;
            }

            float share = SlowestShare + (1f - SlowestShare) * Math.Min(1f, length);
            CameraMath.StickToWorld(stickX / length * share, stickY / length * share, cameraYaw, out input.MoveX, out input.MoveZ);
            return input;
        }

        /// <summary>Reads one fixed step of input with Auto-run on: the runner runs by itself, the stick steers and brakes.</summary>
        /// <param name="stickX">Stick to the right, -1 to 1.</param>
        /// <param name="stickY">Stick away from the player, -1 to 1; pulled back it brakes.</param>
        /// <param name="jumpPressed">The jump button went down in this step.</param>
        /// <param name="jumpHeld">The jump button is down.</param>
        /// <param name="roadYaw">Direction of the road in degrees, 0 = +Z.</param>
        /// <returns>What the runner gets.</returns>
        public static RunnerInput AutoRun(float stickX, float stickY, bool jumpPressed, bool jumpHeld, float roadYaw)
        {
            var input = new RunnerInput { JumpPressed = jumpPressed, JumpHeld = jumpHeld };
            float speed = stickY < -BrakeFrom ? 0f : 1f + Math.Min(0f, stickY) / BrakeFrom * (1f - SlowestShare);
            double yaw = (roadYaw + Math.Max(-1f, Math.Min(1f, stickX)) * AutoRunTurn) * Math.PI / 180.0;
            input.MoveX = (float)Math.Sin(yaw) * speed;
            input.MoveZ = (float)Math.Cos(yaw) * speed;
            return input;
        }
    }
}
