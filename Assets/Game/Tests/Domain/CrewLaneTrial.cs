using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>How Tavi runs over the open road of zones 4 to 9.</summary>
    public enum LaneStyle
    {
        /// <summary>At the level the design recommends for the zone, without a stop.</summary>
        Recommended,

        /// <summary>At the lowest level the zone is made for.</summary>
        Floor,

        /// <summary>Stands still for a moment every 20 m.</summary>
        Stops,

        /// <summary>Turns round every now and then and runs back a piece.</summary>
        TurnsBack
    }

    /// <summary>What Tavi does on the plaza behind the zone.</summary>
    public enum LaneStay
    {
        /// <summary>He runs on into the next zone.</summary>
        None,

        /// <summary>He stands in the middle of it.</summary>
        Middle,

        /// <summary>He stands on the Bank key and takes the prize.</summary>
        Key,

        /// <summary>He turns round twice and runs back as far as the arch lets him, then he stands in the middle.</summary>
        Returns
    }

    /// <summary>One run over a zone of the open road, and what a watcher sees who knows the rules only.</summary>
    internal sealed class CrewLaneTrial
    {
        /// <summary>Seconds a co-player may need more than its own speed asks for, until it is over the arch behind Tavi.</summary>
        public const float Spare = 6f;

        /// <summary>And under the bolsters, where it may have to let one opening more pass: they come every 2.1 s.</summary>
        public const float NextOpening = 2.1f;

        /// <summary>Metres before and behind Tavi within which nobody stays on his deck: it passes him, or keeps away.</summary>
        public const float BesideBehind = 3.5f, BesideAhead = 15f;

        /// <summary>The same before him on a road that falls away. There nobody can stop for him or go aside, and he gains a little on it to the end.</summary>
        public const float BesideOnFade = 14f;

        /// <summary>Two on the same half of the deck of zone 9 run in file, at least this far from each other along the road.</summary>
        public const float InFile = 3f;

        private const float StopsEvery = 20f;
        private const float Longest = 300f;
        private const float NearHim = 30f;
        private const float StandM = 12f, StandsFor = 30f;

        // Where a run ends on the plaza whose gate is shut.
        private const float BeforeShutGate = 18f;
        private const float Still = 1f, SamePlace = 1f, StandsAtEnd = 3f, StandsInRest = 4.5f;
        private const float EndRow = 28f, Sunk = 0.6f;

        // Metres that he needs behind him in a rest of the hall or between two belts when he runs back, and before a roller when he stops.
        private const float BackRoom = 3f, StopRoom = 2.5f;

        // Metres before the place on a card of zone 7 at which its mistake may begin.
        private const float SlipBefore = 9.5f;
        private const int MostBodies = 7;

        private readonly int _zone;
        private readonly LaneStyle _style;
        private readonly LaneStay _stay;
        private readonly Random _random;
        private readonly GameLoop _game;
        private readonly PressPilot _presses;
        private readonly BeltPilot _belts;
        private readonly RunPilot _grand;
        private readonly ChaseData _chase;
        private readonly SwingPilot _bolsters;

        // Of its own, because a deck of zone 9 falls.
        private readonly CourseMap _road;
        private readonly bool _shut;
        private readonly string _name;
        private readonly Watched[] _crew = new Watched[CrewRoster.Count];
        private float _wait;
        private float _back;
        private float _nextAt;
        private float _phase;
        private float _swing;
        private int _returns = 2;
        private float _stands = -1f;
        private bool _full;

        public CrewLaneTrial(int zone, LaneStyle style, int index, LaneStay stay = LaneStay.None, bool shut = false)
        {
            _zone = zone;
            _shut = shut;

            _road = shut ? Rig.ShutRoad.Copy() : zone == Road.ZoneCount ? CrewGrandTests.OpenRoad() : Rig.WholeRoad.Copy();
            _style = style;
            _stay = stay;
            _random = new Random((index * 7919) + (zone * 31) + (int)style);
            int level = style == LaneStyle.Floor ? SpeedLadder.FloorLevel(zone) : SpeedLadder.RecommendedLevel(zone);
            var plan = new CrewRunPlan { Run = index + 1, Level = level, Crew = index % 8 == 7 ? 1 : 2, Course = _road, StartZone = zone };
            _game = CrewRuns.Game(plan);
            _presses = new PressPilot(_road, _game.Press);
            _belts = new BeltPilot(_road, _game.Belts);
            _grand = new RunPilot(_game.Course, _game.Dangers, () => _game.Tavi.Level);
            _chase = _road.Data(AreaId.Zone9)?.chase;
            _bolsters = _game.Swing == null ? null : new SwingPilot(_road.Data(AreaId.Zone8).swing, _game.Swing);
            _name = "zone " + zone + " " + style + (stay == LaneStay.None ? "" : " " + stay) + (shut ? " shut" : "") + " run " + index;
            _phase = Share() * 6f;
            _swing = Share() * 1.2f;
            if (style == LaneStyle.Floor && _road.Data(Road.Zone(zone)).fade != null)
            {
                // At that level the fall comes within 3 m of one who keeps to the middle. There is no time for wide bends.
                _swing *= 0.5f;
            }

            _wait = 0.5f + (Share() * 3.5f);
            for (int id = 0; id < _crew.Length; id++)
            {
                _crew[id] = new Watched();
            }
        }

        public List<string> Falls { get; } = new List<string>();

        /// <summary>Gets who came over the arch too late behind a Tavi who stands on the plaza, or not at all.</summary>
        public List<string> Late { get; } = new List<string>();

        /// <summary>Gets who stood on that plaza for long and chose neither the prize nor the gate.</summary>
        public List<string> Idle { get; } = new List<string>();

        /// <summary>Gets the starters who did not reach the next plaza and were not on their way to it at the end either.</summary>
        public List<string> Stranded { get; } = new List<string>();

        /// <summary>Gets how many were behind Tavi on the road when he first came to his place on the plaza; -1 before that.</summary>
        public int Followers { get; private set; } = -1;

        /// <summary>Gets the longest time in Tavi's strip while he is before Belt Town, and from there on. The runs of zone 5 end on the belts.</summary>
        public Record InStrip { get; } = new Record();

        public Record InStripLater { get; } = new Record();

        /// <summary>Gets the same on the hill of zone 9, for whoever crosses his way there too.</summary>
        public Record OnHill { get; } = new Record();

        /// <summary>Gets the same while Tavi is on the road under the bolsters or on the plaza behind it.</summary>
        public Record InStripInYard { get; } = new Record();

        /// <summary>Gets the longest time near him on the same open deck, whatever the side. In zones 4 and 8 the first one there does not count, on the deck of zone 9 those who run in file or on different halves.</summary>
        public Record Beside { get; } = new Record();

        /// <summary>Gets the longest time in one place, drawn, while Tavi runs on.</summary>
        public Record Standing { get; } = new Record();

        /// <summary>Gets the longest time in one place on an open narrow deck on which Tavi is not.</summary>
        public Record OnDeck { get; } = new Record();

        /// <summary>Gets the longest time an unseen eighth body was held back before the arch while Tavi stood on the plaza.</summary>
        public Record Held { get; } = new Record();

        /// <summary>Gets the way that was left to an open edge, as a negative number: the greatest is the nearest.</summary>
        public Record Edge { get; } = new Record { Most = -EdgeLook };

        /// <summary>Gets the same on the road under the bolsters.</summary>
        public Record EdgeInYard { get; } = new Record { Most = -EdgeLook };

        public int MostNear { get; private set; }

        public string WhereNear { get; private set; }

        public int MostDrawn { get; private set; }

        public float InView { get; private set; }

        public float Seconds { get; private set; }

        public bool Arrived { get; private set; }

        private const float EdgeLook = 1.5f;

        // Seconds that his legs need to begin to lean.
        private const float LeanTime = 0.08f;

        public void Play()
        {
            Assert.That(_game.StartAt(_zone), Is.True, _name);
            _grand.Begin();
            _nextAt = _game.Tavi.State.Feet.Z + StopsEvery;

            // Over the plaza and 40 m into the next zone, or up to its shutter, or to the end of the last one. Over a road that falls away he would be
            // too slow at the levels of the zone before it.
            bool last = _zone == Road.ZoneCount;
            AreaData behind = last ? null : _road.Data(Road.Zone(_zone + 1));
            bool ends = behind != null && ((behind.press != null && behind.press.shutter) || (behind.fade != null && behind.fade.sections[0].from < 40f));
            float end = _shut ? _road.ToWorld(Road.Behind(_zone), BeforeShutGate, 0f).Z : last ? _road.ToWorld(AreaId.Zone9, 556f, 0f).Z : _road.ToWorld(Road.Zone(_zone + 1), ends ? -1.5f : 40f, 0f).Z;
            while (_game.Time < Longest && !Arrived)
            {
                RunnerState before = _game.Tavi.State;
                bool plaza = _stay != LaneStay.None && before.Area == Road.Behind(_zone);
                _game.Tick(plaza ? OnPlaza(before) : Lean(before, Next(before)));
                Assert.That(_game.Tavi.State.Mode, Is.Not.EqualTo(RunnerMode.KnockedOut), _name + ": Tavi was hit at " + _game.Tavi.State.Area + " m " + _game.Tavi.State.M);
                Assert.That(_game.Tavi.State.Mode, Is.Not.EqualTo(RunnerMode.Fallen), _name + ": Tavi fell at " + _game.Tavi.State.Area + " m " + _game.Tavi.State.M);
                Watch();
                Arrived = _stay == LaneStay.None ? _game.Tavi.State.Feet.Z > end : _stands > StandsFor;
            }

            for (int id = 0; id < _crew.Length; id++)
            {
                Finish(id);
            }
        }

        // On the line of the road, as lane C1 found it safe, with a swing of up to 1.2 m that never takes him over an edge.
        private RunnerInput Next(in RunnerState tavi)
        {
            _wait -= GameLoop.Step;
            _back -= GameLoop.Step;
            float z = tavi.Feet.Z;
            if (_wait > 0f || _back > 0f)
            {
                _bolsters?.Begin();
            }

            if (_wait > 0f)
            {
                _grand.Begin();
                return default;
            }

            // Under the heads and on the belts nobody stops and nobody turns round, and out of a rest he does not run back.
            if (!InRest(tavi, _back > 0f ? BackRoom : 0f))
            {
                _back = 0f;
            }
            else if (z > _nextAt && _back <= 0f && _style == LaneStyle.Stops)
            {
                _wait = 0.4f + (Share() * 2.5f);
                _nextAt = z + StopsEvery;
                return default;
            }
            else if (z > _nextAt && _back <= 0f && _style == LaneStyle.TurnsBack && InRest(tavi, BackRoom))
            {
                _back = 0.3f + (Share() * 1.6f);
                _nextAt = z + StopsEvery + (Share() * 60f);
            }

            int way = _back > 0f ? -1 : 1;
            if (way < 0)
            {
                // Whatever he had in mind for the next danger is out of date.
                _grand.Begin();
                _wait = tavi.Area == AreaId.Zone9 && _back <= GameLoop.Step ? 0.3f : _wait;
            }

            if (way > 0 && tavi.Area == AreaId.Zone9)
            {
                // Everything of the other zones once more: here he runs as one who plays runs.
                return _grand.Next(tavi, _game.Danger, GameLoop.Step);
            }

            if (way > 0 && _presses.Leads(tavi))
            {
                return UnderPresses(tavi);
            }

            if (way > 0 && tavi.Area == AreaId.Zone6)
            {
                // He follows the lamps, in each lane on another line.
                _belts.Line = _swing * (float)Math.Sin((z * 0.12f) + _phase);
                return _belts.Next(tavi, SpeedLadder.TopSpeed(_game.Tavi.Level));
            }

            if (way > 0 && _bolsters != null && tavi.Area == AreaId.Zone8)
            {
                return UnderBolsters(tavi);
            }

            float speed = (float)Math.Sqrt((tavi.Velocity.X * tavi.Velocity.X) + (tavi.Velocity.Z * tavi.Velocity.Z));
            float look = 0.5f + (0.15f * speed);
            float u = LineAt(z + (way * look));
            float side = -(u - tavi.U);
            return Rig.Push((float)(Math.Atan2(side, way * look) * 180.0 / Math.PI));
        }

        // As one who knows them runs: he waits in the rests, and under each pair he is on another line.
        private RunnerInput UnderPresses(in RunnerState tavi)
        {
            PressData press = _road.Data(AreaId.Zone5).press;
            float m = tavi.Feet.Z - _road.ToWorld(AreaId.Zone5, 0f, 0f).Z;
            int under = PressClock.PairAt(press, m);
            _presses.Line = _swing * (float)Math.Sin(((under >= 0 ? under : PressClock.NextPair(press, m)) * 1.7f) + _phase);
            return _presses.Next(tavi, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        // The same on the road under bolsters: under each group on another line.
        private RunnerInput UnderBolsters(in RunnerState tavi)
        {
            SwingData swing = _road.Data(AreaId.Zone8).swing;
            int under = SwingClock.GroupAt(swing, tavi.M);
            RunnerState beside = tavi;
            beside.U -= _swing * (float)Math.Sin(((under >= 0 ? under : SwingClock.NextGroup(swing, tavi.M)) * 1.7f) + _phase);
            return _bolsters.Next(beside, SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        // Whether nothing hangs over him and no belt carries him, with so much room behind him.
        private bool InRest(in RunnerState tavi, float behind)
        {
            if (tavi.Area == AreaId.Zone9)
            {
                return RestsAt(tavi.M) && RestsAt(tavi.M - behind) && RestsAt(tavi.M + (StopRoom * 2f));
            }

            if (tavi.Area == AreaId.Zone6)
            {
                BeltData belts = _road.Data(AreaId.Zone6).belts;
                return BeltClock.BlockAt(belts, tavi.M) < 0 && BeltClock.BlockAt(belts, tavi.M - behind) < 0 && BeltClock.BlockAt(belts, tavi.M + StopRoom) < 0;
            }

            // Nor on a road that falls away behind him: he stops and turns round on solid ground, and clear of the next stretch.
            FadeData fade = Road.IsZone(tavi.Area) ? _road.Data(tavi.Area).fade : null;
            foreach (FadeSectionData section in fade != null ? fade.sections : Array.Empty<FadeSectionData>())
            {
                if (tavi.M + StopRoom > section.from && tavi.M - behind < section.to)
                {
                    return false;
                }
            }

            SwingData swing = Road.IsZone(tavi.Area) ? _road.Data(tavi.Area).swing : null;
            if (swing != null)
            {
                return SwingClock.GroupAt(swing, tavi.M) < 0 && SwingClock.GroupAt(swing, tavi.M - behind) < 0 && SwingClock.GroupAt(swing, tavi.M + StopRoom) < 0;
            }

            PressData press = tavi.Area == AreaId.Zone5 ? _road.Data(AreaId.Zone5).press : null;
            return press == null || (PressClock.PairAt(press, tavi.M) < 0 && PressClock.PairAt(press, tavi.M - behind) < 0);
        }

        // In zone 9 between the hill and the deck, and on the terrace before the chase.
        private bool RestsAt(float m)
        {
            AreaData zone = _road.Data(AreaId.Zone9);
            bool flat = m > zone.beacons.m[1] && m < zone.beacons.m[3] && PressClock.PairAt(zone.press, m) < 0 && BeltClock.BlockAt(zone.belts, m) < 0;
            return flat || (m >= _chase.from - EndRow && m < _chase.from);
        }

        // He leans into the wind of zone 4 wherever he is and whatever he does, so he never has to wait for a pause.
        private RunnerInput Lean(in RunnerState tavi, in RunnerInput wish)
        {
            WindData wind = tavi.Area == AreaId.Zone4 ? _road.Data(AreaId.Zone4).wind : null;
            return wind == null ? wish : WindLean.Against(wish, WindLean.Drift(wind, _game.Danger, tavi.M, tavi.Velocity.Z, LeanTime), SpeedLadder.TopSpeed(_game.Tavi.Level));
        }

        // To his place on the plaza, and there he stays. Before that he may turn round and push back towards the deck.
        private RunnerInput OnPlaza(in RunnerState tavi)
        {
            BankData key = _road.Data(tavi.Area).bank;
            float m = _stay == LaneStay.Key ? key.m : StandM;
            float u = _stay == LaneStay.Key ? key.u : 0f;
            _wait -= GameLoop.Step;
            _back -= GameLoop.Step;
            if (_back > 0f)
            {
                return Rig.Push(180f);
            }

            float du = u - tavi.U;
            float dm = m - tavi.M;
            float far = (float)Math.Sqrt((du * du) + (dm * dm));
            if (far > 0.4f)
            {
                float share = Math.Min(1f, far / 2f) / far;
                return new RunnerInput { MoveX = -du * share, MoveZ = dm * share };
            }

            if (Followers < 0)
            {
                Followers = NoteFollowers();
            }

            if (_stay == LaneStay.Returns && _returns > 0)
            {
                _returns--;
                _back = 0.8f + (Share() * 2f);
                return default;
            }

            if (_stands < 0f)
            {
                _stands = 0f;
                NoteFollowers();
            }

            return default;
        }

        private float LineAt(float z)
        {
            AreaId area = _road.AreaAt(z);
            _road.ToRoad(area, 0f, z, out float m, out _);
            if (Road.IsPlaza(area))
            {
                return m > 10f ? -1f : 0f;
            }

            float u = _road.CentreU(area, m) + (_swing * (float)Math.Sin((z * 0.12f) + _phase));
            foreach (PartData part in _road.Data(area).parts)
            {
                int row = (int)((m - part.m[0]) / 2f);
                for (int i = row - 1; m >= part.m[0] && m < part.m[1] && i <= row + 1; i++)
                {
                    char letter = i >= 0 && i < part.rows.Length ? part.rows[i] : 'A';
                    u = letter == 'p' ? _road.CentreU(area, m) - 1f : letter == 'q' ? _road.CentreU(area, m) + 1f : u;
                }
            }

            return u;
        }

        // Everybody who is on the road behind him has to come: as fast as it runs, and a little time for the way round the others.
        private int NoteFollowers()
        {
            int count = 0;
            float arch = _road.ToWorld(Road.Behind(_zone), 0f, 0f).Z;
            for (int id = 0; id < _crew.Length; id++)
            {
                float z = _game.Crew.Crew[id].State.Feet.Z;
                if (_game.Crew.PlaceOf(id) == CrewPlace.Road && !_game.Crew.IsKnockedOut(id) && z < arch)
                {
                    _crew[id].Due = ((arch - z) / SpeedLadder.TopSpeed(_game.Crew.LevelOf(id))) + Spare + (_zone == 8 ? NextOpening : 0f);
                    count++;
                }
            }

            return count;
        }

        private void Watch()
        {
            RunnerState tavi = _game.Tavi.State;

            // In the chase he is alone with Klonk.
            bool chased = tavi.Area == AreaId.Zone9 && tavi.M >= _chase.from;
            Seconds += chased ? 0f : GameLoop.Step;
            _stands += _stands >= 0f ? GameLoop.Step : 0f;
            int near = 0;
            int drawn = 0;
            bool seen = false;
            bool narrow = IsNarrow(tavi);
            _full = _game.Crew.Crew.Count(view => view.Drawn) >= MostBodies;
            for (int id = 0; id < _crew.Length; id++)
            {
                CrewView view = _game.Crew.Crew[id];
                if (_game.Crew.PlaceOf(id) == CrewPlace.Away)
                {
                    _crew[id].Leaves();
                    continue;
                }

                drawn += view.Drawn ? 1 : 0;
                seen |= view.Drawn && CrewSight.InView(tavi, _game.ViewYaw, view.State);
                near += narrow && IsNarrow(view.State) && Math.Abs(view.State.Feet.Z - tavi.Feet.Z) < NearHim ? 1 : 0;
                WatchOne(id, view, tavi);
            }

            InView += seen && !chased ? GameLoop.Step : 0f;
            MostDrawn = Math.Max(MostDrawn, drawn);
            if (near > MostNear)
            {
                MostNear = near;
                WhereNear = Everybody(tavi);
            }
        }

        private void WatchOne(int id, in CrewView view, in RunnerState tavi)
        {
            Watched it = _crew[id];
            RunnerState state = view.State;
            string Here() => Where(id, _game.Crew.Crew[id].State, _game.Tavi.State);
            CrewPart card = it.Card;

            // A danger takes a bar and the card, and only in the next step it is thrown.
            bool hit = _game.Crew.BarsOf(id) < it.Bars;
            it.Bars = _game.Crew.BarsOf(id);
            it.Card = hit ? card : _game.Crew.BrainOf(id).Part;
            it.Column = !state.Grounded ? it.Column : state.Area == AreaId.Zone4 ? _game.Wind.ColumnAt(state.M) + 1 : 0;
            if ((state.Mode == RunnerMode.Fallen || (state.Mode == RunnerMode.KnockedOut && state.Area >= AreaId.Zone5)) && !it.Fell)
            {
                it.Fell = true;
                if (!ByCard(id, card))
                {
                    Falls.Add(Here());
                }
            }

            // Below the deck it is in nobody's way any more.
            bool onTop = state.Feet.Y > _road.RoadY(state.Feet.Z) - Sunk;

            // While seven are drawn an eighth body, which nobody sees, is held back behind Tavi, here as in zones 1 to 3. That time is not its own.
            bool held = _full && !view.Drawn && (state.Velocity.X * state.Velocity.X) + (state.Velocity.Z * state.Velocity.Z) < Still;
            Held.Note(ref it.Held, held && _stands >= 0f && it.Due > 0f && !it.Reached, Here);
            it.Due += held && it.Due > 0f ? GameLoop.Step : 0f;
            it.Starter |= _game.Crew.Starters.Contains(id);
            it.Reached |= state.Feet.Z >= _road.ToWorld(Road.Zone(_zone), _road.LengthOf(Road.Zone(_zone)) - (_zone == Road.ZoneCount ? _road.LengthOf(AreaId.Zone9) - _chase.from + EndRow : 0f), 0f).Z;
            if (it.Due > 0f)
            {
                it.OnPlaza = state.Area == Road.Behind(_zone) ? it.OnPlaza + GameLoop.Step : it.OnPlaza;
                if (!it.Reached && !it.Late && _stands > it.Due)
                {
                    it.Late = true;
                    Late.Add(Here());
                }
            }

            // When he has banked they come to him: his run is over. On the hill both change lanes again and again, as on the one of zone 3: there
            // only who stands before him counts.
            bool climbs = tavi.Area == AreaId.Zone9 && tavi.M < _road.Data(AreaId.Zone9).beacons.m[1];
            bool stands = Math.Abs(state.Velocity.Z) < Still && Math.Abs(state.Velocity.X) < Still;
            bool way = view.Drawn && onTop && ((stands && state.Feet.Z > tavi.Feet.Z) || !climbs) && _game.Rules.Phase != RunPhase.Result && CrewSight.InStrip(tavi, state, _road);
            OnHill.Note(ref it.OnHill, climbs && view.Drawn && CrewSight.InStrip(tavi, state, _road), Here);
            Record strip = tavi.Area == AreaId.Zone8 || tavi.Area == AreaId.Plaza8 ? InStripInYard : tavi.Area >= AreaId.Zone6 ? InStripLater : InStrip;
            strip.Note(ref it.InStrip, way, Here);
            int deck = DeckOf(state);
            bool beside = onTop && IsBeside(view, tavi);
            Beside.Note(ref it.Beside, beside && IsCrowd(state, tavi), Here);

            // Whom the wind blows off by its card comes to the edge, of course.
            if (view.Drawn && deck >= 0 && state.Grounded && _game.Crew.StateOf(id) != CrewState.Slip && !ByCard(id, card))
            {
                (state.Area == AreaId.Zone8 ? EdgeInYard : Edge).Note(-ToEdge(state), Here);
            }

            // Who warms up behind the next gate has a place of its own there, and so has everybody at the end of the last road.
            bool runs = _game.Crew.BrainOf(id).Task == CrewTask.Race && !(_zone == Road.ZoneCount && it.Reached);
            float dx = state.Feet.X - it.X, dz = state.Feet.Z - it.Z;
            if (!runs || (dx * dx) + (dz * dz) > SamePlace * SamePlace)
            {
                it.X = state.Feet.X;
                it.Z = state.Feet.Z;
                it.Standing = 0f;
                it.OnDeck = 0f;
                it.StoodFor = 0f;
                return;
            }

            it.StoodFor += GameLoop.Step;
            if (view.Drawn && Math.Abs(tavi.Velocity.Z) > Still)
            {
                // While he runs on. When he turns round and runs back, whoever waits for him begins to wait anew.
                Standing.Note(ref it.Standing, tavi.Velocity.Z > 0f, Here);
            }

            // On the deck of zone 9 one waits before the first bolsters until he comes, as long as he takes: there it counts only behind him.
            if (deck >= 0 && deck != DeckOf(tavi) && !held && (state.Area != AreaId.Zone9 || state.Feet.Z < tavi.Feet.Z))
            {
                OnDeck.Note(ref it.OnDeck, true, Here);
            }
        }

        // Whether the wind may take it off the deck there, in the column of its card or in a later one; and a press or a roller, from the pair or
        // the block of its card on.
        private bool ByCard(int id, in CrewPart before)
        {
            CrewPart part = _game.Crew.BrainOf(id).Part;
            RunnerState state = _game.Crew.Crew[id].State;
            if (part.Zone == 9 && state.Area == AreaId.Zone9)
            {
                // Whoever is hit there forgets its card in the same step.
                return CrewGrandRun.IsItsDanger(_road.Data(AreaId.Zone9), before.Zone == 9 ? before : part, state.M);
            }

            if (part.Zone == 6 && state.Area == AreaId.Zone6)
            {
                return part.Slip == Slip.Roller && state.M > _road.Data(AreaId.Zone6).belts.blocks[part.SlipAt - 1].m - 1f;
            }

            if (part.Zone == 7 && state.Area == AreaId.Zone7)
            {
                return part.Slip != Slip.None && state.M > part.SlipAt - SlipBefore;
            }

            if (part.Zone == 8 && state.Area == AreaId.Zone8)
            {
                return part.Slip != Slip.None && state.M > _road.Data(AreaId.Zone8).swing.groups[part.SlipAt - 1].from - 1f;
            }

            if (part.Zone == 5 && state.Area == AreaId.Zone5)
            {
                return part.Slip != Slip.None && state.M > PressClock.StartOf(_road.Data(AreaId.Zone5).press, part.SlipAt - 1) - 1f;
            }

            return part.Zone == 4 && part.Slip != Slip.None && _crew[id].Column >= part.SlipAt;
        }

        private bool IsBeside(in CrewView view, in RunnerState tavi)
        {
            float ahead = view.State.Feet.Z - tavi.Feet.Z;
            int deck = DeckOf(view.State);
            float most = Road.IsZone(tavi.Area) && _road.Data(tavi.Area).fade != null ? BesideOnFade : BesideAhead;
            return view.Drawn && deck >= 0 && deck == DeckOf(tavi) && ahead > -BesideBehind && ahead < most;
        }

        // In the alley and under the bolsters one may be beside him, on the other half of the deck. A second one has no room there. On the deck of
        // zone 9 nobody can fall back, because its rows go down behind him: there one may be on each half, and two on one half when they run in file.
        private bool IsCrowd(in RunnerState state, in RunnerState tavi)
        {
            bool halves = state.Area == AreaId.Zone9;
            int most = halves || state.Area == AreaId.Zone4 || state.Area == AreaId.Zone8 ? 1 : 0;
            int count = 0;
            for (int id = 0; id < _crew.Length; id++)
            {
                CrewView one = _game.Crew.Crew[id];
                bool there = _game.Crew.PlaceOf(id) != CrewPlace.Away && IsBeside(one, tavi);
                count += there && (!halves || (one.State.U * state.U > 0f && Math.Abs(one.State.M - state.M) < InFile)) ? 1 : 0;
            }

            return count > most;
        }

        private void Finish(int id)
        {
            Watched it = _crew[id];
            CrewPlace place = _game.Crew.PlaceOf(id);
            RunnerState state = _game.Crew.Crew[id].State;
            if (it.Starter && !it.Reached && !it.Fell && it.StoodFor > (state.Area == AreaId.Zone8 ? StandsInRest : StandsAtEnd))
            {
                // The director takes away whom Tavi has left far behind. Then the last thing it did counts. In a rest before the bolsters it may wait
                // for the next opening: they come every 2.1 s.
                Stranded.Add(Where(id, state, _game.Tavi.State) + (place == CrewPlace.Away ? ", taken away" : ""));
            }

            bool chose = _game.Crew.ChoiceOf(id) != PlazaChoice.None || _game.Crew.BrainOf(id).Task == CrewTask.Cheer;
            if (it.OnPlaza > CrewRuns.ChoosesWithin && !chose)
            {
                Idle.Add(Where(id, state, _game.Tavi.State));
            }
        }

        private bool IsNarrow(in RunnerState state)
        {
            return Road.IsZone(state.Area) && _road.TryWidth(state.Area, state.M, out _, out float half) && half < 3.5f;
        }

        // A number for each open deck of 5 and 6 m, -1 anywhere else.
        private int DeckOf(in RunnerState state)
        {
            PartData[] parts = Road.IsZone(state.Area) ? _road.Data(state.Area).parts : null;
            for (int i = 0; parts != null && i < parts.Length; i++)
            {
                if (parts[i].open && parts[i].width < 7f && state.M >= parts[i].m[0] && state.M < parts[i].m[1])
                {
                    return ((int)state.Area * 100) + i;
                }
            }

            return -1;
        }

        // Metres of ground beside it on the side where there is less: the edge of the deck or of a hole.
        private float ToEdge(in RunnerState state)
        {
            for (float far = 0.05f; far < EdgeLook; far += 0.05f)
            {
                if (!_road.TryGround(state.Feet.X + far, state.Feet.Z, out _) || !_road.TryGround(state.Feet.X - far, state.Feet.Z, out _))
                {
                    return far;
                }
            }

            return EdgeLook;
        }

        private string Where(int id, in RunnerState state, in RunnerState tavi)
        {
            return _name + " at " + _game.Time.ToString("0.0") + " s: " + _game.Crew.Roster[id].name + " " + _game.Crew.StateOf(id) + " " + state.Area + " m " + state.M.ToString("0.0")
                + " u " + state.U.ToString("0.00") + ", " + (state.Feet.Z - tavi.Feet.Z).ToString("0.0") + " m before Tavi at " + tavi.Area + " m " + tavi.M.ToString("0.0") + " u "
                + tavi.U.ToString("0.00") + " with " + tavi.Velocity.Z.ToString("0.0") + " m/s";
        }

        private string Everybody(in RunnerState tavi)
        {
            string text = "";
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                text += _game.Crew.PlaceOf(id) != CrewPlace.Away ? Where(id, _game.Crew.Crew[id].State, tavi) + "\n" : "";
            }

            return text;
        }

        private float Share()
        {
            return (float)_random.NextDouble();
        }

        /// <summary>The greatest number of its kind in a run, and where it was measured.</summary>
        public sealed class Record
        {
            public float Most { get; set; }

            public string Where { get; private set; }

            public void Note(float value, Func<string> where)
            {
                if (value > Most)
                {
                    Most = value;
                    Where = where();
                }
            }

            public void Note(ref float time, bool goesOn, Func<string> where)
            {
                time = goesOn ? time + GameLoop.Step : 0f;
                Note(time, where);
            }
        }

        // What the watcher keeps about one co-player.
        private sealed class Watched
        {
            // Number of the wind column in which it had ground under its feet for the last time; 0 outside of them.
            public int Column;
            public bool Starter, Reached, Fell, Late;
            public float Due, OnPlaza;
            public float InStrip, OnHill, Beside, Held;
            public float X, Z, StoodFor, Standing, OnDeck;

            // Its bars, and its card before a hit.
            public int Bars;
            public CrewPart Card;

            public void Leaves()
            {
                InStrip = 0f;
                OnHill = 0f;
                Beside = 0f;
                Standing = 0f;
                OnDeck = 0f;
                Due = 0f;
            }
        }
    }
}
