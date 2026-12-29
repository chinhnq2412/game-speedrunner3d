using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// Zone 3: Tumble Hill. A co-player reads the next rows of tyres, takes a free lane when the row before has passed, and keeps out of
    /// Tavi's lane. It plays a few ways through in its head for about three seconds and takes the best one. AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        private const int Lanes = 5;
        private const int MostLooks = 34;
        private const float RowsAhead = 2.2f;
        private const float StopsSoon = 3.5f;
        private const float HillStarts = 15f;

        // On a hill without a shelter nobody comes in later, so whoever is before him there keeps before him for longer.
        private const float BeatStarts = 24f;
        private const float LegEnds = 4f;

        // It looks for a new way in every second thought, and at once when a row is past or when it stops or sets off.
        private const int FollowsFor = 1;
        private const float SameTyre = 0.5f;

        // What a second or a metre costs when it compares two ways. A tyre costs more than everything else together.
        private const float TyrePrice = 1000f;
        private const float WallPrice = 600f;
        private const float NearTyrePrice = 60f;
        private const float NearWallPrice = 0.4f;

        // To cross Tavi's strip in half a second is allowed. A row leaves two lanes of five free, so on the hill it takes longer now and
        // then. With a higher price they drop behind him instead, and he runs alone.
        private const float InWayPrice = 1f;
        private const float LongInWayPrice = 1.6f;
        private const int ShortCross = 5;
        private const float OthersLanePrice = 0.3f;
        private const float OntoPrice = 2f;
        private const float LaneChangePrice = 0.3f;
        private const float TaviLanePrice = 1f;
        private const float StayPrice = 0.3f;
        private const float PlacePrice = 0.5f;
        private const float HiddenPrice = 0.6f;

        // What it thinks of Tavi: how fast he changes a lane, how soon it reacts to that, and how far behind him his camera is.
        private const float HisSideSpeed = 5.5f;
        private const float SeesHimIn = 0.6f;
        private const float CameraBehind = 7f;

        // Room it wants around a tyre and beside a wall.
        private const float TyreAlong = 0.8f;
        private const float TyreSide = 0.5f;

        // A fast one gets farther between two thoughts, so it keeps more room: metres for each metre a second.
        private const float FastAlong = 0.08f;
        private const float FastSide = 0.05f;
        private const float WallTouch = 0.42f;
        private const float WallRoom = 0.65f;
        private const float InLane = 1.3f;
        private const float LaneShare = 0.75f;
        private const float BackShare = -0.6f;

        // The shelter: how deep it stands in it, how far outside it turns to a lane, and how far away Tavi has to be.
        private const float ShelterDepth = 1.2f;
        private const float ShelterOut = 1.1f;
        private const float TaviFromShelter = 8f;
        private const float LeavesIn = 1.4f;

        // Seconds it wants beside the shelter before a tyre comes: to look round, and to change the lane once more.
        private const float LooksRound = 0.5f;
        private const float OneMoreLane = 1f;

        // The mistakes: seconds before the tyre at which the late one and the early one set off, and how far the late one gets.
        private const float LateFor = 0.45f;
        private const float LateWay = 1.5f;
        private const float EarlyFor = 0.3f;

        // How far behind it Tavi may be when that tyre arrives, and for how many seconds it waits for such a moment.
        private const float SeenFrom = 4.5f;
        private const float SeenTo = 20f;
        private const float FarEnough = 12f;
        private const float CardPatience = 12f;
        private const float LastOfLeg = 12f;

        // Until the row before it has passed it runs, stands or steps back; after that it runs or stands.
        private static readonly float[] HillPaces = { 1f, 0f, BackShare };

        private readonly float[] _lines = new float[Lanes + 1];
        private readonly float[] _lanePrices = new float[Lanes + 1];
        private readonly float[] _hisLines = new float[3];
        private HillRows _rows;
        private readonly HillMate[] _mates = new HillMate[CrewRoster.Count];
        private int _mateCount;
        private float _hisTurn;
        private int _leg;
        private int _lane;

        // The way it follows, for how many more thoughts, whether it stands on it, and where the next row has to be if nothing has changed.
        private HillWay _way;
        private int _follows;
        private bool _wayStands;
        private float _wayRow;

        // For how many thoughts it has been in Tavi's strip: half a second is allowed.
        private int _inWay;
        private int _roof = -1;
        private float _cardWait;
        private bool _fails;
        private bool _leaves;
        private float _flat = 1f;

        /// <summary>Gets or sets whether it has to stay where it is, out of the picture, until there is room for one more body in it.</summary>
        internal bool StaysBack { get; set; }

        /// <summary>
        /// Tells whether Tavi will pass it in a moment, because it stops to look at the rows of the next leg while he runs on. Whoever
        /// counts the people around Tavi does not count on it any more.
        /// </summary>
        /// <param name="self">Itself.</param>
        /// <param name="tavi">Tavi.</param>
        /// <returns>True shortly before and during such a stop.</returns>
        internal bool FallsBehind(in RunnerState self, in RunnerState tavi)
        {
            HillBeat hill = HillAt(self);
            if (hill == null || HillAt(tavi) != hill || _read || _resting)
            {
                return false;
            }

            float[] reads = hill.Data.crew.readM;
            float pace = Math.Max(0f, tavi.Velocity.Z);
            float way = _leg < reads.Length ? reads[_leg] - self.M : float.MaxValue;
            float left = LookTime() - _pause;
            return way < pace * StopsSoon && left > 0f && self.Feet.Z - tavi.Feet.Z < left * pace;
        }

        private void ResetHill()
        {
            _leg = 0;
            _lane = 0;
            _follows = 0;
            _inWay = 0;
            _roof = -1;
            _cardWait = 0f;
            _fails = false;
            _leaves = false;
            StaysBack = false;
        }

        private void StartLeg()
        {
            _read = false;
            _waited = false;
            _pause = 0f;
            _wait = 0f;
        }

        private RunnerInput ThinkHill(in RunnerState self, in RunnerState tavi, in DangerView danger)
        {
            _hill = HillAt(self);
            _rows = _hill.Rows;
            AreaData hill = _hill.Data;
            _rows.Read(danger);
            _flat = (float)Math.Cos(hill.ramp.degrees * Math.PI / 180.0);
            for (int i = 0; _roof < 0 && i < hill.shelters.Length; i++)
            {
                // It came in later and starts in there.
                bool inside = Math.Abs(self.M - hill.shelters[i].m) < hill.shelters[i].length && HillShelter.Covers(hill, self.M, self.U);
                _roof = inside ? i : _roof;
            }

            if (_roof >= 0 && TryRoof(self, tavi, hill, out RunnerInput input))
            {
                return input;
            }

            while (_leg < hill.crew.readM.Length && self.M > hill.crew.readM[_leg] + LegEnds)
            {
                _leg++;
                StartLeg();
            }

            if (self.M >= hill.ramp.to)
            {
                return ToTopArch(self, tavi, hill);
            }

            if (TryFail(self, tavi, hill, out input))
            {
                return input;
            }

            bool stands = StandsOnHill(self, tavi, hill);
            if (stands && State == CrewState.Read && MostCareful() && TryShelter(self, tavi, hill, out input))
            {
                return input;
            }

            return Climb(self, tavi, hill, stands);
        }

        // Over the crest to the arch. The plaza behind it is narrower than the hill.
        private RunnerInput ToTopArch(in RunnerState self, in RunnerState tavi, AreaData hill)
        {
            State = CrewState.Run;
            float half = TopHalf(_hill);
            return Respect(self, tavi, self.U - Clamp(self.U, -half, half), Math.Max(1f, hill.length - self.M), 1f);
        }

        // It stands before the next leg: for its look at the rows, to let Tavi come nearer, or because it has just come in.
        private bool StandsOnHill(in RunnerState self, in RunnerState tavi, AreaData hill)
        {
            if (_resting && RestsOnHill(tavi))
            {
                State = CrewState.WaitUp;
                return true;
            }

            if (StaysBack)
            {
                State = CrewState.Yield;
                return true;
            }

            if (WaitsForCard(self, hill))
            {
                State = CrewState.WaitUp;
                return true;
            }

            State = CrewState.Run;
            if (_read || _leg >= hill.crew.readM.Length || self.M + (_speed * Thought) + StopWay() < hill.crew.readM[_leg])
            {
                return false;
            }

            if (WaitsUp(tavi))
            {
                _wait += Thought;
                _waited = _wait >= LongestWait;
                State = CrewState.WaitUp;
                return true;
            }

            float whole = LookTime();
            _pause += Thought;
            _read = _pause >= whole;
            State = _read ? CrewState.Run : CrewState.Read;
            return !_read;
        }

        // Who came in later waits for Tavi. He sees less far uphill than on the flat, because the camera looks down as it does everywhere:
        // from 20 m on a body stands above the upper edge of the picture. So it lets him come nearer here.
        private bool RestsOnHill(in RunnerState tavi)
        {
            _wait += Thought;
            _resting = (!OnRoad(tavi) || _ahead > (_hill.GoesOn ? BeatStarts : HillStarts) + Notice(tavi)) && _wait < LaterPatience;
            _wait = _resting ? _wait : 0f;
            return _resting;
        }

        // Its look at the rows before a leg. Behind Tavi it sees by him which lanes are free, as it does at the gaps of zone 1, and on a
        // sharp day it looks while it runs. Who is about to read a row wrong hardly looks at all. Before him it takes its time, however
        // near he is: AI_CO_PLAYERS.md section 14 allows no other pace because of him.
        private float LookTime()
        {
            bool careless = _part.Zone == 3 && _part.Slip != Slip.None && _leg < _part.SlipAt;
            float hurry = careless || _ahead < CrewSight.ViewFrom ? HurriedShare : 1f;
            float whole = _member.pause[2] * Form.pause * hurry;
            return whole < Glance && _ahead > 0f ? 0f : whole;
        }

        // ---- the way up

        // Two lanes, one for the row that comes next and one for the row behind it, each run or walked to in its own way.
        private RunnerInput Climb(in RunnerState self, in RunnerState tavi, AreaData hill, bool stands)
        {
            GuessTavi(tavi, hill);
            bool before = OnRoad(tavi) && _ahead > -_near && _ahead < CrewSight.StripAhead;
            _inWay = before && Math.Abs(self.U - _hisLines[0]) < CrewSight.StripHalf ? _inWay + 1 : 0;
            for (int lane = 1; lane <= Lanes; lane++)
            {
                _lines[lane] = LineIn(self, tavi, hill, lane);
            }

            int first = _rows.Next(self.M, 0);
            float row = first < 0 ? float.MaxValue : _rows.PlaceOf(first, 0f);
            bool same = stands == _wayStands && (first < 0 ? _wayRow == float.MaxValue : Math.Abs(row - _wayRow) < SameTyre);
            _follows = same ? _follows - 1 : 0;
            if (_follows <= 0)
            {
                _way = FindWay(self, tavi, hill, first, stands);
                _follows = FollowsFor + 1;
            }

            _wayStands = stands;
            _wayRow = first < 0 ? float.MaxValue : _rows.PlaceOf(first, Thought);
            _lane = _way.First;
            bool on = first >= 0 && Passed(first, Thought, self.M);
            float goal = _lines[on ? _way.Second : _way.First];
            float pace = on ? _way.PaceAfter : _way.Pace;
            HillStick(goal - self.U, pace, out float side, out float ahead);
            if (State == CrewState.Run && Math.Abs(goal - self.U) > InLane)
            {
                State = CrewState.Act;
            }

            if (stands && Math.Abs(goal - self.U) < PlaceSlack * 2f && _speed < StandingSpeed)
            {
                return Face(self, State == CrewState.WaitUp ? YawTo(self, tavi.Feet.X, tavi.Feet.Z) : 0f);
            }

            return new RunnerInput { MoveX = -side, MoveZ = ahead };
        }

        // Plays the ways through: a lane and a pace until the next row is past, then a lane and a pace again. Ways that begin alike are run
        // together up to there, because this is the dearest thought of the whole game.
        private HillWay FindWay(in RunnerState self, in RunnerState tavi, AreaData hill, int first, bool stands)
        {
            ReadMates(self);
            int here = _rows.LaneAt(self.U);
            int second = first >= 0 ? _rows.Next(self.M, 1) : -1;
            int looks = Math.Min(MostLooks, (int)Math.Ceiling(RowsAhead * hill.tyres.spacing / (_rows.Speed + (_top * hill.ramp.speedShare)) / Thought));

            // Out of the picture behind Tavi it may also run at his pace.
            float follow = _ahead <= -_near && OnRoad(tavi) ? Math.Max(0f, Math.Min(1f, tavi.Velocity.Z / (_top * hill.ramp.speedShare * _flat))) : 1f;
            float best = float.MaxValue;
            var chosen = new HillWay { First = here, Second = here };
            for (int one = 1; one <= Lanes; one++)
            {
                if (first >= 0 && one != here && _rows.Reaches(first, one, self.M))
                {
                    continue;
                }

                int cheapest = PriceLanes(self, tavi, here, one, first, second);
                for (int i = stands ? 1 : follow < 1f ? -1 : 0; i < (stands ? 2 : HillPaces.Length); i++)
                {
                    bool holds = stands || i < 0;
                    float pace = i < 0 ? follow : HillPaces[i];
                    var begin = new HillTrail
                    {
                        M = self.M, U = self.U, SpeedM = self.Velocity.Z / (OnRamp(hill, self.M) ? _flat : 1f), SpeedU = -self.Velocity.X, InWay = _inWay
                    };
                    Play(ref begin, self, tavi, hill, _lines[one], pace, first, looks, stands, best - _lanePrices[cheapest]);
                    if (!begin.Parts)
                    {
                        if (begin.Price + _lanePrices[cheapest] < best)
                        {
                            best = begin.Price + _lanePrices[cheapest];
                            chosen = new HillWay { First = one, Second = cheapest, Pace = pace, PaceAfter = holds ? pace : 1f };
                        }

                        continue;
                    }

                    for (int two = 1; two <= Lanes; two++)
                    {
                        for (int k = 0; k < (holds ? 1 : 2) && _lanePrices[two] < float.MaxValue; k++)
                        {
                            float after = holds ? pace : HillPaces[k];
                            HillTrail trail = begin;
                            Play(ref trail, self, tavi, hill, _lines[two], after, -1, looks, stands, best - _lanePrices[two]);
                            if (trail.Price + _lanePrices[two] < best)
                            {
                                best = trail.Price + _lanePrices[two];
                                chosen = new HillWay { First = one, Second = two, Pace = pace, PaceAfter = after };
                            }
                        }
                    }
                }
            }

            return chosen;
        }

        // What each lane costs after a first one; one that the row after next closes is out of reach. Gives the cheapest.
        private int PriceLanes(in RunnerState self, in RunnerState tavi, int here, int one, int first, int second)
        {
            int cheapest = one;
            for (int two = 1; two <= Lanes; two++)
            {
                bool open = two == one || (first >= 0 && (second < 0 || !_rows.Reaches(second, two, self.M)));
                _lanePrices[two] = open ? LanePrice3(tavi, here, one, two) : float.MaxValue;
            }

            for (int two = 1; two <= Lanes; two++)
            {
                cheapest = _lanePrices[two] < _lanePrices[cheapest] ? two : cheapest;
            }

            return cheapest;
        }

        // A free lane first, then not Tavi's lane, then the nearest one; for Altie the second nearest.
        private float LanePrice3(in RunnerState tavi, int here, int one, int two)
        {
            int changes = Math.Abs(one - here) + Math.Abs(two - one);
            float price = LaneChangePrice * (_member.otherLane && changes > 0 ? Math.Abs(changes - 2) : changes);
            price -= one == _lane ? StayPrice : 0f;
            if (OnRoad(tavi) && OnThisHill(tavi) && _ahead > -_near - CatchesUp && _ahead < CrewSight.ViewTo)
            {
                price += two == _rows.LaneAt(_hisLines[2]) ? TaviLanePrice : 0f;
            }

            return price;
        }

        // Where Tavi will run: he has to leave his lane too when a tyre comes down it, and he takes the nearest free one then.
        private void GuessTavi(in RunnerState tavi, AreaData hill)
        {
            _hisLines[0] = LineOf(tavi);
            _hisLines[1] = _hisLines[0];
            _hisLines[2] = _hisLines[0];
            _hisTurn = float.MaxValue;
            int row = _rows.Next(tavi.M, 0);
            bool runs = OnRoad(tavi) && Math.Abs(tavi.Velocity.X) + Math.Abs(tavi.Velocity.Z) > StandingSpeed;
            if (!runs || !OnThisHill(tavi) || row < 0)
            {
                return;
            }

            // A higher number of a lane lies farther to the right.
            float turns = Math.Abs(tavi.Velocity.X) > StandingSpeed ? tavi.Velocity.X : 0f;
            int lane = _rows.LaneAt(_hisLines[0]);
            int one = _rows.FreeLane(row, lane, tavi.M, turns);
            _hisLines[1] = one == lane ? _hisLines[0] : HillShelter.LaneU(hill, one);
            _hisTurn = Math.Max(0f, (_rows.PlaceOf(row, 0f) + _rows.Reach - tavi.M) / (_rows.Speed + Math.Max(0f, tavi.Velocity.Z)));
            int after = _rows.Next(tavi.M, 1);
            int two = after < 0 ? one : _rows.FreeLane(after, one, tavi.M, one == lane ? turns : one - lane);
            _hisLines[2] = two == one ? _hisLines[1] : HillShelter.LaneU(hill, two);
        }

        private float HisLine(float time)
        {
            float first = Towards(_hisLines[0], _hisLines[1], Math.Min(time, _hisTurn) * HisSideSpeed);
            return time <= _hisTurn ? first : Towards(first, _hisLines[2], (time - _hisTurn) * HisSideSpeed);
        }

        private static float Towards(float from, float to, float most)
        {
            return from + Math.Max(-most, Math.Min(most, to - from));
        }

        // Whether a shelter will stand between Tavi's camera and a place on the hill in so many seconds.
        private bool BehindRoof(in RunnerState tavi, AreaData hill, float m, float u, float time)
        {
            float his = HisLine(time);
            float eye = tavi.M + (Math.Max(0f, tavi.Velocity.Z) * time) - CameraBehind;
            for (int i = 0; i < hill.shelters.Length; i++)
            {
                ShelterData shelter = hill.shelters[i];
                if (m < shelter.m || eye > shelter.m - 1f)
                {
                    continue;
                }

                float middle = HillShelter.LaneU(hill, shelter.lane);
                float low = his + ((u - his) * (shelter.m - eye) / (m - eye)) - middle;
                float high = his + ((u - his) * (Math.Min(m, shelter.m + shelter.length) - eye) / (m - eye)) - middle;
                if (Math.Min(Math.Abs(low), Math.Abs(high)) < (hill.lanes.width * 0.5f) + WallRoom)
                {
                    return true;
                }
            }

            return false;
        }

        // The middle of a lane, or a step beside it when Tavi's strip reaches into the lane or somebody else runs there.
        private float LineIn(in RunnerState self, in RunnerState tavi, AreaData hill, int lane)
        {
            float middle = HillShelter.LaneU(hill, lane);
            float line = HisLine(SeesHimIn);
            bool beside = OnRoad(tavi) && _ahead > -_near - Approach && _ahead < CrewSight.StripAhead + Approach;
            float best = float.MaxValue;
            float chosen = middle;
            for (int i = -1; i <= 1; i++)
            {
                float u = middle + (i * InLane);
                float price = 0.1f * Math.Abs(i);
                price += beside ? 4f * Math.Max(0f, CrewSight.StripHalf + StripMargin - Math.Abs(u - line)) : 0f;
                for (int k = 0; k < _crew.Count; k++)
                {
                    RunnerState other = _crew[k].State;
                    if (_crew[k].Drawn && _crew[k].Id != _part.Id && OnThisHill(other) && Math.Abs(other.M - self.M) < NearFence + AlongSpace)
                    {
                        price += Math.Max(0f, RoomSide - Math.Abs(other.U - u)) + (Math.Abs(self.U - u) * 0.02f);
                    }
                }

                if (price < best)
                {
                    best = price;
                    chosen = u;
                }
            }

            return chosen;
        }

        private bool Passed(int row, float time, float m)
        {
            return _rows.PlaceOf(row, time) + _rows.Reach + (TyreAlong * 0.5f) < m;
        }

        // Runs a way on in its head with the legs of a runner, and adds up what it meets: until a row is past, when it is told one, or to the
        // end. It stops when the way cannot get better than the best; its price is out of reach then.
        private void Play(
            ref HillTrail trail, in RunnerState self, in RunnerState tavi, AreaData hill, float line, float pace, int row, int looks, bool stands, float best)
        {
            float edge = hill.width * 0.5f - RoadSide + 0.05f;
            float tyreAlong = Math.Max(TyreAlong, _top * FastAlong);
            float tyreSide = Math.Max(TyreSide, _top * FastSide);
            bool taviRuns = OnRoad(tavi);
            bool shows = stands && _resting && taviRuns && OnThisHill(tavi);
            trail.Parts = false;
            for (int i = trail.Looks + 1; i <= looks; i++)
            {
                float time = i * Thought;
                if (row >= 0 && Passed(row, time, trail.M))
                {
                    trail.Looks = i - 1;
                    trail.Parts = true;
                    return;
                }

                HillStick(line - trail.U, pace, out float side, out float ahead);
                Step(hill, side, ahead, ref trail.M, ref trail.U, ref trail.SpeedM, ref trail.SpeedU);
                float m = trail.M;
                float u = trail.U;
                if (m >= hill.ramp.to)
                {
                    // Over the crest it is safe, and the metre counts there as it does everywhere. If every way over it cost the same, it
                    // could brake on the last step, stop a hand's width below the crest and wait there for the next tyre of the launcher.
                    trail.Price -= stands ? 0f : m - self.M + (_top * (looks - i) * Thought);
                    return;
                }

                float near = _rows.Depth(m, u, time, tyreAlong, tyreSide);
                bool wall = near < 1f && (_rows.Walled(m, u, WallTouch, false) || Math.Abs(u) > edge + EdgeMargin);
                if (near >= 1f || wall)
                {
                    trail.Price += (wall ? WallPrice : TyrePrice) * (2f - ((float)i / looks));
                    return;
                }

                trail.Price += near * near * NearTyrePrice;
                trail.Price += _rows.Walled(m, u, WallRoom, false) || Math.Abs(u) > edge ? NearWallPrice : 0f;
                float before = _ahead + ((m - self.M) * _flat) - (tavi.Velocity.Z * time);
                bool inWay = taviRuns && before > -_near && before < CrewSight.StripAhead + 0.5f && Math.Abs(u - HisLine(time)) < CrewSight.StripHalf + 0.2f;
                trail.InWay = inWay ? trail.InWay + 1 : 0;
                trail.Price += trail.InWay > ShortCross ? LongInWayPrice : inWay ? InWayPrice : 0f;
                trail.Price += shows && BehindRoof(tavi, hill, m, u, time) ? HiddenPrice : 0f;
                trail.Price += OthersOnHill(m, u, time);
                float most = stands ? 0f : m - self.M + (_top * (looks - i) * Thought);
                if (trail.Price - most >= best)
                {
                    trail.Price = float.MaxValue;
                    return;
                }
            }

            trail.Price += stands ? PlacePrice * Math.Abs(trail.M - self.M) : self.M - trail.M;
        }

        // A tenth of a second of the motor on the hill: uphill it makes 85% of its speed.
        private void Step(AreaData hill, float side, float ahead, ref float m, ref float u, ref float speedM, ref float speedU)
        {
            float length = Length(side, ahead);
            float climb = length > 1e-4f ? ahead / length : 0f;
            bool ramp = OnRamp(hill, m);
            float share = !ramp ? 1f : climb > 0f ? 1f - ((1f - (hill.ramp.speedShare * _flat)) * climb) : 1f + ((1f - _flat) * climb);
            float gainM = (ahead * share * _top / (ramp ? _flat : 1f)) - speedM;
            float gainU = (side * share * _top) - speedU;
            float missing = Length(gainM, gainU);
            float most = KitDefaults.GroundAcceleration * Thought;
            float part = missing > most ? most / missing : 1f;
            m += (speedM + (gainM * part * 0.5f)) * Thought;
            u += (speedU + (gainU * part * 0.5f)) * Thought;
            speedM += gainM * part;
            speedU += gainU * part;
        }

        private static bool OnRamp(AreaData hill, float m)
        {
            return m > hill.ramp.from && m < hill.ramp.to;
        }

        // The stick towards a line so far to the left: the side comes first, and the way along the road gets the rest of the push.
        private void HillStick(float off, float pace, out float side, out float ahead)
        {
            const float Back = SideBraking * Thought;
            float way = Math.Abs(off);
            float most = _top * (pace > 0f ? LaneShare : 1f);
            float speed = Math.Min(most, Math.Min(way / (Thought * 1.5f), (float)Math.Sqrt((Back * Back) + (2f * SideBraking * way)) - Back));
            side = speed / _top * Math.Sign(off);
            float rest = (float)Math.Sqrt(Math.Max(0f, 1f - (side * side)));
            ahead = Math.Max(-rest, Math.Min(rest, pace));
        }

        // The others on the hill, read once for all the ways of a thought. Who is farther up goes first.
        private void ReadMates(in RunnerState self)
        {
            _mateCount = 0;
            for (int k = 0; k < _crew.Count; k++)
            {
                CrewView view = _crew[k];
                RunnerState other = view.State;
                if (view.Drawn && view.Id != _part.Id && OnThisHill(other) && other.Mode != RunnerMode.KnockedOut)
                {
                    bool goesFirst = other.M > self.M + 0.05f || (other.M >= self.M - 0.05f && view.Id < _part.Id);
                    _mates[_mateCount++] = new HillMate
                    {
                        M = other.M, U = other.U, SpeedM = other.Velocity.Z / _flat, SpeedU = -other.Velocity.X, Share = goesFirst ? 1f : GoesFirst
                    };
                }
            }
        }

        // The others where they will be: 2.5 m along the road or 1.5 m to the side.
        private float OthersOnHill(float m, float u, float time)
        {
            float price = 0f;
            for (int k = 0; k < _mateCount; k++)
            {
                float along = Math.Abs(_mates[k].M + (_mates[k].SpeedM * time) - m);
                if (along >= AlongSpace)
                {
                    continue;
                }

                float side = Math.Abs(_mates[k].U + (_mates[k].SpeedU * Math.Min(time, LooksAlong)) - u);
                if (side < SideSpace)
                {
                    price += OthersLanePrice * _mates[k].Share * (2f - (side / SideSpace));
                    price += along < BodySize && side < BodySize ? OntoPrice * _mates[k].Share : 0f;
                }
            }

            return price;
        }

        // ---- the shelter

        // The one who takes the longest look at the rows does it under a roof.
        private bool MostCareful()
        {
            return _part.Zone >= 3 && _longestLook;
        }

        // Tavi has the first right to a shelter, and nobody stands in one that lies in front of him.
        private bool RoofFree(in RunnerState tavi, ShelterData shelter, float u, float notice)
        {
            if (!OnRoad(tavi) || !OnThisHill(tavi))
            {
                return true;
            }

            float ahead = shelter.m + ShelterDepth - tavi.M;
            float seconds = notice * Math.Max(0f, tavi.Velocity.Z);
            bool before = ahead > 0f && ahead < CrewSight.StripAhead + 1.5f + seconds && InsideStrip(u, LineOf(tavi), CrewSight.StripHalf + StripMargin);
            return !before && (ahead > TaviFromShelter + seconds || ahead < -TaviFromShelter);
        }

        private bool TryShelter(in RunnerState self, in RunnerState tavi, AreaData hill, out RunnerInput input)
        {
            input = default;
            if (_leg >= hill.shelters.Length)
            {
                return false;
            }

            ShelterData shelter = hill.shelters[_leg];
            float u = HillShelter.LaneU(hill, shelter.lane);
            if (self.M > shelter.m - ShelterOut + 0.5f || !RoofFree(tavi, shelter, u, LeavesIn * 2f) || !WayInFree(self, hill, shelter, u))
            {
                return false;
            }

            _roof = _leg;
            _leaves = false;
            return TryRoof(self, tavi, hill, out input);
        }

        // On its way under the roof, in the shelter, or on its way out again.
        private bool TryRoof(in RunnerState self, in RunnerState tavi, AreaData hill, out RunnerInput input)
        {
            ShelterData shelter = hill.shelters[_roof];
            float u = HillShelter.LaneU(hill, shelter.lane);
            bool under = HillShelter.Covers(hill, self.M, self.U);
            input = default;
            if (!under && (_leaves || !RoofFree(tavi, shelter, u, LeavesIn) || !WayInFree(self, hill, shelter, u)))
            {
                bool clear = self.M < shelter.m - (ShelterOut * 0.6f);
                if (clear || !_leaves)
                {
                    // Out, or never in. The look at this leg is over when it has been under the roof.
                    _read |= _leaves;
                    _roof = -1;
                    return false;
                }
            }

            State = CrewState.Read;
            _pause += under ? Thought : 0f;
            if (under && !_leaves)
            {
                // Who came in later steps out at once and waits for Tavi where he sees it.
                bool over = _resting || (_pause >= LookTime() && !WaitsUp(tavi));
                _pause = over ? Math.Max(_pause, LookTime()) : _pause;
                _leaves = (over || !RoofFree(tavi, shelter, u, LeavesIn)) && WayOutFree(self, tavi, hill, shelter, u);
            }

            float goal = _leaves ? shelter.m - ShelterOut - 0.3f : shelter.m + ShelterDepth;
            float off = u - self.U;
            float way = goal - self.M;
            HillStick(off, 0f, out float side, out _);
            float ahead = Math.Max(-1f, Math.Min(1f, way / (_top * Thought * 1.5f)));
            ahead = !_leaves && Math.Abs(off) > InLane && self.M > shelter.m - ShelterOut ? 0f : ahead;
            State = _leaves ? CrewState.Act : State;
            input = !_leaves && Math.Abs(way) < 0.1f && Math.Abs(off) < 0.1f && _speed < StandingSpeed ? Face(self, 180f) : Push(-side, ahead, Length(side, ahead));
            return true;
        }

        // From here into the shelter without meeting a tyre or its wall.
        private bool WayInFree(in RunnerState self, AreaData hill, ShelterData shelter, float u)
        {
            float m = self.M;
            float at = self.U;
            float speedM = self.Velocity.Z / _flat;
            float speedU = -self.Velocity.X;
            for (int i = 1; i <= MostLooks; i++)
            {
                HillStick(u - at, 1f, out float side, out float ahead);
                ahead = Math.Abs(u - at) > InLane && m > shelter.m - ShelterOut ? 0f : ahead;
                Step(hill, side, ahead, ref m, ref at, ref speedM, ref speedU);

                // The shelter is open at its low end only. A quick one slides past that end, and beside it there is no way in: it would
                // push against the wall there until a tyre comes down the lane.
                bool past = m > shelter.m - WallTouch && Math.Abs(u - at) > (hill.lanes.width * 0.5f) - WallTouch;
                if (!past && HillShelter.Covers(hill, m, at))
                {
                    return true;
                }

                if (past || _rows.Depth(m, at, i * Thought, TyreAlong, TyreSide) > 0f)
                {
                    return false;
                }
            }

            return false;
        }

        // Down out of the shelter and into the lane beside it, with a moment to look round there. When the next row comes down that lane too,
        // it needs the time for one more lane as well: without that it stood below a row that left it no way.
        private bool WayOutFree(in RunnerState self, in RunnerState tavi, AreaData hill, ShelterData shelter, float u)
        {
            float tyreAlong = Math.Max(TyreAlong, _top * FastAlong);
            float tyreSide = Math.Max(TyreSide, _top * FastSide);
            int row = _rows.Next(shelter.m - ShelterOut, 0);
            for (int side = -1; side <= 1; side += 2)
            {
                float lane = u + (side * hill.lanes.width);
                float stays = row >= 0 && _rows.Reaches(row, _rows.LaneAt(lane), shelter.m) ? LooksRound + OneMoreLane : LooksRound;
                bool free = !(OnRoad(tavi) && _ahead > -_near && _ahead < CrewSight.StripAhead + 1.5f && InsideStrip(lane, LineOf(tavi), CrewSight.StripHalf + StripMargin));
                float m = self.M;
                float at = self.U;
                float speedM = 0f;
                float speedU = 0f;
                float there = 0f;
                for (int i = 1; free && i <= MostLooks && there < stays; i++)
                {
                    bool inside = m > shelter.m - ShelterOut;
                    HillStick(inside ? 0f : lane - at, inside ? -1f : 0f, out float across, out float ahead);
                    Step(hill, across, ahead, ref m, ref at, ref speedM, ref speedU);

                    // The tyres where they are a thought later: outside it chooses its way anew, and that can cost it one thought.
                    free = HillShelter.Covers(hill, m, at) || _rows.Depth(m, at, (i + 1) * Thought, tyreAlong, tyreSide) <= 0f;
                    there += Math.Abs(lane - at) < InLane ? Thought : 0f;
                }

                if (free && there >= stays)
                {
                    return true;
                }
            }

            return false;
        }

        // ---- the mistakes

        // It is on the leg of its card, from the place where it looks at the rows on. The rest of the way is left before the end of the leg.
        private bool HasCard(in RunnerState self, AreaData hill, out float left)
        {
            float[] reads = hill.crew.readM;
            bool card = _part.Zone == 3 && _part.Slip != Slip.None && _part.SlipAt > 0 && _part.SlipAt <= reads.Length;
            left = card ? (_part.SlipAt < reads.Length ? reads[_part.SlipAt] : hill.ramp.to) - self.M : 0f;
            return card && left > 0f && self.M + (_speed * Thought) + StopWay() >= reads[_part.SlipAt - 1];
        }

        // While Tavi is behind it, it waits at that place for the moment of its mistake.
        private bool WaitsForCard(in RunnerState self, AreaData hill)
        {
            bool there = HasCard(self, hill, out _) && _leg == _part.SlipAt - 1 && _ahead > SeenFrom && _cardWait < CardPatience;
            _cardWait += there ? Thought : 0f;
            return there;
        }

        // A mistake is there to be seen. It steps aside for the rows like everybody until one comes down its lane, or for the early one
        // down the lane beside it, that arrives while Tavi is right behind it in another lane. At the end of the leg it does not matter
        // any more who sees it.
        private bool FailsNow(in RunnerState self, in RunnerState tavi, AreaData hill, float way)
        {
            if (way < LastOfLeg)
            {
                return true;
            }

            int row = _rows.Next(self.M, 0);
            if (row < 0 || !OnThisHill(tavi))
            {
                return false;
            }

            int lane = _rows.LaneAt(self.U);
            bool own = _rows.Reaches(row, lane, self.M);
            bool beside = (lane > 1 && _rows.Reaches(row, lane - 1, self.M)) || (lane < Lanes && _rows.Reaches(row, lane + 1, self.M));
            float climbs = RunsOn(tavi) * _top * hill.ramp.speedShare;
            float due = (_rows.PlaceOf(row, 0f) - self.M - _rows.Reach) / (_rows.Speed + climbs);
            float left = _ahead + (((climbs * _flat) - Math.Max(0f, tavi.Velocity.Z)) * due);
            bool comes = due > LateFor && (_part.Slip == Slip.Early ? !own && beside : own) && !HillShelter.Covers(hill, self.M + (climbs * due), self.U);
            return comes && left > SeenFrom && left < SeenTo && Math.Abs(self.U - tavi.U) > CrewSight.StripHalf;
        }

        // It runs straight on without a look up the hill, as long as that does not take it out of Tavi's picture.
        private float RunsOn(in RunnerState tavi)
        {
            return _ahead > FarEnough || tavi.Velocity.Z < StandingSpeed ? 0f : 1f;
        }

        // The card of this leg. All three are honest: the input is wrong, and the tyre does the rest. The first one stays in its lane, the
        // late one sets off when the tyre is already there, and the early one steps into the row that is still passing.
        private bool TryFail(in RunnerState self, in RunnerState tavi, AreaData hill, out RunnerInput input)
        {
            input = default;
            if (!HasCard(self, hill, out float way) || !OnRoad(tavi) || (!_fails && !FailsNow(self, tavi, hill, way)))
            {
                return false;
            }

            _fails = true;
            State = CrewState.Slip;
            int lane = _rows.LaneAt(self.U);
            int row = _rows.Next(self.M, 0);
            float due = row >= 0 ? (_rows.PlaceOf(row, 0f) - self.M - _rows.Reach) / _rows.Speed : float.MaxValue;
            bool own = row >= 0 && _rows.Reaches(row, lane, self.M);
            int next = lane;
            if (_part.Slip == Slip.Early && !own && due < EarlyFor)
            {
                next = lane > 1 && _rows.Reaches(row, lane - 1, self.M) ? lane - 1 : lane < Lanes && _rows.Reaches(row, lane + 1, self.M) ? lane + 1 : lane;
            }

            if (_part.Slip == Slip.Late && own && due < LateFor)
            {
                int side = lane > (Lanes + 1) / 2 ? 1 : -1;
                input = Push(-side, 0f, Math.Min(1f, LateWay / (LateFor * _top)));
                return true;
            }

            HillStick(HillShelter.LaneU(hill, next) - self.U, next == lane && way > LastOfLeg ? RunsOn(tavi) : 0f, out float across, out float ahead);
            input = new RunnerInput { MoveX = -across, MoveZ = ahead };
            return true;
        }

        // Which lane and pace until the next row is past, and which after that.
        private struct HillWay
        {
            public int First, Second;
            public float Pace, PaceAfter;
        }

        // How far a way is played, and what it has cost so far.
        private struct HillTrail
        {
            public float M, U, SpeedM, SpeedU, Price;
            public int Looks, InWay;
            public bool Parts;
        }

        // Another co-player on the hill, metres and metres a second along the slope and to the left.
        private struct HillMate
        {
            public float M, U, SpeedM, SpeedU, Share;
        }
    }
}
