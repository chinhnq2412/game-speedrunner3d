using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// Gust Alley, on top of the road of zones 4 to 9: in a pocket a co-player waits for the pause or leans into the wind and runs through,
    /// each by its own habit. In a column it keeps to the side from which the wind comes. LEVEL_DESIGN.md 4.4.
    /// </content>
    public sealed partial class CrewBrain
    {
        // Beside the middle of the road, metres: the line on the side from which the wind comes, the one beside Tavi on a deck without a railing,
        // the farthest one there when he comes nearer, and the farthest one between walls.
        private const float UpwindLine = 1.2f, DeckLine = 2.05f, EdgeLine = 2.25f, WallLine = 2.4f;

        // Room between its line and Tavi's strip on the half to which it changes, and the room with which it leaves the other one: it goes before he
        // has taken that half. The seconds that such a change takes, and the share of its speed to the side when it is in his way.
        private const float AlleyRoom = 0.2f, ChangesEarly = 0.1f, ChangesOver = 0.7f, LeavesAside = 0.95f;

        // Who lets an opening pass as seldom as this does not wait for one at all: it leans. Who lets one pass more often than the second number
        // always waits, unless it is one of those who weave. The others keep up with a Tavi who runs on less than so many metres behind them.
        private const float LeansBelow = 0.25f, WaitsAbove = 0.32f, StaysWithin = 8f;

        // Place of zone 4 in the lists of a character.
        private const int AlleyCard = 3;

        // The one who starts in front goes through the railed column at once when Tavi comes as near as this before the first pause.
        private const float FrontGoesAt = 9f;

        // From a pocket it goes on only while Tavi is no farther behind than this: the next place to wait for him is 18 m on, and he may have
        // to stay where he is for a whole gust.
        private const float AlleyWaitsFrom = 24f;

        // Waits so many metres before a column. It still starts so many seconds after the wind has died down, and at the end of a column it
        // may be in the next gust for a moment, because it leans there too.
        private const float StopsBefore = 0.4f, LateStart = 0.4f, GustAtEnd = 0.25f;

        // It decides again whether it goes when it has come to a stop, or has gone back so many metres from the column.
        private const float DecidesAgain = 4f;

        // So few metres inside a column it still turns back, with at least this share of the push of its legs.
        private const float TurnsWithin = 3f, BrakesAtLeast = 0.8f;

        // Metres before the end of a column that are its last steps there, and the room it then leaves to whoever stands behind the column.
        private const float LastSteps = 1.5f, CloseUp = 1.2f;

        // In zone 4 a pocket is short: it decides about the next open deck behind the column before it.
        private const float AlleyDecidesAt = 18f;

        // Its legs need a moment to lean, so it looks a little farther ahead than to its next thought. The wind on Tavi is the one of now.
        // Around a change of it his speed to the side tells nothing for so many seconds.
        private const float LeanTime = 0.04f, Now = 1f / 60f, TurnTime = 0.1f;

        // The mistake: how far into the column it should be when it begins, how far it has to be in and before the end, seconds of its speed
        // that it still runs on, and the longest lead over Tavi with which he sees it well.
        private const float SlipDepth = 3f, SlipFrom = 1f, SlipLeaves = 0.2f, MistakeTo = 24f;

        // Seconds of wind that take it from the far half over the edge, and seconds in which they take it across the whole deck.
        private const float SlipTime = 0.35f, SlipAcross = 0.8f;
        private const float WeaveAside = 0.75f, WeaveOn = 0.6f;

        private readonly WindData _wind;
        private readonly bool _waitsAlways;
        private DangerView _danger;

        // Index of the column for which it has set off.
        private int _setOff = -1;

        // The side on which it goes past a Tavi who stands, and the half to which it is just changing over. 0 for none.
        private int _passes;
        private int _toHalf;

        // Number of the column of its mistake, from 1; 0 without a card for this zone.
        private int _slipAt;

        // Stands before a column, has seen a pause, has let one pass, and makes its mistake.
        private bool _holds;
        private bool _sawPause;
        private bool _letPass;
        private bool _slips;

        /// <summary>Gets whether it has just stopped in a column to wave. The director shows the wave.</summary>
        internal bool Waves => _slips && _part.Slip == Slip.Wave;

        /// <summary>Gets whether it makes the mistake on its card now, as long as it has the deck under its feet.</summary>
        internal bool Slipping => _slips;

        /// <summary>
        /// Gets or sets whether another one makes its mistake now. Two at the same time are never to be seen, so this one leans on and has its
        /// card for the next columns. The director says so before every thought.
        /// </summary>
        internal bool AnotherSlips { get; set; }

        /// <summary>
        /// Gets or sets whether it may run beside Tavi in zone 4, on the half of the deck that he leaves free. The director allows it to one.
        /// </summary>
        internal bool MayBeBeside { get; set; }

        /// <summary>
        /// Forgets the alley or the presses of the last run or zone, and who was near Tavi then. The director tells that anew in every step on the
        /// road of zones 4 to 9, and nobody waits less for its mistake because it has waited on the hill.
        /// </summary>
        internal void ResetWind()
        {
            MayBeNear = true;
            IsOneTooMany = false;
            MayBeBeside = false;
            _cardWait = 0f;
            _setOff = -1;
            _passes = 0;
            _slipAt = 0;
            _toHalf = 0;
            _holds = false;
            _sawPause = false;
            _letPass = false;
            _slips = false;
            _hallU = float.NaN;
            _setsOff = -1;
            _stays = 0f;
            _half = 0;
        }

        private bool InAlley(in RunnerState runner)
        {
            return _wind != null && runner.Area == AreaId.Zone4;
        }

        // Tavi as he really goes: the state has the speed of his legs only, and who leans into the wind goes straight on. Nobody leans in time to
        // the step. So what the wind of a moment ago or of the next moment explains is no change of his line either.
        private RunnerState InTheWind(in RunnerState tavi)
        {
            WindData road = WindAt(tavi);
            if (road == null)
            {
                return tavi;
            }

            WindPhase wind = _danger.Wind;
            float since = (wind.Blows ? road.gust - wind.EndsIn : road.calm + road.spin - wind.NextIn) / DangerClock.PaceOf(_danger);
            float way = tavi.Velocity.Z * TurnTime;
            float now = DriftAt(road, wind.Blows, tavi.M);
            float before = DriftAt(road, wind.Blows == since >= TurnTime, tavi.M - way);
            float soon = DriftAt(road, WindLean.BlowsIn(_danger, TurnTime), tavi.M + way);
            float least = tavi.Velocity.X + Math.Min(now, Math.Min(before, soon));
            float most = tavi.Velocity.X + Math.Max(now, Math.Max(before, soon));
            RunnerState goes = tavi;
            goes.Velocity = new V3(least > 0f ? least : Math.Min(0f, most), tavi.Velocity.Y, tavi.Velocity.Z);
            return goes;
        }

        private float DriftAt(WindData wind, bool blows, float m)
        {
            int column = blows ? WindClock.ColumnAt(wind, m) : -1;
            return column >= 0 ? -wind.push[column] * wind.speed * DangerClock.PaceOf(_danger) : 0f;
        }

        // The last thing before the stick: against the wind of the next moment, whatever it wants. Who makes a mistake forgets it.
        private RunnerInput Lean(in RunnerState self, in RunnerInput wish)
        {
            if (_slips || self.Mode == RunnerMode.Scripted || self.Mode == RunnerMode.KnockedOut || self.Mode == RunnerMode.Fallen)
            {
                return wish;
            }

            // Who sets off into a column will be in the wind before it has any speed.
            const float Soon = Thought + LeanTime;
            float speed = Math.Max(self.Velocity.Z, Math.Min(wish.MoveZ * _top, self.Velocity.Z + (KitDefaults.GroundAcceleration * Soon * 0.5f)));
            float drift = WindLean.Drift(WindAt(self), _danger, self.M, speed, Soon);
            return drift == 0f && !InAlley(self) ? wish : SideBeforeWay(self, WindLean.Against(wish, drift, _top));
        }

        // The motor turns the velocity straight towards the wished one. Who has to brake and to end a lean at once would slide on to the side
        // meanwhile. So the side comes first, and the way along the road gets what is left of the push of one thought.
        private RunnerInput SideBeforeWay(in RunnerState self, in RunnerInput go)
        {
            const float Push = KitDefaults.GroundAcceleration * Thought;
            float side = (go.MoveX * _top) - self.Velocity.X;
            if (Math.Abs(side) < StandingSpeed)
            {
                return go;
            }

            // Who has to go back must not run on forward meanwhile.
            float least = go.MoveZ < 0f && self.Velocity.Z > 0f ? BrakesAtLeast * Push : 0f;
            float left = Math.Max(least, (float)Math.Sqrt(Math.Max(0f, (Push * Push) - (side * side))));
            float ahead = Math.Max(self.Velocity.Z - left, Math.Min(self.Velocity.Z + left, go.MoveZ * _top)) / _top;
            float most = (float)Math.Sqrt(Math.Max(0f, 1f - (go.MoveX * go.MoveX)));
            RunnerInput input = go;
            input.MoveZ = Math.Max(-most, Math.Min(most, ahead));
            return input;
        }

        private RunnerInput ThinkAlley(in RunnerState self, in RunnerState tavi)
        {
            int column = WindClock.ColumnAt(_wind, self.M);
            _toHalf = NearHisWay(self, tavi) ? _toHalf : 0;
            ChooseColumn(self);
            if (Slips(self, tavi, column))
            {
                State = CrewState.Slip;
                return _part.Slip == Slip.Weave ? Push(-_wind.push[column] * WeaveAside, WeaveOn, 1f) : Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
            }

            ChoosePass(self, tavi);
            bool beside = (MayBeBeside && OnRoad(tavi) && InAlley(tavi) && _ahead > -_near) || ShowsMistake(self, tavi);
            if (_passes == 0 && !beside)
            {
                return ThinkLane(self, tavi, false);
            }

            State = _passes != 0 && _ahead < 0f ? CrewState.Pass : CrewState.Run;
            return RunLine(self, tavi, _files.At(self.Feet.Z, out _), _passes != 0 ? SharePast(self, tavi) : ShareAhead(tavi));
        }

        // Past a Tavi who stands: first over to the free half, where the camera still hides it behind him, and only then forward.
        private float SharePast(in RunnerState self, in RunnerState tavi)
        {
            bool behind = _ahead <= -_near && InsideStrip(self.U, LineOf(tavi), CrewSight.NarrowStripHalf);
            return behind ? Math.Min(1f, StopSpeed(-_ahead - _near) / _top) : 1f;
        }

        // ---- the wind

        // Whether it has to stay before the next column now. Between the railings nobody waits: the wind pins one to them and no more. Only the
        // one who starts in front stands there and goes with the first pause.
        private bool HoldsForWind(in RunnerState self, in RunnerState tavi, out float stop)
        {
            stop = 0f;
            _holds = false;
            int next = WindClock.ColumnAt(_wind, self.M) < 0 ? NextColumn(self.M) : -1;
            bool front = _part.Role == CrewRole.Front && _part.Zone == 4 && !(InAlley(tavi) && _ahead < FrontGoesAt);
            bool waits = next >= _wind.railed || (next == 1 && front);
            if (next < 0 || !waits)
            {
                return false;
            }

            float way = WindClock.StartOf(_wind, next) - self.M;
            if (next == _setOff && _speed >= StandingSpeed && way < DecidesAgain)
            {
                return false;
            }

            if (way > StopWay() + (_speed * Thought * 2f) + StopsBefore)
            {
                return false;
            }

            if (Goes(tavi, next, way))
            {
                _setOff = next;
                return false;
            }

            _setOff = -1;
            _holds = true;
            stop = self.Feet.Z + way - StopsBefore;
            return true;
        }

        private bool Goes(in RunnerState tavi, int column, float way)
        {
            // Seconds of its own, not of a calm danger.
            WindPhase wind = _danger.Wind;
            float pace = DangerClock.PaceOf(_danger);
            float next = wind.NextIn / pace;
            float missing = _top - _speed;
            float there = (way / _top) + (missing * missing / (2f * KitDefaults.GroundAcceleration * _top));
            if (!OnRoad(tavi) || tavi.Mode == RunnerMode.Scripted)
            {
                // The fans rest until he runs again.
                return !wind.Blows;
            }

            if (!HasPlaceBehind(tavi, column))
            {
                return false;
            }

            if (SlipsAt(column) && !MakesRoom && _ahead > CrewSight.ViewFrom && _cardWait < CardPatience)
            {
                // It waits for a Tavi who can see it, and for a gust that takes it off the deck. When he stands beside it, it goes first.
                _cardWait += Thought;
                float then = there + (SlipDepth / _top);
                return _ahead < MistakeTo && WindLean.BlowsIn(_danger, then) && WindLean.BlowsIn(_danger, then + SlipTime);
            }

            float since = ((_wind.calm + _wind.spin) / pace) - next;
            _letPass |= (_sawPause && wind.Blows) || _passes != 0;
            _sawPause |= !wind.Blows && since < LateStart;
            bool lets = _part.LetsOnePass && _part.Zone == 4 && !_letPass && !MakesRoom;
            if (!lets && (Leans(tavi) || MakesRoom) && column >= _wind.railed)
            {
                return true;
            }

            bool fits = next - there >= (_wind.length / _top) - GustAtEnd;
            bool starts = since >= _member.startsAfter && since <= _member.startsAfter + LateStart;
            return !lets && !wind.Blows && (fits || starts);
        }

        // Whether it runs through the gusts. Some do it always, and Bax and Enta never. The others do it to stay with a Tavi who runs through
        // beside them, or with a mistake before them: he would be gone before he sees it.
        private bool Leans(in RunnerState tavi)
        {
            bool stays = MayBeBeside && InAlley(tavi) && tavi.Velocity.Z > StandingSpeed && _ahead < StaysWithin;
            return _member.letOnePass < LeansBelow || (!_waitsAlways && (stays || _slipAt > 0));
        }

        // Seconds until the wind dies down again, after the next gust when it is calm now.
        private float TimeToNextPause
        {
            get
            {
                WindPhase wind = _danger.Wind;
                return (wind.Blows ? wind.EndsIn : wind.NextIn + _wind.gust) / DangerClock.PaceOf(_danger);
            }
        }

        // How many stand behind it in the same pocket.
        private int StandBehind(in RunnerState self)
        {
            int count = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                float behind = self.Feet.Z - _crew[i].State.Feet.Z;
                count += _crew[i].Drawn && i != _part.Id && behind > 0f && behind < _wind.every - _wind.length ? 1 : 0;
            }

            return count;
        }

        // The share of its speed with which it can still stop behind whoever is before it on its line. A fast one comes round a corner of the
        // usual look ahead too quickly: two would stand in one place at the wall of a pocket.
        private float ShareBehindMates(in RunnerState self, float space)
        {
            float share = 1f;
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                float gap = mate.Feet.Z - self.Feet.Z;
                if (_crew[i].Drawn && i != _part.Id && mate.Grounded && gap > 0.05f && Math.Abs(mate.U - self.U) < SideSpace)
                {
                    share = Math.Min(share, (Math.Max(0f, mate.Velocity.Z) + StopSpeed(gap - space)) / _top);
                }
            }

            return share;
        }

        // On the last steps out of a column it goes close up to whoever stands in the pocket: nobody stays out there behind him.
        private bool LeavesColumn(in RunnerState self)
        {
            int column = WindClock.ColumnAt(_wind, self.M);
            return column >= 0 && WindClock.StartOf(_wind, column) + _wind.length - self.M < LastSteps;
        }

        // Before him where enough others are: it makes room at once and waits for no pause, whoever it is.
        private bool MakesRoom => !MayBeNear && _ahead > 0f;

        // In a column behind Tavi, where it may not come any nearer: back into the pocket, when he stands or when it has only just run in.
        private bool TurnsBack(in RunnerState self, in RunnerState tavi)
        {
            int column = InAlley(self) && !MayBeNear ? WindClock.ColumnAt(_wind, self.M) : -1;
            return column >= 0 && (tavi.Velocity.Z < StandingSpeed || self.M < WindClock.StartOf(_wind, column) + TurnsWithin);
        }

        // Behind a Tavi who stands it stays in its pocket until there is a place for it in his, behind the column between them. Who has to stay far
        // away does so behind one who runs as well, or it would have to stop out on the deck.
        private bool HasPlaceBehind(in RunnerState tavi, int column)
        {
            float away = MayBeNear ? _near + HoldMargin : AwayFromHim + (AwayInAlley * _top);
            return _passes != 0 || _ahead > 0f || !InAlley(tavi) || (MayBeNear && tavi.Velocity.Z > StandingSpeed)
                || tavi.M - away > WindClock.StartOf(_wind, column) + _wind.length;
        }

        private int NextColumn(float m)
        {
            int column = 0;
            while (column < _wind.push.Length && WindClock.StartOf(_wind, column) <= m)
            {
                column++;
            }

            return column < _wind.push.Length ? column : -1;
        }

        // ---- its line

        // The side from which the wind comes in the column it is in, or in the next one: it changes over in the pocket.
        private int UpwindSide(in RunnerState self)
        {
            int column = WindClock.ColumnAt(_wind, self.M);
            column = column >= 0 ? column : NextColumn(self.M);
            return column >= 0 ? -_wind.push[column] : _side;
        }

        private float AlleyLine(in RunnerState self, in RunnerState tavi)
        {
            // Beside an open deck, and on the metres before one, it keeps a metre from the edge.
            int column = Math.Max(WindClock.ColumnAt(_wind, self.M), WindClock.ColumnAt(_wind, self.M + (LineTime * _speed) + LineAhead));
            bool open = column >= _wind.railed;
            if (_passes != 0)
            {
                return _passes * LineBeside(tavi, _passes, true);
            }

            // Who makes its mistake there runs on the wrong side of the wind.
            if (!NearHisWay(self, tavi))
            {
                return (ShowsMistake(self, tavi) ? -UpwindSide(self) : UpwindSide(self)) * UpwindLine;
            }

            // Tavi's strip is there: it runs as far beside it as it can. When he changes over it then has the time to do so as well.
            int side = FreeHalf(self, SideOf(self, HisLine(tavi)), tavi);
            return side * LineBeside(tavi, side, open);
        }

        // Metres beside the middle on one half. When he comes a little over the middle it goes a little nearer to the edge: against the wind the
        // way to the other half is longer than a gust.
        private static float LineBeside(in RunnerState tavi, int side, bool open)
        {
            float needs = (side * EdgeOf(tavi, side)) + CrewSight.NarrowStripHalf + (AlleyRoom * 0.5f);
            return open ? Math.Max(DeckLine, Math.Min(EdgeLine, needs)) : WallLine;
        }

        // Whether it has to leave Tavi his strip: a little sooner than he has it, and the sooner the faster he can catch it up. Behind him it counts
        // what it still slides on when he stops.
        private bool NearHisWay(in RunnerState self, in RunnerState tavi)
        {
            float gains = Math.Max(0f, Math.Max(_taviTop, _top) - Math.Max(0f, self.Velocity.Z)) * ChangesOver;
            float closing = Math.Max(0f, self.Velocity.Z - Math.Max(0f, tavi.Velocity.Z));
            float slides = (closing * closing / (2f * SideBraking)) + (closing * Thought);
            return OnRoad(tavi) && _ahead > -_near - slides && _ahead < CrewSight.StripAhead + LeadRoom + gains;
        }

        // The line for which he really goes: half of the way to the one that his speed to the side promises.
        private static float HisLine(in RunnerState tavi)
        {
            return 0.5f * (tavi.U + LineOf(tavi));
        }

        // Where his strip begins on one side: from where he is, or from where he will be when that is nearer.
        private static float EdgeOf(in RunnerState tavi, int side)
        {
            return side > 0 ? Math.Max(tavi.U, HisLine(tavi)) : Math.Min(tavi.U, HisLine(tavi));
        }

        // The half of the deck beside Tavi: the one it is on, until he leaves no room there and has more on the other one. In a pocket the open
        // deck behind it counts already, so that nobody has to change over out there.
        private int FreeHalf(in RunnerState self, int side, in RunnerState tavi)
        {
            int column = WindClock.ColumnAt(_wind, self.M);
            column = column >= 0 ? column : NextColumn(self.M);
            float most = column >= _wind.railed ? EdgeLine : WallLine;
            float line = HisLine(tavi);
            bool inside = InsideStrip(self.U, line, CrewSight.NarrowStripHalf);
            if (_toHalf != 0 && inside && most - (_toHalf * line) >= CrewSight.NarrowStripHalf)
            {
                // Halfway over it does not think about it again: that would only take longer.
                return _toHalf;
            }

            // The faster he comes over, the sooner it goes.
            float his = side * LineOf(tavi);
            bool changes = most - his < CrewSight.NarrowStripHalf + ChangesEarly && most + his >= CrewSight.NarrowStripHalf + AlleyRoom;
            changes = changes && !IsSoonerInThePause(self, side, (side * (self.U - line)) + CrewSight.NarrowStripHalf);
            _toHalf = changes ? -side : 0;
            return changes ? -side : side;
        }

        // Whether a gust that pins it to its half ends so soon, or it is out of the column so soon, that it is over there earlier when it waits.
        private bool IsSoonerInThePause(in RunnerState self, int side, float over)
        {
            WindPhase wind = _danger.Wind;
            int column = wind.Blows ? WindClock.ColumnAt(_wind, self.M) : -1;
            if (column < 0 || _wind.push[column] != side)
            {
                return false;
            }

            float pace = DangerClock.PaceOf(_danger);
            float legs = _top * LeavesAside;
            float against = legs - (_wind.speed * pace);
            float left = Math.Min(wind.EndsIn / pace, (WindClock.StartOf(_wind, column) + _wind.length - self.M) / Math.Max(StandingSpeed, _speed));
            return against <= 0f || over / against > left + (over / legs);
        }

        // Where it stands in a pocket.
        private int AlleySide(in RunnerState self, in RunnerState tavi)
        {
            return NearHisWay(self, tavi) ? FreeHalf(self, SideOf(self, HisLine(tavi)), tavi) : UpwindSide(self);
        }

        // ---- a Tavi who stands

        // Nobody stays behind somebody who has stopped for good: it goes past on the half of the deck that he leaves free, until it is well
        // ahead of him. When he runs on or comes back before that, it is behind him as before.
        private void ChoosePass(in RunnerState self, in RunnerState tavi)
        {
            if (_passes == 0 && InAlley(tavi) && MayBeNear && _ahead < 0f && _taviStands > RestsFrom)
            {
                _passes = tavi.U > 0.3f ? -1 : tavi.U < -0.3f ? 1 : self.U >= tavi.U ? 1 : -1;
            }

            bool runs = Math.Abs(tavi.Velocity.Z) > StandingSpeed;
            bool over = _ahead > CrewSight.StripAhead + LeadRoom || (runs && (_ahead < -_near || _ahead > 0f));
            _passes = over || _passes == 0 || !OnRoad(tavi) ? 0 : FreeHalf(self, _passes, tavi);
        }

        // ---- the mistake on its card

        // A mistake is there to be seen. It happens in the column on the card or, when Tavi was not there to see it, in one of the next.
        private void ChooseColumn(in RunnerState self)
        {
            bool card = _part.Zone == 4 && (_part.Slip == Slip.Wave || _part.Slip == Slip.Weave);
            _slipAt = card ? Math.Max(_slipAt, _part.SlipAt) : 0;
            while (_slipAt > 0 && _slipAt <= _wind.push.Length && self.M > WindClock.StartOf(_wind, _slipAt - 1) + _wind.length)
            {
                _slipAt++;
            }
        }

        private bool SlipsAt(int column)
        {
            return _slipAt > 0 && _slipAt == column + 1;
        }

        // Whether the column of its mistake is the next one and Tavi is behind it. It then stays before him instead of letting him through.
        private bool ShowsMistake(in RunnerState self, in RunnerState tavi)
        {
            int column = WindClock.ColumnAt(_wind, self.M);
            return OnRoad(tavi) && _ahead > 0f && _ahead < WaitsFrom && SlipsAt(column >= 0 ? column : NextColumn(self.M));
        }

        // In that column, as soon as a gust blows that lasts long enough, before Tavi's eyes and not across his way: from the half on the far
        // side of him, or so far ahead that he is not there yet. It does not come to itself again.
        private bool Slips(in RunnerState self, in RunnerState tavi, int column)
        {
            if (column < 0 || !SlipsAt(column) || !self.Grounded || _slips)
            {
                _slips &= column >= 0 && self.Grounded;
                return _slips;
            }

            int lee = _wind.push[column];
            float left = WindClock.StartOf(_wind, column) + _wind.length - self.M;
            bool seen = OnRoad(tavi) && _ahead > 0f && _ahead < MistakeTo && self.M > WindClock.StartOf(_wind, column) + SlipFrom && left > SlipFrom + (SlipLeaves * _top);
            bool free = (self.U - EdgeOf(tavi, lee)) * lee > CrewSight.NarrowStripHalf - AlleyRoom
                || _ahead > CrewSight.StripAhead + (Math.Max(0f, tavi.Velocity.Z) * SlipAcross);

            // From the other half the way to the edge is longer, and nobody may stay there in the calm.
            _map.TryWidth(self.Area, self.M, out _, out float half);
            float takes = Math.Max(SlipTime, (half - (self.U * lee)) / (_wind.speed * DangerClock.PaceOf(_danger)));
            _slips = seen && free && !AnotherSlips && WindLean.BlowsIn(_danger, Now) && WindLean.BlowsIn(_danger, takes);
            return _slips;
        }
    }
}
