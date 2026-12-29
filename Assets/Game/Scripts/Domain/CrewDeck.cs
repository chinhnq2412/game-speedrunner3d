using System;
using System.Collections.Generic;

namespace SpeedRunner.Domain
{
    /// <summary>Place of a co-player in the start of a zone.</summary>
    public enum CrewRole
    {
        /// <summary>Far in front.</summary>
        Front,

        /// <summary>Beside Tavi.</summary>
        Pace,

        /// <summary>Just behind Tavi in zone 1, just ahead in the others.</summary>
        Quick,

        /// <summary>One second behind.</summary>
        Chase,

        /// <summary>Two seconds behind.</summary>
        Fifth,

        /// <summary>Comes in when the road is empty. It is not in the race and draws no mistake card.</summary>
        Later
    }

    /// <summary>The mistake on a card. It changes what the brain does with stick and button; the motor and the danger do the rest.</summary>
    public enum Slip
    {
        /// <summary>No mistake.</summary>
        None,

        /// <summary>Zone 1: runs off the lip without a jump.</summary>
        Lip,

        /// <summary>Zone 1: jumps a little too early and misses the far edge by a hand's width.</summary>
        Edge,

        /// <summary>Zone 1: jumps far too early. Zone 3: moves before the row has passed. Zone 8: goes one beat too early.</summary>
        Early,

        /// <summary>Zone 2: stands and stares inside the ring.</summary>
        Stare,

        /// <summary>Zone 2: goes too close to the landing.</summary>
        Close,

        /// <summary>Zone 3: stays in its lane.</summary>
        Stay,

        /// <summary>Zone 3: chooses the far lane and is late.</summary>
        Late,

        /// <summary>Zone 4: stops in a wind column to wave and forgets to lean.</summary>
        Wave,

        /// <summary>Zone 4: weaves from side to side, and the last swing ends over the edge.</summary>
        Weave,

        /// <summary>Zone 5: goes when the head already shakes, and is late.</summary>
        Shake,

        /// <summary>Zone 5: stops under a press and looks up at the head.</summary>
        LookUp,

        /// <summary>Zone 6: jumps late over the roller.</summary>
        Roller,

        /// <summary>Zone 7: turns round to look and steps back over the edge.</summary>
        TurnRound,

        /// <summary>Zone 7: takes the wide line in a bend, over the edge.</summary>
        Wide,

        /// <summary>Zone 8: stops under the swing.</summary>
        Under,

        /// <summary>Zone 9: the mistake it makes in the zone that this beat brings back.</summary>
        Again
    }

    /// <summary>What was drawn for one co-player before a zone began.</summary>
    public struct CrewPart
    {
        /// <summary>Number of the character, number of its form of the day, and number of the zone.</summary>
        public int Id, Form, Zone;

        /// <summary>Place in the start.</summary>
        public CrewRole Role;

        /// <summary>Mistake, and number of the gap, box or leg where it happens (from 1).</summary>
        public Slip Slip;

        /// <summary>Number of the danger for the mistake, from 1; in zone 7 the metre.</summary>
        public int SlipAt;

        /// <summary>Lets one ring (zone 2) or one opening (zones 4, 5 and 8) pass before it goes.</summary>
        public bool LetsOnePass;

        /// <summary>A share from 0 to 1 for small differences: where it waits, when it decides.</summary>
        public float Dice;
    }

    /// <summary>The line-up of a run with everything that was drawn for it.</summary>
    public sealed class CrewDraw
    {
        /// <summary>Gets the number of the run.</summary>
        public int Run { get; internal set; }

        /// <summary>Gets whether this is the fixed cast of the first visits.</summary>
        public bool Fixed { get; internal set; }

        /// <summary>Gets the five starters in the order front, pace, quick, chase, fifth.</summary>
        public int[] Starters { get; } = new int[CrewRoster.Starters];

        /// <summary>Gets the parts of the starters in the same order.</summary>
        public CrewPart[] Parts { get; } = new CrewPart[CrewRoster.Starters];

