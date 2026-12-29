using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road that falls away behind Tavi, on top of the file on the roads of zones 4 to 9. Who is on such a stretch gets off it before the last row
    /// goes, however slow Tavi is. Onto it behind him comes only one who can stay at his heels: the keys that he has touched fall after a moment.
    /// All others wait on solid ground until the rows are back. LEVEL_DESIGN.md 4.7, AI_CO_PLAYERS.md section 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        // The way along a bend is so much longer than its metres, and it wants to be off the road so many seconds before the last row falls.
        private const float Winds = 1.06f, LeavesEarly = 0.3f;

        // One at his heels loses so many seconds on him in the bends. Without them one followed him at the first level that is just enough, was driven
        // on by the fall and lost the keys that he had touched.
        private const float LosesInBends = 0.12f;

        // At his heels: room behind the camera's limit, how hard it closes a gap, and its metres behind him. It sets off after him only when so much of
        // its speed is enough for the way.
        // It has to be on the keys that he has touched within this share of the time they stay.
        private const float HeelRoom = 0.1f, HeelPull = 4f, BehindHim = 6f, HeelSpare = 0.99f, OnHisKeys = 0.7f;

        // Beside him on solid ground it sets off so many seconds of his speed before he is past, and only when he runs. So many metres behind him it
        // goes over to his line with this share of its speed, and with more where the plaza gets narrow soon.
        private const float HeelStarts = 0.12f, HeSetsOff = 2f, RightBehind = 2.5f, HeelAside = 0.35f, HeelAcross = 0.8f;

        // On its way past him it keeps so far beside the line of the road, on the side where he is not. When he comes over by so much, it goes over to
        // the other side.
        private const float BesideTrack = 1.7f, SwitchesSide = 0.5f;

        // The mistake: metres before the place on its card, how far from the middle a road is in a bend, and the lead over Tavi at which he sees it well.
        private const float FallsBefore = 8f, InBend = 4f, BendAhead = 3f, FallSeenFrom = 18f, FallSeenTo = 29f, TurnSeenFrom = 22f;

        // So far ahead he sees somebody, and so many seconds he may be without anybody.
        private const float SeenAhead = 30f, AloneFor = 4f;

        // Who turns round to look: seconds to the edge, seconds in which it looks at him, how near to the edge, and how fast it then steps back.
        private const float ToTheEdge = 0.2f, LooksBack = 0.4f, AtTheEdge = 0.8f, StepsOver = 0.5f;

        // So far over the edge it aims.
        private const float OverTheEdge = 2f;

        // Metres between two before him on such a stretch, and how hard the second one falls back for it.
        private const float InFile = 6f, FilePull = 3f;

        // So far beside the line of the road, on the inside of a bend, it goes past one who falls over the outside, where so much deck is left beside it.
        private const float InsideBy = 1.4f, InsideRoom = 0.9f;

        // Past a Tavi who stands before a gate: room to its post, and so many metres before it it is between the posts.
        private const float PostRoom = 0.7f, BeforeGate = 4f;

        // He takes the bends shorter than one that keeps to the line: metres of his way that he gains by it, as a share.
        private const float CutsBends = 0.02f;

        // While he rests: seconds of his speed that it loses until it sees that he runs again, and the farthest lead with which it waits for him.
        private const float SetsOffAfter = 0.25f, WaitsWithin = 23.8f;

        private float _fallsFor;
        private int _overSide, _heelSide;
        private bool _driven;

        /// <summary>Gets or sets whether it may follow Tavi onto a road that falls away. The director allows it to one.</summary>
        internal bool Heels { get; set; }

        /// <summary>Ends its rest when it begins its next run. Without this it would sit for a moment at its new place.</summary>
        internal void StandUp()
        {
            Task = Task == CrewTask.Sit ? CrewTask.Stand : Task;
            State = State == CrewState.Sit ? CrewState.Idle : State;
        }

        private void ResetFade()
        {
            _fallsFor = 0f;
            _overSide = 0;
            _heelSide = 0;
            _driven = false;
        }

        // The clock of a stretch that falls away and the number of its section there; null where the road stays.
        private FadeClock FadeOf(in CrewFiles.Stretch file, out int section)
        {
            section = -1;
            if (file.To == float.MaxValue)
            {
                return null;
            }

            AreaId area = _map.AreaAt(file.To - 1f);
            FadeClock fade = _map.FadeOf(area);
            if (fade != null)
            {
                _map.ToRoad(area, 0f, file.To - 1f, out float m, out _);
                section = fade.SectionAt(m);
            }

            return section < 0 ? null : fade;
        }

        // The same for one that is near it already. The next narrow road can be some zones ahead, and there it changes nothing.
        private FadeClock FadeNear(in RunnerState self, in CrewFiles.Stretch file, out int section)
        {
            section = -1;
            bool near = file.To < float.MaxValue && (self.Feet.Z + DecidesAt >= file.From || self.Area + 1 >= _map.AreaAt(file.To - 1f));
            return near ? FadeOf(file, out section) : null;
        }

        // The share of its speed with which it is off a stretch before the last row there falls; 0 while the stretch sleeps.
        private float LeastShare(in RunnerState self, in CrewFiles.Stretch file, FadeClock fade, int section)
        {
            if (!fade.IsAwake(section))
            {
                return 0f;
            }

            FadeData data = _map.Data(_map.AreaAt(file.To - 1f)).fade;
            float last = data.sections[section].to - PartDeck.RowDepth;
            float left = ((last - fade.FrontOf(section)) / (data.speed * fade.Pace)) - LeavesEarly;
            float way = (file.To - self.Feet.Z) * Winds;
            return left * _top <= way ? 1f : way / (left * _top);
        }

        /// <summary>
        /// Tells whether one right behind Tavi is off every stretch in time when Tavi runs without a mistake. At the first levels of a zone nobody can
        /// do that: the fall is only a little slower than he is.
        /// </summary>
        /// <param name="data">The stretches.</param>
        /// <param name="pace">Pace of their clock.</param>
        /// <param name="speed">His speed, which is no higher than its own.</param>
        /// <returns>True when it can follow him.</returns>
        internal static bool KeepsUp(FadeData data, float pace, float speed)
        {
            float starts = (speed / (2f * KitDefaults.GroundAcceleration)) + Thought + LosesInBends;
            foreach (FadeSectionData section in data.sections)
            {
                float way = section.to - section.from;
                float left = ((data.wait + ((way - PartDeck.RowDepth) / data.speed)) / pace) - LeavesEarly;
                if (((way + BehindHim) * Winds / speed) + starts > left)
                {
                    return false;
                }
            }

            return true;
        }

        // Onto such a stretch before him: who does not get there before him cannot come after him. So it goes with the lead that is just enough, which is
        // his strip and what a quicker Tavi gains.
        private float LeastLead(in RunnerState self, in CrewFiles.Stretch file)
        {
            return LeastLeadAt(_speed, self, file);
        }

        private float LeastLeadAt(float speed, in RunnerState self, in CrewFiles.Stretch file)
        {
            // Before a gate the metres in the bends are not counted: who does not get through before him is of no use to him at all.
            float cuts = Road.IsPlaza(self.Area) ? 0f : CutsBends;
            float gains = ((Math.Max(0f, _taviTop - _top) / _top) + cuts) * (file.To - self.Feet.Z);
            float slow = Math.Max(0f, _top - speed);
            return CrewSight.StripAhead + LeadRoom + gains + (slow * slow / (2f * KitDefaults.GroundAcceleration));
        }

        // Whether it would be in his way there when he runs on from where he rests: he is off before it, and it cannot give way on that road. Who has
        // somebody right behind it makes room for that one too. It goes no farther than he sees it well.
        private bool WaitsTooNear(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file)
        {
            if (tavi.Velocity.Z >= StandingSpeed)
            {
                return false;
            }

            float lead = Math.Min(LeastLeadAt(0f, self, file) + (SetsOffAfter * _taviTop), WaitsWithin) - StopWay();
            for (int i = 0; _ahead >= lead && i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                float gap = self.Feet.Z - other.Feet.Z;
                bool next = _crew[i].Drawn && other.Area == self.Area && other.Mode == RunnerMode.Run && gap > 0f && gap < InFile;
                if (next && _ahead - gap > 0f && _ahead - gap < lead)
                {
                    return true;
                }
            }

            return _ahead < lead;
        }

        // Whether somebody before it makes its mistake on such a stretch now, while it runs before Tavi. Then it does not wait behind that one.
        private bool PassesFalling(in RunnerState self, in RunnerState tavi)
        {
            FadeClock fade = AnotherSlips && !_slips && OnRoad(tavi) && _ahead > 0f ? _map.FadeOf(self.Area) : null;
            int section = fade == null ? -1 : fade.SectionAt(self.M);
            return section >= 0 && fade.IsAwake(section);
        }

        // The line on the inside of the bend there; the one of the road where the deck is too narrow for that, or a key is missing beside it.
        private float Inside(in RunnerState self, float m, float u)
        {
            float bend = _map.CentreU(self.Area, m);
            int side = -Math.Sign(bend);
            float line = u + (side * InsideBy * Math.Min(1f, Math.Abs(bend) / InBend));
            for (int row = 0; row < 3; row++)
            {
                float at = m + (row * PartDeck.RowDepth);
                V3 edge = _map.ToWorld(self.Area, at, line + (_map.CentreU(self.Area, at) - _map.CentreU(self.Area, m)) + (side * InsideRoom));
                if (!_map.TryGround(edge.X, edge.Z, out _))
                {
                    return u;
                }
            }

            return line;
        }

        // Whom the director sends to a place behind the gate while he stands on the plaza: it runs past him, or nobody would be before him there.
        private bool PassesStanding(in RunnerState tavi)
        {
            return Task == CrewTask.WarmUp && OnRoad(tavi) && Road.IsPlaza(tavi.Area) && Length(tavi.Velocity.X, tavi.Velocity.Z) < StandingSpeed;
        }

        // Then it keeps beside his strip on its own side until it is before it, and goes over to the line where the gate would not let it through there.
        private float BesideStanding(in RunnerState self, in RunnerState tavi, float z, float u)
        {
            float m = self.M + (z - self.Feet.Z);
            GoData go = Road.IsPlaza(self.Area) && _ahead < CrewSight.StripAhead && _ahead > -SeenAhead && PassesStanding(tavi) ? _map.Data(self.Area).go : null;
            if (go == null)
            {
                return u;
            }

            float beside = LineOf(tavi) + (SideOf(self, LineOf(tavi)) * (CrewSight.StripHalf + StripMargin));
            if (m <= go.lineM - BeforeGate)
            {
                return beside;
            }

            float room = (0.5f * go.opening) - PostRoom, from = go.u - room, to = go.u + room;
            if (_map.TryWidth(self.Area + 1, 0f, out float middle, out float half))
            {
                // Before a road that is narrower than the gate the way ends at a wall beside it.
                from = Math.Max(from, middle - half + PostRoom);
                to = Math.Min(to, middle + half - PostRoom);
            }

            return Math.Max(from, Math.Min(to, beside));
        }

        /// <summary>Tells whether it gets through the gate of a road that falls away before Tavi, from where both are on the plaza or before it.</summary>
        /// <param name="self">Itself.</param>
        /// <param name="tavi">The player.</param>
        /// <returns>True when its lead is enough, and its speed.</returns>
        internal bool GetsThrough(in RunnerState self, in RunnerState tavi)
        {
            CrewFiles.Stretch file = _files.At(self.Feet.Z, out _);
            return self.Feet.Z - tavi.Feet.Z >= LeastLead(self, file) && IsOffInTime(self, tavi, file);
        }

        // Whether it is off a stretch that still sleeps before the last row there falls, when Tavi runs onto it as fast as he can. One who comes from a
        // zone at a lower level may be too slow for that, however far it is before him.
        private bool IsOffInTime(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file)
        {
            FadeClock fade = FadeOf(file, out int section);
            if (fade == null)
            {
                return true;
            }

            FadeData data = _map.Data(_map.AreaAt(file.To - 1f)).fade;
            float length = data.sections[section].to - data.sections[section].from;
            float steps = Math.Max(0f, file.To - length - tavi.Feet.Z) / Math.Max(1f, _taviTop);
            float left = steps + ((data.wait + ((length - PartDeck.RowDepth) / data.speed)) / fade.Pace) - LeavesEarly;
            return ((file.To - self.Feet.Z) * Winds / _top) + (Math.Max(0f, _top - _speed) / (2f * KitDefaults.GroundAcceleration)) <= left;
        }

        // What it does on such a stretch and before it, where that is something else than on any other narrow road.
        private bool ThinkFade(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, float room, bool inside, bool narrow, out RunnerInput input)
        {
            input = default;
            FadeClock fade = FadeNear(self, file, out int section);
            if (fade == null)
            {
                return false;
            }

            bool awake = fade.IsAwake(section);
            bool behind = OnRoad(tavi) && _ahead < 0f;

            // The file begins on the plaza already, but there the ground stays: who is behind him can still wait, also when he has fallen.
            FadeSectionData stretch = _map.Data(_map.AreaAt(file.To - 1f)).fade.sections[section];
            float begins = file.To - (stretch.to - stretch.from);

            // Nor does it set off right before him from a place there: it would be in his way over the whole stretch.
            // Until he is at his speed it gains some metres. Who has stopped for him there stays, also on the last metre before the edge.
            bool stands = _standsBefore == file.From || _speed < StandingSpeed;
            bool stops = self.Feet.Z + StopWay() < begins - (stands ? 0f : LastStop);
            float slower = Math.Max(0f, _taviTop - Math.Max(0f, tavi.Velocity.Z));
            float lead = _ahead + (slower * slower / (2f * KitDefaults.GroundAcceleration));
            bool close = inside && stops && OnRoad(tavi) && !behind && lead < LeastLead(self, file) - LeadRoom && !PassesStanding(tavi);
            if (!inside || ((behind || awake || close) && self.Feet.Z < begins))
            {
                if (behind && Heels && TryHeel(self, tavi, file, fade, section, begins, out input))
                {
                    return true;
                }

                if (!awake && !close && !(behind && tavi.Feet.Z < file.To))
                {
                    return false;
                }

                // In the gate it stops first, and then goes aside.
                bool brakes = close && self.Velocity.Z > StandingSpeed && self.Feet.Z + StopWay() > file.Neck;
                _goes = false;
                State = CrewState.Yield;
                input = StandAside(self, tavi, file, room, narrow);
                input = brakes ? Push(0f, -1f, 1f) : input;
                return true;
            }

            // One who begins its next run behind the gate still has the card of the zone before, and may have made that mistake.
            bool slips = _slips && Road.NumberOf(self.Area) == _part.Zone && (_part.Slip == Slip.TurnRound || _part.Slip == Slip.Wide);
            if (!behind && (slips || FallsHere(self, tavi, fade, section)))
            {
                input = FallOff(self, tavi);
                return true;
            }

            if (behind && !awake)
            {
                return false;
            }

            // While the road sleeps nothing drives it on: it stops for a Tavi who rests, and looks at him.
            float least = LeastShare(self, file, fade, section);

            // On its way to a place behind the gate it does not wait for him either: it gets there first.
            bool goesOn = Task == CrewTask.WarmUp || (!behind && WaitsTooNear(self, tavi, file));
            float share = behind ? HeelShare(self, tavi) : ShareInFile(self, tavi, goesOn ? 1f : ShareAhead(tavi));
            _driven = least > share;
            share = Math.Max(least, share);
            input = RunLine(self, tavi, file, share);
            if (share < LeastPush)
            {
                State = CrewState.WaitUp;
                input = _speed < StandingSpeed && Length(input.MoveX, input.MoveZ) < LeastPush ? Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z)) : input;
            }

            return true;
        }

        // Behind the next one before him, which may have come onto the road from the other side at the same moment. Not so slow that he comes too near.
        private float ShareInFile(in RunnerState self, in RunnerState tavi, float share)
        {
            for (int i = 0; OnRoad(tavi) && _ahead > CrewSight.StripAhead + LeadRoom && !PassesFalling(self, tavi) && i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                float gap = other.Feet.Z - self.Feet.Z;
                bool first = gap > 0f || (gap == 0f && i < _part.Id);
                if (_crew[i].Drawn && i != _part.Id && first && gap < InFile && other.Area == self.Area && other.Mode == RunnerMode.Run)
                {
                    share = Math.Min(share, (other.Velocity.Z + ((gap - InFile) * FilePull)) / _top);
                }
            }

            return Math.Max(0f, share);
        }

        // ---- at his heels

        // As fast as he is, right behind the place from which on it would be in his picture. The camera goes back as he gets faster, so it keeps the
        // distance for his full speed also while he stands.
        private float HeelShare(in RunnerState self, in RunnerState tavi)
        {
            // It counts what he still gains until it is as fast as he is.
            float slower = Math.Max(0f, tavi.Velocity.Z - _speed);
            float gap = GapBehind(self, tavi) + (slower * slower / (2f * KitDefaults.GroundAcceleration)) + (slower * Thought);
            RunnerState fast = tavi;
            fast.Velocity = new V3(0f, 0f, _taviTop);
            float near = Math.Max(_near, CrewSight.BackOf(fast) - CrewSight.HiddenWithin + NearMargin);
            return Math.Max(0f, Math.Min(1f, (tavi.Velocity.Z + ((gap - near - HeelRoom) * HeelPull)) / _top));
        }

        // From solid ground onto the stretch behind him, and to the place from which it can do that.
        private bool TryHeel(in RunnerState self, in RunnerState tavi, in CrewFiles.Stretch file, FadeClock fade, int section, float begins, out RunnerInput input)
        {
            input = default;
            _goes = false;
            float gap = GapBehind(self, tavi);
            float touched = _map.Data(_map.AreaAt(file.To - 1f)).fade.touched / fade.Pace * Math.Max(0f, tavi.Velocity.Z);
            bool late = tavi.Feet.Z > begins && gap > Math.Max(BehindHim, touched * OnHisKeys);

            // Who has gone aside there because it was too late stays, also on the last metre.
            float edge = begins - (_standsBefore == file.From || _speed < StandingSpeed ? 0f : LastStop);
            if (edge - self.Feet.Z > StopWay() && (late || LeastShare(self, file, fade, section) >= HeelSpare))
            {
                return false;
            }

            State = CrewState.Run;
            float line = _files.LineU(self.Feet.Z + LineAhead + (LineTime * _speed));
            if (gap >= Math.Min(_near, RightBehind))
            {
                float share = HeelShare(self, tavi);

                // It has to be on the line where the plaza gets narrow, and it sets off beside that.
                float neck = Math.Max(LineAhead, file.Neck - self.Feet.Z);
                input = AlongBehind(self, line, share, Math.Max(HeelAside, Math.Min(HeelAcross, Math.Abs(line - self.U) * 1.5f / neck)));
                if (share < LeastPush && _speed < StandingSpeed)
                {
                    State = CrewState.Idle;
                    input = Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
                }

                return true;
            }

            // Still beside him, on the side where it stands: it runs along with him until he is through.
            float starts = ((_near + HeelRoom) * -1f) + (Math.Max(0f, tavi.Velocity.Z) * ((_top / (2f * KitDefaults.GroundAcceleration)) + HeelStarts));
            bool goes = tavi.Velocity.Z > HeSetsOff && gap + starts > 0f;
            State = goes ? CrewState.Run : CrewState.Idle;
            input = goes ? Respect(self, tavi, 0f, 1f, 1f) : Road.IsPlaza(self.Area) ? StandAside(self, tavi, file, 0f, false) : Respect(self, tavi, 0f, 0f, 0f);
            return true;
        }

        // The line beside that of the road, away from the keys that he touches.
        private float BesideHim(in RunnerState self, in RunnerState tavi, float line)
        {
            float his = Road.IsZone(tavi.Area) ? tavi.U - _files.LineU(tavi.Feet.Z) : tavi.U - line;
            if (_heelSide == 0 || his * _heelSide > SwitchesSide)
            {
                _heelSide = Math.Abs(his) < SwitchesSide ? (self.U > line ? 1 : -1) : his > 0f ? -1 : 1;
            }

            return line + (_heelSide * BesideTrack);
        }

        // The line at a place before it, or the nearest one beside it whose key is still there when it has run over it. Only behind Tavi keys are missing.
        private float OnKeys(in RunnerState self, in RunnerState tavi, float z, float u)
        {
            FadeClock fade = _map.FadeOf(self.Area);
            int section = fade == null ? -1 : fade.SectionAt(self.M);
            if (section < 0 || !fade.IsAwake(section) || !_map.TryWidth(self.Area, self.M, out float middle, out float half))
            {
                return BesideStanding(self, tavi, z, u);
            }

            // As long as he is quick it runs in his track. It goes beside it to get past him, when the fall drives it on. Past one who makes its mistake it
            // goes on the inside of the bend: behind it it would lose its lead over him.
            float m = self.M + (z - self.Feet.Z);
            u = Heels && _driven ? BesideHim(self, tavi, u) : PassesFalling(self, tavi) ? Inside(self, m, u) : u;
            float seconds = (m + PartDeck.RowDepth - self.M) / Math.Max(1f, self.Velocity.Z) * fade.Pace;
            middle = _map.CentreU(self.Area, m);
            for (int i = 0; i < 9; i++)
            {
                // To the one side and to the other, half a metre farther each time.
                float at = u + ((i % 2 == 0 ? -i : i + 1) * 0.25f);
                V3 there = _map.ToWorld(self.Area, m, at);
                if (Math.Abs(at - middle) < half - WallSide && _map.TryGround(there.X, there.Z, out _) && fade.FallenFor(m, at) + seconds < 0f)
                {
                    return at;
                }
            }

            return u;
        }

        // ---- over the edge

        // Whether it makes the mistake on its card now: in a bend, before the eyes of a Tavi who is on the same stretch, and while nobody else does.
        private bool FallsHere(in RunnerState self, in RunnerState tavi, FadeClock fade, int section)
        {
            bool turns = _part.Slip == Slip.TurnRound;
            if ((!turns && _part.Slip != Slip.Wide) || Road.NumberOf(self.Area) != _part.Zone || AnotherSlips || !OnRoad(tavi) || tavi.Area != self.Area)
            {
                return false;
            }

            float bend = _map.CentreU(self.Area, self.M + BendAhead);
            bool there = self.M >= _part.SlipAt - FallsBefore && Math.Abs(bend) > InBend;
            bool seen = _ahead > (turns ? TurnSeenFrom : FallSeenFrom) && _ahead < FallSeenTo;
            _slips = there && seen && fade.SectionAt(tavi.M) == section && !LeavesHimAlone(tavi, section);
            _overSide = bend > 0f ? 1 : -1;
            _fallsFor = 0f;
            return _slips;
        }

        // Whether nobody else would run before him for long: nobody can come in its place before the end of the stretch.
        private bool LeavesHimAlone(in RunnerState tavi, int section)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                float ahead = other.Feet.Z - tavi.Feet.Z;
                if (_crew[i].Drawn && i != _part.Id && ahead > 0f && ahead < SeenAhead && (other.Mode == RunnerMode.Run || other.Mode == RunnerMode.Air))
                {
                    return false;
                }
            }

            return _map.Data(tavi.Area).fade.sections[section].to - tavi.M > AloneFor * Math.Max(1f, tavi.Velocity.Z);
        }

        // The wide line leads straight over the edge outside of the bend. Who turns round goes to that edge, looks back at Tavi and steps back.
        private RunnerInput FallOff(in RunnerState self, in RunnerState tavi)
        {
            State = CrewState.Slip;
            _fallsFor += Thought;
            float ahead = self.M + LineAhead + (LineTime * _speed);
            _map.TryWidth(self.Area, self.M, out _, out float half);
            float edge = _map.CentreU(self.Area, ahead) + (_overSide * half);
            if (_part.Slip == Slip.Wide)
            {
                return Along(self, edge + (_overSide * OverTheEdge), 1f);
            }

            if (_fallsFor <= ToTheEdge)
            {
                return Along(self, edge - (_overSide * AtTheEdge), 1f);
            }

            return _fallsFor <= ToTheEdge + LooksBack ? Push(0f, -1f, _speed > StandingSpeed ? 1f : TurnPush) : Push(-_overSide, 0f, StepsOver);
        }

        // ---- on the island

        // Sits at the side of a rest for a breath and looks at him.
        private RunnerInput ThinkSit(in RunnerState self, in RunnerState tavi)
        {
            float dx = _spot.X - self.Feet.X, dz = _spot.Z - self.Feet.Z;
            float distance = Length(dx, dz);
            AtSpot = distance < (AtSpot ? 0.5f : 0.25f);
            if (AtSpot)
            {
                State = CrewState.Sit;
                return _speed > StandingSpeed ? default : Face(self, YawTo(self, tavi.Feet.X, tavi.Feet.Z));
            }

            State = CrewState.Run;
            return Respect(self, tavi, dx, dz, Math.Min(1f, distance / (_top * Thought * 1.5f)));
        }
    }
}
