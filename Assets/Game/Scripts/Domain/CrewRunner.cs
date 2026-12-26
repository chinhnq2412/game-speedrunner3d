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

        /// <summary>Gives it a level while nobody sees it: the training it did out of sight. A level never drops.</summary>
        /// <param name="level">The level.</param>
        public void TrainOutOfSight(int level)
        {
            if (level > _level)
            {
                _level = level;
                _sparks = 0.0;
            }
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
            Choice = PlazaChoice.None;
            ChoiceIn = -1f;
            Slot = -1;
            Timer = 0f;
            Emote = CrewEmote.None;
            EmoteLeft = 0f;
            Input = default;
            Return.Cancel();
            Tumble.Cancel();
        }
    }

    /// <summary>
    /// A co-player that the boot has hit: it bounces over the nearest fence, no faster than it can run, and is out. Beside the
    /// yard it dives into the snow field, so that nobody sees it vanish.
    /// </summary>
    internal sealed class CrewTumble
    {
        private const float Clear = 1.3f;
        private const float Shortest = 0.7f;
        private const float Height = 3.4f;
        private const float IntoTheSnow = 2.8f;

        private V3 _from;
        private V3 _to;
        private float _yaw;
        private float _length;
        private float _depth;
        private double _time;

        /// <summary>Gets whether it is in the air.</summary>
        public bool Active { get; private set; }

        /// <summary>Starts the tumble.</summary>
        /// <param name="runner">The co-player at the hit.</param>
        /// <param name="yard">Data of the yard.</param>
        /// <param name="course">The course.</param>
        /// <param name="speed">Its level speed.</param>
        public void Begin(in RunnerState runner, AreaData yard, CourseMap course, float speed)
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
                if (solid && ahead > Clear && ahead < side && (yard.closedAt <= 0f || box.fence < yard.closedAt))
                {
                    side = ahead;
                    u = runner.U;
                    m = runner.M + ahead;
                    _depth = 0f;
                }
            }

            _from = runner.Feet;
            _to = course.ToWorld(AreaId.Zone2, m, u);
            _yaw = runner.Yaw;
            _length = Math.Max(Shortest, side / speed * 1.02f);
            _time = 0.0;
            Active = true;
        }

        /// <summary>Stops it.</summary>
        public void Cancel()
        {
            Active = false;
        }

        /// <summary>Moves the co-player by one fixed step.</summary>
        /// <param name="runner">Its motor.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <returns>True in the step in which it is behind the fence.</returns>
        public bool Drive(RunnerMotion runner, float dt)
        {
            _time += dt;
            float t = Timeline.Share(_time, 0.0, _length);
            float y = _from.Y * (1f - t) + 4f * Height * t * (1f - t) - _depth * t * t;
            var feet = new V3(_from.X + (_to.X - _from.X) * t, y, _from.Z + (_to.Z - _from.Z) * t);
            runner.Script(feet, _yaw, RunnerMode.KnockedOut, dt);
            Active = t < 1f;
            return !Active;
        }
    }
}
