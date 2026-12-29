using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What a co-player is doing. AI_CO_PLAYERS.md sections 5.1 and 6.2.</summary>
    public enum CrewState
    {
        /// <summary>Stands.</summary>
        Idle,

        /// <summary>Walks to a place in the hall.</summary>
        Walk,

        /// <summary>Trains in the Spin Ring of a bay.</summary>
        Ring,

        /// <summary>Runs the Charge Loop.</summary>
        Loop,

        /// <summary>Warms up on the start apron.</summary>
        Apron,

        /// <summary>Runs.</summary>
        Run,

        /// <summary>Stands before a danger and looks.</summary>
        Read,

        /// <summary>Jumps, or goes round a danger.</summary>
        Act,

        /// <summary>Makes the mistake of its card.</summary>
        Slip,

        /// <summary>Goes by Tavi or a slower co-player at the side.</summary>
        Pass,

        /// <summary>Lets Tavi through.</summary>
        Yield,

        /// <summary>Far ahead: stands, looks back and waves.</summary>
        WaitUp,

        /// <summary>Behind the last fence of this build: stands and looks back.</summary>
        Stretch,

        /// <summary>On a script, or away.</summary>
        Out,

        /// <summary>Sits at the side of a rest and looks at Tavi.</summary>
        Sit
    }

    /// <summary>What the director asks a brain to do. How it gets there is the brain's own business.</summary>
    public enum CrewTask
    {
        /// <summary>Go to the spot and stand there.</summary>
        Stand,

        /// <summary>Go to the spot and jog round it.</summary>
        WarmUp,

        /// <summary>Go to the bay and spin.</summary>
        Ring,

        /// <summary>Run the Charge Loop.</summary>
        Loop,

        /// <summary>Run the road towards the next arch.</summary>
        Race,

        /// <summary>Come to Tavi, who has banked, and stand there. His run is over, so no strip has to stay free for him.</summary>
        Cheer,

        /// <summary>Go to the spot at the side of a rest and sit down there.</summary>
        Sit
    }

    /// <summary>
    /// The head of one co-player. Ten times a second it looks at what a player sees and returns a stick and a button, nothing else:
    /// it cannot set a place, a speed or a level. Its mistakes are wrong inputs. UNITY_PLAN.md section 5.
    /// </summary>
    public sealed partial class CrewBrain
    {
        /// <summary>Fixed steps between two thoughts.</summary>
        public const int StepsPerThought = 6;

        private const float Thought = StepsPerThought / 60f;
        private const float NearMargin = 0.5f;
        private const float HoldMargin = 0.9f;
        private const float StripMargin = 0.35f;
        private const float StripLeast = 0.03f;
        private const float AlongSpace = 2.5f;
        private const float SideSpace = 1.5f;
        private const float EdgeMargin = 1f;
        private const float StandingSpeed = 0.6f;
        private const float NoticeTime = 0.45f;
        private const float Braking = 80f;
        private const float SideBraking = 50f;
        private const float TurnPush = 0.02f;

        private readonly CrewMemberData _member;
        private readonly CrewFormData[] _forms;
        private readonly CourseMap _map;
        private readonly Func<int> _level;
        private readonly RunnerInput _still = default;
        private readonly bool _longestLook = true;
        private CrewPart _part;
        private IReadOnlyList<CrewView> _crew;
        private float _top;
        private float _speed;
        private float _ahead;
        private float _near;
        private float _taviTop;
        private float _taviStands;
        private float _taviDown;
        private float _clock;
        private int _side = 1;

        /// <summary>Creates a brain.</summary>
        /// <param name="roster">The characters, for habits and forms.</param>
        /// <param name="id">Number of the character.</param>
        /// <param name="map">The course.</param>
        /// <param name="level">Its own speed level.</param>
        public CrewBrain(CrewRoster roster, int id, CourseMap map, Func<int> level)
        {
            if (roster == null)
            {
                throw new ArgumentNullException(nameof(roster));
            }

            _member = roster[id];
            _forms = roster.Data.forms;
            _map = map ?? throw new ArgumentNullException(nameof(map));
            _hills = HillBeat.Of(map);
            _hill = _hills[Road.NumberOf(AreaId.Zone3)];
            _rows = _hill.Rows;
            NoteBeats(map);
            _files = new CrewFiles(map);
            _beltRoads = BeltRoad.Of(map);
            _wind = map.Data(AreaId.Zone4)?.wind;
            _waitsAlways = _wind != null && _member.letOnePass > WaitsAbove && !string.Equals(_member.slips[AlleyCard], nameof(Slip.Weave), StringComparison.OrdinalIgnoreCase);
            _level = level ?? throw new ArgumentNullException(nameof(level));
            _part.Id = id;
            _part.Form = Math.Min(1, _forms.Length - 1);
            for (int other = 0; other < CrewRoster.Count; other++)
            {
                _longestLook &= other == id || roster[other].pause[2] < _member.pause[2];
            }
        }

        /// <summary>Gets what the co-player is doing.</summary>
        public CrewState State { get; private set; }

        /// <summary>Gets what the director asked for.</summary>
        public CrewTask Task { get; private set; }

        /// <summary>Gets the seconds it has been standing in its present state.</summary>
        public float StoodFor { get; private set; }

        /// <summary>Gets whether it stands in its bay and wants the Spin Ring. The director presses the button for it.</summary>
        public bool WantsRing { get; private set; }

        /// <summary>Gets whether it has reached the spot of its task.</summary>
        public bool AtSpot { get; private set; }

        /// <summary>Gets what was drawn for the present zone.</summary>
        public CrewPart Part => _part;

        private CrewFormData Form => _forms[_part.Form];

        /// <summary>Gives it the draw of a zone.</summary>
        /// <param name="part">The part.</param>
        /// <param name="side">Side of the road it likes: 1 left, -1 right.</param>
        public void BeginZone(in CrewPart part, int side)
        {
            _part = InBeat(part);
            _side = side < 0 ? -1 : 1;
            _clock = part.Dice;
            _taviTop = SpeedLadder.TopSpeed(0);
            ResetIslands();
            ResetYard();
            ResetHill();
            ResetWind();
            ResetBelts();
            ResetFade();
            _heRested = false;
            _goes = false;
            _standsBefore = float.MinValue;

            // Its last mistake is over: else it would come out of a hut in that pose. The zones before 8 play step for step as they always did.
            State = part.Zone >= 8 && State == CrewState.Slip ? CrewState.Idle : State;
        }

        /// <summary>
        /// Gives it the draw of the next zone while it is still on its way through one before. What it does there stays as it is: only
        /// the zone of the draw starts afresh.
        /// </summary>
        /// <param name="part">The part.</param>
        public void ChangePart(in CrewPart part)
        {
            _part = InBeat(part);
            if (part.Zone == 2)
            {
                ResetYard();
            }

            if (part.Zone <= 3)
            {
                // With the draw of a later zone it may be on the hill itself.
                ResetHill();
            }

            ResetWind();
        }

        /// <summary>
        /// Tells whether it can stop now and start again later. In front of a gap it cannot once it is nearer to the lip than its way
        /// to stop and its run-up: it would slide off, or jump too short from there. In a wind column the next gust would take it along, under a press
        /// the head would land on it, a belt would carry it into the roller, and a road that falls would go from under it.
        /// </summary>
        /// <param name="self">Its own state.</param>
        /// <returns>False in the last moment before a jump, in a wind column, under a press, on a belt, right before one of them, and on a road that falls.</returns>
        public bool CanStop(in RunnerState self)
        {
            FadeClock fade = _map.FadeOf(self.Area);
            if (fade != null)
            {
                int section = fade.SectionAt(self.M);
                bool falls = section >= 0 && fade.IsAwake(section);
                if (falls || _hills[Road.NumberOf(self.Area)] == null)
                {
                    return !falls;
                }
            }

            if (InAlley(self))
            {
                return WindClock.ColumnAt(_wind, self.M) < 0 && WindClock.ColumnAt(_wind, self.M + (self.Velocity.Z * self.Velocity.Z / (2f * Braking)) + StopsBefore) < 0;
            }

            PressData press = PressesHere(self);
            if (press != null)
            {
                return StopsInRest(self, press);
            }

            SwingData swings = SwingsHere(self);
            if (swings != null)
            {
                return StopsOffGroups(self, swings);
            }

            BeltRoad belts = BeltsAt(self.Area);
            if (belts != null)
            {
                return StopsOffBelts(self, belts, StopWay());
            }

            IslandData[] islands = self.Area == AreaId.Zone1 ? _map.Data(AreaId.Zone1).islands : null;
            if (islands == null || self.Deck + 1 >= islands.Length)
            {
                return true;
            }

            float squared = self.Velocity.X * self.Velocity.X + self.Velocity.Z * self.Velocity.Z;
            return self.M + squared / (2f * Braking) < islands[Math.Max(0, self.Deck)].m[1] - RunUpFromRest;
        }

        /// <summary>Sends it onto the road.</summary>
        public void Race()
        {
            Task = CrewTask.Race;
            AtSpot = false;
            WantsRing = false;
        }

        /// <summary>
        /// Decides for the next tenth of a second.
        /// </summary>
        /// <param name="self">Its own state.</param>
        /// <param name="tavi">Tavi.</param>
        /// <param name="crew">Everybody of the crew, itself included.</param>
        /// <param name="danger">The dangers as everybody sees them.</param>
        /// <param name="course">The ground.</param>
        /// <returns>The stick and the button. JumpPressed counts for one fixed step.</returns>
        public RunnerInput Think(in RunnerState self, in RunnerState tavi, IReadOnlyList<CrewView> crew, in DangerView danger, ICourse course)
        {
            return ThinkWith(self, Expected(tavi), crew, danger, course);
        }

        // Tavi in the powder is thought of on the return key: everybody knows where one climbs out.
        private RunnerState Expected(in RunnerState tavi)
        {
            bool sunk = tavi.Area == AreaId.Zone1 && (tavi.Mode == RunnerMode.Fallen || tavi.Mode == RunnerMode.Scripted);
            if (!sunk)
            {
                _taviDown = 0f;
                return tavi;
            }

            _taviDown += Thought;

            RunnerState back = tavi;
            back.Feet = _map.ReturnPoint(tavi.Deck, tavi.M);
            back.Velocity = default;
            _taviStands = 0f;
            _map.ToRoad(AreaId.Zone1, back.Feet.X, back.Feet.Z, out back.M, out back.U);
            return back;
        }

        private RunnerInput ThinkWith(in RunnerState self, in RunnerState tavi, IReadOnlyList<CrewView> crew, in DangerView danger, ICourse course)
        {
            _crew = crew;
            _danger = danger;
            _ringCount = 0;
            _plans.Clear(_part.Id);
            _clock += Thought;
            _top = SpeedLadder.TopSpeed(_level());
            _speed = (float)Math.Sqrt(self.Velocity.X * self.Velocity.X + self.Velocity.Z * self.Velocity.Z);
            _ahead = self.Feet.Z - tavi.Feet.Z;
            _near = CrewSight.BackOf(tavi) - CrewSight.HiddenWithin + NearMargin;
            _wayOut = InsideStrip(self.U, LineOf(tavi), CrewSight.StripHalf + StripMargin) ? _wayOut : 0;
            _taviTop = Math.Max(_taviTop, tavi.Velocity.Z);
            _taviStands = Math.Abs(tavi.Velocity.Z) < 1f ? _taviStands + Thought : 0f;
            WatchHisSpeed(tavi);
            CrewState before = State;
            RunnerInput input = Decide(self, InTheWind(tavi), danger, course);
            input = WindAt(self) != null ? Lean(self, input) : input;
            StoodFor = State == before && _speed < StandingSpeed ? StoodFor + Thought : 0f;
            return input;
        }

        private RunnerInput Decide(in RunnerState self, in RunnerState tavi, in DangerView danger, ICourse course)
        {
            if (self.Mode == RunnerMode.Scripted || self.Mode == RunnerMode.KnockedOut || self.Mode == RunnerMode.Fallen)
            {
                State = self.Mode == RunnerMode.Fallen ? CrewState.Slip : CrewState.Out;
                return _still;
            }

            if (Task == CrewTask.Sit)
            {
                return ThinkSit(self, tavi);
            }

            SwingData swings = SwingsHere(self);
            if (swings != null && (Task == CrewTask.Race || HasGroupsBefore(self, swings)))
            {
                return ThinkSwings(self, tavi, swings, Task != CrewTask.Race);
            }

            if (swings != null && DeckAt(self) == null)
            {
                return GoesToPlace(self, tavi, swings, ThinkTask(self, tavi));
            }

            PressData press = PressesHere(self);
            if (Task != CrewTask.Race)
            {
                // Under the last heads it already has its place on the plaza: first it gets out. On the belts nobody stands either.
                bool belts = BeltsAt(self.Area) != null && !StopsOffBelts(self, BeltsAt(self.Area), StopWay());
                return belts ? ThinkBelts(self, tavi, BeltsAt(self.Area)) : press != null && UnderHeads(self, press) ? ThinkPresses(self, tavi, press) : ThinkTask(self, tavi);
            }

            switch (self.Area)
            {
                case AreaId.Hall:
                    State = CrewState.Run;
                    return OutOfHall(self, tavi);
                case AreaId.Zone1:
                    return ThinkIslands(self, tavi);
                case AreaId.Zone2:
                    return ThinkYard(self, tavi, danger);
                case AreaId.Zone3:
                    return ThinkHill(self, tavi, danger);
                default:
                    State = CrewState.Run;
                    return Climbs(self) ? ThinkHill(self, tavi, danger)
                        : press != null ? ThinkPresses(self, tavi, press)
                        : OnBelts(self) ? ThinkBelts(self, tavi, BeltsAt(self.Area))
                        : InAlley(self) ? ThinkAlley(self, tavi) : OnLaterRoad(self.Area) ? ThinkLane(self, tavi, false) : OverPlaza(self, tavi);
            }
        }

        // ---- the stick

        // A push in a direction; share is the part of the stick.
        private static RunnerInput Push(float dx, float dz, float share)
        {
            float length = (float)Math.Sqrt(dx * dx + dz * dz);
            if (length < 1e-4f || share <= 0f)
            {
                return default;
            }

            share = Math.Min(1f, share) / length;
            return new RunnerInput { MoveX = dx * share, MoveZ = dz * share };
        }

        // A push towards a point that ends on it: the last tenth of a second covers only the way that is left.
        private RunnerInput Towards(in RunnerState self, float x, float z, float share)
        {
            float dx = x - self.Feet.X;
            float dz = z - self.Feet.Z;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            return Push(dx, dz, Math.Min(share, distance / (_top * Thought * 1.5f)));
        }

        // Stands and turns to a heading. The stick turns a runner only while it is pushed, so this is a touch of it.
        private static RunnerInput Face(in RunnerState self, float yaw)
        {
            float off = (yaw - self.Yaw) % 360f;
            off = off > 180f ? off - 360f : off < -180f ? off + 360f : off;
            if (Math.Abs(off) < 8f)
            {
                return default;
            }

            double angle = yaw * Math.PI / 180.0;
            return new RunnerInput { MoveX = (float)Math.Sin(angle) * TurnPush, MoveZ = (float)Math.Cos(angle) * TurnPush };
        }

        private static float YawTo(in RunnerState self, float x, float z)
        {
            return (float)(Math.Atan2(x - self.Feet.X, z - self.Feet.Z) * 180.0 / Math.PI);
        }

        // Metres a runner needs to stop.
        private float StopWay()
        {
            return _speed * _speed / (2f * Braking);
        }

        // A run along the road that also reaches a line beside it: u of the line, and the share of the stick.
        private RunnerInput Along(in RunnerState self, float u, float share)
        {
            float side = Aside(self, u, _top * share * 0.75f);
            float forward = (float)Math.Sqrt(Math.Max(0f, _top * share * _top * share - side * side));
            forward = Math.Min(forward, ForwardLeft(self, side));
            return Push(side, forward, (float)Math.Sqrt(side * side + forward * forward) / _top);
        }

        // The motor turns the velocity straight towards the wished one. A quick runner that has to take back a side step and get
        // faster at the same time would spend nearly all of its push on the speed and slide off the side of an island. So the
        // side comes first, and the speed gets what is left of the push of one thought.
        private static float ForwardLeft(in RunnerState self, float side)
        {
            float change = self.Velocity.X - side;
            if (change * self.Velocity.X <= 0f)
            {
                return float.MaxValue;
            }

            float push = (self.Grounded ? KitDefaults.GroundAcceleration : KitDefaults.AirAcceleration) * Thought;
            return Math.Max(0f, self.Velocity.Z) + (float)Math.Sqrt(Math.Max(0f, push * push - change * change));
        }

        // The same with a runner in front: the side step is quick, only the way along the road is slowed down.
        private RunnerInput AlongBehind(in RunnerState self, float u, float share, float aside = 0.75f)
        {
            float side = Aside(self, u, _top * aside);
            float forward = Math.Min(_top * share, (float)Math.Sqrt(_top * _top - side * side));
            return Push(side, forward, (float)Math.Sqrt(side * side + forward * forward) / _top);
        }

        // Only to the side, for a runner that waits for Tavi.
        private RunnerInput Beside(in RunnerState self, float u)
        {
            return Math.Abs(u - self.U) < 0.05f ? default : Push(self.U - u, 0f, Math.Abs(Aside(self, u, _top)) / _top);
        }

        // Speed along X towards a line beside the runner: at most what it can take back before it gets there, one thought later.
        private static float Aside(in RunnerState self, float u, float most)
        {
            const float Back = SideBraking * Thought;
            float way = Math.Abs(u - self.U);
            float speed = Math.Min(most, Math.Min(way / (Thought * 1.5f), (float)Math.Sqrt(Back * Back + 2f * SideBraking * way) - Back));
            return u > self.U ? -speed : speed;
        }

        // ---- Tavi and the others

        // A Tavi who is knocked out needs no way any more.
        private static bool OnRoad(in RunnerState tavi)
        {
            return tavi.Mode != RunnerMode.KnockedOut && (tavi.Area != AreaId.Hall || tavi.Feet.Z > HallEnd);
        }

        // From where it is drawn to a little more than 15 m ahead: here the strip in front of Tavi is Tavi's.
        private bool BesideTavi(in RunnerState tavi)
        {
            return OnRoad(tavi) && _ahead > -_near && _ahead < CrewSight.StripAhead + 1.5f + Notice(tavi);
        }

        // On the islands it has to stop a look or a wave first, so it makes room the sooner the quicker Tavi comes. Metres.
        private static float Notice(in RunnerState tavi)
        {
            return tavi.Area == AreaId.Zone1 ? Math.Max(0f, tavi.Velocity.Z) * NoticeTime : 0f;
        }

        // The line that Tavi takes a third of a second from now.
        private static float LineOf(in RunnerState tavi)
        {
            float drift = -tavi.Velocity.X * 0.3f;
            return tavi.U + Math.Max(-1.2f, Math.Min(1.2f, drift));
        }

        private static bool InsideStrip(float u, float line, float half)
        {
            return Math.Abs(u - line) < half;
        }

        // The nearest place to a wished line that leaves Tavi's strip free, on one side of it. The margin is given up before the
        // side is.
        private static bool TryBeside(float wish, float line, float strip, int side, float low, float high, out float u)
        {
            float edge = side > 0 ? high : low;
            float room = (edge - line) * side;
            float wide = Math.Min(room, strip + StripMargin);
            float from = side > 0 ? Math.Max(low, line + wide) : low;
            float to = side > 0 ? high : Math.Min(high, line - wide);
            u = Math.Max(from, Math.Min(to, wish));
            return room >= strip + StripLeast;
        }

        // Someone slower on the same line and close in front. A runner in the air does not count.
        private bool TryBlocker(in RunnerState self, float u, out RunnerState blocker, out float gap, bool unseen = false)
        {
            blocker = default;
            gap = float.MaxValue;
            for (int i = 0; i < _crew.Count; i++)
            {
                CrewView other = _crew[i];
                if ((!other.Drawn && !(unseen && _plans.IsOnDeck(other.Id))) || other.Id == _part.Id || !other.State.Grounded || other.State.Area != self.Area)
                {
                    continue;
                }

                float along = other.State.Feet.Z - self.Feet.Z;
                bool first = along > 0.05f || (along >= -0.05f && other.Id < _part.Id);
                if (first && along < gap && along < AlongSpace + _speed * 0.2f && Math.Abs(other.State.U - u) < SideSpace)
                {
                    gap = along;
                    blocker = other.State;
                }
            }

            return gap < float.MaxValue;
        }

        // The share of the stick that keeps 2.5 m to the one in front.
        private float FollowShare(in RunnerState blocker, float gap)
        {
            float speed = blocker.Velocity.Z + (gap - AlongSpace) * 3f;
            return Math.Max(0f, Math.Min(1f, speed / _top));
        }

        // Behind Tavi with no way past: so far back that the camera hides it.
        private float BehindShare(in RunnerState tavi)
        {
            float speed = Math.Max(0f, tavi.Velocity.Z) + (-_near - HoldMargin - _ahead) * 3f;
            return Math.Max(0f, Math.Min(1f, speed / _top));
        }
    }
}
