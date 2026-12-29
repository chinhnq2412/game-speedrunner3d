using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A zone with beacons: the battery bars of the co-players, their way back to a beacon, what becomes of them when Tavi goes back to his, and the
    /// terrace on which their road ends. AI_CO_PLAYERS.md section 8 and the list of zone 9.
    /// </content>
    public sealed partial class CrewDirector
    {
        // The places at a beacon: beside the middle of the road, the way between two rows and two files, and how far the first row lies before the
        // place to which Tavi goes back. The road there is 12 m wide at least, and he runs along the middle.
        private const float PadSide = 3.2f, PadFile = 1.7f, PadFirst = 1.6f, PadRow = 2.5f;
        private const int PadRows = 2, PadFiles = 2;

        // Whoever warms up there walks in a circle: so far from the middle of it nothing may carry it away.
        private const float PadCircle = 1.5f;

        // Whoever is thrown out of the picture stands so far before the pair, the roller or the tyres that had it.
        private const float BeforeDanger = 2.5f;

        // One after the other they set off with him: at so many metres before him, the next one so much later.
        private const float PadLead = 6f, PadLeadStep = 1.2f;

        // Those who wait in a rest farther on set off while he is still so far behind, one after the other: together they would run into each other.
        private const float RestLead = 72f, RestLeadStep = 9f;

        // One waits on the hill, so far above its foot, on a lane down which no tyre comes for the longest time. It is as far as he sees well.
        private const float FirstOnHill = 28f, LooksUp = 6f;

        // One waits on the crest, before the first pair of heads: metres behind the beginning of that rest, and from the middle of the road. Before a
        // Tavi who comes on foot both are there before he can see so far.
        private const float CrestM = 1.5f, CrestU = 3.3f, CrestFill = 40f;

        // Somebody waits on the crest only while so many others whom he has left behind can begin anew: later they come through the gate and out of the
        // hatches, and the reserve stays for the last hut of the zone before and for the deck that falls.
        private const int LeftForLater = 3;

        // Two wait for him before the first group on the deck that falls. The reserve is for the hatches too. Whoever is so near is with him, and two are
        // at his beacon when he comes back to it.
        private const int DeckBefore = 2, KeptForHatches = 2, WithHimAtLeast = 2;
        private const float CompanyWithin = 12f;

        // So far before the danger of its card somebody waits for Tavi.
        private const float BeforeCard = 5f;

        // Seconds between two cheers on the terrace.
        private const float TerraceCheerEvery = 1.3f;

        // In a rest in which he stands for longer than this, up to two who have waited there for a moment sit down. Their places: so far before him,
        // the next one behind it, from the ends of the rest, from the edge of the road and from his strip.
        private const float SitsAfter = 3f, SitsWaited = 0.4f, ComesBackFrom = 40f, Thinks = CrewBrain.StepsPerThought / 60f, SeatBefore = 4f, SeatLeast = 1f, SeatStep = 2.4f, SeatFromEnd = 2.2f, SeatIn = 1f, SeatSpare = 0.3f;
        private const int MostSeats = 2;

        // Who comes to a stop nearer than this to one who sits stands in its seat. It goes to a free place, which can also be so far inside of the seats.
        private const float InSeat = 1f, BesideSeat = PadFile + 0.05f;

        // The rows of seats, in steps from the first one: the next one behind it, and one nearer to him.
        private static readonly int[] SeatRows = { 0, 1, -1 };

        private readonly HillBeat[] _hills;
        private float _backAt;
        private bool _linedUp;
        private bool _hillFilled;
        private bool _crestFilled;
        private readonly List<int> _guests = new List<int>(CrewRoster.Count);
        private float _terraceCheerIn;

        /// <summary>
        /// Gets the co-players who have come to the terrace before the chase in this run, in their order. They cheer Tavi into it and take the lift
        /// to the Crown: the first ones for its steps.
        /// </summary>
        public IReadOnlyList<int> TerraceGuests => _guests;

        /// <summary>Gives the battery bars that a co-player has left.</summary>
        /// <param name="id">Number.</param>
        /// <returns>The bars; 0 outside a zone with beacons.</returns>
        public int BarsOf(int id)
        {
            return _runners[id].Bars;
        }

        // Whether one is on a road that can fall away: anywhere in a zone that is made of it, else on the deck itself.
        private bool IsOnFade(in RunnerState state)
        {
            FadeData fade = FadeIn(state.Area);
            return fade != null && (HillOf(state.Area) == null || (state.M >= fade.sections[0].from && state.M < fade.sections[0].to));
        }

        private HillBeat HillOf(AreaId area)
        {
            return Road.IsZone(area) && area <= Road.Zone(Road.ZoneCount) ? _hills[Road.NumberOf(area)] : null;
        }

        // Whether the road behind a gate begins with a hill down which tyres roll.
        private bool BeginsOnHill(AreaId area)
        {
            return HillOf(area) != null;
        }

        // Whether somebody sets off before Tavi is at the gate: onto the belts, or up a hill without a shelter, where nobody else could come in before him.
        private bool SetsOffEarly(AreaId area)
        {
            return BeginsWithBelts(area) || WaitsOnHill(area);
        }

        // Whether somebody waits up on the hill of a zone before Tavi comes to its gate.
        private bool WaitsOnHill(AreaId area)
        {
            return HillOf(area)?.GoesOn ?? false;
        }

        // Behind the cut of a head start: one waits on the crest, the one with a mistake before it if there is one, and one is on the hill.
        private int LineUpOnHill(AreaId area)
        {
            int placed = 0;
            for (int i = 0; i < _dangers.Count; i++)
            {
                // The last look at the dangers was one of the run before.
                _dangers[i].Fill(ref _danger);
            }

            if (_starters.Count > ApronPlaces())
            {
                Put(_runners[_starters[placed]], CrestSpot(area), 0f, CrewPlace.Road, PlacementReason.HallOpening);
                placed++;
            }

            if (_starters.Count > placed && TryOnHill(area, out V3 at))
            {
                // The quickest one: he is slow to catch up with it.
                int quick = placed;
                for (int i = placed + 1; i < _starters.Count; i++)
                {
                    quick = _runners[_starters[i]].Level > _runners[_starters[quick]].Level ? i : quick;
                }

                int id = _starters[quick];
                _starters.RemoveAt(quick);
                _starters.Insert(placed, id);
                Put(_runners[id], at, 0f, CrewPlace.Road, PlacementReason.HallOpening);
                placed++;
            }

            return placed;
        }

        private V3 CrestSpot(AreaId area)
        {
            return _course.ToWorld(area, BeatRoad.RestBeforePresses(_course.Data(area)) + CrestM, _visitSide * CrestU);
        }

        // Two or three dangers in a row are too few for somebody who only comes to the one of its card with Tavi: it would run through beside him. So
        // it waits there from the start, and somebody else takes its place on the crest or on the hill.
        private void LineUpAtCards(AreaId area)
        {
            if (!WaitsOnHill(area))
            {
                return;
            }

            foreach (int id in _starters)
            {
                CrewRunner runner = _runners[id];
                bool hidden = runner.Place == CrewPlace.Away || _zone == _startZone || !Sees(runner, runner.Motion.State.Feet);
                CrewPart part = runner.Brain.Part;
                bool has = TryCardSpot(area, part, out V3 at);
                while (has && !IsEmpty(runner, at))
                {
                    // One waits at each danger. The next one is as good, because a card that Tavi has not seen goes on to it as well.
                    part.SlipAt++;
                    has = TryCardSpot(area, part, out at);
                }

                if (hidden && has && (_zone == _startZone || !MaySee(runner, at)))
                {
                    Put(runner, at, 0f, CrewPlace.Road, PlacementReason.HallOpening);
                    runner.Brain.Race();
                }
            }

            V3 crest = CrestSpot(area);
            TakePlace(area, crest);
            CrewRunner next = _zone == _startZone ? NextStarter() : null;
            if (next != null && !_starters.Exists(id => OnHill(_runners[id], area)) && TryOnHill(area, out V3 hill))
            {
                TakePlace(area, hill);
            }

            foreach (CrewRunner runner in _runners)
            {
                if (OnHill(runner, area))
                {
                    runner.Brain.WaitForTavi();
                }
            }
        }

        private bool OnHill(CrewRunner runner, AreaId area)
        {
            RunnerState state = runner.Motion.State;
            AreaData zone = _course.Data(area);
            return runner.Place == CrewPlace.Road && state.Area == area && state.M > zone.ramp.from && state.M < zone.ramp.to;
        }

        private void TakePlace(AreaId area, V3 at)
        {
            CrewRunner next = NextStarter();
            if (next == null || (_zone != _startZone && MaySee(next, at)) || !IsEmpty(next, at))
            {
                return;
            }

            Put(next, at, 0f, CrewPlace.Road, PlacementReason.HallOpening);
            next.Brain.Race();
        }

        // Who would come through the gate behind Tavi.
        private CrewRunner NextStarter()
        {
            int next = _starters.FindIndex(id => _runners[id].Place == CrewPlace.Away || _runners[id].Place == CrewPlace.Hall);
            return next < 0 ? null : _runners[_starters[next]];
        }

        // The rest before the pair or the block of a card; false for a card without one.
        private bool TryCardSpot(AreaId area, in CrewPart part, out V3 at)
        {
            AreaData zone = _course.Data(area);
            float m = float.NaN;
            if ((part.Slip == Slip.Shake || part.Slip == Slip.LookUp) && part.SlipAt <= zone.press.count)
            {
                m = PressClock.StartOf(zone.press, part.SlipAt - 1) - BeforeCard;
            }
            else if (part.Slip == Slip.Roller && part.SlipAt <= zone.belts.blocks.Length)
            {
                m = zone.belts.blocks[part.SlipAt - 1].m - BeforeCard;
            }

            bool deck = (part.Slip == Slip.Early || part.Slip == Slip.Under) && part.SlipAt <= zone.swing.groups.Length;
            m = deck ? zone.swing.groups[part.SlipAt - 1].from - BeforeFirstGroup : m;
            at = float.IsNaN(m) ? default : _course.ToWorld(area, m, -_visitSide * (deck ? SwingSpotU : CrestU));
            return !float.IsNaN(m);
        }

        // A place on the hill, on the lane on which one can stand for the longest time; the nearest one to the middle of the road, where he sees it.
        private bool TryOnHill(AreaId area, out V3 at)
        {
            HillBeat beat = HillOf(area);
            AreaData hill = beat.Data;
            float m = hill.ramp.from + FirstOnHill;
            beat.Rows.Read(InZone(_danger, Road.NumberOf(area)));
            float most = NoTyreFor;
            int best = 0;
            for (int i = 0; i < hill.lanes.count; i++)
            {
                int lane = _visitSide > 0 ? 1 + i : hill.lanes.count - i;
                float u = HillShelter.LaneU(hill, lane);
                float free = 0f;
                while (free < LooksUp && beat.Rows.Depth(m, u, free, TyreRoom, 0f) <= 0f)
                {
                    free += 0.1f;
                }

                bool nearer = best > 0 && Math.Abs(u) < Math.Abs(HillShelter.LaneU(hill, best)) - 0.1f;
                best = free > most + 0.05f || (nearer && free > most - 0.05f) ? lane : best;
                most = Math.Max(most, free);
            }

            at = best > 0 ? _course.ToWorld(area, m, HillShelter.LaneU(hill, best)) : default;
            return best > 0;
        }

        // The same for a Tavi who comes on foot: two are on the hill and on the crest of the next zone before he can see so far.
        private void FillCrest()
        {
            AreaId next = NextZone(_zone);
            if (!WaitsOnHill(next) || EndsHere(CourseMap.PlazaBehind(_zone)) || _tavi.Area != _zoneArea)
            {
                return;
            }

            // The hill is the nearer one of the two, so he sees it first.
            if (!_hillFilled && TryOnHill(next, out V3 at))
            {
                _hillFilled = FillAhead(at);
            }

            _crestFilled = _crestFilled || (LeftBehindForLong() > LeftForLater && FillAhead(CrestSpot(next)));
        }

        // How many whom he left behind have been out of his sight for so long that they may begin anew anywhere.
        private int LeftBehindForLong()
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                count += IsLeftBehind(runner) && runner.LostFor > NewRunAfter ? 1 : 0;
            }

            return count;
        }

        private bool IsLeftBehind(CrewRunner runner)
        {
            bool road = runner.Place == CrewPlace.Road && !runner.KnockedOut && Behind(runner) > 0f;
            return runner.TakesPart && (road || (runner.Place == CrewPlace.Away && !InReserve(runner)));
        }

        // Who begins its next run up there. The reserve is needed in the zone before, where nobody whom he has passed may be ahead of him again: so it is
        // one of those first. It has been out of his sight for 10 s, or for as long as before a road that falls away and he cannot have it within 30 m
        // before the 10 s are over: a quick Tavi has nobody else when he comes there.
        private CrewRunner NextOnHill(V3 at)
        {
            float meets = (at.Z - _tavi.Feet.Z - CrewSight.ViewTo) / SpeedLadder.TopSpeed(_taviLevel);
            CrewRunner best = null;
            foreach (CrewRunner runner in _runners)
            {
                bool soon = runner.Place == CrewPlace.Road && runner.LostFor > CutOffFor && runner.LostFor + meets > NewRunAfter;
                bool free = IsLeftBehind(runner) && (soon || runner.LostFor > NewRunAfter);
                best = free && (best == null || IsBetterOnHill(runner, best)) ? runner : best;
            }

            return best ?? NextReserve();
        }

        // Whom he has not seen for 10 s, then whose card is a mistake in that zone, then the quickest.
        private static bool IsBetterOnHill(CrewRunner runner, CrewRunner other)
        {
            bool isLong = runner.LostFor > NewRunAfter;
            if (isLong != other.LostFor > NewRunAfter)
            {
                return isLong;
            }

            return runner.FailsNext == other.FailsNext ? runner.Member.offset > other.Member.offset : runner.FailsNext;
        }

        // Whoever is on the hill or on its crest before Tavi comes waits there for him.
        private bool WaitsAhead(CrewRunner runner)
        {
            HillBeat hill = HillOf(runner.Motion.State.Area);
            return hill != null && hill.GoesOn && runner.Motion.State.M > hill.Data.ramp.from;
        }

        // Sees counts the camera at its farthest back. Where the sight ends the real one, which is nearer, shows some metres more.
        private bool MaySee(CrewRunner runner, V3 at)
        {
            float ahead = at.Z - _tavi.Feet.Z;
            return Sees(runner, at) || (ahead > CrewSight.FarLimit - FogEdge && ahead < CrewSight.FarLimit);
        }

        private bool FillAhead(V3 at)
        {
            bool near = at.Z - _tavi.Feet.Z <= CrewSight.FarLimit + CrestFill;
            CrewRunner runner = near && DrawnCount() < MostDrawn ? NextOnHill(at) : null;
            if (runner == null || MaySee(runner, at))
            {
                return false;
            }

            if (runner.Place == CrewPlace.Road)
            {
                // Its run in this zone ends here, behind him.
                runner.Starter = false;
                Remove(runner);
            }

            StartAnew(runner);
            Prepare(runner, _zone + 1);
            runner.Used = true;
            Put(runner, at, 0f, CrewPlace.Apron, PlacementReason.NextApron);
            runner.Brain.Send(CrewTask.WarmUp, at, 0f, false);
            return true;
        }

        // ---- the deck of the last beat, which falls behind him

        // The two places before its first group, one on each half, and the one between the groups.
        private V3 DeckSpot(AreaData zone, int place)
        {
            SwingGroupData[] groups = zone.swing.groups;
            float m = place < DeckBefore ? groups[0].from - BeforeFirstGroup : groups[0].to + BehindFirstGroup;
            return _course.ToWorld(_zoneArea, m, (place & 1) == 0 ? SwingSpotU : -SwingSpotU);
        }

        // Whether Tavi is on his way to such a deck, and its rows are there.
        private bool ComesToDeck(AreaData zone)
        {
            bool deck = HillOf(_zoneArea) != null && HasSwings(_zoneArea) && FadeIn(_zoneArea) != null && _course.FadeOf(_zoneArea) != null;
            return deck && _tavi.Area == _zoneArea && _tavi.M < zone.fade.sections[0].from && !_course.FadeOf(_zoneArea).IsAwake(0);
        }

        private int WaitOnDeck(AreaData zone)
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                count += runner.Place == CrewPlace.Road && state.Area == _zoneArea && state.M >= zone.fade.sections[0].from && state.M < zone.fade.sections[0].to ? 1 : 0;
            }

            return count;
        }

        // Nobody gets over it before him, because its bolsters stand until he leaves his beacon, and nobody can follow him. So one of the reserve waits
        // on it for him already, from before he can see so far.
        private void FillDeck()
        {
            AreaData zone = _course.Data(_zoneArea);
            if (_mode != Everybody || !ComesToDeck(zone) || WaitOnDeck(zone) >= DeckBefore || DrawnCount() >= MostDrawn)
            {
                return;
            }

            for (int place = 0; place < DeckBefore; place++)
            {
                V3 at = DeckSpot(zone, place);
                CrewRunner runner = Reserve() > KeptForHatches && at.Z - _tavi.Feet.Z <= CrewSight.FarLimit + CrestFill ? NextReserve() : null;
                if (runner != null && !MaySee(runner, at) && IsEmpty(runner, at))
                {
                    Enter(runner, at, (place & 1) == 0 ? 1 : -1);
                    runner.Brain.ForgetsMistake();
                    runner.Used = true;
                    return;
                }
            }
        }

        // Behind the cut of his way back two at least are at the beacon with him, and somebody waits on the deck again: first those whom he has left
        // behind, then the reserve. At the beacon before the deck one of those who stand there with him goes onto it.
        private void FillAnew(AreaData zone)
        {
            for (int count = WithHim(); count < WithHimAtLeast; count++)
            {
                CrewRunner runner = LeftBehind() ?? (_mode == Everybody ? NextReserve() : null);
                if (runner == null || !TryPad(runner, zone, _backAt + PadFirst, true, out V3 at))
                {
                    break;
                }

                BringTo(runner, at, CrewPlace.Apron);
                runner.Brain.Send(CrewTask.WarmUp, at, 0f, false);
            }

            for (int place = 0; ComesToDeck(zone) && place < DeckBefore && WaitOnDeck(zone) < DeckBefore; place++)
            {
                V3 at = DeckSpot(zone, place);
                CrewRunner runner = LeftBehind() ?? OneTooMany(zone) ?? (_mode == Everybody ? NextReserve() : null);
                if (runner != null && IsEmpty(runner, at))
                {
                    BringTo(runner, at, CrewPlace.Road);
                    runner.Brain.ForgetsMistake();
                    runner.Brain.Race();
                }
            }
        }

        private void BringTo(CrewRunner runner, V3 at, CrewPlace place)
        {
            int side = at.X < 0f ? 1 : -1;
            if (runner.Place == CrewPlace.Away)
            {
                // It is at his beacon, and stays there until he leaves it.
                FillBars(runner);
                runner.Lit = Beacons.At(_course.Data(_zoneArea).beacons, _backAt) + 1;
                runner.Brain.BeginZone(_deck.DrawLater(_run, _zone, runner.Id), side);
            }
            else
            {
                runner.Stop();
                runner.Brain.BeginZone(runner.Brain.Part, side);
            }

            Prepare(runner, _zone);
            runner.Used = true;
            Put(runner, at, 0f, place, PlacementReason.BeaconReturn);
        }

        private bool IsOnZone(CrewRunner runner)
        {
            return (runner.Place == CrewPlace.Road || runner.Place == CrewPlace.Apron) && runner.Motion.State.Area == _zoneArea && runner.Motion.State.Mode == RunnerMode.Run;
        }

        private int WithHim()
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                count += IsOnZone(runner) && Math.Abs(Behind(runner)) < CompanyWithin ? 1 : 0;
            }

            return count;
        }

        // The farthest one behind him.
        private CrewRunner LeftBehind()
        {
            CrewRunner best = null;
            foreach (CrewRunner runner in _runners)
            {
                best = IsOnZone(runner) && Behind(runner) > CompanyWithin && (best == null || Behind(runner) > Behind(best)) ? runner : best;
            }

            return best;
        }

        // At the beacon before the deck: one of those beside him, when enough are left.
        private CrewRunner OneTooMany(AreaData zone)
        {
            bool here = Beacons.At(zone.beacons, _tavi.M) == Beacons.Before(zone.beacons, zone.fade.sections[0].from) && WithHim() > WithHimAtLeast;
            CrewRunner best = null;
            foreach (CrewRunner runner in _runners)
            {
                bool stands = here && IsOnZone(runner) && Math.Abs(Behind(runner)) < CompanyWithin && runner.Motion.State.M < zone.fade.sections[0].from;
                best = stands ? runner : best;
            }

            return best;
        }

        // The cut of his way back to a beacon, told in the step in which it happens. The camera will look along the road there.
        private bool LineUpAtBeacon()
        {
            AreaData zone = _course.Data(_zoneArea);
            if (!TaviReturns || !Beacons.Has(zone) || _tavi.Area != _zoneArea)
            {
                return false;
            }

            ViewYaw = _tavi.Yaw;
            Regroup(zone);
            _linedUp = true;
            return true;
        }

        private void TickBeacons(float dt)
        {
            AreaData zone = _course.Data(_zoneArea);
            if (!Beacons.Has(zone))
            {
                return;
            }

            // From the cut on he is at his beacon, and every danger of the zone begins anew. When nobody has told it the crew see it one step later.
            bool cut = TaviReturns && _tavi.Mode == RunnerMode.Scripted && _taviMode != RunnerMode.Scripted && _tavi.Area == _zoneArea;
            if (cut && !_linedUp)
            {
                Regroup(zone);
            }

            _linedUp = false;

            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                if (runner.Place == CrewPlace.Road && state.Area == _zoneArea)
                {
                    runner.Lit = Math.Max(runner.Lit, Beacons.Before(zone.beacons, state.M) + 1);
                    if (BeatRoad.HasChase(zone) && state.M >= BeatRoad.TerraceFrom(zone) && !_guests.Contains(runner.Id))
                    {
                        _guests.Add(runner.Id);
                    }
                }

                if (runner.ComesBack && runner.Place == CrewPlace.Away && !_ended && DrawnCount() < MostDrawn)
                {
                    TryBeacon(runner, zone);
                }
            }

            LeaveBeacon();
            SitWithHim(zone);
            CheerAtTerrace(zone, dt);
        }

        // A danger or a fall has had it. In a zone with beacons that costs a bar, and only the last one ends its run.
        private void Lose(CrewRunner runner)
        {
            // One who is still on the deck of the zone before is out, though Tavi is in a zone with beacons already.
            bool has = Beacons.Has(_course.Data(runner.Motion.State.Area));
            bool beacons = has && runner.Bars > 1;
            runner.Bars = has ? Math.Max(0, runner.Bars - 1) : 0;
            runner.ComesBack = beacons;
            if (beacons)
            {
                runner.Brain.ForgetsMistake();
                return;
            }

            runner.KnockedOut = true;
            runner.Starter = false;
        }

        private void FillBars(CrewRunner runner)
        {
            AreaData zone = _course.Data(_zoneArea);
            runner.Bars = Beacons.Has(zone) ? zone.beacons.bars : 0;
            runner.Lit = 0;
            runner.ComesBack = false;
        }

        // Back to the last beacon that it has passed, as soon as the place there is out of Tavi's sight.
        private void TryBeacon(CrewRunner runner, AreaData zone)
        {
            int beacon = Math.Max(0, runner.Lit - 1);
            if (!TryPad(runner, zone, zone.beacons.back[beacon] + PadFirst, false, out V3 at))
            {
                return;
            }

            runner.ComesBack = false;
            Put(runner, at, 0f, CrewPlace.Road, PlacementReason.BeaconReturn);
            runner.Brain.BeginZone(runner.Brain.Part, at.X < 0f ? 1 : -1);
            runner.Brain.Race();
        }

        // The first free place of a pad; behind a cut any of them, else one that Tavi does not see.
        private bool TryPad(CrewRunner runner, AreaData zone, float from, bool behindCut, out V3 at)
        {
            at = default;
            for (int i = 0; i < PadRows * PadFiles * 2; i++)
            {
                float m = from + (PadRow * (i / (PadFiles * 2)));
                float side = PadSide + (PadFile * (i / 2 % PadFiles));
                at = _course.ToWorld(_zoneArea, m, _course.CentreU(_zoneArea, m) + ((i & 1) == 0 ? side : -side));
                if (!NearBelt(zone, m) && IsEmpty(runner, at) && (behindCut || !Sees(runner, at)))
                {
                    return true;
                }
            }

            return false;
        }

        private bool NearBelt(AreaData zone, float m)
        {
            return HasBelts(_zoneArea) && (BeltClock.BlockAt(zone.belts, m - PadCircle) >= 0 || BeltClock.BlockAt(zone.belts, m + PadCircle) >= 0);
        }

        private bool IsEmpty(CrewRunner runner, V3 at)
        {
            foreach (CrewRunner other in _runners)
            {
                V3 feet = other.Motion.State.Feet;
                if (other != runner && other.Place != CrewPlace.Away && Math.Abs(feet.X - at.X) < PadFile * 0.9f && Math.Abs(feet.Z - at.Z) < PadRow * 0.9f)
                {
                    return false;
                }
            }

            return true;
        }

        // Everything that rolls, lands and falls begins anew, so nobody may be where it does. Whoever is there stands before it now, and whoever ran on
        // unseen behind him and would be before him now is beside him. All this happens behind the cut: whoever is in the new picture is drawn from its
        // first step on.
        private void Regroup(AreaData zone)
        {
            float back = _tavi.M;
            _backAt = back;
            bool first = true;
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                bool there = (runner.Place == CrewPlace.Road || runner.Place == CrewPlace.Apron) && state.Area == _zoneArea;
                if (!there)
                {
                    continue;
                }

                bool thrown = runner.Tumble.Active || runner.Drop.Active;
                bool hidden = !thrown && !_views[runner.Id].Drawn && !Unseen(runner);
                float safe = thrown ? float.MinValue : hidden ? back : SafeFrom(zone, state.M, back);
                if (!thrown && !hidden && safe >= state.M - 0.01f)
                {
                    FadeData deck = zone.fade;
                    if (deck != null && state.M > deck.sections[0].from && state.M < deck.sections[0].to && state.Velocity.Z > StandingSpeed)
                    {
                        // The bolsters swing from their first place again, so the moment for which it had set off is gone.
                        Put(runner, state.Feet, 0f, runner.Place, PlacementReason.BeaconReturn);
                        runner.Brain.LooksAnew();
                    }

                    continue;
                }

                if (thrown)
                {
                    // Its own way back begins when Tavi does not look any more.
                    Remove(runner);
                    continue;
                }

                runner.Stop();
                bool withHim = Math.Abs(safe - back) < PadFirst + PadRow;
                V3 at = default;
                bool sets = withHim && first && HillOf(_zoneArea) != null && back < zone.ramp.from && TryOnHill(_zoneArea, out at);
                first &= !sets;
                withHim &= !sets;
                if (!sets && !TryPad(runner, zone, withHim ? back + PadFirst : safe, true, out at))
                {
                    Remove(runner);
                    runner.ComesBack = true;
                    continue;
                }

                Put(runner, at, 0f, sets ? CrewPlace.Road : CrewPlace.Apron, PlacementReason.BeaconReturn);
                runner.Brain.BeginZone(runner.Brain.Part, at.X < 0f ? 1 : -1);
                if (sets)
                {
                    // The tyres stand until he sets off, and so does it.
                    runner.Brain.Race();
                    runner.Brain.WaitForTavi();
                }
                else
                {
                    runner.Brain.Send(CrewTask.WarmUp, at, 0f, false);
                }
            }

            FillAnew(zone);
            foreach (CrewRunner runner in _runners)
            {
                runner.Fresh |= runner.Place != CrewPlace.Away && !Unseen(runner) && (_views[runner.Id].Drawn || DrawnCount() < MostDrawn);
            }

            // Behind the cut the farthest one may go out of the picture, when they are more than there is room for.
            Sort();
            for (int i = CrewRoster.Count - 1; i >= 0 && DrawnCount() > MostDrawn; i--)
            {
                _runners[_nearest[i]].Fresh = false;
                _views[_nearest[i]].Drawn = false;
            }
        }

        // The nearest place at or before one on the road where no danger comes.
        private float SafeFrom(AreaData zone, float m, float back)
        {
            HillBeat hill = HillOf(_zoneArea);
            if (hill != null && m > zone.ramp.from - (CourseMap.RunnerRadius * 2f) - hill.Data.tyres.diameter && m < zone.ramp.to + CourseMap.RunnerRadius)
            {
                // Up on the crest when he is beyond it already.
                return back > zone.ramp.to ? zone.ramp.to + BeforeDanger : zone.beacons.back[0];
            }

            PressData press = HasPresses(_zoneArea) ? zone.press : null;
            int pair = press == null ? -1 : Math.Max(PressClock.PairAt(press, m + BeforeDanger), PressClock.PairAt(press, m - CourseMap.RunnerRadius));
            if (pair >= 0)
            {
                return PressClock.StartOf(press, pair) - BeforeDanger - PadRow;
            }

            // The deck of the last beat is there again and the bolsters stand: only under them it cannot stay.
            SwingData swing = HasSwings(_zoneArea) ? zone.swing : null;
            if (swing != null && (SwingClock.GroupAt(swing, m + BeforeDanger) >= 0 || SwingClock.GroupAt(swing, m - CourseMap.RunnerRadius) >= 0))
            {
                return zone.beacons.back[Beacons.Before(zone.beacons, swing.groups[0].from)];
            }

            BeltData belts = HasBelts(_zoneArea) ? zone.belts : null;
            int block = belts == null ? -1 : Math.Max(BeltClock.BlockAt(belts, m + BeforeDanger), BeltClock.BlockAt(belts, m));
            return block >= 0 ? belts.blocks[block].m - BeforeDanger - PadRow : m;
        }

        // They have warmed up beside him at the beacon and set off with him, one after the other.
        private void LeaveBeacon()
        {
            int waiting = 0;
            int farther = 0;
            foreach (CrewRunner runner in _runners)
            {
                if (!WaitsAtBeacon(runner))
                {
                    continue;
                }

                bool withHim = runner.Motion.State.M < _backAt + PadFirst + (PadRow * PadRows);
                bool runs = !TaviReturns && _tavi.Velocity.Z > StandingSpeed;
                float ahead = -Behind(runner);
                float lead = withHim ? PadLead - (PadLeadStep * waiting++) : RestLead - (RestLeadStep * farther++);
                if ((runs && ahead <= lead) || ahead < 0f)
                {
                    runner.Place = CrewPlace.Road;
                    runner.Brain.Race();
                }
            }
        }

        // Everybody else goes on after a while when he stands in a rest for long, and he would be alone there. So two of those who have waited with him, or
        // come into it meanwhile, sit down beside the road until he goes on. When nobody does, somebody comes from behind.
        private void SitWithHim(AreaData zone)
        {
            if (HillOf(_zoneArea) == null)
            {
                return;
            }

            bool stands = _tavi.Area == _zoneArea && _tavi.Mode == RunnerMode.Run && Math.Abs(_tavi.Velocity.Z) < StandingSpeed;
            int seated = 0;
            foreach (CrewRunner runner in _runners)
            {
                bool sits = runner.Place == CrewPlace.Road && runner.Brain.Task == CrewTask.Sit;
                bool beside = runner.Place == CrewPlace.Road && runner.Brain.Task == CrewTask.Stand && runner.Motion.State.Area == _zoneArea;
                seated += sits ? 1 : 0;
                if ((sits || beside) && !stands)
                {
                    runner.Brain.Race();
                }
                else if (sits && !runner.Brain.AtSpot && runner.Brain.StoodFor > SitsWaited)
                {
                    // Somebody sits so near to its place that it does not get there: it is as good here.
                    V3 feet = runner.Motion.State.Feet;
                    V3 here = IsInSight(runner.Motion.State) && IsSeatFree(runner, feet) ? feet : runner.Brain.Spot;
                    runner.Brain.Send(CrewTask.Sit, here, 0f, true);
                }
            }

            if (!stands || _ended || _standsFor < StopTime || !BeatRoad.TryRest(zone, _tavi.M, out float from, out float to))
            {
                return;
            }

            LeaveSeats(from, to);
            if (seated >= MostSeats)
            {
                return;
            }

            if (_emptyFor > EmptyTime && !ComesFromBehind(from))
            {
                BringCompany();
            }

            CrewRunner best = null;
            V3 seat = default;
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                bool rests = runner.Place == CrewPlace.Road && runner.Brain.Task == CrewTask.Race && state.Mode == RunnerMode.Run && !runner.StepOut.Active
                    && state.Area == _zoneArea && state.M > from && state.M < to && runner.Brain.Part.Slip == Slip.None && _views[runner.Id].Drawn;
                bool waits = runner.Brain.StoodFor >= SitsWaited && _standsFor >= SitsAfter;

                // Whoever comes running sits down only when it still stops before the next danger: it thinks ten times a second.
                float runs = state.Velocity.Z;
                bool comes = runs > StandingSpeed && state.M + (runs * Thinks) + (runs * runs / (2f * KitDefaults.GroundAcceleration)) + SeatFromEnd < to;
                if (rests && (waits || comes) && (best == null || runner.Brain.StoodFor > best.Brain.StoodFor)
                    && TrySeat(runner, from, to, 0f, out V3 at))
                {
                    best = runner;
                    seat = at;
                }
            }

            best?.Brain.Send(CrewTask.Sit, seat, 0f, true);
        }

        // Nobody stays where somebody sits or stands: who came running and could not stop before it goes to a free place, and stands there until he goes
        // on. Of two who have stopped in one place the second one goes.
        private void LeaveSeats(float from, float to)
        {
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                bool stops = runner.Place == CrewPlace.Road && runner.Brain.Task == CrewTask.Race && runner.Brain.StoodFor > 0f && state.Area == _zoneArea && state.M > from && state.M < to;
                if (stops && IsInSeat(runner) && (TrySeat(runner, from, to, 0f, out V3 at) || TrySeat(runner, from, to, BesideSeat, out at)))
                {
                    runner.Brain.Send(CrewTask.Stand, at, 0f, true);
                }
            }
        }

        private bool IsInSeat(CrewRunner runner)
        {
            V3 feet = runner.Motion.State.Feet;
            foreach (CrewRunner other in _runners)
            {
                V3 there = other.Motion.State.Feet;
                CrewTask task = other.Brain.Task;
                bool stands = other.Brain.StoodFor > 0f && (task == CrewTask.Stand || (task == CrewTask.Race && other.Id < runner.Id));
                bool has = other != runner && other.Place == CrewPlace.Road && (task == CrewTask.Sit || stands);
                if (has && ((there.X - feet.X) * (there.X - feet.X)) + ((there.Z - feet.Z) * (there.Z - feet.Z)) < InSeat * InSeat)
                {
                    return true;
                }
            }

            return false;
        }

        // Whether somebody of the reserve can come out where he sees it.
        private bool HatchBefore()
        {
            foreach (float m in _course.Data(_zoneArea).crew.entryM)
            {
                if (m > _tavi.M + NearestArrival && m < _tavi.M + CrewSight.ViewTo)
                {
                    return true;
                }
            }

            return false;
        }

        private bool ComesFromBehind(float from)
        {
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                if (IsOnZone(runner) && Behind(runner) > 0f && state.M > from - ComesBackFrom && runner.Brain.Task == CrewTask.Race)
                {
                    return true;
                }
            }

            return false;
        }

        // The reserve comes by itself where there is a hatch before him. Else the next of it comes from behind, or one whom he has left far behind
        // catches up with him now, with the bars that it had.
        private void BringCompany()
        {
            CrewRunner best = null;
            foreach (CrewRunner runner in _runners)
            {
                bool left = runner.TakesPart && runner.Used && runner.Place == CrewPlace.Away && !runner.KnockedOut && !runner.ComesBack && runner.Bars > 0;
                best = left && (best == null || runner.LostFor > best.LostFor) ? runner : best;
            }

            bool hatch = HatchBefore();
            CrewRunner next = hatch ? null : NextReserve();
            if ((next == null && (best == null || Reserve() > 0)) || DrawnCount() >= MostDrawn)
            {
                return;
            }

            if (next != null)
            {
                next.Used |= ArriveBehind(next);
                return;
            }

            int bars = best.Bars;
            if (ArriveBehind(best))
            {
                best.Bars = bars;
                best.Brain.ForgetsMistake();
            }
        }

        // The end of the rest before a pair, for whoever would come in under it.
        private float BeforeHeads(AreaId area, float m)
        {
            PressData press = HillOf(area) != null && UnderPresses(area, m) ? _course.Data(area).press : null;
            int pair = press == null ? -1 : Math.Max(PressClock.PairAt(press, m), PressClock.PairAt(press, m + BehindHeads));
            return pair < 0 ? m : PressClock.StartOf(press, pair) - BeforeDanger;
        }

        // A free place at the side of the rest where he sees it, on its own side of him: it does not cross his strip to get there. Inside: so far from
        // the row of the seats, towards the middle.
        private bool TrySeat(CrewRunner runner, float from, float to, float inside, out V3 at)
        {
            at = default;
            float side = runner.Motion.State.U >= _tavi.U ? 1f : -1f;
            foreach (int row in SeatRows)
            {
                float m = Math.Max(from + SeatFromEnd, Math.Min(to - SeatFromEnd, _tavi.M + SeatBefore + (SeatStep * row)));
                _course.TryWidth(_zoneArea, m, out float middle, out float half);
                float u = middle + (side * (half - SeatIn - inside));
                at = _course.ToWorld(_zoneArea, m, u);
                bool seen = m > _tavi.M + SeatLeast && Math.Abs(u - _tavi.U) > CrewSight.StripHalf + SeatSpare;
                if (seen && IsSeatFree(runner, at))
                {
                    return true;
                }
            }

            return false;
        }

        // Before him and out of his strip.
        private bool IsInSight(in RunnerState state)
        {
            return state.Area == _zoneArea && state.M > _tavi.M + SeatLeast && Math.Abs(state.U - _tavi.U) > CrewSight.StripHalf + SeatSpare;
        }

        // Nobody sits or stands there, or is on its way there.
        private bool IsSeatFree(CrewRunner runner, V3 at)
        {
            foreach (CrewRunner other in _runners)
            {
                if (other == runner || other.Place == CrewPlace.Away)
                {
                    continue;
                }

                bool has = other.Brain.Task == CrewTask.Sit || other.Brain.Task == CrewTask.Stand;
                V3 place = has ? other.Brain.Spot : other.Motion.State.Feet;
                if ((has || other.Brain.StoodFor > 0f) && Math.Abs(place.X - at.X) < PadFile && Math.Abs(place.Z - at.Z) < SeatStep - SeatSpare)
                {
                    return false;
                }
            }

            return true;
        }

        private bool WaitsAtBeacon(CrewRunner runner)
        {
            return runner.Place == CrewPlace.Apron && runner.Lit > 0 && runner.Motion.State.Area == _zoneArea && runner.Brain.Task != CrewTask.Race;
        }

        // Those on the terrace cheer in turn while he comes by.
        private void CheerAtTerrace(AreaData zone, float dt)
        {
            _terraceCheerIn -= dt;
            if (_terraceCheerIn > 0f || !BeatRoad.HasChase(zone) || _tavi.Area != _zoneArea || _tavi.M < BeatRoad.TerraceFrom(zone) - CheerWithin)
            {
                return;
            }

            CrewRunner best = null;
            for (int i = 0; i < _guests.Count; i++)
            {
                CrewRunner runner = _runners[_guests[i]];
                bool stands = runner.Place == CrewPlace.Road && runner.Brain.State == CrewState.WaitUp && Distance(runner) < CheerWithin;
                best = stands && (best == null || runner.CheerIn < best.CheerIn) ? runner : best;
            }

            if (best != null)
            {
                _terraceCheerIn = TerraceCheerEvery;
                best.CheerIn = CheerAgain;
                Show(best, CrewEmote.Cheer, false);
            }
        }
    }
}
