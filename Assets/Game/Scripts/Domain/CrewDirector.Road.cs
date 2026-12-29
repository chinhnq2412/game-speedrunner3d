using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>The road: later arrivals, plazas and the start behind a Go gate. AI_CO_PLAYERS.md sections 4, 6.3 and 9.</content>
    public sealed partial class CrewDirector
    {
        private const float LowTime = 0.5f;
        private const float EmptyTime = 1f;
        private const float SoonPast = 1f;

        // Top speed in m/s at the start of a run from which Tavi leaves the others behind in zone 1, with their looks at every gap; and
        // the metres before the end of a zone from which the last one is kept in any case.
        private const float KeepsUp = 6.6f;
        private const float KeptBeforeEnd = 54f;
        private const int Everybody = 2;
        private const float StopTime = 1f;
        private const float HillStopTime = 3f;
        private const float WaitsLong = 0.5f;
        private const float BetweenArrivals = 1.5f;
        private const float NewRunAfter = 10f;
        private const float NearestArrival = 10f;
        private const float FarthestArrival = 40f;
        private const float SwapReserve = 2.5f;
        private const float FarOut = 1.5f;
        private const float ArrivalSeconds = 2.5f;
        private const float BehindStanding = 12f;
        private const float StandingSpeed = 1f;
        private const float FenceU = 9f;
        private const float FenceSpace = 4f;

        // Metres in front of the fence that ends this build. Behind the fence before it the crew lines up at the end anyway.
        private const float ClosedSpace = 2f;

        // On the hill: how far above the low end of a shelter, how far from the middle of its room, and for how long no tyre may come there.
        // It needs some seconds to step out from there between two rows, so it takes its place so much earlier; Tavi meets it nearer.
        // For the same reason one that is nearer than this would be passed before it runs.
        private const float StepsOut = 15f;
        private const float NearestOnHill = 20f;
        private const float AboveShelter = 1.05f;
        private const float InShelterU = 1.8f;
        private const float BodyWay = 1.1f;
        private const float NoTyreFor = 1.6f;
        private const float TyreRoom = 0.4f;
        private const float ApronBeforeEnd = 50f;
        private const float GateOpens = 3f;
        private const float LooksRound = 2.5f;
        private const float BehindGateU = -5f;
        private const float BehindGateM = 1.7f;
        private const float BesideGateLine = 3.2f;
        private const float AheadOfTavi = 2f;

        // Who is alone with Tavi on a plaza waits so many metres before the line of the Go gate, in the file of the others, which is beside his
        // way through it. Whoever is less than so far behind him comes to the plaza with him.
        private const float WaitsBeforeGate = 3f, ComesAlong = 15f;
        private const float GoerAlong = 2.7f;
        private const float GoerSide = 1.7f;
        private const int GoersInRow = 3;

        // The first zone behind whose gate those warm up who begin their next run there.
        private const int RestedFrom = 3;

        // From this zone on somebody may still make its mistake while Tavi is on the plaza.
        private const int MayFailFrom = 2;

        // A newcomer starts this far below the powder, so that rounding cannot decide whether its head shows.
        private const float UnderPowder = 0.05f;

        // Waiting places on the plaza in two files, 2.6 m apart along the road and 1.7 m sideways. The rule is 1.5 m, and who
        // stands there has stopped up to 0.1 m beside its place. A runner keeps 0.95 m from the edge, so the outer file is at -7.05 at most,
        // and the inner one lies 0.1 m outside the waiting area of plaza.json (u -5.5 to -7.5), on the side away from the edge.
        private static readonly float[] SlotM = { 8.2f, 10.8f, 13.4f, 8.2f, 10.8f, 13.4f, 5.6f, 5.6f };
        private static readonly float[] SlotU = { -5.4f, -5.4f, -5.4f, -7.1f, -7.1f, -7.1f, -5.4f, -7.1f };

        // When Tavi has banked: how often somebody cheers, seconds between two cheers, and the places round the Bank key. They are places in
        // the picture, because the panel of the prize takes its right half and a little more, and Tavi stands left of it: degrees beside him
        // as the camera sees him, up to the panel on a 16:9 screen and farther to the left. The first one stands near him, the second one
        // between the two and farther away. ViewBack is how far the camera stands behind somebody who stands on a plaza; GDD.md section 3.
        private const int PartyCheers = 5;
        private const float PartyEvery = 1.3f;
        private const float ViewBack = 8.5f, PanelFrom = 11.5f, BehindTavi = 1.9f, FarthestFan = 9f, FanEdge = 1.1f;
        private static readonly float[] FanAngle = { 9f, 5f, 13f, 17f };

        // Metres between the key and such a place, and besides the room between two of them: a fast runner stops up to 0.4 m beside it.
        private const float OffKey = 0.5f, Beside = 0.2f;

        // Places round the key at which it looks when none of those is free, at most how far from the middle of the key, and how far such a
        // place is from the line between Tavi and the camera: a fast runner stops up to 0.4 m beside it, and on a plaza the camera is a
        // little beside that line.
        private const int KeyPlaces = 24;
        private const float FarthestFromKey = 5f, ClearOfTavi = 1.7f;

        // Degrees round CameraRules.ComesTowards in which nobody can tell yet whether the view still turns to where he looks.
        private const float Unsure = 10f;

        private readonly int[] _fans = { -1, -1 };
        private DangerView _danger;
        private AreaId _zoneArea = AreaId.Zone1;
        private float _sinceLater;
        private float _lowFor;
        private float _emptyFor;
        private float _standsFor;
        private int _slots;
        private int _banked;
        private int _goes;
        private int _gateEntries;
        private int _apronFilled;
        private bool _leaves;
        private bool _party;
        private int _cheers;
        private float _cheerIn;

        /// <inheritdoc/>
        public void EnterArea(AreaId area)
        {
            // The start behind a gate is prepared 3 m before it. This is for a Tavi who gets there in one step, as in a test.
            if (_begun && _mode > 0 && _zone > 0 && _zone < _course.LastZone && area == NextZone(_zone))
            {
                OpenZone(_zone + 1, area);
            }
        }

        // The area behind the plaza of a zone.
        private static AreaId NextZone(int zone)
        {
            return CourseMap.PlazaBehind(zone) + 1;
        }

        // A new visit to the hall: nothing of the last run counts any more, above all not that its next apron was filled.
        private void ForgetRoad()
        {
            _sinceLater = 0f;
            _lowFor = 0f;
            _emptyFor = 0f;
            _standsFor = 0f;
            _slots = 0;
            _banked = 0;
            _goes = 0;
            _gateEntries = 0;
            _apronFilled = 0;
            _inside = 0;
            _leads = false;
            _party = false;
            _rolledOff = false;
            _guests.Clear();
            _terraceCheerIn = 0f;
            _heel = -1;
            _fans[0] = -1;
            _fans[1] = -1;
        }

        private void TickRoad(float dt)
        {
            _clock += dt;
            foreach (CrewRunner runner in _runners)
            {
                if (runner.Place == CrewPlace.Hall && Unseen(runner))
                {
                    // Not in this run. The hall lies behind the camera now.
                    Remove(runner);
                }

                if (runner.Place == CrewPlace.Apron && _zone == 1 && runner.Motion.State.Area == AreaId.Zone1 && Unseen(runner))
                {
                    Remove(runner);
                }
            }

            if (_zone == 1)
            {
                StartAtGate();
            }

            AreaId behind = CourseMap.PlazaBehind(_zone);
            if (_zone < _course.LastZone && !_ended && _tavi.Area == behind && !_course.IsShut(behind))
            {
                GoData go = _course.Data(behind).go;
                bool comes = _tavi.Velocity.Z > StandingSpeed && Math.Abs(_tavi.U - go.u) < go.opening * 0.5f;
                if (comes && _tavi.M >= go.lineM - (BeginsOnHill(NextZone(_zone)) ? ClimbsBefore : RollsOffBefore) && SetsOffEarly(NextZone(_zone)))
                {
                    RollOff();
                }

                if (_tavi.M >= go.lineM - GateOpens && comes)
                {
                    OpenZone(_zone + 1, NextZone(_zone));
                }
            }

            if (_zone > 1)
            {
                StartBehindGate(CourseMap.PlazaBehind(_zone - 1));
            }

            TickFade();
            MakeRoom();
            TickBeacons(dt);
            TickLost(dt);
            TrainBeforeShutter();
            TickPlaza(dt);
            TickParty(dt);
            if (!_ended)
            {
                FillInside();
                FillCrest();
                FillDeck();
                FillNextApron();
                TickArrivals(dt);
            }
        }

        // Whoever was left behind in the zone before, is none of the starters here and has not been met in this zone, may begin a run of
        // its own as Tavi could, with a head start: at the earliest 10 s after it was lost from sight, plus the way from the gate to the
        // nearest place ahead of Tavi. While he is still on the plaza before the hill it begins at the gate, without that way. Without
        // this a Tavi who leaves everybody behind in the yard is alone on the hill.
        private void TickLost(float dt)
        {
            foreach (CrewRunner runner in _runners)
            {
                // The camera and this co-player are where the last step left them, and Tavi is one step farther. So the picture of the last step
                // is asked too: while the camera turns, somebody can be at its edge for a moment and count as passed from then on.
                V3 feet = runner.Motion.State.Feet;
                bool road = runner.Place == CrewPlace.Road;
                bool lost = road && Unseen(runner) && !CrewSight.CouldSee(_taviBefore, ViewYaw, feet.X, feet.Z);
                runner.LostFor = lost || runner.Place == CrewPlace.Away ? runner.LostFor + dt : 0f;
                runner.Met |= road && !lost && _tavi.Area == _zoneArea;
                float needs = NewRunAfter + (_tavi.M + NearestArrival) / (SpeedLadder.TopSpeed(runner.Level) + CarriedBy(_tavi.Area));
                bool here = _zone > 1 && _tavi.Area == _zoneArea && !runner.Starter && !runner.Met && runner.LostFor > needs;
                bool next = _tavi.Area == AreaId.Plaza2 && _zoneArea == AreaId.Zone2 && runner.Motion.State.Area == AreaId.Zone2 && runner.LostFor > NewRunAfter;
                if (road && (here || next || EndsBeforeFall(runner)))
                {
                    runner.Starter = false;
                    Remove(runner);
                    StartAnew(runner);
                }
            }
        }

        // ---- who comes in later

        private void TickArrivals(float dt)
        {
            _sinceLater += dt;
            bool zone = _tavi.Area != AreaId.Hall && !CourseMap.IsPlaza(_tavi.Area);
            if (!zone || (_tavi.Mode != RunnerMode.Run && _tavi.Mode != RunnerMode.Air))
            {
                // Tyres soon close the way out of the first shelter: whoever is missing at the gate of the hill is missing at once.
                _lowFor = Road.IsPlaza(_tavi.Area) && BeginsOnHill(_tavi.Area + 1) ? LowTime : _lowFor;
                return;
            }

            // A quick Tavi is past the one right before him in a moment, and a place for the next has to be far enough ahead of him.
            int seen = 0;
            float least = _tavi.Velocity.Z >= Outruns ? _tavi.Velocity.Z * SoonPast : float.MinValue;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                RunnerState state = _runners[id].Motion.State;
                bool there = _runners[id].Place != CrewPlace.Away && state.Feet.Z - _tavi.Feet.Z > least && CrewSight.InView(_tavi, ViewYaw, state);
                seen += there && !_runners[id].Brain.FallsBehind(state, _tavi) ? 1 : 0;
            }

            _lowFor = seen < (_tavi.Area == AreaId.Zone3 && Reserve() < SheltersAhead() ? 1 : 2) ? _lowFor + dt : 0f;
            _standsFor = Math.Abs(_tavi.Velocity.Z) < StandingSpeed ? _standsFor + dt : 0f;
            _emptyFor = seen < 1 ? _emptyFor + dt : 0f;
            if (_lowFor < LowTime || _sinceLater < BetweenArrivals || DrawnCount() >= MostDrawn)
            {
                return;
            }

            int kept = _starters.Count <= StartWithQuick ? ApronPlaces() : 1;
            bool alone = seen == 0 && !_leaves && _tavi.M < _course.LengthOf(_zoneArea) - KeptBeforeEnd;
            if (_mode == Everybody && _zone < RestedFrom && !EndsHere(CourseMap.PlazaBehind(_zone)) && _apronFilled == 0 && Reserve() <= kept && !alone)
            {
                // The last one is kept for the apron of the next zone, or everybody would enter it behind Tavi. A slow Tavi who is alone
                // early on the road gets it there all the same: the others come after him to the plaza. A quick one leaves them behind
                // at every gap and would run over the plaza and half of the next zone alone. When only a few take part the road needs
                // everybody. From the hill on whoever begins a new run warms up there too, and nobody has to be kept.
                return;
            }

            CrewRunner next = NextReserve();
            if (next != null && Arrive(next))
            {
                next.Used = true;
                _sinceLater = 0f;
                _lowFor = 0f;
            }
        }

        // The hill hides a newcomer at its shelters only. With fewer in reserve than places to come, the next one waits until Tavi has
        // nobody before him, or the last leg would be empty.
        private int SheltersAhead()
        {
            int ahead = 0;
            foreach (ShelterData shelter in _course.Data(AreaId.Zone3).shelters)
            {
                ahead += shelter.m + shelter.length > _tavi.M + NearestOnHill ? 1 : 0;
            }

            return ahead;
        }

        // Somebody not yet seen in this zone, the highest target level first.
        private CrewRunner NextReserve()
        {
            CrewRunner best = null;
            foreach (CrewRunner runner in _runners)
            {
                if (InReserve(runner) && (best == null || runner.Member.offset > best.Member.offset))
                {
                    best = runner;
                }
            }

            return best;
        }

        private int Reserve()
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                count += InReserve(runner) ? 1 : 0;
            }

            return count;
        }

        // Who was seen with its Medal a moment ago is not met far ahead right after that.
        private static bool InReserve(CrewRunner runner)
        {
            return runner.TakesPart && !runner.Used && !runner.KnockedOut && runner.Place == CrewPlace.Away && (!runner.Rests || runner.LostFor > NewRunAfter);
        }

        private bool Arrive(CrewRunner runner)
        {
            float speed = (float)Math.Sqrt(_tavi.Velocity.X * _tavi.Velocity.X + _tavi.Velocity.Z * _tavi.Velocity.Z);
            if (speed < StandingSpeed)
            {
                // A short look at a gap is no stop: whoever comes from behind would not be seen before Tavi runs on. The look at the rows
                // of the hill takes longer, and a place ahead of him is better there.
                bool hill = _tavi.Area == AreaId.Zone3;
                bool ahead = (hill && ArriveOnHill(runner, speed)) || (_tavi.Area == AreaId.Zone4 && ArriveFromHut(runner)) || (HasPresses(_tavi.Area) && ArriveBehindHeads(runner))
                    || (HasBelts(_tavi.Area) && ArriveFromHatch(runner)) || ArriveInRest(runner);
                return ahead || (_standsFor > (hill ? HillStopTime : StopTime) && ArriveBehind(runner));
            }

            switch (_tavi.Area)
            {
                case AreaId.Zone1:
                    return ArriveFromPowder(runner, speed);
                case AreaId.Zone2:
                    return ArriveBehindFence(runner);
                case AreaId.Zone3:
                    return ArriveOnHill(runner, speed);
                case AreaId.Zone4:
                    return ArriveFromHut(runner);
                default:
                    // By what the zone has: the ground behind its heads, a hatch, or a hut in a rest under the bolsters.
                    return ArriveBehindHeads(runner) || (HasBelts(_tavi.Area) && ArriveFromHatch(runner)) || ArriveInRest(runner);
            }
        }

        // Tavi stands: it comes running from 12 m behind, outside the camera.
        private bool ArriveBehind(CrewRunner runner)
        {
            float z = _tavi.Feet.Z - BehindStanding;
            AreaId area = _course.AreaAt(z);
            _course.ToRoad(area, 0f, z, out float m, out _);
            m = BeforeHeads(area, OffTheSlot(area, m));
            bool alley = area == AreaId.Zone4 && TryPocketBehind(ref m);
            if (area == AreaId.Hall || UnderPresses(area, m) || !_course.TryWidth(area, m, out float middle, out float half))
            {
                return false;
            }

            if (_zone >= CrewFiles.FirstZone && !alley && (half * 2f < CrewSight.NarrowRoad || _files.At(z, out _).From < _tavi.Feet.Z))
            {
                // In a file the number of people round him is counted, and nobody could pass him there.
                return false;
            }

            int side = _tavi.U >= middle ? -1 : 1;
            V3 at = _course.ToWorld(area, m, middle + side * Math.Min(half - 1f, 5f));
            if (Sees(runner, at) || !_course.TryGround(at.X, at.Z, out _) || ((HillOf(area)?.Holds(m) ?? false) && !ClearOfTyres(area, m, middle + side * Math.Min(half - 1f, 5f))))
            {
                return false;
            }

            Enter(runner, at, side);
            return true;
        }

        // Zone 1: out of the powder and onto the cap beside the next return key, as after a fall. It starts below the surface.
        private bool ArriveFromPowder(CrewRunner runner, float speed)
        {
            AreaData zone = _course.Data(AreaId.Zone1);
            float farthest = Math.Max(FarthestArrival, ArrivalSeconds * speed);
            int chosen = -1;
            for (int i = 0; i < zone.crew.entryM.Length; i++)
            {
                // Tavi runs on while it climbs out, and it has to keep out of Tavi's strip. It comes in closer only when nobody at
                // all is in view.
                float ahead = zone.crew.entryM[i] - _tavi.M;
                bool beside = _emptyFor > EmptyTime && _course.TryClearReturn(i, zone.crew.entryM[i], zone.islands[i].u, _tavi.U, out _);
                float nearest = beside ? NearestArrival : zone.returnTime * speed + CrewSight.StripAhead + SwapReserve;
                if (ahead >= nearest && ahead <= farthest && (chosen < 0 || ahead <= CrewSight.ViewTo) && !Crowded(zone.crew.entryM[i]))
                {
                    chosen = i;
                }
            }

            if (chosen < 0)
            {
                return false;
            }

            _course.TryClearReturn(chosen, zone.crew.entryM[chosen], zone.islands[chosen].u, _tavi.U, FarOut, out V3 to);
            IslandData island = zone.islands[chosen];
            float gap = chosen + 1 < zone.islands.Length ? zone.islands[chosen + 1].m[0] - island.m[1] : 2f;
            V3 from = _course.ToWorld(AreaId.Zone1, island.m[1] + gap * 0.5f, -to.X);
            from = new V3(from.X, from.Y - zone.basinDepth - runner.Member.height - UnderPowder, from.Z);
            Enter(runner, from, -to.X >= island.u ? 1 : -1);
            runner.Brain.WaitForTavi();
            runner.Return.Begin(from, to, 0f);
            return true;
        }

        // Zone 2: it stood behind the next fence, which is higher than any of them, and not where one looks through the mouth.
        private bool ArriveBehindFence(CrewRunner runner)
        {
            AreaData yard = _course.Data(AreaId.Zone2);
            foreach (float m in yard.crew.entryM)
            {
                float ahead = m - _tavi.M;
                if (ahead < NearestArrival || ahead > FarthestArrival || (yard.closedAt > 0f && m > yard.closedAt - ClosedSpace))
                {
                    continue;
                }

                int side = _tavi.U > 0f ? -1 : 1;
                for (int i = 0; i < 2 && !Crowded(m); i++, side = -side)
                {
                    V3 at = _course.ToWorld(AreaId.Zone2, m, side * FenceU);
                    if (!Sees(runner, at))
                    {
                        Enter(runner, at, side);
                        runner.Brain.WaitForTavi();
                        return true;
                    }
                }
            }

            return false;
        }

        // Zone 3: it stood in the next shelter, against the wall that hides it, or behind the roof. The posts of the launcher, the last
        // place of the data, stand beside the road and hide nobody on it: from there on who runs ahead is on the plaza.
        private bool ArriveOnHill(CrewRunner runner, float speed)
        {
            AreaData hill = _course.Data(AreaId.Zone3);
            float farthest = Math.Max(FarthestArrival, ArrivalSeconds * speed) + StepsOut;
            for (int i = 0; i < hill.shelters.Length; i++)
            {
                ShelterData shelter = hill.shelters[i];
                float u = HillShelter.LaneU(hill, shelter.lane);
                int side = _tavi.U > u ? 1 : -1;
                float above = shelter.m + shelter.length + AboveShelter;
                if (TryHillPlace(runner, hill.crew.entryM[i], u + side * InShelterU, farthest, side)
                    || TryHillPlace(runner, above, u + side * BodyWay, farthest, side)
                    || TryHillPlace(runner, above, u - side * BodyWay, farthest, -side)
                    || TryHillPlace(runner, above, u - side * InShelterU, farthest, -side))
                {
                    return true;
                }
            }

            return false;
        }

        private bool TryHillPlace(CrewRunner runner, float m, float u, float farthest, int side)
        {
            float ahead = m - _tavi.M;
            V3 at = _course.ToWorld(AreaId.Zone3, m, u);
            bool own = ahead < CrewSight.StripAhead + SwapReserve && Math.Abs(u - _tavi.U) < CrewSight.StripHalf + SwapReserve;
            if (ahead < (_tavi.Velocity.Z < StandingSpeed ? NearestArrival : NearestOnHill) || ahead > farthest || own || Crowded(m) || Sees(runner, at) || !ClearOfTyres(AreaId.Zone3, m, u))
            {
                return false;
            }

            Enter(runner, at, side);
            runner.Brain.WaitForTavi();
            return true;
        }

        // Never inside a danger mark: no tyre comes there until it has had the time to look and to step aside.
        private bool ClearOfTyres(AreaId area, float m, float u)
        {
            HillBeat hill = HillOf(area);
            if (HillShelter.Covers(hill.Data, m, u))
            {
                return true;
            }

            hill.Rows.Read(InZone(_danger, Road.NumberOf(area)));
            for (float time = 0f; time < NoTyreFor; time += 0.1f)
            {
                if (hill.Rows.Depth(m, u, time, TyreRoom, 0f) > 0f)
                {
                    return false;
                }
            }

            return true;
        }

        private bool Crowded(float m)
        {
            foreach (CrewRunner other in _runners)
            {
                if (other.Place == CrewPlace.Road && other.Motion.State.Area == _tavi.Area && Math.Abs(other.Motion.State.M - m) < FenceSpace)
                {
                    return true;
                }
            }

            return false;
        }

        private void Enter(CrewRunner runner, V3 at, int side)
        {
            Prepare(runner, _zone);
            FillBars(runner);
            runner.Brain.BeginZone(_deck.DrawLater(_run, _zone, runner.Id), side);
            runner.Brain.Race();
            Put(runner, at, 0f, CrewPlace.Road, PlacementReason.LaterArrival);
        }

        // ---- the next apron

        // Up to two of the reserve warm up behind the next gate. Each stands behind a post of it until Tavi is near enough to count
        // the people there, and then comes out to its place.
        private void FillNextApron()
        {
            AreaId plaza = CourseMap.PlazaBehind(_zone);
            bool near = _tavi.Area == _zoneArea && _tavi.M >= _course.LengthOf(_zoneArea) - ApronBeforeEnd;
            bool hill = BeginsOnHill(NextZone(_zone)) || BeginsToFall(NextZone(_zone));
            if (_apronFilled >= ApronPlaces() || EndsHere(plaza) || !(near || (hill && _tavi.Area == plaza)) || IsAloneBeforeHut())
            {
                return;
            }

            bool rested = _zone + 1 >= RestedFrom;
            bool shown = (_apronFilled == 0 || NextZone(_zone) == AreaId.Zone4 || SetsOffEarly(NextZone(_zone)) || BeginsWithSwings(NextZone(_zone))) && !HasShutter(NextZone(_zone));
            CrewRunner runner = rested && shown ? NextAnew(true) : null;
            runner = runner ?? NextReserve();
            runner = runner == null && rested ? NextAnew(false) : runner;
            GoData go = _course.Data(plaza).go;
            V3 line = _course.ToWorld(plaza, go.lineM, go.u);
            V3 spot = ApronSpot(_apronFilled);

            // Beside a narrow deck a block stands behind the right post.
            int side = spot.X >= line.X && !NarrowBehindGate ? 1 : -1;
            V3 at = _cover.PostPlace(line.X + (BeginsToFall(NextZone(_zone)) ? side * CloseToPost : 0f), line.Z, go.opening, side, line.Y);
            if (runner == null || DrawnCount() >= MostDrawn || Sees(runner, at) || (NarrowBehindGate && line.Z - _tavi.Feet.Z < LastFill())
                || ((BeginsToFall(NextZone(_zone)) || BeginsWithSwings(NextZone(_zone))) && !IsRoomAt(at)))
            {
                return;
            }

            _apronFilled++;
            StartAnew(runner);
            Prepare(runner, _zone + 1);
            runner.Used = true;
            Put(runner, at, 0f, CrewPlace.Apron, PlacementReason.NextApron);
            runner.Brain.Send(CrewTask.WarmUp, spot, 0f, NarrowBehindGate);
        }

        // The yard needs the whole reserve, so nobody would warm up before the hill, and the hill needs it again. Who has banked or was
        // knocked out 10 s ago begins its next run there, as Tavi could with a head start: AI_CO_PLAYERS.md section 6. The first place there
        // is for somebody whose card of this run is a mistake in the next zone: only who starts before Tavi is seen making it.
        private CrewRunner NextAnew(bool fails)
        {
            CrewRunner best = null;
            foreach (CrewRunner runner in _runners)
            {
                bool free = runner.TakesPart && runner.Place == CrewPlace.Away && runner.LostFor > BeginsAnewAfter();
                free = fails ? runner.FailsNext && (free || InReserve(runner)) : free;
                if (free && (best == null || runner.Member.offset > best.Member.offset))
                {
                    best = runner;
                }
            }

            return best;
        }

        // The two places of the data, one on each side of the line through the gate and both in its opening: so whoever warms up there is
        // seen from the last island on. The gate stands beside the middle of the road; 3.5 m from the middle would be behind its post.
        // Then more on the sky side for those who go.
        private V3 ApronSpot(int number)
        {
            AreaData plaza = _course.Data(CourseMap.PlazaBehind(_zone));
            AreaId next = NextZone(_zone);
            if (Road.NumberOf(next) >= CrewFiles.FirstZone)
            {
                return LaterSpot(next, number);
            }

            if (number < plaza.crew.apronU.Length)
            {
                float side = plaza.crew.apronU[number] >= plaza.go.u ? BesideGateLine : -BesideGateLine;
                return _course.ToWorld(next, plaza.crew.apronM[number & 1], plaza.go.u + side);
            }

            // Three in a row and then a second row behind it, with the room they need when they jog on the spot.
            int goer = number - plaza.crew.apronU.Length;
            float m = plaza.crew.apronM[0] + GoerAlong * (goer / GoersInRow);
            return _course.ToWorld(next, m, BehindGateU - 2f - GoerSide * (goer % GoersInRow));
        }

        // ---- the plaza

        private void TickPlaza(float dt)
        {
            AreaId plaza = CourseMap.PlazaBehind(_zone);
            foreach (CrewRunner runner in _runners)
            {
                if (runner.Place != CrewPlace.Road && runner.Place != CrewPlace.Apron)
                {
                    continue;
                }

                AreaId area = runner.Motion.State.Area;
                if (runner.Choice == PlazaChoice.Bank)
                {
                    if (area != plaza && _tavi.Area == _zoneArea && Unseen(runner))
                    {
                        // Its prize is in the bank, and its next run may lead it here again.
                        Remove(runner);
                        StartAnew(runner);
                    }

                    continue;
                }

                if (area == plaza && runner.Place == CrewPlace.Road)
                {
                    TickOnPlaza(runner, dt);
                }
                else if (area == plaza + 1 && runner.Choice == PlazaChoice.Go && runner.Place == CrewPlace.Road)
                {
                    // Through the gate: it warms up behind it until Tavi comes.
                    runner.Place = CrewPlace.Apron;
                    runner.Brain.Send(CrewTask.WarmUp, ApronSpot(runner.Slot), 0f, false);
                }
            }
        }

        // Tavi has banked: the two nearest on the plaza come to the key and look at him, first those who have not taken a prize yet. Behind
        // the last zone everybody takes it, so nobody there has an errand of its own.
        private void OpenParty()
        {
            bool shut = EndsHere(_tavi.Area);
            _party = true;
            _cheers = PartyCheers;
            _cheerIn = PartyEvery;
            for (int i = 0; i < CrewRoster.Count * 2; i++)
            {
                CrewRunner runner = _runners[_nearest[i % CrewRoster.Count]];
                bool turn = shut || (runner.Choice == PlazaChoice.Bank) == (i >= CrewRoster.Count);
                if (turn && runner.Place == CrewPlace.Road && runner.Motion.State.Area == _tavi.Area)
                {
                    JoinParty(runner);
                }
            }
        }

        private bool JoinParty(CrewRunner runner)
        {
            for (int i = 0; _party && i < _fans.Length; i++)
            {
                if (_fans[i] < 0)
                {
                    _fans[i] = runner.Id;
                    V3 at = PartyPlace(runner, i);
                    _plans.Set(runner.Id, at);
                    double yaw = Math.Atan2(_tavi.Feet.X - at.X, _tavi.Feet.Z - at.Z) * 180.0 / Math.PI;
                    runner.Brain.Send(CrewTask.Cheer, at, (float)yaw, true);
                    if (runner.Choice == PlazaChoice.None && EndsHere(_tavi.Area))
                    {
                        // It would have taken the prize a moment later.
                        TakePrize(runner);
                    }
                }

                if (_fans[i] == runner.Id)
                {
                    return true;
                }
            }

            return false;
        }

        // Each comes to the side of Tavi on which it is already, so nobody has to go round him. Where the road is too narrow there, because he
        // looks along its edge, it takes the other side.
        private V3 PartyPlace(CrewRunner runner, int number)
        {
            // The view may still be on its way: back to the road, or, when the player looks back, to where Tavi looks, and from there on to the
            // road when it comes near it (CameraRules.GoalOf). Close to the limit his last step decides whether it follows him: then nobody
            // stands before him in either of the two.
            float turned = Math.Abs(MotorMath.DeltaAngle(ViewYaw, _tavi.Yaw));
            bool back = Math.Abs(MotorMath.DeltaAngle(0f, ViewYaw)) > CameraRules.RoadView;
            float his = Math.Abs(MotorMath.DeltaAngle(0f, _tavi.Yaw)) <= CameraRules.RoadView ? 0f : _tavi.Yaw;
            bool follows = turned <= CameraRules.ComesTowards;
            float view = !back ? 0f : follows ? his : ViewYaw;
            bool unsure = back && Math.Abs(turned - CameraRules.ComesTowards) < Unsure;
            float other = !unsure ? view : follows ? ViewYaw : his;
            double yaw = view * Math.PI / 180.0;
            V3 from = runner.Motion.State.Feet;
            double right = (from.X - _tavi.Feet.X) * Math.Cos(yaw) - (from.Z - _tavi.Feet.Z) * Math.Sin(yaw);
            float side = right < 0.0 ? -1f : 1f;
            for (int i = 0; i < FanAngle.Length * 2; i++)
            {
                // The second one looks for its place first where the first one looks second.
                int turn = i % FanAngle.Length;
                float angle = (i < FanAngle.Length ? side : -side) * FanAngle[turn < 2 ? (turn + number) % 2 : turn];
                if (angle < PanelFrom && TryFanPlace(runner.Id, view, other, angle, out V3 place))
                {
                    return place;
                }
            }

            return RoundTheKey(runner.Id, view, other, from);
        }

        // Others have all places in the picture: it takes the nearest free one round the key, and stays where it is when that is one.
        private V3 RoundTheKey(int id, float view, float other, V3 from)
        {
            BankData bank = _course.Data(_tavi.Area).bank;
            V3 key = _course.ToWorld(_tavi.Area, bank.m, bank.u);
            float x = from.X - key.X, z = from.Z - key.Z;
            double own = Math.Atan2(x, z);
            float far = Math.Max(bank.diameter * 0.5f + OffKey, Math.Min(FarthestFromKey, (float)Math.Sqrt(x * x + z * z)));
            V3 best = OnPlaza(from);
            bool found = false;
            for (int i = 0; i < KeyPlaces; i++)
            {
                // To the one side and to the other, farther each time.
                double way = own + (i % 2 == 0 ? i / 2 : -(i + 1) / 2) * 2.0 * Math.PI / KeyPlaces;
                var place = new V3(key.X + far * (float)Math.Sin(way), _tavi.Feet.Y, key.Z + far * (float)Math.Cos(way));
                V3 inside = OnPlaza(place);
                if (inside.X != place.X || inside.Z != place.Z || HidesTavi(view, place) || HidesTavi(other, place))
                {
                    continue;
                }

                if (_plans.IsFree(id, place, Beside))
                {
                    return place;
                }

                best = found ? best : place;
                found = true;
            }

            return best;
        }

        // Whether somebody at this place stands in Tavi, or between him and the camera.
        private bool HidesTavi(float view, V3 place)
        {
            double yaw = view * Math.PI / 180.0;
            double x = place.X - _tavi.Feet.X, z = place.Z - _tavi.Feet.Z;
            double ahead = x * Math.Sin(yaw) + z * Math.Cos(yaw);
            double beside = Math.Abs(x * Math.Cos(yaw) - z * Math.Sin(yaw));
            return x * x + z * z < BehindTavi * BehindTavi || (ahead < 0.0 && beside < ClearOfTavi);
        }

        // Goes away from Tavi, always at the same angle in the picture, until the place is off the key and nobody has a place next to it.
        private bool TryFanPlace(int id, float view, float other, float angle, out V3 place)
        {
            BankData bank = _course.Data(_tavi.Area).bank;
            double beside = angle * Math.PI / 180.0;
            V3 key = _course.ToWorld(_tavi.Area, bank.m, bank.u);
            float off = bank.diameter * 0.5f + OffKey;
            place = _tavi.Feet;
            for (float far = BehindTavi; far < FarthestFan; far += 0.1f)
            {
                double way = view * Math.PI / 180.0 + beside + Math.Asin(Math.Max(-1.0, Math.Min(1.0, Math.Sin(beside) * ViewBack / far)));
                place = new V3(_tavi.Feet.X + far * (float)Math.Sin(way), _tavi.Feet.Y, _tavi.Feet.Z + far * (float)Math.Cos(way));
                double x = place.X - key.X, z = place.Z - key.Z;
                if (x * x + z * z >= off * off && (other == view || !HidesTavi(other, place)) && _plans.IsFree(id, place, Beside))
                {
                    V3 inside = OnPlaza(place);
                    return inside.X == place.X && inside.Z == place.Z;
                }
            }

            return false;
        }

        // The nearest place that is neither at the edge nor in one of the two gates.
        private V3 OnPlaza(V3 place)
        {
            AreaData plaza = _course.Data(_tavi.Area);
            float at = _tavi.M + place.Z - _tavi.Feet.Z;
            float m = Math.Max(FanEdge, Math.Min(plaza.go.lineM - BehindTavi, at));
            _course.TryWidth(_tavi.Area, m, out float middle, out float half);
            float u = _tavi.U - (place.X - _tavi.Feet.X);
            float inside = Math.Max(middle - half + FanEdge, Math.Min(middle + half - FanEdge, u));
            return m == at && inside == u ? place : _course.ToWorld(_tavi.Area, m, inside);
        }

        // They cheer in turn, because one emote at a time is the rule of the whole screen.
        private void TickParty(float dt)
        {
            _cheerIn -= dt;
            if (!_party || _cheers == 0 || _cheerIn > 0f)
            {
                return;
            }

            int fan = _fans[_cheers % _fans.Length];
            fan = Cheers(fan) ? fan : _fans[(_cheers + 1) % _fans.Length];
            if (!Cheers(fan))
            {
                // Nobody is there yet: who comes later has all of them.
                return;
            }

            _cheerIn = PartyEvery;
            _cheers--;
            Show(_runners[fan], CrewEmote.Cheer, false);
        }

        private bool Cheers(int fan)
        {
            return fan >= 0 && _runners[fan].Place == CrewPlace.Road && Distance(_runners[fan]) < CheerWithin;
        }

        // The plaza from which nobody of the crew goes on. It asks for the place: the zone changes 3 m before a gate already, and Tavi may
        // turn round there. It does not ask for the last zone: behind a fence in the yard that is zone 2, and the plaza behind the fence is
        // got ready all the same.
        private bool EndsHere(AreaId plaza)
        {
            return Road.NumberOf(plaza) >= Road.ZoneCount || _course.IsShut(plaza) || _course.Data(plaza + 1) == null;
        }

        private void TickOnPlaza(CrewRunner runner, float dt)
        {
            if ((runner.Motion.State.Area == _tavi.Area && JoinParty(runner)) || runner.Choice != PlazaChoice.None)
            {
                return;
            }

            AreaId plaza = runner.Motion.State.Area;
            bool shut = EndsHere(plaza);
            bool slow = !shut && IsTooSlow(runner, plaza + 1);
            bool stuck = slow && HasShutter(plaza + 1);

            // Behind that gate somebody waits up on the hill. So whoever is here stays while he comes and sees nobody.
            bool stays = !shut && _tavi.Area == _zoneArea && _emptyFor > 0f && WaitsOnHill(plaza + 1);
            if (!shut && !stuck && !stays && GoesStraightOn(runner, plaza + 1, runner.Motion.State.Feet.Z > _tavi.Feet.Z + AheadOfTavi))
            {
                // Nobody is left to warm up behind the next gate, and whoever stops here is behind Tavi from then on. So the first one
                // who comes before him goes straight on, and there is somebody in front of him in the yard.
                if (IsWithHimAlone(runner))
                {
                    if (runner.Brain.Task != CrewTask.Stand)
                    {
                        runner.Brain.Send(CrewTask.Stand, _course.ToWorld(plaza, _course.Data(plaza).go.lineM - WaitsBeforeGate, SlotU[0]), 180f, true);
                    }

                    return;
                }

                Go(runner, _apronFilled++);
                return;
            }

            if (runner.Slot < 0)
            {
                runner.Slot = SlotFrom(_slots++, plaza);
                runner.Brain.Send(CrewTask.Stand, _course.ToWorld(plaza, SlotM[runner.Slot], SlotU[runner.Slot]), -90f, true);
                return;
            }

            if (stays)
            {
                return;
            }

            if (runner.ChoiceIn < 0f)
            {
                runner.ChoiceIn = runner.Brain.AtSpot || runner.Brain.StoodFor > WaitsLong ? 0.5f + runner.Brain.Part.Dice : -1f;
                return;
            }

            runner.ChoiceIn = Math.Max(0f, runner.ChoiceIn - dt);
            if (runner.ChoiceIn > 0f)
            {
                return;
            }

            if (shut || stuck)
            {
                // No zone behind this plaza needs starters: everybody takes the prize here. And so does who could not get through that zone: its
                // next run begins at the level for it.
                TakePrize(runner);
                return;
            }

            Decide(runner, slow);
        }

        // Whether nobody but this one is there to cheer when he takes the prize. Then it waits before the gate until he is past the Bank key:
        // nobody comes back through a gate. Not where somebody has to set off before he comes to the gate.
        private bool IsWithHimAlone(CrewRunner runner)
        {
            AreaId plaza = runner.Motion.State.Area;
            BankData bank = _course.Data(plaza).bank;
            bool goesOn = _tavi.Area == plaza && _tavi.Velocity.Z > StandingSpeed && _tavi.M > bank.m + (bank.diameter * 0.5f);
            if (goesOn || SetsOffEarly(plaza + 1))
            {
                return false;
            }

            foreach (CrewRunner other in _runners)
            {
                RunnerState state = other.Motion.State;
                bool comes = state.Area == plaza || (state.Area == _zoneArea && state.Feet.Z > _tavi.Feet.Z - ComesAlong && state.Mode != RunnerMode.KnockedOut);
                if (other != runner && other.Place == CrewPlace.Road && comes)
                {
                    return false;
                }
            }

            return true;
        }

        // Bank or go: by its own need, but the two groups never differ by more than one, and five stay free for the next zone. Who is too slow for
        // that zone rather banks.
        private void Decide(CrewRunner runner, bool slow)
        {
            int prize = GearTable.Prize(_zone);
            int pair = _progress().sneakers;
            bool pays = SneakersOf(runner.Id) < pair && runner.Medals + prize >= GearTable.SneakerPrice(pair);
            bool bank = slow || (_banked == _goes ? pays || runner.Member.banksInDoubt : _banked < _goes);
            int outNow = 0;
            foreach (CrewRunner other in _runners)
            {
                outNow += other.KnockedOut || other.Choice == PlazaChoice.Bank || MayStillFail(other) ? 1 : 0;
            }

            if (bank && outNow < _roster.Data.mostOut)
            {
                TakePrize(runner);
                return;
            }

            Go(runner, _course.Data(runner.Motion.State.Area).crew.apronU.Length + _goes);
        }

        // Whoever is still on the road before the plaza with its mistake to come may be out before Tavi goes on.
        private bool MayStillFail(CrewRunner runner)
        {
            return _zone >= MayFailFrom && runner.Place == CrewPlace.Road && runner.Motion.State.Area == _zoneArea && runner.Brain.Part.Slip != Slip.None;
        }

        private void TakePrize(CrewRunner runner)
        {
            _banked++;
            runner.Choice = PlazaChoice.Bank;
            runner.Medals += GearTable.Prize(_zone);
            Show(runner, CrewEmote.Medal, false);
        }

        // From here on the slot is its place behind the gate.
        private void Go(CrewRunner runner, int spot)
        {
            _goes++;
            runner.Slot = spot;
            runner.Choice = PlazaChoice.Go;
            if (NarrowBehindGate)
            {
                GoInFile(runner, spot < ApronPlaces());
                return;
            }

            if (HasShutter(NextZone(_zone)))
            {
                // Nobody gets farther than the shutter before Tavi comes.
                runner.Brain.Send(CrewTask.Stand, ShutterSpot(NextZone(_zone), spot), 0f, true);
                return;
            }

            runner.Brain.Send(CrewTask.Stand, _course.ToWorld(NextZone(_zone), BehindGateM, BehindGateU), 0f, true);
        }

        // A run of its own, as Tavi could begin one with a head start. It is over with what happened in the zone before.
        private static void StartAnew(CrewRunner runner)
        {
            runner.Used = false;
            runner.Rests = true;
            runner.KnockedOut = false;
            runner.ComesBack = false;
            runner.Choice = PlazaChoice.None;
            runner.ChoiceIn = -1f;
            runner.Slot = -1;
        }

        // ---- the start behind a Go gate

        // Five starters: those on the apron, those who go with Tavi, the reserve, and those left behind, where they really are. Who has
        // banked or was knocked out in the zone before is away now, and is the reserve of this one.
        private void OpenZone(int zone, AreaId area)
        {
            _zone = zone;
            _zoneArea = area;
            _clock = 0f;
            _gateEntries = 0;
            _sinceLater = 0f;
            _lowFor = 0f;
            _starters.Clear();
            if (SetsOffEarly(area))
            {
                // The first one is on the belts already, or on the hill.
                _rolledOff = false;
                Collect(runner => runner.Place == CrewPlace.Road && runner.Motion.State.Area == area);
            }

            Collect(runner => runner.Place == CrewPlace.Apron);
            if (BeginsToFall(area))
            {
                // Two before him and one at his heels. Nobody could follow them, and the others are kept for the rest on the way.
                Collect(runner => runner.Id == _heel, FadeStarters);
                Collect(runner => runner.Place == CrewPlace.Road && runner.Choice == PlazaChoice.Go, FadeStarters);
            }
            else
            {
                Collect(runner => runner.Place == CrewPlace.Road && runner.Choice == PlazaChoice.Go);
                Collect(runner => runner.Place == CrewPlace.Away && runner.TakesPart && !runner.Used && !runner.KnockedOut && Bodies() < MostDrawn);
                Collect(runner => runner.Place == CrewPlace.Road && runner.Choice == PlazaChoice.None);
            }

            OpenFade(zone, area);
            if (HasShutter(area))
            {
                _deck.DrawAtGate(_run, zone, _starters, _parts, Math.Max(1, _inside));
            }
            else
            {
                _deck.DrawAtGate(_run, zone, _starters, _parts, behind: BeginsToFall(area) ? _starters.IndexOf(_heel) : -1);
            }

            foreach (CrewRunner runner in _runners)
            {
                int role = _starters.IndexOf(runner.Id);
                bool stays = runner.Place != CrewPlace.Away && runner.Choice != PlazaChoice.Bank;
                runner.Starter = role >= 0;
                runner.Met = false;
                FillBars(runner);
                AreaId next = NextZone(zone);
                bool before = zone < Road.ZoneCount && (HasShutter(next) || BeginsWithBelts(next) || BeginsOnHill(next) || BeginsToFall(next) || BeginsWithSwings(next));
                runner.FailsNext = (area == AreaId.Zone2 || area == AreaId.Zone3 || before) && _deck.FailsAtGate(_run, zone + 1, runner.Id);
                runner.Used = role >= 0 || runner.Place != CrewPlace.Away || runner.KnockedOut;
                if (role >= 0)
                {
                    ChangeZone(runner, _parts[role]);
                }
                else if (stays)
                {
                    ChangeZone(runner, _deck.DrawLater(_run, zone, runner.Id));
                }

                if (stays && runner.Place == CrewPlace.Road)
                {
                    runner.Brain.Race();
                }

                if (runner.Choice != PlazaChoice.Bank)
                {
                    // On the next plaza it chooses anew, at a place of its own there.
                    runner.Choice = PlazaChoice.None;
                    runner.ChoiceIn = -1f;
                    runner.Slot = -1;
                }

                if (runner.KnockedOut && runner.Place == CrewPlace.Away)
                {
                    StartAnew(runner);
                }
            }

            LineUpAtCards(area);
            _apronFilled = 0;
            _inside = 0;
            _leads = false;
            _slots = 0;
            _banked = 0;
            _goes = 0;
            _hillFilled = false;
            _crestFilled = false;
            _race.Begin(zone, _starters);
        }

        // One who is still on the islands, in the yard or on the hill, behind Tavi, keeps the way it has chosen there.
        private static void ChangeZone(CrewRunner runner, in CrewPart part)
        {
            RunnerState state = runner.Motion.State;
            bool still = state.Area == AreaId.Zone1 || (state.Area == AreaId.Zone2 && part.Zone > 2) || (state.Area == AreaId.Zone3 && part.Zone > 3);
            if (runner.Place == CrewPlace.Road && still)
            {
                runner.Brain.ChangePart(part);
                return;
            }

            runner.Brain.BeginZone(part, state.U >= 0f && runner.Place != CrewPlace.Away ? 1 : -1);
        }

        // Those who will be on the road of the new zone. With seven of them nobody else can come through the gate and be drawn.
        private int Bodies()
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                count += (runner.Place != CrewPlace.Away && runner.Choice != PlazaChoice.Bank) || (runner.Place == CrewPlace.Away && _starters.Contains(runner.Id)) ? 1 : 0;
            }

            return count;
        }

        private void Collect(Predicate<CrewRunner> belongs, int most = CrewRoster.Starters)
        {
            // In each group the one who is farthest along the road comes first.
            while (_starters.Count < most)
            {
                CrewRunner best = null;
                foreach (CrewRunner runner in _runners)
                {
                    bool can = belongs(runner) && !_starters.Contains(runner.Id);
                    if (can && (best == null || runner.Motion.State.Feet.Z > best.Motion.State.Feet.Z))
                    {
                        best = runner;
                    }
                }

                if (best == null)
                {
                    return;
                }

                _starters.Add(best.Id);
            }
        }

        private void StartBehindGate(AreaId plaza)
        {
            // After a head start Tavi stands there and looks round: nobody runs off before he does, or before a moment has gone.
            if (_zone == _startZone && _clock <= LooksRound && Math.Abs(_tavi.Velocity.Z) < StandingSpeed)
            {
                return;
            }

            // In file all set off together, before he is too near to one of them. In the alley each for itself: one runs beside him, and the
            // one in the pocket goes with the wind that begins when he comes through the gate.
            bool alley = _zoneArea == AreaId.Zone4 || BeginsWithSwings(_zoneArea);
            bool narrow = !alley && CrewFiles.BeginsNarrow(_course, _zoneArea);
            bool together = narrow && (FallsBehindGate() || SetsOffInFile());
            bool shutter = HasShutter(_zoneArea);
            float line = _course.ToWorld(plaza, _course.Data(plaza).go.lineM, 0f).Z;
            foreach (CrewRunner runner in _runners)
            {
                if (runner.Place == CrewPlace.Apron && runner.Brain.Task != CrewTask.Race)
                {
                    if (runner.Motion.State.Area >= CourseMap.PlazaBehind(_zone) || WaitsAtBeacon(runner))
                    {
                        // It warms up behind the next gate already, or beside him at a beacon.
                        continue;
                    }

                    float lead = runner.Brain.Part.Role == CrewRole.Front ? 6f : runner.Brain.Part.Role == CrewRole.Pace ? 4.5f : 3f;
                    float ahead = runner.Motion.State.Feet.Z - _tavi.Feet.Z;
                    bool late = _tavi.Feet.Z >= line && _clock > 1.5f;
                    if (narrow)
                    {
                        lead = float.MinValue;
                        late = together;
                    }
                    else if (alley && runner.Brain.Part.Role == CrewRole.Front)
                    {
                        late = _tavi.Area == _zoneArea;
                    }
                    else if (shutter)
                    {
                        // The shutter holds them longer than any of these looks.
                        late = _tavi.Feet.Z >= line;
                    }
                    else if (SetsOffEarly(_zoneArea) && _zone != _startZone)
                    {
                        // The first one has set off already. The next one follows while Tavi is still far enough behind it.
                        lead = PaceLead;
                    }

                    if (ahead <= lead + 0.4f || late)
                    {
                        runner.Place = CrewPlace.Road;
                        runner.Brain.Race();
                    }
                }
                else if (runner.Place == CrewPlace.Away && runner.Starter && !runner.KnockedOut && !runner.ComesBack && _tavi.Feet.Z >= line)
                {
                    ComeThroughGate(runner, plaza, line);
                }
            }
        }

        // The reserve comes through the gate behind Tavi, 1.0 and 2.0 s later; in the alley chase and fifth 3.0 and 4.0 s. It is put on the
        // plaza behind the camera.
        private void ComeThroughGate(CrewRunner runner, AreaId plaza, float line)
        {
            V3 gate = _course.ToWorld(plaza, 0f, BehindGateU);
            float speed = SpeedLadder.TopSpeed(runner.Level);
            CrewRole role = runner.Brain.Part.Role;
            bool late = (_zoneArea == AreaId.Zone4 || BeginsWithSwings(_zoneArea)) && role > CrewRole.Quick;
            float seconds = !late ? 1 + _gateEntries : role == CrewRole.Chase ? 3f : 4f;
            float z = Math.Min(line - 1f, _tavi.Feet.Z - Math.Max(BehindCamera, seconds * speed));
            if (z < gate.Z + 1f || Sees(runner, new V3(gate.X, gate.Y, z)) || DrawnCount() >= MostDrawn)
            {
                return;
            }

            _gateEntries++;
            Prepare(runner, _zone);
            Put(runner, new V3(gate.X, gate.Y, z), 0f, CrewPlace.Road, PlacementReason.GateEntry);
            runner.Brain.Race();
        }
    }
}
