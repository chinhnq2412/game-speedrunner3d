using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// The road of zones 4 to 9 without its dangers. On a wide road a co-player runs at the side and lets Tavi have the middle. On a narrow
    /// deck and in the bends of the chase it runs in file: far enough ahead of Tavi, or behind him. It decides that at the last place to
    /// wait before such a stretch, and there it lets him through when its lead is too short. AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        // The line it aims at lies this far ahead: metres, and seconds of its speed.
        private const float LineAhead = 0.5f, LineTime = 0.15f;

        // The lead it needs in a file: the strip, some room, and what a quicker Tavi gains on the way, at least so many m/s.
        // Everybody who goes in before it takes some metres too.
        private const float LeadRoom = 1.5f, HeGains = 0.5f, BendTakes = 0.08f, QueueTakes = 4f;

        // So far before a stretch it decides whether it goes in. In a rest it then keeps to its line, or has time to get aside.
        private const float DecidesAt = 20f;

        // Once it goes it goes, also when the lead gets a little shorter on the last metres before the stretch.
        private const float StillGoes = 1f;

        // It waits for a Tavi who is farther behind than this, and sets off when he is so many metres from being too near.
        private const float WaitsFrom = 29f, SetsOffWithin = 4f;

        // In front of Tavi on a wide road: the lead from which on it runs no faster than he does.
        private const float LeadOnRoad = 23f, LeadSpread = 5f;

        // On an open deck it never stands. It jogs when he is far behind.
        private const float JogShare = 0.3f;

        // Behind Tavi in a file: seconds of its speed that it keeps, because he may turn round at once and be as fast as it is.
        private const float KeepsBack = 0.3f;

        // How far Tavi has to be behind the gate before one follows him through it: metres, and seconds of its speed.
        private const float BeyondGate = 12f, ComesBack = 1.5f;

        // One for whom there is no room within 30 m of him keeps this far away. Behind him in the alley it is farther: when he turns round there it
        // has to get back into the pocket first.
        // Off a deck it comes to him all the same when he has been standing on a rest for so many seconds.
        private const float AwayFromHim = 32f, AwayOnRoad = 0.2f, AwayBeforeWind = 0.3f, AwayInAlley = 0.7f, AwaySlack = 5f, RestsFrom = 3f;

        // Where it stands before a stretch, and how near to the wall of a closed pocket.
        // It never stays nearer to the stretch than LastStop.
        private const float PocketStop = 3f, RestStop = 4f, LastStop = 1f, SlidesOver = 2f, SlideSide = 1.8f, WallSide = 0.45f, WidestLane = 5.05f;

        // Beside the middle of the road, metres. On a narrow deck it aims at the line itself.
        private const float LaneFrom = 3f, LaneSpread = 2f;
        private const float LeastPush = 0.05f, SideFirst = 0.3f;

        // Beside the Bank key of a plaza, on which it does not wait: metres from its edge, and the share of its speed with which it leaves it.
        private const float OffKey = 0.2f, LeavesKey = 0.6f;

        // At the neck of a stretch: how far beside the line it may still be, and the share of its speed with which it gets there.
        private const float NeckRoom = 0.9f, NeckShare = 0.6f, NeckLooks = 7f;

        // Places at the end of a road that does not go on, one behind the other: metres before the end and beside the middle. Who runs before
        // Tavi goes there from EndTurns before the end on, who comes behind him from EndSide on, where the last place is.
        private const float EndLast = 1.2f, EndFile = 2.6f, EndSide = 20f, EndTurns = 28f, EndU = 4.9f;

        // So many metres behind a file it goes on in any case.
        private const float ClearsExit = 14f;

        private readonly CrewFiles _files;
        private bool _goes;

        // The beginning of the stretch before which it has stopped. It stays there until it goes in, wherever in the pocket it found a place.
        private float _standsBefore = float.MinValue;

        /// <summary>
        /// Gets or sets whether it may be within 30 m of Tavi where the road is narrow. The director knows who is where and leaves room for three.
        /// </summary>
        internal bool MayBeNear { get; set; } = true;

        /// <summary>
        /// Gets or sets whether three are between it and a Tavi who comes behind it. It then goes onto a deck only when it stays out of the 30 m to the end.
        /// </summary>
        internal bool IsOneTooMany { get; set; }

        // Seconds of its speed that it stays farther away than 32 m. The wind can stop it a moment later than it wants.
        private float AwayTime => _part.Zone == CrewFiles.FirstZone ? AwayBeforeWind : AwayOnRoad;

        // Whether the road here is that of zones 4 to 9, with the plaza before it.
        private bool OnLaterRoad(AreaId area)
        {
            return (int)area >= (int)Road.Behind(CrewFiles.FirstZone - 1) && (Road.IsZone(area) || (Road.IsPlaza(area) && _map.Data(area + 1) != null));
        }

        /// <summary>
        /// Tells the lead over Tavi with which one who stands in a file sets off: with less he would be too near before the end of it.
        /// </summary>
        /// <param name="self">Itself.</param>
        /// <param name="crew">Everybody of the crew. After a head start the question comes before its first thought.</param>
        /// <returns>Metres.</returns>
        internal float SetsOffAt(in RunnerState self, IReadOnlyList<CrewView> crew)
        {
            _crew = crew;
            _top = SpeedLadder.TopSpeed(_level());
            return NeededLead(self, _files.At(self.Feet.Z, out _), Math.Min(0f, self.Velocity.Z)) + SetsOffWithin;
        }

        // An errand is the way to a place far behind the gate: it goes there without a look at how far behind Tavi is.
        private RunnerInput ThinkLane(in RunnerState self, in RunnerState tavi, bool errand)
        {
            float z = self.Feet.Z;
            CrewFiles.Stretch file = _files.At(z, out float room);
            bool narrow = _map.TryWidth(self.Area, self.M, out _, out float half) && half * 2f < CrewSight.NarrowRoad;

            // Who waits before a bend and slides a little over the line still waits. Before a deck there is an edge behind the line.
            bool inside = z >= file.From + (!narrow && _standsBefore == file.From ? SlidesOver : 0f);
            bool alley = InAlley(self);
            bool near = inside || _standsBefore == file.From || z + (alley ? AlleyDecidesAt : DecidesAt) >= file.From;
            State = CrewState.Run;
            float left = LeftToEnd(self);
            if (left < EndSide || (left < EndTurns && !(OnRoad(tavi) && _ahead < 0f)))
            {
                return StandAtEnd(self, tavi);
            }

            if (near && ThinkFade(self, tavi, file, room, inside, narrow, out RunnerInput falls))
            {
                return falls;
            }

            // In a file nobody is beside him: who is behind him there stays behind, also when he comes back. Where he has left the narrow road
            // it runs on until it has left it too, and where both have room before a stretch it goes to its place there, past him.
            if (OnRoad(tavi) && _ahead <= (inside ? 0f : -_near) && (narrow || near))
            {
                // From a plaza he cannot come back onto the deck. From a rest he can, so there it keeps its distance until he has stood a while.
                bool past = tavi.Feet.Z >= file.To || (narrow && !inside && tavi.Feet.Z < file.From);
                bool comes = Road.IsPlaza(tavi.Area) || _taviStands > RestsFrom;
                if (past && comes && _files.HasRoom(tavi) && TryRunOut(self, tavi, file, out RunnerInput runOut))
                {
                    return runOut;
                }

                if (inside || narrow || tavi.Feet.Z >= file.From)
                {
                    return FollowInFile(self, tavi, file, room, inside, narrow);
                }
            }

            // On an errand it walks, but not when he comes too near behind it.
            float walk = OnRoad(tavi) && _ahead < NeededLead(self, file, _speed) + SetsOffWithin ? 1f : _share;
            if (inside)
            {
                // Nobody jogs in the wind: it waits for him in the next pocket.
                return RunLine(self, tavi, file, alley ? 1f : Math.Max(JogShare, errand ? walk : ShareAhead(tavi)));
            }

            if (near && !MayGo(self, tavi, file, errand))
            {
                State = OnRoad(tavi) && _ahead < NeededLead(self, file, _speed) ? CrewState.Yield : CrewState.WaitUp;
                return StandAside(self, tavi, file, room, narrow);
            }

            _standsBefore = float.MinValue;
            return narrow || near ? RunLine(self, tavi, file, errand ? walk : 1f) : RunAtSide(self, tavi, z < room + ClearsExit);
        }

        // ---- in file

        // The lead over Tavi that keeps it out of his strip to the end of the stretch.
        private float NeededLead(in RunnerState self, in CrewFiles.Stretch file, float speed)
        {
            float way = file.To - Math.Max(self.Feet.Z, file.From);
            float lost = way / _top * Math.Max(HeGains, _taviTop - _top);
            if (RoadLine.Exists(_map.Data(_map.AreaAt(file.To - 1f)).bends))
            {
                // It is in the first bend already while he still runs straight on.
                lost += BendTakes * Math.Min(way, CrewSight.StripAhead + LeadRoom);
            }

            // To get to its speed it needs time, and one more thought when it stands. From the side it has to get back to the line first.
            float slow = Math.Max(0f, _top - speed);
            float start = (slow * slow / (2f * KitDefaults.GroundAcceleration)) + (speed < StandingSpeed ? _top * Thought : 0f);
            float line = TimeToLine(self, file);
            start += line > 0f ? Math.Max(0f, (line * _top) - (file.Neck - self.Feet.Z)) : 0f;
            return CrewSight.StripAhead + LeadRoom + lost + start + (QueueTakes * BeforeIt(self, file));
        }

        // How many stand or run between it and a stretch: they go in one after the other.
        private int BeforeIt(in RunnerState self, in CrewFiles.Stretch file)
        {
            int count = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                bool first = other.Feet.Z > self.Feet.Z || (other.Feet.Z == self.Feet.Z && i < _part.Id);
                count += _crew[i].Drawn && i != _part.Id && first && other.Feet.Z < file.From ? 1 : 0;
            }

            return count;
        }

        // Metres to the end of the last road, also where the Crown lies behind it, or to where Tavi alone is chased; more than any road where it goes on.
        private float LeftToEnd(in RunnerState self)
        {
            bool ends = Road.IsZone(self.Area) && (!Road.IsPlaza(self.Area + 1) || _map.Data(self.Area + 1) == null);
            return ends ? BeatRoad.EndOf(_map.Data(self.Area)) - self.M : float.MaxValue;
        }

        // Whether it goes into the next stretch now, in front of Tavi.
        private bool MayGo(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, bool errand)
        {
            if (!OnRoad(tavi) || (_goes && !_holds && self.Feet.Z + StopWay() + (_speed * Thought) + 1f > file.From))
            {
                return true;
            }

            float need = NeededLead(self, file, _speed) - (_goes ? StillGoes : 0f);
            bool stands = _speed < StandingSpeed;

            // It is company for a Tavi who comes. For one who stands it waits, but not so near that it could not set off any more before him.
            float most = stands ? need + SetsOffWithin : Math.Max(InAlley(self) ? AlleyWaitsFrom : WaitsFrom, need + SetsOffWithin);
            bool comes = tavi.Velocity.Z > StandingSpeed || _ahead < NeededLead(self, file, 0f) + LeadRoom;
            if (!MayBeNear)
            {
                // In the alley the next pocket is near, and whoever stays in this one blocks the others there.
                // They set off one after the other, so the one at the front does it the sooner the more stand behind it.
                need += IsOneTooMany && !InAlley(self) ? AwayFromHim - CrewSight.StripAhead - LeadRoom : 0f;
                most = Math.Max(AwayFromHim + (AwayTime * _top), need) + AwaySlack + (InAlley(self) ? QueueTakes * StandBehind(self) : 0f);
                comes = true;
            }
            else if (InAlley(self) && !Leans(tavi))
            {
                // Who waits for the pause goes with this one when he would be too near at the next one.
                most = Math.Max(most, need + SetsOffWithin + (Math.Max(0f, tavi.Velocity.Z) * TimeToNextPause));
            }

            else if (FadeNear(self, file, out _) != null)
            {
                // Before a road that falls away all go that stand there, so the one at the front does it the sooner the more stand behind it.
                most += QueueTakes * StandBehind(self);
            }

            bool falls = FadeNear(self, file, out _) != null;
            need = falls ? Math.Min(need, LeastLead(self, file)) : need;
            _goes = (_ahead >= need && (errand || (comes && _ahead <= most))) || (falls && PassesStanding(tavi));
            return _goes;
        }

        // Ahead of Tavi: as fast as it can up to a lead at which he sees it well, and from there on as fast as he is.
        private float ShareAhead(in RunnerState tavi)
        {
            if (!OnRoad(tavi) || _ahead <= 0f)
            {
                return 1f;
            }

            float lead = MayBeNear ? LeadOnRoad + (LeadSpread * _part.Dice) : AwayFromHim + (AwayTime * _top);
            float his = Math.Max(0f, tavi.Velocity.Z);

            // It counts what he gains until it is as fast as he is.
            float slower = Math.Max(0f, his - _speed);
            float left = _ahead - (slower * slower / (2f * KitDefaults.GroundAcceleration)) - (slower * Thought);
            return Math.Max(0f, Math.Min(1f, (his + ((lead - left) * 1.5f)) / _top));
        }

        // Metres between it and a Tavi in front of it. When he comes back it counts what both still run towards each other until it has turned.
        private float GapBehind(in RunnerState self, in RunnerState tavi)
        {
            float closing = tavi.Velocity.Z < -StandingSpeed ? Math.Max(0f, self.Velocity.Z - tavi.Velocity.Z) : 0f;
            return -_ahead - (closing * closing / (2f * Braking)) - (closing * Thought);
        }

        // Off a deck that Tavi has left: as fast as it can, and so that it can still stop behind him. Not while he comes back and is near.
        private bool TryRunOut(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, out RunnerInput input)
        {
            float left = GapBehind(self, tavi) - _near;
            input = default;
            if (tavi.Velocity.Z < -StandingSpeed && left < HoldMargin + (KeepsBack * _top))
            {
                return false;
            }

            float speed = Math.Max(0f, tavi.Velocity.Z) + (float)Math.Sqrt(2f * SideBraking * Math.Max(0f, left));
            input = RunLine(self, tavi, file, Math.Min(1f, speed / _top));
            return true;
        }

        // Behind Tavi: it keeps its distance, and when he turns round it runs back before him to the last place with room and lets him by.
        private RunnerInput FollowInFile(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, float room, bool inside, bool narrow)
        {
            // In a wind column it comes closer, so that it gets out of it behind a Tavi who stands in the pocket.
            float turns = inside && InAlley(self) ? 0f : KeepsBack * _top;
            float away = AwayFromHim + ((InAlley(self) ? AwayInAlley : AwayTime) * _top);
            float keep = MayBeNear ? _near + HoldMargin + turns : away;
            float speed = tavi.Velocity.Z + ((GapBehind(self, tavi) - keep) * 3f);
            _goes = false;
            float beyond = BeyondGate + (ComesBack * _top) + (!MayBeNear && self.Area == AreaId.Plaza3 ? AwayFromHim : 0f);
            if (Road.IsPlaza(self.Area) && self.M < _map.Data(self.Area).go.lineM - PastBank && tavi.Feet.Z < file.Neck + beyond && !WaitedLong(self))
            {
                // Nobody gets back through the gate. As long as he may come back to it, it stays on the plaza. Before the alley the others stay
                // longer, or he would find all of them behind it.
                speed = 0f;
            }

            // One who has to stay away from him does not let him come nearer in a pocket either, down to the gate.
            bool back = tavi.Velocity.Z < -StandingSpeed && speed < 0f;
            if ((back && (inside || (narrow && !MayBeNear && self.M > DecidesAt))) || (inside && speed < 0f && TurnsBack(self, tavi)))
            {
                return RunBack(self, tavi, Math.Min(1f, -speed / _top));
            }

            if (inside)
            {
                return RunLine(self, tavi, file, Math.Max(0f, Math.Min(1f, speed / _top)));
            }

            if (speed > LeastPush * _top)
            {
                return RunLine(self, tavi, file, Math.Min(1f, speed / _top));
            }

            State = CrewState.Yield;
            return StandAside(self, tavi, file, room, narrow);
        }

        // Along the line in the middle of the road, in the wind along the one of the alley. There it may have to stay before the next column.
        private RunnerInput RunLine(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, float share)
        {
            bool alley = InAlley(self);
            bool closes = alley && LeavesColumn(self);
            if (!closes && !PassesFalling(self, tavi) && TryBlocker(self, self.U, out RunnerState blocker, out float gap))
            {
                share = Math.Min(share, FollowShare(blocker, gap));
            }

            share = alley ? Math.Min(share, ShareBehindMates(self, closes ? CloseUp : AlongSpace)) : share;
            if (alley && HoldsForWind(self, tavi, out float stop))
            {
                share = Math.Min(share, StopSpeed(stop - self.Feet.Z) / _top);
                State = _speed < StandingSpeed ? CrewState.Read : State;
            }

            // Who brakes looks less far ahead at once. Else it would go on to the side as fast as before and over the line in a bend.
            float look = self.Feet.Z + LineAhead + (LineTime * Math.Min(_speed, Math.Min(1f, share) * _top));
            float u = alley ? AlleyLine(self, tavi) : OnKeys(self, tavi, look, _files.LineU(look));
            bool leaves = alley && NearHisWay(self, tavi) && InsideStrip(self.U, LineOf(tavi), CrewSight.NarrowStripHalf);
            RunnerInput go = leaves ? AlongBehind(self, u, share, LeavesAside) : share >= 1f ? Along(self, u, 1f) : AlongBehind(self, u, share);
            float way = file.Neck - self.Feet.Z;
            float time = TimeToLine(self, file, BesideStanding(self, tavi, file.Neck, _files.LineU(file.Neck)));
            if (way > 0f && way < NeckLooks && time > 0f)
            {
                // From the side of a pocket or of the plaza: not over the edge beside the deck, and not against the front there.
                go.MoveZ = Math.Min(go.MoveZ, way / time / _top);
            }

            return go;
        }

        // The speed at which it can still stop so many metres on, one thought later.
        private static float StopSpeed(float way)
        {
            const float Back = SideBraking * Thought;
            return way <= 0f ? 0f : Math.Min(way / (Thought * 1.5f), (float)Math.Sqrt((Back * Back) + (2f * SideBraking * way)) - Back);
        }

        private float TimeToLine(in RunnerState self, in CrewFiles.Stretch file)
        {
            return TimeToLine(self, file, _files.LineU(file.Neck));
        }

        // Seconds until it is near enough to its line at the neck of a stretch; 0 when it is, or when it is past the neck.
        private float TimeToLine(in RunnerState self, in CrewFiles.Stretch file, float line)
        {
            if (InAlley(self))
            {
                // The deck there is as wide as the pocket before it.
                return 0f;
            }

            float beside = Math.Abs(self.U - line) - NeckRoom;
            return self.Feet.Z < file.Neck && beside > 0f ? (beside / (NeckShare * _top)) + Thought : 0f;
        }

        // Back along the line of the road. In the alley there is a half for each of them.
        private RunnerInput RunBack(in RunnerState self, in RunnerState tavi, float share)
        {
            float line = InAlley(self) ? AlleyLine(self, tavi) : _files.LineU(self.Feet.Z - LineAhead - (LineTime * Math.Min(_speed, share * _top)));
            float side = Aside(self, line, _top * 0.75f);
            float back = Math.Min(_top * share, (float)Math.Sqrt((_top * _top) - (side * side)));
            return Push(side, -back, (float)Math.Sqrt((side * side) + (back * back)) / _top);
        }

        // ---- where there is room

        // Before a stretch, out of Tavi's strip: at the wall of a pocket, at the side of a rest, or where it stands on a plaza.
        private RunnerInput StandAside(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, float room, bool narrow)
        {
            RunnerInput input;
            _standsBefore = file.From;
            if (Road.IsPlaza(self.Area))
            {
                // Only who takes the prize stands on the Bank key.
                BankData bank = _map.Data(self.Area).bank;
                float du = self.U - bank.u;
                float dm = self.M - bank.m;
                bool onKey = Length(du, dm) < (bank.diameter * 0.5f) + OffKey;
                input = onKey ? Respect(self, tavi, -du, dm, LeavesKey) : Respect(self, tavi, 0f, 0f, 0f);
                if (onKey && Length(input.MoveX, input.MoveZ) < LeastPush && FadeNear(self, file, out _) != null)
                {
                    // Tavi stands beside the key: it leaves it along the road.
                    input = Respect(self, tavi, 0f, dm < 0f ? -1f : 1f, LeavesKey);
                }
            }
            else if (narrow)
            {
                input = StandInPocket(self, tavi, file, room);
            }
            else
            {
                _map.TryWidth(self.Area, self.M, out float middle, out float half);
                bool slides = self.Velocity.Z > 0f && self.Feet.Z + StopWay() > file.From - LastStop && DeckAt(self, file.From);

                // Who cannot stop before a deck any more goes only so far to the side that it has ground there too.
                float u = middle + (SideFor(self, tavi) * (slides ? SlideSide : Math.Min(half - RoadSide, WidestLane)));
                float front = BehindMates(self, file, file.From - RestStop, room, u, SideSpace);
                float way = self.Feet.Z + StopWay() < front ? front - self.Feet.Z : Math.Min(0f, file.From - LastStop - self.Feet.Z);
                float side = self.U - u;
                float left = Length(side, way);

                // First to the side: he may be close behind.
                way = Math.Min(way, LaneFrom + (Math.Abs(side) * SideFirst));
                input = left < PlaceSlack ? Respect(self, tavi, 0f, 0f, 0f) : Respect(self, tavi, side, way, Math.Min(1f, left / (_top * Thought * 1.5f)));
            }

            bool still = _speed < StandingSpeed && Length(input.MoveX, input.MoveZ) < LeastPush;
            return still ? Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z)) : input;
        }

        // Whether the stretch that begins there, on the same road, is a deck and not a bend.
        private bool DeckAt(in RunnerState self, float from)
        {
            return _map.TryWidth(self.Area, self.M + (from - self.Feet.Z) + 0.5f, out _, out float half) && half * 2f < CrewSight.NarrowRoad;
        }

        // A closed pocket is as narrow as the deck, but its walls hold whoever leans against them.
        private RunnerInput StandInPocket(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, float room)
        {
            _map.TryWidth(self.Area, self.M, out float middle, out float half);
            float low = middle - half + WallSide;
            float high = middle + half - WallSide;
            float line = LineOf(tavi);
            int side = SideFor(self, tavi);
            float u = side > 0 ? high : low;
            if (BesideTavi(tavi) && (u - line) * side < CrewSight.NarrowStripHalf)
            {
                // He comes along this wall: over to the other one, at once. As long as the wall is just outside his strip, it stays there.
                u = side > 0 ? low : high;
            }

            if (InAlley(self) && self.Feet.Z + StopWay() > file.From - (0.5f * StopsBefore))
            {
                // Who comes to a stop only where the wall ends keeps away from the edge behind it.
                u = Math.Max(middle - EdgeLine, Math.Min(middle + EdgeLine, u));
            }

            float way = BehindMates(self, file, PlaceBefore(self, tavi, file.From, room), room, u, Math.Abs(u - middle)) - self.Feet.Z;
            const float Back = SideBraking * Thought;
            float ahead = Math.Min(_top, Math.Min(Math.Abs(way) / (Thought * 1.5f), (float)Math.Sqrt((Back * Back) + (2f * SideBraking * Math.Abs(way))) - Back));
            float across = Aside(self, u, _top * 0.9f);
            return Push(across, way < 0f ? -ahead : ahead, Length(across, ahead) / _top);
        }

        // World Z of a place before a stretch, or one place behind whoever stands on the same line already: never two beside each other.
        private float BehindMates(in RunnerState self, in CrewFiles.Stretch file, float stop, float room, float u, float beside)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                bool before = mate.Feet.Z > self.Feet.Z || (mate.Feet.Z == self.Feet.Z && i < _part.Id);
                if (_crew[i].Drawn && i != _part.Id && before && mate.Feet.Z < file.From && Math.Abs(mate.U - u) < beside)
                {
                    stop = Math.Min(stop, Math.Max(room + 1f, mate.Feet.Z - AlongSpace));
                }
            }

            return stop;
        }

        // World Z of its place in a pocket before a stretch. Before Tavi it goes to the front of the room, and brakes where it is when it can
        // stop no earlier. Behind him it stops at once, and runs back into the room when he comes back.
        private float PlaceBefore(in RunnerState self, in RunnerState tavi, float deck, float room)
        {
            float z = self.Feet.Z;
            float front = deck - PocketStop;
            float place;
            if (_ahead < 0f)
            {
                place = tavi.Velocity.Z < -StandingSpeed ? Math.Min(z, front) : z;
            }
            else
            {
                place = z + StopWay() < front ? front : z;
            }

            // The room may begin farther on than it is, behind a column with a railing. It must not run there past him.
            float back = _ahead < 0f ? Math.Min(room + 1f, z) : room + 1f;
            return Math.Max(back, Math.Min(place, deck - (InAlley(self) ? StopsBefore : LastStop)));
        }

        // Whether its place in zones 4 to 9 is on the other side of Tavi's way and he is too near to cross it. It then stays on its side.
        private bool CrossesBefore(in RunnerState self, in RunnerState tavi, float u)
        {
            float line = LineOf(tavi);
            return Road.IsZone(self.Area) && OnLaterRoad(self.Area) && OnRoad(tavi) && _ahead > -_near && _ahead < WaitsFrom && (self.U - line) * (u - line) < 0f;
        }

        // The side it is on while Tavi is near, else the one it likes, and before a wind column the one from which the wind comes.
        private int SideFor(in RunnerState self, in RunnerState tavi)
        {
            return InAlley(self) ? AlleySide(self, tavi) : BesideTavi(tavi) ? SideOf(self, LineOf(tavi)) : _side;
        }

        // A wide road: 3 to 5 m beside its middle. Over the plaza before it as over every other.
        // Where it has just left a file it does not wait: others come out behind it.
        private RunnerInput RunAtSide(in RunnerState self, in RunnerState tavi, bool clears)
        {
            if (Road.IsPlaza(self.Area))
            {
                return OverPlaza(self, tavi);
            }

            float share = Math.Max(clears ? NeckShare : 0f, ShareAhead(tavi));
            float look = Math.Max(LaneFrom, 0.4f * _top);
            float then = Math.Min(self.M + look, _map.LengthOf(self.Area));
            _map.TryWidth(self.Area, self.M, out _, out float half);
            _map.TryWidth(self.Area, then, out _, out float next);
            next = next * 2f < CrewSight.NarrowRoad ? half : next;
            float beside = Math.Min(Math.Min(half, next) - RoadSide, LaneFrom + (LaneSpread * _part.Dice));
            float u = _map.CentreU(self.Area, then) + (SideFor(self, tavi) * beside);
            if (share > LeastPush)
            {
                State = BesideTavi(tavi) && _ahead < 0f ? CrewState.Pass : CrewState.Run;
                return Respect(self, tavi, self.U - u, look, share);
            }

            State = CrewState.WaitUp;
            RunnerInput still = Respect(self, tavi, 0f, 0f, 0f);
            return _speed < StandingSpeed && Length(still.MoveX, still.MoveZ) < LeastPush ? Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z)) : still;
        }

        // The side on which nobody stands in his way there: not the one from which the last bend brings Tavi.
        private float FreeSide(AreaId area)
        {
            float end = BeatRoad.EndOf(_map.Data(area));
            float from = _map.CentreU(area, end - CrewSight.StripAhead) - _map.CentreU(area, end);
            return Math.Abs(from) < 0.1f ? _side : -Math.Sign(from);
        }

        // The last road ends: everybody takes a place at its side, the last one that is free, and looks back.
        private RunnerInput StandAtEnd(in RunnerState self, in RunnerState tavi)
        {
            float side = FreeSide(self.Area) * EndU;
            float m = BeatRoad.EndOf(_map.Data(self.Area)) - EndLast;

            // Before a chase they stand on both sides, and he runs between them.
            bool both = BeatRoad.HasChase(_map.Data(self.Area));
            for (int i = 1; i < _crew.Count && !_plans.IsFree(_part.Id, _map.ToWorld(self.Area, m, _map.CentreU(self.Area, m) + side)); i++)
            {
                m -= !both || (i & 1) == 0 ? EndFile : 0f;
                side = both ? -side : side;
            }

            float u = _map.CentreU(self.Area, m) + side;
            _plans.Set(_part.Id, _map.ToWorld(self.Area, m, u));
            State = CrewState.WaitUp;
            bool there = Length(m - self.M, u - self.U) < 0.25f;
            RunnerInput input = there ? Respect(self, tavi, 0f, 0f, 0f) : RunTo(self, tavi, m, u);

            // Nobody but Tavi goes on from there.
            input.MoveZ = both ? Math.Min(input.MoveZ, StopSpeed(m - self.M) / _top) : input.MoveZ;
            input.MoveX = both && self.Velocity.Z > StopSpeed(m - self.M) ? 0f : input.MoveX;
            return there && _speed < StandingSpeed && Length(input.MoveX, input.MoveZ) < LeastPush ? Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z)) : input;
        }

        // Whether a place on the road of zones 4 to 9 is too near to an edge or to a wall. The last metres of a plaza are as wide as the
        // deck behind it.
        private bool OffLaterRoad(in RunnerState self, float x, float z)
        {
            AreaId area = _map.AreaAt(z);
            _map.ToRoad(area, x, z, out float m, out float u);
            _map.TryWidth(area, m, out float middle, out float half);
            if (Road.IsPlaza(area) && m > _map.Data(area).go.lineM - PastBank && _map.TryWidth(area + 1, 0f, out _, out float deck))
            {
                half = Math.Min(half, deck);
            }

            float beside = Math.Abs(u - middle);
            return half > 0f && beside > half - RoadSide + 0.05f && (area != self.Area || beside > Math.Abs(self.U - middle));
        }
    }
}
