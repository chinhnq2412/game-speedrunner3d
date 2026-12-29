using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Watches the crew of a <see cref="GameLoop"/> at every fixed step and notes each broken rule. It works from the published
    /// state and its own sums, so a mistake in the director does not hide itself. UNITY_PLAN.md 5.5.
    /// </summary>
    public sealed partial class CrewWatch
    {
        private const int Bodies = CrewRoster.Count;
        private const int Zones = 8;
        private const float SpeedSlack = 0.001f;

        // Lower than this under the road a body is not in anybody's way any more, and no company.
        private const float Sunk = -0.6f;

        // In the alley: how far round Tavi people are counted, and how far everybody keeps from the doorstep of a hut.
        private const float RoundTavi = 30f, DoorstepRoom = 2.5f;

        // Two roundings of a place this far from the origin, as metres a second.
        private const float Rounding = 1.5e-5f;
        private const float RowDepth = 3f;
        private const float Standing = 0.6f;
        private const int MostProblems = 40;

        // Two whose middles are nearer than this are drawn inside one another.
        private const float BodyWidth = 0.35f;
        private const float OverHead = 1.2f;

        // A ring this far behind the fence of its box is no moment for a card: on the way to it a co-player comes into the next box, and
        // there the card is over. It lies there when Tavi is thrown at the mouth.
        private const float BehindFence = 1.9f;

        // The yard rule: without a ring nobody goes on before this many seconds without Tavi in the box. AI_CO_PLAYERS.md section 8.
        private const float WaitsForTavi = 6f;

        // A co-player that ran out of view may begin a new run after this many seconds. AI_CO_PLAYERS.md section 6.3.
        private const float NewRunAfter = 10f;

        // Who has just come in stays on the road for at least so many seconds: long enough to be met. Its run may end sooner in two ways: it is
        // knocked out, or it has banked on the plaza and Tavi has left that plaza (AI_CO_PLAYERS.md section 4, leaving the road).
        private const float StaysFor = 5f;
        private const float CrowdedSide = 1.5f;
        private const float CrowdedAlong = 2.5f;

        // Metres round Tavi, metres beside the line from him to the camera, and how far the camera is behind him on a plaza.
        private const double NearTavi = 1.5, BeforeTavi = 0.7, CameraBehind = 8.5;

        private readonly GameLoop _game;
        private readonly CrewEye _eye;
        private readonly V3[] _at = new V3[Bodies];
        private readonly int[] _level = new int[Bodies];
        private readonly double[] _sparks = new double[Bodies];

        // Sparks of the last step that counted.
        private readonly double[] _gain = new double[Bodies];
        private readonly CrewPlace[] _place = new CrewPlace[Bodies];
        private readonly bool[] _drawn = new bool[Bodies];
        private readonly bool[] _placed = new bool[Bodies];
        private readonly bool[] _behind = new bool[Bodies];
        private readonly bool[] _met = new bool[Bodies];
        private readonly float[] _lostFor = new float[Bodies];

        // Seconds since it came in later; nothing for everybody else.
        private readonly float?[] _cameIn = new float?[Bodies];

        // Whether it had taken its prize on a plaza in the step before.
        private readonly bool[] _banked = new bool[Bodies];
        private readonly bool[] _falling = new bool[Bodies];
        private readonly bool[] _returning = new bool[Bodies];
        private readonly int[] _sinceStep = new int[Bodies];
        private readonly int[] _ownStep = new int[Bodies];
        private readonly float[] _inside = new float[Bodies * Bodies];
        private readonly float[] _inStrip = new float[Bodies];
        private readonly float[] _standsInStrip = new float[Bodies];
        private readonly float[] _stood = new float[Bodies];
        private readonly float[] _still = new float[Bodies];
        private readonly float[] _onRow = new float[Bodies];
        private readonly CrewPart[] _parts = new CrewPart[Bodies];
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly bool[] _lockedIn = new bool[4];
        private readonly float[] _withoutTavi = new float[Bodies];
        private readonly bool[] _waitedOut = new bool[Bodies];
        private readonly int[] _boxOf = new int[Bodies];
        private readonly bool[] _outOf = new bool[Bodies];
        private readonly bool[] _hitOf = new bool[Bodies];
        private readonly bool[] _tumbles = new bool[Bodies];
        private readonly float[] _nobodyIn = new float[Zones];

        // Gone in the cloud under a deck in the step that has just run.
        private readonly bool[] _inCloud = new bool[Bodies];
        private readonly bool[] _wasUp = new bool[Bodies];

        // Number of the fan column in which each one had ground under its feet for the last time; 0 outside of them.
        private readonly int[] _columnOf = new int[Bodies];

        // Number of the pair of heads over each one in the last step; 0 in a rest.
        private readonly int[] _underPair = new int[Bodies];

        private bool _wasLocked;
        private float _nobody;
        private int _zone;
        private bool _opened;
        private MarkArea _ring;

        /// <summary>Starts to watch.</summary>
        /// <param name="game">The game. Its hall is open, or it stands at a head start.</param>
        /// <param name="name">Name of the run in the notes.</param>
        /// <param name="startZone">The zone of a head start, 0 for a run from the hall.</param>
        public CrewWatch(GameLoop game, string name, int startZone = 0)
        {
            _game = game;
            _eye = new CrewEye(game.Course) { Presses = game.Press };
            Name = name;
            for (int id = 0; id < Bodies; id++)
            {
                int who = id;
                game.Crew.MotionOf(id).Stepped += () => OnStep(who);
                game.Crew.MotionOf(id).TookOff += () => OnTakeOff(who);
                AheadAtJump[id] = float.NaN;
                _sinceStep[id] = 1000;
            }

            game.Crew.GoneInCloud += (id, at) => _inCloud[id] = at.Y <= game.Course.RoadY(at.Z) - KnockOutTimeline.FallDepth;

            if (startZone > 1)
            {
                // There was no hall and no gate: the race of this zone is on already.
                SinceGate = 0f;
                _zone = startZone;
                Starters[startZone - 1].AddRange(game.Crew.Starters);
            }

            Remember();
        }

        /// <summary>Gets the name of the run.</summary>
        public string Name { get; }

        /// <summary>Gets the broken rules: code, time, who, what.</summary>
        public List<string> Problems { get; } = new List<string>();

        /// <summary>Gets the number of broken rules by code.</summary>
        public Dictionary<string, int> Counts { get; } = new Dictionary<string, int>();

        /// <summary>Gets the seconds of Tavi in zone 1.</summary>
        public float ZoneTime { get; private set; }

        /// <summary>Gets the seconds with at least one in view.</summary>
        public float OneInView { get; private set; }

        /// <summary>Gets the seconds with at least two in view.</summary>
        public float TwoInView { get; private set; }

        /// <summary>Gets the longest time with nobody in view.</summary>
        public float LongestNobody { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip.</summary>
        public float LongestInStrip { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is in zone 1, where F5 looks.</summary>
        public float LongestInStripOfZone1 { get; private set; }

        /// <summary>
        /// Gets the longest stay of one co-player in Tavi's strip while Tavi is past fence B: boxes C and D and the second plaza.
        /// </summary>
        public float LongestInStripPastB { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip on the hill and on the third plaza.</summary>
        public float LongestInStripOnHill { get; private set; }

        /// <summary>Gets the longest time for which one co-player stood still in Tavi's strip on the hill.</summary>
        public float LongestStandInStripOnHill { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip up to fence B.</summary>
        public float LongestInStripToB { get; private set; }

        /// <summary>Gets the seconds in which two drawn bodies stood or ran inside one another before the hill, added up over all pairs.</summary>
        public float Inside { get; private set; }

        /// <summary>Gets the same on the hill and on the third plaza.</summary>
        public float InsideOnHill { get; private set; }

        /// <summary>Gets the longest time in which one pair stayed inside one another before the hill.</summary>
        public float LongestInside { get; private set; }

        /// <summary>Gets where that was.</summary>
        public string InsideAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest time of these on the hill and the plaza behind it.</summary>
        public float LongestInsideOnHill { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InsideOnHillAt { get; private set; } = string.Empty;

        /// <summary>
        /// Gets the seconds in which two stood nearer than 2.5 m along and 1.5 m sideways, added up over all pairs. AI_CO_PLAYERS.md section 7.
        /// </summary>
        public float Crowded { get; private set; }

        /// <summary>Gets the part of <see cref="Crowded"/> that happened past fence B and before the hill.</summary>
        public float CrowdedPastB { get; private set; }

        /// <summary>Gets the part of <see cref="Crowded"/> that happened on the hill and on the third plaza.</summary>
        public float CrowdedOnHill { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is in the alley.</summary>
        public float LongestInStripInAlley { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InStripInAlleyAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is on the plaza behind the alley.</summary>
        public float LongestInStripBehindAlley { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InStripBehindAlleyAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest time in the alley in which one pair stayed inside one another.</summary>
        public float LongestInsideInAlley { get; private set; }

        /// <summary>Gets who that pair was, where, and when it ended.</summary>
        public string InsideInAlleyAt { get; private set; } = string.Empty;

        /// <summary>Gets the part of <see cref="Crowded"/> that happened in the alley and on the plaza behind it.</summary>
        public float CrowdedInAlley { get; private set; }

        /// <summary>Gets the longest stand of a drawn racer in each state in the alley.</summary>
        public float[] LongestInAlley { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets the number of the column, from 1, beside which each co-player fell off the deck of the alley; 0 for none.</summary>
        public int[] FellInColumn { get; } = new int[Bodies];

        /// <summary>Gets whether that fall happened in Tavi's view.</summary>
        public bool[] SeenInAlley { get; } = new bool[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which each co-player fell in the alley.</summary>
        public float[] AheadInAlley { get; } = new float[Bodies];

        /// <summary>Gets the most co-players that were on the deck of the alley within 30 m of Tavi at the same time.</summary>
        public int MostNearInAlley { get; private set; }

        /// <summary>Gets the time in which there were more than three.</summary>
        public float TooManyInAlley { get; private set; }

        /// <summary>Gets the time in which Tavi saw two in the alley who were making their mistake. AI_CO_PLAYERS.md section 11 forbids it.</summary>
        public float TwoFailInAlley { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is between the gate before the presses and the arch behind them.</summary>
        public float LongestInStripInHall { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InStripInHallAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest time behind plaza 4 in which one pair stayed inside one another.</summary>
        public float LongestInsideInHall { get; private set; }

        /// <summary>Gets who that pair was, where, and when it ended.</summary>
        public string InsideInHallAt { get; private set; } = string.Empty;

        /// <summary>Gets the part of <see cref="Crowded"/> that happened under the presses and on the plaza behind them.</summary>
        public float CrowdedInHall { get; private set; }

        /// <summary>Gets the number of the pair of heads, from 1, under which each co-player was hit; 0 for none.</summary>
        public int[] HitUnder { get; } = new int[Bodies];

        /// <summary>Gets whether that happened in Tavi's view.</summary>
        public bool[] SeenInHall { get; } = new bool[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which each co-player was hit there.</summary>
        public float[] AheadInHall { get; } = new float[Bodies];

        /// <summary>Gets the time under the presses in which the picture shows somebody well: not behind a head, a post or a button, and not too small.</summary>
        public float WellInHall { get; private set; }

        /// <summary>Gets the time in which Tavi saw two under the presses who were making their mistake.</summary>
        public float TwoFailInHall { get; private set; }

        /// <summary>Gets the shortest time that a head was still up behind a co-player who got out from under it, in seconds.</summary>
        public float NearestLanding { get; private set; } = float.MaxValue;

        /// <summary>Gets the most co-players that were within 30 m of Tavi in the hall at the same time.</summary>
        public int MostNearInHall { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is between the gate before the belts and the arch behind them.</summary>
        public float LongestInStripInTown { get; private set; }

        /// <summary>Gets who that was, and where.</summary>
        public string InStripInTownAt { get; private set; } = string.Empty;

        /// <summary>Gets the longest time from the first apron of the belts on in which one pair stayed inside one another.</summary>
        public float LongestInsideInTown { get; private set; }

        /// <summary>Gets who that pair was, where, and when it ended.</summary>
        public string InsideInTownAt { get; private set; } = string.Empty;

        /// <summary>Gets the part of <see cref="Crowded"/> that happened there.</summary>
        public float CrowdedInTown { get; private set; }

        /// <summary>Gets the number of the block of belts, from 1, at whose roller each co-player was hit; 0 for none.</summary>
        public int[] HitAt { get; } = new int[Bodies];

        /// <summary>Gets whether that happened in Tavi's view.</summary>
        public bool[] SeenInTown { get; } = new bool[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which each co-player was hit there.</summary>
        public float[] AheadInTown { get; } = new float[Bodies];

        /// <summary>Gets the time on the belts in which the picture shows somebody well.</summary>
        public float WellInTown { get; private set; }

        /// <summary>Gets the time in which Tavi saw two on the belts who were making their mistake.</summary>
        public float TwoFailInTown { get; private set; }

        /// <summary>Gets the most co-players that were within 30 m of Tavi on the belts at the same time.</summary>
        public int MostNearInTown { get; private set; }

        /// <summary>Gets the longest stand of a drawn racer in each state between the belts.</summary>
        public float[] LongestStandInTown { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets the seconds that each co-player spent on belts that helped it, and on the others.</summary>
        public float[] Helped { get; } = new float[Bodies];

        /// <summary>Gets the seconds on belts that ran against it.</summary>
        public float[] Hindered { get; } = new float[Bodies];

        /// <summary>Gets the most co-players that moved in view at the same time in the first second after the gate.</summary>
        public int MovingAtGate { get; private set; }

        /// <summary>Gets the placements by reason.</summary>
        public int[] Placed { get; } = new int[5];

        /// <summary>Gets the falls of the crew into the powder.</summary>
        public int Falls { get; private set; }

        /// <summary>Gets how often the Safety bar led Tavi back to the start of his zone.</summary>
        public int FreeReturns { get; private set; }

        /// <summary>Gets the knock-outs of the crew.</summary>
        public int KnockOuts { get; private set; }

        /// <summary>Gets the longest stand of a drawn racer in each state, up to the plaza.</summary>
        public float[] LongestStand { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets the longest stand of a drawn racer in each state in zone 2, where everybody waits for a ring.</summary>
        public float[] LongestInYard { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets the longest stand of a drawn racer in each state on the hill.</summary>
        public float[] LongestOnHill { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets the longest stand of a drawn racer in each state under the presses, where everybody waits for an opening, and before the shutter.</summary>
        public float[] LongestStandInHall { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets whether each co-player had to stay behind, not drawn, because seven others were in the world.</summary>
        public bool[] HeldBack { get; } = new bool[Bodies];

        /// <summary>
        /// Gets whether each co-player was still on the hill when Tavi went on into the alley. Its card for the hill is void then, and when it is
        /// far behind it begins a run of its own.
        /// </summary>
        public bool[] LeftOnHill { get; } = new bool[Bodies];

        /// <summary>Gets the first and the last metre at which somebody rests behind the last open fence.</summary>
        public float[] RestM { get; } = { float.MaxValue, float.MinValue };

        /// <summary>Gets the shortest distance of such a resting place from the mouth of that fence, along the fence.</summary>
        public float RestFromMouth { get; private set; } = float.MaxValue;

        /// <summary>Gets the most co-players drawn at once.</summary>
        public int MostDrawn { get; private set; }

        /// <summary>Gets the metres ahead of Tavi at which each co-player jumped over gap 1; NaN for those who did not in this run.</summary>
        public float[] AheadAtJump { get; } = new float[Bodies];

        /// <summary>Gets the gap at which each co-player fell first, 0 for none.</summary>
        public int[] FellAt { get; } = new int[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which each co-player fell first.</summary>
        public float[] AheadAtFall { get; } = new float[Bodies];

        /// <summary>Gets whether that fall happened in view.</summary>
        public bool[] SeenAtFall { get; } = new bool[Bodies];

        /// <summary>Gets whether each co-player came back after its fall.</summary>
        public bool[] CameBack { get; } = new bool[Bodies];

        /// <summary>Gets the box in which each co-player was hit, 0 for none.</summary>
        public int[] HitIn { get; } = new int[Bodies];

        /// <summary>Gets the leg of the hill in which each co-player was hit by a tyre, 0 for none.</summary>
        public int[] HitOnLeg { get; } = new int[Bodies];

        /// <summary>Gets whether Tavi could see that hit.</summary>
        public bool[] SeenOnHill { get; } = new bool[Bodies];

        /// <summary>Gets the seconds of Tavi in each zone, with at least one and with at least two in view, and the longest time with nobody.</summary>
        public float[] TimeIn { get; } = new float[Zones];

        /// <summary>Gets the seconds of each zone with at least one in view.</summary>
        public float[] OneIn { get; } = new float[Zones];

        /// <summary>Gets the seconds of each zone with at least two in view.</summary>
        public float[] TwoIn { get; } = new float[Zones];

        /// <summary>Gets the longest time of each zone with nobody in view.</summary>
        public float[] NobodyIn { get; } = new float[Zones];

        /// <summary>
        /// Gets for each co-player and each box, 0 for A, whether a ring locked on Tavi in that box when it was there itself, past the
        /// white line, and near enough to get into the ring before the landing: the moment in which a card of that box is played.
        /// </summary>
        public bool[,] SawLock { get; } = new bool[Bodies, 4];

        /// <summary>Gets the draws of zones 1 to 7, as the brains got them.</summary>
        public CrewPart[][] Parts { get; } = Enumerable.Range(0, Zones).Select(_ => new CrewPart[Bodies]).ToArray();

        /// <summary>Gets the farthest area and metre each co-player reached in this run.</summary>
        public float[] Farthest { get; } = new float[Bodies];

        /// <summary>Gets the starters of zones 1 to 7.</summary>
        public List<int>[] Starters { get; } = Enumerable.Range(0, Zones).Select(_ => new List<int>()).ToArray();

        /// <summary>Gets the highest speed of a return out of the powder that was above the level speed; 0 for none.</summary>
        public float FastestReturn { get; private set; }

        /// <summary>Gets the nearest distance of a co-player without a card to the centre of a landing in boxes B, C and D.</summary>
        public float LandedNearest { get; private set; } = float.MaxValue;

        /// <summary>Gets the seconds since Tavi passed the gate; negative before.</summary>
        public float SinceGate { get; private set; } = -1f;

        /// <summary>Looks at the step that has just run.</summary>
        public void Check()
        {
            RunnerState tavi = _game.Tavi.State;
            Array.Clear(_placed, 0, Bodies);
            _opened = false;
            foreach (CrewPlacement placement in _game.Placements)
            {
                _opened |= placement.Reason == PlacementReason.HallOpening;
                CheckPlacement(tavi, placement);
            }

            if (_opened)
            {
                // The free return before a road that falls away. Behind that cut everybody begins anew, as after a head start.
                Array.Clear(_behind, 0, Bodies);
            }

            NoteZone(tavi);
            int drawn = 0;
            int inHall = 0;
            int view = 0;
            int moving = 0;
            int near = 0;
            int fail = 0;
            int hallNear = 0;
            int hallFail = 0;
            int townNear = 0;
            int townFail = 0;
            bool well = false;
            for (int id = 0; id < Bodies; id++)
            {
                CrewView crew = _game.Crew.Crew[id];
                CrewPlace place = _game.Crew.PlaceOf(id);
                CheckMove(id, crew, place);
                CheckLevel(id);
                CheckChange(id, crew, place);
                CheckTyre(id, tavi, crew);
                bool lost = place == CrewPlace.Away || !CrewSight.CouldSee(tavi, _game.ViewYaw, crew.State.Feet.X, crew.State.Feet.Z);
                _lostFor[id] = lost ? _lostFor[id] + GameLoop.Step : 0f;
                _cameIn[id] += GameLoop.Step;
                bool ended = _banked[id] && tavi.Area > crew.State.Area;
                _banked[id] = _game.Crew.ChoiceOf(id) == PlazaChoice.Bank;
                if (place == CrewPlace.Away)
                {
                    if (_cameIn[id] < StaysFor && crew.State.Mode != RunnerMode.KnockedOut && !ended && !_opened)
                    {
                        Note("gone-again", id, "is taken off the road " + _cameIn[id] + " s after it came in, Tavi " + Where(tavi));
                    }

                    _cameIn[id] = null;
                    _inStrip[id] = 0f;
                    continue;
                }

                drawn += crew.Drawn ? 1 : 0;
                inHall += crew.Drawn && place == CrewPlace.Hall ? 1 : 0;
                bool seen = CrewSight.InView(tavi, _game.ViewYaw, crew.State) && OnTop(crew.State);
                view += seen ? 1 : 0;
                _columnOf[id] = crew.State.Grounded ? ColumnAt(crew.State.Feet) : _columnOf[id];
                bool alley = tavi.Area == AreaId.Zone4 && crew.State.Area == AreaId.Zone4 && OnTop(crew.State);
                near += alley && Math.Abs(crew.State.Feet.Z - tavi.Feet.Z) < RoundTavi ? 1 : 0;
                fail += tavi.Area == AreaId.Zone4 && Fails(id, crew) && CrewSight.InView(tavi, _game.ViewYaw, crew.State) ? 1 : 0;
                bool hall = tavi.Area == AreaId.Zone5 && crew.State.Area == AreaId.Zone5;
                hallNear += hall && crew.State.Mode == RunnerMode.Run && Math.Abs(crew.State.Feet.Z - tavi.Feet.Z) < RoundTavi ? 1 : 0;
                bool fails = _game.Crew.StateOf(id) == CrewState.Slip || crew.State.Mode == RunnerMode.KnockedOut;
                hallFail += hall && fails && crew.Drawn && CrewSight.InView(tavi, _game.ViewYaw, crew.State) ? 1 : 0;
                CheckHeads(id, crew);
                bool town = tavi.Area == AreaId.Zone6 && crew.State.Area == AreaId.Zone6;
                townNear += town && crew.State.Mode == RunnerMode.Run && Math.Abs(crew.State.Feet.Z - tavi.Feet.Z) < RoundTavi ? 1 : 0;
                townFail += town && fails && crew.Drawn && CrewSight.InView(tavi, _game.ViewYaw, crew.State) ? 1 : 0;
                CheckRollers(id, crew);
                well |= (tavi.Area == AreaId.Zone5 || tavi.Area == AreaId.Zone6) && !well && crew.Drawn && _eye.SeesWell(_game.Camera, crew.State.Feet);
                CheckDoorstep(id, tavi, crew.State);
                float speed = Flat(crew.State.Velocity);
                moving += seen && speed > Standing ? 1 : 0;
                CheckStrip(id, tavi, crew);
                CheckStand(id, crew, speed);
                CheckFall(id, crew.State);
                if (SinceGate >= 0f)
                {
                    Farthest[id] = Math.Max(Farthest[id], crew.State.Feet.Z);
                    bool road = place == CrewPlace.Road && (_game.Crew.Starters.Contains(id) || crew.State.Area != AreaId.Hall);

                    // Who has banked is not in this race any more. Its next run may bring it back ahead of Tavi, in the next zone.
                    road &= _game.Crew.ChoiceOf(id) != PlazaChoice.Bank;

                    // Passed is meant for one zone. Whoever was left behind in the zone before, does not start in this one and was not seen
                    // in it may begin anew.
                    bool zone = tavi.Area != AreaId.Hall && !CourseMap.IsPlaza(tavi.Area);
                    _met[id] |= _zone < 2 || _game.Crew.Starters.Contains(id) || (zone && !lost);
                    road &= _met[id];
                    if (road && crew.State.Feet.Z < tavi.Feet.Z - 0.2f)
                    {
                        _behind[id] = true;
                    }
                }
            }

            CheckRoom();
            CheckBridge(tavi);
            CheckRing();
            CheckYardRule(tavi);
            CheckSwings(tavi);
            MostDrawn = Math.Max(MostDrawn, drawn);
            MostNearInAlley = Math.Max(MostNearInAlley, near);
            TooManyInAlley += near > 3 ? GameLoop.Step : 0f;
            if (near > 3)
            {
                Note("near", -1, near + " within 30 m of Tavi at " + Where(tavi));
            }

            TwoFailInAlley += fail > 1 ? GameLoop.Step : 0f;
            if (fail > 1)
            {
                Note("two-fail", -1, fail + " make their mistake before the eyes of Tavi at " + Where(tavi));
            }

            MostNearInHall = Math.Max(MostNearInHall, hallNear);
            TwoFailInHall += hallFail > 1 ? GameLoop.Step : 0f;
            if (hallFail > 1)
            {
                Note("two-fail", -1, hallFail + " make their mistake under the presses before the eyes of Tavi at " + Where(tavi));
            }

            MostNearInTown = Math.Max(MostNearInTown, townNear);
            TwoFailInTown += townFail > 1 ? GameLoop.Step : 0f;
            if (townFail > 1)
            {
                Note("two-fail", -1, townFail + " make their mistake on the belts before the eyes of Tavi at " + Where(tavi));
            }

            // Seven on the road. Those who stay in the hall leave the picture in the first second behind the gate.
            int most = SinceGate < 0f ? 8 : 7;
            if (drawn - (SinceGate <= 1f ? inHall : 0) > most)
            {
                Note("drawn", -1, drawn + " drawn");
            }

            if (_game.Rules.Phase == RunPhase.Zone || _game.Rules.Phase == RunPhase.PowderReturn)
            {
                CountView(tavi, view);
                WellInHall += well && tavi.Area == AreaId.Zone5 ? GameLoop.Step : 0f;
                WellInTown += well && tavi.Area == AreaId.Zone6 ? GameLoop.Step : 0f;
            }

            if (SinceGate >= 0f && SinceGate <= 1f)
            {
                MovingAtGate = Math.Max(MovingAtGate, moving);
            }

            Remember();
        }

        private void NoteZone(in RunnerState tavi)
        {
            RunEvents events = _game.Rules.Events;
            if ((events & RunEvents.RunStarted) != 0)
            {
                SinceGate = 0f;
                _zone = 1;
                Starters[0].AddRange(_game.Crew.Starters);
                Array.Clear(_behind, 0, Bodies);
                Array.Clear(_met, 0, Bodies);
                CheckOut(1);
            }
            else if (SinceGate >= 0f)
            {
                SinceGate += GameLoop.Step;
            }

            if ((events & RunEvents.FreeReturn) != 0)
            {
                // Tavi is at the start of the zone again: whoever he had passed is ahead of him, and nobody is behind him.
                FreeReturns++;
                Array.Clear(_behind, 0, Bodies);
            }

            // Where the road falls away behind him nobody may be left to start in a zone. Then it begins as he comes to it.
            bool nobody = _game.Crew.Starters.Count == 0 && Road.IsZone(tavi.Area) && Road.NumberOf(tavi.Area) == _zone + 1;
            if (_zone > 0 && (nobody || (_game.Crew.Starters.Count > 0 && _game.Crew.BrainOf(_game.Crew.Starters[0]).Part.Zone == _zone + 1)))
            {
                CheckReserve(_zone + 1);
                for (int id = 0; id < Bodies && _zone == 3; id++)
                {
                    LeftOnHill[id] = _game.Crew.PlaceOf(id) == CrewPlace.Road && _game.Crew.Crew[id].State.Area == AreaId.Zone3;
                }

                Starters[_zone].AddRange(_game.Crew.Starters);
                _zone++;
                Array.Clear(_behind, 0, Bodies);
                Array.Clear(_met, 0, Bodies);
                CheckOut(_zone);
            }

            if (_zone > 0)
            {
                for (int id = 0; id < Bodies; id++)
                {
                    CrewPart part = _game.Crew.BrainOf(id).Part;
                    if (part.Zone == _zone && (part.Slip != Slip.None || Parts[_zone - 1][id].Zone == 0))
                    {
                        Parts[_zone - 1][id] = part;
                    }
                }
            }
        }

        private void CheckOut(int zone)
        {
            if (zone == 1 && _outOf.Count(out_ => out_) > 0)
            {
                Note("out", -1, "somebody is out before the first zone");
            }
        }

        // Banked or knocked out in the zone before: at most three of the eight, at most two of them knocked out, and none of them is among the
        // starters. The director forgets it in the step of the start, so what it said in the step before counts.
        private void CheckReserve(int zone)
        {
            int count = _outOf.Count(out_ => out_);
            if (count > 3 || _hitOf.Count(hit => hit) > 2)
            {
                Note("out", -1, count + " out at the start of zone " + zone + ", " + _hitOf.Count(hit => hit) + " of them knocked out");
            }

            foreach (int id in _game.Crew.Starters)
            {
                if (_outOf[id])
                {
                    Note("out", id, "starts in zone " + zone + " though it is out");
                }
            }
        }

        private void CheckPlacement(in RunnerState tavi, in CrewPlacement placement)
        {
            Placed[(int)placement.Reason]++;
            _placed[placement.Id] = true;
            _cameIn[placement.Id] = placement.Reason == PlacementReason.LaterArrival ? 0f : (float?)null;
            if (placement.Reason == PlacementReason.PowderReturn || placement.Reason == PlacementReason.HallOpening)
            {
                return;
            }

            if (placement.TaviSeesIt || _eye.Sees(_game.Camera, placement.At, _game.Crew.Roster[placement.Id].height))
            {
                Note("placed-in-view", placement.Id, placement.Reason + " at " + Text(placement.At) + (placement.TaviSeesIt ? " by its own word" : string.Empty) + ", Tavi " + Where(tavi));
            }

            // At the gates of the hill and of the alley whoever Tavi lost from sight 10 s ago may begin a new run, as he could with a head
            // start. The step of the placement itself is not counted yet.
            bool gate = placement.Reason == PlacementReason.NextApron && _zone >= 2;
            bool anew = (gate || IsOnRest(placement)) && _lostFor[placement.Id] > AnewAfter(tavi, placement) - (2f * GameLoop.Step);
            if (SinceGate >= 0f && _behind[placement.Id] && !anew && placement.At.Z > tavi.Feet.Z)
            {
                Note("passed-ahead", placement.Id, placement.Reason + " at " + Text(placement.At) + ", lost from sight for " + _lostFor[placement.Id] + " s, Tavi " + Where(tavi));
            }
        }

        // Nobody comes into the picture from nowhere and nobody goes out of it into nothing. A cut to the hall is no such change, and who fell
        // off a deck goes in a cloud.
        private void CheckChange(int id, in CrewView crew, CrewPlace place)
        {
            bool now = place != CrewPlace.Away && crew.Drawn;
            bool cloud = !now && _inCloud[id];
            _inCloud[id] = false;
            if (now == _drawn[id] || _opened || cloud)
            {
                return;
            }

            V3 at = now ? crew.State.Feet : _at[id];
            if (_eye.Sees(_game.Camera, at, _game.Crew.Roster[id].height))
            {
                Note(now ? "pop" : "vanish", id, (now ? "comes into the picture at " : "goes out of the picture at ") + Text(at) + ", Tavi " + Where(_game.Tavi.State));
            }
        }

        private void CheckMove(int id, in CrewView crew, CrewPlace place)
        {
            if (place == CrewPlace.Away || _place[id] == CrewPlace.Away || _placed[id])
            {
                return;
            }

            float dx = crew.State.Feet.X - _at[id].X;
            float dz = crew.State.Feet.Z - _at[id].Z;
            float most = SpeedLadder.TopSpeed(Math.Max(_level[id], _game.Crew.LevelOf(id)));
            if (crew.State.Mode == RunnerMode.KnockedOut && crew.State.Area == AreaId.Zone3)
            {
                // The tyre takes it along.
                most = Math.Max(most, _game.Course.Data(AreaId.Zone3).tyres.speed * _game.Tyres.Pace);
            }

            most = crew.State.Mode == RunnerMode.KnockedOut && crew.State.Area == AreaId.Zone8 ? Math.Max(most, SweptSpeed) : most;
            if (_game.Danger.Wind.Blows && ColumnAt(_at[id]) > 0)
            {
                // The wind comes on top of its own speed.
                most += _game.Course.Data(AreaId.Zone4).wind.speed * _game.Wind.Pace;
            }

            bool offBelt = crew.State.Area == AreaId.Plaza6 && (_wasUp[id] || _game.Course.AreaAt(_at[id].Z) == AreaId.Zone6);
            _wasUp[id] = !crew.State.Grounded;
            if (_game.Belts != null && (crew.State.Area == AreaId.Zone6 || offBelt) && crew.State.Mode != RunnerMode.KnockedOut)
            {
                // So does a belt, along the road, up to the step in which it leaves the last one or comes down behind it.
                BeltData belts = _game.Course.Data(AreaId.Zone6).belts;
                most += (dz > 0f ? belts.forward : belts.back) * _game.Belts.Pace;
            }

            float speed = (float)Math.Sqrt(dx * dx + dz * dz) / GameLoop.Step;
            if (speed > most + SpeedSlack + Math.Abs(crew.State.Feet.Z) * Rounding)
            {
                if (_returning[id])
                {
                    // The return after a fall is one entry of the log, and the same timeline as Tavi's.
                    FastestReturn = Math.Max(FastestReturn, speed);
                    return;
                }

                Note("speed", id, speed.ToString("F3", CultureInfo.InvariantCulture) + " m/s of " + most.ToString("F3", CultureInfo.InvariantCulture) + " in " + crew.State.Mode);
            }
        }

        private void OnTakeOff(int id)
        {
            RunnerState state = _game.Crew.MotionOf(id).State;
            if (state.Area == AreaId.Zone1 && state.Deck == 0 && float.IsNaN(AheadAtJump[id]) && _game.Tavi.State.Feet.Z > 0f)
            {
                AheadAtJump[id] = state.Feet.Z - _game.Tavi.State.Feet.Z;
            }
        }

        private void OnStep(int id)
        {
            RunnerState state = _game.Crew.MotionOf(id).State;
            if (!state.Grounded && state.Mode != RunnerMode.Ring)
            {
                Note("air-step", id, "stepped in " + state.Mode);
            }

            if (_sinceStep[id] < StepClock.TicksPerStep)
            {
                Note("step-rate", id, _sinceStep[id] + " ticks after the last step");
            }

            _sinceStep[id] = 0;
            _ownStep[id]++;
            ProgressData progress = _game.Progress;
            int pair = _game.Crew.SneakersOf(id);
            if (pair > progress.sneakers)
            {
                Note("gear", id, "pair " + pair);
            }

            int most = MostFor(id, state.Area);
            if (_level[id] >= most)
            {
                return;
            }

            _gain[id] = SparkTable.PerStep(pair, progress.trailWorn, progress.overdrive, _game.Course.Data(state.Area).keyFactor);
            _sparks[id] += _gain[id];
            while (_level[id] < most && _sparks[id] >= SparkTable.Cost(_level[id]))
            {
                _sparks[id] -= SparkTable.Cost(_level[id]);
                _level[id]++;
            }

            _sparks[id] = _level[id] >= most ? 0.0 : _sparks[id];
        }

        // In a race every step counts. Everywhere else a co-player trains up to Tavi's level and its own offset and no farther.
        // Before Tavi has passed the gate a runner on the road is one on a run of its own.
        private int MostFor(int id, AreaId area)
        {
            CrewPlace place = _game.Crew.PlaceOf(id);
            bool racing = _game.Crew.BrainOf(id).Task == CrewTask.Race;
            if (SinceGate >= 0f ? place == CrewPlace.Road || racing : place != CrewPlace.Road && racing)
            {
                return SpeedLadder.MaxLevel;
            }

            // On plaza 4 they train for the hall already: behind its shutter the first heads fall.
            int zone = area < AreaId.Zone2 ? 1 : area < AreaId.Zone3 ? 2 : area < AreaId.Zone4 ? 3 : area < AreaId.Plaza4 ? 4 : area < AreaId.Zone6 ? 5 : area < AreaId.Zone7 ? 6 : area < AreaId.Zone8 ? 7 : 8;
            return Math.Max(SpeedLadder.FloorLevel(zone), _game.Progress.level + _game.Crew.Roster[id].offset);
        }

        private void CheckLevel(int id)
        {
            _sinceStep[id]++;
            int level = _game.Crew.LevelOf(id);
            bool hidden = _placed[id] || _place[id] == CrewPlace.Away;
            bool readied = level != _level[id] && !hidden && IsReadiedForNext(id, level);
            if (level != _level[id] && !hidden && !readied)
            {
                Note("level", id, "level " + level + " with steps for " + _level[id]);
            }

            if (level != _level[id])
            {
                // It is readied before it moves: a step in the same tick counts for the new level already.
                _level[id] = level;
                _sparks[id] = readied && _sinceStep[id] == 1 && level < MostFor(id, _game.Crew.Crew[id].State.Area) ? _gain[id] : 0.0;
            }
        }

        // Training out of sight, AI_CO_PLAYERS.md section 10, rule 3: on the plaza before a shutter or a road that falls away a runner on foot gets the
        // level that the zone behind it needs, while Tavi cannot see it. No other level, and nowhere else. The crew decides before it moves and before
        // the camera turns, so its place and the view of the tick before count, and a step in the same tick may have brought it to the floor already.
        private bool IsReadiedForNext(int id, int level)
        {
            RunnerState state = _game.Crew.Crew[id].State;
            AreaData next = Road.IsPlaza(state.Area) ? _game.Course.Data(state.Area + 1) : null;
            bool needs = next != null && ((next.press != null && next.press.shutter) || (next.fade != null && next.fade.sections[0].from <= 0f));
            if (!needs || level <= _level[id])
            {
                return false;
            }

            int needed = SpeedLadder.FloorLevel(Road.NumberOf(state.Area + 1));
            return _level[id] <= needed && level == Math.Max(needed, _game.Progress.level + _game.Crew.Roster[id].offset)
                && !CrewSight.CouldSee(_game.Tavi.State, _game.Crew.ViewYaw, _at[id].X, _at[id].Z);
        }

        private void CheckStrip(int id, in RunnerState tavi, in CrewView crew)
        {
            bool race = SinceGate >= 0f && tavi.Area != AreaId.Hall && _game.Rules.Phase != RunPhase.Result && _game.Rules.Phase != RunPhase.KnockOut;

            // While Tavi climbs out of the powder there is no way of Tavi's to keep free.
            race &= tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air;
            bool inside = race && crew.Drawn && OnTop(crew.State) && CrewSight.InStrip(tavi, crew.State, _game.Course);

            // A card in the yard is played inside the ring, which lies where Tavi will be: at most the 0.9 s until the boot lands.
            inside &= !(crew.State.Area == AreaId.Zone2 && _game.Crew.StateOf(id) == CrewState.Slip);

            // Whom a tyre takes down the hill is in the lane of that tyre, where Tavi cannot run anyway.
            inside &= !(crew.State.Area == AreaId.Zone3 && crew.State.Mode == RunnerMode.KnockedOut);

            // Whom a head throws to the wall is gone from there in a moment, and stops nobody. The same holds for one whom a roller throws back.
            inside &= !((crew.State.Area == AreaId.Zone5 || crew.State.Area == AreaId.Zone6) && crew.State.Mode == RunnerMode.KnockedOut);
            _inStrip[id] = inside ? _inStrip[id] + GameLoop.Step : 0f;
            LongestInStrip = Math.Max(LongestInStrip, _inStrip[id]);
            LongestInStripOfZone1 = tavi.Area == AreaId.Zone1 ? Math.Max(LongestInStripOfZone1, _inStrip[id]) : LongestInStripOfZone1;
            bool past = PastB(tavi);
            bool alley = tavi.Area >= AreaId.Zone4;
            bool hill = tavi.Area >= AreaId.Zone3 && !alley;
            if (tavi.Area == AreaId.Zone4 && _inStrip[id] > LongestInStripInAlley)
            {
                LongestInStripInAlley = _inStrip[id];
                InStripInAlleyAt = _game.Crew.Roster[id].name + " at " + Where(crew.State) + ", Tavi " + Where(tavi);
            }

            // On plaza 4 only up to its gate: behind it the hall begins.
            bool hall = tavi.Area == AreaId.Zone5 || (tavi.Area == AreaId.Plaza4 && tavi.M >= _game.Course.Data(AreaId.Plaza4).go.lineM);
            if (tavi.Area == AreaId.Plaza4 && !hall && _inStrip[id] > LongestInStripBehindAlley)
            {
                LongestInStripBehindAlley = _inStrip[id];
                InStripBehindAlleyAt = _game.Crew.Roster[id].name + " at " + Where(crew.State) + ", Tavi " + Where(tavi);
            }

            if (hall && _inStrip[id] > LongestInStripInHall)
            {
                LongestInStripInHall = _inStrip[id];
                InStripInHallAt = _game.Crew.Roster[id].name + " at " + Where(crew.State) + " " + _game.Crew.StateOf(id) + ", Tavi " + Where(tavi);
            }

            bool town = tavi.Area == AreaId.Zone6 || (tavi.Area == AreaId.Plaza5 && tavi.M >= _game.Course.Data(AreaId.Plaza5).go.lineM);
            if (town && _inStrip[id] > LongestInStripInTown)
            {
                LongestInStripInTown = _inStrip[id];
                InStripInTownAt = _game.Crew.Roster[id].name + " at " + Where(crew.State) + " " + _game.Crew.StateOf(id) + ", Tavi " + Where(tavi) + " after " + _game.Time.ToString("F1", CultureInfo.InvariantCulture) + " s";
            }

            LongestInStripOnHill = hill ? Math.Max(LongestInStripOnHill, _inStrip[id]) : LongestInStripOnHill;
            bool stands = Math.Abs(crew.State.Velocity.X) + Math.Abs(crew.State.Velocity.Z) < Standing;
            _standsInStrip[id] = inside && stands && tavi.Area == AreaId.Zone3 && crew.State.Area == AreaId.Zone3 ? _standsInStrip[id] + GameLoop.Step : 0f;
            LongestStandInStripOnHill = Math.Max(LongestStandInStripOnHill, _standsInStrip[id]);
            LongestInStripPastB = past && !hill && !alley ?Math.Max(LongestInStripPastB, _inStrip[id]) : LongestInStripPastB;
            LongestInStripToB = past ? LongestInStripToB : Math.Max(LongestInStripToB, _inStrip[id]);
            if (_inStrip[id] > 0.5f && _inStrip[id] - GameLoop.Step <= 0.5f)
            {
                Note("strip", id, _game.Crew.StateOf(id) + " as " + _game.Crew.BrainOf(id).Part.Role + " at " + Where(crew.State) + ", Tavi " + Where(tavi));
            }
        }

        // Under the presses, or right before their shutter.
        private bool InHall(in RunnerState runner)
        {
            return runner.Area == AreaId.Zone5 || (runner.Area == AreaId.Plaza4 && _game.Press != null && runner.M > _game.Course.Data(AreaId.Plaza4).go.lineM - 12f);
        }

        private void CheckStand(int id, in CrewView crew, float speed)
        {
            RunnerState state = crew.State;
            bool stands = speed < Standing && state.Mode == RunnerMode.Run && crew.Drawn;
            CrewState what = _game.Crew.StateOf(id);
            bool race = _game.Crew.BrainOf(id).Task == CrewTask.Race;

            // Who stood at its place on a plaza has not stood in the race that begins now.
            _stood[id] = stands && race ? _stood[id] + GameLoop.Step : 0f;
            if (race && SinceGate >= 0f)
            {
                float[] longest = state.Area == AreaId.Zone2 ? LongestInYard : state.Area == AreaId.Zone3 ? LongestOnHill : state.Area == AreaId.Zone4 ? LongestInAlley : InHall(state) ? LongestStandInHall
                    : state.Area == AreaId.Zone6 ? LongestStandInTown : LongestStand;
                longest[(int)what] = Math.Max(longest[(int)what], _stood[id]);
                HeldBack[id] |= !crew.Drawn && speed < Standing && state.Mode == RunnerMode.Run;
            }

            if (stands && what == CrewState.Stretch && state.Area == AreaId.Zone2 && SinceGate >= 0f && race)
            {
                RestM[0] = Math.Min(RestM[0], state.M);
                RestM[1] = Math.Max(RestM[1], state.M);
                float[] mouth = _game.Course.Data(AreaId.Zone2).boxes[1].mouth;
                RestFromMouth = Math.Min(RestFromMouth, Math.Max(mouth[0] - state.U, state.U - mouth[1]));
            }

            bool forbidden = false;
            string name = string.Empty;
            if (stands && state.Area == AreaId.Zone1)
            {
                IslandData island = _game.Course.Data(AreaId.Zone1).islands[state.Deck];
                if (island.returnKey != null && Math.Abs(state.M - island.returnKey[0]) < 0.9f && Math.Abs(state.U - island.returnKey[1]) < 0.9f)
                {
                    forbidden = true;
                    name = "return key";
                }

                // On the take-off row only the short look at the gap is allowed. A new zone brings a new form.
                bool row = state.Deck < 5 && state.M > island.m[1] - RowDepth;
                bool sameForm = _parts[id].Form == _game.Crew.BrainOf(id).Part.Form;
                _onRow[id] = row && sameForm ? _onRow[id] + GameLoop.Step : 0f;
                CrewFormData form = _game.Crew.Roster.Data.forms[_game.Crew.BrainOf(id).Part.Form];
                if (_onRow[id] > form.pause * _game.Crew.Roster[id].pause[0] + 0.25f)
                {
                    Note("row", id, what + " on the take-off row at " + Where(state));
                    _onRow[id] = -10f;
                }
            }
            else
            {
                _onRow[id] = 0f;
            }

            if (stands && CourseMap.IsPlaza(state.Area))
            {
                BankData bank = _game.Course.Data(state.Area).bank;
                float dm = state.M - bank.m;
                float du = state.U - bank.u;
                forbidden = dm * dm + du * du < bank.diameter * bank.diameter * 0.25f;
                name = "Bank key";
            }

            if (stands && state.Area == AreaId.Hall)
            {
                AreaData hall = _game.Course.Data(AreaId.Hall);
                foreach (SpotData bay in hall.bays)
                {
                    if (bay.owner != "crew" && Near(state.Feet, bay.at, 1.8f))
                    {
                        forbidden = true;
                        name = "bay 1";
                    }
                }

                for (int i = 0; i < 2; i++)
                {
                    if (Near(state.Feet, hall.stands[i].at, 2.2f))
                    {
                        forbidden = true;
                        name = "stand " + (i + 1);
                    }
                }

                if (Math.Abs(state.Feet.X) < 3f && state.Feet.Z > -2f && state.Feet.Z < 31f)
                {
                    forbidden = true;
                    name = "runway";
                }
            }

            if (stands && _game.Crew.BrainOf(id).Task == CrewTask.Cheer)
            {
                // Who cheers for Tavi stands neither in him nor between him and the camera.
                V3 him = _game.Tavi.State.Feet;
                double yaw = _game.ViewYaw * Math.PI / 180.0;
                double x = state.Feet.X - him.X, z = state.Feet.Z - him.Z;
                double ahead = x * Math.Sin(yaw) + z * Math.Cos(yaw);
                double beside = Math.Abs(x * Math.Cos(yaw) - z * Math.Sin(yaw));
                bool near = x * x + z * z < NearTavi * NearTavi;
                bool before = ahead < 0.0 && ahead > -CameraBehind && beside < BeforeTavi;
                forbidden |= near || before;
                name = near ? "Tavi's place" : before ? "the way of the camera" : name;
            }

            _still[id] = forbidden ? _still[id] + GameLoop.Step : 0f;
            if (_still[id] > 0.3f)
            {
                Note("place", id, "stands on " + name + " at " + Where(state) + " in " + what);
                _still[id] = -10f;
            }
        }

        private void CheckFall(int id, in RunnerState state)
        {
            bool falling = state.Mode == RunnerMode.Fallen;
            bool scripted = state.Mode == RunnerMode.Scripted;
            CrewPart part = Parts[Math.Max(0, _zone - 1)][id];
            if (falling && !_falling[id] && state.Area == AreaId.Zone7)
            {
                CheckFallOnBridge(id, state);
            }
            else if (falling && !_falling[id] && state.Area != AreaId.Zone1)
            {
                // Off a deck. Only in the alley there is a card for it: the column on it, or a later one when Tavi did not see that one.
                part = _game.Crew.BrainOf(id).Part;
                FellInColumn[id] = _columnOf[id];
                AheadInAlley[id] = state.Feet.Z - _game.Tavi.State.Feet.Z;
                SeenInAlley[id] = _game.Crew.Crew[id].Drawn && CrewSight.InView(_game.Tavi.State, _game.ViewYaw, state);
                bool slip = part.Slip == Slip.Wave || part.Slip == Slip.Weave;
                if (part.Zone != 4 || !slip || part.SlipAt > FellInColumn[id])
                {
                    Note("fall", id, "fell off the deck with card " + part.Slip + " " + part.SlipAt + " as " + part.Role + " in " + _game.Crew.StateOf(id) + " from " + Where(state) + ", Tavi " + Where(_game.Tavi.State));
                }
            }
            else if (falling && !_falling[id] && state.Area == AreaId.Zone1)
            {
                Falls++;
                int gap = state.Deck + 1;
                if (FellAt[id] == 0)
                {
                    FellAt[id] = gap;
                    AheadAtFall[id] = state.Feet.Z - _game.Tavi.State.Feet.Z;
                    SeenAtFall[id] = _game.Crew.Crew[id].Drawn && CrewSight.InView(_game.Tavi.State, _game.ViewYaw, state);
                }

                CrewPart zone1 = Parts[0][id].Zone == 1 ? Parts[0][id] : _game.Crew.BrainOf(id).Part;
                if (zone1.Slip == Slip.None || zone1.SlipAt != gap)
                {
                    Note("fall", id, "fell at gap " + gap + " with card " + zone1.Slip + " " + zone1.SlipAt + " from " + Where(state));
                }
            }

            if (_returning[id] && !scripted && state.Grounded && FellAt[id] > 0)
            {
                CameBack[id] = true;
            }

            _falling[id] = falling;
            _returning[id] = scripted;
            bool tumbles = state.Mode == RunnerMode.KnockedOut && _game.Crew.PlaceOf(id) != CrewPlace.Away;
            if (tumbles && !_tumbles[id])
            {
                KnockOuts++;
                bool yard = state.Area == AreaId.Zone2;
                part = _game.Crew.BrainOf(id).Part;
                if (yard)
                {
                    HitIn[id] = _game.Klonk.Box + 1;
                }

                if (yard && (part.Zone != 2 || part.Slip == Slip.None))
                {
                    Note("hit", id, "hit without a card at " + Where(state) + " as " + part.Role + " in " + _game.Crew.StateOf(id) + ", Tavi " + Where(_game.Tavi.State));
                }
            }

            _tumbles[id] = tumbles;
        }

        // Under the presses: who is hit has a card for it, from its pair on, and who gets out does so before the head lands.
        private void CheckHeads(int id, in CrewView crew)
        {
            PressData press = _game.Press == null ? null : _game.Course.Data(AreaId.Zone5).press;
            bool here = press != null && (crew.State.Area == AreaId.Zone5 || crew.State.Area == AreaId.Plaza5);
            int under = here && crew.State.Area == AreaId.Zone5 ? PressClock.PairAt(press, crew.State.M) : -1;
            bool hit = here && crew.State.Mode == RunnerMode.KnockedOut;
            if (hit && HitUnder[id] == 0)
            {
                CrewPart part = _game.Crew.BrainOf(id).Part;
                HitUnder[id] = under + 1;
                AheadInHall[id] = crew.State.Feet.Z - _game.Tavi.State.Feet.Z;
                SeenInHall[id] = crew.Drawn && CrewSight.InView(_game.Tavi.State, _game.ViewYaw, crew.State);
                if (part.Zone != 5 || (part.Slip != Slip.Shake && part.Slip != Slip.LookUp) || under + 1 < part.SlipAt || under + 1 < 3)
                {
                    Note("press", id, "hit with card " + part.Slip + " " + part.SlipAt + " as " + part.Role + " in " + _game.Crew.StateOf(id) + " at " + Where(crew.State) + ", Tavi " + Where(_game.Tavi.State));
                }
            }

            if (_underPair[id] > 0 && under < 0 && here && !hit && !_game.Press.Shut)
            {
                DangerView danger = default;
                _game.Press.Fill(ref danger);
                NearestLanding = Math.Min(NearestLanding, PressWay.LandsIn(press, danger, _underPair[id] - 1));
            }

            _underPair[id] = hit ? 0 : under + 1;
        }

        // On the belts: a roller hits only who has a card for it, from the block on the card on and never at the first one.
        private void CheckRollers(int id, in CrewView crew)
        {
            BeltClock clock = _game.Belts;
            bool here = clock != null && crew.State.Area == AreaId.Zone6;
            bool hit = here && crew.State.Mode == RunnerMode.KnockedOut;
            if (hit && HitAt[id] == 0)
            {
                // It has moved a step already.
                CrewPart part = _game.Crew.BrainOf(id).Part;
                HitAt[id] = BeltClock.BlockAt(_game.Course.Data(AreaId.Zone6).belts, crew.State.M + 1f) + 1;
                AheadInTown[id] = crew.State.Feet.Z - _game.Tavi.State.Feet.Z;
                SeenInTown[id] = crew.Drawn && CrewSight.InView(_game.Tavi.State, _game.ViewYaw, crew.State);
                if (part.Zone != 6 || part.Slip != Slip.Roller || HitAt[id] < part.SlipAt || HitAt[id] < 2)
                {
                    Note("roller", id, "hit with card " + part.Slip + " " + part.SlipAt + " as " + part.Role + " in " + _game.Crew.StateOf(id) + " at " + Where(crew.State) + ", Tavi " + Where(_game.Tavi.State));
                }
            }

            if (here && crew.State.Mode == RunnerMode.Run && crew.State.Grounded)
            {
                clock.Ride(crew.State, out _, out float ride);
                Helped[id] += ride > 0f ? GameLoop.Step : 0f;
                Hindered[id] += ride < 0f ? GameLoop.Step : 0f;
            }
        }

        // Out of a snow hut and over the line of the wall: Tavi and everybody else are well away from where it steps onto the deck.
        private void CheckDoorstep(int id, in RunnerState tavi, in RunnerState state)
        {
            if (state.Mode != RunnerMode.Scripted || state.Area != AreaId.Zone4 || Math.Abs(state.U) > 0.5f * _game.Course.Data(AreaId.Zone4).width)
            {
                return;
            }

            for (int other = -1; other < Bodies; other++)
            {
                V3 at = other < 0 ? tavi.Feet : _game.Crew.Crew[other].State.Feet;
                bool there = other < 0 || (other != id && _game.Crew.PlaceOf(other) != CrewPlace.Away);
                if (there && Near(at, new[] { state.Feet.X, state.Feet.Z }, DoorstepRoom))
                {
                    Note("doorstep", id, "steps out of its hut beside " + (other < 0 ? "Tavi" : _game.Crew.Roster[other].name) + " at " + Where(state));
                }
            }
        }

        // The number of the fan column at a place, from 1; 0 outside of them.
        private int ColumnAt(V3 at)
        {
            AreaId area = _game.Course.AreaAt(at.Z);
            _game.Course.ToRoad(area, at.X, at.Z, out float m, out _);
            return area == AreaId.Zone4 && _game.Wind != null ? _game.Wind.ColumnAt(m) + 1 : 0;
        }

        // Stands and waves in the wind, weaves over the edge, or falls beside the deck: from the first step of the mistake to the cloud.
        private bool Fails(int id, in CrewView crew)
        {
            return crew.Drawn && crew.State.Area == AreaId.Zone4 && (_game.Crew.StateOf(id) == CrewState.Slip || crew.State.Mode == RunnerMode.Fallen);
        }

        // The powder of zone 1 and the clouds under a deck swallow who falls.
        private bool OnTop(in RunnerState state)
        {
            return (state.Area < AreaId.Zone4 ? state.Feet.Y : OverRoad(state)) > Sunk;
        }

        // A tyre has met it. When Tavi cannot see that, it is gone in the same step, so this looks at where it was before.
        private void CheckTyre(int id, in RunnerState tavi, in CrewView crew)
        {
            if (!_game.Crew.IsKnockedOut(id) || _hitOf[id] || _game.Course.AreaAt(_at[id].Z) != AreaId.Zone3)
            {
                return;
            }

            _game.Course.ToRoad(AreaId.Zone3, _at[id].X, _at[id].Z, out float m, out _);
            HitOnLeg[id] = LegOf(m);
            SeenOnHill[id] = _game.Crew.PlaceOf(id) != CrewPlace.Away && crew.Drawn && CrewSight.InView(tavi, _game.ViewYaw, crew.State);
            if (_parts[id].Zone != 3 || _parts[id].Slip == Slip.None)
            {
                Note(SeenOnHill[id] ? "hit" : "hit-unseen", id, "hit without a card at " + Text(_at[id]) + " as " + _parts[id].Role + " in " + _game.Crew.StateOf(id) + ", Tavi " + Where(tavi));
            }
        }

        // The legs of the hill begin where one reads the rows, less the few metres down which a row drives whoever is too late there. Before
        // the first one nobody makes a mistake.
        private int LegOf(float m)
        {
            float[] reads = _game.Course.Data(AreaId.Zone3).crew.readM;
            int leg = 0;
            while (leg < reads.Length && m > reads[leg] - 8f)
            {
                leg++;
            }

            return leg;
        }

        // Two bodies in one place. Who passes over another in a jump is not inside it.
        private void CheckRoom()
        {
            for (int a = 0; a < Bodies; a++)
            {
                for (int b = a + 1; b < Bodies; b++)
                {
                    int pair = a * Bodies + b;
                    CrewView one = _game.Crew.Crew[a];
                    CrewView two = _game.Crew.Crew[b];
                    float dx = Math.Abs(one.State.Feet.X - two.State.Feet.X);
                    float dz = Math.Abs(one.State.Feet.Z - two.State.Feet.Z);
                    bool tumbles = one.State.Mode == RunnerMode.KnockedOut || two.State.Mode == RunnerMode.KnockedOut;
                    if (!one.Drawn || !two.Drawn || dx >= CrowdedSide || dz >= CrowdedAlong || Math.Abs(OverRoad(one.State) - OverRoad(two.State)) >= OverHead || (tumbles && one.State.Area == AreaId.Zone3))
                    {
                        _inside[pair] = 0f;
                        continue;
                    }

                    bool inside = dx * dx + dz * dz < BodyWidth * BodyWidth;
                    bool bridge = one.State.Area >= AreaId.Zone7;
                    bool town = one.State.Area >= AreaId.Zone6 && !bridge;
                    bool hall = one.State.Area >= AreaId.Zone5 && !town && !bridge;
                    bool alley = one.State.Area >= AreaId.Zone4 && !hall && !town && !bridge;
                    bool onHill = one.State.Area >= AreaId.Zone3 && !alley && !hall && !town && !bridge;
                    Inside += inside && one.State.Area < AreaId.Zone3 ? GameLoop.Step : 0f;
                    InsideOnHill += inside && onHill ? GameLoop.Step : 0f;
                    _inside[pair] = inside ? _inside[pair] + GameLoop.Step : 0f;
                    string where = _game.Crew.Roster[a].name + " and " + _game.Crew.Roster[b].name + " at " + Where(one.State) + " " + _game.Crew.StateOf(a) + "/" + _game.Crew.StateOf(b);
                    if (alley && _inside[pair] > LongestInsideInAlley)
                    {
                        LongestInsideInAlley = _inside[pair];
                        InsideInAlleyAt = where + " at " + _game.Time.ToString("F2", CultureInfo.InvariantCulture) + " s";
                    }

                    if (hall && !tumbles && _inside[pair] > LongestInsideInHall)
                    {
                        LongestInsideInHall = _inside[pair];
                        InsideInHallAt = where + " at " + _game.Time.ToString("F2", CultureInfo.InvariantCulture) + " s";
                    }

                    if (town && !tumbles && _inside[pair] > LongestInsideInTown)
                    {
                        LongestInsideInTown = _inside[pair];
                        InsideInTownAt = where + " at " + _game.Time.ToString("F2", CultureInfo.InvariantCulture) + " s";
                    }

                    if (bridge)
                    {
                        NoteInsideOnBridge(pair, where);
                    }
                    else if (!alley && !hall && !town && _inside[pair] > (onHill ? LongestInsideOnHill : LongestInside))
                    {
                        LongestInsideOnHill = onHill ? _inside[pair] : LongestInsideOnHill;
                        InsideOnHillAt = onHill ? where : InsideOnHillAt;
                        LongestInside = onHill ? LongestInside : _inside[pair];
                        InsideAt = onHill ? InsideAt : where;
                    }

                    float crowded = Flat(one.State.Velocity) < Standing && Flat(two.State.Velocity) < Standing ? GameLoop.Step : 0f;
                    Crowded += crowded;
                    CrowdedPastB += PastB(one.State) && one.State.Area < AreaId.Zone3 ? crowded : 0f;
                    CrowdedOnHill += onHill ? crowded : 0f;
                    CrowdedInAlley += alley ? crowded : 0f;
                    CrowdedInHall += hall ? crowded : 0f;
                    CrowdedInTown += town ? crowded : 0f;
                }
            }
        }

        private float OverRoad(in RunnerState state)
        {
            return state.Feet.Y - _game.Course.RoadY(state.Feet.Z);
        }

        // The yard rule: nobody leaves a box before a ring has locked in it, or before it has waited 6 s for a Tavi who keeps out. In
        // box A the ring is the one of the practice; it locks 0.3 s after Tavi has come into the yard.
        private void CheckYardRule(in RunnerState tavi)
        {
            DangerView danger = _game.Danger;
            bool aimed = _game.Klonk.Stage == KlonkStage.Stomping || _game.Klonk.Stage == KlonkStage.Demo;
            BoxData[] boxes = _game.Course.Data(AreaId.Zone2).boxes;
            int guarded = _game.Klonk.Box;
            bool locks = danger.RingLocked && aimed && !_wasLocked;
            _wasLocked = danger.RingLocked && aimed;
            _lockedIn[guarded] |= locks;
            for (int id = 0; id < Bodies; id++)
            {
                RunnerState state = _game.Crew.Crew[id].State;
                if (_game.Crew.PlaceOf(id) != CrewPlace.Road || state.Area != AreaId.Zone2 || state.Mode != RunnerMode.Run)
                {
                    _boxOf[id] = state.Area == AreaId.Zone2 ? _boxOf[id] : -1;
                    continue;
                }

                int box = 0;
                while (box < boxes.Length && state.M > boxes[box].fence)
                {
                    box++;
                }

                bool inside = box < boxes.Length && state.M >= boxes[box].line;
                SawLock[id, Math.Min(box, 3)] |= inside && locks && box == guarded && danger.Marks[0].M < boxes[box].fence + BehindFence && Reaches(id, state, danger.Marks[0]);
                if (box == _boxOf[id] + 1 && !_placed[id] && _boxOf[id] >= 0 && !_lockedIn[_boxOf[id]] && !_waitedOut[id])
                {
                    Note("yard", id, "leaves box " + (char)('A' + _boxOf[id]) + " before a ring has locked in it, and has not waited 6 s for Tavi, who is at " + Where(tavi));
                }

                bool with = box < boxes.Length && tavi.Area == AreaId.Zone2 && tavi.M >= boxes[box].line && tavi.M < boxes[box].fence;
                _withoutTavi[id] = box != _boxOf[id] || with ? 0f : _withoutTavi[id] + (inside ? GameLoop.Step : 0f);
                _waitedOut[id] = (box == _boxOf[id] && _waitedOut[id]) || _withoutTavi[id] >= WaitsForTavi - 0.1f;
                _boxOf[id] = box;
            }
        }

        // It can be a step inside the ring before the boot lands, with 0.3 s to notice the ring and to get going.
        private bool Reaches(int id, in RunnerState state, in MarkArea ring)
        {
            float dm = state.M - ring.M;
            float du = state.U - ring.U;
            float way = (float)Math.Sqrt(dm * dm + du * du) - ring.Radius;
            return way < SpeedLadder.TopSpeed(_game.Crew.LevelOf(id)) * (ring.TimeLeft / _game.Klonk.Pace - 0.3f);
        }

        private bool PastB(in RunnerState state)
        {
            return state.Area > AreaId.Zone2 || (state.Area == AreaId.Zone2 && state.M > _game.Course.Data(AreaId.Zone2).boxes[1].fence);
        }

        // The ring rule in the boxes: 5 m from a ring that is locked on Tavi, and out of 3 m at the landing. Klonk's practice in box A is
        // no such ring; who stands near it has its own test. A ring in box A comes only for a Tavi who stays there.
        private void CheckRing()
        {
            DangerView danger = _game.Danger;
            if (danger.RingLocked && danger.Marks.Count > 0)
            {
                _ring = danger.Marks[0];
            }

            AreaData yard = _game.Course.Data(AreaId.Zone2);
            bool practises = Math.Abs(_ring.M - yard.practice[0]) < 0.3f && Math.Abs(_ring.U - yard.practice[1]) < 0.3f;
            if (_game.Klonk.LandedNow && !practises)
            {
                for (int id = 0; id < Bodies; id++)
                {
                    RunnerState state = _game.Crew.Crew[id].State;
                    bool card = _parts[id].Zone == 2 && _parts[id].Slip != Slip.None;
                    if (_game.Crew.PlaceOf(id) == CrewPlace.Road && state.Area == AreaId.Zone2 && !card && state.Mode != RunnerMode.KnockedOut)
                    {
                        float distance = FromRing(state);
                        LandedNearest = Math.Min(LandedNearest, distance);
                        if (distance <= _ring.Radius)
                        {
                            Note("landing", id, distance.ToString("F2", CultureInfo.InvariantCulture) + " m from the ring");
                        }
                    }
                }
            }
        }

        private float FromRing(in RunnerState state)
        {
            float dm = state.M - _ring.M;
            float du = state.U - _ring.U;
            return (float)Math.Sqrt(dm * dm + du * du);
        }

        private void CountView(in RunnerState tavi, int view)
        {
            int zone = tavi.Area == AreaId.Zone1 ? 0 : tavi.Area == AreaId.Zone2 ? 1 : tavi.Area == AreaId.Zone3 ? 2 : tavi.Area == AreaId.Zone4 ? 3 : tavi.Area == AreaId.Zone5 ? 4
                : tavi.Area == AreaId.Zone6 ? 5 : tavi.Area == AreaId.Zone7 ? 6 : tavi.Area == AreaId.Zone8 ? 7 : -1;
            if (zone < 0)
            {
                return;
            }

            TimeIn[zone] += GameLoop.Step;
            OneIn[zone] += view > 0 ? GameLoop.Step : 0f;
            TwoIn[zone] += view > 1 ? GameLoop.Step : 0f;
            _nobodyIn[zone] = view > 0 ? 0f : _nobodyIn[zone] + GameLoop.Step;
            NobodyIn[zone] = Math.Max(NobodyIn[zone], _nobodyIn[zone]);
            if (zone > 0)
            {
                return;
            }

            ZoneTime += GameLoop.Step;
            OneInView += view > 0 ? GameLoop.Step : 0f;
            TwoInView += view > 1 ? GameLoop.Step : 0f;
            _nobody = view > 0 ? 0f : _nobody + GameLoop.Step;
            LongestNobody = Math.Max(LongestNobody, _nobody);
        }

        private void Remember()
        {
            for (int id = 0; id < Bodies; id++)
            {
                CrewView crew = _game.Crew.Crew[id];
                _at[id] = crew.State.Feet;
                _drawn[id] = crew.Drawn && _game.Crew.PlaceOf(id) != CrewPlace.Away;
                _place[id] = _game.Crew.PlaceOf(id);
                _parts[id] = _game.Crew.BrainOf(id).Part;
                _level[id] = _game.Crew.LevelOf(id);
                _hitOf[id] = _game.Crew.IsKnockedOut(id);
                _outOf[id] = _hitOf[id] || _game.Crew.ChoiceOf(id) == PlazaChoice.Bank;
            }
        }

        private void Note(string rule, int id, string what)
        {
            Counts.TryGetValue(rule, out int count);
            Counts[rule] = count + 1;
            if (Problems.Count < MostProblems && _seen.Add(rule + id + (rule == "strip" ? _game.Time.ToString("F0", CultureInfo.InvariantCulture) : string.Empty)))
            {
                string who = id < 0 ? "crew" : _game.Crew.Roster[id].name;
                Problems.Add(rule + ": " + Name + " at " + _game.Time.ToString("F2", CultureInfo.InvariantCulture) + " s " + who + " " + what);
            }
        }

        private static bool Near(V3 feet, float[] at, float radius)
        {
            float dx = feet.X - at[0];
            float dz = feet.Z - at[1];
            return dx * dx + dz * dz < radius * radius;
        }

        private static float Flat(V3 velocity)
        {
            return (float)Math.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
        }

        private static string Where(in RunnerState state)
        {
            return state.Area == AreaId.Hall ? Text(state.Feet) : string.Format(CultureInfo.InvariantCulture, "{0} m {1:F1} u {2:F1}", state.Area, state.M, state.U);
        }

        private static string Text(V3 at)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1})", at.X, at.Y, at.Z);
        }
    }
}