        /// <summary>Gets the number of starters with a mistake card.</summary>
        public int Failures { get; internal set; }
    }

    /// <summary>
    /// Everything uncertain about the crew, drawn from the number of the run before it starts. AI_CO_PLAYERS.md section 11.
    /// Every character has a deck of ten cards; the deck is used up before it is shuffled again. When a rule forbids the card on
    /// top, it changes places with a later card of the same deck, so the count of a deck is always exact.
    /// </summary>
    public sealed class CrewDeck
    {
        private const int Lineups = 64;

        // Runs are drawn in blocks. A block that ends in a corner, where no line-up keeps every rule, is drawn again.
        private const int BlockLength = 20;
        private const int BlockTries = 200;
        private const int TrySeed = 86028121;
        private const int GateSeed = 104729;

        // A deck keeps at least this many clean cards for the runs that have to be clean.
        private const int SpareCards = 2;

        private readonly CrewRoster _roster;
        private readonly int[] _cast;
        private readonly int _fixedRuns;
        private readonly int _waiter;
        private readonly int _fallGap;
        private readonly bool[][] _cards = new bool[CrewRoster.Count][];
        private readonly int[] _top = new int[CrewRoster.Count];
        private readonly int[] _satOut = new int[CrewRoster.Count];
        private readonly int[] _scratch = new int[CrewRoster.Count];
        private readonly CrewDraw[] _block = new CrewDraw[BlockLength];
        private readonly bool[][] _savedCards = new bool[CrewRoster.Count][];
        private readonly int[] _savedTop = new int[CrewRoster.Count];
        private readonly int[] _savedSatOut = new int[CrewRoster.Count];

        // Co-players come in while the game runs, where nothing may be created.
        private readonly XorShift _later = new XorShift(0);
        private CrewDraw _draw;
        private int _run;
        private int _askedRun = int.MinValue, _askedZone;
        private bool _somebodyFails;
        private bool _failed1;
        private bool _failed2;

        /// <summary>Creates the decks.</summary>
        /// <param name="roster">The characters.</param>
        /// <param name="first">The fixed cast of the first visits to zone 1; null for none.</param>
        public CrewDeck(CrewRoster roster, Contracts.FirstVisitData first)
        {
            _roster = roster ?? throw new ArgumentNullException(nameof(roster));
            _waiter = -1;
            if (first != null && first.visits > 0)
            {
                _fixedRuns = first.visits;
                _fallGap = first.fallGap;
                _cast = Array.ConvertAll(first.cast, roster.IndexOf);
                _waiter = roster.IndexOf(first.waiter);
                if (_cast.Length != CrewRoster.Starters || Array.IndexOf(_cast, -1) >= 0 || Array.IndexOf(_cast, _waiter) < 0)
                {
                    throw new ArgumentException("the first cast needs five known names with the waiter among them", nameof(first));
                }
            }

            Restart();
        }

        /// <summary>
        /// Gives the line-up of a run that begins at Gate 1. The first runs have the fixed cast. The object belongs to the deck.
        /// </summary>
        /// <param name="run">Number of the run, from 1.</param>
        /// <returns>The draw.</returns>
        public CrewDraw Draw(int run)
        {
            run = Math.Max(1, run);
            if (run <= _run - BlockLength)
            {
                Restart();
            }

            while (_run < run)
            {
                NextBlock();
            }

            return _block[(run - 1) % BlockLength];
        }

