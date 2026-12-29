using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road under bolsters. In the rest before a group a co-player stands beside Tavi's line and runs in as the way opens, when it is out behind
    /// the group before they come again. One runs beside him, the others follow in file or with the next opening, and the first of all waits for him a
    /// rest ahead. LEVEL_DESIGN.md 5, AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        // The lines beside the middle: on the deck, at its edge past the ends of the walls, in a rest and at the wall there. And where no wall ends near
        // it, for him: he runs up to 1.05 m beside the middle.
        private const float DeckHalf = 2.05f, DeckMost = 2.6f, DeckOuter = 2.67f, RestLine = 2.95f, RestWall = 4.5f;

        // Metres per second to the side on the open deck while it is on the way to its place, and metres by which it comes in too far from a rest.
        private const float SideOnDeck = 4.5f, SwingsIn = 0.6f;

        // The least push with which it gets out of his strip: with less it would stop short of its place.
        private const float OutOfWay = 0.15f;

        // Round the end of the wall, from farther out than this: seconds until it moves to the side, metres per second then, and seconds that it is
        // later out behind the group; and seconds for a start from beside its line on the deck, twice as many from so far off
        // in full run, and for one from the other half.
        private const float FarOut = 3.4f, SideStart = 0.06f, SideIn = 6f, SlowerIn = 0.12f, SlowerOff = 0.03f, FarOff = 1f, SlowerOver = 0.25f;

        // Who sets off beside or behind another one on its half: so many seconds after it. From this speed on one is not just setting off. So many
        // seconds are left in the opening for one who lets another one go first, and so many metres behind him somebody comes into the picture.
        private const float AfterMate = 0.2f, JustOff = 4f, MateWait = 0.3f, SeenBehind = 12f;

        // Three may be this near to him on the decks, two metres more than he sees them as near.
        private const float FullWithin = 32f;

        // Who starts from farther out than this rubs along the end of the wall and is as late as one who comes round it.
        private const float AtCorner = 3.3f;

        // So far from such a corner it is back on the line past it, metres and seconds of its way.
        private const float BeforeCorner = 0.6f, CornerTime = 0.15f;

        // The room beside Tavi's strip that such a line leaves.
        private const float OffHisStrip = 0.2f;

        // The rows of places in a rest: metres before the group and behind the last one. From the front row it is nearly at its full speed as it
        // comes to the group, and he sees it beside him.
        private const float BeforeGroup = 2.2f, BehindGroup = 1.5f, FromWall = 0.4f;

        // Seconds after which it leaves a place at the wall: from there a slow one never gets through in time.
        private const float LeavesWall = 3f;

        // Metres that a place is worse on the half on which there is no room beside him, and on the one that the bolsters leave last.
        private const float OtherHalf = 8f, WorseHalf = 6f;

        // Metres before him from which there is time to get over to the other half.
        private const float GoesOverFrom = 10f;

        // Nobody stands nearer to a group than this. Who has come so far in as it stopped goes back, and nobody steps back nearer to the one behind it.
        private const float OffGroup = 0.5f, StepsBack = 0.4f;

        // From a plaza it comes to its place in full run, and may run past it up to here.
        private const float PastPlace = 1.3f;

        // Metres per second at least while it is under them; and the share of its way back that it reckons with to stop before them.
        private const float Creeps = 1.5f, SlowsBack = 0.5f;

        // Where a deck has no room beside him, who is not farther before him than the first goes so far behind his back.
        private const float AtShoulder = 2.5f, BehindBack = 0.6f;

        // Seconds that it keeps between itself and a pad behind it, and before one that comes. Seconds after the opening up to which he goes too who
        // is a little slow for the group. And what it may lose on its first metres without giving up.
        private const float KeepsOff = 0.03f, KeepsFree = 0.1f, StillEarly = 0.1f, HoldsOn = 0.05f;

        // Whoever is not one of the three near him lets him get so far away first, metres: while he runs, and else.
        private const float FarBehind = 34f, OutOfSight = 54f;

        // With him in the same opening, up to so many seconds before him: he sees it all the time.
        private const float BeforeHim = 1.4f;

        // He runs in at once, when he is as near as this to a group, seconds.
        private const float HeGoesAtOnce = 0.5f;

        // With a Tavi who stands the one beside him goes on after so many seconds, and up to so many more by its dice; from there he sees it
        // when he stands so near to the group. The others stay longer.
        private const float GoesOnAfter = 2.4f, GoesOnLater = 3f, SeesNextRest = 5.5f;

        // The mistakes: so many seconds before the crossing and into it one goes who is a beat too early. The other one stops so far inside, and it
        // needs that much time there before they come. He has watched for so long that he lets this opening pass, or he comes so much too late for it.
        private const float TooLate = 0.2f, IntoCrossing = 0.08f, StopsUnderAt = 7.5f, LooksForLeast = 0.9f, HeWatches = 1f, HeIsLate = 0.25f;

        // Which half it runs on: 1 left, -1 right, 0 before it has a place.
        private int _half;

        /// <summary>
        /// Gives the bolsters over a road.
        /// </summary>
        /// <param name="map">The course.</param>
        /// <param name="area">The place.</param>
        /// <returns>Null where there are none.</returns>
        internal static SwingData SwingsAt(CourseMap map, AreaId area)
        {
            SwingData swing = Road.IsZone(area) && area >= Road.Zone(CrewFiles.FirstZone) && area <= Road.Zone(Road.ZoneCount) ? map.Data(area)?.swing : null;
            return swing != null && swing.groups != null && swing.groups.Length > 0 ? swing : null;
        }

        // Somebody with a place on the road beyond a group, or on it still: first it gets there, by the same question.
        private bool HasGroupsBefore(in RunnerState self, SwingData swing)
        {
            int next = SwingClock.NextGroup(swing, self.M);
            return SwingClock.GroupAt(swing, self.M) >= 0 || (next >= 0 && self.M + (_spot.Z - self.Feet.Z) > swing.groups[next].from);
        }

        // To a place between two groups it goes as to one in a rest, and brakes for it: who runs past it would stand under the bolsters or beside the deck.
        private RunnerInput GoesToPlace(in RunnerState self, in RunnerState tavi, SwingData swing, RunnerInput input)
        {
            _plans.Set(_part.Id, _spot);
            _plans.RunsOnDeck(_part.Id);
            int next = SwingClock.NextGroup(swing, self.M);
            float before = next < 0 ? float.MaxValue : swing.groups[next].from - PastPlace - self.M;
            if (AtSpot || _map.AreaAt(_spot.Z) != self.Area)
            {
                input.MoveZ = Math.Min(input.MoveZ, StopSpeed(before) / _top);
                return input;
            }

            _map.ToRoad(self.Area, _spot.X, _spot.Z, out float m, out float u);
            float behind = next > 0 ? self.M - swing.groups[next - 1].to - StepsBack : self.M;
            return GoToRow(self, tavi, m - self.M, u - self.U, before, next < 0 ? self.M - swing.groups[swing.groups.Length - 1].to - StepsBack : behind, true);
        }

        // Where a deck lies open beside its place it stands there until he comes, and does not jog round it.
        private bool CanCircle(in RunnerState self)
        {
            return SwingsAt(_map, self.Area) == null;
        }

        // Behind the gate before the bolsters there is room to let him by. So nobody stays on the plaza for as long as he stands on the deck beyond them.
        private bool WaitedLong(in RunnerState self)
        {
            return _taviStands > StaysFor + (_part.Dice * StaysLonger) && SwingsAt(_map, self.Area + 1) != null;
        }

        // On the plaza behind the bolsters, whoever ran beside him is at his shoulder there. When he turns to its side, to the Bank key, he takes his
        // strip along to the wall. Behind his back it is out of it sooner.
        private bool FallsBackSooner(in RunnerState self, in RunnerState tavi, float strip, int side)
        {
            if (!Road.IsPlaza(self.Area) || SwingsAt(_map, Road.Zone(Road.NumberOf(self.Area))) == null || tavi.Velocity.Z < HeRuns || _ahead > AtShoulder)
            {
                return false;
            }

            // Where he will be in a moment there may be no room left between him and the wall.
            _map.TryWidth(self.Area, self.M, out float middle, out float half);
            bool shut = ((tavi.U - (tavi.Velocity.X * StepsAside) - middle) * side) + CrewSight.StripHalf > half - RoadSide;
            float gains = tavi.Velocity.Z - self.Velocity.Z;
            float back = (float)Math.Sqrt((gains * gains) + (2f * KitDefaults.GroundAcceleration * Math.Max(0f, _ahead + _near))) - gains;
            return shut || back / KitDefaults.GroundAcceleration < TimeOut(self, tavi, strip, side);
        }

        // Whether it can stop now: not under a bolster, and not on its last metres before one.
        private bool StopsOffGroups(in RunnerState self, SwingData swing)
        {
            return SwingClock.GroupAt(swing, self.M) < 0 && SwingClock.GroupAt(swing, self.M + StopWay() + OffGroup) < 0;
        }

        private RunnerInput ThinkSwings(in RunnerState self, in RunnerState tavi, SwingData swing, bool errand)
        {
            float his = self.M - _ahead;
            _plans.RunsOnDeck(_part.Id);
            ChooseGroup(swing, Road.NumberOf(self.Area), self.M, his);
            int under = SwingClock.GroupAt(swing, self.M);
            _stays = under >= 0 ? 0f : _speed < StandingSpeed ? _stays + Thought : _stays;
            if (under >= 0 && !_slips && _setsOff != under && self.Velocity.Z < HeRuns && self.M < swing.groups[under].from + StepsBack)
            {
                // It has come to a stop with a foot under them.
                return StandBeforeGroup(self, tavi, swing, under, his, errand);
            }

            if (under >= 0)
            {
                return RunThrough(self, tavi, swing, under);
            }

            int group = SwingClock.NextGroup(swing, self.M);
            if (group < 0)
            {
                // Behind the last one it keeps its half as long as he is near. On the plaza there is room to go across.
                if (BesideTavi(tavi) || ComesBehind(tavi) || DeckAt(self) != null)
                {
                    return RunUnderSwings(self, tavi, 1f, 0f);
                }

                // A Tavi who comes back does not drive it back under them.
                RunnerInput on = ThinkLane(self, tavi, false);
                if (DeckAt(self) == null && TryBlocker(self, self.U, out RunnerState blocker, out float gap, true))
                {
                    // Before the camera sees both of them.
                    on.MoveZ = Math.Min(on.MoveZ, FollowShare(blocker, gap));
                }

                on.MoveZ = Math.Max(on.MoveZ, -StopSpeed(self.M - swing.groups[swing.groups.Length - 1].to - OffGroup) / _top);
                return on;
            }

            float way = swing.groups[group].from - self.M;
            bool stops = way > StopWay() + (_speed * Thought * 0.5f);
            if (!stops && (State == CrewState.Run || self.Velocity.Z > SetsOff * _top))
            {
                // It would come to a stop under the bolsters.
                _setsOff = group;
            }

            if (StaysOffDeck(self, tavi))
            {
                _setsOff = -1;
                return StandBeforeGroup(self, tavi, swing, group, his, errand);
            }

            if (group == _slipAt - 1 && !errand)
            {
                // Somebody has stepped before it: it lets this chance pass, and does not wait beside him on the line of the deck.
                _slips &= _speed > StandingSpeed || !MateOnLine(self);

                // Once it has set off it does not come to itself again.
                if (_slips || MakesMistake(self, tavi, swing, group, way, his))
                {
                    _slips = true;
                    State = CrewState.Slip;
                    return RunUnderSwings(self, tavi, 1f, 0f);
                }

                if (KeepsForMistake(self, tavi, swing, group, way, his))
                {
                    _setsOff = -1;
                    return StandBeforeGroup(self, tavi, swing, group, his, false);
                }
            }

            if (TryGoIn(self, tavi, swing, group, way, his, errand, out RunnerInput go))
            {
                _setsOff = way < AtHeads ? group : _setsOff;
                State = BesideTavi(tavi) && _ahead < 0f ? CrewState.Pass : CrewState.Run;
                return go;
            }

            _setsOff = -1;
            return StandBeforeGroup(self, tavi, swing, group, his, errand);
        }

        // ---- when it goes

        // The question of the automatic player, for its own place and speed: whether the way is open as it comes to the group, and long enough for it.
        // The bolsters leave one half before the way is open for everybody, and come to it last. Who runs before him uses that.
        private bool TryGoIn(in RunnerState self, in RunnerState tavi, SwingData swing, int group, float way, float his, bool errand, out RunnerInput input)
        {
            input = default;
            if (_setsOff != group && MateOnLine(self) && (DeckAt(self) == null || !IsDeckAwake(self)))
            {
                // One behind the other: whoever is before it needs the whole deck first. Only on one that falls nobody waits for that.
                return false;
            }

            if (_setsOff != group && his < swing.groups[group].from && BesideTavi(tavi) && DeckMost - (HalfOf(self) * LineOf(tavi)) < CrewSight.NarrowStripHalf)
            {
                // He runs so far on this side that there is no room beside him on the deck.
                return false;
            }

            // From the wall of a rest it has to come in first, and it is not at its full speed then.
            float there = PressWay.SecondsFor(way, self.Velocity.Z, _top);
            float comes = there;
            float needs = PressWay.SecondsFor(way + swing.groups[group].to - swing.groups[group].from, self.Velocity.Z, _top) - there;
            float comesIn = ComesInFor(self);
            float offLine = self.Velocity.Z < SetsOff * _top ? Math.Abs(self.U - (HalfOf(self) * DeckHalf)) : 0f;
            bool corner = offLine > 0f && Math.Abs(self.U) > AtCorner;
            needs += offLine > DeckHalf ? SlowerOver : comesIn > there || corner ? SlowerIn : offLine > FarOff && self.Velocity.Z > HeRuns && _setsOff != group ? 2f * SlowerOff : offLine > FromWall ? SlowerOff : 0f;
            there = Math.Max(there, comesIn);
            SwingPhase phase = PhaseIn(swing, group, there);
            float hangs = phase.Blocked ? phase.Speed : phase.U;
            float free = LeastFree(swing, hangs, self, tavi);
            float blocked = (float)SwingClock.BlockedSeconds(swing) / Pace, open = (float)SwingClock.OpenSeconds(swing) / Pace;
            float since = phase.Blocked ? -phase.OpensIn / Pace : phase.OpenFor / Pace;
            float most = open + Math.Max(0f, free - KeepsFree) - needs;
            bool leads = !errand && OnRoad(tavi) && (MayBeBeside || (DeckAt(self) != null && IsDeckAwake(self)) || (_ahead > 0f && !HasCompany(self, tavi)));

            // Who runs before him starts as soon as it can. The others are late, each by its own habit.
            float after = leads ? Math.Min(0f, KeepsOff - free) : Math.Min(_member.startsAfter, Math.Max(0f, most - StartSpare));
            bool running = _setsOff == group && (way <= StopWay() || self.Velocity.Z > SetsOff * _top || (since >= Math.Min(0f, after) - HoldsOn && since <= most + HoldsOn));
            bool passes = running || (since >= Math.Min(0f, after) && since <= most);
            bool always = since + MateWait <= most || (OnRoad(tavi) && his < swing.groups[group].to + SeenBehind);
            if (_setsOff != group && DeckAt(self) == null && passes && way > StopWay() + OffGroup && MateGoesFirst(self, swing.groups[group], comes, always))
            {
                return false;
            }

            if (LetsPass(group, !phase.Blocked, passes) && !leads && _setsOff != group)
            {
                return false;
            }

            if (passes && (since >= after || self.Velocity.Z > SetsOff * _top) && GoesInNow(self, tavi, swing, group, his, there, errand))
            {
                input = RunUnderSwings(self, tavi, 1f, LeastUnder(self, swing, group, way + swing.groups[group].to - swing.groups[group].from));
                return true;
            }

            // The time at which it wants to be there, in this opening or in the next one.
            bool over = since > most;
            float then = over && leads ? Math.Min(0f, KeepsOff - LeastFree(swing, -hangs, self, tavi)) : after;
            float seconds = there + then - since + (over ? open + blocked : 0f);
            bool last = there >= seconds - Thought;
            bool runs = self.Velocity.Z >= SetsOff * _top && PressWay.SpeedFor(way, seconds, self.Velocity.Z, _top) >= SetsOff * _top;
            if ((!last && !runs) || (passes && since >= after) || !GoesInNow(self, tavi, swing, group, his, seconds, errand))
            {
                return false;
            }

            float speed = last ? PressWay.RunUpSpeed(way, seconds, self.Velocity.Z, _top, Thought) : PressWay.SpeedFor(way, seconds, self.Velocity.Z, _top);
            input = RunUnderSwings(self, tavi, speed / _top, 0f);
            return true;
        }

        // Whether it goes with the opening in which it comes to the group in so many seconds.
        private bool GoesInNow(in RunnerState self, in RunnerState tavi, SwingData swing, int group, float his, float seconds, bool errand)
        {
            SwingGroupData here = swing.groups[group];
            if (errand || !OnRoad(tavi) || _setsOff == group)
            {
                return true;
            }

            if (DeckAt(self) != null && his < DeckAt(self).to && (IsDeckAwake(self) || tavi.Velocity.Z > HeRuns))
            {
                return GoesOverDeck(self, tavi, swing, group, seconds, his);
            }

            // He is past this group already, and will go into the next one with the opening for which he waits: behind him as well only three are near
            // on the decks.
            if (his >= here.to)
            {
                bool rests = _taviStands > GoesOnAfter && !IsNarrowAt(tavi.Area, his);
                return MayBeNear || tavi.Area != self.Area || rests || his - here.from > (tavi.Velocity.Z > HeRuns ? FarBehind : OutOfSight);
            }

            // On the same deck in file: far enough behind him that he does not see it, and as one of the three who may be near.
            float behindHim = (_near + HoldMargin) / _top;
            if (his >= here.from)
            {
                return MayBeNear && tavi.Velocity.Z > HeRuns && his + (tavi.Velocity.Z * seconds) - here.from > _near + HoldMargin && !ThreeAreBefore(tavi);
            }

            bool runs = tavi.Velocity.Z > HeRuns;
            float eta = HeGoesIn(tavi, swing, group, his);
            bool company = HasCompany(self, tavi);
            float rest = group == 0 ? float.MinValue : swing.groups[group - 1].to;
            if (his >= rest)
            {
                // From close before the group he sees it all the way to the next rest and there. So whoever is first does not wait for him.
                bool sees = his > here.from - SeesNextRest;
                bool first = MayBeBeside && !IsBeyond(self, tavi, here.to);
                if (runs || (first && sees))
                {
                    return first && sees ? true : MayBeBeside ? seconds > eta - BeforeHim : MayBeNear && seconds > eta + behindHim;
                }

                // He stands and looks. One after the other goes on to the next rest, where he sees it, and somebody stays with him.
                float stays = first ? GoesOnAfter + (_part.Dice * GoesOnLater) : StaysFor + (_part.Dice * StaysLonger);
                return _taviStands > StaysAfter && _stays > stays && (company || sees);
            }

            // He is still on his way to this rest: with company the first one stays a rest ahead of him, and so does one with its mistake to come.
            bool comes = runs && (his >= swing.groups[group - 1].from || HeGoesIn(tavi, swing, group - 1, his) < HeGoesAtOnce);
            if (comes && (company || _slipAt - 1 > group))
            {
                // Three before and behind him are enough on the decks, and one who makes its mistake there is one of them. In the rest he can pass it.
                return (MayBeNear && !AnotherSlips) || here.from - his - (tavi.Velocity.Z * seconds) > CrewSight.ViewTo + HoldMargin;
            }

            return (runs && seconds > eta - BeforeHim) || (_stays > StaysFor + (_part.Dice * StaysLonger) && company);
        }

        // In how many seconds he goes into a group, if he runs on as now and takes the first opening that is long enough for him.
        private float HeGoesIn(in RunnerState tavi, SwingData swing, int group, float his)
        {
            float top = Math.Max(_taviTop, SlowerMate * _top);
            SwingGroupData there = swing.groups[group];
            float seconds = PressWay.SecondsFor(there.from - his, Math.Max(0f, tavi.Velocity.Z), top);
            SwingPhase phase = PhaseIn(swing, group, seconds);
            bool through = (phase.ClosesIn / Pace) + KeepsFree >= (there.to - there.from) / top || phase.OpenFor / Pace < StillEarly;
            return phase.Blocked ? seconds + (phase.OpensIn / Pace) : through ? seconds : seconds + ((phase.ClosesIn + (float)SwingClock.BlockedSeconds(swing)) / Pace);
        }

        // Whether he sees somebody else who is nearer to him than it is itself.
        private bool HasCompany(in RunnerState self, in RunnerState tavi)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                float before = _crew[i].State.Feet.Z - tavi.Feet.Z;
                bool nearer = before < _ahead - SameRow || (before < _ahead + SameRow && i < _part.Id);
                if (i != _part.Id && _crew[i].Drawn && _crew[i].State.Mode == RunnerMode.Run && before > CrewSight.ViewFrom && before < CrewSight.ViewTo && nearer)
                {
                    return true;
                }
            }

            return false;
        }

        // Whether another one on the same half comes to the group with it and is there sooner. It lets that one get ahead, or both would run inside each
        // other as far as the next rest. Where nobody sees them it does so only while the opening leaves it time: the next one is seconds away.
        private bool MateGoesFirst(in RunnerState self, SwingGroupData here, float there, bool always)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                bool goes = i != _part.Id && (_crew[i].Drawn || _plans.IsOnDeck(i)) && mate.Area == self.Area && mate.Mode == RunnerMode.Run && mate.Velocity.Z > StandingSpeed;
                if (!goes || mate.M >= here.from || (mate.U >= 0f) != (self.U >= 0f))
                {
                    continue;
                }

                float seconds = PressWay.SecondsFor(here.from - mate.M, mate.Velocity.Z, _top);
                float catches = mate.Velocity.Z > JustOff ? (here.to - here.from) * Math.Max(0f, (1f / mate.Velocity.Z) - (1f / _top)) : 0f;
                bool sooner = seconds < there || (seconds == there && i < _part.Id);
                if (sooner && there - seconds < AfterMate + Math.Min(AfterMate, catches) && (always || _crew[i].Drawn || _crew[_part.Id].Drawn))
                {
                    return true;
                }
            }

            return false;
        }

        // Whether three are beside and before him already. Who stands in the next rest counts too: it sets off with the same opening.
        private bool ThreeAreBefore(in RunnerState tavi)
        {
            int before = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                float ahead = _crew[i].State.Feet.Z - tavi.Feet.Z;
                before += i != _part.Id && _crew[i].Drawn && _crew[i].State.Mode == RunnerMode.Run && ahead > -SameRow && ahead < FullWithin ? 1 : 0;
            }

            return before > 2;
        }

        // Whether somebody has gone on to the next rest already, and he sees that one there.
        private bool IsBeyond(in RunnerState self, in RunnerState tavi, float to)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                if (i != _part.Id && _crew[i].Drawn && mate.Area == self.Area && mate.M > to && mate.Feet.Z - tavi.Feet.Z < CrewSight.ViewTo && mate.Mode == RunnerMode.Run)
                {
                    return true;
                }
            }

            return false;
        }

        // ---- what the bolsters do

        private float Pace => DangerClock.PaceOf(_danger);

        private SwingPhase PhaseIn(SwingData swing, int group, float seconds)
        {
            return SwingClock.PhaseOf(swing, _danger.SwingTime + (seconds * Pace), group);
        }

        // Seconds of a crossing until a pad comes to a line. The bolsters hang on one side meanwhile and come from there, so the other half is the
        // last one that they reach; and it is the first one that they left, just as long before.
        private static float StillFree(SwingData swing, float hangs, float u)
        {
            double pad = (-Math.Sign(hangs) * u) - (swing.thick * 0.5) - CourseMap.RunnerRadius;
            return (float)((SwingClock.BlockedSeconds(swing) * 0.5) + (Math.Asin(pad / SwingClock.ReachOf(swing)) * swing.period * 0.5 / Math.PI));
        }

        // The same for the line that it has on the deck and for the one on which it is now, whichever is worse, in real seconds. From the side of a
        // rest it comes in with a swing, a little farther than its line. And beside him it goes as far out as he makes it. On its way across the deck it
        // is still on the half to which the pads come first, or which they leave last.
        private float LeastFree(SwingData swing, float hangs, in RunnerState self, in RunnerState tavi)
        {
            int half = HalfOf(self);
            float beside = BesideTavi(tavi) ? Math.Min(DeckOuter, (half * LineOf(tavi)) + CrewSight.NarrowStripHalf + OffHisStrip) : 0f;
            float now = Math.Max(-DeckOuter, Math.Min(DeckOuter, half * self.U));
            float inner = now > DeckHalf + FromWall ? DeckHalf - SwingsIn : Math.Min(now, DeckHalf);
            return Math.Min(StillFree(swing, hangs, half * inner), StillFree(swing, hangs, half * Math.Max(Math.Max(now, beside), DeckHalf))) / Pace;
        }

        private int HalfOf(in RunnerState self)
        {
            return _half != 0 ? _half : self.U >= 0f ? 1 : -1;
        }

        // The least share of its speed along the road that takes it over a way before the pads are at its line.
        private float LeastUnder(in RunnerState self, SwingData swing, int group, float way)
        {
            SwingPhase phase = PhaseIn(swing, group, 0f);
            if (phase.Blocked)
            {
                return 1f;
            }

            float rises = Math.Max(0f, _top - self.Velocity.Z) / KitDefaults.GroundAcceleration * 0.5f;
            float left = ((phase.ClosesIn + StillFree(swing, phase.U, self.U)) / Pace) - KeepsFree - rises;
            return left <= 0f ? 1f : Math.Min(1f, way / left / _top);
        }

        // ---- how it runs

        private RunnerInput RunThrough(in RunnerState self, in RunnerState tavi, SwingData swing, int group)
        {
            SwingGroupData here = swing.groups[group];
            if (_slips)
            {
                State = CrewState.Slip;
                float share = _part.Slip == Slip.Under ? Math.Min(1f, StopSpeed(here.from + StopsUnderAt - self.M) / _top) : 1f;
                return share < LeastPush ? default : RunUnderSwings(self, tavi, share, 0f);
            }

            State = BesideTavi(tavi) && _ahead < 0f ? CrewState.Pass : CrewState.Run;

            // Out from under them, and not only up to their edge: somebody may stand right behind it.
            float least = Math.Max(Creeps / _top, LeastUnder(self, swing, group, here.to + StepsBack - self.M));
            return RunUnderSwings(self, tavi, 1f, least);
        }

        // Straight on, on its half beside Tavi. Under the bolsters it never gets slower than it has to be to get out in time: the least share.
        private RunnerInput RunUnderSwings(in RunnerState self, in RunnerState tavi, float share, float least)
        {
            // From the front row on it goes to its line on the deck, or it would run into the end of the wall: the sooner the faster it comes.
            float comes = _speed * (SideStart + Thought + (Math.Max(0f, Math.Abs(self.U) - DeckHalf) / SideIn));
            float ahead = self.M + Math.Max(Math.Max(BeforeGroup + FromWall, comes), LineAhead + (LineTime * _speed));
            float u = LineOnDeck(self, tavi, IsNarrowAt(self.Area, self.M) || IsNarrowAt(self.Area, ahead));
            if (TryBlocker(self, u, out RunnerState blocker, out float gap))
            {
                share = Math.Min(share, FollowShare(blocker, gap));
            }

            share = Math.Min(Math.Max(share, least), ShareBehindMate(self));
            float room = (float)Math.Sqrt(Math.Max(0f, 1f - (least * least)));
            float side = Aside(self, u, _top * Math.Min(ToItsLine, Math.Max(SideFirst, room)));
            float forward = Math.Min(_top * share, (float)Math.Sqrt((_top * _top) - (side * side)));
            float comesIn = ComesInFor(self);
            if (comesIn > 0f)
            {
                int next = SwingClock.NextGroup(_map.Data(self.Area).swing, self.M);
                float wall = next < 0 ? float.MaxValue : _map.Data(self.Area).swing.groups[next].from - FromWall - self.M;
                forward = Math.Min(forward, Math.Max(0f, wall) / comesIn);
            }

            forward = WithSide(self, side, forward);
            return Push(side, forward, Length(side, forward) / _top);
        }

        // As it takes back a side step, the speed along the road gets only what is left of the push of one thought: the edge is near.
        private static float WithSide(in RunnerState self, float side, float forward)
        {
            float left = ForwardLeft(self, side) - Math.Max(0f, self.Velocity.Z);
            float faster = self.Velocity.Z + left;
            return forward >= 0f ? Math.Min(forward, Math.Max(0f, faster)) : Math.Max(forward, Math.Min(0f, self.Velocity.Z - left));
        }

        // Seconds until it is on the deck side of the end of the wall; 0 when it comes round it in full run.
        private static float ComesInFor(in RunnerState self)
        {
            float beside = Math.Abs(self.U);
            return beside < FarOut ? 0f : SideStart + ((beside - DeckMost) / SideIn);
        }

        // Its line on this half, as far beside Tavi's as the road lets it. When he takes this half it goes over to the other one, before him or behind.
        private float LineOnDeck(in RunnerState self, in RunnerState tavi, bool narrow)
        {
            int half = HalfOf(self);
            float line = LineOf(tavi);
            float strip = (narrow ? CrewSight.NarrowStripHalf : CrewSight.StripHalf) + OffHisStrip;
            float most = narrow ? DeckMost : RestWall;
            float usual = narrow ? DeckHalf : RestLine;
            bool under = SwingClock.GroupAt(_map.Data(self.Area).swing, self.M) >= 0;
            if (!BesideTavi(tavi) && (under || !ComesBehind(tavi)))
            {
                // On the deck it keeps the line that it has: each step to the side costs time under the bolsters. And from a rest it goes to it at once.
                _half = half;
                return half * (IsNarrowAt(self.Area, self.M) ? Math.Max(DeckHalf, Math.Min(DeckMost, half * self.U)) : DeckHalf);
            }

            bool fits = most - (half * line) >= strip - OffHisStrip;
            bool other = most + (half * line) >= strip - OffHisStrip;
            half = !fits && other && !under && (_ahead > (narrow ? CrewSight.StripAhead : CrossesFrom) || _ahead < -CrossesBehind) ? -half : half;
            _half = half;
            return half * Math.Min(narrow ? DeckEdge(self) : most, Math.Max(usual, (half * line) + strip));
        }

        // How far beside the middle there is room for it on a deck: the walls of a rest end at its corners.
        private float DeckEdge(in RunnerState self)
        {
            bool free = IsNarrowAt(self.Area, self.M - BeforeCorner) && IsNarrowAt(self.Area, self.M + BeforeCorner + (_speed * CornerTime));
            return free ? DeckOuter : DeckMost;
        }

        private bool IsNarrowAt(AreaId area, float m)
        {
            return _map.TryWidth(area, Math.Min(m, _map.LengthOf(area) - 0.01f), out _, out float half) && half * 2f < CrewSight.NarrowRoad;
        }

        // ---- where it stands

        // Ready before the group when he is there, when he has company or when he comes; and else at the beginning of the rest, where he sees it from
        // the one before.
        private RunnerInput StandBeforeGroup(in RunnerState self, in RunnerState tavi, SwingData swing, int group, float his, bool errand)
        {
            SwingGroupData next = swing.groups[group];
            float rest = group == 0 ? 0f : swing.groups[group - 1].to;
            float back = self.M - (group == 0 ? 0f : rest + StepsBack);
            bool comes = group > 0 && his >= swing.groups[group - 1].from && tavi.Velocity.Z > HeRuns;
            bool starts = errand || !OnRoad(tavi) || group == 0 || DeckAt(self) != null || his >= rest || comes || _slipAt == group + 1 || HasCompany(self, tavi);
            float line = LineOf(tavi);
            bool near = OnRoad(tavi) && (BesideTavi(tavi) || ComesBehind(tavi) || his > (group == 0 ? -EndSide : swing.groups[group - 1].from));
            bool tight = BesideTavi(tavi) && _ahead < AtShoulder && IsNarrowAt(self.Area, self.M) && DeckMost - (self.U >= line ? line : -line) < CrewSight.NarrowStripHalf;
            if (tight && !errand)
            {
                _half = self.U >= 0f ? 1 : -1;
                State = CrewState.Read;
                return GoToRow(self, tavi, -_ahead - _near - BehindBack, 0f, LastPlace(self, tavi, next) - self.M, back, true);
            }

            bool hold = _ahead < 0f && _ahead > -FarBehind && !MayBeNear && OnRoad(tavi) && !errand;
            float last = LastPlace(self, tavi, next);
            float bestM = Math.Min(self.M, last), bestU = self.U, best = float.MaxValue;

            // Far enough before him it still has the choice, and takes the half that the bolsters leave first in the opening in which he comes.
            bool chooses = comes && !errand && _ahead > CrewSight.StripAhead + 1.5f;
            int worse = chooses ? Math.Sign(PhaseIn(swing, group, HeGoesIn(tavi, swing, group, his) + StillEarly).U) : 0;

            // Nobody changes the half before him. But who is right on the way over as he sets off goes on, when this half has no room beside him.
            bool goesOver = BesideTavi(tavi) && _ahead > GoesOverFrom && IsNarrowAt(self.Area, self.M) && Math.Abs(self.U - line) < CrewSight.NarrowStripHalf * 0.5f
                && DeckOuter - (self.U >= line ? line : -line) < CrewSight.NarrowStripHalf;
            for (int row = 0; row < HallRows && !hold; row++)
            {
                float at = starts ? RowBefore(self, next, group, row) : rest + BehindGroup + (row * RowStep);
                if (at < rest + FromWall || at > last)
                {
                    continue;
                }

                bool narrow = IsNarrowAt(self.Area, at);
                float strip = (narrow ? CrewSight.NarrowStripHalf : CrewSight.StripHalf) + OffHisStrip;
                float most = narrow ? DeckMost : RestWall;
                for (int place = 0; place < (narrow || row == 0 || _stays > LeavesWall ? 2 : 4); place++)
                {
                    // A line on Tavi's way gives way to its side, as far as there is road.
                    int side = (place & 1) == 0 ? 1 : -1;
                    float u = side * (place > 1 ? RestWall : narrow ? DeckHalf : RestLine);
                    bool inWay = near && his < at + _near && (u - line) * side < strip;
                    u = inWay ? line + (side * strip) : u;
                    bool room = Math.Abs(u) <= most;
                    u = Math.Max(-most, Math.Min(most, u));
                    room |= (u - line) * side >= strip - OffHisStrip;
                    bool across = (BesideTavi(tavi) || ComesBehind(tavi)) && !goesOver && (u - line) * (self.U - line) < 0f;
                    if (!room || across || !_plans.IsFree(_part.Id, _map.ToWorld(self.Area, at, u)))
                    {
                        continue;
                    }

                    // Where he runs near one edge of the deck there is no room on that half.
                    float price = (row * LaterRow) + (Math.Abs(at - self.M) * AlongPrice) + Math.Abs(u - self.U);
                    price += (OnRoad(tavi) && DeckMost - (side * line) < CrewSight.NarrowStripHalf + (OffHisStrip * 0.5f) ? OtherHalf : 0f) + (side == worse ? WorseHalf : 0f);
                    price -= Math.Abs(at - self.M) < KeepsPlace && Math.Abs(u - self.U) < KeepsPlace ? KeepsPlace : 0f;
                    if (price < best)
                    {
                        best = price;
                        bestM = at;
                        bestU = u;
                    }
                }
            }

            if (best == float.MaxValue && near && Math.Abs(self.U - line) < CrewSight.StripHalfAt(_map, self) + OffHisStrip)
            {
                // It stays where it is, but not on his way.
                int side = self.U >= line ? 1 : -1;
                float most = IsNarrowAt(self.Area, self.M) ? DeckEdge(self) : RestWall;
                bestU = Math.Max(-most, Math.Min(most, line + (side * (CrewSight.StripHalfAt(_map, self) + OffHisStrip))));
            }

            // Two who hold right behind a group: the second one goes a step to the wall.
            for (float u = Math.Abs(bestU); best == float.MaxValue && u <= RestWall && !IsNarrowAt(self.Area, bestM); u += FromWall)
            {
                if (_plans.IsFree(_part.Id, _map.ToWorld(self.Area, bestM, bestU >= 0f ? u : -u)))
                {
                    bestU = bestU >= 0f ? u : -u;
                    break;
                }
            }

            _half = bestU >= 0f ? 1 : -1;
            _plans.Set(_part.Id, _map.ToWorld(self.Area, bestM, bestU));
            State = starts ? CrewState.Read : CrewState.WaitUp;
            return GoToRow(self, tavi, bestM - self.M, bestU - self.U, last - self.M, back, starts);
        }

        private RunnerInput GoToRow(in RunnerState self, in RunnerState tavi, float dm, float du, float before, float behind, bool starts)
        {
            // To its line first: he may be right behind it. As long as it is on the deck that ends at the edge, and it goes near it only for him.
            float ahead = self.M + LineAhead + (LineTime * _speed);
            bool deck = IsNarrowAt(self.Area, self.M) || (dm > 0f && IsNarrowAt(self.Area, ahead));
            float edge = BesideTavi(tavi) || ComesBehind(tavi) ? Math.Min(DeckEdge(self), EdgeBefore(self)) : DeckHalf;
            float u = deck ? Math.Max(-edge, Math.Min(edge, self.U + du)) : self.U + du;
            du = u - self.U;
            bool inWay = BesideTavi(tavi) && Math.Abs(self.U - LineOf(tavi)) < CrewSight.StripHalfAt(_map, self) + (OffHisStrip * 0.5f);
            float side = Aside(self, u, deck && (DeckAt(self) == null || IsNarrowAt(self.Area, self.M)) ? SideOnDeck : _top * ToItsLine);
            float forward = Math.Min(StopSpeed(Math.Abs(dm)), (float)Math.Sqrt((_top * _top) - (side * side)));

            // Not faster than it gets there in one thought: the edge is near.
            float least = Math.Min(OutOfWay * _top, Math.Max(LeastPush * 1.2f * _top, Math.Abs(du) / Thought));
            side = inWay && Math.Abs(du) > 0.02f && Length(side, forward) < least ? Math.Sign(side) * least : side;
            forward = WithSide(self, side, dm < 0f ? -forward : forward);

            // Where there is room it goes round the others. On the deck and in the entry everybody has a line of its own, and out of his way it goes
            // straight, up to the last bit.
            RunnerInput input = Length(du, dm) < PlaceSlack && !inWay ? default : Push(side, forward, Length(side, forward) / _top);
            input = inWay || IsNarrowAt(self.Area, self.M) ? input : StepWithRoom(self, tavi, input);

            // Back to the beginning of a rest it comes from far, and steps round the others there: so it slows down sooner.
            input.MoveZ = Math.Max(-StopSpeed(behind * SlowsBack) / _top, Math.Min(input.MoveZ, StopSpeed(before) / _top));
            bool still = _speed < StandingSpeed && Length(input.MoveX, input.MoveZ) < LeastPush;
            return !still ? input : Face(self, starts ? 0f : YawTo(self, tavi.Feet.X, tavi.Feet.Z));
        }

        // ---- the mistake on its card

        // It happens under the group on the card or, when Tavi was not there to see it, under one of the next.
        private void ChooseGroup(SwingData swing, int zone, float m, float his)
        {
            bool card = _part.Zone == zone && (_part.Slip == Slip.Early || _part.Slip == Slip.Under);
            _slipAt = card ? Math.Max(_slipAt, _part.SlipAt) : 0;
            while (_slipAt > 0 && _slipAt <= swing.groups.Length && (m >= swing.groups[_slipAt - 1].to || (!_slips && his > swing.groups[_slipAt - 1].from)))
            {
                _slipAt++;
                _slips = false;
            }

            // Behind the last group there is nothing left for it.
            _slipAt = _slipAt > swing.groups.Length ? 0 : _slipAt;
            _slips &= _slipAt > 0;
        }

        // Whether it runs in now although it cannot get through: a beat too early, or so that it stops there and looks up. Only while Tavi is behind
        // it, near enough to see it, and does not come along in this opening himself. Two never do it at the same time.
        private bool MakesMistake(in RunnerState self, in RunnerState tavi, SwingData swing, int group, float way, float his)
        {
            float from = swing.groups[group].from;
            if (AnotherSlips || !OnRoad(tavi) || _ahead < SlipsAhead || way > MateBefore || his >= from || MateOnLine(self) || (!MayBeNear && _ahead < CrewSight.ViewTo))
            {
                return false;
            }

            float there = PressWay.SecondsFor(way, self.Velocity.Z, _top);
            SwingPhase phase = PhaseIn(swing, group, there);
            float closes = phase.ClosesIn / Pace;
            float blocked = phase.Blocked ? ((float)SwingClock.BlockedSeconds(swing) - phase.OpensIn) / Pace : 0f;
            bool early = _part.Slip == Slip.Early;
            bool time = early ? (phase.Blocked ? blocked < IntoCrossing : closes < TooLate) : !phase.Blocked && closes > LooksForLeast;

            // Where he is as the pads come: he may be on his way still, or he stands before the group.
            float pads = there + closes;
            float speed = Math.Max(0f, tavi.Velocity.Z);
            float then = Math.Min(from, his + (speed * pads));
            float eta = PressWay.SecondsFor(from - his, speed, Math.Max(_taviTop, SlowerMate * _top));
            float needs = early ? 0f : (swing.groups[group].to - from) / _top;
            bool late = eta + needs > pads + HeIsLate || (speed < HeRuns && (early || _taviStands > HeWatches));
            return time && late && then >= from - (DeckAt(self) != null ? SeesOnDeck : SeesFrom);
        }
    }
}
