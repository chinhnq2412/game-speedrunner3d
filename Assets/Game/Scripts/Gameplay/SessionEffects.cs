using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// What feet and events do to keys, snow and sound: the key under the foot that is seen goes down, snow jumps out of its seams,
    /// and a stomp sends a wave through the floor. It reads the rules and changes nothing in them.
    /// </summary>
    public sealed class SessionEffects
    {
        private const float StompReach = 8f, StompSpeed = 16f, StompDepth = 0.04f;
        private const float LevelReach = 7f, LevelSpeed = 14f, LevelDepth = 0.03f;
        private const float LandReach = 2.2f, LandSpeed = 10f, LandDepth = 0.03f;
        private const float Rising = 1f;
        private const float QuietStep = 0.35f, QuietLanding = 0.5f;

        private readonly SessionParts _parts;
        private readonly RunnerMotion _tavi;
        private readonly RunnerMode[] _modes = new RunnerMode[CrewRoster.Count];
        private readonly bool[] _flies = new bool[CrewRoster.Count];
        private float _spray;
        private bool _marked;
        private bool _locked;

        /// <summary>Connects the feet of Tavi and of the eight co-players.</summary>
        /// <param name="parts">The session's parts.</param>
        /// <param name="tavi">Tavi's motor.</param>
        public SessionEffects(SessionParts parts, RunnerMotion tavi)
        {
            _parts = parts ?? throw new ArgumentNullException(nameof(parts));
            _tavi = tavi ?? throw new ArgumentNullException(nameof(tavi));
            tavi.TookOff += TaviJumped;
            tavi.Landed += TaviLanded;
            for (int i = 0; i < CrewRoster.Count; i++)
            {
                int id = i;
                RunnerMotion motion = parts.Crew.MotionOf(id);
                motion.Stepped += () => CrewStepped(id);
                motion.TookOff += () => CrewBurst(id, SnowBurst.TakeOff);
                motion.Landed += full => CrewLanded(id, full);
            }
        }

        /// <summary>Gets the steps Tavi has made since the start.</summary>
        public long Steps { get; private set; }

        /// <summary>Gets the key under Tavi's last footfall, -1 before the first one after a cut.</summary>
        public int LastKey { get; private set; } = -1;

        /// <summary>Gets the world point of Tavi's last footfall.</summary>
        public V3 LastFoot { get; private set; }

        /// <summary>Shows a step of Tavi. The session calls it, because a step gives sparks as well.</summary>
        public void TaviStepped()
        {
            RunnerState state = _tavi.State;
            float speed = RunnerTrack.SpeedOf(state);
            float stride = state.Mode == RunnerMode.Ring ? SpeedLadder.TopSpeed(_tavi.Level) : speed;
            Vector2 sole = _parts.TaviView.Body.SoleAt(stride, Steps % 2 == 0);
            LastKey = Tread(state, sole, speed, RunnerRank.Tavi, out V3 foot);
            LastFoot = foot;
            Steps++;
            _parts.Sounds.Play(SoundBoard.Step, QuietStep);
            _parts.Sounds.Play(SoundBoard.SnowStep, QuietStep);
        }

        /// <summary>Sends the wave of a level-up from Tavi's feet.</summary>
        public void LevelUp()
        {
            _parts.Floor.Wave(_tavi.State.Feet, LevelReach, LevelSpeed, LevelDepth);
            _parts.Sounds.Play(SoundBoard.Level);
        }

        /// <summary>Shows what the rules and the dangers did in a step, and moves the keys.</summary>
        /// <param name="rules">The rules after the step.</param>
        /// <param name="danger">The dangers of the step.</param>
        /// <param name="stomped">A boot landed in this step.</param>
        /// <param name="shakes">The settings allow a shake.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Step(RunRules rules, in DangerView danger, bool stomped, bool shakes, float dt)
        {
            Follow(rules);
            Warn(danger);
            if (stomped)
            {
                Stomp(danger.Boot, shakes);
            }

            for (int id = 0; id < CrewRoster.Count; id++)
            {
                FollowCrew(id);
            }

            Spray(dt);
            for (AreaId plaza = AreaId.Plaza1; plaza <= AreaId.Plaza3; plaza += 2)
            {
                // The pad stays down under the result of a bank, and comes up again when the hall opens.
                bool here = (int)plaza == 2 * rules.ClearedZone;
                _parts.Floor.SetDwell(plaza, here ? rules.Dwell01 : 0f);
            }

            _parts.Floor.Tick(dt);
        }

        /// <summary>
        /// Forgets the last key and the co-players' last modes, after everybody was put somewhere. Tavi begins every run with the same foot,
        /// so equal runs press equal keys.
        /// </summary>
        public void Cut()
        {
            LastKey = -1;
            Steps += Steps % 2;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                _modes[id] = _parts.Crew.Crew[id].State.Mode;
                _flies[id] = false;
            }

            _marked = false;
            _locked = false;
        }

        // The fall and the arrival use the same words for snow; where Tavi is tells them apart.
        private void Follow(RunRules rules)
        {
            RunnerState state = _tavi.State;
            TimelineEvents now = rules.TimelineEvents;
            bool hall = state.Area == AreaId.Hall;
            V3 at = hall ? rules.Arrival.Drift : state.Feet;
            if ((now & TimelineEvents.Poof) != 0)
            {
                _parts.Snow.Burst(hall ? SnowBurst.ArrivalDrop : SnowBurst.Poof, at, state.Velocity);
                _parts.Sounds.Play(hall ? SoundBoard.Arrive : SoundBoard.SnowFall);
            }

            if ((now & TimelineEvents.Burst) != 0)
            {
                _parts.Snow.Burst(hall ? SnowBurst.ArrivalHop : SnowBurst.PoofOut, at, state.Velocity);
                _parts.Sounds.Play(SoundBoard.SnowFall);
            }

            if ((now & TimelineEvents.Lands) != 0)
            {
                TaviLanded(!hall);
            }

            // The boot throws him up like the powder does, and he comes down in the snow just before the panel.
            if ((now & TimelineEvents.Tumble) != 0)
            {
                _parts.Snow.Burst(SnowBurst.Poof, state.Feet, state.Velocity);
            }

            if (rules.KnockOut.Active && (now & TimelineEvents.PanelDue) != 0)
            {
                _parts.Snow.Burst(SnowBurst.Land, state.Feet, default);
            }

            if ((rules.Events & RunEvents.Banked) != 0)
            {
                AreaData plaza = _parts.Course.Data(AreaId.Plaza1);
                _parts.Snow.Burst(SnowBurst.Bank, _parts.Course.ToWorld(state.Area, plaza.bank.m, plaza.bank.u), default);
                _parts.Sounds.Play(SoundBoard.Bank);
            }

            if ((rules.Events & RunEvents.KnockedOut) != 0)
            {
                _parts.Sounds.Play(SoundBoard.KnockOut);
            }

            if ((rules.Events & RunEvents.WentOn) != 0)
            {
                _parts.Sounds.Play(SoundBoard.Go);
            }
        }

        private void Warn(in DangerView danger)
        {
            _parts.Floor.SetMarks(danger.Marks);
            _parts.Snow.SetMarks(danger.Marks);
            bool marked = danger.Marks.Count > 0;
            if (marked && !_marked)
            {
                _parts.Sounds.Play(SoundBoard.KlonkKey);
            }

            if (danger.RingLocked && !_locked)
            {
                _parts.Sounds.Play(SoundBoard.KlonkLift);
            }

            _marked = marked;
            _locked = danger.RingLocked;
        }

        private void Stomp(V3 boot, bool shakes)
        {
            _parts.Snow.Burst(SnowBurst.Stomp, boot, default);
            _parts.Floor.Wave(boot, StompReach, StompSpeed, StompDepth);
            _parts.Sounds.Play(SoundBoard.KlonkStomp);
            if (shakes)
            {
                V3 feet = _tavi.State.Feet;
                _parts.View.Shake(new Vector2(boot.X - feet.X, boot.Z - feet.Z).magnitude);
            }
        }

        private void TaviJumped()
        {
            RunnerState state = _tavi.State;
            _parts.Snow.Burst(SnowBurst.TakeOff, state.Feet, state.Velocity);
            _parts.Sounds.Play(SoundBoard.Jump);
        }

        private void TaviLanded(bool full)
        {
            RunnerState state = _tavi.State;
            Land(state, full, RunnerRank.Tavi);
            if (full)
            {
                _parts.Floor.Wave(state.Feet, LandReach, LandSpeed, LandDepth);
            }

            _parts.Sounds.Play(SoundBoard.Land, full ? 1f : QuietLanding);
            _parts.Sounds.Play(SoundBoard.SnowLand, full ? 1f : QuietLanding);
        }

        private void CrewStepped(int id)
        {
            CrewView view = _parts.Crew.Crew[id];
            if (!view.Drawn)
            {
                return;
            }

            // The director has counted this step already.
            RunnerState state = _parts.Crew.MotionOf(id).State;
            float speed = RunnerTrack.SpeedOf(state);
            float stride = state.Mode == RunnerMode.Ring ? SpeedLadder.TopSpeed(_parts.Crew.LevelOf(id)) : speed;
            Vector2 sole = _parts.CrewView.BodyOf(id).SoleAt(stride, _parts.Crew.StepsOf(id) % 2 == 1);
            Tread(state, sole, speed, view.Rank, out _);
        }

        private void CrewLanded(int id, bool full)
        {
            CrewView view = _parts.Crew.Crew[id];
            if (view.Drawn)
            {
                Land(_parts.Crew.MotionOf(id).State, full, view.Rank);
            }
        }

        private void CrewBurst(int id, SnowBurst kind)
        {
            CrewView view = _parts.Crew.Crew[id];
            if (view.Drawn)
            {
                RunnerState state = _parts.Crew.MotionOf(id).State;
                _parts.Snow.Burst(kind, state.Feet, state.Velocity, view.Rank);
            }
        }

        // A co-player has no events for its fall into the powder and out of it; its mode tells them.
        private void FollowCrew(int id)
        {
            RunnerState state = _parts.Crew.Crew[id].State;
            RunnerMode before = _modes[id];
            bool scripted = state.Mode == RunnerMode.Scripted;
            bool flies = scripted && (_flies[id] || state.Velocity.Y > Rising);
            if (scripted && before == RunnerMode.Fallen)
            {
                CrewBurst(id, SnowBurst.Poof);
            }
            else if (flies && !_flies[id])
            {
                CrewBurst(id, SnowBurst.PoofOut);
            }
            else if (before == RunnerMode.Scripted && state.Mode == RunnerMode.Run)
            {
                CrewLanded(id, false);
            }
            else if (state.Mode == RunnerMode.KnockedOut && before != RunnerMode.KnockedOut)
            {
                CrewBurst(id, SnowBurst.Tumble);
            }

            _flies[id] = flies;
            _modes[id] = state.Mode;
        }

        private void Spray(float dt)
        {
            _spray += dt;
            if (_spray < _parts.Snow.Every(SnowSpray.SpinRing))
            {
                return;
            }

            _spray = 0f;
            if (_tavi.RingTime > RunnerMotion.RingUnfold)
            {
                Spray(_tavi);
            }

            for (int id = 0; id < CrewRoster.Count; id++)
            {
                RunnerMotion motion = _parts.Crew.MotionOf(id);
                if (motion.RingTime > RunnerMotion.RingUnfold && _parts.Crew.Crew[id].Drawn)
                {
                    Spray(motion);
                }
            }
        }

        // The runner stands still in its ring; the snow leaves as from a runner at full speed.
        private void Spray(RunnerMotion runner)
        {
            RunnerState state = runner.State;
            float turn = state.Yaw * Mathf.Deg2Rad;
            float speed = SpeedLadder.TopSpeed(runner.Level);
            _parts.Snow.Spray(SnowSpray.SpinRing, state.Feet, new V3(Mathf.Sin(turn) * speed, 0f, Mathf.Cos(turn) * speed));
        }

        private int Tread(in RunnerState state, Vector2 sole, float speed, RunnerRank rank, out V3 foot)
        {
            float turn = state.Yaw * Mathf.Deg2Rad;
            float x = state.Feet.X + sole.x * Mathf.Cos(turn) + sole.y * Mathf.Sin(turn);
            float z = state.Feet.Z - sole.x * Mathf.Sin(turn) + sole.y * Mathf.Cos(turn);
            foot = new V3(x, _parts.Course.TryGround(x, z, out GroundHit ground) ? ground.Y : state.Feet.Y, z);
            int key = _parts.Floor.FindKey(state.Area, x, z);
            if (key >= 0)
            {
                _parts.Floor.Press(key);
            }

            _parts.Snow.Step(foot, speed, state.Yaw, rank);
            return key;
        }

        private void Land(in RunnerState state, bool full, RunnerRank rank)
        {
            int key = _parts.Floor.FindKey(state.Area, state.Feet.X, state.Feet.Z);
            if (key >= 0)
            {
                _parts.Floor.Press(key);
            }

            _parts.Snow.Burst(full ? SnowBurst.Land : SnowBurst.LandShort, state.Feet, state.Velocity, rank);
        }
    }
}