        /// <summary>
        /// Draws forms and mistakes for starters that come through a Go gate. Who they are depends on the run, what they draw only on
        /// its number and on their own.
        /// </summary>
        /// <param name="run">Number of the run, from 1.</param>
        /// <param name="zone">Zone behind the gate.</param>
        /// <param name="starters">The starters in the order of their roles.</param>
        /// <param name="parts">Receives one part for each of them.</param>
        /// <param name="ahead">So many of the first ones start before Tavi, from the hill on.</param>
        /// <param name="behind">Place in the list of one who starts at his heels and can make no mistake there; -1 for nobody.</param>
        public void DrawAtGate(int run, int zone, IReadOnlyList<int> starters, IList<CrewPart> parts, int ahead = 2, int behind = -1)
        {
            run = Math.Max(1, run);
            bool clean = CleanRun(run, zone);
            var random = new XorShift(run * 7919 + zone);
            CrewZoneData places = _roster.Zone(zone);
            int failures = 0;
            for (int i = 0; i < starters.Count; i++)
            {
                CrewPart part = Form(random, zone, starters[i], (CrewRole)i);
                if (!clean && i != behind && failures < _roster.Data.mostFailures && CardAtGate(run, zone, starters[i]))
                {
                    SetSlip(ref part, random, places, zone, failures++);
                }

                parts[i] = part;
            }

            if (clean || failures > 0 || starters.Count == 0)
            {
                return;
            }

            // From the hill on only those who start before Tavi: a tyre takes the others down behind him, where he does not see it.
            int clumsy = Clumsiest(zone, starters, zone > 2 ? ahead : starters.Count, behind);
            if (clumsy == behind)
            {
                return;
            }

            CrewPart chosen = parts[clumsy];
            SetSlip(ref chosen, random, places, zone, 0);
            parts[clumsy] = chosen;
        }

        /// <summary>Tells whether the card of a co-player for a zone behind a Go gate is a mistake. It depends on the run and on nothing else.</summary>
        /// <param name="run">Number of the run, from 1.</param>
        /// <param name="zone">Zone behind the gate.</param>
        /// <param name="id">Number of the character.</param>
        /// <returns>True when it makes one there, if it is among the starters.</returns>
        public bool FailsAtGate(int run, int zone, int id)
        {
            return !CleanRun(Math.Max(1, run), zone) && CardAtGate(Math.Max(1, run), zone, id);
        }

        /// <summary>Tells whether somebody makes a mistake in a zone behind a Go gate in this run, whoever the starters are.</summary>
        /// <param name="run">Number of the run, from 1.</param>
        /// <param name="zone">Zone behind the gate.</param>
        /// <returns>False in a clean run.</returns>
        public bool SomebodyFailsAtGate(int run, int zone)
        {
            // It is asked in every step before a gate, and the answer takes a way through all runs up to this one.
            if (run != _askedRun || zone != _askedZone)
            {
                _askedRun = run;
                _askedZone = zone;
                _somebodyFails = !CleanRun(Math.Max(1, run), zone);
            }

            return _somebodyFails;
        }

        /// <summary>Gives the one of the first starters who makes the most mistakes in a zone: he gets the card when nobody has drawn one.</summary>
        /// <param name="zone">Zone.</param>
        /// <param name="starters">The starters in the order of their roles.</param>
        /// <param name="first">So many of them are asked.</param>
        /// <param name="without">Place in the list of one who is not asked; -1 for nobody.</param>
        /// <returns>Place in the list.</returns>
        public int Clumsiest(int zone, IReadOnlyList<int> starters, int first, int without = -1)
        {
            int clumsy = without == 0 && Math.Min(first, starters.Count) > 1 ? 1 : 0;
            for (int i = clumsy + 1; i < Math.Min(first, starters.Count); i++)
            {
                if (i == without)
                {
                    continue;
                }

                clumsy = Mistakes(starters[i], zone) > Mistakes(starters[clumsy], zone) ? i : clumsy;
            }

            return clumsy;
        }

        /// <summary>
        /// Draws the habits of a co-player that comes in later. It is rested, so its form is the first one, sharp, as in the
        /// position check of the design. It gets no mistake card.
        /// </summary>
        /// <param name="run">Number of the run, from 1.</param>
        /// <param name="zone">Zone it comes into.</param>
        /// <param name="id">Number of the character.</param>
        /// <returns>The part.</returns>
        public CrewPart DrawLater(int run, int zone, int id)
        {
            _later.Restart(run * 7919 + zone + (id + 1) * 15485863);
            CrewPart part = Form(_later, zone, id, CrewRole.Later);
            part.Form = 0;
            part.LetsOnePass = false;
            return part;
        }

