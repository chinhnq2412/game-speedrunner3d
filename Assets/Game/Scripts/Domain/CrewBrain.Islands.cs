using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>Zone 1: islands and gaps. AI_CO_PLAYERS.md sections 7 and 8, LEVEL_DESIGN.md 4.1.</content>
    public sealed partial class CrewBrain
    {
        private const float RowDepth = 3f;
        private const float BeforeRow = 0.6f;
        private const float Reserve = 0.9f;
        private const float HopReserve = 0.45f;
        private const float CrossAhead = 3.5f;
        private const float RunUp = 12f;
        private const float RunUpFromRest = 0.6f;
        private const float SpreadStep = 0.5f;
        private const int SpreadSteps = 13;
        private const float FarAhead = 20f;
        private const float CloseAgain = 10f;
        private const float CloseOnHill = 17f;
        private const float LongestWait = 8f;
        private const float PatienceWithStanding = 8f;
        private const float PatienceAlone = 2f;
        private const float LaterStarts = 15f;
        private const float LaterPatience = 9f;
        private const float WeaveTime = 1.1f;
        private const float SlipSpeed = 10f;
        private const float KeyReach = 1.3f;
        private const float SlowShare = 0.35f;
        private const float CrossReserve = 2.5f;
        private const float LandReserve = 1f;
        private const float LandSlack = 1.5f;
        private const float LandMargin = 1.5f;
        private const float SinkTime = 0.5f;
        private const float Glance = 0.22f;

        // Behind Tavi and out of the picture it looks at a gap for a moment only: it wants to catch up.
        private const float HurriedShare = 0.25f;
        private const float PlaceSlack = 0.06f;
        private const float StepBackShare = 0.6f;
        private const float CatchesUp = 10f;
        private const float CatchUpWay = 5f;
        private const float LandsBehind = 0.3f;

        private static readonly float FullJump = 2f * KitDefaults.JumpSpeed / KitDefaults.Gravity;
        private static readonly float ShortHop = 0.5f;
        private static readonly float DropTime = (float)Math.Sqrt(2f * RunnerMotion.FallenBelow / KitDefaults.Gravity);

        private int _island;
        private bool _read;
        private bool _over;
        private bool _bold;
        private bool _waited;
        private bool _ford;
        private bool _resting;
        private bool _holdJump;
        private bool _late;
        private bool _quickBehind;
        private float _pause;
        private float _wait;
        private float _leaveU;
        private float _reach;
        private float _landU;
        private float _low;
        private float _high;

        /// <summary>Makes it stand where it is until Tavi comes near: the one who waits on island 2, and everybody who comes in later.</summary>
        public void WaitForTavi()
        {
            _resting = true;
            _wait = 0f;
        }

        /// <summary>Tells it that it is back on the island after a fall. The mistake is used up.</summary>
        public void Returned()
        {
            _part.Slip = Slip.None;
            ResetIslands();
        }

        private void ResetIslands()
        {
            _island = -1;
            _resting = false;
            StartIsland();
        }

        private void StartIsland()
        {
            _read = false;
            _over = false;
            _bold = false;
            _waited = false;
            _ford = false;
            _pause = 0f;
            _wait = 0f;
        }

        private RunnerInput ThinkIslands(in RunnerState self, in RunnerState tavi)
        {
            if (!self.Grounded)
            {
                return ThinkAir(self);
            }

            AreaData zone = _map.Data(AreaId.Zone1);
            if (_island != self.Deck)
            {
                bool lands = _island >= 0;
                _island = self.Deck;
                StartIsland();
                if (lands && _member.otherLane && !BesideTavi(tavi))
                {
                    _side = -_side;
                }
            }

            IslandData island = zone.islands[_island];
            if (_resting && Rests(self, tavi, zone))
            {
                State = CrewState.WaitUp;
                return Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
            }

            RunnerInput input = ThinkIsland(self, tavi, zone, island);
            bool last = _island + 1 >= zone.islands.Length;
            bool early = self.M < island.m[1] - RowDepth - BeforeRow;
            if (last || (!_over && !input.JumpPressed && State != CrewState.Slip && (early || (State == CrewState.Yield && Squeezed(self)))))
            {
                // On the last row each has a line of its own already, and the jump counts. Only one who waits there inside another
                // steps aside, and not on to the row.
                _rowM = last || early ? float.MaxValue : Math.Max(self.M, island.m[1] - RowDepth - StepInReach);
                input = StepWithRoom(self, tavi, input);
            }

            float key = self.M - island.returnKey[0];
            float next = key + input.MoveZ * _top * Thought;
            if (Math.Abs(input.MoveZ) < SlowShare && Math.Abs(next) < KeyReach && Math.Abs(self.U - island.returnKey[1]) < KeyReach)
            {
                // Nobody stands on a return key: a step along the road, or no step onto it.
                return Math.Abs(key) < KeyReach ? Push(0f, key < 0f ? -1f : 1f, 0.5f) : default;
            }

            return input;
        }

        // Stands since it was placed: the one who waits on island 2, or somebody who has just come out of the powder.
        private bool Rests(in RunnerState self, in RunnerState tavi, AreaData zone)
        {
            bool later = _part.Role == CrewRole.Later;
            _wait += Thought;
            float away = later ? LaterStarts + Notice(tavi) : zone.crew.firstVisit.waiterLeavesAt;
            _resting = (!OnRoad(tavi) || (_ahead > away && !(later && LateFrom(self, tavi, zone)))) && (!later || _wait < LaterPatience);
            if (!_resting)
            {
                _wait = 0f;
            }

            return _resting;
        }

        // Whoever stands here any longer would have to let Tavi through before the next gap.
        private bool LateFrom(in RunnerState self, in RunnerState tavi, AreaData zone)
        {
            if (self.Area != AreaId.Zone1 || self.Deck + 1 >= zone.islands.Length)
            {
                return false;
            }

            IslandData island = zone.islands[self.Deck];
            IslandData next = zone.islands[self.Deck + 1];
            float seconds = (island.m[1] - self.M) / _top + _member.pause[0] * Form.pause + Thought;
            float edge = island.width * 0.5f - EdgeMargin;
            TryFord(self, tavi, island, next, zone.crew.laneOffset[self.Deck + 1], LineFor(tavi, self.Deck, false), seconds, island.u - edge, island.u + edge, out _, out _);
            return _late;
        }

        private RunnerInput ThinkIsland(in RunnerState self, in RunnerState tavi, AreaData zone, IslandData island)
        {
            IslandData next = _island + 1 < zone.islands.Length ? zone.islands[_island + 1] : null;
            bool beside = BesideTavi(tavi);
            float line = LineFor(tavi, _island, beside);
            float low = island.u - island.width * 0.5f + EdgeMargin;
            float high = island.u + island.width * 0.5f - EdgeMargin;
            float lane = Clamp(island.u + _side * zone.crew.laneOffset[_island], low, high);
            float strip = CrewSight.StripHalfOn(island);
            bool clear = true;
            bool cross = false;
            if (beside)
            {
                int side = SideOf(self, line);
                clear = TryBeside(lane, line, strip, side, low, high, out float free);
                if (!clear && (_ahead > CrossAhead || tavi.Velocity.Z < 1f) && TryBeside(lane, line, strip, -side, low, high, out float other))
                {
                    // Tavi comes over to its side of the island and there is no room left: to the other side, at once.
                    cross = true;
                    clear = true;
                    free = other;
                }

                lane = free;
                _low = lane >= line ? Math.Min(free, line + strip + StripLeast) : low;
                _high = lane >= line ? high : Math.Max(free, line - strip - StripLeast);
            }
            else
            {
                lane = SideTaviLeaves(tavi, lane, line, strip, low, high);
                _low = low;
                _high = high;
            }

            if (TryBlocker(self, lane, out RunnerState blocker, out _) && blocker.Velocity.Z < _top * 0.5f)
            {
                lane = RoundBlocker(lane, blocker.U, line, beside ? strip : 0f, low, high);
            }

            if (next == null)
            {
                return RunOut(self, tavi, lane, clear, beside);
            }

            if (_part.Slip != Slip.None && _part.Zone == 1 && _part.SlipAt == _island + 1 && !cross && (clear || !beside))
            {
                return ThinkSlip(self, island, next, lane);
            }

            if (cross && !_over)
            {
                State = CrewState.Yield;
                if (_ahead + _near < Math.Abs(self.U - lane) && RoomBehind(self))
                {
                    return Push(0f, -1f, 1f);
                }

                float side = Aside(self, lane, _top);
                float forward = self.M + _top < island.m[1] - RowDepth ? 0.4f * Math.Abs(side) : 0f;
                return Push(side, forward, (float)Math.Sqrt(side * side + forward * forward) / _top);
            }

            return ThinkGap(self, tavi, zone, lane, clear, beside, line, low, high);
        }

        // Tavi's line on an island. On one that Tavi has not reached it is the middle of the road: nobody knows better.
        private static float LineFor(in RunnerState tavi, int island, bool beside)
        {
            return beside || (tavi.Area == AreaId.Zone1 && tavi.Deck == island) ? LineOf(tavi) : 0f;
        }

        // Far from Tavi: its own side, or the other one when only that is beside Tavi's line on this island.
        private float SideTaviLeaves(in RunnerState tavi, float lane, float line, float strip, float low, float high)
        {
            if (!OnRoad(tavi) || _ahead < -FarAhead)
            {
                return lane;
            }

            int side = lane >= line ? 1 : -1;
            return !TryBeside(lane, line, strip, side, low, high, out _) && TryBeside(lane, line, strip, -side, low, high, out float other) ? other : lane;
        }

        // A line beside somebody who stands or is slow; the wished line when there is no room.
        private static float RoundBlocker(float lane, float blockerU, float line, float strip, float low, float high)
        {
            int side = lane >= blockerU ? 1 : -1;
            for (int i = 0; i < 2; i++, side = -side)
            {
                float u = blockerU + side * (SideSpace + 0.2f);
                if (u >= low && u <= high && Math.Abs(u - line) >= strip)
                {
                    return u;
                }
            }

            return lane;
        }

        // Free ground to the arch, on the sky side where the crew waits on the plaza.
        private RunnerInput RunOut(in RunnerState self, in RunnerState tavi, float lane, bool clear, bool beside)
        {
            if (HeldBehind(self, tavi, clear))
            {
                State = CrewState.Run;
                return Along(self, lane, BehindShare(tavi));
            }

            if (beside && !clear)
            {
                State = CrewState.Yield;
                return Along(self, lane, 0.5f);
            }

            State = beside && _ahead < 0f ? CrewState.Pass : CrewState.Run;
            return Drive(self, beside ? lane : -Math.Abs(lane), 1f);
        }

        private RunnerInput ThinkGap(in RunnerState self, in RunnerState tavi, AreaData zone, float lane, bool clear, bool beside, float line, float low, float high)
        {
            IslandData island = zone.islands[_island];
            IslandData next = zone.islands[_island + 1];
            float lip = island.m[1];
            float row = lip - RowDepth - BeforeRow;
            float whole = _member.pause[0] * Form.pause * (_ahead < -_near ? HurriedShare : 1f);
            if (whole < Glance && _ahead > 0f)
            {
                // On a sharp day it looks while it runs.
                whole = 0f;
                _read |= self.M > row;
            }

            float sideways = _ford ? _leaveU - self.U : 0f;
            float along = Math.Max(0f, lip - self.M);
            float seconds = (float)Math.Sqrt(along * along + sideways * sideways) / _top + (_read ? 0f : Math.Max(0f, whole - _pause - _wait));
            seconds += _speed < _top * 0.5f ? _top / KitDefaults.GroundAcceleration : 0f;
            bool free = TryFord(self, tavi, island, next, zone.crew.laneOffset[_island + 1], line, seconds, low, high, out float leaveU, out float landU);
            if (free && _over && _quickBehind)
            {
                // Tavi gets slower in front of the gap: it changes to the way beside his strip while there is still time.
                _leaveU = leaveU;
                _landU = landU;
            }
            else if ((free && !_over) || !_ford)
            {
                _ford = true;
                _leaveU = leaveU;
                _landU = landU;
            }

            float stopsAt = self.M + _speed * Thought + StopWay();
            bool beforeRow = !_over && self.M < lip - RowDepth;
            bool atRow = stopsAt >= row || self.M >= row - BeforeRow;
            if (_over && !free && !beforeRow && !_read && self.M > lip - RowDepth && _ahead > -_near)
            {
                // Tavi is back from the powder and close: it has not jumped yet, so it lets Tavi go first.
                _over = false;
            }

            if (!_over && !beforeRow && !free)
            {
                State = CrewState.Yield;
                return Push(0f, -1f, StepBackShare);
            }

            if (beforeRow && !free && atRow && (_wait > LongestWait || _taviStands > (SomebodyAhead(tavi) ? PatienceWithStanding : PatienceAlone)))
            {
                // It has stood here long enough and has read the gap: in the next thought it goes.
                _bold = true;
                _read = true;
            }

            if (beforeRow && !free)
            {
                return AfterYou(self, tavi, lane, atRow, clear, beside);
            }

            if (beforeRow && atRow && WaitsUp(tavi))
            {
                _wait += Thought;
                _waited = _wait >= LongestWait;
                State = CrewState.WaitUp;
                return StandAt(self, tavi, lane);
            }

            // One more push makes it faster: from here on it could no longer stop for the look after that.
            float faster = Math.Min(_top, _speed + KitDefaults.GroundAcceleration * Thought);
            bool mustLook = !_read && self.M + NextWay(_top) + faster * faster / (2f * Braking) >= lip - zone.crew.lipPause;
            if (beforeRow && !mustLook && HeldBehind(self, tavi, clear))
            {
                State = CrewState.Run;
                return Along(self, lane, BehindShare(tavi));
            }

            if (beforeRow && atRow && RowTaken(self, row))
            {
                // The queue stands before the last row.
                State = CrewState.Yield;
                return default;
            }

            // From here on it goes: the look, the run-up and the jump.
            _over |= atRow;
            if (!_read)
            {
                if (mustLook)
                {
                    _pause += Thought;
                    _read = _pause + _wait >= whole || (beside && InsideStrip(self.U, line, CrewSight.StripHalfOn(island)));
                    State = CrewState.Read;
                    return Beside(self, _leaveU);
                }

                State = beside && _ahead < 0f ? CrewState.Pass : CrewState.Run;

                // On the row nobody follows anybody: each has a place of its own there.
                return _over ? Along(self, _leaveU, 1f) : Drive(self, lane, 1f);
            }

            State = CrewState.Act;
            RunnerInput go = Along(self, _leaveU, 1f);
            if (self.M + NextWay(go.MoveZ * _top) < lip - 0.05f)
            {
                return go;
            }

            _landU = Clamp(_landU, self.U - _reach, self.U + _reach);

            // A short hop only where it carries over the gap and leaves time to get to the landing place.
            float aside = Math.Abs(_landU - self.U) / ShortHop;
            float ahead = (float)Math.Sqrt(Math.Max(0f, _speed * _speed - aside * aside));
            bool hop = _member.shortHop && _island < 3 && self.M + ahead * ShortHop >= next.m[0] + HopReserve;
            _holdJump = !hop;

            // To the side only as fast as the time in the air needs, else a quick one flies past the edge of the next island.
            float across = (self.U - _landU) / (hop ? ShortHop : FullJump);
            go = Push(across, (float)Math.Sqrt(Math.Max(0f, _top * _top - across * across)), 1f);
            go.JumpPressed = true;
            go.JumpHeld = _holdJump;
            return go;
        }

        // Metres along the road in the next tenth of a second, from the present speed towards a wished one.
        private float NextWay(float wish)
        {
            float gain = KitDefaults.GroundAcceleration * Thought;
            float reached = Math.Min(wish, _speed + gain);
            float time = gain > 0f ? Math.Min(Thought, Math.Max(0f, wish - _speed) / KitDefaults.GroundAcceleration) : 0f;
            return (_speed + reached) * 0.5f * time + reached * (Thought - time);
        }

        // Comes up behind Tavi and finds no way past.
        private bool HeldBehind(in RunnerState self, in RunnerState tavi, bool clear)
        {
            if (!OnRoad(tavi) || _ahead > -_near || _ahead < -2f * (_near + HoldMargin) || _top <= tavi.Velocity.Z)
            {
                return false;
            }

            float strip = CrewSight.StripHalfOn(_map.Data(AreaId.Zone1).islands[_island]);
            return !clear || InsideStrip(self.U, LineOf(tavi), strip + StripLeast);
        }

        // Where to leave this island and where to land on the next one. False when every way lies in Tavi's strip.
        private bool TryFord(
            in RunnerState self, in RunnerState tavi, IslandData island, IslandData next, float offset, float line, float seconds, float low, float high,
            out float leaveU, out float landU)
        {
            float nextLow = next.u - next.width * 0.5f + EdgeMargin;
            float nextHigh = next.u + next.width * 0.5f - EdgeMargin;
            float lane = Clamp(next.u + _side * offset, nextLow, nextHigh);
            float gap = next.m[0] - island.m[1];
            float length = _top * FullJump;
            float reach = 0.8f * (gap + Reserve) * (float)Math.Sqrt(Math.Max(0f, length * length / ((gap + Reserve) * (gap + Reserve)) - 1f));
            _reach = reach;
            landU = lane;
            leaveU = Clamp(Clamp(self.U, landU - reach, landU + reach), low, high);
            _quickBehind = false;
            if (!OnRoad(tavi) || _ahead < -_near)
            {
                // Right behind a Tavi who runs: it would come down in his strip, because it is faster, or because a quick Tavi gets
                // slower at the gap. It jumps beside the strip, or a moment later.
                float gains = Math.Max(0f, _top - tavi.Velocity.Z) * (seconds + FullJump + LandsBehind);
                float reserve = _taviTop > CatchesUp && _top > CatchesUp ? CatchUpWay : 0f;
                _quickBehind = OnRoad(tavi) && tavi.Velocity.Z > StandingSpeed && _ahead > -_near - Math.Max(gains, reserve);
                return !_quickBehind || SideFree(self, tavi, island, next, lane, line, reach, low, high, nextLow, nextHigh, out leaveU, out landU);
            }

            // How far ahead it will be when it lands, if Tavi runs on as now.
            float land = _map.ToWorld(AreaId.Zone1, next.m[0] + 1f, 0f).Z;
            float then = land - (tavi.Feet.Z + _taviTop * (seconds + FullJump));
            _late = then < CrewSight.StripAhead + CrossReserve && !SideFree(self, tavi, island, next, lane, line, reach, low, high, nextLow, nextHigh, out _, out _);

            // Tavi stands, and may stand for long: it goes on after a while, over to the side that is free behind the gap.

            // While Tavi is in the powder there is no way of Tavi's to keep free: whoever is across before that time is over may go.
            bool down = _taviDown > 0f && _taviDown + seconds + FullJump < _map.Data(AreaId.Zone1).returnTime + SinkTime;
            if (_bold || down || then > CrewSight.StripAhead + (_over ? -LandSlack : LandReserve))
            {
                landU = SideTaviLeaves(tavi, lane, LineFor(tavi, _island + 1, false), CrewSight.StripHalfOn(next), nextLow, nextHigh);
                leaveU = Spread(self, Clamp(Clamp(self.U, landU - reach, landU + reach), low, high), island.m[1] - RowDepth - BeforeRow, low, high);
                landU = Clamp(landU, leaveU - reach, leaveU + reach);
                return true;
            }

            return SideFree(self, tavi, island, next, lane, line, reach, low, high, nextLow, nextHigh, out leaveU, out landU);
        }

        // Whether Tavi has another one to look at in front.
        private bool SomebodyAhead(in RunnerState tavi)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                float ahead = _crew[i].State.Feet.Z - tavi.Feet.Z;
                if (_crew[i].Id != _part.Id && _crew[i].Drawn && ahead > AlongSpace && ahead < CrewSight.ViewTo - 5f)
                {
                    return true;
                }
            }

            return false;
        }

        // Beside Tavi's strip on this island, in the air and on the next one, all on the side where it is now.
        private bool SideFree(
            in RunnerState self, in RunnerState tavi, IslandData island, IslandData next, float lane, float line, float reach, float low, float high,
            float nextLow, float nextHigh, out float leaveU, out float landU)
        {
            leaveU = Clamp(self.U, low, high);
            landU = lane;
            float strip = CrewSight.StripHalfOn(next);
            float here = CrewSight.StripHalfOn(island) + StripLeast;
            int side = SideOf(self, line);
            float there = LineFor(tavi, _island + 1, false);
            if (!TryBeside(lane, there, strip, side, nextLow, nextHigh, out float beyond))
            {
                return false;
            }

            // Tavi seldom runs in the very middle: a little more room where there is some.
            beyond = Clamp(side > 0 ? Math.Max(beyond, there + strip + LandMargin) : Math.Min(beyond, there - strip - LandMargin), nextLow, nextHigh);

            float from = side > 0 ? Math.Max(low, line + here) : low;
            float to = side > 0 ? high : Math.Min(high, line - here);
            if (to - from > StripMargin)
            {
                from += side > 0 ? StripMargin : 0f;
                to -= side > 0 ? 0f : StripMargin;
            }

            if (from > to || beyond - reach > to || beyond + reach < from)
            {
                return false;
            }

            landU = beyond;
            leaveU = Clamp(Clamp(self.U, landU - reach, landU + reach), from, to);
            return true;
        }

        // Tavi's way lies across its own: it stands before the last row, out of the strip, until Tavi is through.
        private RunnerInput AfterYou(in RunnerState self, in RunnerState tavi, float lane, bool atRow, bool clear, bool beside)
        {
            if (atRow || (beside && !clear))
            {
                _wait += Thought;
                State = CrewState.Yield;
                return beside && !clear && RoomBehind(self) ? Push(0f, -1f, 1f) : StandAt(self, tavi, lane);
            }

            State = beside && _ahead < 0f ? CrewState.Pass : CrewState.Run;
            return Drive(self, lane, 1f);
        }

        // Beside Tavi's back, with ground behind it: one step back, and Tavi is through.
        private bool RoomBehind(in RunnerState self)
        {
            return _ahead < 0f && self.M - _ahead - _near > _map.Data(AreaId.Zone1).islands[_island].m[0] + EdgeMargin;
        }

        // Stands on a line and looks back at Tavi.
        private RunnerInput StandAt(in RunnerState self, in RunnerState tavi, float lane)
        {
            return Math.Abs(lane - self.U) > PlaceSlack ? Beside(self, lane) : _speed > StandingSpeed ? default : Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
        }

        // A place at the lip 1.5 m beside those who already look at the gap, so that nobody has to queue for it.
        private float Spread(in RunnerState self, float wish, float row, float low, float high)
        {
            for (int i = 0; i < SpreadSteps; i++)
            {
                float u = wish + ((i & 1) == 0 ? 1f : -1f) * ((i + 1) >> 1) * SpreadStep;
                bool open = u >= low && u <= high;
                for (int k = 0; k < _crew.Count && open; k++)
                {
                    RunnerState other = _crew[k].State;
                    bool there = _crew[k].Id != _part.Id && _crew[k].Drawn && other.Grounded && other.Area == self.Area && other.Deck == self.Deck;
                    open = !(there && other.M > row && other.M > self.M && Math.Abs(other.U - u) < SideSpace);
                }

                if (open)
                {
                    return u;
                }
            }

            return wish;
        }

        // Somebody looks at the gap from the last row, on the line where this one wants to go.
        private bool RowTaken(in RunnerState self, float row)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                bool there = _crew[i].Id != _part.Id && _crew[i].Drawn && other.Grounded && other.Area == self.Area && other.Deck == self.Deck;
                if (there && other.M > row && other.M > self.M && Math.Abs(other.U - _leaveU) < SideSpace - 0.05f)
                {
                    return true;
                }
            }

            return false;
        }

        private bool WaitsUp(in RunnerState tavi)
        {
            bool kind = _member.waitsUp || _part.Role == CrewRole.Later;
            if (!kind || _waited || !OnRoad(tavi))
            {
                return false;
            }

            // It goes on early when the way over the next gap crosses Tavi's: it has to be through well ahead.
            // On the hill it needs more of a start, because it may have to step aside for a row at once.
            return _wait > 0f ? _ahead > (_part.Zone == 3 ? CloseOnHill : CloseAgain) && !_late : _ahead > FarAhead;
        }

        // The mistakes of zone 1. All three are honest: the input is wrong, the gap does the rest.
        private RunnerInput ThinkSlip(in RunnerState self, IslandData island, IslandData next, float lane)
        {
            State = CrewState.Slip;
            float lip = island.m[1];
            float gap = next.m[0] - lip;
            if (_part.Slip == Slip.Lip)
            {
                // It looks elsewhere and runs on. A quick one jogs, else it would cross a narrow gap in one stride.
                float jog = (gap - 0.5f) / DropTime;
                return lip - self.M < RunUp ? Along(self, Clamp(lane, _low, _high), Math.Min(1f, jog / _top)) : Drive(self, lane, 1f);
            }

            bool edge = _part.Slip == Slip.Edge;
            float share = lip - self.M < RunUp ? Math.Min(1f, SlipSpeed / _top) : 1f;
            float speed = _top * share;
            float air = edge ? FullJump : ShortHop;

            // A jump can end two steps later than its formula says.
            float most = next.m[0] - 0.1f - speed / 30f;
            float wish = edge ? most - 0.3f : lip + gap * 0.5f;
            float landing = self.M + speed * air;
            float later = landing + speed * Thought;
            RunnerInput input = lip - self.M < RunUp ? Along(self, Clamp(lane, _low, _high), share) : Drive(self, lane, share);
            bool steady = _speed > speed * 0.9f;
            if (steady && landing > lip + 0.25f && landing < most && (Math.Abs(landing - wish) <= Math.Abs(later - wish) || later > most))
            {
                _landU = lane;
                input = Push(0f, 1f, share);
                input.JumpPressed = true;
                input.JumpHeld = edge;
            }

            return input;
        }

        private RunnerInput ThinkAir(in RunnerState self)
        {
            if (State == CrewState.Slip)
            {
                RunnerInput on = Push(0f, 1f, Math.Min(1f, _speed / _top));
                on.JumpHeld = _part.Slip == Slip.Edge;
                return on;
            }

            float left = (self.Velocity.Y + (float)Math.Sqrt(Math.Max(0f, self.Velocity.Y * self.Velocity.Y + 2f * KitDefaults.Gravity * Math.Max(0f, self.Feet.Y)))) / KitDefaults.Gravity;
            RunnerInput input = Along(self, self.U + (_landU - self.U) * Math.Min(1f, Thought * 1.5f / Math.Max(0.05f, left)), 1f);
            input.JumpHeld = _holdJump;
            return input;
        }

        // Runs on its line: weaves as its character does, and does not run into the one in front.
        private RunnerInput Drive(in RunnerState self, float u, float share)
        {
            if (TryBlocker(self, self.U, out RunnerState blocker, out float gap))
            {
                share = Math.Min(share, FollowShare(blocker, gap));
            }

            float swing = (float)Math.Sqrt(Math.Max(0f, 4f * (1f - _member.line)));
            u += _speed * swing * WeaveTime / (2f * (float)Math.PI) * (float)Math.Sin(_clock * 2.0 * Math.PI / WeaveTime);
            u = Clamp(u, _low, _high);
            return share >= 1f ? Along(self, u, 1f) : AlongBehind(self, u, share);
        }

        private static int SideOf(in RunnerState self, float line)
        {
            return self.U >= line ? 1 : -1;
        }

        private static float Clamp(float value, float low, float high)
        {
            return low > high ? (low + high) * 0.5f : Math.Max(low, Math.Min(high, value));
        }
    }
}
