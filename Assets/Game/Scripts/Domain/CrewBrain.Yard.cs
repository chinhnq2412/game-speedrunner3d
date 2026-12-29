using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// Zone 2: Klonk's Yard. Klonk hunts Tavi only, so a co-player could run past him for free. The yard rule keeps the race fair:
    /// nobody leaves a box before a ring has locked in it. AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        private const float KeepMargin = 0.3f;
        private const float FarSide = 12f;

        // Less of a push than this is a stop.
        private const float Halts = 0.05f;
        private const float RingMargin = 0.5f;
        private const float TaviStaysOut = 6f;
        private const float MouthMargin = 0.85f;
        private const float FenceMargin = 1.4f;
        private const float StareDepth = 2.72f;
        private const float CloseDepth = 2.8f;
        private const float StepInReach = 0.12f;
        private const float StepInAlong = 0.8f;
        private const float CardDistance = 3.4f;
        private const float WideTurn = 1.25f;
        private const float RoadSide = 0.95f;

        // Along the edge of the yard one can go round a ring that lies beside it.
        private const float EdgeSide = 12.2f;
        private const float NearFence = 4f;
        private const float LanePrice = 3f;
        private const float RoundMargin = 0.1f;

        // The practice ring lies there from Tavi's first metres in the yard to the landing 1.2 s later.
        private const float PracticeUntilM = 8f;

        // Choosing a waiting place: the grid, and what a metre and each drawback cost.
        private const float PlaceStepM = 1.4f;
        private const float PlaceStepU = 1.2f;
        private const float BeforeFence = 2f;
        private const float MovesUp = 8.5f;
        private const float LooksOn = 0.5f;
        private const float WayPrice = 0.25f;
        private const float DepthPrice = 0.25f;
        private const float AsidePrice = 0.4f;
        private const float UnseenPrice = 9f;
        private const float BeyondPrice = 4f;
        private const float DeepPrice = 2f;
        private const float SpotPrice = 3f;
        private const float ComesAlone = 9.5f;
        private const float TaviGoesIn = 8f;
        private const float GoesAlong = 6f;
        private const float AcrossPrice = 5f;
        private const float JumpsFar = 11.5f;
        private const float JumpsAcross = 16f;
        private const float DodgeRow = 3f;
        private const float RowLeft = 0.5f;
        private const float RowPrice = 3f;
        private const float StripRoom = 0.6f;
        private const float StripLeft = 0.1f;
        private const float RingRoom = 0.6f;
        private const float RingLeft = 0.1f;
        private const float FrameFrom = 5f;
        private const float FrameLeft = 1.5f;
        private const float FrameSlope = 0.8f;
        private const float FrameBack = 6f;
        private const int FewSeen = 2;

        // Places behind the last fence of a build that ends in the yard, in a line on each side of its mouth: metres past the fence,
        // metres from the end of the mouth to the first one, and metres from one to the next.
        private const float EndPast = 3.2f;
        private const float EndDepth = 0.6f;
        private const float EndAside = 1.35f;
        private const float EndStep = 1.65f;

        // Seconds of Klonk that pass in one second of the runners: his rings lock and land later when he is calm.
        private float _pace = 1f;

        private int _box;
        private int _locks;
        private int _locksNeeded;
        private int _locksAtLine;
        private int _lockedBoxes;
        private bool _wasLocked;
        private bool _arrived;
        private bool _going;
        private bool _stepsIn;
        private bool _through;
        private float _goIn;
        private float _outside;
        private float _mouthU;
        private bool _comes;
        private bool _hasPlace;
        private float _placeM;
        private float _placeU;
        private bool _practiceSeen;

        private void ResetYard()
        {
            _box = 0;
            _locks = 0;
            _lockedBoxes = 0;
            _wasLocked = true;
            _practiceSeen = false;
            StartBox();
        }

        private void StartBox()
        {
            _hasPlace = false;
            _arrived = false;
            _going = false;
            _stepsIn = false;
            _through = false;
            _goIn = -1f;
            _locksAtLine = -1;
            _outside = 0f;
            _mouthU = float.NaN;
        }

        private RunnerInput ThinkYard(in RunnerState self, in RunnerState tavi, in DangerView danger)
        {
            AreaData yard = _map.Data(AreaId.Zone2);
            _pace = DangerClock.PaceOf(danger);
            NoticeLock(danger, yard);
            while (_box < yard.boxes.Length && Opens(yard, _box) && self.M > yard.boxes[_box].fence + FenceMargin * 0.8f)
            {
                _box++;
                StartBox();
            }

            if (_resting && Rests(self, tavi, _map.Data(AreaId.Zone1)))
            {
                State = CrewState.WaitUp;
                return Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
            }

            bool last = _box >= yard.boxes.Length;
            bool card = !last && Opens(yard, _box) && _part.Slip != Slip.None && _part.Zone == 2 && _part.SlipAt == _box + 1;
            if (!last && !card && !_arrived && !_part.LetsOnePass && _box > 0 && (_lockedBoxes & (1 << _box)) != 0 && !MouthBeyondTavi(self, tavi, yard.boxes[_box]))
            {
                // A ring has locked on Tavi in this box before it has come to a place in it: nothing is left to wait for.
                _going = true;
            }

            NoteRings(tavi, danger, yard, card);
            if (card && TryStepIn(self, tavi, danger, yard, out RunnerInput into))
            {
                return into;
            }

            if (TryLeaveRing(self, danger, yard, _going, out RunnerInput away))
            {
                State = CrewState.Act;
                return away;
            }

            if (last)
            {
                return ToArch(self, tavi, yard);
            }

            if (!Opens(yard, _box))
            {
                return Finish(self, tavi, yard, yard.boxes[_box - 1]);
            }

            if ((OnlyPractice() && (HasPractised(tavi) || self.M < yard.boxes[_box].line + yard.crew.waitPastLine[1])) || _going)
            {
                return ThroughMouth(self, tavi, danger, yard, yard.boxes[_box]);
            }

            return WaitInBox(self, tavi, danger, yard, yard.boxes[_box], card);
        }

        // Tavi's strip lies between it and the mouth. It takes a waiting place then and does not queue up at the strip.
        private bool MouthBeyondTavi(in RunnerState self, in RunnerState tavi, BoxData box)
        {
            float line = LineOf(tavi);
            return BesideTavi(tavi) && ((box.mouth[0] + box.mouth[1]) * 0.5f - line) * (self.U - line) < 0f;
        }

        private static bool Opens(AreaData yard, int box)
        {
            return yard.closedAt <= 0f || yard.boxes[box].fence < yard.closedAt;
        }

        // What it keeps away from in this thought: the ring, Klonk, and the practice mark before the ring lies on it. Everybody of
        // the crew has seen Klonk practise many times, and where he does it is painted on nobody's way.
        private void NoteRings(in RunnerState tavi, in DangerView danger, AreaData yard, bool card)
        {
            float keep = card ? yard.klonk.ring + 1f : yard.crew.keepFromRing + RoundMargin;
            bool marked = KlonkClock.TryRing(danger, out MarkArea ring);
            if (marked)
            {
                KeepAway(_map.ToWorld(AreaId.Zone2, ring.M, ring.U), keep);
            }

            bool practice = OnlyPractice();
            _practiceSeen |= practice && (danger.BootDown || (marked && danger.RingLocked));
            if (practice && !_practiceSeen && (tavi.Area != AreaId.Zone2 || tavi.M < PracticeUntilM / _pace))
            {
                KeepAway(_map.ToWorld(AreaId.Zone2, yard.practice[0], yard.practice[1]), keep);
            }

            _map.ToRoad(AreaId.Zone2, danger.Boot.X, danger.Boot.Z, out float bootM, out _);
            _comes = !practice && _box < yard.boxes.Length && Opens(yard, _box) && bootM < yard.boxes[_box].line;
            if (_comes && _taviTop < ComesAlone)
            {
                // Klonk springs to his spot in this box when Tavi comes through the fence, and nobody has to step out of his way then.
                // A quick Tavi would find nobody in front of him: the places at the mouth are near the spot. For him it is only a price.
                KeepAway(_map.ToWorld(AreaId.Zone2, yard.boxes[_box].spot[0], yard.boxes[_box].spot[1]), keep);
            }

            // In box A his boot is stuck, or he goes on to box B: a step past the ring that lay there is enough, until he has aimed at a
            // Tavi who stays in box A.
            KeepAway(new V3(danger.Boot.X, 0f, danger.Boot.Z), practice && (_lockedBoxes & 1) == 0 ? yard.klonk.ring + RingMargin : keep);
        }

        // Box A: the ring that locks in it is the one of Klonk's practice, when Tavi comes into the yard. He aims at Tavi there only if
        // Tavi stays. So nobody waits for another ring, and nobody leaves before this one.
        private bool OnlyPractice()
        {
            return _box == 0;
        }

        // The ring where he practises, and not one after a Tavi who stays in box A.
        private static bool IsPractice(AreaData yard, in MarkArea ring)
        {
            return Length(ring.M - yard.practice[0], ring.U - yard.practice[1]) < 0.3f;
        }

        // Seen, or Tavi is so far into the yard that the ring must have locked.
        private bool HasPractised(in RunnerState tavi)
        {
            return _practiceSeen || tavi.Area > AreaId.Zone2 || (tavi.Area == AreaId.Zone2 && tavi.M >= PracticeUntilM / _pace);
        }

        // Counts the rings that lock on Tavi in the present box, and remembers in which boxes there was one. The hop to a keeper spot and
        // the practice mark are no such rings. When Tavi has gone on, it waits its 6 s here.
        private void NoticeLock(in DangerView danger, AreaData yard)
        {
            bool locked = KlonkClock.TryRing(danger, out MarkArea ring) && danger.RingLocked;
            if (locked && !_wasLocked && !OnSpot(yard, ring))
            {
                float m = ring.M;
                bool aimed = !IsPractice(yard, ring);
                for (int i = 0; i < yard.boxes.Length; i++)
                {
                    if (m >= yard.boxes[i].line - yard.klonk.ring && m <= yard.boxes[i].fence + yard.klonk.ring)
                    {
                        _locks += i == _box ? 1 : 0;
                        _lockedBoxes |= aimed ? 1 << i : 0;
                    }
                }
            }

            _wasLocked = locked;
        }

        // The hop of Klonk to the next box, which a runner sees from the box before.
        private static bool OnSpot(AreaData yard, in MarkArea ring)
        {
            foreach (BoxData box in yard.boxes)
            {
                float dm = ring.M - box.spot[0];
                float du = ring.U - box.spot[1];
                if (dm * dm + du * du <= 0.09f)
                {
                    return true;
                }
            }

            return false;
        }

        // A ring lies around it: out by the shortest way that no fence closes. Farther out it keeps the 5 m of the rule, but for one who
        // runs past the ring to the mouth. Nobody runs up to the practice mark, so who is near that one only leaves the ring itself.
        private bool TryLeaveRing(in RunnerState self, in DangerView danger, AreaData yard, bool passes, out RunnerInput input)
        {
            input = default;
            if (!KlonkClock.TryRing(danger, out MarkArea ring) || !danger.RingLocked)
            {
                return false;
            }

            float dm = self.M - ring.M;
            float du = self.U - ring.U;
            float distance = (float)Math.Sqrt(dm * dm + du * du);
            bool inside = distance < ring.Radius + RingMargin;
            float goal = inside || IsPractice(yard, ring) ? ring.Radius + RingMargin : yard.crew.keepFromRing + KeepMargin;
            if (distance >= goal || (!inside && passes))
            {
                return false;
            }

            // The way out is no way on: who still has to wait stays on its side of the fence.
            float farthest = WaitsUpTo(yard);
            float best = float.MaxValue;
            float bestX = 0f;
            float bestZ = 0f;
            for (int i = 0; i < 16; i++)
            {
                double angle = i * Math.PI / 8.0;
                float dz = (float)Math.Cos(angle);
                float dx = (float)Math.Sin(angle);

                // Way along this direction until the runner is out of the circle; u grows against X.
                float along = dm * dz - du * dx;
                float way = -along + (float)Math.Sqrt(Math.Max(0f, along * along - distance * distance + goal * goal));
                if (way < best && self.M + dz * way <= farthest && Reachable(self, yard, self.M + dz * way, self.U - dx * way))
                {
                    best = way;
                    bestX = dx;
                    bestZ = dz;
                }
            }

            if (best == float.MaxValue)
            {
                return false;
            }

            // A quick one would run past the edge of the circle, and through a mouth behind it.
            input = Push(bestX, bestZ, inside ? 1f : Math.Min(0.8f, best / (_top * Thought * 1.5f)));
            return true;
        }

        // The last metre for somebody who still has to wait in its box: the mouth is open, and only the rule keeps it there.
        private float WaitsUpTo(AreaData yard)
        {
            bool waits = !_going && _box > 0 && _box < yard.boxes.Length && Opens(yard, _box);
            return waits ? yard.boxes[_box].fence - FenceMargin * 0.5f : float.MaxValue;
        }

        // A straight way that stays in the yard and crosses no fence outside its mouth. An open yard is left through its arch.
        private bool Reachable(in RunnerState self, AreaData yard, float m, float u)
        {
            bool beyond = yard.closedAt > 0f ? m > yard.closedAt - yard.fence.thickness : m > yard.length - CourseMap.RunnerRadius && Math.Abs(u) > ArchHalf(yard);
            if (Math.Abs(u) > EdgeSide || m < LeastM || beyond)
            {
                return false;
            }

            foreach (BoxData box in yard.boxes)
            {
                float edge = yard.fence.thickness * 0.5f + CourseMap.RunnerRadius;
                if (Math.Max(self.M, m) < box.fence - edge || Math.Min(self.M, m) > box.fence + edge)
                {
                    continue;
                }

                float low = box.mouth[0] + CourseMap.RunnerRadius;
                float high = box.mouth[1] - CourseMap.RunnerRadius;
                if (Math.Min(self.U, u) < low || Math.Max(self.U, u) > high)
                {
                    return false;
                }
            }

            return true;
        }

        // ---- waiting

        private RunnerInput WaitInBox(in RunnerState self, in RunnerState tavi, in DangerView danger, AreaData yard, BoxData box, bool card)
        {
            bool taviInside = tavi.Area == AreaId.Zone2 && tavi.M >= box.line && tavi.M < box.fence;
            float m;
            float u;
            if (card && taviInside)
            {
                // Its mistake begins with the place: too near to Tavi.
                m = Clamp(tavi.M + 1f, box.line + yard.crew.waitPastLine[0], box.fence - 3f);
                u = tavi.U + (Math.Abs(self.U - tavi.U) > 1f ? SideOf(self, tavi.U) : _side) * CardDistance;
                u = Math.Max(-FarSide, Math.Min(FarSide, u));
                KeepFromKlonk(self, danger, yard, box, ref m, ref u);
            }
            else
            {
                ChoosePlace(self, tavi, yard, box, taviInside);
                m = _placeM;
                u = _placeU;
            }

            _plans.Set(_part.Id, _map.ToWorld(AreaId.Zone2, m, u));
            float off = Math.Max(Math.Abs(m - self.M), Math.Abs(u - self.U));
            bool free = !(BesideTavi(tavi) && InsideStrip(self.U, LineOf(tavi), CrewSight.StripHalf));
            bool there = free && off < (card ? 0.8f : _speed < StandingSpeed ? 0.4f : 0.2f);
            bool atMouth = !card && m > box.line + yard.crew.waitPastLine[1];
            _locksAtLine = _locksAtLine < 0 && self.M >= box.line ? _locks : _locksAtLine;
            if (!_arrived && free && off < 0.7f)
            {
                // Who waits right at the mouth has nothing to wait for when one ring has locked since it came into the box.
                _arrived = true;
                _locksNeeded = atMouth && _locksAtLine >= 0 ? _locksAtLine + 1 : _locks + 1 + (_part.LetsOnePass ? 1 : 0);
            }

            // Tavi keeps out of the box, or has left it behind: after 6 s it goes without a ring.
            _outside = taviInside ? 0f : _outside + (self.M >= box.line ? Thought : 0f);
            if (_outside >= TaviStaysOut)
            {
                _part.Slip = card ? Slip.None : _part.Slip;
                _going = true;
            }
            else if (_arrived && !card && _goIn < 0f && _locks >= _locksNeeded)
            {
                _goIn = _member.pause[1] * Form.lockWait;
            }
            else if (_goIn >= 0f)
            {
                // At the mouth it does not watch Tavi run by: the ring lies behind them both, so it goes along.
                bool along = atMouth && taviInside && tavi.Velocity.Z > StandingSpeed && self.M - tavi.M < GoesAlong;
                _goIn = along ? -1f : _goIn - Thought;
                _going = _goIn < 0f;
            }

            if (there)
            {
                State = _outside > 0f && self.M - tavi.M > FarAhead ? CrewState.WaitUp : CrewState.Read;
                V3 look = _outside > 0f ? tavi.Feet : danger.Boot;
                return _speed > StandingSpeed ? default : Face(self, YawTo(self, look.X, look.Z));
            }

            // Round Klonk, not through him.
            float dm = m - self.M;
            float du = u - self.U;
            float share = Math.Min(1f, (float)Math.Sqrt(dm * dm + du * du) / (_top * Thought * 1.5f));
            RoundRings(self, tavi, ref dm, ref du);
            State = CrewState.Run;
            return Respect(self, tavi, -du, dm, share);
        }

        // A waiting place of its own: 3 to 8 m past the white line, 6 to 7 m beside Tavi, 5 m from Klonk, with room to the others.
        // When Tavi goes deeper into the box, two or more go with him and wait in front of him, where the player sees them.
        private void ChoosePlace(in RunnerState self, in RunnerState tavi, AreaData yard, BoxData box, bool taviInside)
        {
            if (_hasPlace && Math.Abs(tavi.Velocity.X) > QuickAside && BesideTavi(tavi))
            {
                // Tavi steps out of a ring. Whoever looks for a new place now runs along in front of him all the way.
                return;
            }

            float line = LineOf(tavi);
            float middle = (box.mouth[0] + box.mouth[1]) * 0.5f;
            float depth = box.line + _member.waitPastLine;
            float beside = yard.crew.besideU[0] + (yard.crew.besideU[1] - yard.crew.besideU[0]) * _part.Dice;
            float taviM = Math.Max(taviInside ? tavi.M + Math.Max(0f, tavi.Velocity.Z) * LooksOn : 0f, box.line + TaviGoesIn);
            taviM = Math.Min(taviM, box.fence - BeforeFence - FrameFrom);
            bool seenByOthers = CountFramed(tavi, taviM, box) >= FewSeen;

            // A quick Tavi who jumps out of a ring gets as far to the side as they stand beside him. Nobody waits on that row then.
            bool jumpsFar = taviInside && _taviTop >= JumpsFar;
            bool stops = jumpsFar && Math.Abs(tavi.Velocity.Z) < StandingSpeed && Math.Abs(tavi.Velocity.X) < StandingSpeed;

            // While Tavi runs across the box nobody knows yet on which side of the mouth he will wait.
            bool moves = Math.Abs(tavi.Velocity.X) > QuickAside;
            if (_hasPlace && Allowed(tavi, _placeM, _placeU, RingLeft, StripLeft) && !(stops && Math.Abs(_placeM - tavi.M) < DodgeRow - RowLeft)
                && (seenByOthers || (Framed(tavi, taviM, _placeM, _placeU, FrameLeft) && (moves || !BeyondTavi(line, middle, _placeU)))))
            {
                return;
            }

            float from = box.line + yard.crew.waitPastLine[0];
            float to = Math.Min(box.fence - BeforeFence, Math.Max(box.line + yard.crew.waitPastLine[1], taviM + MovesUp));
            float best = float.MaxValue;
            bool across = BesideTavi(tavi);
            for (float m = from; m <= to + 0.01f; m += PlaceStepM)
            {
                for (float u = -FarSide; u <= FarSide + 0.01f; u += PlaceStepU)
                {
                    if (!Allowed(tavi, m, u, RingRoom, StripRoom))
                    {
                        continue;
                    }

                    // Beside Tavi where he stands. Farther in: close to the fence, beside the way that he is going to take.
                    bool deep = m > taviM + FrameLeft;
                    float price = WayPrice * Length(m - self.M, u - self.U) + DepthPrice * Math.Abs(m - (deep ? to : depth));
                    price += AsidePrice * Math.Abs(Math.Abs(u - (deep ? middle : line)) - beside);
                    price += seenByOthers ? (deep ? DeepPrice : 0f) : Framed(tavi, taviM, m, u, FrameFrom) ? 0f : UnseenPrice;
                    price += deep && BeyondTavi(line, middle, u) ? BeyondPrice : 0f;
                    price += across && (u - line) * (self.U - line) < 0f ? AcrossPrice : 0f;
                    price += RingBetween(self, m, u) ? AcrossPrice : 0f;
                    price += jumpsFar && Math.Abs(m - tavi.M) < DodgeRow ? RowPrice : 0f;
                    price += _comes && Length(m - box.spot[0], u - box.spot[1]) < yard.crew.keepFromRing + RoundMargin ? SpotPrice : 0f;
                    if (price < best)
                    {
                        best = price;
                        _placeM = m;
                        _placeU = u;
                        _hasPlace = true;
                    }
                }
            }

            if (!_hasPlace)
            {
                _hasPlace = true;
                _placeM = self.M;
                _placeU = self.U;
            }
        }

        // Out of every ring, out of Tavi's strip and not next to anybody's place.
        private bool Allowed(in RunnerState tavi, float m, float u, float ringRoom, float stripRoom)
        {
            V3 at = _map.ToWorld(AreaId.Zone2, m, u);
            for (int i = 0; i < _ringCount; i++)
            {
                if (Length(at.X - _ringX[i], at.Z - _ringZ[i]) < _ringKeep[i] + ringRoom)
                {
                    return false;
                }
            }

            return !InFrontOfTavi(tavi, at.Z, u, stripRoom) && _plans.IsFree(_part.Id, at);
        }

        // The straight way to a place leads through a circle that it has to go round.
        private bool RingBetween(in RunnerState self, float m, float u)
        {
            float dm = m - self.M;
            float du = u - self.U;
            float squared = dm * dm + du * du;
            for (int i = 0; i < _ringCount && squared > 0.01f; i++)
            {
                _map.ToRoad(AreaId.Zone2, _ringX[i], _ringZ[i], out float ringM, out float ringU);
                float along = Clamp(((ringM - self.M) * dm + (ringU - self.U) * du) / squared, 0f, 1f);
                if (Length(self.M + dm * along - ringM, self.U + du * along - ringU) < _ringKeep[i] - RingLeft)
                {
                    return true;
                }
            }

            return false;
        }

        private bool InFrontOfTavi(in RunnerState tavi, float z, float u, float room)
        {
            float ahead = z - tavi.Feet.Z;
            return OnRoad(tavi) && ahead > -_near && ahead < CrewSight.StripAhead + room && InsideStrip(u, LineOf(tavi), CrewSight.StripHalf + room);
        }

        // Whether a place in the yard is in the picture when Tavi is at a given metre.
        private static bool Framed(in RunnerState tavi, float taviM, float m, float u, float least)
        {
            float ahead = m - taviM;
            return ahead >= least && Math.Abs(u - tavi.U) < (ahead + FrameBack) * FrameSlope;
        }

        // Tavi's strip lies between a place and the mouth. Whoever waits there gets away behind him, and a quick Tavi would come into
        // the next box alone. One who jumps 10 m aside is on another line when he goes on, and would jump at those who wait there.
        private bool BeyondTavi(float line, float mouth, float u)
        {
            return _taviTop < JumpsAcross && Math.Abs(mouth - line) > CrewSight.StripHalf && (mouth - line) * (u - line) < 0f;
        }

        // Others who will be in front of Tavi there and can leave the box in front of him.
        private int CountFramed(in RunnerState tavi, float taviM, BoxData box)
        {
            float line = LineOf(tavi);
            float mouth = (box.mouth[0] + box.mouth[1]) * 0.5f;
            int count = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                if (_crew[i].Id != _part.Id && _crew[i].Drawn && _plans.TryGet(_crew[i].Id, out V3 at) && _map.AreaAt(at.Z) == AreaId.Zone2)
                {
                    _map.ToRoad(AreaId.Zone2, at.X, at.Z, out float m, out float u);
                    count += m < box.fence && Framed(tavi, taviM, m, u, FrameLeft) && !BeyondTavi(line, mouth, u) ? 1 : 0;
                }
            }

            return count;
        }

        // Moves the place of a mistake out of Klonk's reach, or there would be a hit before the ring has locked.
        private void KeepFromKlonk(in RunnerState self, in DangerView danger, AreaData yard, BoxData box, ref float m, ref float u)
        {
            float keep = yard.klonk.ring + 1f;
            for (int round = 0; round < 2; round++)
            {
                if (KlonkClock.TryRing(danger, out MarkArea ring))
                {
                    KeepFrom(ring.M, ring.U, keep, self, box, ref m, ref u);
                }

                _map.ToRoad(AreaId.Zone2, danger.Boot.X, danger.Boot.Z, out float bootM, out float bootU);
                KeepFrom(bootM, bootU, keep, self, box, ref m, ref u);
            }
        }

        private static void KeepFrom(float fromM, float fromU, float keep, in RunnerState self, BoxData box, ref float m, ref float u)
        {
            float dm = m - fromM;
            float du = u - fromU;
            if (dm * dm + du * du >= keep * keep)
            {
                return;
            }

            float half = (float)Math.Sqrt(Math.Max(0f, keep * keep - dm * dm));
            int side = self.U >= fromU ? 1 : -1;
            float near = fromU + side * half;
            float other = fromU - side * half;
            if (Math.Abs(near) <= FarSide)
            {
                u = near;
            }
            else if (Math.Abs(other) <= FarSide)
            {
                u = other;
            }
            else
            {
                m = Math.Max(box.line + 0.5f, fromM - keep);
            }
        }

        // ---- the mistake cards

        // Stands and stares inside the ring, or goes too close to the landing. It has to get there on its own legs in time.
        private bool TryStepIn(in RunnerState self, in RunnerState tavi, in DangerView danger, AreaData yard, out RunnerInput input)
        {
            input = default;
            BoxData box = yard.boxes[_box];
            _stepsIn &= danger.RingLocked;
            if (!KlonkClock.TryRing(danger, out MarkArea ring) || !danger.RingLocked || self.M < box.line || tavi.Area != AreaId.Zone2 || tavi.M < box.line)
            {
                return false;
            }

            float dm = self.M - ring.M;
            float du = self.U - ring.U;
            float distance = (float)Math.Sqrt(dm * dm + du * du);

            // To the side of the ring, so that the way of Tavi stays free: well inside, or just inside.
            float depth = _part.Slip == Slip.Stare ? StareDepth : CloseDepth;
            float goalDm = Clamp(dm, -StepInAlong, StepInAlong);
            float goalDu = (du >= 0f ? 1f : -1f) * (float)Math.Sqrt(depth * depth - goalDm * goalDm);
            float wayM = goalDm - dm;
            float wayU = goalDu - du;
            float way = (float)Math.Sqrt(wayM * wayM + wayU * wayU);
            if (!_stepsIn && distance > depth && way > _top * Math.Max(0f, ring.TimeLeft / _pace - 0.2f))
            {
                return false;
            }

            float m = ring.M + goalDm;
            float u = ring.U + goalDu;
            if (!_stepsIn && way > StepInReach && !Reachable(self, yard, m, u))
            {
                return false;
            }

            _stepsIn = true;
            State = CrewState.Slip;
            V3 goal = _map.ToWorld(AreaId.Zone2, m, u);
            input = way > StepInReach ? Towards(self, goal.X, goal.Z, 1f) : Face(self, YawTo(self, danger.Boot.X, danger.Boot.Z));
            return true;
        }

        // ---- going

        private RunnerInput ThroughMouth(in RunnerState self, in RunnerState tavi, in DangerView danger, AreaData yard, BoxData box)
        {
            float from = box.mouth[0] + MouthMargin;
            float to = box.mouth[1] - MouthMargin;
            float before = box.fence - FenceMargin;
            bool beside = BesideTavi(tavi);
            float line = LineOf(tavi);

            float bestU = float.NaN;
            float bestCost = float.MaxValue;
            for (int i = 0; i <= 8; i++)
            {
                float u = from + (to - from) * i / 8f;
                bool closed = InsideRings(_map.ToWorld(AreaId.Zone2, before, u)) || (beside && InsideStrip(u, line, CrewSight.StripHalf + StripMargin));
                float cost = Math.Abs(u - self.U) + LaneTaken(self, box.fence, u) + (u == _mouthU ? -1.5f : 0f);
                if (!closed && cost < bestCost)
                {
                    bestU = u;
                    bestCost = cost;
                }
            }

            _mouthU = bestU;
            if (float.IsNaN(bestU))
            {
                // The ring lies in the mouth, or Tavi stands there. It waits for the way, and not at the edge of the ring.
                State = CrewState.Yield;
                return TryLeaveRing(self, danger, yard, false, out RunnerInput away) ? away : StandClear(self, tavi, danger);
            }

            State = beside && _ahead < 0f ? CrewState.Pass : CrewState.Act;
            bool lined = self.U > from - 0.2f && self.U < to + 0.2f && self.M > before - 0.6f;
            _through |= lined;
            if (_through)
            {
                // In the mouth it does not turn round: straight on is the shortest way out of everybody's way.
                State = CrewState.Act;
                return StepWithRoom(self, tavi, Along(self, Clamp(self.U, from, to), 1f));
            }

            float dm = before - self.M;
            float du = bestU - self.U;
            RoundRings(self, tavi, ref dm, ref du);
            RunnerInput step = Respect(self, tavi, -du, dm, 1f);

            // Only who runs may pass nearer to a ring. Held up in front of Tavi's way it goes on out of the ring, and waits there.
            bool stands = step.MoveX * step.MoveX + step.MoveZ * step.MoveZ < Halts * Halts;
            return stands && TryLeaveRing(self, danger, yard, false, out RunnerInput back) ? back : step;
        }

        private bool InsideRings(V3 at)
        {
            for (int i = 0; i < _ringCount; i++)
            {
                if (Length(at.X - _ringX[i], at.Z - _ringZ[i]) < _ringKeep[i])
                {
                    return true;
                }
            }

            return false;
        }

        // Somebody who is in the mouth already, or nearer to it, on this line across it.
        private float LaneTaken(in RunnerState self, float fence, float u)
        {
            float price = 0f;
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                if (_crew[i].Id != _part.Id && _crew[i].Drawn && other.Area == AreaId.Zone2 && Math.Abs(other.M - fence) < NearFence && other.M > self.M - InFront)
                {
                    price += LanePrice * Math.Max(0f, 1f - Math.Abs(other.U - u) / RoomSide);
                }
            }

            return price;
        }

        private void RoundRings(in RunnerState self, in RunnerState tavi, ref float dm, ref float du)
        {
            for (int i = 0; i < _ringCount; i++)
            {
                _map.ToRoad(AreaId.Zone2, _ringX[i], _ringZ[i], out float m, out float u);
                Round(self, tavi, m, u, _ringKeep[i], ref dm, ref du);
            }
        }

        // One can go by a ring at that side: there is ground, and Tavi's strip does not lie across the way.
        private bool SideOpen(in RunnerState self, in RunnerState tavi, float edge)
        {
            float line = LineOf(tavi);
            return Math.Abs(edge) <= EdgeSide && !(BesideTavi(tavi) && (InsideStrip(edge, line, CrewSight.StripHalf) || (edge - line) * (self.U - line) < 0f));
        }

        // Turns a wished direction to the edge of a circle when the straight way would cut it.
        private void Round(in RunnerState self, in RunnerState tavi, float fromM, float fromU, float keep, ref float dm, ref float du)
        {
            float cm = fromM - self.M;
            float cu = fromU - self.U;
            float distance = (float)Math.Sqrt(cm * cm + cu * cu);
            float length = (float)Math.Sqrt(dm * dm + du * du);
            if (length < 0.01f || distance > length + keep)
            {
                return;
            }

            if (distance < keep)
            {
                // Already too near: away from it, mixed with the way it wants to go.
                dm = dm / length - cm / Math.Max(0.1f, distance) * WideTurn;
                du = du / length - cu / Math.Max(0.1f, distance) * WideTurn;
                return;
            }

            float along = (cm * dm + cu * du) / length;
            float across = (cm * du - cu * dm) / length;
            if (along <= 0f || Math.Abs(across) >= keep)
            {
                return;
            }

            double open = Math.Asin(Math.Min(1f, keep / distance));
            double to = Math.Atan2(cu, cm);
            int side = across >= 0f ? 1 : -1;
            if (!SideOpen(self, tavi, fromU + side * keep) && SideOpen(self, tavi, fromU - side * keep))
            {
                side = -side;
            }

            dm = (float)Math.Cos(to + side * open);
            du = (float)Math.Sin(to + side * open);
        }

        // Behind the last fence, to the cleared arch. The plaza behind it is narrower than the yard.
        private RunnerInput ToArch(in RunnerState self, in RunnerState tavi, AreaData yard)
        {
            State = CrewState.Run;
            float half = ArchHalf(yard) - RoadSide;
            return Respect(self, tavi, self.U - Clamp(self.U, -half, half), Math.Max(1f, yard.length - self.M), 1f);
        }

        // From the middle to where a runner touches the end of the yard beside the arch.
        private float ArchHalf(AreaData yard)
        {
            AreaData plaza = _map.Data(CourseMap.PlazaBehind(2));
            return (plaza != null ? plaza.width : yard.width) * 0.5f - CourseMap.RunnerRadius;
        }

        // Behind the last fence of this build: beside the mouth, looking back.
        private RunnerInput Finish(in RunnerState self, in RunnerState tavi, AreaData yard, BoxData fence)
        {
            int side = _plans.LineOf(_part.Id);
            bool beside = BesideTavi(tavi) && _ahead < CrewSight.StripAhead + StripRoom;
            int nearer = self.U > (beside ? LineOf(tavi) : (fence.mouth[0] + fence.mouth[1]) * 0.5f) ? 1 : -1;
            bool room = _plans.CountOthers(_part.Id, nearer) < EndRoom(fence, nearer);
            if (side == 0 || (beside && side != nearer && room && _speed < StandingSpeed))
            {
                // Best without Tavi's way between it and its place.
                side = room ? nearer : -nearer;
            }

            _plans.LineUp(_part.Id, side, self.U * side);
            float m = fence.fence + EndPast + (_part.Id & 1) * EndDepth;
            float u = EndPlace(tavi, fence, side, _plans.PlaceOf(_part.Id), m);
            _plans.Set(_part.Id, _map.ToWorld(AreaId.Zone2, m, u));
            float near = _speed < StandingSpeed ? 0.12f : 0.07f;
            if (Math.Abs(self.M - m) < near && Math.Abs(self.U - u) < near)
            {
                State = CrewState.Stretch;
                return _speed > StandingSpeed ? default : Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
            }

            State = CrewState.Run;
            return RunTo(self, tavi, m, u);
        }

        // How many can stand between an end of the mouth and the edge of the yard.
        private static int EndRoom(BoxData fence, int side)
        {
            float end = side > 0 ? fence.mouth[1] : -fence.mouth[0];
            return 1 + (int)((EdgeSide - end - EndAside) / EndStep);
        }

        // The place of a number in the line. Places in front of Tavi are left out.
        private float EndPlace(in RunnerState tavi, BoxData fence, int side, int number, float m)
        {
            float first = (side > 0 ? fence.mouth[1] : fence.mouth[0]) + side * EndAside;
            int room = EndRoom(fence, side);
            float u = first;
            for (int i = 0; i < room; i++)
            {
                u = first + side * i * EndStep;
                if (!InFrontOfTavi(tavi, _map.ToWorld(AreaId.Zone2, m, u).Z, u, StripLeft) && number-- <= 0)
                {
                    break;
                }
            }

            return u;
        }
    }
}
