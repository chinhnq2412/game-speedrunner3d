using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A zone that brings back the dangers of others, one beat after the other. Each is played by the rules of the zone it comes from, and the data say
    /// where it lies: here is only what tells the beats apart. AI_CO_PLAYERS.md section 8 and the list of zone 9.
    /// </content>
    public sealed partial class CrewBrain
    {
        // A deck that falls under bolsters. Whoever does not go onto it stands so far from its edge; the others stand on it only before the first group.
        private const float OffDeck = 1f;

        // Beside Tavi one still comes along onto it, up to so far behind him and so far before him.
        private const float ComesAlong = 1.5f, RunsBefore = 8f, StillOutruns = 7f;

        // Who stops with no more than its toes over the edge of the deck is not on it: it goes back when the rows fall.
        private const float ToesOver = 0.5f;

        // Two on the same line of that deck: so far apart, and from so near on the second one looks at the first.
        private const float MateGap = 3.8f, MateWithin = 14f;

        // There he sees a mistake from farther off: he does not stop anywhere on it.
        private const float SeesOnDeck = 28f;

        // So many stay before him on the belts while he stands, after so many seconds.
        private const int StayOnBelts = 2;
        private const float StandsLong = 2f;

        // On which pairs, blocks or groups of its beat the mistake may be, by the number of the beat: the first and the last one. Before the first pair it
        // would have to stand on the crest, where Tavi cannot see it yet, and the first group swings only as he comes.
        private static readonly int[] FirstSlip = { 0, 1, 2, 1, 2 }, LastSlip = { 0, 1, 3, 2, 2 };

        // So much of his speed he loses in one thought when he stops, and not when he only waits for a moment to run in.
        private const float Brakes = 3f;

        // One who has stood in a rest for so many seconds may do it in the next one too: so many of those there wait until he is with them.
        private const float RestsLong = 5f;

        // The deck is 3 m wide on each side of its middle.
        private const float StillFar = 10f, OffEdge = 2.35f;
        private const int WaitThere = 2;

        private readonly HillBeat[] _hills;
        private readonly WindData[] _winds = new WindData[Road.ZoneCount + 1];

        // What a card with Slip.Again means in each beat, by the number of the beat.
        private readonly Slip[] _slipOfBeat = new Slip[5];
        private HillBeat _hill;
        private float _hisLastSpeed;
        private bool _heBrakes, _heRested;

        /// <summary>A danger has had it. It goes on from a beacon, and the mistake of its card is behind it.</summary>
        internal void ForgetsMistake()
        {
            _part.Slip = Slip.None;
            _part.SlipAt = 0;
            _slipAt = 0;
            _slips = false;
        }

        /// <summary>The danger before it begins anew: it has not set off for it any more.</summary>
        internal void LooksAnew()
        {
            _setsOff = -1;
        }

        private void NoteBeats(CourseMap map)
        {
            for (int zone = 1; zone < _winds.Length; zone++)
            {
                WindData wind = map.Data(Road.Zone(zone))?.wind;
                _winds[zone] = wind != null && wind.push != null && wind.push.Length > 0 ? wind : null;
            }

            for (int beat = 1; beat < _slipOfBeat.Length; beat++)
            {
                _slipOfBeat[beat] = (Slip)Enum.Parse(typeof(Slip), _member.slips[BeatRoad.ZoneOfBeat(beat) - 1], true);
            }
        }

        // The card of a zone with beats names the beat. The mistake is the one that it makes in the zone which this beat brings back.
        private CrewPart InBeat(CrewPart part)
        {
            if (part.Slip == Slip.Again)
            {
                int beat = part.SlipAt;
                part.Slip = _slipOfBeat[beat];
                part.SlipAt = FirstSlip[beat] + (int)(part.Dice * (LastSlip[beat] - FirstSlip[beat] + 1));
            }

            return part;
        }

        // In a zone with beats there are two rollers, and it is before Tavi from the start: it waits until he is near enough to see its mistake.
        private bool WaitsWithCard(AreaId zone, in RunnerState tavi, int roller)
        {
            return _hills[Road.NumberOf(zone)] != null && roller >= 0 && roller == _slipAt - 1 && OnRoad(tavi) && _ahead > SeesRollTo;
        }

        // The z of m 0 for the dangers of a zone. Behind a hill it is not where the zone begins: its metres are longer on the way up than on the map.
        private float ZeroOf(AreaId zone, float from)
        {
            return _hills[Road.NumberOf(zone)] == null ? _map.ToWorld(zone, 0f, 0f).Z : _map.ToWorld(zone, from, 0f).Z - from;
        }

        // The hill on which somebody is, or null.
        private HillBeat HillAt(in RunnerState runner)
        {
            HillBeat hill = Road.IsZone(runner.Area) && runner.Area <= Road.Zone(Road.ZoneCount) ? _hills[Road.NumberOf(runner.Area)] : null;
            return hill != null && hill.Holds(runner.M) ? hill : null;
        }

        private bool OnThisHill(in RunnerState runner)
        {
            return HillAt(runner) == _hill;
        }

        // Up to the crest, and behind it until it is about as near to the middle as the road there is wide: the heads are so near that it has to think
        // of them at once.
        private bool Climbs(in RunnerState self)
        {
            HillBeat hill = HillAt(self);
            return hill != null && (!hill.GoesOn || self.M < hill.Data.ramp.to || Math.Abs(self.U) > HallEdge + PlaceSlack);
        }

        // From the middle to where a runner on the crest keeps clear of the corner behind it.
        private float TopHalf(HillBeat hill)
        {
            float half = 0f;
            bool beat = hill.GoesOn && _map.TryWidth(hill.Area, hill.Data.length, out _, out half);
            return (beat ? half - CourseMap.RunnerRadius : ArchHalf(hill.Data)) - RoadSide;
        }

        // The presses that count where it is: behind a shutter those of the whole road, else from the rest before the first pair to the end of the last one.
        private PressData PressesHere(in RunnerState self)
        {
            PressData press = PressesAt(_map, self.Area);
            if (press == null || press.shutter)
            {
                return press;
            }

            float end = PressClock.StartOf(press, press.count - 1) + press.length + CourseMap.RunnerRadius;
            return self.M >= BeatRoad.RestBeforePresses(_map.Data(self.Area)) - (BehindHeads * 2f) && self.M < end ? press : null;
        }

        // The bolsters that count where it is: those of the whole road, else from the rest before the first group to the end of their deck.
        private SwingData SwingsHere(in RunnerState self)
        {
            SwingData swing = SwingsAt(_map, self.Area);
            if (swing == null || _hills[Road.NumberOf(self.Area)] == null)
            {
                return swing;
            }

            AreaData zone = _map.Data(self.Area);
            return self.M >= BeatRoad.RestBeforeSwings(zone) && self.M < zone.fade.sections[0].to ? swing : null;
        }

        // ---- a deck that falls under bolsters

        // That deck, for whoever is on the road that leads over it; null on every other one.
        private FadeSectionData DeckAt(in RunnerState self)
        {
            bool beats = Road.IsZone(self.Area) && _hills[Road.NumberOf(self.Area)] != null;
            return beats && _map.FadeOf(self.Area) != null ? _map.Data(self.Area).fade.sections[0] : null;
        }

        private bool IsDeckAwake(in RunnerState self)
        {
            return _map.FadeOf(self.Area).IsAwake(0);
        }

        // Whether it does not go now, whatever the bolsters do. They stand until Tavi leaves his beacon, and nobody gets under them. Once he is on the
        // deck, nobody comes onto it behind him.
        private bool StaysOffDeck(in RunnerState self, in RunnerState tavi)
        {
            FadeSectionData deck = DeckAt(self);
            if (deck == null)
            {
                return false;
            }

            return (_danger.SwingTime <= 0.0 && !RunsInWithHim(self, tavi)) || (self.M < deck.from + ToesOver && IsDeckAwake(self) && !ComesOntoDeck(self, tavi));
        }

        // Whether its mistake may still come in this opening: then it does not run through before. When he is there before the pads close, it runs with the
        // others: there is no second opening for it, as the rows fall behind him.
        private bool KeepsForMistake(in RunnerState self, in RunnerState tavi, SwingData swing, int group, float way, float his)
        {
            float there = PressWay.SecondsFor(way, self.Velocity.Z, _top), left = swing.groups[group].from - his;
            SwingPhase then = PhaseIn(swing, group, there);
            if (DeckAt(self) == null || _part.Slip != Slip.Early || !OnRoad(tavi) || left <= 0f || then.Blocked)
            {
                return false;
            }

            float eta = PressWay.SecondsFor(left, Math.Max(0f, tavi.Velocity.Z), Math.Max(_taviTop, SlowerMate * _top));
            return tavi.Velocity.Z < HeRuns || eta > there + (then.ClosesIn / Pace) + HeIsLate;
        }

        // Beside him, as one of the three who may be near him. Whoever stands loses ground to him until it is as fast as he is. And whoever could not stop
        // before the edge any more runs on: the rows begin to fall a second behind him.
        private bool ComesOntoDeck(in RunnerState self, in RunnerState tavi)
        {
            float gains = Math.Max(0f, tavi.Velocity.Z - self.Velocity.Z);

            // Who only steps about near the edge can still stop. The way takes the push of the ground and half a thought.
            float stops = (self.Velocity.Z * self.Velocity.Z / (2f * KitDefaults.GroundAcceleration)) + (self.Velocity.Z * Thought * 0.5f);
            bool late = self.Velocity.Z > StandingSpeed && self.M + stops > DeckAt(self).from && _ahead > -StillOutruns;
            return OnRoad(tavi) && MayBeNear && (late || _ahead > (gains * gains / (2f * KitDefaults.GroundAcceleration)) - ComesAlong);
        }

        // He runs, and will be past his beacon before it comes to the first group: the bolsters swing by then.
        private bool RunsInWithHim(in RunnerState self, in RunnerState tavi)
        {
            return ComesOntoDeck(self, tavi) && _ahead < RunsBefore && tavi.Velocity.Z > HeRuns && self.Velocity.Z > HeRuns && self.M - _ahead > BeatRoad.RestBeforeSwings(_map.Data(self.Area));
        }

        // Whether it goes with the opening in which it comes to a group in so many seconds, while he runs. The first two stand on the deck and run
        // before him. Of those on solid ground only the one beside him comes along: behind him the rows fall. Once they fall nobody waits before the
        // first group any more, and whoever is there and cannot come to it on them goes back.
        private bool GoesOverDeck(in RunnerState self, in RunnerState tavi, SwingData swing, int group, float seconds, float his)
        {
            bool awake = IsDeckAwake(self), on = self.M >= DeckAt(self).from + (awake ? ToesOver : 0f);
            if (!awake)
            {
                return seconds > HeGoesIn(tavi, swing, group, his) - BeforeHim && (on || group > 0 || ComesOntoDeck(self, tavi));
            }

            float front = _map.FadeOf(self.Area).FrontOf(0) + (_map.Data(self.Area).fade.speed * seconds * Pace);
            return group > 0 || ((on || ComesOntoDeck(self, tavi)) && front < swing.groups[group].from - OffDeck);
        }

        // Before a group of that deck somebody may still wait for the opening for which this one comes in full run, or has only just set off. It brakes
        // behind it, as long as it is not under the bolsters itself, and both run through in file.
        private float ShareBehindMate(in RunnerState self)
        {
            FadeSectionData deck = DeckAt(self);
            if (deck == null || self.M < deck.from - MateWithin || self.M >= deck.to || SwingClock.GroupAt(_map.Data(self.Area).swing, self.M) >= 0)
            {
                return 1f;
            }

            float share = 1f;
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                float before = mate.Feet.Z - self.Feet.Z;
                if (i == _part.Id || !_crew[i].Drawn || mate.Mode != RunnerMode.Run || self.M + before < deck.from || before <= 0f || before > MateWithin || Math.Abs(mate.U - self.U) >= SideSpace)
                {
                    continue;
                }

                float room = Math.Max(0f, before - MateGap - (Math.Max(0f, self.Velocity.Z - mate.Velocity.Z) * Thought));
                float speed = (float)Math.Sqrt((mate.Velocity.Z * mate.Velocity.Z) + (2f * KitDefaults.GroundAcceleration * room));
                share = Math.Min(share, speed / _top);
            }

            return share;
        }

        // The rows of places before a group. On a deck that falls only two stand, before the first group; the others stay in the rest before it.
        private float RowBefore(in RunnerState self, SwingGroupData next, int group, int row)
        {
            FadeSectionData deck = DeckAt(self);
            return deck == null ? next.from - BeforeGroup - (row * RowStep) : group > 0 ? next.from - BeforeGroup - (row * MateGap)
                : row > 0 ? deck.from - BeforeGroup - ((row - 1) * RowStep) : next.from - BeforeGroup;
        }

        // The last place before a group: off its pads, and off a deck that falls, or will do so before anybody can be over it.
        private float LastPlace(in RunnerState self, in RunnerState tavi, SwingGroupData next)
        {
            FadeSectionData deck = next == _map.Data(self.Area).swing.groups[0] ? DeckAt(self) : null;
            bool shut = deck != null && (IsDeckAwake(self) || (self.M < deck.from && OnRoad(tavi) && _danger.SwingTime > 0.0 && tavi.Velocity.Z > HeRuns));
            return shut ? deck.from - OffDeck : next.from - OffGroup;
        }

        /// <summary>A new run begins, in which he stands: that is not as if he had braked.</summary>
        internal void ForgetsHisSpeed()
        {
            _hisLastSpeed = 0f;
            _heBrakes = false;
        }

        private void WatchHisSpeed(in RunnerState tavi)
        {
            _heBrakes = tavi.Velocity.Z < _hisLastSpeed - Brakes || (_heBrakes && tavi.Velocity.Z < HeRuns);
            _hisLastSpeed = tavi.Velocity.Z;
            _heRested |= _taviStands > RestsLong && Road.IsZone(tavi.Area) && _hills[Road.NumberOf(tavi.Area)] != null;
        }

        // How far beside the middle it stands on the deck of this zone while he is still far: there is time to go farther out when he is near.
        private float EdgeBefore(in RunnerState self)
        {
            return DeckAt(self) != null && _ahead > StillFar ? OffEdge : float.MaxValue;
        }

        // The seconds that it has stood in this rest. In a zone with beats those before he came do not count: it may have waited for long for him.
        private float StaysWithHim(AreaId zone, bool here)
        {
            return here && Road.IsZone(zone) && _hills[Road.NumberOf(zone)] != null ? Math.Min(_stays, _taviStands) : _stays;
        }

        // Whether it stays in the rest that he comes to next, as one of the two who are nearest to him there.
        private bool KeepsCompany(in RunnerState self, PressData press, float his, float rest)
        {
            if (!_heRested || his >= rest || his < rest - press.every || _slipAt != 0)
            {
                return false;
            }

            int nearer = 0;
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState mate = _crew[i].State;
                float behind = self.Feet.Z - mate.Feet.Z;
                bool there = i != _part.Id && _crew[i].Drawn && mate.Mode == RunnerMode.Run && behind < press.length && behind > -press.length && self.M - behind > rest;
                nearer += there && (behind > SameRow || (behind > -SameRow && i < _part.Id)) ? 1 : 0;
            }

            return nearer < WaitThere;
        }

        // In a zone with beats he is alone for long when all run on in the moment in which he stops: whoever can still stop too stays with him.
        private bool StopsInRest(AreaId zone)
        {
            return Road.IsZone(zone) && _hills[Road.NumberOf(zone)] != null && _heBrakes;
        }

        // In a zone with beats Tavi can stand for long in the short rest before the belts, where nobody waits. The two nearest before him do not go on
        // meanwhile: they run on the spot where he sees them.
        private bool StaysOnBelts(in RunnerState self, int nearer)
        {
            return _hills[Road.NumberOf(self.Area)] != null && nearer < StayOnBelts && _taviStands > StandsLong && _ahead < BesideFrom;
        }

        // Whether Tavi comes to the rest before a pair: he is under the pair before it, or as near when none is there.
        private static bool ComesToRest(PressData press, int pair, float his, float rest)
        {
            return pair > 0 ? PressClock.PairAt(press, his) == pair - 1 : his < rest && his >= rest - press.length;
        }

        private WindData WindAt(in RunnerState runner)
        {
            return Road.IsZone(runner.Area) && runner.Area <= Road.Zone(Road.ZoneCount) ? _winds[Road.NumberOf(runner.Area)] : null;
        }
    }
}
