using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// Decides which co-players are where, asks their heads for a stick and a button, and moves them with the same motor as Tavi.
    /// It reads Tavi, the saved game and the dangers and writes none of them. UNITY_PLAN.md section 5.
    /// </summary>
    public sealed partial class CrewDirector : ICrewDirector
    {
        private const float EmoteTime = 1.2f;
        private const float GreetWithin = 4f;
        private const float GreetAgain = 20f;
        private const float CheerWithin = 12f;
        private const float CheerAgain = 10f;
        private const float WelcomeWithin = 20f;
        private const float PositionOnlyBehind = 10f;
        private const float HoldsWithin = 1f;
        private const float HoldsFrom = 5f;
        private const int MostDrawn = 7;
        private const int NearRunners = 3;

        private readonly CrewRoster _roster;
        private readonly CrewDeck _deck;
        private readonly CourseMap _course;
        private readonly Func<ProgressData> _progress;
        private readonly IReadOnlyList<DangerClock> _dangers;
        private readonly HallPlanner _planner;
        private readonly CrewCover _cover;
        private readonly CrewPlans _plans = new CrewPlans();
        private readonly ArchRace _race = new ArchRace();
        private readonly CrewRunner[] _runners = new CrewRunner[CrewRoster.Count];
        private readonly CrewView[] _views = new CrewView[CrewRoster.Count];
        private readonly float[] _distances = new float[CrewRoster.Count];
        private readonly int[] _nearest = new int[CrewRoster.Count];
        private readonly List<int> _starters = new List<int>(CrewRoster.Starters);
        private readonly List<int> _ranWith = new List<int>(NearRunners);
        private readonly CrewPart[] _parts = new CrewPart[CrewRoster.Starters];
        private readonly Func<int, bool> _inHall;
        private RunnerState _tavi;
        private RunnerMode _taviMode;
        private CrewDraw _draw;
        private int _run;
        private int _zone;
        private int _mode;
        private int _taviLevel;
        private int _emoteOf = -1;
        private int _step;
        private bool _ended;
        private bool _begun;

        /// <summary>Creates the crew. Nobody is in the world until the hall opens.</summary>
        /// <param name="data">The content of crew.json.</param>
        /// <param name="course">The course.</param>
        /// <param name="progress">Gives the saved game: Tavi's level and gear and the crew setting. It is only read.</param>
        /// <param name="dangers">The danger clocks, asked whom they hit. They never hear of the crew.</param>
        public CrewDirector(CrewData data, CourseMap course, Func<ProgressData> progress, IReadOnlyList<DangerClock> dangers)
        {
            _roster = new CrewRoster(data);
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _progress = progress ?? throw new ArgumentNullException(nameof(progress));
            _dangers = dangers ?? throw new ArgumentNullException(nameof(dangers));
            _deck = new CrewDeck(_roster, course.Data(AreaId.Zone1).crew.firstVisit);
            _planner = new HallPlanner(course.Data(AreaId.Hall));
            _cover = new CrewCover(course);
            _inHall = id => _runners[id].Place == CrewPlace.Hall;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                _runners[id] = new CrewRunner(_roster, id, course);
                CrewRunner runner = _runners[id];
                runner.Brain.Share(_plans);
                runner.Motion.Bodies = _dangers;
                runner.Motion.Stepped += () => OnStep(runner);
                _views[id].Id = id;
                _views[id].Pair = runner.Member.pair;
            }
        }

        /// <inheritdoc/>
        public event Action<CrewPlacement> Placed;

        /// <inheritdoc/>
        public IReadOnlyList<CrewView> Crew => _views;

        /// <summary>Gets the characters.</summary>
        public CrewRoster Roster => _roster;

        /// <summary>Gets the races to the arches with the order of the crossings.</summary>
        public ArchRace Race => _race;

        /// <summary>Gets or sets the heading of the camera in degrees. The director brings nobody into the picture from nowhere.</summary>
        public float ViewYaw { get; set; }

        /// <summary>Gets the starters of the present zone in the order front, pace, quick, chase, fifth.</summary>
        public IReadOnlyList<int> Starters => _starters;

        /// <summary>
        /// Gets the co-players for the crew row of the result panel: the three nearest at the end of the run, in roster order; one
        /// with the setting "A few". Empty before the run has ended.
        /// </summary>
        public IReadOnlyList<int> RanWith => _ranWith;

        /// <summary>Gives the motor of a co-player: its events TookOff, Landed and Stepped drive keys and snow as Tavi's do.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The motor. Read it; never move it.</returns>
        public RunnerMotion MotionOf(int id)
        {
            return _runners[id].Motion;
        }

        /// <summary>Gives where a co-player is.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The place.</returns>
        public CrewPlace PlaceOf(int id)
        {
            return _runners[id].Place;
        }

        /// <summary>Gives what a co-player is doing.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The state of its head.</returns>
        public CrewState StateOf(int id)
        {
            return _runners[id].Brain.State;
        }

        /// <summary>Gives the head of a co-player, for checks and reports.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The head.</returns>
        public CrewBrain BrainOf(int id)
        {
            return _runners[id].Brain;
        }

        /// <summary>Gives the level of a co-player. It is never shown.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The level.</returns>
        public int LevelOf(int id)
        {
            return _runners[id].Level;
        }

        /// <summary>Gives the steps of a co-player since the start of the game.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The count.</returns>
        public long StepsOf(int id)
        {
            return _runners[id].Steps;
        }

        /// <summary>Gives the sneakers a co-player wears.</summary>
        /// <param name="id">Number.</param>
        /// <returns>Number of the pair, from 1.</returns>
        public int SneakersOf(int id)
        {
            return CrewRoster.SneakersFor(_progress().sneakers, _runners[id].Medals);
        }

        /// <summary>Tells whether a danger knocked a co-player out in this run.</summary>
        /// <param name="id">Number.</param>
        /// <returns>True when it is out.</returns>
        public bool IsKnockedOut(int id)
        {
            return _runners[id].KnockedOut;
        }

        /// <summary>Gives what a co-player chose on the plaza.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The choice.</returns>
        public PlazaChoice ChoiceOf(int id)
        {
            return _runners[id].Choice;
        }

        /// <inheritdoc/>
        public int FirstAtArch(AreaId zone)
        {
            return _race.First(zone);
        }

        /// <summary>
        /// Tells the director that Tavi's run is over: it picks the names for the panel, the crew cheers or winces, and nobody else
        /// comes in.
        /// </summary>
        /// <param name="banked">True when the run ended with a prize.</param>
        public void EndRun(bool banked)
        {
            if (_ended || !_begun)
            {
                return;
            }

            _ended = true;
            _ranWith.Clear();
            Sort();
            int most = _mode == 1 ? 1 : NearRunners;
            for (int i = 0; i < CrewRoster.Count && _ranWith.Count < most; i++)
            {
                // Whoever is out of the race or has banked ran with him too; they come after those who are still there.
                if (_runners[_nearest[i]].Place != CrewPlace.Away || _runners[_nearest[i]].Used)
                {
                    _ranWith.Add(_nearest[i]);
                }
            }

            _ranWith.Sort();
            if (_nearest.Length > 0 && _distances[_nearest[0]] < CheerWithin)
            {
                Show(_runners[_nearest[0]], banked ? CrewEmote.Cheer : CrewEmote.Wince, true);
            }

            if (banked && CourseMap.IsPlaza(_tavi.Area))
            {
                OpenParty();
            }
        }

        /// <inheritdoc/>
        public void Tick(in RunnerState tavi, in DangerView danger, float dt)
        {
            _tavi = tavi;
            ProgressData progress = _progress();
            if (progress.crew != _mode)
            {
                ChangeMode(progress.crew);
            }

            _step++;
            if (_mode > 0)
            {
                TickArea(dt);
                NoticeTavi(progress);
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    CrewRunner runner = _runners[id];
                    if (runner.Place != CrewPlace.Away)
                    {
                        Move(runner, danger, dt);
                    }
                }
            }

            NoteCrossings();
            TickEmotes(dt);
            Publish();
            _taviMode = tavi.Mode;
            _taviLevel = progress.level;
        }

        // ---- one body

        private void Move(CrewRunner runner, in DangerView danger, float dt)
        {
            if (runner.Return.Active || runner.Tumble.Active)
            {
                // It does not think now, and the place it was going to is free again.
                _plans.Forget(runner.Id);
            }

            if (runner.Return.Active)
            {
                if ((runner.Return.Drive(runner.Motion, dt) & TimelineEvents.ControlBack) != 0)
                {
                    runner.Brain.Returned();
                    if (runner.Brain.Part.Role == CrewRole.Later && !runner.Starter)
                    {
                        runner.Brain.WaitForTavi();
                    }

                    runner.Input = default;
                }

                return;
            }

            if (runner.Tumble.Active)
            {
                if (runner.Tumble.Drive(runner.Motion, dt))
                {
                    Remove(runner);
                }

                return;
            }

            RunnerState state = runner.Motion.State;
            if ((_step + runner.Id) % CrewBrain.StepsPerThought == 0)
            {
                runner.Input = runner.Brain.Think(state, _tavi, _views, danger, _course);
                if (runner.Brain.WantsRing && state.Mode == RunnerMode.Run)
                {
                    runner.Motion.EnterRing();
                }
            }

            // With seven drawn a hidden one stays behind until there is room for it. One that is beside Tavi all the same goes on.
            float behind = Behind(runner);
            bool holds = _begun && runner.Place == CrewPlace.Road && !_views[runner.Id].Drawn && !runner.Fresh && state.Grounded
                && behind < PositionOnlyBehind + HoldsWithin && behind > HoldsFrom && DrawnCount() >= MostDrawn && runner.Brain.CanStop(state);
            RunnerInput input = holds ? default : runner.Input;
            runner.Motion.Tick(input, dt);
            input.JumpPressed = false;
            runner.Input = input;
            state = runner.Motion.State;
            if (state.Mode == RunnerMode.Fallen)
            {
                Fall(runner, state);
            }
            else if (state.Area == AreaId.Zone2)
            {
                Contact(runner, state);
            }
        }

        private void Fall(CrewRunner runner, in RunnerState state)
        {
            if (!ReturnTimeline.InPowder(state, 0f, _course.Data(AreaId.Zone1).basinDepth))
            {
                return;
            }

            _course.TryClearReturn(state.Deck, runner.Motion.LeftDeckM, state.U, _tavi.U, out V3 to);
            runner.Return.Begin(state.Feet, to, 0f);
            Log(runner, to, PlacementReason.PowderReturn);
        }

        private void Contact(CrewRunner runner, in RunnerState state)
        {
            for (int i = 0; i < _dangers.Count; i++)
            {
                if (_dangers[i].Hits(state))
                {
                    runner.KnockedOut = true;
                    runner.Starter = false;
                    runner.Tumble.Begin(state, _course.Data(AreaId.Zone2), _course, SpeedLadder.TopSpeed(runner.Level));
                    return;
                }
            }
        }

        // The sparks of a step: the character's own pair, Tavi's trail and tier, and the key it stands on.
        private void OnStep(CrewRunner runner)
        {
            ProgressData progress = _progress();
            AreaId here = runner.Motion.State.Area;
            AreaData area = _course.Data(here);
            double gain = SparkTable.PerStep(SneakersOf(runner.Id), progress.trailWorn, progress.overdrive, area != null ? area.keyFactor : 1);
            if (runner.AddStep(gain, Trains(runner) ? _roster.TargetLevel(runner.Id, progress.level, ZoneOf(here)) : SpeedLadder.MaxLevel) > 0)
            {
                Show(runner, CrewEmote.Spark, false);
            }
        }

        // In the hall, while it warms up and on a run of its own it trains, up to its target: Tavi's level and its own offset. Else a
        // crew left alone for some minutes would run away from a Tavi who rests. In a race every step counts, as Tavi's do.
        private static bool Trains(CrewRunner runner)
        {
            return runner.Own || ((runner.Place == CrewPlace.Hall || runner.Place == CrewPlace.Apron) && runner.Brain.Task != CrewTask.Race);
        }

        private static int ZoneOf(AreaId area)
        {
            return area >= AreaId.Zone3 ? 3 : area >= AreaId.Zone2 ? 2 : 1;
        }

        // ---- putting somebody somewhere

        private void Put(CrewRunner runner, V3 at, float yaw, CrewPlace place, PlacementReason reason)
        {
            runner.Motion.Place(at, yaw);
            runner.Place = place;
            runner.Fresh = true;
            runner.Input = default;
            Log(runner, at, reason);
        }

        private void Log(CrewRunner runner, V3 at, PlacementReason reason)
        {
            // The same question for every reason: is this place in the picture now? Only the opening of a hall, which happens
            // behind a cut, and the return after a fall may answer yes.
            Placed?.Invoke(new CrewPlacement { Id = runner.Id, At = at, Reason = reason, TaviSeesIt = Sees(runner, at) });
        }

        private bool Sees(CrewRunner runner, V3 at)
        {
            return CrewSight.CouldSee(_tavi, ViewYaw, at.X, at.Z) && !_cover.Hides(_tavi, ViewYaw, at, runner.Member.height);
        }

        private void Remove(CrewRunner runner)
        {
            runner.Place = CrewPlace.Away;
            _plans.Forget(runner.Id);
            runner.Emote = CrewEmote.None;
            runner.EmoteLeft = 0f;
            runner.Return.Cancel();
            runner.Tumble.Cancel();
        }

        private bool Unseen(CrewRunner runner)
        {
            V3 feet = runner.Motion.State.Feet;
            return !CrewSight.CouldSee(_tavi, ViewYaw, feet.X, feet.Z);
        }

        // Training out of sight brings a character to its target level. AI_CO_PLAYERS.md section 10, rule 3.
        private void Prepare(CrewRunner runner, int zone)
        {
            runner.TrainOutOfSight(_roster.TargetLevel(runner.Id, _progress().level, zone));
        }

        // ---- reactions

        private void NoticeTavi(ProgressData progress)
        {
            if (_tavi.Mode == RunnerMode.KnockedOut && _taviMode != RunnerMode.KnockedOut)
            {
                EndRun(false);
            }

            if (_tavi.Area == AreaId.Hall && _taviMode == RunnerMode.Scripted && _tavi.Mode != RunnerMode.Scripted)
            {
                WelcomeBack();
            }

            if (progress.level > _taviLevel)
            {
                Cheer();
            }

            if (_tavi.Area == AreaId.Hall && _tavi.Mode == RunnerMode.Ring && _taviMode != RunnerMode.Ring)
            {
                Join();
            }
        }

        // The nearest one, once for each arrival. It goes on with what it does. From S0 the nearest place of the hall is 15.8 m away.
        private void WelcomeBack()
        {
            Sort();
            CrewRunner nearest = _runners[_nearest[0]];
            if (nearest.Place != CrewPlace.Away && _distances[nearest.Id] <= WelcomeWithin)
            {
                Show(nearest, CrewEmote.Phew, true);
            }
        }

        private void Cheer()
        {
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewRunner runner = _runners[id];
                bool likes = runner.Member.alwaysCheers || ((_taviLevel + id) & 1) == 0;
                if (likes && runner.Place != CrewPlace.Away && runner.CheerIn <= 0f && Distance(runner) <= CheerWithin)
                {
                    runner.CheerIn = CheerAgain;
                    Show(runner, CrewEmote.Cheer, false);
                }
            }
        }

        // One emote at a time on the whole screen.
        private void Show(CrewRunner runner, int emote, bool first)
        {
            if (_emoteOf >= 0 && _runners[_emoteOf].EmoteLeft > 0f)
            {
                if (!first)
                {
                    return;
                }

                _runners[_emoteOf].EmoteLeft = 0f;
                _runners[_emoteOf].Emote = CrewEmote.None;
            }

            runner.Emote = emote;
            runner.EmoteLeft = EmoteTime;
            _emoteOf = runner.Id;
        }

        private void TickEmotes(float dt)
        {
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewRunner runner = _runners[id];
                runner.GreetIn -= dt;
                runner.CheerIn -= dt;
                if (runner.EmoteLeft > 0f)
                {
                    runner.EmoteLeft -= dt;
                    runner.Emote = runner.EmoteLeft > 0f ? runner.Emote : CrewEmote.None;
                }

                bool plaza = runner.Place == CrewPlace.Hall || runner.Place == CrewPlace.Apron;
                float within = runner.Place == CrewPlace.Hall && _planner.Now(id).Activity == HallActivity.Greet ? WelcomeWithin : GreetWithin;
                if (plaza && runner.GreetIn <= 0f && _tavi.Area == AreaId.Hall && _tavi.Mode == RunnerMode.Run && Distance(runner) <= within)
                {
                    runner.GreetIn = GreetAgain;
                    Show(runner, CrewEmote.Wave, false);
                }
            }
        }

        // ---- what others see

        private void NoteCrossings()
        {
            if (_zone == 0)
            {
                return;
            }

            int here = (int)_zoneArea + 1;
            if ((int)_tavi.Area >= here)
            {
                _race.Cross(_zone, ArchRace.Tavi);
            }

            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (_runners[id].Place == CrewPlace.Road && _runners[id].Starter && (int)_runners[id].Motion.State.Area >= here)
                {
                    _race.Cross(_zone, id);
                }
            }
        }

        private float Distance(CrewRunner runner)
        {
            V3 feet = runner.Motion.State.Feet;
            float dx = feet.X - _tavi.Feet.X;
            float dz = feet.Z - _tavi.Feet.Z;
            return (float)Math.Sqrt(dx * dx + dz * dz);
        }

        private void Sort()
        {
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                float distance = _runners[id].Place == CrewPlace.Away ? float.MaxValue : Distance(_runners[id]);
                _distances[id] = distance;
                int place = id;
                while (place > 0 && _distances[_nearest[place - 1]] > distance)
                {
                    _nearest[place] = _nearest[place - 1];
                    place--;
                }

                _nearest[place] = id;
            }
        }

        private void Publish()
        {
            Sort();
            for (int i = 0; i < CrewRoster.Count; i++)
            {
                CrewRunner runner = _runners[_nearest[i]];
                ref CrewView view = ref _views[runner.Id];
                view.State = runner.Motion.State;
                view.Drawn = Shows(runner, view.Drawn);
                bool runs = view.State.Area == AreaId.Zone1 || view.State.Area == AreaId.Zone2 || view.State.Area == AreaId.Zone3;
                view.Label = !view.Drawn ? LabelKind.None : runs && runner.Place == CrewPlace.Road ? LabelKind.Chip : LabelKind.Plate;
                view.Rank = i < NearRunners ? RunnerRank.CrewNear : RunnerRank.CrewFar;
                view.Emote = view.Drawn ? runner.Emote : CrewEmote.None;
            }

            HideFarthest();
            foreach (CrewRunner runner in _runners)
            {
                runner.Fresh = false;
            }
        }

        // Whoever stands in the world is drawn. On the road a body changes between drawn and not drawn only where nobody can see it.
        private bool Shows(CrewRunner runner, bool before)
        {
            if (runner.Place == CrewPlace.Away)
            {
                return false;
            }

            if (!_begun || runner.Fresh)
            {
                return true;
            }

            return before ? !PositionOnly(runner) : !PositionOnly(runner) && Unseen(runner) && DrawnCount() < MostDrawn;
        }

        // Seven at most on the road. The farthest one that nobody can see runs on as a position.
        private void HideFarthest()
        {
            int most = _begun ? MostDrawn : CrewRoster.Count;
            for (int i = CrewRoster.Count - 1; i >= 0 && DrawnCount() > most; i--)
            {
                ref CrewView view = ref _views[_nearest[i]];
                if (view.Drawn && Unseen(_runners[_nearest[i]]))
                {
                    view.Drawn = false;
                    view.Label = LabelKind.None;
                    view.Emote = CrewEmote.None;
                }
            }
        }

        // Ten metres behind Tavi and out of the picture it runs on as a position only.
        private bool PositionOnly(CrewRunner runner)
        {
            return _begun && Behind(runner) > PositionOnlyBehind && Unseen(runner);
        }

        private float Behind(CrewRunner runner)
        {
            return _tavi.Feet.Z - runner.Motion.State.Feet.Z;
        }

        private int DrawnCount()
        {
            int count = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                count += _views[id].Drawn || _runners[id].Fresh ? 1 : 0;
            }

            return count;
        }
    }
}
