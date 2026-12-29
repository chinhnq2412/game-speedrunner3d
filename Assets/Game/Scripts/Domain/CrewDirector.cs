using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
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

        // Degrees to each side.
        private const float AlongTheRoad = 60f;
        private const int MostDrawn = 7;

        // Metres before the end of the fog in which nobody begins to be drawn.
        private const float FogEdge = 12f;

        // Metres that the camera falls back at most behind the farthest place that is reckoned with: 0.2 m were measured.
        private const float CameraFallsBack = 0.4f;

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
        private RunnerState _taviBefore;
        private RunnerMode _taviMode;
        private float _liesFor;
        private CrewDraw _draw;
        private int _run;
        private int _zone;
        private int _mode;
        private int _taviLevel;
        private int _emoteOf = -1;
        private int _step;
        private bool _ended;
        private bool _begun;
        private bool _returned;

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
            NotePresses();
            _beltRoads = BeltRoad.Of(course);
            NoteBelts();
            NoteSwings();
            _cover = new CrewCover(course, _presses);
            _files = new CrewFiles(course);
            _hills = HillBeat.Of(course);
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

        /// <summary>
        /// Raised in the fixed step in which a co-player who fell off a deck is gone in the cloud: its number and the world point of its
        /// feet. From this step on it is not drawn.
        /// </summary>
        public event Action<int, V3> GoneInCloud;

        /// <inheritdoc/>
        public IReadOnlyList<CrewView> Crew => _views;

        /// <summary>Gets the characters.</summary>
        public CrewRoster Roster => _roster;

        /// <summary>Gets the races to the arches with the order of the crossings.</summary>
        public ArchRace Race => _race;

        /// <summary>Gets or sets the heading of the camera in degrees. The director brings nobody into the picture from nowhere.</summary>
        public float ViewYaw { get; set; }

        /// <summary>
        /// Gets or sets whether Tavi is on the free return of the Safety bar. Write it before Tick. His run goes on then, and with it the
        /// race of the crew: a knock-out ends it only without this.
        /// </summary>
        public bool TaviReturns { get; set; }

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
            React(banked ? CrewEmote.Cheer : CrewEmote.Wince);
            if (banked && CourseMap.IsPlaza(_tavi.Area))
            {
                OpenParty();
            }
        }

        /// <inheritdoc/>
        public void Tick(in RunnerState tavi, in DangerView danger, float dt)
        {
            _taviBefore = _tavi;
            _tavi = tavi;
            _danger = danger;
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
            _liesFor = tavi.Mode == RunnerMode.KnockedOut ? _liesFor + dt : 0f;
            _taviLevel = progress.level;
            _returned = TaviReturns;
        }

        /// <summary>
        /// Lets the whole crew begin at level 0, as Tavi does after an Overdrive, and train out of sight to the level that belongs to his:
        /// AI_CO_PLAYERS.md section 10, rule 6. Nobody is moved. Call it when Tavi has his new level.
        /// </summary>
        /// <param name="newGame">Tavi's progress was reset: the Medals that they have banked are gone as well.</param>
        public void BeginAnew(bool newGame)
        {
            foreach (CrewRunner runner in _runners)
            {
                runner.BeginAnew(newGame);
                Prepare(runner, 1);
                runner.TrainTo = runner.Level + 1;
            }

            _taviLevel = _progress().level;
        }

        // ---- one body

        private void Move(CrewRunner runner, in DangerView danger, float dt)
        {
            if (runner.Return.Active || runner.Tumble.Active || runner.Drop.Active)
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
                if (runner.Tumble.Drive(runner.Motion, dt) || (runner.Tumble.GoesDown && Unseen(runner)) || (runner.Tumble.Lies && !Sees(runner, runner.Motion.State.Feet)))
                {
                    Remove(runner);
                }

                return;
            }

            if (runner.Drop.Active)
            {
                DropAway(runner, dt);
                return;
            }

            if (runner.StepOut.Active)
            {
                runner.StepOut.Drive(runner.Motion, dt);
                return;
            }

            RunnerState state = runner.Motion.State;
            if ((_step + runner.Id) % CrewBrain.StepsPerThought == 0)
            {
                runner.Brain.AnotherSlips = AnotherSlips(runner);
                runner.Input = runner.Brain.Think(state, _tavi, _views, InZone(danger, Road.NumberOf(state.Area + 1)), _course);
                if (runner.Brain.WantsRing && state.Mode == RunnerMode.Run)
                {
                    runner.Motion.EnterRing();
                }

                if (runner.Brain.Waves && runner.EmoteLeft <= 0f)
                {
                    Show(runner, CrewEmote.Wave, true);
                }
            }

            // With seven drawn a hidden one stays behind until there is room for it. One that is beside Tavi all the same goes on.
            float behind = Behind(runner);
            bool holds = _begun && runner.Place == CrewPlace.Road && !_views[runner.Id].Drawn && !runner.Fresh && state.Grounded
                && behind < PositionOnlyBehind + HoldsWithin && behind > HoldsFrom && DrawnCount() >= MostDrawn && runner.Brain.CanStop(state);

            // On the hill it still has to get out of the way of the tyres while it waits.
            bool hill = HillOf(state.Area)?.Holds(state.M) ?? false;
            runner.Brain.StaysBack = holds && hill;
            RunnerInput input = holds && !hill ? default : runner.Input;
            runner.Motion.Tick(input, dt);
            input.JumpPressed = false;
            runner.Input = input;
            state = runner.Motion.State;
            if (state.Mode == RunnerMode.Fallen && state.Area != AreaId.Zone1)
            {
                FallAway(runner, state);
            }
            else if (state.Mode == RunnerMode.Fallen)
            {
                Fall(runner, state);
            }
            else if ((state.Area == AreaId.Zone2 || HillOf(state.Area) != null || HasPresses(state.Area) || HasBelts(state.Area) || HasSwings(state.Area)) && !IsLeftForGood(runner, state))
            {
                Contact(runner, state);
            }
        }

        // The dangers with the pace of one zone. The view has a single pace, the one before Tavi. When he has changed the help option "Calm
        // dangers" on the way, those behind him still run at the old one, and so does everybody who is there. A plaza belongs to the next zone.
        private DangerView InZone(in DangerView danger, int zone)
        {
            DangerView view = danger;
            for (int i = 0; i < _dangers.Count; i++)
            {
                view.Pace = _dangers[i].Zone == zone ? _dangers[i].Pace : view.Pace;
            }

            // Two zones have presses and two have belts, each with a time of its own.
            PressClock presses = zone < _presses.Length ? _presses[zone] : null;
            view.Presses = presses != null ? presses.Started : view.Presses;
            view.PressTime = presses != null ? presses.Time : view.PressTime;
            BeltClock belts = zone < _belts.Length ? _belts[zone] : null;
            view.BeltTime = belts != null ? belts.Time : view.BeltTime;
            for (int i = 0; i < _dangers.Count; i++)
            {
                if (_dangers[i].Zone == zone && _dangers[i] is WindClock wind)
                {
                    view.Wind = wind.Phase;
                }
            }

            SwingClock swings = zone < _swings.Length ? _swings[zone] : null;
            view.SwingTime = swings != null ? swings.Time : view.SwingTime;
            return view;
        }

        // From zone 4 on Tavi cannot come back to the road before. Who is still there, unseen and with the card of the next zone, has no
        // mistake to make on that road any more.
        private bool IsLeftForGood(CrewRunner runner, in RunnerState state)
        {
            int zone = runner.Brain.Part.Zone;
            return zone >= CrewFiles.FirstZone && ZoneOf(state.Area) < zone && !_views[runner.Id].Drawn;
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
                HitCause by = _dangers[i].Cause;
                if (by == HitCause.Caught || by == HitCause.Snowball || !_dangers[i].Hits(state))
                {
                    continue;
                }

                Lose(runner);
                if (by == HitCause.Swing)
                {
                    SweepOff(runner, state, _dangers[i].CauseOf(state));
                }
                else if (by == HitCause.Tyre)
                {
                    runner.Tumble.BeginOnHill(state, HillOf(state.Area).Data, _course, _dangers[i].Pace);
                }
                else if (by == HitCause.Press)
                {
                    runner.Tumble.BeginToWall(state, _course);
                }
                else if (by == HitCause.Roller)
                {
                    runner.Tumble.BeginBack(state, _course, BeltClock.ThrowsBack(_course.Data(state.Area).belts, state.M), _tavi.U);
                }
                else
                {
                    // A fence hides a landing behind it only from a camera that looks along the road. Else it goes into the snow at the side.
                    float his = SpeedLadder.TopSpeed(_progress().level);
                    bool fence = Math.Abs(MotorMath.DeltaAngle(0f, ViewYaw)) < AlongTheRoad;
                    runner.Tumble.Begin(state, _course.Data(AreaId.Zone2), _course, SpeedLadder.TopSpeed(runner.Level), _tavi, his, fence);
                }

                return;
            }
        }

        // The sparks of a step: the character's own pair, Tavi's trail and tier, and the key it stands on.
        private void OnStep(CrewRunner runner)
        {
            ProgressData progress = _progress();
            AreaId here = runner.Motion.State.Area;
            AreaData area = _course.Data(here);
            double gain = SparkTable.PerStep(SneakersOf(runner.Id), progress.trailWorn, progress.overdrive, area != null ? area.keyFactor : 1);
            int zone = Road.IsPlaza(here) && HasShutter(here + 1) ? Road.NumberOf(here + 1) : ZoneOf(here);
            if (runner.AddStep(gain, Trains(runner) ? _roster.TargetLevel(runner.Id, progress.level, zone) : SpeedLadder.MaxLevel) > 0)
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

        // The zone whose floor counts for a level: a plaza belongs to the zone before it, the hall to the first one.
        private static int ZoneOf(AreaId area)
        {
            return Math.Max(1, Road.NumberOf(area));
        }

        // ---- putting somebody somewhere

        private void Put(CrewRunner runner, V3 at, float yaw, CrewPlace place, PlacementReason reason)
        {
            runner.Motion.Place(at, yaw);
            runner.Place = place;
            runner.Fresh = true;
            runner.LostFor = 0f;
            runner.Rests = false;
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
            runner.Stop();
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
                if (TaviReturns)
                {
                    Sort();
                    React(CrewEmote.Wince);
                }
                else
                {
                    EndRun(false);
                }
            }

            bool arrived = _tavi.Area == AreaId.Hall && _taviMode == RunnerMode.Scripted && _tavi.Mode != RunnerMode.Scripted;
            if (arrived || (_returned && !TaviReturns && _begun && !_ended))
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

        // What has just happened to Tavi, seen by the nearest one. Sort first.
        private void React(int emote)
        {
            if (_distances[_nearest[0]] < CheerWithin)
            {
                Show(_runners[_nearest[0]], emote, true);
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
                view.Sits = view.Drawn && runner.Brain.State == CrewState.Sit;
                bool runs = Road.IsZone(view.State.Area);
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

            return !PositionOnly(runner) && (before || (Unseen(runner) && DrawnCount() < MostDrawn && !MayShowSoon(runner)));
        }

        // Whether one who runs on unseen may come into the picture in a moment without a step of its own: a free return puts Tavi far back, and at the
        // end of the fog the camera may stand a little nearer than the farthest one that is reckoned with. Right before the camera it is the other way
        // round: in full run the camera falls back a little farther, and then it sees who is said to be too near to it.
        // That is asked from the plaza before the bolsters on: the runs of the zones before are proved as they are.
        private bool MayShowSoon(CrewRunner runner)
        {
            float ahead = -Behind(runner);
            double yaw = ViewYaw * Math.PI / 180.0;
            V3 feet = runner.Motion.State.Feet;
            bool close = (HasSwings(_zoneArea) || BeginsWithSwings(NextZone(_zone)))
                && CrewSight.CouldSee(_tavi, ViewYaw, feet.X + (CameraFallsBack * (float)Math.Sin(yaw)), feet.Z + (CameraFallsBack * (float)Math.Cos(yaw)));
            return close || (TaviReturns && _liesFor > KnockOutTimeline.Panel) || (ahead > CrewSight.FarLimit - FogEdge && ahead < CrewSight.FarLimit);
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
