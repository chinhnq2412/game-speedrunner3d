using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>The hall and the start at Gate 1. AI_CO_PLAYERS.md sections 4, 5 and 6.1.</content>
    public sealed partial class CrewDirector
    {
        private const float RingSeconds = 20f;
        private const float LoopLaps = 2f;
        private const float ReadyFrom = 18f;
        private const float ReadyBack = 14f;
        private const float ReadyX = 3.9f;
        private const float ReadyY = 28.6f;
        private const float ReadyRow = 1.7f;
        private const float FrontBack = 26f;
        private const float OwnRunSeconds = 35f;
        private const float JoinWithin = 12f;
        private const float JoinAgain = 30f;
        private const float GateLaneX = 3.4f;
        private const float BehindCamera = 9f;

        // Top speed in m/s from which those who start behind Tavi never come into the picture again, and how many start with him then.
        private const float Outruns = 8f;
        private const int StartWithQuick = 2;

        private readonly int[] _people = new int[CrewRoster.Count];
        private readonly HallPlace[] _places = new HallPlace[CrewRoster.Count];
        private string _spawn = "S0";
        private int _visitSide = -1;
        private bool _ready;
        private int _startZone;
        private float _joinIn;
        private float _clock;

        private float GateZ => _course.Data(AreaId.Zone1).originZ;

        /// <inheritdoc/>
        public void OpenHall(string spawn, int runNumber)
        {
            AreaData hall = _course.Data(AreaId.Hall);
            SpotData at = Array.Find(hall.spawns, item => item.id == spawn);
            if (at == null)
            {
                throw new ArgumentException("the hall has no spawn '" + spawn + "'", nameof(spawn));
            }

            _spawn = spawn;
            _run = Math.Max(1, runNumber);
            _mode = _progress().crew;
            _visitSide = -_visitSide;
            _tavi = new RunnerState { Feet = new V3(at.at[0], 0f, at.at[1]), Grounded = true };
            _taviMode = RunnerMode.Run;
            _taviLevel = _progress().level;
            Fill();
            Publish();
        }

        /// <inheritdoc/>
        public void BeginRun(int runNumber)
        {
            if (_begun)
            {
                return;
            }

            // The line-up was drawn when the hall opened; the two on the apron have been standing there since.
            _begun = true;
            _ended = false;
            _clock = 0f;
            _zone = 1;
            _zoneArea = AreaId.Zone1;
            _leaves = SpeedLadder.TopSpeed(_progress().level) >= KeepsUp;
            _ranWith.Clear();
            _race.Reset();
            ReplaceMissing();
            KeepSomeForLater();
            for (int i = 0; i < _starters.Count; i++)
            {
                CrewRunner runner = _runners[_starters[i]];
                runner.Starter = true;
                runner.Used = true;
                runner.Place = CrewPlace.Road;
            }

            _race.Begin(1, _starters);
            foreach (CrewRunner runner in _runners)
            {
                if (runner.Place == CrewPlace.Hall && Unseen(runner))
                {
                    // Not in this run. The hall lies behind the camera now.
                    Remove(runner);
                }
            }

            Publish();
        }

        /// <inheritdoc/>
        public void BeginRunAt(int zone, int runNumber, in RunnerState tavi)
        {
            if (zone < 2 || zone > _course.LastZone)
            {
                throw new ArgumentOutOfRangeException(nameof(zone), zone, "a head start begins at zone 2 to " + _course.LastZone);
            }

            _spawn = "S0";
            _run = Math.Max(1, runNumber);
            _mode = _progress().crew;
            _visitSide = -_visitSide;
            _tavi = tavi;
            _taviMode = tavi.Mode;
            _taviLevel = _progress().level;
            Empty();
            _begun = true;
            _startZone = zone;
            _leaves = SpeedLadder.TopSpeed(_taviLevel) >= KeepsUp;
            _ranWith.Clear();
            _race.Reset();
            _zone = zone - 1;
            AreaId area = NextZone(_zone);
            if (_mode > 0)
            {
                LineUpBehindGate(zone, area);
            }

            OpenZone(zone, area);
            Publish();
        }

        // The first ones warm up in front of Tavi, the others wait behind the gate until StartBehindGate lets them through. On the hill a
        // tyre may take only somebody down whom Tavi sees, and in the alley the wind, so the one with that card is among the first, as in
        // FillNextApron.
        private void LineUpBehindGate(int zone, AreaId area)
        {
            FirstVisitData first = _course.Data(AreaId.Zone1).crew.firstVisit;
            _draw = _deck.Draw(Math.Max(_run, first.visits + 1));
            PickPeople(first);
            int clumsy = -1;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                CrewRunner runner = _runners[id];
                if (runner.TakesPart)
                {
                    Prepare(runner, zone);
                    bool falls = (BeginsOnHill(area) || area == AreaId.Zone4 || BeginsWithBelts(area) || BeginsToFall(area) || BeginsWithSwings(area)) && _deck.FailsAtGate(_run, zone, id);
                    clumsy = falls && (clumsy < 0 || runner.Member.offset > _runners[clumsy].Member.offset) ? id : clumsy;
                }

                // Nobody is there yet: whoever stands farther along the road is taken first, and the last run must not decide that.
                int order = Array.IndexOf(_draw.Starters, id);
                runner.Motion.Place(_course.ToWorld(AreaId.Hall, order < 0 ? -CrewRoster.Count - id : -order, 0f), 0f);
            }

            if (HasShutter(area))
            {
                LineUpAtShutter(zone, area);
                return;
            }

            if (clumsy >= 0)
            {
                _starters.Remove(clumsy);
                _starters.Insert(0, clumsy);
            }

            // In the alley one runs beside Tavi, and over the belts two run before him: he sees the mistake of that one too.
            int second = (area == AreaId.Zone4 || SetsOffEarly(area) || BeginsWithSwings(area)) && clumsy >= 0 ? _starters.FindIndex(1, id => _deck.FailsAtGate(_run, zone, id)) : -1;
            if (second > 1)
            {
                int other = _starters[second];
                _starters.RemoveAt(second);
                _starters.Insert(1, other);
            }

            int placed = 0;
            if (BeginsWithBelts(area) && _starters.Count > 0)
            {
                LineUpOnBelts(area);
                placed = 1;
            }
            else if (SetsOffEarly(area) && _starters.Count > 0)
            {
                placed = LineUpOnHill(area);
            }

            for (int i = placed; i < Math.Max(ApronPlaces(), placed + (SetsOffEarly(area) && !BeginsWithBelts(area) ? 1 : 0)) && i < _starters.Count; i++)
            {
                CrewRunner runner = _runners[_starters[i]];
                V3 spot = ApronSpot(i);
                Put(runner, spot, 0f, CrewPlace.Apron, PlacementReason.HallOpening);
                runner.Brain.Send(CrewTask.WarmUp, spot, 0f, false);
            }

            if (BeginsToFall(area))
            {
                LineUpHeel(CourseMap.PlazaBehind(zone - 1));
            }
        }

        // The last two of the line-up start behind Tavi. Behind a quick one nobody ever sees them again, and the road ahead of him gets
        // empty. So they stay at the gate, and as soon as it is out of the picture they are in reserve and come in ahead of him.
        private void KeepSomeForLater()
        {
            if (_mode != Everybody || SpeedLadder.TopSpeed(_progress().level) < Outruns)
            {
                return;
            }

            for (int i = _starters.Count - 1; i >= StartWithQuick; i--)
            {
                if (_runners[_starters[i]].Place == CrewPlace.Hall)
                {
                    _starters.RemoveAt(i);
                }
            }
        }

        // A setting applies at once: nobody, or the right number of people where they are seen last, in the hall.
        private void ChangeMode(int mode)
        {
            if (!_begun)
            {
                RunnerState tavi = _tavi;
                OpenHall(_spawn, _run);
                _tavi = tavi;
                return;
            }

            if (mode == 0)
            {
                foreach (CrewRunner runner in _runners)
                {
                    Remove(runner);
                }

                _starters.Clear();
            }

            _mode = mode;
        }

        // Nobody is anywhere, and nothing of the last run counts any more.
        private void Empty()
        {
            _begun = false;
            _ended = false;
            _startZone = 1;
            _zone = 0;
            _ready = _spawn == "S1";
            _joinIn = 0f;
            _emoteOf = -1;

            // The turns of thinking begin anew too: the same number then gives the same run, however long the last one was.
            _step = 0;
            _starters.Clear();
            ForgetRoad();
            foreach (CrewRunner runner in _runners)
            {
                runner.Reset();
                _plans.Forget(runner.Id);
                runner.Place = CrewPlace.Away;
                runner.TakesPart = _mode == 2;
            }
        }

        private void Fill()
        {
            Empty();
            if (_mode == 0)
            {
                return;
            }

            FirstVisitData first = _course.Data(AreaId.Zone1).crew.firstVisit;
            ProgressData progress = _progress();
            int visits = progress.zones != null && progress.zones.Length > 0 ? progress.zones[0].visits : 0;
            _draw = _deck.Draw(visits < first.visits ? visits + 1 : Math.Max(_run, first.visits + 1));
            PickPeople(first);
            foreach (CrewRunner runner in _runners)
            {
                if (runner.TakesPart)
                {
                    Prepare(runner, 1);
                }
            }

            FillApron(first);
            FillHall(first);
        }

        // With "A few": the one in front, a second starter, and one in reserve. Over some runs all eight have their turn.
        private void PickPeople(FirstVisitData first)
        {
            for (int i = 0; i < CrewRoster.Starters; i++)
            {
                int id = _draw.Starters[i];
                bool second = _draw.Fixed ? i == 1 : i == 1 + (_draw.Run & 1);
                if (_mode == 2 || i == 0 || second)
                {
                    _starters.Add(id);
                    _runners[id].TakesPart = true;
                    CrewPart part = _draw.Parts[i];
                    int side = (i & 1) == 0 ? _visitSide : -_visitSide;
                    _runners[id].Brain.BeginZone(part, id == Waiter(first) ? Math.Sign(first.waiterAt[1]) : side);
                }
            }

            if (_mode == 1)
            {
                _runners[_draw.Starters[_draw.Fixed ? 2 : 3 + (_draw.Run & 1)]].TakesPart = true;
            }
        }

        private int Waiter(FirstVisitData first)
        {
            return _draw.Fixed && _mode == 2 ? _roster.IndexOf(first.waiter) : -1;
        }

        // The first two of the line-up. Their sides change with every visit, so nobody finds its old place.
        private void FillApron(FirstVisitData first)
        {
            CrewPlaceData places = _course.Data(AreaId.Hall).crew;
            int count = _mode == 1 ? 1 : 2;
            for (int i = 0; i < count; i++)
            {
                CrewRunner runner = _runners[_starters[i]];
                float m = i == 0 ? (_draw.Fixed ? first.frontM : places.apronM[1]) : places.apronM[0];
                int side = i == 0 ? _visitSide : -_visitSide;
                V3 at = _course.ToWorld(AreaId.Zone1, m, side * Math.Abs(places.apronU[0]));
                Put(runner, at, 0f, CrewPlace.Apron, PlacementReason.HallOpening);
                runner.Brain.Send(CrewTask.WarmUp, at, 0f, false);
                runner.Timer = _planner.Seconds(25f, 40f);
                _planner.NoteOpening(runner.Id, new HallPlace { Activity = HallActivity.Apron, Number = side * (i + 1), At = at });
            }
        }

        private void FillHall(FirstVisitData first)
        {
            int waiter = Waiter(first);
            if (waiter >= 0)
            {
                // The first two visits teach: this one is already out on island 2 when the player comes.
                V3 at = _course.ToWorld(AreaId.Zone1, first.waiterAt[0], first.waiterAt[1]);
                CrewRunner runner = _runners[waiter];
                Put(runner, at, 180f, CrewPlace.Road, PlacementReason.HallOpening);
                runner.Brain.Race();
                runner.Brain.WaitForTavi();
                _planner.NoteOpening(waiter, new HallPlace { Activity = HallActivity.OwnRun, Number = _run, At = at });
            }

            int count = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (_runners[id].TakesPart && _runners[id].Place == CrewPlace.Away)
                {
                    _people[count++] = id;
                }
            }

            _planner.Open(_spawn, _mode == 1, _run, _people, count, _places);
            for (int i = 0; i < count; i++)
            {
                Put(_runners[_people[i]], _places[i].At, _places[i].Yaw, CrewPlace.Hall, PlacementReason.HallOpening);
            }

            // Only now, when everybody is in its place: the one who walks in looks for a bay or a stand that nobody has.
            for (int i = 0; i < count; i++)
            {
                CrewRunner runner = _runners[_people[i]];
                Begin(runner, _places[i]);
                if (_places[i].Activity == HallActivity.Ring)
                {
                    runner.Motion.EnterRing();
                }
            }
        }

        // ---- activities

        private void Begin(CrewRunner runner, in HallPlace place)
        {
            runner.TrainTo = runner.Level + 1;
            switch (place.Activity)
            {
                case HallActivity.Ring:
                    runner.Timer = RingSeconds;
                    runner.Brain.Send(CrewTask.Ring, place.At, place.Yaw, false);
                    break;
                case HallActivity.Loop:
                    float lap = 2f * (float)Math.PI * _course.Data(AreaId.Hall).crew.loopRadius;
                    runner.Timer = LoopLaps * lap / SpeedLadder.TopSpeed(runner.Level);
                    runner.Brain.Send(CrewTask.Loop, place.At, place.Yaw, false);
                    break;
                case HallActivity.Shop:
                    runner.Timer = _planner.Seconds(4f, 8f);
                    runner.Brain.Send(CrewTask.Stand, place.At, place.Yaw, false);
                    break;
                case HallActivity.Greet:
                case HallActivity.Rest:
                    runner.Timer = _planner.Seconds(3f, 6f);
                    runner.Brain.Send(CrewTask.Stand, place.At, place.Yaw, false);
                    break;
                default:
                    // Walks in at the gate: straight on to the first thing it wants to do.
                    Begin(runner, _planner.Next(runner.Id, WantsToTrain(runner), _inHall));
                    break;
            }
        }

        private bool WantsToTrain(CrewRunner runner)
        {
            return runner.Level < _roster.TargetLevel(runner.Id, _progress().level, 1);
        }

        private void TickArea(float dt)
        {
            if (_begun)
            {
                TickRoad(dt);
                return;
            }

            if (_draw == null)
            {
                return;
            }

            GetReady();
            _joinIn -= dt;
            foreach (CrewRunner runner in _runners)
            {
                switch (runner.Place)
                {
                    case CrewPlace.Hall when _planner.Now(runner.Id).Activity != HallActivity.Ready:
                        TickHall(runner, dt);
                        break;
                    case CrewPlace.Apron:
                        TickApron(runner, dt);
                        break;
                    case CrewPlace.Road when runner.Own:
                        TickOwnRun(runner, dt);
                        break;
                    case CrewPlace.Away when runner.Own:
                        TickOwnRun(runner, dt);
                        break;
                }
            }

            StartAtGate();
        }

        private void TickHall(CrewRunner runner, float dt)
        {
            HallActivity activity = _planner.Now(runner.Id).Activity;
            bool training = activity == HallActivity.Ring || activity == HallActivity.Loop;
            bool busy = training ? runner.Motion.State.Mode == RunnerMode.Ring || runner.Brain.State == CrewState.Loop : runner.Brain.AtSpot;
            runner.Timer -= busy ? dt : 0f;
            if (runner.Timer > 0f && !(training && runner.Level >= runner.TrainTo))
            {
                return;
            }

            if (activity != HallActivity.Apron && OnApron() < ApronPlaces())
            {
                ToApron(runner);
                return;
            }

            Begin(runner, _planner.Next(runner.Id, WantsToTrain(runner), _inHall));
        }

        private int ApronPlaces()
        {
            return _mode == 1 ? 1 : 2;
        }

        private int OnApron()
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                count += runner.Place == CrewPlace.Apron || (runner.Place == CrewPlace.Hall && _planner.Now(runner.Id).Activity == HallActivity.Apron) ? 1 : 0;
            }

            return count;
        }

        // Goes out through the side of Gate 1 to the free place.
        private void ToApron(CrewRunner runner)
        {
            CrewPlaceData places = _course.Data(AreaId.Hall).crew;
            int side = 1;
            foreach (CrewRunner other in _runners)
            {
                if (other.Place == CrewPlace.Apron)
                {
                    side = other.Brain.Spot.X > 0f ? 1 : -1;
                }
            }

            V3 at = _course.ToWorld(AreaId.Zone1, places.apronM[side > 0 ? 0 : 1], side * Math.Abs(places.apronU[0]));
            _planner.Note(runner.Id, HallActivity.Apron);
            runner.Timer = _planner.Seconds(25f, 40f);
            runner.Brain.Send(CrewTask.WarmUp, at, 0f, false);
            runner.Place = CrewPlace.Apron;
        }

        // After 25 to 40 s without a run of Tavi's one of them sets off alone. Somebody else takes the free place.
        private void TickApron(CrewRunner runner, float dt)
        {
            runner.Timer -= runner.Brain.AtSpot ? dt : 0f;
            if (runner.Timer > 0f || _ready || runner.Brain.Task == CrewTask.Race || (_draw.Fixed && _starters.Contains(runner.Id)))
            {
                return;
            }

            foreach (CrewRunner other in _runners)
            {
                if (other.Own)
                {
                    // One at a time, so that the hall never gets empty.
                    return;
                }
            }

            runner.Own = true;
            runner.Place = CrewPlace.Road;
            runner.Timer = OwnRunSeconds;
            CrewPart part = _deck.DrawLater(_run, 1, runner.Id);
            runner.Brain.BeginZone(part, runner.Motion.State.U >= 0f ? 1 : -1);
            runner.Brain.Race();
            _planner.Note(runner.Id, HallActivity.OwnRun);
        }

        // Runs the zone, leaves the picture, and walks in from behind a post of the gate when the time of its run is over.
        private void TickOwnRun(CrewRunner runner, float dt)
        {
            runner.Timer -= dt;
            if (runner.Place == CrewPlace.Road)
            {
                if (runner.Motion.State.Area >= AreaId.Plaza1)
                {
                    Remove(runner);
                }

                return;
            }

            int side = (runner.Id & 1) == 0 ? 1 : -1;
            if (runner.Timer > 0f || _ready || (!BehindGate(runner, side, out V3 at) && !BehindGate(runner, -side, out at)))
            {
                return;
            }

            runner.Own = false;
            Prepare(runner, 1);
            Put(runner, at, 180f, CrewPlace.Hall, PlacementReason.GateEntry);
            Begin(runner, _planner.Next(runner.Id, WantsToTrain(runner), _inHall));
        }

        private bool BehindGate(CrewRunner runner, int side, out V3 at)
        {
            GateData gate = _course.Data(AreaId.Hall).gate;
            at = _cover.PostPlace(gate.at[0], gate.at[1], gate.opening, side);
            return !Sees(runner, at);
        }

        // Tavi starts to train: somebody who rests within 12 m goes to train as well.
        private void Join()
        {
            if (_joinIn > 0f)
            {
                return;
            }

            foreach (CrewRunner runner in _runners)
            {
                bool rests = runner.Place == CrewPlace.Hall && _planner.Now(runner.Id).Activity == HallActivity.Rest;
                if (rests && Distance(runner) <= JoinWithin && _planner.TryJoin(runner.Id, _inHall, out HallPlace bay))
                {
                    Begin(runner, bay);
                    _joinIn = JoinAgain;
                    return;
                }
            }
        }

        // ---- the start at Gate 1

        // Tavi runs up to the gate, or stands before it: up to three leave what they do and run there.
        private void GetReady()
        {
            bool goes = _tavi.Area == AreaId.Hall && _tavi.Feet.Z > ReadyFrom && _tavi.Velocity.Z > 1f;
            if (!_ready && goes)
            {
                _ready = true;
            }
            else if (_ready && _tavi.Area == AreaId.Hall && _tavi.Feet.Z < ReadyBack)
            {
                _ready = false;
                for (int i = 0; i < _starters.Count; i++)
                {
                    CrewRunner runner = _runners[_starters[i]];
                    if (runner.Place == CrewPlace.Hall && _planner.Now(runner.Id).Activity == HallActivity.Ready)
                    {
                        Begin(runner, _planner.Next(runner.Id, WantsToTrain(runner), _inHall));
                    }
                }
            }

            if (!_ready)
            {
                return;
            }

            for (int i = 1; i < _starters.Count; i++)
            {
                CrewRunner runner = _runners[_starters[i]];
                if (runner.Place != CrewPlace.Hall || _planner.Now(runner.Id).Activity == HallActivity.Ready)
                {
                    continue;
                }

                int role = (int)runner.Brain.Part.Role;
                int side = (role & 1) == 0 ? _visitSide : -_visitSide;
                var at = new V3(-side * ReadyX, 0f, ReadyY - ReadyRow * Math.Max(0, role - 2));
                _planner.Note(runner.Id, HallActivity.Ready);
                runner.Brain.Send(CrewTask.Stand, at, 0f, true);
            }
        }

        // Slower in front, quicker behind. It is the only balance of the race, and it depends on the pair, not on how Tavi plays.
        private void StartAtGate()
        {
            float tavi = _tavi.Feet.Z;
            bool goes = _tavi.Velocity.Z > 1f && Math.Abs(_tavi.Feet.X) < GateLaneX + 1f;
            float leaves = _course.Data(AreaId.Zone1).crew.firstVisit.frontLeavesAt;
            for (int i = 0; i < _starters.Count; i++)
            {
                CrewRunner runner = _runners[_starters[i]];
                float z = runner.Motion.State.Feet.Z;
                if (runner.Place == CrewPlace.Away || runner.Own || runner.Motion.State.Area >= AreaId.Plaza1)
                {
                    // On the plaza it has an errand again, and that is no reason to start a second time.
                    continue;
                }

                if (runner.Brain.Task == CrewTask.Race)
                {
                    TurnBack(runner, tavi);
                    continue;
                }

                bool start;
                float speed = SpeedLadder.TopSpeed(runner.Level);
                switch (runner.Brain.Part.Role)
                {
                    case CrewRole.Front:
                        start = _begun || (goes && GateZ - tavi <= leaves);
                        break;
                    case CrewRole.Pace:
                        start = runner.Place == CrewPlace.Hall ? _begun : goes && tavi >= z - 3.3f;
                        start |= _begun && _clock > 0.4f;
                        break;
                    case CrewRole.Quick:
                        start = _begun || (goes && tavi >= z + 1.6f && tavi > GateZ - 3f);
                        break;
                    case CrewRole.Chase:
                        start = _begun && _clock >= 1f - (GateZ - z) / speed;
                        break;
                    default:
                        start = _begun && _clock >= 2f - (GateZ - z) / speed;
                        break;
                }

                if (start)
                {
                    runner.Brain.Race();
                }
            }
        }

        // Tavi turned round before the gate: the one in front comes back, unless it is over the first gap.
        private void TurnBack(CrewRunner runner, float tavi)
        {
            RunnerState state = runner.Motion.State;
            if (_begun || tavi > ReadyBack || state.Area != AreaId.Zone1 || runner.Place != CrewPlace.Apron)
            {
                return;
            }

            if (state.M < FrontBack && state.Grounded)
            {
                runner.Brain.Send(CrewTask.WarmUp, _course.ToWorld(AreaId.Zone1, _course.Data(AreaId.Hall).crew.apronM[1], state.U), 0f, false);
                return;
            }

            runner.Own = true;
            runner.Place = CrewPlace.Road;
            runner.Timer = OwnRunSeconds;
            _planner.Note(runner.Id, HallActivity.OwnRun);
        }

        // Somebody of the line-up is out on a run of its own: one from the apron or the hall takes the part, without a card.
        private void ReplaceMissing()
        {
            for (int i = _starters.Count - 1; i >= 0; i--)
            {
                CrewRunner missing = _runners[_starters[i]];
                if (missing.Place != CrewPlace.Away && !missing.Own)
                {
                    continue;
                }

                CrewRunner found = null;
                foreach (CrewRunner runner in _runners)
                {
                    bool can = runner.TakesPart && !_starters.Contains(runner.Id) && !runner.Own && runner.Place != CrewPlace.Away;
                    if (can && (found == null || runner.Place == CrewPlace.Apron))
                    {
                        found = runner;
                    }
                }

                if (found == null)
                {
                    _starters.RemoveAt(i);
                    continue;
                }

                CrewPart part = _deck.DrawLater(_run, 1, found.Id);
                part.Role = missing.Brain.Part.Role;
                found.Brain.BeginZone(part, (i & 1) == 0 ? _visitSide : -_visitSide);
                _starters[i] = found.Id;
            }

            foreach (CrewRunner runner in _runners)
            {
                if (runner.Own)
                {
                    // Out on the road it stays there and is one of this zone; the player may see it far ahead.
                    runner.Own = false;
                    runner.Used = runner.Place == CrewPlace.Road;
                }
            }
        }
    }
}
