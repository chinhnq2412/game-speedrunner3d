using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>Where one of the eight bodies is. AI_CO_PLAYERS.md section 4, the count rule.</summary>
    public enum CrewPlace
    {
        /// <summary>Not in the world: neither drawn nor simulated.</summary>
        Away,

        /// <summary>In the hall.</summary>
        Hall,

        /// <summary>On the start apron of the next zone.</summary>
        Apron,

        /// <summary>On the road of the zone Tavi is in, its plaza included.</summary>
        Road
    }

    /// <summary>What a co-player chose on a plaza.</summary>
    public enum PlazaChoice
    {
        /// <summary>Not decided.</summary>
        None,

        /// <summary>Stays with its prize.</summary>
        Bank,

        /// <summary>Goes on to the next zone.</summary>
        Go
    }

    /// <summary>
    /// The numbers of the emotes in <see cref="CrewView.Emote"/>. The order is the one of the interface design: UI_DESIGN.md 5,
    /// component crew-emote.
    /// </summary>
    public static class CrewEmote
    {
        /// <summary>No emote.</summary>
        public const int None = 0;

        /// <summary>Greets.</summary>
        public const int Wave = 1;

        /// <summary>Tavi gained a level or banked.</summary>
        public const int Cheer = 2;

        /// <summary>Tavi is back from a knock-out.</summary>
        public const int Phew = 3;

        /// <summary>Tavi was knocked out.</summary>
        public const int Wince = 4;

        /// <summary>It gained a level.</summary>
        public const int Spark = 5;

        /// <summary>It banked.</summary>
        public const int Medal = 6;
    }

    /// <summary>One body of the crew: its motor, its head, its own sparks and where it is.</summary>
    internal sealed class CrewRunner
    {
        private int _level;
        private double _sparks;

        /// <summary>Creates the body.</summary>
        /// <param name="roster">The characters.</param>
        /// <param name="id">Number of the character.</param>
        /// <param name="course">The course.</param>
        public CrewRunner(CrewRoster roster, int id, CourseMap course)
        {
            Id = id;
            Member = roster[id];
            Motion = new RunnerMotion(RunnerMotion.MakeNumbers(), course, () => _level);
            Brain = new CrewBrain(roster, id, course, () => _level);
            Return = new ReturnTimeline(course.Data(AreaId.Zone1) != null ? course.Data(AreaId.Zone1).returnTime : 1.5f);
        }

        /// <summary>Gets the number of the character.</summary>
        public int Id { get; }

        /// <summary>Gets the data of the character.</summary>
        public CrewMemberData Member { get; }

        /// <summary>Gets the motor.</summary>
        public RunnerMotion Motion { get; }

        /// <summary>Gets the head.</summary>
        public CrewBrain Brain { get; }

        /// <summary>Gets the return after a fall, the same class as Tavi's.</summary>
        public ReturnTimeline Return { get; }

        /// <summary>Gets the level.</summary>
        public int Level => _level;

        /// <summary>Gets the sparks since the last level.</summary>
        public double Sparks => _sparks;

        /// <summary>Gets the steps since the start of the game.</summary>
        public long Steps { get; private set; }

        /// <summary>Gets or sets the Medals it banked since the start of the game.</summary>
        public int Medals { get; set; }

        /// <summary>Gets or sets where it is.</summary>
        public CrewPlace Place { get; set; }

        /// <summary>Gets or sets whether it races in the present zone.</summary>
        public bool Starter { get; set; }

        /// <summary>Gets or sets whether it was used in the present zone, as a starter, a later arrival or on the next apron.</summary>
        public bool Used { get; set; }

        /// <summary>Gets or sets whether it was put into the world in this step.</summary>
        public bool Fresh { get; set; }

        /// <summary>Gets or sets whether it takes part at all under the present setting.</summary>
        public bool TakesPart { get; set; }

        /// <summary>Gets or sets whether it runs the road alone while Tavi trains.</summary>
        public bool Own { get; set; }

        /// <summary>Gets or sets whether a danger knocked it out in this run.</summary>
        public bool KnockedOut { get; set; }

        /// <summary>Gets or sets the bars it has left in a zone with beacons.</summary>
        public int Bars { get; set; }

        /// <summary>Gets or sets the number of the last beacon it has passed there, from 1; 0 before the first one.</summary>
        public int Lit { get; set; }

        /// <summary>Gets or sets whether it has lost a bar and comes back at that beacon as soon as nobody sees it.</summary>
        public bool ComesBack { get; set; }

        /// <summary>Gets or sets the seconds for which nobody has been able to see it, since it was put on the road.</summary>
        public float LostFor { get; set; }

        /// <summary>Gets or sets whether it has just ended a run and may begin the next one only after it was out of sight for a while.</summary>
        public bool Rests { get; set; }

        /// <summary>Gets or sets whether Tavi could see it in the present zone.</summary>
        public bool Met { get; set; }

        /// <summary>
        /// Gets or sets whether its card for the next zone is a mistake that Tavi sees only when it starts before him: on the hill, and in the
        /// alley behind it. It is drawn when the zone before that begins.
        /// </summary>
        public bool FailsNext { get; set; }

        /// <summary>Gets or sets what it chose on the plaza.</summary>
        public PlazaChoice Choice { get; set; }

        /// <summary>Gets or sets the seconds until it decides or follows Tavi through the gate; negative while neither is due.</summary>
        public float ChoiceIn { get; set; } = -1f;

        /// <summary>Gets or sets the number of its waiting place on the plaza, -1 for none.</summary>
        public int Slot { get; set; } = -1;

        /// <summary>Gets or sets the seconds until the present activity in the hall ends, and until a start or a comeback.</summary>
        public float Timer { get; set; }

        /// <summary>Gets or sets the level at which the present training ends.</summary>
        public int TrainTo { get; set; }

        /// <summary>Gets or sets the present emote and how long it lasts.</summary>
        public int Emote { get; set; }

        /// <summary>Gets or sets the seconds the emote still shows.</summary>
        public float EmoteLeft { get; set; }

        /// <summary>Gets or sets the seconds until it may greet and cheer again.</summary>
        public float GreetIn { get; set; }

        /// <summary>Gets or sets the seconds until it may cheer again.</summary>
        public float CheerIn { get; set; }

        /// <summary>Gets or sets the stick and button until the next thought.</summary>
        public RunnerInput Input { get; set; }

        /// <summary>Gets the tumble after a knock-out.</summary>
        public CrewTumble Tumble { get; } = new CrewTumble();

        /// <summary>Gets the fall off a deck behind zone 1, the same class as Tavi's.</summary>
        public KnockOutTimeline Drop { get; } = new KnockOutTimeline();

        /// <summary>Gets the way out of a snow hut.</summary>
        public CrewStepOut StepOut { get; } = new CrewStepOut();

        /// <summary>Gives it a level while nobody sees it: the training it did out of sight. It drops no level.</summary>
        /// <param name="level">The level.</param>
        public void TrainOutOfSight(int level)
        {
            if (level > _level)
            {
                _level = level;
                _sparks = 0.0;
            }
        }

        /// <summary>Begins at level 0, as Tavi does after an Overdrive or in a new game. Only there a level drops.</summary>
        /// <param name="newGame">The Medals it has banked are gone too.</param>
        public void BeginAnew(bool newGame)
        {
            _level = 0;
            _sparks = 0.0;
            Medals = newGame ? 0 : Medals;
        }

        /// <summary>Counts a step on a key.</summary>
        /// <param name="gain">Sparks of the step.</param>
        /// <param name="most">The level at which it collects no more. A higher level that it has already stays.</param>
        /// <returns>Levels gained.</returns>
        public int AddStep(double gain, int most)
        {
            Steps++;
            if (_level >= most)
            {
                return 0;
            }

            int before = _level;
            SparkTable.Add(ref _level, ref _sparks, gain);
            if (_level >= most)
            {
                _level = most;
                _sparks = 0.0;
            }

            return _level - before;
        }

        /// <summary>Forgets what it did in the last run.</summary>
        public void Reset()
        {
            Starter = false;
            Used = false;
            Own = false;
            KnockedOut = false;
            Bars = 0;
            Lit = 0;
            ComesBack = false;
            LostFor = 0f;
            Rests = false;
            Met = false;
            FailsNext = false;
            Choice = PlazaChoice.None;
            ChoiceIn = -1f;
            Slot = -1;
            Timer = 0f;
            Emote = CrewEmote.None;
            EmoteLeft = 0f;
            Input = default;
            Brain.ResetWind();
            Brain.StandUp();
            Brain.ForgetsHisSpeed();
            Stop();
        }

        /// <summary>Ends every script that moves it.</summary>
        public void Stop()
        {
            Return.Cancel();
            Tumble.Cancel();
            Drop.Cancel();
            StepOut.Cancel();
        }
    }

    /// <summary>
    /// A co-player who comes out of a snow hut. It walks straight out of the doorway and onto the deck, over the line on which the low wall
    /// holds everybody else.
    /// </summary>
    internal sealed class CrewStepOut
    {
        private const float Speed = 3.5f;

        private V3 _from;
        private V3 _to;
        private float _length;
        private double _time;

        /// <summary>Gets whether it is on this way.</summary>
        public bool Active { get; private set; }

        /// <summary>Gives the seconds for a way of so many metres.</summary>
        /// <param name="way">Metres.</param>
        /// <returns>Seconds.</returns>
        public static float SecondsFor(float way)
        {
            return way / Speed;
        }

        /// <summary>Starts it.</summary>
        /// <param name="from">World point on the floor of the hut.</param>
        /// <param name="to">World point on the deck in front of the doorway.</param>
        public void Begin(V3 from, V3 to)
        {
            _from = from;
            _to = to;
            float dx = to.X - from.X, dz = to.Z - from.Z;

            // Out of a hatch it comes straight up.
            _length = SecondsFor(Math.Max((float)Math.Sqrt(dx * dx + dz * dz), Math.Abs(to.Y - from.Y)));
            _time = 0.0;
            Active = true;
        }

        /// <summary>Stops it.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves the co-player by one fixed step and gives it back to its head on the deck.</summary>
        /// <param name="runner">Its motor.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Drive(RunnerMotion runner, float dt)
        {
            _time += dt;
            float t = Timeline.Share(_time, 0.0, _length);
            float yaw = MotorMath.YawOf(_to.X - _from.X, _to.Z - _from.Z);
            if (t >= 1f)
            {
                Active = false;
                runner.Place(_to, yaw);
                return;
            }

            runner.Script(new V3(_from.X + (_to.X - _from.X) * t, _from.Y + (_to.Y - _from.Y) * t, _from.Z + (_to.Z - _from.Z) * t), yaw, RunnerMode.Scripted, dt);
        }
    }

    /// <summary>
    /// A co-player that is out. The boot makes it bounce over the nearest fence, no faster than it can run; beside the yard it dives into
    /// the snow field, so that nobody sees it vanish. On the hill the tyre bowls it over and takes it along, down the ramp and out of the
    /// picture. A press pops it out sideways to the wall, a roller throws it back there, and there it stays until nobody sees it.
    /// </summary>
    internal sealed class CrewTumble
    {
        private const float Clear = 1.3f;
        private const float Shortest = 0.7f;
        private const float Height = 3.4f;
        private const float IntoTheSnow = 2.8f;

        // On the hill: how long and how high it flies, and the way above the foot of the ramp on which it goes into the snow with the tyre.
        private const float BowledFor = 0.6f;
        private const float BowledHeight = 1.1f;
        private const float SinkFrom = 4f;
        private const float SinkTo = 1.5f;

        // Out from under a press: metres in a second and at least so many seconds, and how high. It stays below the head that has just landed
        // beside it.
        private const float ToWallSpeed = 9f, ShortestToWall = 0.25f, ToWallHeight = 0.5f;

        private AreaData _hill;
        private CourseMap _course;
        private float _m;
        private float _u;
        private float _speed;
        private int _lane;
        private AreaId _area;
        private V3 _from;
        private V3 _to;
        private float _yaw;
        private float _length;
        private float _depth;
        private double _time;
        private bool _toWall;

        /// <summary>Gets whether it is in the air, or lies at the wall of the hall.</summary>
        public bool Active { get; private set; }

        /// <summary>Gets whether a tyre takes it down the hill. It ends as soon as nobody sees it.</summary>
        public bool GoesDown => Active && _hill != null;

        /// <summary>Gets whether a press has thrown it to the wall and it lies there. It ends as soon as nobody sees it.</summary>
        public bool Lies => Active && _toWall && _time >= _length;

        /// <summary>Starts the way down the hill, in front of the tyre.</summary>
        /// <param name="runner">The co-player at the hit.</param>
        /// <param name="hill">Data of the hill it is on.</param>
        /// <param name="course">The course.</param>
        /// <param name="pace">Pace of the dangers: a calm tyre takes it along more slowly.</param>
        public void BeginOnHill(in RunnerState runner, AreaData hill, CourseMap course, float pace)
        {
            _hill = hill;
            _speed = hill.tyres.speed * pace;
            _course = course;
            _area = runner.Area;
            _m = runner.M;
            _u = runner.U;
            _lane = 1;
            while (_lane < hill.lanes.count && Math.Abs(HillShelter.LaneU(hill, _lane) - _u) > hill.lanes.width * 0.5f)
            {
                _lane++;
            }

            _yaw = runner.Yaw;
            _time = 0.0;
            _toWall = false;
            Active = true;
        }

        /// <summary>Starts the way out from under a press: sideways to the nearer wall, where it stays.</summary>
        /// <param name="runner">The co-player at the hit.</param>
        /// <param name="course">The course.</param>
        public void BeginToWall(in RunnerState runner, CourseMap course)
        {
            course.TryWidth(runner.Area, runner.M, out float middle, out float half);
            float u = middle + ((runner.U >= middle ? 1f : -1f) * (half - CourseMap.RunnerRadius));
            _hill = null;
            _from = runner.Feet;
            _to = course.ToWorld(runner.Area, runner.M, u);
            _yaw = runner.Yaw;
            _length = Math.Max(ShortestToWall, Math.Abs(u - runner.U) / ToWallSpeed);
            _time = 0.0;
            _toWall = true;
            Active = true;
        }

        /// <summary>Starts the way back from a roller: over the lip of its slot and to the wall of the rest before it, where it stays.</summary>
        /// <param name="runner">The co-player at the hit.</param>
        /// <param name="course">The course.</param>
        /// <param name="back">Metres back along the road.</param>
        /// <param name="taviU">Where Tavi runs. It rolls to the wall on its own side of him, or to the other one when he runs along that wall.</param>
        public void BeginBack(in RunnerState runner, CourseMap course, float back, float taviU)
        {
            float m = Math.Max(0f, runner.M - back);
            course.TryWidth(runner.Area, m, out float middle, out float half);
            float wall = half - CourseMap.RunnerRadius;
            float side = runner.U >= taviU ? 1f : -1f;
            side = wall - (side * (taviU - middle)) < CrewSight.StripHalf ? -side : side;
            float u = middle + (side * wall);
            _hill = null;
            _from = runner.Feet;
            _to = course.ToWorld(runner.Area, m, u);
            _yaw = runner.Yaw;
            float dx = _to.X - _from.X, dz = _to.Z - _from.Z;
            _length = Math.Max(ShortestToWall, (float)Math.Sqrt((dx * dx) + (dz * dz)) / ToWallSpeed);
            _time = 0.0;
            _toWall = true;
            Active = true;
        }

        /// <summary>Starts the tumble in the yard.</summary>
        /// <param name="runner">The co-player at the hit.</param>
        /// <param name="yard">Data of the yard.</param>
        /// <param name="course">The course.</param>
        /// <param name="speed">Its level speed.</param>
        /// <param name="tavi">Tavi. A fence hides the landing only from below it.</param>
        /// <param name="taviSpeed">The top speed of Tavi.</param>
        /// <param name="fence">The camera looks along the road, so a fence can hide the landing at all.</param>
        public void Begin(in RunnerState runner, AreaData yard, CourseMap course, float speed, in RunnerState tavi, float taviSpeed, bool fence)
        {
            float half = yard.width * 0.5f + Clear;
            float side = half - Math.Abs(runner.U);
            float u = runner.U >= 0f ? half : -half;
            float m = runner.M;
            _depth = IntoTheSnow;
            foreach (BoxData box in yard.boxes)
            {
                float ahead = box.fence + Clear - runner.M;
                bool solid = runner.U < box.mouth[0] || runner.U > box.mouth[1];
                bool nearer = fence && solid && ahead > Clear && ahead < side && (yard.closedAt <= 0f || box.fence < yard.closedAt);

                // Tavi can be through the mouth by then, and he would see it vanish on the open floor behind the fence. The snow hides it
                // from everywhere.
                float his = tavi.Feet.Z + (taviSpeed * LandsIn(ahead, speed));
                if (nearer && his < course.ToWorld(AreaId.Zone2, box.fence, runner.U).Z)
                {
                    side = ahead;
                    u = runner.U;
                    m = runner.M + ahead;
                    _depth = 0f;
                }
            }

            _hill = null;
            _toWall = false;
            _from = runner.Feet;
            _to = course.ToWorld(AreaId.Zone2, m, u);
            _yaw = runner.Yaw;
            _length = LandsIn(side, speed);
            _time = 0.0;
            Active = true;
        }

        // Seconds in the air for so many metres.
        private static float LandsIn(float way, float speed)
        {
            return Math.Max(Shortest, way / speed * 1.02f);
        }

        /// <summary>Stops it.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves the co-player by one fixed step.</summary>
        /// <param name="runner">Its motor.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <returns>True in the step in which it is behind the fence, or in the snow at the foot of the hill.</returns>
        public bool Drive(RunnerMotion runner, float dt)
        {
            _time += dt;
            if (_hill != null)
            {
                return DriveDown(runner, dt);
            }

            float t = Timeline.Share(_time, 0.0, _length);
            if (_toWall)
            {
                float up = _from.Y + (_to.Y - _from.Y) * t + 4f * ToWallHeight * t * (1f - t);
                runner.Script(new V3(_from.X + (_to.X - _from.X) * t, up, _from.Z + (_to.Z - _from.Z) * t), _yaw, RunnerMode.KnockedOut, dt);
                return false;
            }

            float y = _from.Y * (1f - t) + 4f * Height * t * (1f - t) - _depth * t * t;
            var feet = new V3(_from.X + (_to.X - _from.X) * t, y, _from.Z + (_to.Z - _from.Z) * t);
            runner.Script(feet, _yaw, RunnerMode.KnockedOut, dt);
            Active = t < 1f;
            return !Active;
        }

        // As fast as the tyre behind it, over the roofs of its lane too, and into the snow where the tyre goes.
        private bool DriveDown(RunnerMotion runner, float dt)
        {
            float m = _m - _speed * (float)_time;
            float t = Timeline.Share(_time, 0.0, BowledFor);
            float sunk = Math.Max(0f, Math.Min(1f, (_hill.ramp.from + SinkFrom - m) / (SinkFrom - SinkTo)));
            V3 ground = _course.ToWorld(_area, m, _u);
            float y = ground.Y + 4f * BowledHeight * t * (1f - t) + HillShelter.RideOver(_hill, _lane, m) - IntoTheSnow * sunk * sunk;
            runner.Script(new V3(ground.X, y, ground.Z), _yaw, RunnerMode.KnockedOut, dt);
            Active = sunk < 1f;
            return !Active;
        }
    }
}
