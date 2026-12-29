using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Gameplay
{
    /// <summary>What the body of a runner shows. The order is the one of <see cref="RunnerAnimator.StateNames"/>.</summary>
    public enum RunnerPose
    {
        /// <summary>Stands.</summary>
        Idle,

        /// <summary>Runs; the speed picks the clip, the step clock its place.</summary>
        Gait,

        /// <summary>The push of a jump.</summary>
        JumpStart,

        /// <summary>On the way up.</summary>
        JumpRise,

        /// <summary>On the way down.</summary>
        JumpFall,

        /// <summary>A landing without a run after it.</summary>
        Land,

        /// <summary>Tavi's tumble.</summary>
        KnockOut,

        /// <summary>The tumble of a co-player.</summary>
        Tumble,

        /// <summary>Both arms up.</summary>
        Cheer,

        /// <summary>One arm up.</summary>
        Wave,

        /// <summary>Sits in the snow and gets its breath back.</summary>
        Sit
    }

    /// <summary>Picks the pose of a runner from its state. No engine, no memory: the same look gives the same pose.</summary>
    public static class RunnerPoses
    {
        /// <summary>Seconds the push of a jump is shown.</summary>
        public const float PushTime = 0.1f;

        /// <summary>Seconds a landing is shown when no run follows.</summary>
        public const float LandingTime = 0.14f;

        // On a script the runner stands still while it is in the snow; faster than this it flies.
        private const float ScriptedStill = 0.5f;

        /// <summary>Tells whether a script leads the runner over level ground, as out of a snow hut: his legs run although no key goes down.</summary>
        /// <param name="state">The runner.</param>
        /// <returns>True while he is led.</returns>
        public static bool Led(in RunnerState state)
        {
            V3 way = state.Velocity;
            return state.Mode == RunnerMode.Scripted && Math.Abs(way.Y) <= ScriptedStill && way.X * way.X + way.Z * way.Z > ScriptedStill * ScriptedStill;
        }

        /// <summary>Gives the pose.</summary>
        /// <param name="look">The runner in this picture.</param>
        /// <returns>The pose.</returns>
        public static RunnerPose Of(in RunnerLook look)
        {
            float rise = look.State.Velocity.Y;
            switch (look.State.Mode)
            {
                case RunnerMode.KnockedOut:
                    return look.Crew ? RunnerPose.Tumble : RunnerPose.KnockOut;
                case RunnerMode.Fallen:
                    return RunnerPose.JumpFall;
                case RunnerMode.Scripted when look.Crew && Led(look.State):
                    return RunnerPose.Gait;
                case RunnerMode.Scripted:
                    return rise > ScriptedStill ? RunnerPose.JumpRise : rise < -ScriptedStill ? RunnerPose.JumpFall : RunnerPose.Idle;
                case RunnerMode.Air:
                    return rise <= 0f ? RunnerPose.JumpFall : look.AirTime < PushTime ? RunnerPose.JumpStart : RunnerPose.JumpRise;
                case RunnerMode.Ring:
                    return look.RingTime > RunnerMotion.RingUnfold ? RunnerPose.Gait : RunnerPose.Idle;
            }

            if (look.Speed > RunnerMotion.SteppingShare * look.TopSpeed)
            {
                return RunnerPose.Gait;
            }

            if (look.Sits)
            {
                return RunnerPose.Sit;
            }

            switch (look.Emote)
            {
                case CrewEmote.Wave:
                    return RunnerPose.Wave;
                case CrewEmote.Cheer:
                case CrewEmote.Spark:
                case CrewEmote.Medal:
                    return RunnerPose.Cheer;
            }

            return look.LandTime < LandingTime ? RunnerPose.Land : RunnerPose.Idle;
        }
    }
}
