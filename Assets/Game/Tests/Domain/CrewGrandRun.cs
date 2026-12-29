using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>How one run over the last zone is played.</summary>
    public struct CrewGrandPlan
    {
        /// <summary>Number of the run, and Tavi's level.</summary>
        public int Run, Level;

        /// <summary>With Calm dangers, or with the setting "A few".</summary>
        public bool Calm, Few;

        /// <summary>Where in the zone Tavi makes a mistake, in metres; 0 for nowhere. He makes it so often.</summary>
        public float FailsAt;

        /// <summary>How often he makes it.</summary>
        public int Fails;

        /// <summary>The course.</summary>
        public CourseMap Course;

        /// <summary>Zone in which he begins, when he comes on foot; 0 for a head start in the last one.</summary>
        public int From;

        /// <summary>Where he stands for a while, in metres and in their order; null for nowhere.</summary>
        public float[] Rests;

        /// <summary>For how many seconds he stands there; 0 for another time in each place, up to 17 s.</summary>
        public float Stands;

        /// <summary>Whether to note where everybody is, twice a second.</summary>
        public int TraceEvery;
    }

    /// <summary>One run over the last zone with the crew, and what a watcher sees who knows the rules only.</summary>
    internal sealed class CrewGrandRun
    {
        private const int Bodies = CrewRoster.Count;
        private const float Longest = 150f, LongestWhole = 480f, OtherOne = 0.6f, SpeedSlack = 0.05f, StillOutruns = 8f, Toe = 0.3f, NewRunAfter = 10f, Foot = 40f;

        private readonly GrandTrial _game;
        private readonly CameraRules _camera = new CameraRules();
        private readonly CrewEye _eye;
        private CameraPose _pose;
        private readonly CrewGrandPlan _plan;
        private readonly List<CrewPlacement> _placements = new List<CrewPlacement>();
        private readonly V3[] _at = new V3[Bodies];
        private readonly bool[] _drawn = new bool[Bodies];
        private readonly bool[] _drawnBeside = new bool[Bodies];
        private readonly CrewPart[] _part = new CrewPart[Bodies];
        private readonly CrewState[] _state = new CrewState[Bodies];
        private readonly float[] _inStrip = new float[Bodies];
        private readonly float[] _stands = new float[Bodies];
        private readonly float[] _inside = new float[Bodies * Bodies];
        private readonly bool[] _placed = new bool[Bodies];
        private readonly bool[] _cloud = new bool[Bodies];

        // Seconds since he could see one the last time, whether he ever could, and whether it waits up on the hill for its next run since then.
        private readonly float[] _lostFor = new float[Bodies];
        private readonly bool[] _met = new bool[Bodies], _anew = new bool[Bodies];
        private readonly bool[] _hitNow = new bool[Bodies];
        private readonly int[] _bars = new int[Bodies];
        private readonly float[] _m = new float[Bodies], _roadM = new float[Bodies];
        private readonly HashSet<int> _past = new HashSet<int>();
        private int _rest;
        private float _standsFor, _stood, _aloneFor, _goesOn = float.MaxValue;
        private float _nobody;
        private int _failed;
        private bool _cut;
        private float _two, _half;

        /// <summary>Gets the seconds of Tavi on the first 40 m of the road of zone 9, where only somebody who waits there already can be before him.</summary>
        public float AtFoot { get; private set; }

        /// <summary>Gets those with somebody in view.</summary>
        public float SeenAtFoot { get; private set; }

        /// <summary>Gets how many whom he had passed in zone 8 he met again on the hill, on a new run.</summary>
        public int Anew { get; private set; }

        /// <summary>Gets the shortest time from the last sight of one of them until he had it within 30 m again.</summary>
        public float SoonestAnew { get; private set; } = float.PositiveInfinity;

        /// <summary>Plays a run to its end.</summary>
        /// <param name="plan">How.</param>
        public CrewGrandRun(in CrewGrandPlan plan)
        {
            _plan = plan;
            Name = "run " + plan.Run + " level " + plan.Level + (plan.Calm ? " calm" : string.Empty) + (plan.Few ? " few" : string.Empty) + (plan.From > 0 ? " on foot from " + plan.From : string.Empty)
                + (plan.Fails > 0 ? " fails " + plan.Fails + " at " + plan.FailsAt : string.Empty);
            _game = new GrandTrial(plan.Level, plan.Calm, course: plan.Course, crew: true, run: plan.Run, people: plan.Few ? 1 : 2, zone: plan.From > 0 ? plan.From : Road.ZoneCount);
            _game.Crew.Placed += placement => _placements.Add(placement);
            _game.Crew.GoneInCloud += (id, at) => _cloud[id] = true;
            _eye = new CrewEye(plan.Course) { Presses = _game.Clock<PressClock>() };
            _camera.Snap(_game.Tavi.State);
            _pose = _camera.Tick(_game.Tavi.State, default, 0f);
            Remember();
            float longest = plan.From > 0 && plan.From < Road.ZoneCount - 1 ? LongestWhole : Longest;
            while (_game.Ticks < (longest + ((plan.Rests?.Length ?? 0) * plan.Stands)) / GrandTrial.Step && _game.Rules.Phase != RunPhase.Result)
            {
                Tick();
            }

            Ended = _game.Rules.Phase == RunPhase.Result;
            Finished = Ended && _game.Hits.Count <= plan.Fails && _game.Tavi.State.Area == AreaId.Crown;
        }

        /// <summary>Gets the name of the run.</summary>
        public string Name { get; }

        /// <summary>Gets where everybody was, when the plan asks for it.</summary>
        public List<string> Trace { get; } = new List<string>();

        /// <summary>Gets the broken rules.</summary>
        public List<string> Problems { get; } = new List<string>();

        /// <summary>Gets who was hit: number, beat from 1, whether by its card, whether Tavi saw it, and how far before him.</summary>
        public List<(int Id, int Beat, bool Card, bool Seen, float Ahead)> Hits { get; } = new List<(int Id, int Beat, bool Card, bool Seen, float Ahead)>();

        /// <summary>Gets the seconds of Tavi in each beat, by its number from 1.</summary>
        public float[] TimeIn { get; } = new float[6];

        /// <summary>Gets those with somebody in view.</summary>
        public float[] OneIn { get; } = new float[6];

        /// <summary>Gets those with two at least.</summary>
        public float[] TwoIn { get; } = new float[6];

        /// <summary>Gets the longest time with nobody in view, by the beat in which it ended.</summary>
        public float[] NobodyIn { get; } = new float[6];

        /// <summary>Gets the longest stay of one co-player in Tavi's strip in each beat, and who and where it was.</summary>
        public float[] StripIn { get; } = new float[6];

        /// <summary>Gets the longest time for which one stood in his strip in each beat.</summary>
        public float[] StandsIn { get; } = new float[6];

        /// <summary>Gets who and where that was.</summary>
        public string[] StripAt { get; } = new string[6];

        /// <summary>Gets the longest time for which two were inside one another, and where.</summary>
        public float LongestInside { get; private set; }

        /// <summary>Gets where that was.</summary>
        public string InsideAt { get; private set; } = string.Empty;

        /// <summary>Gets the most drawn at once.</summary>
        public int MostDrawn { get; private set; }

        /// <summary>Gets the most on the deck of beat 4 within 30 m of him while he runs over it.</summary>
        public int MostOnDeck { get; private set; }

        /// <summary>Gets the seconds with two beside him on that deck.</summary>
        public float TwoBeside { get; private set; }

        /// <summary>Gets his seconds on it.</summary>
        public float TimeOnDeck { get; private set; }

        /// <summary>Gets the longest time with two beside him there.</summary>
        public float LongestTwo { get; private set; }

        /// <summary>Gets the longest time with two of them on one half.</summary>
        public float LongestOnHalf { get; private set; }

        /// <summary>Gets who and where that was.</summary>
        public string OnHalfAt { get; private set; } = string.Empty;

        /// <summary>Gets the free way between the two, at least.</summary>
        public float LeastGap { get; private set; } = float.PositiveInfinity;

        /// <summary>Gets the shortest way along the road between two near him on the same half of that deck, and where that was.</summary>
        public float LeastInFile { get; private set; } = float.PositiveInfinity;

        /// <summary>Gets where the two ran who were nearest to each other in file.</summary>
        public string InFileAt { get; private set; } = string.Empty;

        /// <summary>Gets the placements at a beacon.</summary>
        public int AtBeacons { get; private set; }

        /// <summary>Gets how many went on without him while he stood somewhere.</summary>
        public int WentOn { get; private set; }

        /// <summary>Gets the seconds with somebody in view in the first 7 s of each stand.</summary>
        public float Company { get; private set; }

        /// <summary>Gets how long he was alone while he stood, at most.</summary>
        public float AloneThere { get; private set; }

        /// <summary>Gets the seconds that the key under somebody's feet still held, at least.</summary>
        public float LeastLeft { get; private set; } = float.PositiveInfinity;

        /// <summary>Gets the most who sat with him.</summary>
        public int Seated { get; private set; }

        /// <summary>Gets how long he was alone after a stand, at most.</summary>
        public float AloneAfter { get; private set; }

        /// <summary>Gets the last area to which he came.</summary>
        public AreaId Last => _game.Tavi.State.Area;

        /// <summary>Gets how many lost all bars.</summary>
        public int Out { get; private set; }

        /// <summary>Gets the co-players on the terrace as Tavi left it.</summary>
        public int OnTerrace { get; private set; } = -1;

        /// <summary>Gets those who came to the terrace in the run.</summary>
        public int Guests => _game.Crew.TerraceGuests.Count;

        /// <summary>Gets the cheers on the terrace.</summary>
        public int Cheers { get; private set; }

        /// <summary>Gets Tavi's hits.</summary>
        public int TaviHits => _game.Hits.Count;

        /// <summary>Gets whether the run came to an end, and to the finish.</summary>
        public bool Ended { get; }

        /// <summary>Gets whether it came to the finish.</summary>
        public bool Finished { get; }

        /// <summary>Gets its length in seconds.</summary>
        public float Seconds => _game.Ticks * GrandTrial.Step;

        private static float Flat(V3 way)
        {
            return (float)Math.Sqrt((way.X * way.X) + (way.Z * way.Z));
        }

        private void Tick()
        {
            _placements.Clear();
            _game.Crew.ViewYaw = _camera.Yaw;
            RunnerState tavi = _game.Tavi.State;
            if (_failed < _plan.Fails && tavi.Area == AreaId.Zone9 && tavi.M >= _plan.FailsAt && _game.Rules.Phase == RunPhase.Zone)
            {
                int hits = _game.Hits.Count;
                _game.Tick(_plan.FailsAt < 199f || (_plan.FailsAt > 306f && _plan.FailsAt < 372f) ? default : Rig.Push());
                _failed += _game.Hits.Count - hits;
            }
            else if (Rests(tavi))
            {
                _game.Tick(default);
            }
            else
            {
                _game.Play();
            }

            // The picture changes in this step, and the crew stand at their new places in it already.
            _cut = (_game.Rules.Events & RunEvents.FreeReturn) != 0;
            if (_cut)
            {
                RunnerState seen = _game.Tavi.State;
                seen.Feet = _game.Course.ToWorld(seen.Area, seen.M, seen.U);
                _camera.Snap(seen);
            }

            _pose = _camera.Tick(_game.Tavi.State, default, GrandTrial.Step);
            Check();
            Remember();
            if (_plan.TraceEvery > 0 && _game.Ticks % _plan.TraceEvery == 1)
            {
                RunnerState he = _game.Tavi.State;
                var line = new System.Text.StringBuilder().AppendFormat("{0,5:F2} {1} {2,5:F1} u{3,5:F1} v{4,4:F0} {5}:", Seconds, he.Area, he.M, he.U, he.Velocity.Z, _game.Rules.Phase);
                for (int id = 0; id < Bodies; id++)
                {
                    RunnerState one = _game.Crew.Crew[id].State;
                    line.Append(_game.Crew.PlaceOf(id) == CrewPlace.Away ? " | -" : string.Format(" | {0}{1}{2:F1} {3:F1} {4}{5}{6}", _game.Crew.Crew[id].Drawn ? "" : "(", one.Area == he.Area ? "" : one.Area + " ", one.M, one.U, _game.Crew.StateOf(id), _game.Crew.PlaceOf(id) == CrewPlace.Apron ? "*" : "", _part[id].Slip == Slip.None ? "" : "!" + _part[id].Slip + _part[id].SlipAt));
                }

                Trace.Add(line.ToString());
            }
        }

        // Whether he stands in this step.
        private bool Rests(in RunnerState tavi)
        {
            if (_plan.Rests == null || tavi.Area != AreaId.Zone9)
            {
                return false;
            }

            if (_standsFor <= 0f && _rest < _plan.Rests.Length && tavi.M > _plan.Rests[_rest])
            {
                _standsFor = _plan.Stands > 0f ? _plan.Stands : 1f + (((_plan.Run * 13) + (_rest * 5)) % 17);
                _stood = 0f;
                _aloneFor = 0f;
                _past.Clear();
                _rest++;
            }

            if (_standsFor <= 0f)
            {
                return false;
            }

            _standsFor -= GrandTrial.Step;
            _stood += GrandTrial.Step;
            bool sees = false;
            int seated = 0;
            for (int id = 0; id < Bodies; id++)
            {
                CrewView one = _game.Crew.Crew[id];
                seated += one.Drawn && one.Sits ? 1 : 0;
                bool runs = one.Drawn && one.State.Mode == RunnerMode.Run;
                sees |= one.Drawn && CrewSight.InView(tavi, _camera.Yaw, one.State);
                WentOn += runs && one.State.Feet.Z > tavi.Feet.Z + 25f && _drawnBeside[id] && _past.Add(id) ? 1 : 0;
                _drawnBeside[id] = runs && (_drawnBeside[id] || Math.Abs(one.State.Feet.Z - tavi.Feet.Z) < 15f);
            }

            Company += sees && _stood <= 7f ? GrandTrial.Step : 0f;
            Seated = Math.Max(Seated, seated);
            _aloneFor = sees ? 0f : _aloneFor + GrandTrial.Step;
            AloneThere = Math.Max(AloneThere, _aloneFor);
            if (_standsFor <= 0f)
            {
                // What the pilot had planned before is over by now.
                _goesOn = Seconds;
                _game.Pilot.Begin();
            }

            return true;
        }

        private int BeatAt(float m)
        {
            float[] beacons = _game.Data.beacons.m;
            int beat = 0;
            while (beat < beacons.Length && m >= beacons[beat])
            {
                beat++;
            }

            return beat;
        }

        private void Check()
        {
            RunnerState tavi = _game.Tavi.State;
            CrewDirector crew = _game.Crew;
            bool runs = _game.Rules.Phase == RunPhase.Zone && tavi.Area == AreaId.Zone9;
            int beat = tavi.Area == AreaId.Zone9 ? Math.Max(1, BeatAt(tavi.M)) : 0;

            // Before zone 8 only what holds everywhere is looked at. The rest has its own numbers there: CrewWatch knows them.
            bool early = tavi.Area < AreaId.Zone8;
            _eye.Presses = _game.Clock<PressClock>(tavi.Area < AreaId.Zone6 ? 5 : Road.ZoneCount);
            Array.Clear(_placed, 0, Bodies);
            foreach (CrewPlacement placement in _placements)
            {
                _placed[placement.Id] = true;
                AtBeacons += placement.Reason == PlacementReason.BeaconReturn ? 1 : 0;
                _anew[placement.Id] = placement.Reason == PlacementReason.NextApron && _met[placement.Id] && tavi.Area == AreaId.Zone8;
                bool behindCut = _cut && placement.Reason == PlacementReason.BeaconReturn;
                bool begins = early && (placement.Reason == PlacementReason.PowderReturn || placement.Reason == PlacementReason.HallOpening);
                if (!behindCut && !begins && (placement.TaviSeesIt || _eye.Sees(_pose, placement.At, crew.Roster[placement.Id].height)))
                {
                    Note("placed-in-view", placement.Id, placement.Reason + " at " + Text(placement.At));
                }
            }

            int drawn = 0;
            int view = 0;
            int fail = 0;
            for (int id = 0; id < Bodies; id++)
            {
                CrewView one = crew.Crew[id];
                CrewPlace place = crew.PlaceOf(id);
                bool there = place != CrewPlace.Away;
                bool shown = there && one.Drawn;
                bool could = CrewSight.CouldSee(tavi, _camera.Yaw, one.State.Feet.X, one.State.Feet.Z);
                if (_cut && shown && !_drawn[id] && !_placed[id] && one.State.Feet.Z > tavi.Feet.Z && could)
                {
                    Note("unseen-before-him", id, Where(one.State) + ", Tavi " + Where(tavi));
                }

                if (shown != _drawn[id] && !_cut && !_placed[id] && !_cloud[id])
                {
                    V3 at = shown ? one.State.Feet : _at[id];
                    if (_game.Ticks > 1 && _eye.Sees(_pose, at, crew.Roster[id].height))
                    {
                        Note(shown ? "pop" : "vanish", id, Text(at));
                    }
                }

                CheckMeeting(id, one, shown && could, tavi);
                _cloud[id] = false;
                NoteHit(id, one, there, could, tavi);
                if (!there)
                {
                    _inStrip[id] = 0f;
                    continue;
                }

                drawn += shown ? 1 : 0;
                bool seen = CrewSight.InView(tavi, _camera.Yaw, one.State);
                view += seen && one.State.Mode != RunnerMode.Fallen ? 1 : 0;
                fail += seen && one.State.Area == AreaId.Zone9 && (crew.StateOf(id) == CrewState.Slip || one.State.Mode == RunnerMode.KnockedOut) ? 1 : 0;
                fail += seen && early && tavi.Area >= AreaId.Zone4 && one.State.Area == tavi.Area && crew.StateOf(id) == CrewState.Slip ? 1 : 0;
                if (!early)
                {
                    CheckMove(id, one);
                }

                CheckDeck(id, one, tavi);
                CheckKeys(id, one);
                if (one.State.Area == AreaId.Crown || (one.State.Area == AreaId.Zone9 && one.State.M > _game.Data.chase.from + 0.1f))
                {
                    Note("in-the-chase", id, Where(one.State));
                }

                bool free = !runs || (tavi.Mode != RunnerMode.Run && tavi.Mode != RunnerMode.Air) || one.State.Mode == RunnerMode.KnockedOut;
                bool inside = !free && shown && CrewSight.InStrip(tavi, one.State, _game.Course);
                _inStrip[id] = inside ? _inStrip[id] + GrandTrial.Step : 0f;
                _stands[id] = inside && one.State.Velocity.Z < 0.5f && Math.Abs(one.State.Velocity.X) < 0.5f ? _stands[id] + GrandTrial.Step : 0f;
                StandsIn[beat] = Math.Max(StandsIn[beat], _stands[id]);
                if (_inStrip[id] > StripIn[beat])
                {
                    StripIn[beat] = _inStrip[id];
                    StripAt[beat] = crew.Roster[id].name + " " + crew.StateOf(id) + " at " + Where(one.State) + ", Tavi " + Where(tavi) + " after " + Seconds.ToString("F1");
                }
            }

            if (fail > 1)
            {
                Note("two-fail", -1, "Tavi " + Where(tavi));
            }

            MostOnDeck = Math.Max(MostOnDeck, NearOnDeck(tavi));
            CheckBeside(tavi);
            MostDrawn = Math.Max(MostDrawn, drawn);
            if (drawn > (tavi.Area == AreaId.Hall ? Bodies : 7))
            {
                Note("drawn", -1, drawn + " drawn");
            }

            if (!early)
            {
                CheckRoom();
            }

            Count(runs, beat, view, tavi);
        }

        // One whom he has passed in zone 8 begins its next run up on the hill of zone 9. He has it within 30 m again after 10 s at the earliest.
        private void CheckMeeting(int id, in CrewView one, bool could, in RunnerState tavi)
        {
            _lostFor[id] = could && !_anew[id] ? 0f : _lostFor[id] + GrandTrial.Step;
            _met[id] |= could;
            if (!_anew[id] || !could || !CrewSight.InView(tavi, _camera.Yaw, one.State))
            {
                return;
            }

            _anew[id] = false;
            Anew++;
            SoonestAnew = Math.Min(SoonestAnew, _lostFor[id]);
            if (_lostFor[id] < NewRunAfter - (2f * GrandTrial.Step))
            {
                Note("met-too-soon", id, "again after " + _lostFor[id].ToString("F1") + " s at " + Where(one.State) + ", Tavi " + Where(tavi));
            }
        }

        // Once the deck of beat 4 falls nobody comes onto it far behind him from solid ground, but for a toe over the edge as it stops.
        private void CheckDeck(int id, in CrewView one, in RunnerState tavi)
        {
            FadeSectionData deck = _game.Data.fade.sections[0];
            bool steps = one.State.Area == AreaId.Zone9 && one.State.M >= deck.from + Toe && _m[id] < deck.from + Toe && _m[id] > deck.from - 2f && one.State.Mode == RunnerMode.Run;
            if (steps && !_placed[id] && _game.Clock<FadeClock>().IsAwake(0) && tavi.M - one.State.M > StillOutruns)
            {
                Note("onto-the-falling-deck", id, Where(one.State) + ", Tavi " + Where(tavi));
            }
        }

        // Nobody stands or runs on a key of the deck that has begun to fall, and nobody loses the ground there: there is nothing to jump over.
        private void CheckKeys(int id, in CrewView one)
        {
            bool runs = one.State.Mode == RunnerMode.Run || one.State.Mode == RunnerMode.Air;
            if (!runs || one.State.Area != AreaId.Zone9 || _game.Crew.PlaceOf(id) == CrewPlace.Away)
            {
                return;
            }

            float left = -_game.Clock<FadeClock>().FallenFor(one.State.M, one.State.U);
            LeastLeft = Math.Min(LeastLeft, left);
            if (left <= 0f)
            {
                Note("on-a-fallen-key", id, Where(one.State) + " " + one.State.Mode + ", gone for " + (-left).ToString("F3") + " s, Tavi " + Where(_game.Tavi.State));
            }
        }

        // Beside him on the deck that falls, by the measure of CrewLaneTrial: one may be on each half, with a way between them.
        private void CheckBeside(in RunnerState tavi)
        {
            FadeSectionData deck = _game.Data.fade.sections[0];
            int left = 0, right = 0;
            float inner = float.PositiveInfinity, outer = float.NegativeInfinity, lastLeft = float.NaN, lastRight = float.NaN;
            string who = string.Empty;
            for (int id = 0; id < Bodies && tavi.Area == AreaId.Zone9 && tavi.M >= deck.from && tavi.M < deck.to; id++)
            {
                RunnerState one = _game.Crew.Crew[id].State;
                float ahead = one.Feet.Z - tavi.Feet.Z;
                bool there = IsShown(id) && one.Area == AreaId.Zone9 && one.M >= deck.from && one.M < deck.to && Solid(one);
                if (!there || ahead <= -CrewLaneTrial.BesideBehind || ahead >= CrewLaneTrial.BesideOnFade)
                {
                    continue;
                }

                float apart = Math.Abs(one.M - (one.U > 0f ? lastLeft : lastRight));
                if (apart < LeastInFile)
                {
                    LeastInFile = apart;
                    InFileAt = Name + " " + _game.Crew.Roster[id].name + " " + Where(one) + ", Tavi " + Where(tavi) + " after " + Seconds.ToString("F1");
                }

                lastLeft = one.U > 0f ? one.M : lastLeft;
                lastRight = one.U > 0f ? lastRight : one.M;
                left += one.U > 0f ? 1 : 0;
                right += one.U > 0f ? 0 : 1;
                inner = one.U > 0f ? Math.Min(inner, one.U) : inner;
                outer = one.U > 0f ? outer : Math.Max(outer, one.U);
                who += _game.Crew.Roster[id].name + " " + _game.Crew.StateOf(id) + " " + Where(one) + ", ";
            }

            TimeOnDeck += tavi.Area == AreaId.Zone9 && tavi.M >= deck.from && tavi.M < deck.to ? GrandTrial.Step : 0f;
            _two = left + right > 1 ? _two + GrandTrial.Step : 0f;
            _half = left > 1 || right > 1 ? _half + GrandTrial.Step : 0f;
            TwoBeside += left + right > 1 ? GrandTrial.Step : 0f;
            LongestTwo = Math.Max(LongestTwo, _two);
            LeastGap = left > 0 && right > 0 ? Math.Min(LeastGap, inner - outer - (2f * CourseMap.RunnerRadius)) : LeastGap;
            if (_half > LongestOnHalf)
            {
                LongestOnHalf = _half;
                OnHalfAt = Name + " " + who + "Tavi " + Where(tavi) + " after " + Seconds.ToString("F1");
            }
        }

        private bool IsShown(int id)
        {
            return _game.Crew.PlaceOf(id) != CrewPlace.Away && _game.Crew.Crew[id].Drawn;
        }

        // The co-players on the deck so near to him while he runs over it.
        private int NearOnDeck(in RunnerState tavi)
        {
            FadeSectionData deck = _game.Data.fade.sections[0];
            int near = 0;
            for (int id = 0; id < Bodies && tavi.Area == AreaId.Zone9 && tavi.M >= deck.from && tavi.M < deck.to; id++)
            {
                RunnerState one = _game.Crew.Crew[id].State;
                bool there = _game.Crew.PlaceOf(id) != CrewPlace.Away && one.Area == AreaId.Zone9 && one.M >= deck.from && one.M < deck.to;
                near += there && Math.Abs(one.M - tavi.M) < 30f ? 1 : 0;
            }

            return near;
        }

        private void Count(bool runs, int beat, int view, in RunnerState tavi)
        {
            if (OnTerrace < 0 && beat == 5)
            {
                OnTerrace = 0;
                for (int id = 0; id < Bodies; id++)
                {
                    RunnerState state = _game.Crew.Crew[id].State;
                    OnTerrace += _game.Crew.PlaceOf(id) == CrewPlace.Road && state.Area == AreaId.Zone9 && state.M > 372f ? 1 : 0;
                }
            }

            for (int id = 0; id < Bodies && beat >= 4; id++)
            {
                Cheers += _game.Crew.Crew[id].Emote == CrewEmote.Cheer ? 1 : 0;
            }

            if (!runs || beat > 4)
            {
                _nobody = 0f;
                return;
            }

            bool foot = tavi.M < Foot;
            AtFoot += foot ? GrandTrial.Step : 0f;
            SeenAtFoot += foot && view > 0 ? GrandTrial.Step : 0f;
            TimeIn[beat] += GrandTrial.Step;
            OneIn[beat] += view > 0 ? GrandTrial.Step : 0f;
            TwoIn[beat] += view > 1 ? GrandTrial.Step : 0f;
            if (Seconds > _goesOn)
            {
                AloneAfter = Math.Max(AloneAfter, Seconds - _goesOn);
                _goesOn = view > 0 ? float.MaxValue : _goesOn;
            }

            _nobody = view > 0 ? 0f : _nobody + GrandTrial.Step;
            NobodyIn[beat] = Math.Max(NobodyIn[beat], _nobody);
        }

        private void NoteHit(int id, in CrewView one, bool there, bool could, in RunnerState tavi)
        {
            int bars = _game.Crew.BarsOf(id);
            if (there && bars < _bars[id] && !_placed[id])
            {
                int beat = Math.Max(1, BeatAt(_game.Crew.Crew[id].State.M));
                bool card = IsItsDanger(_game.Course.Data(one.State.Area), _part[id], _roadM[id]);
                float ahead = one.State.Feet.Z - tavi.Feet.Z;
                Hits.Add((id, beat, card, CrewSight.InView(tavi, _camera.Yaw, one.State), ahead));
                Out += bars == 0 ? 1 : 0;
                if (!card)
                {
                    Note("hit", id, "without a card for it, with " + _part[id].Slip + _part[id].SlipAt + ", at " + Where(one.State) + " " + Text(_at[id]) + " " + _state[id] + ", Tavi " + Where(tavi));
                }
            }

            _bars[id] = bars;
        }

        /// <summary>
        /// Tells whether a co-player may make the mistake of its card at a place: at the danger of the card or, when Tavi was not near enough to see it
        /// there, at a later one of the same kind.
        /// </summary>
        /// <param name="zone">Data of the zone in which it is.</param>
        /// <param name="part">Its card.</param>
        /// <param name="m">Where it is, in metres along the zone.</param>
        /// <returns>False without a card, and at any other danger.</returns>
        internal static bool IsItsDanger(AreaData zone, in CrewPart part, float m)
        {
            const float Edge = 1f;
            float from = float.MaxValue, to = float.MinValue;
            if ((part.Slip == Slip.Shake || part.Slip == Slip.LookUp) && part.SlipAt <= (zone.press?.count ?? 0))
            {
                (from, to) = (PressClock.StartOf(zone.press, part.SlipAt - 1), PressClock.StartOf(zone.press, zone.press.count - 1) + zone.press.length);
            }
            else if (part.Slip == Slip.Roller && part.SlipAt <= (zone.belts?.blocks?.Length ?? 0))
            {
                BeltBlockData last = zone.belts.blocks[zone.belts.blocks.Length - 1];
                (from, to) = (zone.belts.blocks[part.SlipAt - 1].m, last.m + last.length);
            }
            else if ((part.Slip == Slip.Early || part.Slip == Slip.Under) && part.SlipAt <= (zone.swing?.groups?.Length ?? 0))
            {
                (from, to) = (zone.swing.groups[part.SlipAt - 1].from, zone.swing.groups[zone.swing.groups.Length - 1].to);
            }

            return m > from - Edge && m < to + Edge;
        }

        // Nobody is faster than its own legs and the belt under it. There is no wind here, and whoever a tyre has does not run.
        private void CheckMove(int id, in CrewView one)
        {
            if (_placed[id] || !_drawn[id] || one.State.Mode != RunnerMode.Run)
            {
                return;
            }

            float way = Flat(new V3(one.State.Feet.X - _at[id].X, 0f, one.State.Feet.Z - _at[id].Z)) / GrandTrial.Step;
            BeltData belts = one.State.Area == AreaId.Zone9 ? _game.Data.belts : null;
            bool rides = belts != null && (BeltClock.BlockAt(belts, one.State.M) >= 0 || BeltClock.BlockAt(belts, _roadM[id]) >= 0);

            // As it swings aside before a tyre, its speed along the road and the one across it change each at its own pace: 1.00 m/s more were measured.
            float legs = SpeedLadder.TopSpeed(_game.Crew.LevelOf(id)) + (one.State.Area == AreaId.Zone9 && one.State.M < _game.Data.ramp.to ? 1.25f : 0f);
            float most = legs + (rides ? belts.back : 0f) + SpeedSlack + (Math.Abs(one.State.Feet.Z) * 1e-5f);
            if (way > most)
            {
                Note("speed", id, way + " of " + most + " at " + Where(one.State));
            }
        }

        private void CheckRoom()
        {
            for (int a = 0; a < Bodies; a++)
            {
                for (int b = a + 1; b < Bodies; b++)
                {
                    CrewView one = _game.Crew.Crew[a], two = _game.Crew.Crew[b];
                    bool both = one.Drawn && two.Drawn && Solid(one.State) && Solid(two.State);
                    bool inside = both && Flat(new V3(one.State.Feet.X - two.State.Feet.X, 0f, one.State.Feet.Z - two.State.Feet.Z)) < OtherOne;
                    ref float time = ref _inside[(a * Bodies) + b];
                    time = inside ? time + GrandTrial.Step : 0f;
                    if (time > LongestInside)
                    {
                        LongestInside = time;
                        InsideAt = _game.Crew.Roster[a].name + " and " + _game.Crew.Roster[b].name + " at " + Where(one.State) + ", Tavi " + Where(_game.Tavi.State) + " after " + Seconds.ToString("F1");
                    }
                }
            }
        }

        private static bool Solid(in RunnerState state)
        {
            return state.Mode == RunnerMode.Run || state.Mode == RunnerMode.Air;
        }

        private void Remember()
        {
            for (int id = 0; id < Bodies; id++)
            {
                CrewView one = _game.Crew.Crew[id];
                _drawn[id] = one.Drawn && _game.Crew.PlaceOf(id) != CrewPlace.Away;
                _at[id] = one.State.Feet;
                _part[id] = _game.Crew.BrainOf(id).Part;
                _state[id] = _game.Crew.StateOf(id);
                _bars[id] = _game.Crew.BarsOf(id);
                _roadM[id] = one.State.M;
                _m[id] = one.State.Area == AreaId.Zone9 ? one.State.M : 0f;
            }
        }

        private void Note(string rule, int id, string what)
        {
            if (Problems.Count < 60)
            {
                Problems.Add(rule + ": " + Name + " at " + Seconds.ToString("F2") + " s " + (id < 0 ? string.Empty : _game.Crew.Roster[id].name + " ") + what);
            }
        }

        private static string Text(V3 at)
        {
            return "(" + at.X.ToString("F1") + ", " + at.Y.ToString("F1") + ", " + at.Z.ToString("F1") + ")";
        }

        private static string Where(in RunnerState state)
        {
            return state.Area + " m " + state.M.ToString("F1") + " u " + state.U.ToString("F1") + " v " + state.Velocity.Z.ToString("F1");
        }
    }
}
