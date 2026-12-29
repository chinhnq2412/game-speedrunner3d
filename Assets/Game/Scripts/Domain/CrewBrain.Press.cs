using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road under presses. In the rest before a pair a co-player stands beside Tavi's line and runs in a moment after the heads have lifted, each
    /// by its own habit. Who is a rest ahead of Tavi waits there until he comes. LEVEL_DESIGN.md 4.5, AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        // The lines on which they run, metres beside the middle, and the room between such a line and the one of Tavi.
        private const float HallStrip = CrewSight.StripHalf + 0.4f, HallEdge = 5.05f;

        // Rows of places: how far behind a pair they wait for Tavi, how far before the next one they start besides the metres in which they get
        // to their speed, the way between two rows, and before a shutter.
        private const float BehindHeads = 1.5f, BeforeHeads = 0.9f, RowStep = 2.7f, BeforeShutter = 0.9f, RestEdge = 0.5f;
        private const int HallRows = 4;

        // The price of a place: for each row it stands behind the first one, for a metre along the road, and what the place is worth on which it
        // stands already.
        private const float LaterRow = 3f, AlongPrice = 0.3f, KeepsPlace = 1f;

        // So near to the front of the closed heads nobody stands behind the line of the gate: metres beside its posts, and behind them.
        // And how far beside the file at the wall before the gate one passes it.
        private const float BesidePost = 0.8f, PastPosts = 0.6f, RoomBesideFile = 1.7f;

        // Seconds to spare as the heads land behind it, and a few more for one who starts late on purpose; the share of its speed with which it
        // sets off, how much slower one may be who runs before it on its line, and how near that one is.
        private const float HeadSpare = 0.05f, StartSpare = 0.03f, SetsOff = 0.85f, SlowerMate = 0.88f, MateBefore = 6f;

        // Tavi is here when he has come so far into the rest by the time the heads lift. He runs from this speed on.
        private const float HeIsIn = 3f, HeRuns = 3f;

        // Metres before the heads from which it is as good as under them.
        private const float AtHeads = 2.5f;

        // Metres beyond which a mate farther on does not count as one whom Tavi sees, and the room in which two stand in the same row.
        private const float InSight = 45f, SameRow = 0.3f;

        // The share of its speed with which it goes over to its line, and out of Tavi's way; and how far behind him it takes a line beside his.
        private const float ToItsLine = 0.75f, OutOfHisWay = 0.95f, PassesFrom = 10f;

        // How far before him and behind him it may still go over to the other wall, and the share of his speed with which it falls back until then.
        // And the seconds in which it has to be out of his strip when it runs in beside him.
        private const float CrossesFrom = 3f, CrossesBehind = 1.2f, FallsBack = 0.75f, StepsAsideIn = 0.4f;

        // It stays in the rest with a Tavi who has stood there for so many seconds, farther than this before the heads.
        private const float StaysFrom = 7f, StaysAfter = 0.35f;

        // But not for ever: after so many seconds in one rest, and up to so many more by its dice, it goes on without him to the next one.
        private const float StaysFor = 7.5f, StaysLonger = 4.5f;

        // The mistakes. How far under the heads it stops to look up, and the seconds that it needs for that at least; the part of the shake in
        // which it still sets off; how near to the heads he has to be as they land, or he would not see it; and the room between them.
        private const float LooksUpAt = 7.5f, LooksUpFor = 1.05f, ShakeLeft = 0.2f, SeesFrom = 17f, SlipsAhead = 0.3f;

        // One with a mistake before it lets him go first, if it has the seconds to go after him in the same opening.
        private const float LetsHimFirst = 0.35f;

        // So many metres before the first heads behind a crest he is in the middle of the road.
        private const float InTheMiddle = 3f;

        // What a place on the crest costs on the side of the hill on which he climbs.
        private const float HisSide = 9f;

        private static readonly float[] HallLines = { 3.3f, -3.3f, 5f, -5f, 1.6f, -1.6f };

        // The line on which it runs under the heads: the one of its last place. Without a number it stays on the one it is on.
        private float _hallU = float.NaN;

        // The line on which Tavi runs through the heads.
        private float _hisLine;

        // The pair before which it has set off, and the seconds that it has stood in this rest.
        private int _setsOff = -1;
        private float _stays;

        /// <summary>
        /// Gives the presses over a road, and on a plaza those behind its gate when a shutter closes them.
        /// </summary>
        /// <param name="map">The course.</param>
        /// <param name="area">The place.</param>
        /// <returns>Null where there are none.</returns>
        internal static PressData PressesAt(CourseMap map, AreaId area)
        {
            if (area < Road.Behind(CrewFiles.FirstZone - 1) || area > Road.Zone(Road.ZoneCount))
            {
                return null;
            }

            PressData press = Road.IsPlaza(area) ? map.Data(area + 1)?.press : map.Data(area)?.press;
            return press != null && (Road.IsZone(area) || press.shutter) ? press : null;
        }

        /// <summary>
        /// Comes in behind heads that hide it. Until its first thought it would still have the look of the last thing it did, and that may have
        /// been the mistake which took it out of the zone before.
        /// </summary>
        internal void ComesIn()
        {
            State = CrewState.Run;
        }

        private RunnerInput ThinkPresses(in RunnerState self, in RunnerState tavi, PressData press)
        {
            AreaId zone = Road.IsPlaza(self.Area) ? self.Area + 1 : self.Area;
            float zero = ZeroOf(zone, press.from);
            float m = self.Feet.Z - zero;
            float his = tavi.Feet.Z - zero;

            // Over a crest he comes on one of the lanes of the hill and runs in to the middle, so his line there is not the one he ends on.
            bool comesIn = OnRoad(tavi) && _hills[Road.NumberOf(zone)] != null && his < press.from - InTheMiddle;
            _hisLine = comesIn ? 0f : LineOf(tavi);
            ChoosePair(press, m, Road.NumberOf(zone));
            int under = PairOver(press, m);
            _stays = under >= 0 ? 0f : _speed < StandingSpeed ? _stays + Thought : _stays;
            if (under >= 0)
            {
                return RunUnder(self, tavi, press, under, m);
            }

            int pair = PressClock.NextPair(press, m);
            if (pair < 0)
            {
                return ThinkLane(self, tavi, false);
            }

            float door = PressClock.StartOf(press, pair) - CourseMap.RunnerRadius;
            float rest = pair == 0 ? BeatRoad.RestBeforePresses(_map.Data(zone)) : door + CourseMap.RunnerRadius - press.every + press.length;
            float lands = PressWay.LandsIn(press, _danger, pair);
            float open = PressWay.OpenFor(press, _danger, pair);

            // Who can no longer stop before the heads takes the last moment too, and does not think of a slower one before it any more.
            bool stops = door - m > StopWay();
            float top = stops && MateOnLine(self) ? SlowerMate * _top : _top;
            float spare = PressWay.Spare(press, _danger, top) - HeadSpare;
            float through = PressWay.SecondsFor(door - m + CourseMap.RunnerRadius + press.length, self.Velocity.Z, top);

            // At full speed on its last metres it runs on, whatever Tavi does meanwhile: it would come to a stop under the heads.
            bool goes = !stops && self.Velocity.Z > SetsOff * _top;
            _setsOff = goes ? pair : _setsOff;
            bool passes = open >= 0f && (goes || through <= lands - (stops ? HeadSpare : 0f));
            bool holds = LetsPass(pair, open >= 0f, passes) && !goes;
            if (pair == _slipAt - 1)
            {
                // Once it has set off it does not come to itself again.
                if (_slips || MakesMistake(self, tavi, press, pair, m, his, rest))
                {
                    _slips = true;
                    State = CrewState.Slip;
                    return RunOn(self, tavi, 1f, 0f);
                }

                // It waits for him, and lets him go first as long as he may stay and see it.
                holds |= !goes && OnRoad(tavi) && his < door && (his < rest || spare > LetsHimFirst);
            }

            if (!holds && spare >= 0f && TrySetOff(self, tavi, press, pair, door - m, his, rest, passes, open, spare, out RunnerInput go))
            {
                // Once it is at the heads it does not think better of it.
                _setsOff = door - m < AtHeads ? pair : _setsOff;
                State = BesideTavi(tavi) && _ahead < 0f ? CrewState.Pass : CrewState.Run;
                return go;
            }

            _setsOff = -1;
            return StandInRest(self, tavi, zone, zero, m, his, pair, rest);
        }

        // ---- when it goes

        // Runs in at the moment of its own after the heads have lifted, and not before Tavi is there to run with it.
        private bool TrySetOff(in RunnerState self, in RunnerState tavi, PressData press, int pair, float way, float his, float rest, bool passes, float open, float spare, out RunnerInput input)
        {
            input = default;
            float after = Math.Min(_member.startsAfter, Math.Max(0f, spare - StartSpare));
            if (passes && (open >= after || self.Velocity.Z > SetsOff * _top) && GoesWithHim(self, tavi, press, pair, his, rest, 0f))
            {
                // A step to the side costs time here already. Who has none left for it lets him go first, or it would run in his way to the other end.
                float least = LeastShare(self, press, pair, way + CourseMap.RunnerRadius + press.length);
                if (way > StopWay() && StaysInHisWay(self, tavi, least))
                {
                    return false;
                }

                input = RunOn(self, tavi, 1f, least);
                return true;
            }

            float seconds = passes ? after - open : PressWay.OpensIn(press, _danger, pair, true) + after;
            bool last = PressWay.SecondsFor(way, self.Velocity.Z, _top) >= seconds - Thought;
            bool runs = PressWay.SpeedFor(way, seconds, self.Velocity.Z, _top) >= SetsOff * _top && self.Velocity.Z >= SetsOff * _top;
            if ((!last && !runs) || !GoesWithHim(self, tavi, press, pair, his, rest, seconds))
            {
                return false;
            }

            float speed = last ? PressWay.RunUpSpeed(way, seconds, self.Velocity.Z, _top, Thought) : PressWay.SpeedFor(way, seconds, self.Velocity.Z, _top);
            input = RunOn(self, tavi, speed / _top, 0f);
            return true;
        }

        // Whether it goes in the opening that is so many seconds away. All run in the same one, or he would be alone after the first rest. Only
        // who has a mistake before it stays one rest ahead of him, because he has to see it: that one goes as soon as he comes.
        private bool GoesWithHim(in RunnerState self, in RunnerState tavi, PressData press, int pair, float his, float rest, float seconds)
        {
            if (OnRoad(tavi) && _setsOff != pair && KeepsCompany(self, press, his, rest))
            {
                return false;
            }

            if (!OnRoad(tavi) || rest == float.MinValue || _setsOff == pair || StaysWithHim(tavi.Area, his >= rest) > StaysFor + (_part.Dice * StaysLonger))
            {
                return true;
            }

            if (his >= rest)
            {
                // From the next rest he would not see it, when he stands too far from the heads: it stays with him.
                return his > PressClock.StartOf(press, pair) - StaysFrom || (_taviStands < StaysAfter && !StopsInRest(tavi.Area)) || _slipAt == pair + 1;
            }

            bool comes = ComesToRest(press, pair, his, rest) && tavi.Velocity.Z > HeRuns;
            return comes && (_slipAt > pair || his + (tavi.Velocity.Z * seconds) >= rest + HeIsIn || IsFirst(self));
        }

        // Whether nobody of the crew is farther along the road, beyond the heads before it: then it stays a rest ahead, so that a Tavi who runs
        // through without a stop has somebody before him. Of two in one rest the one with the lower number goes.
        private bool IsFirst(in RunnerState self)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                float before = _crew[i].State.Feet.Z - self.Feet.Z;
                bool there = _crew[i].Drawn && i != _part.Id && _crew[i].State.Mode == RunnerMode.Run && before < InSight;
                if (there && (before > SameRow || (i < _part.Id && before > -SameRow)))
                {
                    return false;
                }
            }

            return true;
        }

        // Some let an opening go by, once in a zone and never the first one.
        private bool LetsPass(int pair, bool open, bool passes)
        {
            bool stands = _speed < StandingSpeed;
            _letPass |= _sawPause && !open;
            _sawPause = open && ((_sawPause && !_letPass) || (stands && !passes));
            bool lets = _part.LetsOnePass && !_letPass && _slipAt == 0 && pair == 1 + (int)(_part.Dice * 3f);
            _sawPause |= lets && open;
            return lets;
        }

        private bool MateOnLine(in RunnerState self)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                float before = mate.Feet.Z - self.Feet.Z;
                if (_crew[i].Drawn && i != _part.Id && mate.Mode == RunnerMode.Run && before > 0f && before < MateBefore && Math.Abs(mate.U - self.U) < SideSpace)
                {
                    return true;
                }
            }

            return false;
        }

        // ---- how it runs

        private RunnerInput RunUnder(in RunnerState self, in RunnerState tavi, PressData press, int pair, float m)
        {
            float end = PressClock.StartOf(press, pair) + press.length;
            if (_slips)
            {
                State = CrewState.Slip;
                bool looks = _part.Slip == Slip.LookUp;
                float share = looks ? Math.Min(1f, StopSpeed(end - press.length + LooksUpAt - m) / _top) : 1f;
                return share < LeastPush ? default : RunOn(self, tavi, share, 0f);
            }

            State = BesideTavi(tavi) && _ahead < 0f ? CrewState.Pass : CrewState.Run;
            return RunOn(self, tavi, 1f, LeastShare(self, press, pair, end - m));
        }

        // The least share of its speed along the road that takes it over a way before the heads of a pair land. It needs a moment to get to it.
        private float LeastShare(in RunnerState self, PressData press, int pair, float way)
        {
            float rises = Math.Max(0f, _top - self.Velocity.Z) / KitDefaults.GroundAcceleration * 0.5f;
            float left = PressWay.LandsIn(press, _danger, pair) - HeadSpare - rises;
            return left <= 0f ? 1f : Math.Min(1f, (way + CourseMap.RunnerRadius) / left / _top);
        }

        // So near behind him that it soon passes him: it is on a line beside his already.
        private bool ComesBehind(in RunnerState tavi)
        {
            return OnRoad(tavi) && _ahead <= -_near && _ahead > -PassesFrom;
        }

        // Whether somebody fits between his line and the wall on the side where it is.
        private static bool FitsAtWall(in RunnerState self, float line)
        {
            return HallEdge - (SideOf(self, line) * line) >= CrewSight.StripHalf;
        }

        // The side of his line on which it is, or the other one when nobody fits there: it goes over before him or behind him, never beside him.
        private int SideWithRoom(in RunnerState self, float line)
        {
            return FitsAtWall(self, line) || (_ahead > -CrossesBehind && _ahead < CrossesFrom) ? SideOf(self, line) : -SideOf(self, line);
        }

        // Whether it is in his strip and does not get out of it soon, running with this share of its speed along the road at least.
        private bool StaysInHisWay(in RunnerState self, in RunnerState tavi, float least)
        {
            float line = _hisLine;
            float beside = Math.Abs(self.U - line);
            if (!BesideTavi(tavi) || beside >= CrewSight.StripHalf)
            {
                return false;
            }

            float way = FitsAtWall(self, line) ? CrewSight.StripHalf - beside : CrewSight.StripHalf + beside;
            return way > _top * (float)Math.Sqrt(Math.Max(0f, 1f - (least * least))) * StepsAsideIn;
        }

        // Straight on along its line, and to the side of it as far as Tavi comes over. Under the heads it never gets slower than it has to be to
        // get out in time: that is the least share.
        private RunnerInput RunOn(in RunnerState self, in RunnerState tavi, float share, float least)
        {
            float u = float.IsNaN(_hallU) ? self.U : _hallU;
            float line = _hisLine;
            bool inHisWay = BesideTavi(tavi) && Math.Abs(self.U - line) < CrewSight.StripHalf;
            if ((BesideTavi(tavi) || ComesBehind(tavi)) && (Math.Abs(u - line) < HallStrip || (u - line) * (self.U - line) < 0f))
            {
                u = line + (SideWithRoom(self, line) * HallStrip);
            }

            u = Math.Max(-HallEdge, Math.Min(HallEdge, u));
            if (TryBlocker(self, self.U, out RunnerState blocker, out float gap))
            {
                share = Math.Min(share, FollowShare(blocker, gap));
            }

            bool squeezed = BesideTavi(tavi) && _ahead > -CrossesBehind && _ahead < CrossesFrom && !FitsAtWall(self, line);
            share = squeezed ? Math.Min(share, FallsBack * Math.Max(0f, tavi.Velocity.Z) / _top) : share;
            share = Math.Max(share, least);
            float room = (float)Math.Sqrt(Math.Max(0f, 1f - (least * least)));
            float side = Aside(self, u, _top * Math.Min(inHisWay ? OutOfHisWay : ToItsLine, room));
            float forward = Math.Min(_top * share, (float)Math.Sqrt((_top * _top) - (side * side)));
            return Push(side, forward, Length(side, forward) / _top);
        }

        // ---- where it stands

        // Ahead of Tavi near the heads that he comes from, where he sees it well; and before the next pair when he is there.
        private RunnerInput StandInRest(in RunnerState self, in RunnerState tavi, AreaId zone, float zero, float m, float his, int pair, float rest)
        {
            PressData press = _map.Data(zone).press;

            // Who has a mistake before it, or is the first of all, stands ready: it has to stay a rest ahead of him. On a crest he sees it from below.
            bool gate = rest == float.MinValue;
            bool starts = !OnRoad(tavi) || gate || his >= rest || ComesToRest(press, pair, his, rest) || (pair > 0 && (_slipAt > pair || IsFirst(self)));
            float first = gate ? -BeforeShutter : starts ? PressClock.StartOf(press, pair) - BeforeHeads - (_top * _top / (2f * KitDefaults.GroundAcceleration)) : rest + BehindHeads;
            GoData go = gate ? _map.Data(zone - 1).go : null;

            // He comes over a crest on one of the lanes of the hill and runs in to the middle there: it is on the other side before he is near.
            bool climbs = !gate && pair == 0 && OnRoad(tavi) && his < rest;
            float line = _hisLine;
            float comes = climbs && _ahead > CrewSight.StripAhead ? LineOf(tavi) : 0f;
            bool near = OnRoad(tavi) && his > (gate ? -_map.LengthOf(zone - 1) : rest - press.every);
            float bestM = m;
            float bestU = self.U;
            float best = float.MaxValue;
            for (int row = 0; row < HallRows; row++)
            {
                float at = first + ((starts ? -row : row) * RowStep);
                bool beforeGate = go != null && row > 0;
                at -= beforeGate ? _map.LengthOf(zone - 1) - go.lineM : 0f;
                if (!gate && (at < rest + RestEdge || at > PressClock.StartOf(press, pair) - BeforeHeads))
                {
                    continue;
                }

                foreach (float drawn in HallLines)
                {
                    // A line on Tavi's way gives way to its side, as far as there is road: from where he sees somebody beside him on.
                    bool strip = near && his < at + _near && Math.Abs(drawn - line) < HallStrip;
                    float u = strip ? line + ((drawn < line ? -1 : 1) * HallStrip) : drawn;
                    bool across = (BesideTavi(tavi) || ComesBehind(tavi)) && (u - line) * SideWithRoom(self, line) < 0f;
                    bool room = Math.Abs(u) <= HallEdge;
                    u = Math.Max(-HallEdge, Math.Min(HallEdge, u));
                    room |= Math.Abs(u - line) >= CrewSight.StripHalf;
                    bool post = beforeGate && Math.Abs(u - go.u) > (go.opening * 0.5f) - BesidePost;
                    if (!room || across || post || !_plans.IsFree(_part.Id, new V3(-u, self.Feet.Y, zero + at)))
                    {
                        continue;
                    }

                    float price = (row * LaterRow) + (Math.Abs(at - m) * AlongPrice) + Math.Abs(u - self.U);
                    price += u * comes > 0f ? HisSide : 0f;
                    price -= Math.Abs(at - m) < KeepsPlace && Math.Abs(u - self.U) < KeepsPlace ? KeepsPlace : 0f;
                    if (price < best)
                    {
                        best = price;
                        bestM = at;
                        bestU = u;
                    }
                }
            }

            _hallU = bestU;
            _plans.Set(_part.Id, new V3(-bestU, self.Feet.Y, zero + bestM));
            State = starts ? CrewState.Read : CrewState.WaitUp;
            float behind = m - rest - CourseMap.RunnerRadius;
            return GoToPlace(self, tavi, bestU - self.U, bestM - m, bestU, PressClock.StartOf(press, pair) - CourseMap.RunnerRadius - m, behind, go, starts);
        }

        private RunnerInput GoToPlace(in RunnerState self, in RunnerState tavi, float du, float dm, float u, float before, float behind, GoData go, bool starts)
        {
            bool round = go != null && ThroughGate(self, go, u, ref du, ref dm);
            float far = Length(du, dm) + (round ? 1f : 0f);

            // It has to come to a stop there: behind that place the heads lift.
            float share = Math.Min(1f, StopSpeed(far) / _top);
            share = far < PlaceSlack ? 0f : share;

            // In a rest its place is beside his way already, and gives way with it. It never steps across before him.
            RunnerInput input = Road.IsPlaza(self.Area) ? Respect(self, tavi, -du, dm, share) : StepWithRoom(self, tavi, Push(-du, dm, share));
            input.MoveZ = Math.Min(input.MoveZ, StopSpeed(before) / _top);

            // And it makes no room for others by a step back under the heads that it comes from.
            input.MoveZ = Math.Max(input.MoveZ, -StopSpeed(behind) / _top);
            bool still = _speed < StandingSpeed && Length(input.MoveX, input.MoveZ) < LeastPush;
            return !still ? input : Face(self, starts ? 0f : YawTo(self, tavi.Feet.X, tavi.Feet.Z));
        }

        // Metres to the side on the way to a place in the file at the wall before the gate. Others may stand in it already, and between them and the
        // wall there is no room: past them on the side of the road, and to the wall beside its own place.
        private static float PastFile(float u, float dz)
        {
            return Math.Abs(u) > HallEdge && dz > RowStep * 0.5f ? Math.Sign(u) * RoomBesideFile : 0f;
        }

        // The way to a place between the gate and the shutter that lies beside the opening: through the opening first.
        private static bool ThroughGate(in RunnerState self, GoData go, float u, ref float du, ref float dm)
        {
            float half = (go.opening * 0.5f) - BesidePost;
            if (!Road.IsPlaza(self.Area) || self.M >= go.lineM + PastPosts || self.M + dm <= go.lineM || Math.Abs(u - go.u) <= half)
            {
                return false;
            }

            du = go.u + (Math.Sign(u - go.u) * half) - self.U;
            dm = self.M < go.lineM - 1f - Math.Abs(du) || Math.Abs(du) < BesidePost ? Math.Max(dm, PastPosts) : 0f;
            return true;
        }

        // ---- the mistake on its card

        // It happens under the pair on the card or, when Tavi was not there to see it, under one of the next.
        private void ChoosePair(PressData press, float m, int zone)
        {
            bool card = _part.Zone == zone && (_part.Slip == Slip.Shake || _part.Slip == Slip.LookUp);
            _slipAt = card ? Math.Max(_slipAt, _part.SlipAt) : 0;
            while (_slipAt > 0 && _slipAt <= press.count && m > PressClock.StartOf(press, _slipAt - 1) + press.length)
            {
                _slipAt++;
                _slips = false;
            }

            // Behind the last pair there is nothing left for it.
            _slipAt = _slipAt > press.count ? 0 : _slipAt;
            _slips &= _slipAt > 0;
        }

        // Whether it runs in now although it cannot get through: on the shake, or so that it stops there and looks up at the head. Only while Tavi
        // is behind it, near enough to see it, and too late to come along in this opening himself. Two never do it at the same time.
        private bool MakesMistake(in RunnerState self, in RunnerState tavi, PressData press, int pair, float m, float his, float rest)
        {
            float lands = PressWay.LandsIn(press, _danger, pair);
            PressPhase phase = PressClock.PhaseOf(press, _danger.PressTime, pair);
            bool time = _part.Slip == Slip.LookUp ? phase.ClosesIn > 0f && lands >= LooksUpFor : phase.Step == PressStep.Shake && phase.ClosesIn >= ShakeLeft;
            float door = PressClock.StartOf(press, pair);
            if (!time || AnotherSlips || !OnRoad(tavi) || _ahead < SlipsAhead || door - m > MateBefore)
            {
                return false;
            }

            float speed = Math.Max(0f, tavi.Velocity.Z);
            bool late = PressWay.SecondsFor(door + press.length - his, speed, _taviTop) > lands;
            bool near = his >= rest || ComesToRest(press, pair, his, rest);
            return late && near && his + (speed * lands) >= door - SeesFrom;
        }

        // The pair that it is under, or just behind with its back still at the edge: it is not out before it has come away from there. -1 in a rest.
        private static int PairOver(PressData press, float m)
        {
            int pair = PressClock.PairAt(press, m);
            return pair >= 0 ? pair : PressClock.PairAt(press, m - CourseMap.RunnerRadius);
        }

        private static bool UnderHeads(in RunnerState self, PressData press)
        {
            return Road.IsZone(self.Area) && PressClock.PairAt(press, self.M) >= 0;
        }

        // Whether it can stop now: not under the heads, and not on its last metres before them.
        private bool StopsInRest(in RunnerState self, PressData press)
        {
            float m = Road.IsPlaza(self.Area) ? self.M - _map.LengthOf(self.Area) : self.M;
            return PairOver(press, m) < 0 && PressClock.PairAt(press, m + StopWay() + BeforeHeads) < 0;
        }
    }
}
