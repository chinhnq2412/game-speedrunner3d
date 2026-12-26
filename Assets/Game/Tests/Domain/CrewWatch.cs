using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Watches the crew of a <see cref="GameLoop"/> at every fixed step and notes each broken rule. It works from the published
    /// state and its own sums, so a mistake in the director does not hide itself. UNITY_PLAN.md 5.5.
    /// </summary>
    public sealed class CrewWatch
    {
        private const int Bodies = CrewRoster.Count;
        private const float SpeedSlack = 0.001f;

        // Two roundings of a place this far from the origin, as metres a second.
        private const float Rounding = 1.5e-5f;
        private const float RowDepth = 3f;
        private const float Standing = 0.6f;
        private const int MostProblems = 40;

        // Two whose middles are nearer than this are drawn inside one another.
        private const float BodyWidth = 0.35f;
        private const float OverHead = 1.2f;

        // The yard rule: without a ring nobody goes on before this many seconds without Tavi in the box. AI_CO_PLAYERS.md section 8.
        private const float WaitsForTavi = 6f;
        private const float CrowdedSide = 1.5f;
        private const float CrowdedAlong = 2.5f;

        private readonly GameLoop _game;
        private readonly CrewEye _eye;
        private readonly V3[] _at = new V3[Bodies];
        private readonly int[] _level = new int[Bodies];
        private readonly double[] _sparks = new double[Bodies];
        private readonly CrewPlace[] _place = new CrewPlace[Bodies];
        private readonly bool[] _drawn = new bool[Bodies];
        private readonly bool[] _placed = new bool[Bodies];
        private readonly bool[] _behind = new bool[Bodies];
        private readonly bool[] _falling = new bool[Bodies];
        private readonly bool[] _returning = new bool[Bodies];
        private readonly int[] _sinceStep = new int[Bodies];
        private readonly int[] _ownStep = new int[Bodies];
        private readonly float[] _inside = new float[Bodies * Bodies];
        private readonly float[] _inStrip = new float[Bodies];
        private readonly float[] _stood = new float[Bodies];
        private readonly float[] _still = new float[Bodies];
        private readonly float[] _onRow = new float[Bodies];
        private readonly CrewPart[] _parts = new CrewPart[Bodies];
        private readonly HashSet<string> _seen = new HashSet<string>();
        private readonly bool[] _lockedIn = new bool[4];
        private readonly float[] _withoutTavi = new float[Bodies];
        private readonly bool[] _waitedOut = new bool[Bodies];
        private readonly int[] _boxOf = new int[Bodies];
        private bool _wasLocked;
        private float _nobody;
        private int _zone;
        private bool _opened;
        private MarkArea _ring;

        /// <summary>Starts to watch.</summary>
        /// <param name="game">The game. Its hall is open.</param>
        /// <param name="name">Name of the run in the notes.</param>
        public CrewWatch(GameLoop game, string name)
        {
            _game = game;
            _eye = new CrewEye(game.Course);
            Name = name;
            for (int id = 0; id < Bodies; id++)
            {
                int who = id;
                game.Crew.MotionOf(id).Stepped += () => OnStep(who);
                game.Crew.MotionOf(id).TookOff += () => OnTakeOff(who);
                AheadAtJump[id] = float.NaN;
                _sinceStep[id] = 1000;
            }

            Remember();
        }

        /// <summary>Gets the name of the run.</summary>
        public string Name { get; }

        /// <summary>Gets the broken rules: code, time, who, what.</summary>
        public List<string> Problems { get; } = new List<string>();

        /// <summary>Gets the number of broken rules by code.</summary>
        public Dictionary<string, int> Counts { get; } = new Dictionary<string, int>();

        /// <summary>Gets the seconds of Tavi in zone 1.</summary>
        public float ZoneTime { get; private set; }

        /// <summary>Gets the seconds with at least one in view.</summary>
        public float OneInView { get; private set; }

        /// <summary>Gets the seconds with at least two in view.</summary>
        public float TwoInView { get; private set; }

        /// <summary>Gets the longest time with nobody in view.</summary>
        public float LongestNobody { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip.</summary>
        public float LongestInStrip { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip while Tavi is in zone 1, where F5 looks.</summary>
        public float LongestInStripOfZone1 { get; private set; }

        /// <summary>
        /// Gets the longest stay of one co-player in Tavi's strip while Tavi is past fence B: boxes C and D and the second plaza.
        /// </summary>
        public float LongestInStripPastB { get; private set; }

        /// <summary>Gets the longest stay of one co-player in Tavi's strip up to fence B.</summary>
        public float LongestInStripToB { get; private set; }

        /// <summary>Gets the seconds in which two drawn bodies stood or ran inside one another, added up over all pairs.</summary>
        public float Inside { get; private set; }

        /// <summary>Gets the longest time in which one pair stayed inside one another.</summary>
        public float LongestInside { get; private set; }

        /// <summary>Gets where that was.</summary>
        public string InsideAt { get; private set; } = string.Empty;

        /// <summary>
        /// Gets the seconds in which two stood nearer than 2.5 m along and 1.5 m sideways, added up over all pairs. AI_CO_PLAYERS.md section 7.
        /// </summary>
        public float Crowded { get; private set; }

        /// <summary>Gets the part of <see cref="Crowded"/> that happened past fence B.</summary>
        public float CrowdedPastB { get; private set; }

        /// <summary>Gets the most co-players that moved in view at the same time in the first second after the gate.</summary>
        public int MovingAtGate { get; private set; }

        /// <summary>Gets the placements by reason.</summary>
        public int[] Placed { get; } = new int[5];

        /// <summary>Gets the falls of the crew into the powder.</summary>
        public int Falls { get; private set; }

        /// <summary>Gets the knock-outs of the crew.</summary>
        public int KnockOuts { get; private set; }

        /// <summary>Gets the longest stand of a drawn racer in each state, up to the plaza.</summary>
        public float[] LongestStand { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets the longest stand of a drawn racer in each state in zone 2, where everybody waits for a ring.</summary>
        public float[] LongestInYard { get; } = new float[Enum.GetValues(typeof(CrewState)).Length];

        /// <summary>Gets whether each co-player had to stay behind, not drawn, because seven others were in the world.</summary>
        public bool[] HeldBack { get; } = new bool[Bodies];

        /// <summary>Gets the first and the last metre at which somebody rests behind the last open fence.</summary>
        public float[] RestM { get; } = { float.MaxValue, float.MinValue };

        /// <summary>Gets the shortest distance of such a resting place from the mouth of that fence, along the fence.</summary>
        public float RestFromMouth { get; private set; } = float.MaxValue;

        /// <summary>Gets the most co-players drawn at once.</summary>
        public int MostDrawn { get; private set; }

        /// <summary>Gets the metres ahead of Tavi at which each co-player jumped over gap 1; NaN for those who did not in this run.</summary>
        public float[] AheadAtJump { get; } = new float[Bodies];

        /// <summary>Gets the gap at which each co-player fell first, 0 for none.</summary>
        public int[] FellAt { get; } = new int[Bodies];

        /// <summary>Gets the metres ahead of Tavi at which each co-player fell first.</summary>
        public float[] AheadAtFall { get; } = new float[Bodies];

        /// <summary>Gets whether that fall happened in view.</summary>
        public bool[] SeenAtFall { get; } = new bool[Bodies];

        /// <summary>Gets whether each co-player came back after its fall.</summary>
        public bool[] CameBack { get; } = new bool[Bodies];

        /// <summary>Gets the box in which each co-player was hit, 0 for none.</summary>
        public int[] HitIn { get; } = new int[Bodies];

        /// <summary>
        /// Gets for each co-player and each box, 0 for A, whether a ring locked on Tavi in that box when it was there itself, past the
        /// white line, and near enough to get into the ring before the landing: the moment in which a card of that box is played.
        /// </summary>
        public bool[,] SawLock { get; } = new bool[Bodies, 4];

        /// <summary>Gets the draws of zone 1 and of zone 2, as the brains got them.</summary>
        public CrewPart[][] Parts { get; } = { new CrewPart[Bodies], new CrewPart[Bodies] };

        /// <summary>Gets the farthest area and metre each co-player reached in this run.</summary>
        public float[] Farthest { get; } = new float[Bodies];

        /// <summary>Gets the starters of zone 1 and of zone 2.</summary>
        public List<int>[] Starters { get; } = { new List<int>(), new List<int>() };

        /// <summary>Gets the highest speed of a return out of the powder that was above the level speed; 0 for none.</summary>
        public float FastestReturn { get; private set; }

        /// <summary>Gets the nearest distance of a co-player without a card to the centre of a landing in boxes B, C and D.</summary>
        public float LandedNearest { get; private set; } = float.MaxValue;

        /// <summary>Gets the seconds since Tavi passed the gate; negative before.</summary>
        public float SinceGate { get; private set; } = -1f;

        /// <summary>Looks at the step that has just run.</summary>
        public void Check()
        {
            RunnerState tavi = _game.Tavi.State;
            Array.Clear(_placed, 0, Bodies);
            _opened = false;
            foreach (CrewPlacement placement in _game.Placements)
            {
                _opened |= placement.Reason == PlacementReason.HallOpening;
                CheckPlacement(tavi, placement);
            }

            NoteZone(tavi);
            int drawn = 0;
            int inHall = 0;
            int view = 0;
            int moving = 0;
            for (int id = 0; id < Bodies; id++)
            {
                CrewView crew = _game.Crew.Crew[id];
                CrewPlace place = _game.Crew.PlaceOf(id);
                CheckMove(id, crew, place);
                CheckLevel(id);
                CheckChange(id, crew, place);
                if (place == CrewPlace.Away)
                {
                    _inStrip[id] = 0f;
                    continue;
                }

                drawn += crew.Drawn ? 1 : 0;
                inHall += crew.Drawn && place == CrewPlace.Hall ? 1 : 0;
                bool seen = CrewSight.InView(tavi, _game.ViewYaw, crew.State) && crew.State.Feet.Y > -0.6f;
                view += seen ? 1 : 0;
                float speed = Flat(crew.State.Velocity);
                moving += seen && speed > Standing ? 1 : 0;
                CheckStrip(id, tavi, crew);
                CheckStand(id, crew, speed);
                CheckFall(id, crew.State);
                if (SinceGate >= 0f)
                {
                    Farthest[id] = Math.Max(Farthest[id], crew.State.Feet.Z);
                    bool road = place == CrewPlace.Road && (_game.Crew.Starters.Contains(id) || crew.State.Area != AreaId.Hall);
                    if (road && crew.State.Feet.Z < tavi.Feet.Z - 0.2f)
                    {
                        _behind[id] = true;
                    }
                }
            }

            CheckRoom();
            CheckRing();
            CheckYardRule(tavi);
            MostDrawn = Math.Max(MostDrawn, drawn);

            // Seven on the road. Those who stay in the hall leave the picture in the first second behind the gate.
            int most = SinceGate < 0f ? 8 : 7;
            if (drawn - (SinceGate <= 1f ? inHall : 0) > most)
            {
                Note("drawn", -1, drawn + " drawn");
            }

            if (_game.Rules.Phase == RunPhase.Zone || _game.Rules.Phase == RunPhase.PowderReturn)
            {
                CountView(tavi, view);
            }

            if (SinceGate >= 0f && SinceGate <= 1f)
            {
                MovingAtGate = Math.Max(MovingAtGate, moving);
            }

            Remember();
        }

        private void NoteZone(in RunnerState tavi)
        {
            RunEvents events = _game.Rules.Events;
            if ((events & RunEvents.RunStarted) != 0)
            {
                SinceGate = 0f;
                _zone = 1;
                Starters[0].AddRange(_game.Crew.Starters);
                Array.Clear(_behind, 0, Bodies);
                CheckOut(1);
            }
            else if (SinceGate >= 0f)
            {
                SinceGate += GameLoop.Step;
            }

            if (_zone == 1 && _game.Crew.Starters.Count > 0 && _game.Crew.BrainOf(_game.Crew.Starters[0]).Part.Zone == 2)
            {
                _zone = 2;
                Starters[1].AddRange(_game.Crew.Starters);
                Array.Clear(_behind, 0, Bodies);
                CheckOut(2);
            }

            if (_zone > 0)
            {
                for (int id = 0; id < Bodies; id++)
                {
                    CrewPart part = _game.Crew.BrainOf(id).Part;
                    if (part.Zone == _zone && (part.Slip != Slip.None || Parts[_zone - 1][id].Zone == 0))
                    {
                        Parts[_zone - 1][id] = part;
                    }
                }
            }
        }

        private void CheckOut(int zone)
        {
            int count = 0;
            for (int id = 0; id < Bodies; id++)
            {
                count += _game.Crew.IsKnockedOut(id) || _game.Crew.ChoiceOf(id) == PlazaChoice.Bank ? 1 : 0;
            }

            if (count > 3)
            {
                Note("out", -1, count + " out at the start of zone " + zone);
            }
        }

        private void CheckPlacement(in RunnerState tavi, in CrewPlacement placement)
        {
            Placed[(int)placement.Reason]++;
            _placed[placement.Id] = true;
            if (placement.Reason == PlacementReason.PowderReturn || placement.Reason == PlacementReason.HallOpening)
            {
                return;
            }

            if (placement.TaviSeesIt || _eye.Sees(_game.Camera, placement.At, _game.Crew.Roster[placement.Id].height))
            {
                Note("placed-in-view", placement.Id, placement.Reason + " at " + Text(placement.At) + (placement.TaviSeesIt ? " by its own word" : string.Empty) + ", Tavi " + Where(tavi));
            }

            if (SinceGate >= 0f && _behind[placement.Id] && placement.At.Z > tavi.Feet.Z)
            {
                Note("passed-ahead", placement.Id, placement.Reason + " at " + Text(placement.At));
            }
        }

        // Nobody comes into the picture from nowhere and nobody goes out of it into nothing. A cut to the hall is no such change.
        private void CheckChange(int id, in CrewView crew, CrewPlace place)
        {
            bool now = place != CrewPlace.Away && crew.Drawn;
            if (now == _drawn[id] || _opened)
            {
                return;
            }

            V3 at = now ? crew.State.Feet : _at[id];
            if (_eye.Sees(_game.Camera, at, _game.Crew.Roster[id].height))
            {
                Note(now ? "pop" : "vanish", id, (now ? "comes into the picture at " : "goes out of the picture at ") + Text(at) + ", Tavi " + Where(_game.Tavi.State));
            }
        }

        private void CheckMove(int id, in CrewView crew, CrewPlace place)
        {
            if (place == CrewPlace.Away || _place[id] == CrewPlace.Away || _placed[id])
            {
                return;
            }

            float dx = crew.State.Feet.X - _at[id].X;
            float dz = crew.State.Feet.Z - _at[id].Z;
            float most = SpeedLadder.TopSpeed(Math.Max(_level[id], _game.Crew.LevelOf(id)));
            float speed = (float)Math.Sqrt(dx * dx + dz * dz) / GameLoop.Step;
            if (speed > most + SpeedSlack + Math.Abs(crew.State.Feet.Z) * Rounding)
            {
                if (_returning[id])
                {
                    // The return after a fall is one entry of the log, and the same timeline as Tavi's.
                    FastestReturn = Math.Max(FastestReturn, speed);
                    return;
                }

                Note("speed", id, speed.ToString("F3", CultureInfo.InvariantCulture) + " m/s of " + most.ToString("F3", CultureInfo.InvariantCulture) + " in " + crew.State.Mode);
            }
        }

        private void OnTakeOff(int id)
        {
            RunnerState state = _game.Crew.MotionOf(id).State;
            if (state.Area == AreaId.Zone1 && state.Deck == 0 && float.IsNaN(AheadAtJump[id]) && _game.Tavi.State.Feet.Z > 0f)
            {
                AheadAtJump[id] = state.Feet.Z - _game.Tavi.State.Feet.Z;
            }
        }

        private void OnStep(int id)
        {
            RunnerState state = _game.Crew.MotionOf(id).State;
            if (!state.Grounded && state.Mode != RunnerMode.Ring)
            {
                Note("air-step", id, "stepped in " + state.Mode);
            }

            if (_sinceStep[id] < StepClock.TicksPerStep)
            {
                Note("step-rate", id, _sinceStep[id] + " ticks after the last step");
            }

            _sinceStep[id] = 0;
            _ownStep[id]++;
            ProgressData progress = _game.Progress;
            int pair = _game.Crew.SneakersOf(id);
            if (pair > progress.sneakers)
            {
                Note("gear", id, "pair " + pair);
            }

            int most = MostFor(id, state.Area);
            if (_level[id] >= most)
            {
                return;
            }

            _sparks[id] += SparkTable.PerStep(pair, progress.trailWorn, progress.overdrive, _game.Course.Data(state.Area).keyFactor);
            while (_level[id] < most && _sparks[id] >= SparkTable.Cost(_level[id]))
            {
                _sparks[id] -= SparkTable.Cost(_level[id]);
                _level[id]++;
            }

            _sparks[id] = _level[id] >= most ? 0.0 : _sparks[id];
        }

        // In a race every step counts. Everywhere else a co-player trains up to Tavi's level and its own offset and no farther.
        // Before Tavi has passed the gate a runner on the road is one on a run of its own.
        private int MostFor(int id, AreaId area)
        {
            CrewPlace place = _game.Crew.PlaceOf(id);
            bool racing = _game.Crew.BrainOf(id).Task == CrewTask.Race;
            if (SinceGate >= 0f ? place == CrewPlace.Road || racing : place != CrewPlace.Road && racing)
            {
                return SpeedLadder.MaxLevel;
            }

            int zone = area < AreaId.Zone2 ? 1 : area < AreaId.Zone3 ? 2 : 3;
            return Math.Max(SpeedLadder.FloorLevel(zone), _game.Progress.level + _game.Crew.Roster[id].offset);
        }

        private void CheckLevel(int id)
        {
            _sinceStep[id]++;
            int level = _game.Crew.LevelOf(id);
            bool hidden = _placed[id] || _place[id] == CrewPlace.Away;
            if (level != _level[id] && !hidden)
            {
                Note("level", id, "level " + level + " with steps for " + _level[id]);
            }

            if (level != _level[id])
            {
                _level[id] = level;
                _sparks[id] = 0.0;
            }
        }

        private void CheckStrip(int id, in RunnerState tavi, in CrewView crew)
        {
            bool race = SinceGate >= 0f && tavi.Area != AreaId.Hall && _game.Rules.Phase != RunPhase.Result && _game.Rules.Phase != RunPhase.KnockOut;

            // While Tavi climbs out of the powder there is no way of Tavi's to keep free.
            race &= tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air;
            bool inside = race && crew.Drawn && crew.State.Feet.Y > -0.6f && CrewSight.InStrip(tavi, crew.State, _game.Course);

            // A card in the yard is played inside the ring, which lies where Tavi will be: at most the 0.9 s until the boot lands.
            inside &= !(crew.State.Area == AreaId.Zone2 && _game.Crew.StateOf(id) == CrewState.Slip);
            _inStrip[id] = inside ? _inStrip[id] + GameLoop.Step : 0f;
            LongestInStrip = Math.Max(LongestInStrip, _inStrip[id]);
            LongestInStripOfZone1 = tavi.Area == AreaId.Zone1 ? Math.Max(LongestInStripOfZone1, _inStrip[id]) : LongestInStripOfZone1;
            bool past = PastB(tavi);
            LongestInStripPastB = past ? Math.Max(LongestInStripPastB, _inStrip[id]) : LongestInStripPastB;
            LongestInStripToB = past ? LongestInStripToB : Math.Max(LongestInStripToB, _inStrip[id]);
            if (_inStrip[id] > 0.5f && _inStrip[id] - GameLoop.Step <= 0.5f)
            {
                Note("strip", id, _game.Crew.StateOf(id) + " as " + _game.Crew.BrainOf(id).Part.Role + " at " + Where(crew.State) + ", Tavi " + Where(tavi));
            }
        }

        private void CheckStand(int id, in CrewView crew, float speed)
        {
            RunnerState state = crew.State;
            bool stands = speed < Standing && state.Mode == RunnerMode.Run && crew.Drawn;
            _stood[id] = stands ? _stood[id] + GameLoop.Step : 0f;
            CrewState what = _game.Crew.StateOf(id);
            bool race = _game.Crew.BrainOf(id).Task == CrewTask.Race;
            if (race && SinceGate >= 0f)
            {
                float[] longest = state.Area == AreaId.Zone2 ? LongestInYard : LongestStand;
                longest[(int)what] = Math.Max(longest[(int)what], _stood[id]);
                HeldBack[id] |= !crew.Drawn && speed < Standing && state.Mode == RunnerMode.Run;
            }

            if (stands && what == CrewState.Stretch && state.Area == AreaId.Zone2 && SinceGate >= 0f && race)
            {
                RestM[0] = Math.Min(RestM[0], state.M);
                RestM[1] = Math.Max(RestM[1], state.M);
                float[] mouth = _game.Course.Data(AreaId.Zone2).boxes[1].mouth;
                RestFromMouth = Math.Min(RestFromMouth, Math.Max(mouth[0] - state.U, state.U - mouth[1]));
            }

            bool forbidden = false;
            string name = string.Empty;
            if (stands && state.Area == AreaId.Zone1)
            {
                IslandData island = _game.Course.Data(AreaId.Zone1).islands[state.Deck];
                if (island.returnKey != null && Math.Abs(state.M - island.returnKey[0]) < 0.9f && Math.Abs(state.U - island.returnKey[1]) < 0.9f)
                {
                    forbidden = true;
                    name = "return key";
                }

                // On the take-off row only the short look at the gap is allowed. A new zone brings a new form.
                bool row = state.Deck < 5 && state.M > island.m[1] - RowDepth;
                bool sameForm = _parts[id].Form == _game.Crew.BrainOf(id).Part.Form;
                _onRow[id] = row && sameForm ? _onRow[id] + GameLoop.Step : 0f;
                CrewFormData form = _game.Crew.Roster.Data.forms[_game.Crew.BrainOf(id).Part.Form];
                if (_onRow[id] > form.pause * _game.Crew.Roster[id].pause[0] + 0.25f)
                {
                    Note("row", id, what + " on the take-off row at " + Where(state));
                    _onRow[id] = -10f;
                }
            }
            else
            {
                _onRow[id] = 0f;
            }

            if (stands && CourseMap.IsPlaza(state.Area))
            {
                BankData bank = _game.Course.Data(state.Area).bank;
                float dm = state.M - bank.m;
                float du = state.U - bank.u;
                forbidden = dm * dm + du * du < bank.diameter * bank.diameter * 0.25f;
                name = "Bank key";
            }

            if (stands && state.Area == AreaId.Hall)
            {
                AreaData hall = _game.Course.Data(AreaId.Hall);
                foreach (SpotData bay in hall.bays)
                {
                    if (bay.owner != "crew" && Near(state.Feet, bay.at, 1.8f))
                    {
                        forbidden = true;
                        name = "bay 1";
                    }
                }

                for (int i = 0; i < 2; i++)
                {
                    if (Near(state.Feet, hall.stands[i].at, 2.2f))
                    {
                        forbidden = true;
                        name = "stand " + (i + 1);
                    }
                }

                if (Math.Abs(state.Feet.X) < 3f && state.Feet.Z > -2f && state.Feet.Z < 31f)
                {
                    forbidden = true;
                    name = "runway";
                }
            }

            _still[id] = forbidden ? _still[id] + GameLoop.Step : 0f;
            if (_still[id] > 0.3f)
            {
                Note("place", id, "stands on " + name + " at " + Where(state) + " in " + what);
                _still[id] = -10f;
            }
        }

        private void CheckFall(int id, in RunnerState state)
        {
            bool falling = state.Mode == RunnerMode.Fallen;
            bool scripted = state.Mode == RunnerMode.Scripted;
            CrewPart part = Parts[Math.Max(0, _zone - 1)][id];
            if (falling && !_falling[id])
            {
                Falls++;
                int gap = state.Deck + 1;
                if (FellAt[id] == 0)
                {
                    FellAt[id] = gap;
                    AheadAtFall[id] = state.Feet.Z - _game.Tavi.State.Feet.Z;
                    SeenAtFall[id] = _game.Crew.Crew[id].Drawn && CrewSight.InView(_game.Tavi.State, _game.ViewYaw, state);
                }

                CrewPart zone1 = Parts[0][id].Zone == 1 ? Parts[0][id] : _game.Crew.BrainOf(id).Part;
                if (zone1.Slip == Slip.None || zone1.SlipAt != gap)
                {
                    Note("fall", id, "fell at gap " + gap + " with card " + zone1.Slip + " " + zone1.SlipAt + " from " + Where(state));
                }
            }

            if (_returning[id] && !scripted && state.Grounded && FellAt[id] > 0)
            {
                CameBack[id] = true;
            }

            _falling[id] = falling;
            _returning[id] = scripted;
            if (state.Mode == RunnerMode.KnockedOut && HitIn[id] == 0)
            {
                KnockOuts++;
                HitIn[id] = _game.Klonk.Box + 1;
                if (part.Zone != 2 || part.Slip == Slip.None)
                {
                    Note("hit", id, "hit without a card at " + Where(state));
                }
            }
        }

        // Two bodies in one place. Who passes over another in a jump is not inside it.
        private void CheckRoom()
        {
            for (int a = 0; a < Bodies; a++)
            {
                for (int b = a + 1; b < Bodies; b++)
                {
                    int pair = a * Bodies + b;
                    CrewView one = _game.Crew.Crew[a];
                    CrewView two = _game.Crew.Crew[b];
                    float dx = Math.Abs(one.State.Feet.X - two.State.Feet.X);
                    float dz = Math.Abs(one.State.Feet.Z - two.State.Feet.Z);
                    if (!one.Drawn || !two.Drawn || dx >= CrowdedSide || dz >= CrowdedAlong || Math.Abs(one.State.Feet.Y - two.State.Feet.Y) >= OverHead)
                    {
                        _inside[pair] = 0f;
                        continue;
                    }

                    bool inside = dx * dx + dz * dz < BodyWidth * BodyWidth;
                    Inside += inside ? GameLoop.Step : 0f;
                    _inside[pair] = inside ? _inside[pair] + GameLoop.Step : 0f;
                    if (_inside[pair] > LongestInside)
                    {
                        LongestInside = _inside[pair];
                        InsideAt = _game.Crew.Roster[a].name + " and " + _game.Crew.Roster[b].name + " at " + Where(one.State) + " " + _game.Crew.StateOf(a) + "/" + _game.Crew.StateOf(b);
                    }

                    float crowded = Flat(one.State.Velocity) < Standing && Flat(two.State.Velocity) < Standing ? GameLoop.Step : 0f;
                    Crowded += crowded;
                    CrowdedPastB += PastB(one.State) ? crowded : 0f;
                }
            }
        }

        // The yard rule: nobody leaves a box before a ring has locked in it, or before it has waited 6 s for a Tavi who keeps out. In
        // box A the ring is the one of the practice; it locks 0.3 s after Tavi has come into the yard.
        private void CheckYardRule(in RunnerState tavi)
        {
            DangerView danger = _game.Danger;
            bool aimed = _game.Klonk.Stage == KlonkStage.Stomping || _game.Klonk.Stage == KlonkStage.Demo;
            BoxData[] boxes = _game.Course.Data(AreaId.Zone2).boxes;
            int guarded = _game.Klonk.Box;
            bool locks = danger.RingLocked && aimed && !_wasLocked;
            _wasLocked = danger.RingLocked && aimed;
            _lockedIn[guarded] |= locks;
            for (int id = 0; id < Bodies; id++)
            {
                RunnerState state = _game.Crew.Crew[id].State;
                if (_game.Crew.PlaceOf(id) != CrewPlace.Road || state.Area != AreaId.Zone2 || state.Mode != RunnerMode.Run)
                {
                    _boxOf[id] = state.Area == AreaId.Zone2 ? _boxOf[id] : -1;
                    continue;
                }

                int box = 0;
                while (box < boxes.Length && state.M > boxes[box].fence)
                {
                    box++;
                }

                bool inside = box < boxes.Length && state.M >= boxes[box].line;
                SawLock[id, Math.Min(box, 3)] |= inside && locks && box == guarded && Reaches(id, state, danger.Marks[0]);
                if (box == _boxOf[id] + 1 && !_placed[id] && _boxOf[id] >= 0 && !_lockedIn[_boxOf[id]] && !_waitedOut[id])
                {
                    Note("yard", id, "leaves box " + (char)('A' + _boxOf[id]) + " before a ring has locked in it, and has not waited 6 s for Tavi, who is at " + Where(tavi));
                }

                bool with = box < boxes.Length && tavi.Area == AreaId.Zone2 && tavi.M >= boxes[box].line && tavi.M < boxes[box].fence;
                _withoutTavi[id] = box != _boxOf[id] || with ? 0f : _withoutTavi[id] + (inside ? GameLoop.Step : 0f);
                _waitedOut[id] = (box == _boxOf[id] && _waitedOut[id]) || _withoutTavi[id] >= WaitsForTavi - 0.1f;
                _boxOf[id] = box;
            }
        }

        // It can be a step inside the ring before the boot lands, with 0.3 s to notice the ring and to get going.
        private bool Reaches(int id, in RunnerState state, in MarkArea ring)
        {
            float dm = state.M - ring.M;
            float du = state.U - ring.U;
            float way = (float)Math.Sqrt(dm * dm + du * du) - ring.Radius;
            return way < SpeedLadder.TopSpeed(_game.Crew.LevelOf(id)) * (ring.TimeLeft - 0.3f);
        }

        private bool PastB(in RunnerState state)
        {
            return state.Area > AreaId.Zone2 || (state.Area == AreaId.Zone2 && state.M > _game.Course.Data(AreaId.Zone2).boxes[1].fence);
        }

        // The ring rule in the boxes: 5 m from a ring that is locked on Tavi, and out of 3 m at the landing. Klonk's practice in box A is
        // no such ring; who stands near it has its own test. A ring in box A comes only for a Tavi who stays there.
        private void CheckRing()
        {
            DangerView danger = _game.Danger;
            if (danger.RingLocked && danger.Marks.Count > 0)
            {
                _ring = danger.Marks[0];
            }

            AreaData yard = _game.Course.Data(AreaId.Zone2);
            bool practises = Math.Abs(_ring.M - yard.practice[0]) < 0.3f && Math.Abs(_ring.U - yard.practice[1]) < 0.3f;
            if (_game.Klonk.LandedNow && !practises)
            {
                for (int id = 0; id < Bodies; id++)
                {
                    RunnerState state = _game.Crew.Crew[id].State;
                    bool card = _parts[id].Zone == 2 && _parts[id].Slip != Slip.None;
                    if (_game.Crew.PlaceOf(id) == CrewPlace.Road && state.Area == AreaId.Zone2 && !card && state.Mode != RunnerMode.KnockedOut)
                    {
                        float distance = FromRing(state);
                        LandedNearest = Math.Min(LandedNearest, distance);
                        if (distance <= _ring.Radius)
                        {
                            Note("landing", id, distance.ToString("F2", CultureInfo.InvariantCulture) + " m from the ring");
                        }
                    }
                }
            }
        }

        private float FromRing(in RunnerState state)
        {
            float dm = state.M - _ring.M;
            float du = state.U - _ring.U;
            return (float)Math.Sqrt(dm * dm + du * du);
        }

        private void CountView(in RunnerState tavi, int view)
        {
            if (tavi.Area != AreaId.Zone1)
            {
                return;
            }

            ZoneTime += GameLoop.Step;
            OneInView += view > 0 ? GameLoop.Step : 0f;
            TwoInView += view > 1 ? GameLoop.Step : 0f;
            _nobody = view > 0 ? 0f : _nobody + GameLoop.Step;
            LongestNobody = Math.Max(LongestNobody, _nobody);
        }

        private void Remember()
        {
            for (int id = 0; id < Bodies; id++)
            {
                CrewView crew = _game.Crew.Crew[id];
                _at[id] = crew.State.Feet;
                _drawn[id] = crew.Drawn && _game.Crew.PlaceOf(id) != CrewPlace.Away;
                _place[id] = _game.Crew.PlaceOf(id);
                _parts[id] = _game.Crew.BrainOf(id).Part;
                _level[id] = _game.Crew.LevelOf(id);
            }
        }

        private void Note(string rule, int id, string what)
        {
            Counts.TryGetValue(rule, out int count);
            Counts[rule] = count + 1;
            if (Problems.Count < MostProblems && _seen.Add(rule + id + (rule == "strip" ? _game.Time.ToString("F0", CultureInfo.InvariantCulture) : string.Empty)))
            {
                string who = id < 0 ? "crew" : _game.Crew.Roster[id].name;
                Problems.Add(rule + ": " + Name + " at " + _game.Time.ToString("F2", CultureInfo.InvariantCulture) + " s " + who + " " + what);
            }
        }

        private static bool Near(V3 feet, float[] at, float radius)
        {
            float dx = feet.X - at[0];
            float dz = feet.Z - at[1];
            return dx * dx + dz * dz < radius * radius;
        }

        private static float Flat(V3 velocity)
        {
            return (float)Math.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
        }

        private static string Where(in RunnerState state)
        {
            return state.Area == AreaId.Hall ? Text(state.Feet) : string.Format(CultureInfo.InvariantCulture, "{0} m {1:F1} u {2:F1}", state.Area, state.M, state.U);
        }

        private static string Text(V3 at)
        {
            return string.Format(CultureInfo.InvariantCulture, "({0:F1}, {1:F1}, {2:F1})", at.X, at.Y, at.Z);
        }
    }
}
