using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road with belts. The ground there gains or loses more than a runner's own speed, so a co-player does not look for the best next step but
    /// plays a second and a half of each way it could go: a line across the road, and how fast it runs on it. It takes the way that keeps it out
    /// of Tavi's strip, off the others and at its place before him. Over a roller it hops. LEVEL_DESIGN.md 4.6, AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        // The steps of a look ahead, and the most lines it compares.
        private const float BeltStep = 0.1f;
        private const int BeltSteps = 16, MostLines = 24, MostBlocks = 8;

        // So many steps before a change whoever follows the lamps goes over to the next belt, and nobody right behind a roller slows down any more.
        private const int SeesChange = 3, TurnsSoon = 2;

        // On a line it runs as fast as it can, or so that it keeps its place before Tavi, or it falls back behind him, or runs on the spot against
        // the belt.
        private const int RunsFull = 0, KeepsLead = 1, DropsBack = 2, KeepsSpot = 3, Paces = 4;

        // Falling back it is so many metres a second slower than he is, until it is so far behind the end of his strip.
        private const float FallsBy = 6f, EndsBehind = StripBack + 0.5f, FallsFrom = 8f;

        // Its place before him, in metres where both run at the same speed. On his belt it has to be out of his strip also while it hops and he is
        // carried on. The next one runs so much farther on, and each a little by its dice.
        private const float LeadOnBelts = 22.5f, LeadStep = 2.5f, LeadDice = 1.5f, LeadToChange = 4f, KeepsLeadBy = 1.2f, MostOff = 14f;

        // Metres that a belt takes from somebody slower than it on the way over to the next one, and for each metre to the side.
        private const float CrossesIn = 0.6f, CrossesFor = 0.5f;

        // The place of one who goes on without Tavi: farther than anybody gets in the time that it looks ahead.
        private const float FarOn = 80f;

        // With a Tavi who stands for so long it goes on without him, by its dice a little later.
        private const float BeltStays = 7.5f, BeltStaysLonger = 4.5f;

        // Lines nearer to each other than this are one, and those beside Tavi's strip count only so near to him.
        private const float SameLine = 0.1f, BesideFrom = 40f;

        // Lines beside the middle of a lane, how far they stay off a line between two belts, and beside Tavi's strip.
        private const float BesideLane = 1.15f, OffSeam = 0.3f, BesideStrip = CrewSight.StripHalf + 0.42f, RightBeside = CrewSight.StripHalf + 0.12f;

        // Beside the strip and before it there is a little room more, for what the look ahead does not know. A stay there that is longer than so many
        // seconds counts for so much more: somebody may go across his way, and nobody runs in it.
        private const float FarEnd = 3f, FarShare = 0.5f;
        private const float NoStrip = CrewSight.StripAhead + 1f;
        private const float StripSide = 0.25f, StripLong = 0.1f, StripBack = 2f, NextToStrip = 0.35f, StripBlur = 0.1f, ShortStay = 0.2f, LongStay = 4f;

        // What a second costs in his strip, in the strip he will have when he follows the lamps, near a mate and inside it, and for each metre off
        // its place; a change of its mind; a metre to the side; the side that it does not like; and a second on the belt that helps, for one who
        // tries another one first.
        private const float InHisStrip = 12f, InHisNext = 11f, NearMate = 5f, InMate = 12f, OffPlace = 0.15f;
        private const float NewMind = 0.12f, SidePrice = 0.02f, OtherSide = 0.04f, ShunsHelp = 6f, Rolled = 400f;

        // Seconds behind the look ahead that count as if nothing changed any more; and what the last digits of a price can be off.
        private const float GoesOnFor = 0.8f, Rounded = 0.001f;

        // Seconds before a change of the lamps from which on it asks the clock again; and what one step of a bad way costs, about.
        private const float SureFor = 0.001f, OneStep = 0.4f;

        // The hop: seconds of a short and of a long one, for how long the short one is over a roller, and how much earlier than half a hop it jumps at
        // the most, because it thinks ten times a second.
        private const float RollerHop = 0.48f, LongHop = 0.8f, ShortIsOver = 0.38f, JumpsEarly = 0.05f, JumpsFrom = 3f, LastStep = 1f / 60f;

        // From so many seconds before a roller to a little behind it, it goes aside with this share of its speed at the most.
        private const float StraightFrom = 0.35f, StraightSide = 0.5f, OverRoller = 0.15f;

        // The share of its speed straight on at which a quarter of it is left for the way to the side.
        private const float AlwaysAhead = 0.97f;

        // Where it stands before a roller, the share of its speed below which it rather stands there, and how near behind one nobody lets a belt
        // carry it back.
        private const float StandsBefore = 4f, HopsFrom = 0.55f, OffRoller = 0.35f, NearRoller = 4f, NearLip = 1.5f;

        // The mistake: from how many seconds before the roller on it knows that it jumps late, how near to it that is, and how far before Tavi it has
        // to be. Nearer it would roll at his feet.
        private const float KnowsLate = 0.42f, JumpsAt = 1.1f, JumpsTooLate = 0.75f, SeesRollFrom = 9f, SeesRollTo = 29f, LateBeside = 0.5f;

        // One who tries another belt first: seconds on it at the most, and the lead that it keeps.
        private const float TriesFor = 0.9f, TriesAbove = 17.5f;

        // How much each step of the look ahead counts, the later ones less; and what a metre off its place costs in all steps before each.
        private static readonly float[] Weights = WeightsOfSteps();
        private static readonly float[] WeightsTo = PlaceTo(Weights);

        private readonly BeltRoad[] _beltRoads;
        private readonly int[] _helps = new int[BeltSteps * MostBlocks];

        // For each block from where on a metre counts as one, and how many metres before it count for more; and the speeds of the belts.
        private readonly float[] _evenFrom = new float[MostBlocks], _slowTo = new float[MostBlocks + 1];
        private float _forward, _back;
        private readonly float[] _hisM = new float[BeltSteps * 2];
        private readonly float[] _hisU = new float[BeltSteps * 2];
        private readonly float[] _hisEven = new float[BeltSteps], _hisSpeed = new float[BeltSteps];
        private readonly float[] _mateM = new float[BeltSteps * CrewRoster.Count];
        private readonly float[] _mateU = new float[BeltSteps * CrewRoster.Count];
        private readonly float[] _ways = new float[MostLines];
        private int _nearMates;
        private int _lineCount;
        private int _beltBlock = -1;
        private float _tries;

        // Metres before Tavi at which it wants to be, and whether it goes on without him.
        private float _beltLead;
        private bool _goesOn;

        // How the metres to its place change at the best: behind it, too far on, and too far on in a rest.
        private const int Gains = 0, Loses = 1, InRest = 2, Kinds = 3;
        private readonly float[] _leastAt = new float[Kinds * BeltSteps], _leastSum = new float[Kinds * (BeltSteps + 1)], _leastAfter = new float[Kinds];
        private bool _turned;

        // The most metres in a step forward and back, and how much more that can be behind a roller, at the end of a block, and backwards; and how
        // near behind a roller a belt can carry it onto the lip.
        private float _fastest, _slowest, _rollerMore, _endMore, _losesMore, _lipTo;

        // Whether the lamps changed nothing on the way just priced, and whether the pace that is most like its own was the same.
        private bool _lampsSame, _pacesSame;

        // Where a look ahead begins, and where the other ways on a line part from those priced before.
        private readonly BeltWay[] _parted = new BeltWay[Paces * 2];
        private BeltWay _start;
        private int _partedOf;

        // For each way to run, to the right and to the left: the steps of it on which a line far off changes nothing, and how many there are.
        private readonly BeltWay[] _runs = new BeltWay[Paces * 4 * BeltSteps];
        private readonly int[] _runTo = new int[Paces * 4];

        // The way that it has chosen, and by how much a metre beside the belts counts for more.
        private float _beltLine = float.NaN;
        private int _beltPace;
        private float _slowBy;
        private float _inHisStrip;
        private bool _longHop;

        // Metres by which the road climbs in one: up a hill the ground comes sooner under a hop, so it holds the button there.
        private float _rise;

        /// <summary>Gives the belts of a zone, or null where it has none.</summary>
        private BeltRoad BeltsAt(AreaId area)
        {
            return Road.IsZone(area) && area <= Road.Zone(Road.ZoneCount) ? _beltRoads[Road.NumberOf(area)] : null;
        }

        // From a few metres before the first roller to the end of the last belt. Elsewhere in such a zone the road is like any other.
        private bool OnBelts(in RunnerState self)
        {
            BeltRoad road = BeltsAt(self.Area);
            return road != null && self.M > road.Belts.blocks[0].m - NearRoller - NearRoller && road.BlockFrom(self.M) >= 0;
        }

        private void ResetBelts()
        {
            _beltBlock = -1;
            _tries = 0f;
            _inHisStrip = 0f;
            _beltLine = float.NaN;
            _beltPace = RunsFull;
            _longHop = false;
        }

        /// <summary>It comes up out of a hatch: whatever it did when it was last seen, it runs.</summary>
        internal void ComesUp()
        {
            State = CrewState.Run;
        }

        // Whether it can stand still here: on a belt it would be carried into the roller, and right before one it would run into it.
        private static bool StopsOffBelts(in RunnerState self, BeltRoad road, float stop)
        {
            return BeltClock.BlockAt(road.Belts, self.M) < 0 && BeltClock.BlockAt(road.Belts, self.M + stop + OffRoller) < 0;
        }

        private RunnerInput ThinkBelts(in RunnerState self, in RunnerState tavi, BeltRoad road)
        {
            float zero = ZeroOf(self.Area, road.Belts.blocks[0].m);
            _rise = _map.RoadY(self.Feet.Z + 1f) - _map.RoadY(self.Feet.Z);
            int roller = road.RollerFrom(self.M);
            float left = roller < 0 ? float.MaxValue : road.RollerM(roller) - self.M;
            NoteBlock(self, road, roller);
            LookAhead(self, tavi, road, zero);
            _longHop &= !self.Grounded;
            if (roller >= 0 && roller == _slipAt - 1 && (_slips || JumpsLate(self, tavi, left)))
            {
                _slips = true;
                State = CrewState.Slip;
                return IntoRoller(self, left);
            }

            FindLines(self, tavi, road);
            ChooseWay(self, tavi, road);
            float side = Aside(self, _beltLine, _top * (BesideTavi(tavi) && InsideStrip(self.U, LineOf(tavi), CrewSight.StripHalf) ? OutOfHisWay : ToItsLine));
            int under = self.Grounded ? road.BlockUnder(self.M) : -1;
            float ride = RideAt(road, under, self.U, 0);
            int block = road.BlockFrom(self.M);
            float legs = LegsFor(_beltPace, road, self.M, self.U, under, ride, 0, PlaceOff(road, self.M, block, 0), self.Velocity.Z);
            legs = under < 0 && WaitsWithCard(self.Area, tavi, roller) ? 0f : legs;
            legs = !self.Grounded ? Math.Max(legs, self.Velocity.Z) : roller >= 0 ? StandsOrHops(legs, left, self.Velocity.Z) : legs;
            side = LessAside(side, road, block, under, self.M, ride, self.Velocity.Z);
            float forward = Math.Min(legs, (float)Math.Sqrt(Math.Max(0f, (_top * _top) - (side * side))));
            bool still = _speed < StandingSpeed && Length(side, forward) < LeastPush * _top;
            State = legs < StandingSpeed && under < 0 ? CrewState.WaitUp : BesideTavi(tavi) && _ahead < 0f ? CrewState.Pass : CrewState.Run;
            RunnerInput input = still ? Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z)) : Push(side, forward, Length(side, forward) / _top);
            float speed = self.Velocity.Z;
            if (self.Grounded && speed >= JumpsFrom && forward >= JumpsFrom && JumpsNow(speed, forward, left) && !JustLeftBelt(self, road))
            {
                input.JumpPressed = true;
                _longHop = NeedsLongHop(Math.Min(speed, forward), left);
            }

            input.JumpHeld = _longHop;
            return input;
        }

        // ---- what it knows about the block before it

        // The block of its mistake, or a later one when Tavi was not there to see it; and whether it tries another belt first.
        private void NoteBlock(in RunnerState self, BeltRoad road, int roller)
        {
            bool card = _part.Zone == Road.NumberOf(self.Area) && _part.Slip == Slip.Roller;
            _slipAt = card ? Math.Max(_slipAt, _part.SlipAt) : 0;
            if (_slipAt > 0 && (roller < 0 || roller >= _slipAt))
            {
                _slipAt = roller < 0 ? 0 : roller + 1;
                _slips = false;
            }

            int block = road.BlockFrom(self.M);
            if (block != _beltBlock)
            {
                // Before Tavi only as long as it stays out of his way with that, and never on the first belts.
                float lost = road.Belts.forward + road.Belts.back;
                bool tries = _member.otherLane && block > 0 && _slipAt != block + 1;
                _tries = !tries ? 0f : _ahead < 0f ? TriesFor : Math.Min(TriesFor, Math.Max(0f, _ahead - TriesAbove) / lost);
                _beltBlock = block;
            }

            _tries -= self.Grounded && road.BlockUnder(self.M) >= 0 ? Thought : 0f;
        }

        // Whether it jumps too late over the roller before it. Only while Tavi sees it, and never two at the same time.
        private bool JumpsLate(in RunnerState self, in RunnerState tavi, float left)
        {
            bool sees = OnRoad(tavi) && _ahead > SeesRollFrom && _ahead < SeesRollTo && Math.Abs(self.U - tavi.U) < _ahead * LateBeside;
            return sees && !AnotherSlips && self.Grounded && left <= Math.Max(JumpsFrom, self.Velocity.Z) * KnowsLate && AnotherIsWithHim(tavi);
        }

        // Whether he has company without it: a mistake does not leave him alone on the belts.
        private bool AnotherIsWithHim(in RunnerState tavi)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                float ahead = _crew[i].State.Feet.Z - tavi.Feet.Z;
                bool runs = _crew[i].Drawn && _crew[i].Id != _part.Id && (_crew[i].State.Mode == RunnerMode.Run || _crew[i].State.Mode == RunnerMode.Air);
                if (runs && ahead > 0f && ahead < SeesRollTo)
                {
                    return true;
                }
            }

            return false;
        }

        // Straight on, and a jump when it is at the roller already. It thinks ten times a second, so it hesitates a little to be there with the
        // next thought.
        private RunnerInput IntoRoller(in RunnerState self, float left)
        {
            bool now = self.Grounded && left <= JumpsAt && left > JumpsTooLate;
            float share = left > JumpsAt ? Math.Min(1f, (left - 1f) / (Thought * _top)) : 1f;
            RunnerInput input = Push(0f, 1f, Math.Max(HopsFrom, share));
            input.JumpPressed = now;
            return input;
        }

        // ---- the look ahead

        // Where the lamps lead, and where Tavi and the others will be: Tavi once on his line, and once on his way to the belt that helps him.
        private void LookAhead(in RunnerState self, in RunnerState tavi, BeltRoad road, float zero)
        {
            BeltData belts = road.Belts;
            int blocks = belts.blocks.Length;
            _slowBy = (_top + (belts.forward * _danger.Pace)) / _top;
            _forward = belts.forward * _danger.Pace;
            _back = belts.back * _danger.Pace;
            for (int block = 0; block < blocks; block++)
            {
                double asked = 0.0;
                BeltPhase phase = default;
                for (int i = 0; i < BeltSteps; i++)
                {
                    // Before Tavi stands on a belt nothing changes. And until shortly before a change the answer stays the same.
                    double time = _danger.BeltTime > 0.0 ? _danger.BeltTime + (i * BeltStep * _danger.Pace) : 0.0;
                    if (i == 0 || time - asked > phase.ChangesIn - SureFor)
                    {
                        phase = BeltClock.PhaseOf(belts, time, block);
                        asked = time;
                    }

                    _helps[(i * blocks) + block] = phase.Helps;
                }

                // Where a metre counts as one behind this roller, and how many of those before it count for more.
                float from = RestFrom(road, block);
                _evenFrom[block] = road.RollerM(block) + (RollerHop * 0.5f * _top);
                _slowTo[block + 1] = _slowTo[block] + (_evenFrom[block] - from);
            }

            float side = -tavi.Velocity.X;
            for (int way = 0; way < 2; way++)
            {
                float m = tavi.Feet.Z - zero;
                float u = tavi.U;
                for (int i = 0; i < BeltSteps; i++)
                {
                    int under = tavi.Grounded || i > 2 ? road.BlockUnder(m) : -1;
                    if (way == 0)
                    {
                        u += i < 3 ? side * BeltStep : 0f;
                    }
                    else
                    {
                        int block = Math.Max(0, under >= 0 ? under : road.BlockFrom(m));
                        int ahead = Math.Min(BeltSteps - 1, i + SeesChange);
                        float line = road.MiddleOf(block, _helps[(ahead * blocks) + block]);
                        line = Math.Max(line - BesideLane, Math.Min(line + BesideLane, u));
                        u += Math.Max(-1f, Math.Min(1f, (line - u) / (_taviTop * BeltStep))) * _taviTop * BeltStep * ToItsLine;
                    }

                    m += (tavi.Velocity.Z + RideAt(road, under, u, i)) * BeltStep;
                    _hisM[(way * BeltSteps) + i] = m;
                    _hisU[(way * BeltSteps) + i] = u;
                    if (way == 0)
                    {
                        _hisEven[i] = EvenM(road, m, road.BlockFrom(m));
                    }
                }
            }

            for (int i = 0; i < BeltSteps; i++)
            {
                int from = Math.Min(i, BeltSteps - 2);
                _hisSpeed[i] = (_hisEven[from + 1] - _hisEven[from]) / BeltStep;
            }

            _inHisStrip = OnRoad(tavi) && StripShare(self.M, self.U, 0) > NextToStrip ? _inHisStrip + Thought : 0f;
            _fastest = (Math.Max(_top, self.Velocity.Z) + _forward) * BeltStep;
            _slowest = (_back - Math.Min(0f, self.Velocity.Z)) * BeltStep;
            FindMates(self, road, zero);
        }

        // The others near it, on the line on which they are.
        private void FindMates(in RunnerState self, BeltRoad road, float zero)
        {
            const float Near = 40f;
            _nearMates = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                if (!_crew[i].Drawn || _crew[i].Id == _part.Id || (mate.Mode != RunnerMode.Run && mate.Mode != RunnerMode.Air) || Math.Abs(mate.Feet.Z - self.Feet.Z) > Near)
                {
                    continue;
                }

                float m = mate.Feet.Z - zero;
                float u = mate.U;
                bool meets = false;
                for (int step = 0; step < BeltSteps; step++)
                {
                    int under = mate.Grounded || step > 2 ? road.BlockUnder(m) : -1;
                    u -= step < 3 ? mate.Velocity.X * BeltStep : 0f;
                    m += (mate.Velocity.Z + RideAt(road, under, u, step)) * BeltStep;
                    _mateM[(_nearMates * BeltSteps) + step] = m;
                    _mateU[(_nearMates * BeltSteps) + step] = u;
                    float ahead = m - self.M;
                    meets |= ahead < (_fastest * (step + 1)) + RoomAlong + Rounded && ahead > -(_slowest * (step + 1)) - RoomAlong - Rounded;
                }

                // Whoever it cannot reach in this time, however it runs, is in no way of its ways.
                _nearMates += meets ? 1 : 0;
            }
        }

        // How fast a belt carries somebody after so many steps of the look ahead; 0 beside the belts.
        private float RideAt(BeltRoad road, int block, float u, int step)
        {
            if (block < 0)
            {
                return 0f;
            }

            return road.LaneAt(block, u) == _helps[(step * road.Belts.blocks.Length) + block] ? _forward : -_back;
        }

        // A place as if the belts carried a runner everywhere: where they do not, a metre counts for as much more as he is slower there. The way
        // between two runners who follow the lamps stays the same in these metres.
        private float EvenM(BeltRoad road, float m, int block)
        {
            int before = block < 0 ? road.Belts.blocks.Length : block;
            float to = block < 0 ? m : Least(m, _evenFrom[block]);
            float slow = Least(0f, m) + _slowTo[before] + Most(0f, to - RestFrom(road, before));
            return m + (slow * (_slowBy - 1f));
        }

        private static float[] WeightsOfSteps()
        {
            var weights = new float[BeltSteps];
            for (int i = 0; i < BeltSteps; i++)
            {
                weights[i] = BeltStep * (1f - (0.4f * i / BeltSteps));
            }

            return weights;
        }

        private static float[] PlaceTo(float[] weights)
        {
            var sums = new float[weights.Length + 1];
            for (int i = 0; i < weights.Length; i++)
            {
                sums[i + 1] = sums[i] + (weights[i] * OffPlace);
            }

            return sums;
        }

        // How far it is behind its place before Tavi; less than 0 when it is too far on.
        private float PlaceOff(BeltRoad road, float m, int block, int step)
        {
            return _beltLead + _hisEven[step] - EvenM(road, m, block);
        }

        // As in Math, but without the questions for what is no number: the look ahead asks thousands of times in a step.
        private static float Least(float one, float two)
        {
            return one < two ? one : two;
        }

        private static float Most(float one, float two)
        {
            return one > two ? one : two;
        }

        // ---- the ways it compares

        // In each lane its middle and a line to both sides of it, and the lines beside Tavi's strip.
        private void FindLines(in RunnerState self, in RunnerState tavi, BeltRoad road)
        {
            int block = Math.Max(0, road.BlockFrom(self.M));
            _map.TryWidth(self.Area, self.M, out _, out float half);
            float edge = Math.Min(half - RoadSide, WidestLane);
            _lineCount = 0;
            for (int lane = 1; lane <= road.LanesOf(block); lane++)
            {
                float middle = road.MiddleOf(block, lane);
                AddLine(road, block, middle, edge);
                AddLine(road, block, middle + BesideLane, edge);
                AddLine(road, block, middle - BesideLane, edge);
            }

            if (OnRoad(tavi) && Math.Abs(_ahead) < BesideFrom)
            {
                AddLine(road, block, LineOf(tavi) + BesideStrip, edge);
                AddLine(road, block, LineOf(tavi) - BesideStrip, edge);
                AddLine(road, block, LineOf(tavi) + RightBeside, edge);
                AddLine(road, block, LineOf(tavi) - RightBeside, edge);
            }

            // Its place is never farther off than this, on its way there: each metre nearer to it counts, however far away it is.
            float now = _hisEven[0] - EvenM(road, self.M, road.BlockFrom(self.M));
            int nearer = NearerToHim(tavi);
            bool stays = StaysOnBelts(self, nearer);
            _goesOn = !OnRoad(tavi) || (!stays && _taviStands > BeltStays + (BeltStaysLonger * _part.Dice));
            _beltLead = _goesOn ? FarOn - now : Math.Max(-MostOff - now, Math.Min(MostOff - now, LeadFor(self, tavi, road, nearer, stays)));
        }

        // A line on the seam between two belts goes to the nearer side of it.
        private void AddLine(BeltRoad road, int block, float u, float edge)
        {
            u = Math.Max(-edge, Math.Min(edge, u));
            int lane = road.LaneAt(block, u);
            float room = (Math.Abs(road.MiddleOf(block, 1) - road.MiddleOf(block, 2)) * 0.5f) - OffSeam;
            float middle = road.MiddleOf(block, lane);
            u = Math.Max(-edge, Math.Min(edge, Math.Max(middle - room, Math.Min(middle + room, u))));
            for (int i = 0; i < _lineCount; i++)
            {
                if (Math.Abs(_ways[i] - u) < SameLine)
                {
                    return;
                }
            }

            if (_lineCount < MostLines)
            {
                _ways[_lineCount++] = u;
            }
        }

        private int NearerToHim(in RunnerState tavi)
        {
            int nearer = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                float ahead = _crew[i].State.Feet.Z - tavi.Feet.Z;
                bool counts = _crew[i].Drawn && _crew[i].Id != _part.Id && ahead > CrewSight.StripAhead - LeadStep && _crew[i].State.Mode != RunnerMode.KnockedOut;
                nearer += counts && (ahead < _ahead || (ahead == _ahead && i < _part.Id)) ? 1 : 0;
            }

            return nearer;
        }

        // Its place before Tavi, behind those who are nearer to him.
        private float LeadFor(in RunnerState self, in RunnerState tavi, BeltRoad road, int nearer, bool stays)
        {
            // While it hops and he is on a belt he comes nearer by what the belt gives him. And while he waits it runs on the spot, on a belt that runs
            // back: when he comes it needs a moment to change to the other one.
            float slow = (road.Belts.slot * 0.5f) + (RollerHop * 0.5f * _top) + RestBefore(road, self.M);
            float waits = tavi.Velocity.Z < JumpsFrom && !stays ? LeadToChange : 0f;
            return LeadOnBelts + (slow * (_slowBy - 1f)) + waits + (nearer * LeadStep) + (LeadDice * _part.Dice);
        }

        // Metres of the rest before the next block, or before the one it is on.
        private static float RestBefore(BeltRoad road, float m)
        {
            int block = Math.Max(road.Belts.blocks[0].m > NearRoller + NearRoller ? 0 : 1, road.BlockFrom(m));
            return block < road.Belts.blocks.Length ? road.Belts.blocks[block].m - RestFrom(road, block) : 0f;
        }

        // Where the rest before a block begins. The road before the first one counts only as far as it looks at the belts from there.
        private static float RestFrom(BeltRoad road, int block)
        {
            return block == 0 ? Most(0f, road.Belts.blocks[0].m - NearRoller - NearRoller) : road.EndOf(block - 1);
        }

        private void ChooseWay(in RunnerState self, in RunnerState tavi, BeltRoad road)
        {
            float best = float.MaxValue;
            float bestLine = self.U;
            int bestPace = RunsFull;
            int twins = LampsMatter(self, road) ? 2 : 1;
            int last = 0;
            for (int line = 1; line < _lineCount; line++)
            {
                last = Math.Abs(_ways[line] - _beltLine) < Math.Abs(_ways[last] - _beltLine) ? line : last;
            }

            // The way that it is on comes first: it is mostly still the best one, and all the others are given up early.
            FindLeast(self, road);
            _start = new BeltWay
            {
                M = self.M, U = self.U, Side = -self.Velocity.X, Legs = self.Velocity.Z, Air = self.Grounded ? 0f : AirLeft(self), Up = !self.Grounded,
                Block = road.BlockFrom(self.M), Roller = road.RollerFrom(self.M), Stays = _inHisStrip, LampsSame = true, PacesSame = true
            };
            Array.Clear(_runTo, 0, _runTo.Length);
            for (int i = 0; i < _lineCount; i++)
            {
                int line = (last + i) % _lineCount;
                int known = 0;
                _partedOf = 0;
                for (int way = 0; way < Paces * twins; way++)
                {
                    // Once it follows the lamps when they change or in the next block, and once it stays on the line whatever they say.
                    int pace = (_beltPace + (way / twins)) % Paces;
                    bool follows = twins > 1 && way % twins == 0;
                    if (!MayRun(pace, tavi) || (known & BitOf(pace, follows)) != 0)
                    {
                        continue;
                    }

                    float price = (Math.Abs(_ways[line] - self.U) * SidePrice) + (_ways[line] * _side < 0f ? OtherSide : 0f);
                    price += Math.Abs(_ways[line] - _beltLine) < OffSeam && pace == _beltPace ? 0f : NewMind;
                    if (price < best)
                    {
                        price += PriceOfWay(tavi, road, _ways[line], pace, follows, best - price);
                        known |= SameWays(pace, follows);
                    }

                    if (price < best)
                    {
                        best = price;
                        bestLine = _ways[line];
                        bestPace = pace;
                    }
                }
            }

            _beltLine = bestLine;
            _beltPace = bestPace;
        }

        private static int BitOf(int pace, bool follows)
        {
            return 1 << ((pace * 2) + (follows ? 1 : 0));
        }

        // The pace that is most like this one: whoever is far behind its place runs as fast as it can to keep it, and with a Tavi who stands, to
        // fall back is to run on the spot.
        private static int LikePace(int pace)
        {
            return pace ^ 1;
        }

        // The ways on the same line that are step for step the one just priced: they cost as much, and the first one of them is kept. Mostly the
        // lamps change nothing on it.
        private int SameWays(int pace, bool follows)
        {
            int same = BitOf(pace, follows);
            same |= _lampsSame ? BitOf(pace, !follows) : 0;
            if (_pacesSame)
            {
                same |= BitOf(LikePace(pace), follows) | (_lampsSame ? BitOf(LikePace(pace), !follows) : 0);
            }

            return same;
        }

        // How many steps of the run to one side it has played already for another line: as long as both lines are far off, it runs to them alike.
        private int SharedRun(int run, float line)
        {
            int steps = 0;
            for (; steps < _runTo[run]; steps++)
            {
                float turn = (line - (steps == 0 ? _start.U : _runs[(run * BeltSteps) + steps].U)) / (_top * ToItsLine * BeltStep * 1.5f);
                if (turn < 1f && turn > -1f)
                {
                    break;
                }
            }

            return steps;
        }

        // Another way on this line was the same up to here: it goes on from here when its turn comes.
        private void PartsHere(int pace, bool follows, in BeltWay here, bool pacesSame)
        {
            int place = (pace * 2) + (follows ? 1 : 0);
            _parted[place] = here;
            _parted[place].LampsSame = follows && here.LampsSame;
            _parted[place].PacesSame = pacesSame;
            _partedOf |= 1 << place;
        }

        // For the least that its place can still cost: how the metres that it is off change at the best, step by step, and their sum by weight.
        // Behind its place the fastest one on the belt that helps cannot make up more; too far on, the slowest one cannot fall back more, and in
        // a rest nobody falls back at all.
        private void FindLeast(in RunnerState self, BeltRoad road)
        {
            float turned = Math.Min(0f, self.Velocity.Z);
            _turned = turned < 0f;
            for (int kind = 0; kind < Kinds; kind++)
            {
                float rate = kind == Gains ? Math.Max(_top, self.Velocity.Z) * _slowBy : kind == Loses ? _back - (turned * _slowBy) : 0f;
                float sign = kind == Gains ? 1f : -1f;
                float sum = 0f;
                for (int i = 0; i < BeltSteps; i++)
                {
                    float changes = (sign * (_hisEven[i] - _hisEven[0])) - (rate * BeltStep * i);
                    _leastAt[(kind * BeltSteps) + i] = changes;
                    sum += Weights[i] * OffPlace * changes;
                    _leastSum[(kind * (BeltSteps + 1)) + i + 1] = sum;
                }

                _leastAfter[kind] = ((sign * _hisSpeed[BeltSteps - 1]) - (kind == InRest ? _back : rate)) * GoesOnFor;
            }

            // Right behind a roller and over the end of a block a belt carries it where a metre counts for more.
            float roller = Math.Max(0f, (RollerHop * 0.5f * _top) - BeltClock.Reach);
            _rollerMore = roller * (_slowBy - 1f);
            _endMore = _fastest * (_slowBy - 1f);
            _losesMore = (roller + _slowest) * (_slowBy - 1f);

            // With that speed a belt cannot carry it onto a lip any more before it stops.
            float carried = _back - turned;
            _lipTo = BeltClock.Reach + NearLip + (carried * carried / (2f * KitDefaults.GroundAcceleration)) + (carried * Thought) + Rounded;
        }

        // What its place costs at least from this step on, until the step in which it can be there at the earliest.
        private float LeastFrom(BeltRoad road, float m, int block, int step, float off)
        {
            bool rests = !_turned && (block < 0 || m < road.RollerM(block) + BeltClock.Reach - _slowest);
            int kind = off > 0f ? Gains : rests ? InRest : Loses;
            float far = Math.Abs(off);
            far -= kind == Loses && block >= 0 && m - (_slowest * (BeltSteps - step)) < _evenFrom[block] ? _losesMore : 0f;
            if (far <= 0f)
            {
                return 0f;
            }

            int last = BeltSteps - 1;
            int row = kind * BeltSteps;
            float from = far - _leastAt[row + step];
            float ends = from + _leastAt[row + last];
            float tail = OffPlace * GoesOnFor;
            if (ends <= 0f)
            {
                last = step + (int)(far * (last - step) / (far - ends));
                tail = 0f;
            }

            row = kind * (BeltSteps + 1);
            float least = (from * (WeightsTo[last + 1] - WeightsTo[step])) + _leastSum[row + last + 1] - _leastSum[row + step];
            least += tail * Most(0f, ends + _leastAfter[kind]);
            if (kind == Gains && block >= 0)
            {
                float next = m < _evenFrom[block] ? road.RollerM(block) + BeltClock.Reach : road.EndOf(block);
                least -= m + (_fastest * (last + 1 - step)) > next ? MoreInReach(road, m, block, step, last, tail) : 0f;
            }

            return least;
        }

        // What the places in its reach where a metre counts for more on a belt can save, each from the first step on in which it can be there.
        private float MoreInReach(BeltRoad road, float m, int block, int step, int last, float tail)
        {
            float more = 0f;
            for (; block < road.Belts.blocks.Length; block++)
            {
                int then = m < _evenFrom[block] ? step + (int)(Most(0f, road.RollerM(block) + BeltClock.Reach - m) / _fastest) : BeltSteps;
                more += then <= last ? _rollerMore * (WeightsTo[last + 1] - WeightsTo[then] + tail) : 0f;
                then = step + (int)((road.EndOf(block) - m) / _fastest);
                if (then > last)
                {
                    break;
                }

                more += _endMore * (WeightsTo[last + 1] - WeightsTo[then] + tail);
            }

            return more;
        }

        // On the spot it runs only for a Tavi who does not come, and it falls back only near him.
        private bool MayRun(int pace, in RunnerState tavi)
        {
            switch (pace)
            {
                case RunsFull:
                    return true;
                case KeepsLead:
                    return !_goesOn;
                case DropsBack:
                    return !_goesOn && OnRoad(tavi) && _ahead > -_near - FallsFrom && _ahead < FallsFrom;
                default:
                    return !_goesOn && tavi.Velocity.Z < JumpsFrom;
            }
        }

        // Whether it is on another belt than the one that helps, or the lamps of its block change in the time that it looks ahead, or it comes to
        // the next block by then. Otherwise to follow the lamps is to stay on its line.
        private bool LampsMatter(in RunnerState self, BeltRoad road)
        {
            int block = road.BlockFrom(self.M);
            if (block < 0)
            {
                return false;
            }

            bool same = self.M + ((_top + road.Belts.forward) * BeltStep * BeltSteps) < road.EndOf(block);
            return !same || road.LaneAt(block, self.U) != _helps[block] || _helps[((BeltSteps - 1) * road.Belts.blocks.Length) + block] != _helps[block];
        }

        // Runs one way in thought and adds up what it costs. It gives up as soon as it is dearer than the best one so far.
        private float PriceOfWay(in RunnerState tavi, BeltRoad road, float line, int pace, bool follows, float most)
        {
            int blocks = road.Belts.blocks.Length;
            int first = _start.Block;
            int place = (pace * 2) + (follows ? 1 : 0);
            bool parted = (_partedOf & (1 << place)) != 0;
            int run = (place * 2) + (line > _start.U ? 1 : 0);
            int shared = parted ? 0 : SharedRun(run, line);
            BeltWay from = parted ? _parted[place] : shared > 0 ? _runs[(run * BeltSteps) + shared] : _start;
            line = parted && from.Step > 0 ? from.Line : line;
            bool straight = !parted;
            float m = from.M;
            float u = from.U;
            float side = from.Side;
            float legs = from.Legs;
            float air = from.Air;
            bool up = from.Up;
            int roller = from.Roller;
            bool strip = OnRoad(tavi);
            float stays = from.Stays;
            float price = from.Price;
            int block = from.Block;
            int like = LikePace(pace);
            int asks = most < float.MaxValue * 0.5f ? from.Step : BeltSteps;
            _lampsSame = follows && from.LampsSame;
            _pacesSame = from.PacesSame && MayRun(like, tavi);
            for (int i = from.Step; i < BeltSteps && price < most; i++)
            {
                float off = PlaceOff(road, m, block, i);
                if (i >= asks)
                {
                    float room = most + Rounded - price - LeastFrom(road, m, block, i, off);
                    if (room < 0f)
                    {
                        return float.MaxValue;
                    }

                    // With much room it is not worth asking again in the next step.
                    asks = i + 1 + (room < OneStep * 2f ? 0 : room < OneStep * 4f ? 1 : 3);
                }

                int under = air > 0f || block < 0 || m < road.RollerM(block) + BeltClock.Reach ? -1 : block;
                float ride = RideAt(road, under, u, i);
                float wish = LegsFor(pace, road, m, u, under, ride, i, off, legs);
                bool parts = _pacesSame && LegsFor(like, road, m, u, under, ride, i, off, legs) != wish;
                int helps = follows && block >= 0 ? _helps[((i + SeesChange < BeltSteps ? i + SeesChange : BeltSteps - 1) * blocks) + block] : 0;
                bool leaves = follows && block >= 0 && (block != first || helps != _helps[block]);
                bool further = straight && i > _runTo[run];
                if (parts || further || (leaves && _lampsSame))
                {
                    var here = new BeltWay
                    {
                        Step = i, M = m, U = u, Line = line, Side = side, Legs = legs, Air = air, Up = up, Block = block, Roller = roller,
                        Stays = stays, Price = price, LampsSame = _lampsSame, PacesSame = _pacesSame
                    };
                    if (further)
                    {
                        _runs[(run * BeltSteps) + i] = here;
                        _runTo[run] = i;
                    }

                    if (parts)
                    {
                        PartsHere(like, follows, here, false);
                    }

                    if (parts && _lampsSame)
                    {
                        PartsHere(like, false, here, false);
                    }

                    _pacesSame &= !parts;
                    if (leaves && _lampsSame)
                    {
                        PartsHere(pace, false, here, _pacesSame);
                    }

                    if (leaves && _lampsSame && _pacesSame)
                    {
                        PartsHere(like, false, here, true);
                    }
                }

                if (leaves)
                {
                    _lampsSame = false;
                    float middle = road.MiddleOf(block, helps);
                    line = Most(middle - BesideLane, Least(middle + BesideLane, u));
                }

                wish = air > 0f ? Most(wish, legs) : roller >= 0 ? StandsOrHops(wish, road.RollerM(roller) - m, legs) : wish;
                float turn = (line - u) / (_top * ToItsLine * BeltStep * 1.5f);
                straight &= !leaves && (turn >= 1f || turn <= -1f);
                float across = LessAside(Most(-1f, Least(1f, turn)) * _top * ToItsLine, road, block, under, m, ride, legs);
                wish = Least(wish, (float)Math.Sqrt(Most(0f, (_top * _top) - (across * across))));
                float change = (air > 0f ? KitDefaults.AirAcceleration : KitDefaults.GroundAcceleration) * BeltStep;
                side += Most(-change, Least(change, across - side));
                legs += Most(-change, Least(change, wish - legs));
                m += (legs + ride) * BeltStep;
                u += side * BeltStep;
                air -= BeltStep;
                block = road.BlockFrom(m);
                if (up && air <= 0f)
                {
                    // It was in the air already as it began to think, and is down again: the roller below it is behind it, if it was not too short.
                    up = false;
                    bool over = roller >= 0 && m > road.RollerM(roller) + BeltClock.Reach;
                    roller = !over ? roller : roller + 1 < blocks ? roller + 1 : -1;
                }

                if (air <= 0f && roller >= 0)
                {
                    float before = road.RollerM(roller) - m;
                    if (before < BeltClock.Reach)
                    {
                        return price + Rolled;
                    }

                    bool hops = legs >= JumpsFrom && JumpsNow(legs, wish, before);
                    air = hops ? (NeedsLongHop(legs, before) ? LongHop : RollerHop) - (2f * _rise * legs / KitDefaults.Gravity) : air;
                    roller = hops ? (roller + 1 < road.Belts.blocks.Length ? roller + 1 : -1) : roller;
                }

                if (air <= 0f && block >= 0 && m > road.RollerM(block) && m < road.RollerM(block) + BeltClock.Reach + OffRoller)
                {
                    return price + Rolled;
                }

                float weight = Weights[i];
                price += weight * OffPlace * Math.Abs(off);
                price += _tries > 0f && ride > 0f && i * BeltStep < _tries ? ShunsHelp * BeltStep : 0f;
                float inside = strip && m - _hisM[i] < NoStrip ? StripShare(m, u, i) : 0f;
                stays = inside > NextToStrip ? stays + BeltStep : 0f;
                if (inside > 0f)
                {
                    price += weight * inside * InHisStrip * (stays > ShortStay ? LongStay : 1f);
                }

                if (strip && m - _hisM[BeltSteps + i] < NoStrip)
                {
                    price += weight * InHisNext * StripShare(m, u, BeltSteps + i);
                }

                if (_nearMates > 0)
                {
                    price += weight * MatesShare(m, u, i);
                }

                if (i == BeltSteps - 1)
                {
                    // Where it would be some time later if all went on like this: a belt that helps pays only after the look ahead.
                    float gains = (legs + ride) * (under < 0 ? _slowBy : 1f);
                    price += OffPlace * GoesOnFor * Math.Abs(off + ((_hisSpeed[i] - gains) * GoesOnFor));
                    price += under >= 0 && _top + ride < 0f && TooLateToCross(road, under, m, u, i) ? Rolled * 0.5f : 0f;
                }
            }

            return price;
        }

        // Whoever is slower than a belt that runs back cannot stay on it: whether the roller has it before it is over on the belt that helps.
        private bool TooLateToCross(BeltRoad road, int block, float m, float u, int step)
        {
            float half = Math.Abs(road.MiddleOf(block, 1) - road.MiddleOf(block, 2)) * 0.5f;
            float across = Math.Abs(u - road.MiddleOf(block, _helps[(step * road.Belts.blocks.Length) + block])) - half;
            return m - road.RollerM(block) - BeltClock.Reach < CrossesIn + (Math.Max(0f, across) * CrossesFor);
        }

        // 0 outside of his strip, a little right beside it, and more in its middle than at its side, so that the way out of it is worth something.
        private float StripShare(float m, float u, int step)
        {
            float ahead = m - _hisM[step];
            float beside = Math.Abs(u - _hisU[step]);
            if (ahead < -_near - StripBack || ahead > CrewSight.StripAhead + StripLong || beside > CrewSight.StripHalf + StripSide)
            {
                return 0f;
            }

            // The look ahead is some centimetres off by then.
            const float Half = CrewSight.StripHalf + StripBlur;
            bool inside = ahead > -_near - (StripBlur * 4f) && ahead < CrewSight.StripAhead && beside < Half;

            // At its far end a moment is no harm: whoever gives up the belt there never comes back before him.
            float far = ahead > CrewSight.StripAhead - FarEnd ? FarShare : 1f;
            return inside ? far * (1.6f - (0.6f * beside / Half)) : NextToStrip;
        }

        private float MatesShare(float m, float u, int step)
        {
            float price = 0f;
            for (int i = 0; i < _nearMates; i++)
            {
                float along = Math.Abs(_mateM[(i * BeltSteps) + step] - m);
                if (along >= RoomAlong)
                {
                    continue;
                }

                float beside = Math.Abs(_mateU[(i * BeltSteps) + step] - u);
                if (beside < RoomSide)
                {
                    price += NearMate * (1f - (along / RoomAlong)) * (1.2f - (beside / RoomSide));
                    price += along + beside < BodySize ? InMate : 0f;
                }
            }

            return price;
        }

        // ---- how fast it runs

        // The speed of its own legs, in metres a second, on ground that moves with it or against it.
        private float LegsFor(int pace, BeltRoad road, float m, float u, int under, float ride, int step, float off, float speed)
        {
            // Whatever Tavi does: right behind a roller, on a belt that runs back to it or will do so in a moment, nobody slows down. And whoever lets
            // the belt carry it back begins to run early enough to come to a stop before it.
            if (pace == RunsFull)
            {
                return _top;
            }

            if (under >= 0 && m < road.RollerM(under) + _lipTo)
            {
                float soon = Math.Min(ride, RideAt(road, under, u, Math.Min(BeltSteps - 1, step + TurnsSoon)));
                float carried = Math.Max(0f, -soon - speed);
                float stops = (carried * carried / (2f * KitDefaults.GroundAcceleration)) + (carried * Thought);
                if (soon < 0f && m < road.RollerM(under) + BeltClock.Reach + NearLip + stops)
                {
                    return _top;
                }
            }

            float legs = -ride;
            if (pace == KeepsLead)
            {
                legs += (_hisSpeed[step] + (off * KeepsLeadBy)) / (under < 0 ? _slowBy : 1f);
            }
            else if (pace == DropsBack)
            {
                int from = Math.Min(step, BeltSteps - 2);
                float over = m - (_hisM[step] - _near - EndsBehind);
                legs += ((_hisM[from + 1] - _hisM[from]) / BeltStep) - Math.Max(0f, Math.Min(FallsBy, over / BeltStep));
            }

            return Most(0f, Least(_top, legs));
        }

        // Before a roller: it hops over it with some speed, or it stands before it. In the air it does not brake, or it comes down on it.
        private float StandsOrHops(float legs, float left, float speed)
        {
            float hops = HopsFrom * _top;
            if (legs >= hops)
            {
                return legs;
            }

            float way = left - StandsBefore;
            return way >= (speed * speed / (2f * Braking)) + (Math.Max(0f, speed) * Thought * 0.5f) - 0.1f ? Math.Min(legs, StopSpeed(way)) : hops;
        }

        // Over a roller, and near behind it on a belt that runs back to it, the way forward comes before the way to the side.
        private float LessAside(float side, BeltRoad road, int block, int under, float m, float ride, float legs)
        {
            float most = _top;
            float left = block < 0 ? float.MaxValue : road.RollerM(block) - m;
            if (left < StraightFrom * _top && left > -BeltClock.Reach - OffRoller)
            {
                most = StraightSide * _top;
            }

            if (under >= 0 && ride < 0f && m < road.RollerM(under) + BeltClock.Reach + NearRoller)
            {
                // Whoever is slower than the belt goes over to the next one on the way that loses the fewest metres.
                float needs = Math.Min(Math.Min(1f - ride, _top * _top / (0.5f - ride)), _top * AlwaysAhead);
                most = Math.Min(most, (float)Math.Sqrt(Math.Max(0f, (_top * _top) - (needs * needs))));

                // Who can run faster than the belt but does not yet do so gets to that speed first: a step to the side would take from it.
                most = legs < -ride && _top * AlwaysAhead > 1f - ride ? 0f : most;
            }

            return Most(-most, Least(most, side));
        }

        // Half a hop before the roller, or when it would be too late with the next thought, because it runs faster and faster. Up a hill a hop from
        // nearly a stand would come down before the roller, so there it counts only what it gains in one thought.
        private bool JumpsNow(float speed, float wish, float left)
        {
            float gains = _rise > 0f ? Math.Min(wish, speed + (KitDefaults.GroundAcceleration * Thought)) : wish;
            float then = Math.Max(speed, gains);
            return left <= speed * ((RollerHop * 0.5f) + JumpsEarly) || left <= BeltClock.Reach + OverRoller + (then * (Thought + JumpsEarly));
        }

        // In a jump one keeps the speed that the ground gave him last. Where the rest is so short that the jump is due at the end of a belt which carries
        // back, the first step beside it is one too early.
        private bool JustLeftBelt(in RunnerState self, BeltRoad road)
        {
            int block = road.BlockUnder(self.M) < 0 ? road.BlockUnder(self.M - (self.Velocity.Z * LastStep)) : -1;
            return block >= 0 && RideAt(road, block, self.U, 0) < 0f;
        }

        // Whether a short hop with this speed comes down on the roller, or on its lip.
        private bool NeedsLongHop(float speed, float left)
        {
            return _rise > 0f || left + BeltClock.Reach + OverRoller > speed * ShortIsOver;
        }

        // Seconds until somebody in the air is down again.
        private float AirLeft(in RunnerState self)
        {
            float over = Math.Max(0f, self.Feet.Y - _map.RoadY(self.Feet.Z));
            float up = self.Velocity.Y - (_rise * self.Velocity.Z);
            return (up + (float)Math.Sqrt((up * up) + (2f * KitDefaults.Gravity * over))) / KitDefaults.Gravity;
        }

        // How far a way is played, what it has cost so far, and whether the lamps and the pace most like its own made no difference up to there.
        private struct BeltWay
        {
            public float M, U, Line, Side, Legs, Air, Stays, Price;
            public int Step, Block, Roller;
            public bool Up, LampsSame, PacesSame;
        }
    }
}
