using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Tells the loops once a picture what they follow: the music the part of the game, the hum Tavi's Spin Ring, the rolling the tyre that is
    /// nearest to him, and the drone of the belts how far he is from one. It reads the rules and changes nothing in them.
    /// </summary>
    public sealed class LoopFollower
    {
        // Metres beside Tavi at which a tyre is heard from that side alone.
        private const float WholeSide = 8f;

        private readonly SessionParts _parts;
        private readonly RunRules _rules;
        private readonly RunnerMotion _tavi;

        /// <summary>Creates the follower.</summary>
        /// <param name="parts">The session's parts.</param>
        /// <param name="rules">The rules of the run.</param>
        /// <param name="tavi">Tavi's motor.</param>
        public LoopFollower(SessionParts parts, RunRules rules, RunnerMotion tavi)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            _tavi = tavi ?? throw new ArgumentNullException(nameof(tavi));
        }

        /// <summary>Moves the loops on, also while the game rests.</summary>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(float dt)
        {
            ProgressData settings = _parts.Progress.Current;
            RunPhase below = _rules.PhaseBelow;
            bool plays = !_rules.Paused && (below == RunPhase.Hall || below == RunPhase.Zone || below == RunPhase.Plaza);

            // The free return of the safety bar has an arrival too, but the run goes on and its music with it.
            _parts.Loops.SetChase(IsHunted());
            _parts.Loops.PlayMusic(_rules.Returns ? RunPhase.Zone : below, _rules.Paused, settings.music, dt);
            float away = NearestTyre(out float side);
            _parts.Loops.PlayMachines(!plays, _tavi.RingTime, away, side, NearestBelt(), settings.sound, dt);
        }

        private bool IsHunted()
        {
            foreach (DangerClock danger in _parts.Dangers)
            {
                if (danger is ChaseClock { Stage: ChaseStage.Running })
                {
                    return true;
                }
            }

            return false;
        }

        // They are heard from the plazas before and behind them, too.
        private float NearestBelt()
        {
            RunnerState tavi = _tavi.State;
            float nearest = float.PositiveInfinity;
            for (AreaId area = tavi.Area - 1; area <= tavi.Area + 1; area++)
            {
                BeltBlockData[] blocks = area <= AreaId.Hall || area > Road.Behind(_parts.Course.LastZone) ? null : _parts.Course.Data(area).belts?.blocks;
                float m = blocks == null ? 0f : tavi.Feet.Z - _parts.Course.ToWorld(area, 0f, 0f).Z;
                for (int i = 0; blocks != null && i < blocks.Length; i++)
                {
                    nearest = Math.Min(nearest, Math.Max(0f, Math.Max(blocks[i].m - m, m - blocks[i].m - blocks[i].length)));
                }
            }

            return nearest;
        }

        private float NearestTyre(out float side)
        {
            side = 0f;
            float nearest = float.PositiveInfinity;
            V3 feet = _tavi.State.Feet;
            AreaId area = _tavi.State.Area;
            TyreClock clock = _parts.TyresAt(area);
            if (clock == null || !clock.Started)
            {
                return nearest;
            }

            IReadOnlyList<TyreBody> tyres = clock.Bodies;
            for (int i = 0; i < tyres.Count; i++)
            {
                TyreBody tyre = tyres[i];
                if (tyre.Stage == TyreStage.Rolling)
                {
                    V3 at = _parts.Course.ToWorld(area, tyre.M, tyre.U);
                    float x = at.X - feet.X, z = at.Z - feet.Z;
                    float away = (float)Math.Sqrt(x * x + z * z);
                    if (away < nearest)
                    {
                        nearest = away;
                        side = SoundCaption.Across(at, feet, _parts.View.Yaw) / WholeSide;
                    }
                }
            }

            return nearest;
        }
    }
}
