using System;
using System.Globalization;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <content>On Fade Bridge: who is in Tavi's way, who falls and why, and whom he sees.</content>
    public sealed partial class CrewWatch
    {
        // Metres before the place on a card at which its mistake may begin.
        private const float BeginsBefore = 9.5f;
        private const float CutOffFor = 4f;

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is between the gate before the bridge and the arch behind it.</summary>
        public float LongestInStripOnBridge { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InStripOnBridgeAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest time from the bridge on in which one pair stayed inside one another.</summary>
        public float LongestInsideOnBridge { get; private set; }

        /// <summary>Gets who that pair was, where, and when it ended.</summary>
        public string InsideOnBridgeAt { get; private set; } = string.Empty;

        /// <summary>Gets the most co-players on the bridge itself within 30 m of Tavi at the same time.</summary>
        public int MostNearOnBridge { get; private set; }

        /// <summary>Gets the metre at which each co-player went over the edge because of its card; 0 for none.</summary>
        public float[] FellAtM { get; } = new float[Bodies];

        /// <summary>Gets whether that happened in Tavi's view.</summary>
        public bool[] SeenOnBridge { get; } = new bool[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which it happened.</summary>
        public float[] AheadOnBridge { get; } = new float[Bodies];

        /// <summary>Gets how many lost the ground to the fall or to a key that Tavi had touched. Only one whom he sees breaks a rule.</summary>
        public int TakenByFade { get; private set; }

        /// <summary>Gets how many of those he could see.</summary>
        public int TakenInSight { get; private set; }

        /// <summary>Gets how many lost it when his run was over already. Below the floor level of the zone the crew are slower than the fall as he is.</summary>
        public int TakenAfter { get; private set; }

        /// <summary>Gets the seconds in which one was right behind him on the bridge, within 7 m, and those of Tavi on it.</summary>
        public float AtHisHeels { get; private set; }

        /// <summary>Gets the seconds of Tavi on the stretches that fall.</summary>
        public float OnStretches { get; private set; }

        /// <summary>Gets the seconds in which one sat at the side of the island.</summary>
        public float Seated { get; private set; }

        /// <summary>Gets the seconds in which two before him made their mistake at the same time.</summary>
        public float TwoFailOnBridge { get; private set; }

        /// <summary>Gets the seconds of Tavi on each of the two stretches, with somebody in view, and with two.</summary>
        public float[,] OnStretch { get; } = new float[2, 3];

        // Out of the hut between two stretches that fall. Nobody can come after Tavi there, so that is the place where a new run begins.
        private bool IsOnRest(in CrewPlacement placement)
        {
            AreaId area = _game.Course.AreaAt(placement.At.Z);
            _game.Course.ToRoad(area, placement.At.X, placement.At.Z, out float m, out _);
            FadeData fade = placement.Reason == PlacementReason.LaterArrival ? _game.Course.Data(area).fade : null;
            return fade != null && fade.sections.Length > 1 && m >= fade.sections[0].to && m <= fade.sections[1].from;
        }

        // Whom a road that falls away cuts off from Tavi may begin its next run sooner, after 4 s: at the rest there once the fall has begun, and behind
        // the gate before it while nobody else is there. So may who waits up on the hill of the last zone, if Tavi cannot have it within 30 m before the
        // 10 s are over.
        private float AnewAfter(in RunnerState tavi, in CrewPlacement placement)
        {
            if (_zone + 1 == Road.ZoneCount && placement.Reason == PlacementReason.NextApron)
            {
                float way = placement.At.Z - tavi.Feet.Z - CrewSight.ViewTo;
                return Math.Min(NewRunAfter, Math.Max(CutOffFor, NewRunAfter - (way / SpeedLadder.TopSpeed(_game.Progress.level))));
            }

            FadeClock fade = _game.Fade;
            if (fade == null || (_zone != fade.Zone && _zone + 1 != fade.Zone))
            {
                return NewRunAfter;
            }

            if (IsOnRest(placement))
            {
                return fade.IsAwake(0) ? CutOffFor : NewRunAfter;
            }

            for (int id = 0; id < Bodies; id++)
            {
                if (id != placement.Id && _game.Crew.PlaceOf(id) == CrewPlace.Apron)
                {
                    return NewRunAfter;
                }
            }

            return _zone + 1 == fade.Zone && _game.Course.Data(Road.Zone(fade.Zone)).fade.sections[0].from <= 0f ? CutOffFor : NewRunAfter;
        }

        private void CheckBridge(in RunnerState tavi)
        {
            FadeClock fade = _game.Fade;
            if (fade == null || (tavi.Area != AreaId.Zone7 && !(tavi.Area == AreaId.Plaza6 && tavi.M >= _game.Course.Data(AreaId.Plaza6).go.lineM)))
            {
                return;
            }

            int section = tavi.Area == AreaId.Zone7 ? fade.SectionAt(tavi.M) : -1;
            bool runs = section >= 0 && (tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air);
            int near = 0, view = 0, fail = 0;
            bool heels = false;
            for (int id = 0; id < Bodies; id++)
            {
                CrewView crew = _game.Crew.Crew[id];
                if (_game.Crew.PlaceOf(id) == CrewPlace.Away)
                {
                    continue;
                }

                float ahead = crew.State.Feet.Z - tavi.Feet.Z;
                bool on = crew.State.Area == AreaId.Zone7 && fade.SectionAt(crew.State.M) >= 0 && crew.State.Mode == RunnerMode.Run;
                near += on && runs && Math.Abs(ahead) < RoundTavi ? 1 : 0;
                heels |= on && ahead < 0f && ahead > -7f;
                bool seen = crew.Drawn && OnTop(crew.State) && CrewSight.InView(tavi, _game.ViewYaw, crew.State);
                view += seen ? 1 : 0;
                fail += seen && crew.State.Area == AreaId.Zone7 && _game.Crew.StateOf(id) == CrewState.Slip ? 1 : 0;
                Seated += _game.Crew.StateOf(id) == CrewState.Sit ? GameLoop.Step : 0f;
                if (_inStrip[id] > LongestInStripOnBridge)
                {
                    LongestInStripOnBridge = _inStrip[id];
                    InStripOnBridgeAt = _game.Crew.Roster[id].name + " at " + Where(crew.State) + " " + _game.Crew.StateOf(id) + ", Tavi " + Where(tavi) + " after "
                        + _game.Time.ToString("F1", CultureInfo.InvariantCulture) + " s";
                }
            }

            MostNearOnBridge = Math.Max(MostNearOnBridge, near);
            if (near > 3)
            {
                Note("near", -1, near + " on the bridge within 30 m of Tavi at " + Where(tavi));
            }

            TwoFailOnBridge += fail > 1 ? GameLoop.Step : 0f;
            if (fail > 1)
            {
                Note("two-fail", -1, fail + " fall off the bridge before the eyes of Tavi at " + Where(tavi));
            }

            if (runs)
            {
                OnStretches += GameLoop.Step;
                AtHisHeels += heels ? GameLoop.Step : 0f;
                OnStretch[section, 0] += GameLoop.Step;
                OnStretch[section, 1] += view > 0 ? GameLoop.Step : 0f;
                OnStretch[section, 2] += view > 1 ? GameLoop.Step : 0f;
            }
        }

        // Off the bridge. Over the edge or into a hole only by a card, and only before Tavi. Never may the fall take the ground from one whom he sees.
        private void CheckFallOnBridge(int id, in RunnerState state)
        {
            CrewPart part = _game.Crew.BrainOf(id).Part;
            RunnerState tavi = _game.Tavi.State;
            bool seen = _game.Crew.Crew[id].Drawn && CrewSight.CouldSee(tavi, _game.ViewYaw, state.Feet.X, state.Feet.Z);
            bool card = _game.Crew.StateOf(id) == CrewState.Slip && (part.Slip == Slip.TurnRound || part.Slip == Slip.Wide);
            string where = "from " + Where(state) + " with card " + part.Slip + " " + part.SlipAt + " as " + part.Role + ", Tavi " + Where(tavi) + " " + tavi.Mode;
            if (!card && tavi.Mode == RunnerMode.KnockedOut)
            {
                TakenAfter++;
                return;
            }

            if (!card)
            {
                TakenByFade++;
                TakenInSight += seen ? 1 : 0;
                if (seen)
                {
                    Note("fade", id, "lost the ground " + where);
                }

                return;
            }

            FellAtM[id] = state.M;
            AheadOnBridge[id] = state.Feet.Z - tavi.Feet.Z;
            SeenOnBridge[id] = _game.Crew.Crew[id].Drawn && CrewSight.InView(tavi, _game.ViewYaw, state);
            if (part.Zone != 7 || state.M < part.SlipAt - BeginsBefore)
            {
                Note("fall", id, "fell off the bridge too early " + where);
            }
        }

        private void NoteInsideOnBridge(int pair, string where)
        {
            if (_inside[pair] > LongestInsideOnBridge)
            {
                LongestInsideOnBridge = _inside[pair];
                InsideOnBridgeAt = where + " at " + _game.Time.ToString("F2", CultureInfo.InvariantCulture) + " s";
            }
        }
    }
}