        /// <summary>
        /// Draws one who waits at a rest of its zone and goes on from there before Tavi: like one who comes in later, but its card counts, with the
        /// second list of places.
        /// </summary>
        /// <param name="run">Number of the run, from 1.</param>
        /// <param name="zone">Zone of the rest.</param>
        /// <param name="id">Number of the character.</param>
        /// <returns>The part.</returns>
        public CrewPart DrawAtRest(int run, int zone, int id)
        {
            CrewPart part = DrawLater(run, zone, id);
            if (FailsAtGate(run, zone, id))
            {
                SetSlip(ref part, _later, _roster.Zone(zone), zone, 1);
            }

            return part;
        }

        private static Slip SlipOf(string name)
        {
            return string.IsNullOrEmpty(name) ? Slip.None : (Slip)Enum.Parse(typeof(Slip), name, true);
        }

        private int Mistakes(int id, int zone)
        {
            return _roster[id].mistakes[zone - 1];
        }

        private CrewPart Form(XorShift random, int zone, int id, CrewRole role)
        {
            // A ring of zone 2 is let pass by the form of the day, an opening of a later zone by the character.
            int form = random.Below(_roster.Data.forms.Length);
            bool opens = zone == 4 || zone == 5 || zone == 8;
            bool pass = random.Share() < (opens ? _roster[id].letOnePass : _roster.Data.forms[form].letOnePass);
            return new CrewPart { Id = id, Zone = zone, Role = role, Form = form, LetsOnePass = pass, Dice = random.Share() };
        }

        private void SetSlip(ref CrewPart part, XorShift random, CrewZoneData places, int zone, int number)
        {
            int[] list = number == 0 ? places.first : places.second;
            part.Slip = SlipOf(_roster[part.Id].slips[zone - 1]);
            part.SlipAt = list[random.Below(list.Length)];
        }

        // ---- cards of a zone behind a Go gate: one card a run for everybody, and clean runs by a sequence of their own

        private bool CardAtGate(int run, int zone, int id)
        {
            int count = _roster.Data.cards;
            var deck = new bool[count];
            for (int i = 0; i < Mistakes(id, zone); i++)
            {
                deck[i] = true;
            }

            new XorShift((run - 1) / count * GateSeed + zone * 31 + id).Shuffle(deck);
            return deck[(run - 1) % count];
        }

        private static bool CleanRun(int run, int zone)
        {
            // Out of three runs in a row at least one is clean and at least one is not.
            var random = new XorShift(zone * GateSeed);
            bool before = false;
            bool last = false;
            for (int i = 1; i <= run; i++)
            {
                bool clean = i > 2 && before == last ? !last : random.Share() < 0.4f;
                before = last;
                last = clean;
            }

            return last;
        }

        // ---- runs from the hall

        private void Restart()
        {
            _run = 0;
            _failed1 = false;
            _failed2 = false;
            Array.Clear(_satOut, 0, _satOut.Length);
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                _cards[id] = new bool[_roster.Data.cards];
                _top[id] = _roster.Data.cards;
            }
        }

        private void NextBlock()
        {
            bool failed1 = _failed1;
            bool failed2 = _failed2;
            Copy(_cards, _savedCards);
            Array.Copy(_top, _savedTop, _top.Length);
            Array.Copy(_satOut, _savedSatOut, _satOut.Length);
            for (int attempt = 0; attempt < BlockTries; attempt++)
            {
                int drawn = 0;
                while (drawn < BlockLength && TryRun(_run + drawn + 1, drawn, attempt))
                {
                    drawn++;
                }

                if (drawn == BlockLength && LeavesRoom())
                {
                    _run += BlockLength;
                    return;
                }

                _failed1 = failed1;
                _failed2 = failed2;
                Copy(_savedCards, _cards);
                Array.Copy(_savedTop, _top, _top.Length);
                Array.Copy(_savedSatOut, _satOut, _satOut.Length);
            }

            throw new InvalidOperationException("the numbers of crew.json leave no line-ups after run " + _run);
        }

