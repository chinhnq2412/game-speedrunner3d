using System;
using System.Globalization;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <content>Under the bolsters: who is in Tavi's way, who is swept off and why, and whom he sees.</content>
    public sealed partial class CrewWatch
    {
        // Seconds after which somebody stands in one place.
        private const float StandsAfter = 0.3f;

        // Metres per second over the edge with a bolster: 26.0 were measured in 1,000 runs.
        private const float SweptSpeed = 26.5f;

        private readonly bool[] _swept = new bool[Bodies];
        private readonly float[] _standsUnder = new float[Bodies];
        private readonly float[] _pairInYard = new float[Bodies * Bodies];

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is between the gate before the bolsters and the arch behind them.</summary>
        public float LongestInStripInYard { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InStripInYardAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest time there in which one pair stayed inside one another.</summary>
        public float LongestInsideInYard { get; private set; }

        /// <summary>Gets who that pair was, and where.</summary>
        public string InsideInYardAt { get; private set; } = string.Empty;

        /// <summary>Gets the most co-players on the narrow road within 30 m of Tavi while he is on it too.</summary>
        public int MostNearInYard { get; private set; }

        /// <summary>Gets the seconds in which more than three were there.</summary>
        public float TooManyInYard { get; private set; }

        /// <summary>Gets the seconds in which two made their mistake before his eyes.</summary>
        public float TwoFailInYard { get; private set; }

        /// <summary>Gets the group, from 1, under which each co-player was swept off; 0 for none.</summary>
        public int[] SweptUnder { get; } = new int[Bodies];

        /// <summary>Gets whether that happened in Tavi's view.</summary>
        public bool[] SeenInYard { get; } = new bool[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which it happened.</summary>
        public float[] AheadInYard { get; } = new float[Bodies];

        private void CheckSwings(in RunnerState tavi)
        {
            SwingData swing = _game.Swing == null ? null : _game.Course.Data(AreaId.Zone8).swing;
            if (swing == null)
            {
                return;
            }

            bool here = tavi.Area == AreaId.Zone8 || (tavi.Area == AreaId.Plaza7 && tavi.M >= _game.Course.Data(AreaId.Plaza7).go.lineM);
            int near = 0, fail = 0;
            bool narrow = tavi.Area == AreaId.Zone8 && IsNarrow(tavi);
            for (int id = 0; id < Bodies; id++)
            {
                CrewView crew = _game.Crew.Crew[id];
                bool away = _game.Crew.PlaceOf(id) == CrewPlace.Away;
                CheckBolster(id, crew, away, swing, tavi);
                if (away || !here)
                {
                    continue;
                }

                bool out8 = crew.State.Mode == RunnerMode.KnockedOut;
                bool on = crew.State.Area == AreaId.Zone8 && !out8;
                near += on && narrow && IsNarrow(crew.State) && Math.Abs(crew.State.Feet.Z - tavi.Feet.Z) < RoundTavi ? 1 : 0;
                bool seen = crew.Drawn && CrewSight.InView(tavi, _game.ViewYaw, crew.State);
                fail += seen && crew.State.Area == AreaId.Zone8 && (_game.Crew.StateOf(id) == CrewState.Slip || (out8 && OnTop(crew.State))) ? 1 : 0;
                if (_inStrip[id] > LongestInStripInYard)
                {
                    LongestInStripInYard = _inStrip[id];
                    InStripInYardAt = _game.Crew.Roster[id].name + " at " + Where(crew.State) + " " + _game.Crew.StateOf(id) + ", Tavi " + Where(tavi) + " after "
                        + _game.Time.ToString("F1", CultureInfo.InvariantCulture) + " s";
                }

                for (int other = id + 1; other < Bodies; other++)
                {
                    CheckPairInYard(id, other);
                }
            }

            MostNearInYard = Math.Max(MostNearInYard, near);
            TooManyInYard += near > 3 ? GameLoop.Step : 0f;
            TwoFailInYard += fail > 1 ? GameLoop.Step : 0f;
            if (near > 3)
            {
                Note("near", -1, near + " on the narrow road within 30 m of Tavi at " + Where(tavi));
            }

            if (fail > 1)
            {
                Note("two-fail", -1, fail + " make their mistake under the bolsters before the eyes of Tavi at " + Where(tavi));
            }
        }

        // A bolster takes only who has a card for it, from the group on the card on and never before the third one; and nobody else stands under them.
        private void CheckBolster(int id, in CrewView crew, bool away, SwingData swing, in RunnerState tavi)
        {
            bool swept = !away && crew.State.Area == AreaId.Zone8 && crew.State.Mode == RunnerMode.KnockedOut;
            CrewPart part = _game.Crew.BrainOf(id).Part;
            if (swept && !_swept[id])
            {
                int under = SwingClock.GroupAt(swing, crew.State.M) + 1;
                bool card = part.Zone == 8 && (part.Slip == Slip.Early || part.Slip == Slip.Under) && under >= part.SlipAt && under >= 3;
                SweptUnder[id] = under;
                AheadInYard[id] = crew.State.Feet.Z - tavi.Feet.Z;
                SeenInYard[id] = crew.Drawn && CrewSight.InView(tavi, _game.ViewYaw, crew.State);
                if (!card || _game.Crew.StateOf(id) != CrewState.Slip)
                {
                    Note("bolster", id, "swept off with card " + part.Slip + " " + part.SlipAt + " as " + part.Role + " in " + _game.Crew.StateOf(id) + " at " + Where(crew.State) + ", Tavi " + Where(tavi)
                        + " after " + _game.Time.ToString("F1", CultureInfo.InvariantCulture) + " s");
                }
            }

            _swept[id] = swept;
            bool under8 = !away && crew.State.Area == AreaId.Zone8 && crew.State.Mode == RunnerMode.Run && SwingClock.GroupAt(swing, crew.State.M) >= 0;
            bool stands = under8 && Flat(crew.State.Velocity) < Standing && !(part.Zone == 8 && part.Slip == Slip.Under && _game.Crew.StateOf(id) == CrewState.Slip);
            _standsUnder[id] = stands ? _standsUnder[id] + GameLoop.Step : 0f;
            if (_standsUnder[id] > StandsAfter)
            {
                Note("under", id, "stands under the bolsters at " + Where(crew.State) + " in " + _game.Crew.StateOf(id) + ", Tavi " + Where(tavi));
                _standsUnder[id] = -10f;
            }
        }

        private void CheckPairInYard(int a, int b)
        {
            CrewView one = _game.Crew.Crew[a], two = _game.Crew.Crew[b];
            float dx = one.State.Feet.X - two.State.Feet.X, dz = one.State.Feet.Z - two.State.Feet.Z;
            bool run = one.Drawn && two.Drawn && one.State.Mode == RunnerMode.Run && two.State.Mode == RunnerMode.Run && _game.Crew.PlaceOf(b) != CrewPlace.Away;
            int pair = (a * Bodies) + b;
            _pairInYard[pair] = run && (dx * dx) + (dz * dz) < BodyWidth * BodyWidth ? _pairInYard[pair] + GameLoop.Step : 0f;
            if (_pairInYard[pair] > LongestInsideInYard)
            {
                LongestInsideInYard = _pairInYard[pair];
                InsideInYardAt = _game.Crew.Roster[a].name + " and " + _game.Crew.Roster[b].name + " at " + Where(one.State) + " " + _game.Crew.StateOf(a) + "/" + _game.Crew.StateOf(b) + " after "
                    + _game.Time.ToString("F1", CultureInfo.InvariantCulture) + " s";
            }
        }

        private bool IsNarrow(in RunnerState state)
        {
            return _game.Course.TryWidth(state.Area, state.M, out _, out float half) && half * 2f < 7f;
        }
    }
}
