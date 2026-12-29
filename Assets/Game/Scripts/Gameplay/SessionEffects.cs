using System;
using System.Collections.Generic;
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
        /// <summary>
        /// More numbers of <see cref="HudModel.Caption"/>, behind those of <see cref="SoundCaption"/>: the roller of a belt, a lost bar of the
        /// battery, the finish, a beacon that lights up, Klonk's snowball. The first three sound in the moment in which the HUD goes.
        /// </summary>
        public const int RollerCaption = 8, BarCaption = 9, FinishCaption = 10, BeaconCaption = 11, BallCaption = 12;

        /// <summary>Seconds that the roller, a lost bar, the finish and a beacon sound. They are the lengths of the files.</summary>
        public const float RollerSounds = 0.5f, BarSounds = 0.7f, FinishSounds = 3.4f, BeaconSounds = 1.2f;

        private const float StompReach = 8f, StompSpeed = 16f, StompDepth = 0.04f;
        private const float LevelReach = 7f, LevelSpeed = 14f, LevelDepth = 0.03f;
        private const float LandReach = 2.2f, LandSpeed = 10f, LandDepth = 0.03f;
        private const float Rising = 1f;
        private const int NoRow = -1;
        private const float QuietStep = 0.35f, QuietLanding = 0.5f;

        // SURFACE_AND_CREW.md 4.8: 12 dB below Tavi's own snow, only that near, at most two at once. They call out at most every 10 s.
        private const float CrewStep = 0.25f * QuietStep, CrewHeardWithin = 12f, CrewStepSounds = 0.09f, CallAgain = 10f, QuietCall = 0.6f;

        // Levels that follow each other within a second are one event, UI_DESIGN.md section 7.
        private const float ChimeAgain = 1f;

        // Metres from Tavi along the hill: so near a tyre throws snow, and so near it is heard for the first time.
        private const float TyreSnowWithin = 30f, TyreSnowBeside = 0.1f, TyreSnowBehind = 1.6f, TyreHeardFrom = 20f;

        private readonly SessionParts _parts;
        private readonly RunnerMotion _tavi;
        private readonly RunnerMode[] _modes = new RunnerMode[CrewRoster.Count];
        private readonly bool[] _flies = new bool[CrewRoster.Count];
        private readonly int[] _emotes = new int[CrewRoster.Count];
        private readonly float[] _crewVoices = new float[2];
        private float _callIn;
        private float _chimeIn;
        private float _spray;
        private float _tyreSpray;
        private int _heardRow = NoRow;
        private TyreClock _heardOn;
        private float _ballSpray;
        private bool _ballFlew;
        private V3 _ballAt;
        private bool _marked;
        private bool _locked;
        private int _hops;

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

            // Beside the decks from zone 4 on a co-player is gone in the cloud, as Tavi is.
            parts.Crew.GoneInCloud += (id, feet) => CrewBurst(id, SnowBurst.Poof);
            if (parts.CrewView.Guests != null)
            {
                parts.CrewView.Guests.Trod += GuestTrod;
            }
        }

        /// <summary>Gets the steps Tavi has made since the start.</summary>
        public long Steps { get; private set; }

        /// <summary>Gets the picture of the warning sound that plays now, for the interface.</summary>
        public SoundCaption Caption { get; } = new SoundCaption();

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
            ProgressData progress = _parts.Progress.Current;
            _parts.Sounds.TaviStep(QuietStep, (float)(progress.sparks / SparkTable.Cost(progress.level)));
        }

        /// <summary>Sends the wave of a level-up from Tavi's feet.</summary>
        public void LevelUp()
        {
            _parts.Floor.Wave(_tavi.State.Feet, LevelReach, LevelSpeed, LevelDepth);
            if (_chimeIn <= 0f)
            {
                _chimeIn = ChimeAgain;
                _parts.Sounds.Play(SoundBoard.Level);
            }

            _parts.Haptics.Play(HapticPulse.Light);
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
            Caption.Tick(dt);
            for (int i = 0; i < _crewVoices.Length; i++)
            {
                _crewVoices[i] -= dt;
            }

            _callIn -= dt;
            _chimeIn -= dt;
            Warn(danger);
            WarnOfZones();
            Picture(rules);
            if (stomped)
            {
                Stomp(danger.Boot, shakes);
            }

            for (int id = 0; id < CrewRoster.Count; id++)
            {
                FollowCrew(id);
            }

            // He hops at the finish, and every hop ends on his key.
            int hops = rules.Finished ? FinishWalk.Landings(rules.SincePrize, rules.StillReturn) : 0;
            if (hops > _hops)
            {
                Land(_tavi.State, true, RunnerRank.Tavi);
            }

            _hops = hops;
            Spray(dt);
            Roll(dt);
            FollowBall(dt);
            for (int zone = 1; zone <= _parts.Course.LastZone; zone++)
            {
                // The pad stays down under the result of a bank, and comes up again when the hall opens.
                if (_parts.Course.Data(Road.Behind(zone))?.bank != null)
                {
                    _parts.Floor.SetDwell(Road.Behind(zone), zone == rules.ClearedZone ? rules.Dwell01 : 0f);
                }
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
            _heardRow = NoRow;
            _ballFlew = false;
            Caption.Silence();
        }

        // The fall and the arrival use the same words for snow; where Tavi is tells them apart. Only zone 1 has powder to fall into. He
        // arrives in the hall, and with the Safety bar at the start of a zone behind it. Beside the decks from zone 4 on only a cloud is
        // below: it closes over him, and that is all there is to hear of this knock-out, unless a bolster has swept him off.
        private void Follow(RunRules rules)
        {
            RunnerState state = _tavi.State;
            TimelineEvents now = rules.TimelineEvents;
            bool fell = rules.KnockOut.Active && rules.KnockOut.Falling;
            bool arrives = state.Area != AreaId.Zone1 && !fell;
            V3 at = arrives ? rules.Arrival.Drift : state.Feet;
            if ((now & TimelineEvents.Poof) != 0)
            {
                _parts.Snow.Burst(arrives ? SnowBurst.ArrivalDrop : SnowBurst.Poof, at, state.Velocity);
                _parts.Sounds.Play(arrives ? SoundBoard.Arrive : SoundBoard.SnowFall);

                // Whom a bolster has swept off had his pulse at the hit.
                if (arrives || (fell && !rules.KnockOut.Swept))
                {
                    _parts.Haptics.Play(fell ? HapticPulse.Heavy : HapticPulse.Light);
                }
            }

            if ((now & TimelineEvents.Burst) != 0)
            {
                // Without a sound: he has been heard dropping in, and is heard landing in a moment.
                _parts.Snow.Burst(arrives ? SnowBurst.ArrivalHop : SnowBurst.PoofOut, at, state.Velocity);
            }

            // With Less motion or Calm camera he stands there at once, without drift, hop and landing.
            if (arrives && (now & (TimelineEvents.ControlBack | TimelineEvents.Lands)) == TimelineEvents.ControlBack)
            {
                _parts.Sounds.Play(SoundBoard.Arrive);
            }

            if ((now & TimelineEvents.Lands) != 0)
            {
                TaviLanded(!arrives);
            }

            // The boot throws him up like the powder does, and he comes down in the snow just before the panel.
            if ((now & TimelineEvents.Tumble) != 0)
            {
                _parts.Snow.Burst(SnowBurst.Poof, state.Feet, state.Velocity);
            }

            if (rules.KnockOut.Active && !fell && (now & TimelineEvents.PanelDue) != 0)
            {
                _parts.Snow.Burst(SnowBurst.Land, state.Feet, default);
            }

            if ((rules.Events & RunEvents.Banked) != 0)
            {
                AreaData plaza = _parts.Course.Data(AreaId.Plaza1);
                _parts.Snow.Burst(SnowBurst.Bank, _parts.Course.ToWorld(state.Area, plaza.bank.m, plaza.bank.u), default);
                _parts.Sounds.Play(SoundBoard.Bank);
                _parts.Haptics.Play(HapticPulse.Double);
            }

            if ((rules.Events & RunEvents.KnockedOut) != 0 && (!fell || rules.KnockOut.Swept))
            {
                if (rules.Cause == HitCause.Roller)
                {
                    _parts.Sounds.Play(SoundBoard.BeltRoller);
                }

                _parts.Sounds.Play(SoundBoard.KnockOut);
                _parts.Haptics.Play(HapticPulse.Heavy);
            }

            if ((rules.Events & RunEvents.WentOn) != 0)
            {
                _parts.Sounds.Play(SoundBoard.Go);
            }

            if ((rules.Events & RunEvents.BeaconLit) != 0)
            {
                _parts.Sounds.Play(SoundBoard.Beacon);
                _parts.Haptics.Play(HapticPulse.Medium);
            }

            // With the last bar the run is over, and the hit alone is heard.
            if ((rules.Events & (RunEvents.BarLost | RunEvents.RunEnded)) == RunEvents.BarLost)
            {
                _parts.Sounds.Play(SoundBoard.BarLost);
            }

            // The line at the end of the road is an arch too, but it has a sound of its own.
            if ((rules.Events & RunEvents.Finished) != 0)
            {
                _parts.Sounds.Play(SoundBoard.Finish);
                _parts.Haptics.Play(HapticPulse.Double);
            }
            else if ((rules.Events & RunEvents.ArchCrossed) != 0)
            {
                _parts.Sounds.Play(SoundBoard.ZoneCleared);
                _parts.Haptics.Play(HapticPulse.Medium);
            }
        }

        // The pictures of the sounds that Follow has played. They come after those of the dangers: a snowball bursts in the very step in which it
        // takes a bar. A roller that takes one is the rarer sound, and the bar is seen to fall when the HUD is back.
        private void Picture(RunRules rules)
        {
            RunEvents events = rules.Events;
            if ((events & RunEvents.Finished) != 0)
            {
                Picture(FinishCaption, _tavi.State.Feet, FinishSounds);
            }
            else if ((events & RunEvents.KnockedOut) != 0 && rules.Cause == HitCause.Roller)
            {
                Picture(RollerCaption, rules.DangerPoint, RollerSounds);
            }
            else if ((events & (RunEvents.BarLost | RunEvents.RunEnded)) == RunEvents.BarLost)
            {
                Picture(BarCaption, _tavi.State.Feet, BarSounds);
            }
            else if ((events & RunEvents.BeaconLit) != 0)
            {
                Picture(BeaconCaption, _tavi.State.Feet, BeaconSounds);
            }
        }

        private void Picture(int kind, V3 at, float seconds)
        {
            Caption.Hear(kind, at, _tavi.State.Feet, _parts.View.Yaw, seconds);
        }

        private void Warn(in DangerView danger)
        {
            _parts.Floor.SetMarks(danger.Marks);
            _parts.Snow.SetMarks(danger.Marks);
            bool marked = KlonkClock.TryRing(danger, out MarkArea ring);
            float pace = _parts.Klonk.Pace;

            // In his practice hops the ring stands still from the start: then the boot alone is heard.
            if (marked && !_marked && !danger.RingLocked)
            {
                Tell(SoundBoard.KlonkKey, SoundCaption.Boot, _parts.Course.ToWorld(ring.Area, ring.M, ring.U), SoundCaption.KeySounds, pace);
            }

            if (danger.RingLocked && !_locked)
            {
                _parts.Haptics.Play(HapticPulse.Medium);
                Tell(SoundBoard.KlonkLift, SoundCaption.Boot, _parts.Course.ToWorld(ring.Area, ring.M, ring.U), SoundCaption.LiftSounds, pace);
            }

            _marked = marked;
            _locked = danger.RingLocked;
        }

        private void WarnOfZones()
        {
            foreach (ZoneView zone in _parts.ZoneViews)
            {
                if (!zone.TryCue(_tavi.State, out ZoneCue cue))
                {
                    continue;
                }

                Tell(cue.Sound, cue.Caption, cue.At, cue.Seconds, cue.Pace, 1f - cue.Softer);
                if (cue.Lands)
                {
                    _parts.Snow.Burst(SnowBurst.Stomp, cue.At, default);
                    _parts.Floor.Wave(cue.At, StompReach, StompSpeed, StompDepth);
                }

                if (cue.Pulse.HasValue)
                {
                    _parts.Haptics.Play(cue.Pulse.Value);
                }
            }
        }

        // A warning and its picture. A calmer danger takes longer, and so does its sound: the boot lands when it ends.
        private void Tell(string cue, int kind, V3 at, float seconds, float pace, float volume = 1f)
        {
            _parts.Sounds.Play(cue, volume, pace);
            Caption.Hear(kind, at, _tavi.State.Feet, _parts.View.Yaw, seconds / pace);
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
                _parts.Haptics.Play(HapticPulse.Light);
            }

            _parts.Sounds.Play(SoundBoard.Land, full ? 1f : QuietLanding);
            _parts.Sounds.Play(SoundBoard.SnowLand, full ? 1f : QuietLanding);
        }

        // From the finish on the picture has some of them elsewhere than the director.
        private bool IsSeen(int id)
        {
            FinishGuests guests = _parts.CrewView.Guests;
            return _parts.Crew.Crew[id].Drawn && !(guests != null && guests.Leads(id));
        }

        // Round Tavi at the finish, where they run up and hop. Now and then they call out.
        private void GuestTrod(int id, RunnerState state, bool hop)
        {
            if (!hop)
            {
                Tread(state, Vector2.zero, RunnerTrack.SpeedOf(state), RunnerRank.CrewNear, out _);
                return;
            }

            Land(state, true, RunnerRank.CrewNear);
            if (_callIn <= 0f)
            {
                _callIn = CallAgain;
                _parts.Sounds.CrewCall(1f);
            }
        }

        private void CrewStepped(int id)
        {
            CrewView view = _parts.Crew.Crew[id];
            if (!IsSeen(id))
            {
                return;
            }

            // The director has counted this step already.
            RunnerState state = _parts.Crew.MotionOf(id).State;
            float speed = RunnerTrack.SpeedOf(state);
            float stride = state.Mode == RunnerMode.Ring ? SpeedLadder.TopSpeed(_parts.Crew.LevelOf(id)) : speed;
            Vector2 sole = _parts.CrewView.BodyOf(id).SoleAt(stride, _parts.Crew.StepsOf(id) % 2 == 1);
            Tread(state, sole, speed, view.Rank, out _);
            int voice = _crewVoices[0] <= 0f ? 0 : 1;
            if (_crewVoices[voice] <= 0f && IsHeard(state))
            {
                _crewVoices[voice] = CrewStepSounds;
                _parts.Sounds.CrewStep(CrewStep);
            }
        }

        // Nothing of the co-players may cover a warning.
        private bool IsHeard(in RunnerState runner)
        {
            V3 feet = _tavi.State.Feet;
            return Caption.Kind == SoundCaption.None && new Vector2(runner.Feet.X - feet.X, runner.Feet.Z - feet.Z).magnitude <= CrewHeardWithin;
        }

        private void CrewLanded(int id, bool full)
        {
            CrewView view = _parts.Crew.Crew[id];
            if (IsSeen(id))
            {
                Land(_parts.Crew.MotionOf(id).State, full, view.Rank);
            }
        }

        private void CrewBurst(int id, SnowBurst kind)
        {
            CrewView view = _parts.Crew.Crew[id];
            if (IsSeen(id))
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
            else if (state.Mode == RunnerMode.KnockedOut && before != RunnerMode.KnockedOut && before != RunnerMode.Fallen)
            {
                // Who has fallen beside the deck throws no snow before the cloud.
                CrewBurst(id, SnowBurst.Tumble);
            }

            int emote = _parts.Crew.Crew[id].Emote;
            bool calls = emote == CrewEmote.Cheer || emote == CrewEmote.Wave;
            if (calls && _emotes[id] != emote && _callIn <= 0f && IsSeen(id) && IsHeard(state))
            {
                _callIn = CallAgain;
                _parts.Sounds.CrewCall(emote == CrewEmote.Cheer ? 1f : QuietCall);
            }

            _emotes[id] = emote;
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

        // Snow behind each tyre near Tavi, and one cue when a row comes down to him. After a hit the tyres stand and throw nothing.
        private void Roll(float dt)
        {
            RunnerState tavi = _tavi.State;
            TyreClock clock = _parts.TyresAt(tavi.Area);
            if (clock != _heardOn)
            {
                // The rows of the ramp in zone 9 count from the start again.
                _heardOn = clock;
                _heardRow = NoRow;
            }

            bool rolls = clock != null && clock.Started && tavi.Mode != RunnerMode.KnockedOut && tavi.Mode != RunnerMode.Scripted;
            _tyreSpray = rolls ? _tyreSpray + dt : 0f;
            if (!rolls)
            {
                return;
            }

            bool puffs = _tyreSpray >= _parts.Snow.Every(SnowSpray.Tyre);
            _tyreSpray = puffs ? 0f : _tyreSpray;
            IReadOnlyList<TyreBody> tyres = clock.Bodies;
            for (int i = 0; i < tyres.Count; i++)
            {
                TyreBody tyre = tyres[i];
                float ahead = tyre.M - tavi.M;
                if (tyre.Stage != TyreStage.Rolling || Math.Abs(ahead) > TyreSnowWithin)
                {
                    continue;
                }

                if (ahead > 0f && ahead < TyreHeardFrom && tyre.Row > _heardRow)
                {
                    _heardRow = tyre.Row;
                    TyreBody near = tyres[SoundCaption.NearestOf(tyres, tyre.Row, tavi.U)];
                    Tell(SoundBoard.TyreRoll, SoundCaption.Tyre, _parts.Course.ToWorld(tavi.Area, near.M, near.U), SoundCaption.TyreSounds, clock.Pace);
                    _parts.Haptics.Play(HapticPulse.Light);
                }

                // On a roof it touches no snow. Elsewhere a low line of it flies up along both sides, behind the end of the band: snow at a
                // warning is thin and would not be seen.
                if (puffs && tyre.Lift <= 0f)
                {
                    TyreData data = _parts.Course.Data(tavi.Area).tyres;
                    float aside = 0.5f * data.width + TyreSnowBeside;
                    V3 middle = _parts.Course.ToWorld(tavi.Area, tyre.M, tyre.U);
                    V3 below = _parts.Course.ToWorld(tavi.Area, tyre.M - 1f, tyre.U);
                    float speed = data.speed * clock.Pace;
                    var velocity = new V3(0f, (below.Y - middle.Y) * speed, (below.Z - middle.Z) * speed);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        _parts.Snow.Spray(SnowSpray.Tyre, _parts.Course.ToWorld(tavi.Area, tyre.M + TyreSnowBehind, tyre.U + side * aside), velocity);
                    }
                }
            }
        }

        // Klonk's snowball leaves powder on its way, bursts on the road and sends a wave through the keys. What of it is heard comes from
        // his view, as every warning of a zone does.
        private void FollowBall(float dt)
        {
            ChaseClock chase = null;
            foreach (DangerClock danger in _parts.Dangers)
            {
                chase = danger as ChaseClock ?? chase;
            }

            if (chase == null)
            {
                return;
            }

            Snowball ball = chase.Ball;
            if (_ballFlew && !ball.Flies && chase.LandedNow)
            {
                _parts.Snow.Shatter(ball.To);
                _parts.Floor.Wave(ball.To, StompReach, StompSpeed, StompDepth);
            }

            _ballSpray = ball.Flies ? _ballSpray + dt : 0f;
            if (_ballFlew && ball.Flies && _ballSpray >= _parts.Snow.Every(SnowSpray.Ball))
            {
                _ballSpray = 0f;
                _parts.Snow.Spray(SnowSpray.Ball, ball.At, new V3((ball.At.X - _ballAt.X) / dt, (ball.At.Y - _ballAt.Y) / dt, (ball.At.Z - _ballAt.Z) / dt));
            }

            _ballFlew = ball.Flies;
            _ballAt = ball.At;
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