        // The next block needs clean cards for its first runs in every deck that still holds a mistake.
        private bool LeavesRoom()
        {
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                int left = Left(id, out int mistakes);
                if (mistakes > 0 && left - mistakes < SpareCards)
                {
                    return false;
                }
            }

            return true;
        }

        private static void Copy(bool[][] from, bool[][] to)
        {
            for (int id = 0; id < from.Length; id++)
            {
                to[id] = (bool[])from[id].Clone();
            }
        }

        private bool TryRun(int run, int place, int attempt)
        {
            var random = new XorShift(run * 7919 + 1 + attempt * TrySeed);
            _draw = new CrewDraw { Run = run, Fixed = run <= _fixedRuns };
            _block[place] = _draw;
            bool mustBeClean = run > 2 && _failed1 && _failed2;
            bool mustFail = run > 2 && !_failed1 && !_failed2;
            if (_draw.Fixed)
            {
                Array.Copy(_cast, _draw.Starters, CrewRoster.Starters);
                PrepareDecks(random);
                foreach (int id in _cast)
                {
                    Bring(id, id == _waiter, random);
                }
            }
            else
            {
                if (!PickLineup(random, mustBeClean, mustFail))
                {
                    return false;
                }

                PrepareDecks(random);
                Arrange(random, mustBeClean, mustFail);
            }

            Deal(random);
            _failed2 = _failed1;
            _failed1 = _draw.Failures > 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                _satOut[id] = Array.IndexOf(_draw.Starters, id) >= 0 ? 0 : _satOut[id] + 1;
            }

            return !(mustBeClean && _failed1) && !(mustFail && !_failed1) && _draw.Failures <= _roster.Data.mostFailures;
        }

        private bool PickLineup(XorShift random, bool mustBeClean, bool mustFail)
        {
            // First a line-up after which every deck still has a clean card to spare, else one that is only just possible.
            for (int spare = 1; spare >= 0; spare--)
            {
                for (int attempt = 0; attempt < Lineups; attempt++)
                {
                    RollLineup(random);
                    if (Fits(mustBeClean, mustFail, spare))
                    {
                        return true;
                    }
                }
            }

            return false;
        }

        // One of each pair, the one who has waited longer twice as likely; then one of the other four by the same weights.
        private void RollLineup(XorShift random)
        {
            int[] starters = _draw.Starters;
            for (int pair = 0; pair < CrewRoster.Pairs; pair++)
            {
                int count = 0;
                for (int id = 0; id < CrewRoster.Count; id++)
                {
                    if (_roster[id].pair == pair)
                    {
                        _scratch[count++] = id;
                    }
                }

                starters[pair] = Pick(random, count);
            }

            int left = 0;
            for (int id = 0; id < CrewRoster.Count; id++)
            {
                if (Array.IndexOf(starters, id, 0, CrewRoster.Pairs) < 0)
                {
                    _scratch[left++] = id;
                }
            }

            starters[CrewRoster.Pairs] = Pick(random, left);
        }

        private int Pick(XorShift random, int count)
        {
            int longest = 0;
            for (int i = 0; i < count; i++)
            {
                longest = Math.Max(longest, _satOut[_scratch[i]]);
            }

            int sum = 0;
            for (int i = 0; i < count; i++)
            {
                if (_satOut[_scratch[i]] >= _roster.Data.longestSitOut)
                {
                    return _scratch[i];
                }

                sum += Weight(_scratch[i], longest);
            }

            int roll = random.Below(sum);
            int chosen = 0;
            while (roll >= Weight(_scratch[chosen], longest))
            {
                roll -= Weight(_scratch[chosen], longest);
                chosen++;
            }

            return _scratch[chosen];
        }

        private int Weight(int id, int longest)
        {
            return longest > 0 && _satOut[id] == longest ? _roster.Data.longerWaitWeight : 1;
        }

        private bool Fits(bool mustBeClean, bool mustFail, int spare)
        {
            int forced = 0;
            bool anyMistake = false;
            foreach (int id in _draw.Starters)
            {
                int left = Left(id, out int mistakes);
                forced += mistakes > 0 && left - mistakes <= spare ? 1 : 0;
                anyMistake |= mistakes > 0;
            }

            return mustBeClean ? forced == 0 : forced <= _roster.Data.mostFailures && (!mustFail || anyMistake);
        }

        // Cards left in the deck of a character and the mistakes among them; a used deck counts as a new one.
        private int Left(int id, out int mistakes)
        {
            int count = _roster.Data.cards;
            mistakes = 0;
            if (_top[id] >= count)
            {
                mistakes = Mistakes(id, 1);
                return count;
            }

            for (int i = _top[id]; i < count; i++)
            {
                mistakes += _cards[id][i] ? 1 : 0;
            }

            return count - _top[id];
        }

        private void PrepareDecks(XorShift random)
        {
            foreach (int id in _draw.Starters)
            {
                if (_top[id] < _roster.Data.cards)
                {
                    continue;
                }

                for (int i = 0; i < _cards[id].Length; i++)
                {
                    _cards[id][i] = i < Mistakes(id, 1);
                }

                random.Shuffle(_cards[id]);
                _top[id] = 0;
            }
        }

        // Changes the order of cards until the run keeps the rules: clean when it has to be, else one or two mistakes at most.
        private void Arrange(XorShift random, bool mustBeClean, bool mustFail)
        {
            int failures = 0;
            foreach (int id in _draw.Starters)
            {
                int left = Left(id, out int mistakes);
                bool late = !mustBeClean && mistakes > 0 && mistakes >= left - SpareCards;
                if (late)
                {
                    Bring(id, true, random);
                }

                failures += _cards[id][_top[id]] ? 1 : 0;
            }

            int most = mustBeClean ? 0 : _roster.Data.mostFailures;
            while (failures > most && Defer(random))
            {
                failures--;
            }

            if (!mustFail || failures > 0)
            {
                return;
            }

            int from = random.Below(CrewRoster.Starters);
            for (int i = 0; i < CrewRoster.Starters; i++)
            {
                if (Bring(_draw.Starters[(from + i) % CrewRoster.Starters], true, random))
                {
                    return;
                }
            }
        }

        // Puts off the mistake of the starter whose deck has the most clean cards left.
        private bool Defer(XorShift random)
        {
            int chosen = -1;
            int most = 0;
            foreach (int id in _draw.Starters)
            {
                int left = Left(id, out int mistakes);
                if (_cards[id][_top[id]] && left - mistakes > most)
                {
                    chosen = id;
                    most = left - mistakes;
                }
            }

            return chosen >= 0 && Bring(chosen, false, random);
        }

        // Puts a card of the wanted kind on top; it changes places with the card that was there.
        private bool Bring(int id, bool mistake, XorShift random)
        {
            bool[] deck = _cards[id];
            int top = _top[id];
            if (deck[top] == mistake)
            {
                return true;
            }

            int found = 0;
            int place = -1;
            for (int i = top + 1; i < deck.Length; i++)
            {
                if (deck[i] == mistake && random.Below(++found) == 0)
                {
                    place = i;
                }
            }

            if (place < 0)
            {
                return false;
            }

            deck[place] = !mistake;
            deck[top] = mistake;
            return true;
        }

        private void Deal(XorShift random)
        {
            CrewZoneData places = _roster.Zone(1);
            _draw.Failures = 0;
            for (int i = 0; i < CrewRoster.Starters; i++)
            {
                int id = _draw.Starters[i];
                CrewPart part = Form(random, 1, id, (CrewRole)i);
                if (_cards[id][_top[id]++])
                {
                    SetSlip(ref part, random, places, 1, _draw.Failures++);
                }

                if (_draw.Fixed)
                {
                    // The lesson of the first visits: the one in front shows a clean jump, the one who waits shows a fall.
                    part.Form = id == _cast[0] ? 0 : Math.Min(1, _roster.Data.forms.Length - 1);
                    part.SlipAt = id == _waiter ? _fallGap : part.SlipAt;
                }

                _draw.Parts[i] = part;
            }
        }
    }
}
