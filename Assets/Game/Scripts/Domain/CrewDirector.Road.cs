using System;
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
        // the metre of zone 1 from which the last one is kept in any case.
        private const float KeepsUp = 6.6f;
        private const float KeptFromM = 126f;
        private const int Everybody = 2;
        private const float StopTime = 1f;
        private const float WaitsLong = 0.5f;
        private const float BetweenArrivals = 1.5f;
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
        private const float ApronFromM = 130f;
        private const float GateOpens = 3f;
        private const float BehindGateU = -5f;
        private const float BehindGateM = 1.7f;
        private const float BesideGateLine = 3.2f;
        private const float AheadOfTavi = 2f;
        private const float GoerAlong = 2.7f;
        private const float GoerSide = 1.7f;
        private const int GoersInRow = 3;

        // A newcomer starts this far below the powder, so that rounding cannot decide whether its head shows.
        private const float UnderPowder = 0.05f;

        // Waiting places on the plaza in two files, 2.6 m apart along the road and 1.7 m sideways. The rule is 1.5 m, and who
        // stands there has stopped up to 0.1 m beside its place. A runner keeps 0.95 m from the edge, so the outer file is at -7.05 at most,
        // and the inner one lies 0.1 m outside the waiting area of plaza.json (u -5.5 to -7.5), on the side away from the edge.
        private static readonly float[] SlotM = { 8.2f, 10.8f, 13.4f, 8.2f, 10.8f, 13.4f, 5.6f, 5.6f };
        private static readonly float[] SlotU = { -5.4f, -5.4f, -5.4f, -7.1f, -7.1f, -7.1f, -5.4f, -7.1f };

        // When Tavi has banked: how often somebody cheers, seconds between two cheers, and the places beside the Bank key, from its middle.
        // They are outside the strip that belongs to Tavi, on the side from which each of them comes: nobody has to cross it.
        private const int PartyCheers = 5;
        private const float PartyEvery = 1.3f;
        private const float FanU = 3.3f;
        private static readonly float[] FanM = { 2.9f, 0.2f };

        private readonly int[] _fans = { -1, -1 };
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
            if (_begun && _mode > 0 && area == AreaId.Zone2 && _zone == 1)
            {
                OpenZone(2, AreaId.Zone2);
            }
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
            _party = false;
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

            AreaData plaza = _course.Data(AreaId.Plaza1);
            bool going = _tavi.Area == AreaId.Plaza1 && _tavi.M >= plaza.go.lineM - GateOpens && _tavi.Velocity.Z > StandingSpeed && Math.Abs(_tavi.U - plaza.go.u) < plaza.go.opening * 0.5f;
            if (_zone == 1 && !_ended && going)
            {
                OpenZone(2, AreaId.Zone2);
            }

            if (_zone == 2)
            {
                StartBehindGate();
            }

            TickPlaza(dt);
            TickParty(dt);
            if (!_ended)
            {
                FillNextApron();
                TickArrivals(dt);
            }
        }

        // ---- who comes in later

        private void TickArrivals(float dt)
        {
            _sinceLater += dt;
            bool zone = _tavi.Area == AreaId.Zone1 || _tavi.Area == AreaId.Zone2;
            if (!zone || (_tavi.Mode != RunnerMode.Run && _tavi.Mode != RunnerMode.Air))
            {
                return;
            }

            // A quick Tavi is past the one right before him in a moment, and a place for the next has to be far enough ahead of him.
            int seen = 0;
            float least = _tavi.Velocity.Z >= Outruns ? _tavi.Velocity.Z * SoonPast : float.MinValue;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                RunnerState state = _runners[id].Motion.State;
                seen += _runners[id].Place != CrewPlace.Away && state.Feet.Z - _tavi.Feet.Z > least && CrewSight.InView(_tavi, ViewYaw, state) ? 1 : 0;
            }

            _lowFor = seen < 2 ? _lowFor + dt : 0f;
            _standsFor = Math.Abs(_tavi.Velocity.Z) < StandingSpeed ? _standsFor + dt : 0f;
            _emptyFor = seen < 1 ? _emptyFor + dt : 0f;
            if (_lowFor < LowTime || _sinceLater < BetweenArrivals || DrawnCount() >= MostDrawn)
            {
                return;
            }

            int kept = _starters.Count <= StartWithQuick ? ApronPlaces() : 1;
            bool alone = seen == 0 && !_leaves && _tavi.M < KeptFromM;
            if (_mode == Everybody && _zone == 1 && _apronFilled == 0 && Reserve() <= kept && !alone)
            {
                // The last one is kept for the apron of the yard, or everybody would enter it behind Tavi. A slow Tavi who is alone
                // early on the road gets it there all the same: the others come after him to the plaza. A quick one leaves them behind
                // at every gap and would run over the plaza and half of the yard alone. When only a few take part the road needs
                // everybody.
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

        private static bool InReserve(CrewRunner runner)
        {
            return runner.TakesPart && !runner.Used && !runner.KnockedOut && runner.Place == CrewPlace.Away;
        }

        private bool Arrive(CrewRunner runner)
        {
            float speed = (float)Math.Sqrt(_tavi.Velocity.X * _tavi.Velocity.X + _tavi.Velocity.Z * _tavi.Velocity.Z);
            if (speed < StandingSpeed)
            {
                // A short look at a gap is no stop: whoever comes from behind would not be seen before Tavi runs on.
                return _standsFor > StopTime && ArriveBehind(runner);
            }

            return _tavi.Area == AreaId.Zone1 ? ArriveFromPowder(runner, speed) : ArriveBehindFence(runner);
        }

        // Tavi stands: it comes running from 12 m behind, outside the camera.
        private bool ArriveBehind(CrewRunner runner)
        {
            float z = _tavi.Feet.Z - BehindStanding;
            AreaId area = _course.AreaAt(z);
            _course.ToRoad(area, 0f, z, out float m, out _);
            if (area == AreaId.Hall || !_course.TryWidth(area, m, out float middle, out float half))
            {
                return false;
            }

            int side = _tavi.U >= middle ? -1 : 1;
            V3 at = _course.ToWorld(area, m, middle + side * Math.Min(half - 1f, 5f));
            if (Sees(runner, at) || !_course.TryGround(at.X, at.Z, out _))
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
            runner.Brain.BeginZone(_deck.DrawLater(_run, _zone, runner.Id), side);
            runner.Brain.Race();
            Put(runner, at, 0f, CrewPlace.Road, PlacementReason.LaterArrival);
        }

        // ---- the next apron

        // Up to two of the reserve warm up behind the next gate. Each stands behind a post of it until Tavi is near enough to count
        // the people there, and then comes out to its place.
        private void FillNextApron()
        {
            if (_apronFilled >= ApronPlaces() || _zone != 1 || _tavi.Area != AreaId.Zone1 || _tavi.M < ApronFromM)
            {
                return;
            }

            CrewRunner runner = NextReserve();
            GoData go = _course.Data(AreaId.Plaza1).go;
            V3 line = _course.ToWorld(AreaId.Plaza1, go.lineM, go.u);
            V3 spot = ApronSpot(_apronFilled);
            V3 at = _cover.PostPlace(line.X, line.Z, go.opening, spot.X >= line.X ? 1 : -1);
            if (runner == null || DrawnCount() >= MostDrawn || Sees(runner, at))
            {
                return;
            }

            _apronFilled++;
            Prepare(runner, _zone + 1);
            runner.Used = true;
            Put(runner, at, 0f, CrewPlace.Apron, PlacementReason.NextApron);
            runner.Brain.Send(CrewTask.WarmUp, spot, 0f, false);
        }

        // The two places of the data, one on each side of the line through the gate and both in its opening: so whoever warms up there is
        // seen from the last island on. The gate stands beside the middle of the road; 3.5 m from the middle would be behind its post.
        // Then more on the sky side for those who go.
        private V3 ApronSpot(int number)
        {
            AreaData plaza = _course.Data(AreaId.Plaza1);
            if (number < plaza.crew.apronU.Length)
            {
                float side = plaza.crew.apronU[number] >= plaza.go.u ? BesideGateLine : -BesideGateLine;
                return _course.ToWorld(AreaId.Zone2, plaza.crew.apronM[number & 1], plaza.go.u + side);
            }

            // Three in a row and then a second row behind it, with the room they need when they jog on the spot.
            int goer = number - plaza.crew.apronU.Length;
            float m = plaza.crew.apronM[0] + GoerAlong * (goer / GoersInRow);
            return _course.ToWorld(AreaId.Zone2, m, BehindGateU - 2f - GoerSide * (goer % GoersInRow));
        }

        // ---- the plaza

        private void TickPlaza(float dt)
        {
            bool gone = _zone > 1;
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
                        Remove(runner);
                    }

                    continue;
                }

                if (area == plaza && runner.Place == CrewPlace.Road)
                {
                    TickOnPlaza(runner, dt);
                }
                else if (area == AreaId.Zone2 && runner.Choice == PlazaChoice.Go && !gone && runner.Place == CrewPlace.Road)
                {
                    // Through the gate: it warms up behind it until Tavi comes.
                    runner.Place = CrewPlace.Apron;
                    runner.Brain.Send(CrewTask.WarmUp, ApronSpot(runner.Slot), 0f, false);
                }
            }
        }

        // Tavi has banked: the two nearest on the plaza come to the key and look at him. In front of a shut gate everybody takes the
        // prize, so nobody there has an errand of its own.
        private void OpenParty()
        {
            bool shut = _course.IsShut(_tavi.Area);
            _party = true;
            _cheers = PartyCheers;
            _cheerIn = PartyEvery;
            for (int i = 0; i < CrewRoster.Count; i++)
            {
                CrewRunner runner = _runners[_nearest[i]];
                if (runner.Place == CrewPlace.Road && runner.Motion.State.Area == _tavi.Area && (shut || runner.Choice != PlazaChoice.Bank))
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
                    BankData bank = _course.Data(_tavi.Area).bank;
                    V3 at = _course.ToWorld(_tavi.Area, bank.m + FanM[i], bank.u + (runner.Motion.State.U > bank.u ? FanU : -FanU));
                    double yaw = Math.Atan2(_tavi.Feet.X - at.X, _tavi.Feet.Z - at.Z) * 180.0 / Math.PI;
                    runner.Brain.Send(CrewTask.Stand, at, (float)yaw, true);
                    if (runner.Choice == PlazaChoice.None && _course.IsShut(_tavi.Area))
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

        // They cheer in turn, because one emote at a time is the rule of the whole screen.
        private void TickParty(float dt)
        {
            _cheerIn -= dt;
            if (!_party || _cheers == 0 || _cheerIn > 0f)
            {
                return;
            }

            int fan = _fans[_cheers % _fans.Length] >= 0 ? _fans[_cheers % _fans.Length] : _fans[0];
            if (fan < 0 || _runners[fan].Place != CrewPlace.Road || Distance(_runners[fan]) >= CheerWithin)
            {
                // Nobody is there yet: who comes later has all of them.
                return;
            }

            _cheerIn = PartyEvery;
            _cheers--;
            Show(_runners[fan], CrewEmote.Cheer, false);
        }

        private void TickOnPlaza(CrewRunner runner, float dt)
        {
            if (JoinParty(runner) || runner.Choice != PlazaChoice.None)
            {
                return;
            }

            AreaId plaza = runner.Motion.State.Area;
            bool shut = _course.IsShut(plaza);
            if (!shut && _apronFilled == 0 && Reserve() == 0 && runner.Motion.State.Feet.Z > _tavi.Feet.Z + AheadOfTavi)
            {
                // Nobody is left to warm up behind the next gate, and whoever stops here is behind Tavi from then on. So the first one
                // who comes before him goes straight on, and there is somebody in front of him in the yard.
                Go(runner, _apronFilled++);
                return;
            }

            if (runner.Slot < 0)
            {
                runner.Slot = _slots++ % SlotM.Length;
                runner.Brain.Send(CrewTask.Stand, _course.ToWorld(plaza, SlotM[runner.Slot], SlotU[runner.Slot]), -90f, true);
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

            if (shut)
            {
                // No zone behind this gate needs starters: everybody takes the prize here.
                TakePrize(runner);
                return;
            }

            Decide(runner);
        }

        // Bank or go: by its own need, but the two groups never differ by more than one, and five stay free for the next zone.
        private void Decide(CrewRunner runner)
        {
            int prize = GearTable.Prize(_zone);
            int pair = _progress().sneakers;
            bool pays = SneakersOf(runner.Id) < pair && runner.Medals + prize >= GearTable.SneakerPrice(pair);
            bool bank = _banked == _goes ? pays || runner.Member.banksInDoubt : _banked < _goes;
            int outNow = 0;
            foreach (CrewRunner other in _runners)
            {
                outNow += other.KnockedOut || other.Choice == PlazaChoice.Bank ? 1 : 0;
            }

            if (bank && outNow < _roster.Data.mostOut)
            {
                TakePrize(runner);
                return;
            }

            Go(runner, _course.Data(AreaId.Plaza1).crew.apronU.Length + _goes);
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
            runner.Brain.Send(CrewTask.Stand, _course.ToWorld(AreaId.Zone2, BehindGateM, BehindGateU), 0f, true);
        }

        // ---- the start behind a Go gate

        // Five starters: those on the apron, those who go with Tavi, the reserve, and those left behind, where they really are.
        private void OpenZone(int zone, AreaId area)
        {
            _zone = zone;
            _zoneArea = area;
            _clock = 0f;
            _gateEntries = 0;
            _sinceLater = 0f;
            _lowFor = 0f;
            _starters.Clear();
            Collect(runner => runner.Place == CrewPlace.Apron);
            Collect(runner => runner.Place == CrewPlace.Road && runner.Choice == PlazaChoice.Go);
            Collect(runner => runner.Place == CrewPlace.Away && runner.TakesPart && !runner.Used && !runner.KnockedOut && Bodies() < MostDrawn);
            Collect(runner => runner.Place == CrewPlace.Road && runner.Choice == PlazaChoice.None);
            _deck.DrawAtGate(_run, zone, _starters, _parts);
            foreach (CrewRunner runner in _runners)
            {
                int role = _starters.IndexOf(runner.Id);
                bool stays = runner.Place != CrewPlace.Away && runner.Choice != PlazaChoice.Bank;
                runner.Starter = role >= 0;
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
            }

            _slots = 0;
            _banked = 0;
            _goes = 0;
            _race.Begin(zone, _starters);
        }

        // One who is still on the islands of the zone before keeps the way it has chosen there.
        private static void ChangeZone(CrewRunner runner, in CrewPart part)
        {
            RunnerState state = runner.Motion.State;
            if (runner.Place == CrewPlace.Road && state.Area == AreaId.Zone1)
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

        private void Collect(Predicate<CrewRunner> belongs)
        {
            // In each group the one who is farthest along the road comes first.
            while (_starters.Count < CrewRoster.Starters)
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

        private void StartBehindGate()
        {
            float line = _course.ToWorld(AreaId.Plaza1, _course.Data(AreaId.Plaza1).go.lineM, 0f).Z;
            foreach (CrewRunner runner in _runners)
            {
                if (runner.Place == CrewPlace.Apron && runner.Brain.Task != CrewTask.Race)
                {
                    float lead = runner.Brain.Part.Role == CrewRole.Front ? 6f : runner.Brain.Part.Role == CrewRole.Pace ? 4.5f : 3f;
                    float ahead = runner.Motion.State.Feet.Z - _tavi.Feet.Z;
                    if (ahead <= lead + 0.4f || (_tavi.Feet.Z >= line && _clock > 1.5f))
                    {
                        runner.Place = CrewPlace.Road;
                        runner.Brain.Race();
                    }
                }
                else if (runner.Place == CrewPlace.Away && runner.Starter && !runner.KnockedOut && _tavi.Feet.Z >= line)
                {
                    ComeThroughGate(runner, line);
                }
            }
        }

        // The reserve comes through the gate behind Tavi, 1.0 and 2.0 s later. It is put on the plaza behind the camera.
        private void ComeThroughGate(CrewRunner runner, float line)
        {
            V3 gate = _course.ToWorld(AreaId.Plaza1, 0f, BehindGateU);
            float speed = SpeedLadder.TopSpeed(runner.Level);
            float z = Math.Min(line - 1f, _tavi.Feet.Z - Math.Max(BehindCamera, (1 + _gateEntries) * speed));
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
