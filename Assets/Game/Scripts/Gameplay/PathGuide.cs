using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The typed path on the floor: from Tavi's feet to his training bay, to Gate 1, or to the first Bank pad (LEVEL_DESIGN.md section 6).
    /// It asks <see cref="GuideRule"/> when and where to, and lets <see cref="PathLight"/> light the keys. It reads Tavi and his input only;
    /// nothing of the co-players reaches it, and it changes nothing in the rules.
    /// </summary>
    public sealed class PathGuide
    {
        // Slower than this Tavi stands.
        private const float Still = 0.1f;

        private readonly SessionParts _parts;
        private readonly RunRules _rules;
        private readonly GuideRule _rule = new GuideRule();
        private AreaId _area;

        /// <summary>Prepares the path. The floor has to be loaded.</summary>
        /// <param name="parts">The session's parts.</param>
        /// <param name="rules">The rules.</param>
        public PathGuide(SessionParts parts, RunRules rules)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _rules = rules ?? throw new ArgumentNullException(nameof(rules));
            Path = new PathLight(parts.Floor);
        }

        /// <summary>Gets the keys that are lit now. For tests and captures.</summary>
        public PathLight Path { get; }

        /// <summary>Gets where the path leads now, None while it does not show.</summary>
        public GuideTarget Target { get; private set; }

        /// <summary>
        /// Moves the light on by one picture. Call it before the floor is presented, in a pause too: the path goes out when a panel opens.
        /// </summary>
        /// <param name="tavi">Tavi after the last step.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Present(in RunnerState tavi, float dt)
        {
            ProgressData save = _parts.Progress.Current;
            float speedX = tavi.Velocity.X, speedZ = tavi.Velocity.Z;
            bool moves = tavi.Mode == RunnerMode.Air || (speedX * speedX) + (speedZ * speedZ) > Still * Still;
            var now = new GuideInput
            {
                Phase = _rules.Phase,
                OnPlaza = HudPresenter.OnPlatform(_parts.Course, tavi),
                Visits = save.hallVisits,
                Hint = SpeedLadder.Hint(save.level, _rules.NextZone),
                Banked = save.firstBank,
                RingOn = tavi.Mode == RunnerMode.Ring,
                Active = moves || _parts.Input.Move != Vector2.zero || _parts.Input.JumpHeld || _parts.Devices.ViewTurns,
                Moves = moves
            };
            GuideTarget target = GuideRule.TargetOf(now);
            PathEnd end = target == GuideTarget.BankPad ? PathEnd.Pad : target == GuideTarget.StartGate ? PathEnd.Gate : PathEnd.Bay;
            now.Arrived = target != GuideTarget.None && Path.IsAt(end, tavi);
            bool shows = _rule.Tick(now, dt);
            Target = shows ? target : GuideTarget.None;

            // Another area is a zone, or another place after a cut: nothing may shine on there.
            if (tavi.Area != _area)
            {
                _area = tavi.Area;
                Path.Cut();
            }

            Path.Tick(shows, end, tavi, save.lessMotion, dt);
        }
    }
}
