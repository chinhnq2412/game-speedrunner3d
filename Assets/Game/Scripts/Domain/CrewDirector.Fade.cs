using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road that falls away behind Tavi: three starters, two before him and one at his heels. On the rest between two stretches those who came
    /// before him sit down, and others who stood there run on before him. AI_CO_PLAYERS.md sections 4 and 8.
    /// </content>
    public sealed partial class CrewDirector
    {
        // Starters behind the gate of such a zone: two before him and one at his heels.
        private const int FadeStarters = 3;

        // Where the one at his heels stands after a head start: metres before the end of the plaza, and beside its middle.
        private const float HeelM = 4.4f, HeelU = 1f;

        // Who stands nearer than this to the gate goes when he comes back to it.
        private const float InHisPlace = 3f;

        // Places to sit on a rest, from its beginning, and beside its middle; and how far on it one counts as come to it.
        private const float SitM = 6f, SitStep = 2.5f, SitU = 4.6f, OnRest = 0.3f;

        // Out of the hut and so far from the edge of the rest; and how far everybody else keeps from there meanwhile.
        private const float DoorstepIn = 1.6f, RestRoom = 2.5f;

        // Seconds out of his sight after which one whom the falling road cuts off begins its next run at a rest, or behind the gate while nobody is there.
        private const float CutOffFor = 4f;

        // Out from behind the post of a gate: metres more than his strip, and seconds that it takes.
        private const float StepsOutRoom = 1f, StepsOutTime = 0.3f;

        // So much closer to the post it waits there: the post then hides it also from a Tavi who runs on the other side of the road.
        private const float CloseToPost = 0.15f;

        // What everybody would do who waits at a rest of this zone. It is drawn at the gate, because later nothing may be created.
        private readonly CrewPart[] _restParts = new CrewPart[CrewRoster.Count];
        private int _heel = -1;
        private int _atRest;
        private int _seated;

        private void OpenFade(int zone, AreaId area)
        {
            _atRest = 0;
            _seated = 0;
            for (int id = 0; FadeIn(area) != null && id < CrewRoster.Count; id++)
            {
                _restParts[id] = _deck.DrawAtRest(_run, zone, id);
            }
        }

        private FadeData FadeIn(AreaId zone)
        {
            return Road.IsZone(zone) && zone <= Road.Zone(Road.ZoneCount) ? _course.Data(zone)?.fade : null;
        }

        // Whether the first row behind the gate of a zone falls away.
        private bool BeginsToFall(AreaId zone)
        {
            FadeData fade = FadeIn(zone);
            return fade != null && fade.sections[0].from <= 0f;
        }

        // Whether one who comes onto a plaza does not stop there: the first one before him, when nobody is left to warm up behind its gate. Nobody can
        // come after him onto a road that falls away. So before that one it is everybody for whom there is a place and who gets there before him, or
        // who runs past him while he stands on the plaza.
        private bool GoesStraightOn(CrewRunner runner, AreaId next, bool ahead)
        {
            if (!BeginsToFall(next))
            {
                return ahead && _apronFilled == 0 && Reserve() == 0;
            }

            RunnerState state = runner.Motion.State;
            float speed = Math.Abs(_tavi.Velocity.X) + Math.Abs(_tavi.Velocity.Z);
            bool passes = _tavi.Area == state.Area && _tavi.Mode == RunnerMode.Run && speed < StandingSpeed && Behind(runner) < 0f && !IsTooSlow(runner, next);
            return _apronFilled < ApronPlaces() && (passes || runner.Brain.GetsThrough(state, _tavi));
        }

        // Whether one whom he left behind 10 s ago ends its run here. Near a road that falls away it could not follow him, and somebody is missing behind
        // the gate: it begins its next run there. While nobody is there it is the one that he lost first, and sooner.
        private bool EndsBeforeFall(CrewRunner runner)
        {
            bool near = _tavi.Area == CourseMap.PlazaBehind(_zone) || (_tavi.Area == _zoneArea && _tavi.M >= _course.LengthOf(_zoneArea) - ApronBeforeEnd);
            bool free = near && _apronFilled < ApronPlaces() && BeginsToFall(NextZone(_zone)) && Reserve() == 0;
            if (!free || Behind(runner) <= 0f || runner.LostFor <= BeginsAnewAfter())
            {
                return false;
            }

            foreach (CrewRunner other in _runners)
            {
                if (runner.LostFor <= NewRunAfter && other.TakesPart && !other.KnockedOut && other.LostFor > runner.LostFor)
                {
                    return false;
                }
            }

            return true;
        }

        // Seconds out of his sight after which one begins its next run behind the gate before him.
        private float BeginsAnewAfter()
        {
            return BeginsToFall(NextZone(_zone)) && _apronFilled == 0 ? CutOffFor : NewRunAfter;
        }

        // How far he has to be from a gate when the last one steps out behind it. Where nobody can come after him that is only what keeps it out of his
        // strip, while it gets to its speed: he may stand on the plaza by then.
        private float LastFill()
        {
            float his = Math.Max(0f, _tavi.Velocity.Z);
            float least = CrewSight.StripAhead + StepsOutRoom + (his * (StepsOutTime + (his / (2f * KitDefaults.GroundAcceleration))));
            return BeginsToFall(NextZone(_zone)) ? least : FillsFrom;
        }

        // Whether his first step has set the road behind the gate falling. Then nobody warms up there any more.
        private bool FallsBehindGate()
        {
            return BeginsToFall(_zoneArea) && _course.FadeOf(_zoneArea) != null && _course.FadeOf(_zoneArea).IsAwake(0);
        }

        /// <summary>
        /// Tells the director that the free return has just put Tavi elsewhere. Call it in that step, before the views are cut: then the crew stand
        /// at their new places in the first picture. Without it they do so one step later.
        /// </summary>
        /// <param name="tavi">Tavi at the place where he comes back.</param>
        public void TaviIsBack(in RunnerState tavi)
        {
            _taviBefore = _tavi;
            _tavi = tavi;

            // The camera still looks where he was hit. By that direction somebody who runs on unseen would seem to be out of the picture and be drawn
            // right in front of him, so the views change here only where the crew line up again.
            if (_mode > 0 && _begun && !_ended && (LineUpAgain() || LineUpAtBeacon()))
            {
                Publish();
            }
        }

        // With the safety bar he comes back to the gate behind a cut. Those before him are far ahead, and nobody could get there before him any more: so
        // they line up again as after a head start. Nobody makes a mistake this time. True when they do.
        private bool LineUpAgain()
        {
            AreaId plaza = CourseMap.PlazaBehind(_zone - 1);
            if (!TaviReturns || _taviBefore.Area < _zoneArea || _tavi.Area != plaza || !BeginsToFall(_zoneArea))
            {
                return false;
            }

            _heel = -1;
            ClearZone(plaza);
            for (int place = 0; place < (_mode == Everybody ? FadeStarters : ApronPlaces()); place++)
            {
                bool heels = place == ApronPlaces();
                CrewRunner runner = NextInLine(plaza, heels);
                if (runner == null)
                {
                    continue;
                }

                CrewPart part = _deck.DrawLater(_run, _zone, runner.Id);
                part.Role = place == 0 ? CrewRole.Front : place == 1 ? CrewRole.Pace : CrewRole.Quick;
                part.Slip = Slip.None;
                BeginAgain(runner);
                Prepare(runner, _zone);
                runner.Used = true;
                runner.Brain.BeginZone(part, (place & 1) == 0 ? 1 : -1);
                if (heels)
                {
                    Put(runner, _course.ToWorld(plaza, _course.LengthOf(plaza) - HeelM, HeelU), 0f, CrewPlace.Road, PlacementReason.HallOpening);
                    runner.Choice = PlazaChoice.Go;
                    _heel = runner.Id;
                    continue;
                }

                V3 spot = SpotInFile(_zoneArea, place);
                Put(runner, spot, 0f, CrewPlace.Apron, PlacementReason.HallOpening);
                runner.Brain.Send(CrewTask.WarmUp, spot, 0f, false);
            }

            return true;
        }

        // Then nobody else is before him but as many at the rest as belong there, and nobody stands where he comes back. Who is over the zone already
        // begins anew too: else too few would be left for his second try.
        private void ClearZone(AreaId plaza)
        {
            _atRest = 0;
            _seated = 0;
            FadeSectionData[] sections = FadeIn(_zoneArea).sections;
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                bool rests = state.Area == _zoneArea && sections.Length > 1 && state.M > sections[0].to && state.M < sections[1].from && runner.Brain.Task != CrewTask.Sit;
                bool stays = state.Area >= _zoneArea ? rests && _atRest < ApronPlaces() : state.Area != plaza || Math.Abs(Behind(runner)) > InHisPlace;
                if (runner.Place == CrewPlace.Apron && state.Area > _zoneArea)
                {
                    // Who waits behind the next gate already is free at once. Else nobody would come out at the rest before he is there.
                    BeginAgain(runner);
                    runner.Rests = false;
                    _apronFilled = 0;
                    continue;
                }

                if (runner.Place != CrewPlace.Road || runner.KnockedOut)
                {
                    continue;
                }

                if (!stays)
                {
                    BeginAgain(runner);
                }
                else if (rests)
                {
                    // Far behind him it was a position only. Now he runs towards it, and has to see it.
                    _atRest++;
                    runner.Fresh = true;
                    RunsOn(runner, state);
                }
            }
        }

        // Who stays at a rest is one of those who run on from there, also when it had come there before him. Else it would sit down in the place of one
        // who comes with him now, and nobody would be in his picture when he rests there.
        private void RunsOn(CrewRunner runner, in RunnerState state)
        {
            if (runner.Brain.Part.Role != CrewRole.Later)
            {
                CrewPart part = _restParts[runner.Id];
                part.Slip = Slip.None;
                runner.Brain.BeginZone(part, state.U > _course.CentreU(_zoneArea, state.M) ? 1 : -1);
                runner.Brain.Race();
            }
        }

        // Who takes a place there: first those who wait on that plaza anyway, then who is not on the road, and then the others behind him.
        private CrewRunner NextInLine(AreaId plaza, bool heels)
        {
            CrewRunner best = null;
            int least = int.MaxValue;
            foreach (CrewRunner runner in _runners)
            {
                AreaId area = runner.Motion.State.Area;
                bool away = runner.Place == CrewPlace.Away;
                bool free = runner.TakesPart && !runner.KnockedOut && runner.Place != CrewPlace.Apron && runner.Id != _heel && (away || area < _zoneArea);
                int cost = away ? 1 : area == plaza ? 0 : 2;
                if (free && cost < least && (!away || DrawnCount() < MostDrawn) && (!heels || CanHeel(runner, _zoneArea)))
                {
                    best = runner;
                    least = cost;
                }
            }

            return best;
        }

        private void BeginAgain(CrewRunner runner)
        {
            runner.Starter = false;
            Remove(runner);
            StartAnew(runner);
            runner.Brain.StandUp();
        }

        private void TickFade()
        {
            LineUpAgain();
            ChooseHeel();
            FadeData fade = FadeIn(_zoneArea);
            for (int rest = 0; fade != null && rest + 1 < fade.sections.Length; rest++)
            {
                float from = fade.sections[rest].to, to = fade.sections[rest + 1].from;
                bool comes = _tavi.Area < _zoneArea || (_tavi.Area == _zoneArea && _tavi.M < from);
                if (comes && !_ended)
                {
                    FillRest(from, to);
                }

                foreach (CrewRunner runner in _runners)
                {
                    RunnerState state = runner.Motion.State;
                    if (runner.Place != CrewPlace.Road || state.Area != _zoneArea || state.M < from + OnRest || state.M > to)
                    {
                        continue;
                    }

                    if (runner.Brain.Task == CrewTask.Sit)
                    {
                        GetUp(runner, rest + 1, fade.sections[rest + 1].to);
                    }
                    else if (SitsSoon(runner))
                    {
                        SitDown(runner, from);
                    }
                }
            }
        }

        // Whether it runs before him to a rest where others stand, and will sit down there. It takes no place from those who run on.
        private bool SitsSoon(CrewRunner runner)
        {
            RunnerState state = runner.Motion.State;
            bool leads = _seated < _atRest && runner.Brain.Part.Role != CrewRole.Later && runner.Brain.Task == CrewTask.Race && Behind(runner) < 0f;
            FadeData fade = leads && state.Area == _zoneArea ? FadeIn(state.Area) : null;
            return fade != null && state.M <= fade.sections[fade.sections.Length - 1].from;
        }

        // The nearest one behind the gate who is as fast as he is follows him right at his heels. A slower one would have to run over keys that he
        // has touched, and they are gone soon.
        private void ChooseHeel()
        {
            AreaId next = Road.IsPlaza(_tavi.Area) && _tavi.Area == CourseMap.PlazaBehind(_zone) && !_course.IsShut(_tavi.Area) ? NextZone(_zone) : _zoneArea;
            bool plaza = Road.IsPlaza(_tavi.Area) && _tavi.Area + 1 == next && BeginsToFall(next);
            if (_heel >= 0 && !MayHeel(_runners[_heel], next))
            {
                _heel = -1;
            }

            for (int id = 0; plaza && _heel < 0 && id < CrewRoster.Count; id++)
            {
                CrewRunner runner = _runners[_nearest[id]];
                bool stands = runner.Motion.State.Area == _tavi.Area && runner.Choice == PlazaChoice.Go && MayHeel(runner, next);
                _heel = stands ? runner.Id : _heel;
            }

            foreach (CrewRunner runner in _runners)
            {
                runner.Brain.Heels = runner.Id == _heel;
            }

            if (_heel >= 0 && _runners[_heel].Brain.Task != CrewTask.Race)
            {
                _runners[_heel].Brain.Race();
            }
        }

        // Behind the cut of a head start: the next one who is as fast as he is stands behind him in the gate.
        private void LineUpHeel(AreaId plaza)
        {
            for (int i = ApronPlaces(); _heel < 0 && i < _starters.Count; i++)
            {
                CrewRunner runner = _runners[_starters[i]];
                if (CanHeel(runner, plaza + 1))
                {
                    V3 spot = _course.ToWorld(plaza, _course.LengthOf(plaza) - HeelM, HeelU);
                    Put(runner, spot, 0f, CrewPlace.Road, PlacementReason.HallOpening);
                    runner.Choice = PlazaChoice.Go;
                    _heel = runner.Id;
                }
            }
        }

        private bool MayHeel(CrewRunner runner, AreaId zone)
        {
            RunnerState state = runner.Motion.State;
            bool there = runner.Place == CrewPlace.Road && !runner.KnockedOut && runner.Choice != PlazaChoice.Bank && runner.Brain.Task != CrewTask.Cheer;
            return there && (state.Area == zone || state.Area + 1 == zone) && CanHeel(runner, zone) && !_ended;
        }

        // Whether it is as fast as he is, and both are fast enough for that road.
        private bool CanHeel(CrewRunner runner, AreaId zone)
        {
            FadeClock clock = _course.FadeOf(zone);
            return clock != null && runner.Level >= _taviLevel && CrewBrain.KeepsUp(FadeIn(zone), clock.Pace, SpeedLadder.TopSpeed(_taviLevel));
        }

        // Two more come out of the hut on a rest, one after the other, while he is still far away.
        private void FillRest(float from, float to)
        {
            HutData[] huts = _course.Data(_zoneArea).huts;
            for (int i = 0; huts != null && i < huts.Length && _atRest < ApronPlaces(); i++)
            {
                HutData hut = huts[i];
                if (hut.m < from || hut.m > to || DrawnCount() >= MostDrawn || !_course.TryWidth(_zoneArea, hut.m, out float middle, out float half))
                {
                    continue;
                }

                CrewRunner runner = NextAtRest();
                V3 inside = _course.ToWorld(_zoneArea, hut.m, hut.u);
                int side = hut.u > middle ? 1 : -1;
                V3 deck = _course.ToWorld(_zoneArea, hut.m, middle + (side * (half - DoorstepIn)));
                if (runner == null || Sees(runner, inside) || !IsRoomAt(deck))
                {
                    continue;
                }

                if (runner.Place != CrewPlace.Away)
                {
                    BeginAgain(runner);
                }

                // The first one goes over to the other side of the road, the second one stays on this one.
                CrewPart part = _restParts[runner.Id];
                part.Slip = MayFail() ? part.Slip : Slip.None;
                Prepare(runner, _zone);
                runner.Brain.BeginZone(part, _atRest == 0 ? -side : side);
                runner.Brain.Race();
                Put(runner, inside, 0f, CrewPlace.Road, PlacementReason.LaterArrival);
                runner.StepOut.Begin(inside, deck);
                runner.Used = true;
                _atRest++;
            }
        }

        // First somebody whose card is a mistake here: he sees it on the next stretch. With nobody in reserve it is one whom he left behind.
        private CrewRunner NextAtRest()
        {
            CrewRunner best = null;
            bool reserve = Reserve() > 0;
            foreach (CrewRunner runner in _runners)
            {
                bool better = best == null || (_restParts[runner.Id].Slip != Slip.None && _restParts[best.Id].Slip == Slip.None);
                best = (reserve ? InReserve(runner) : IsCutOff(runner)) && better ? runner : best;
            }

            return best;
        }

        // Whether it stayed behind on the plaza or has banked there while the road fell away behind him. It cannot come after him, and at a high level
        // he is over the first stretch before the 10 s are over after which others begin a new run.
        private bool IsCutOff(CrewRunner runner)
        {
            bool free = runner.TakesPart && !runner.KnockedOut && runner.Id != _heel;
            return free && FallsBehindGate() && Behind(runner) > 0f && runner.LostFor > CutOffFor;
        }

        // Whether fewer have a mistake on their card, or have made it, than one run may show. Only one of those who run on from a rest has one: on that
        // stretch nobody could come in their place.
        private bool MayFail()
        {
            int count = 0;
            foreach (CrewRunner runner in _runners)
            {
                bool card = runner.Place != CrewPlace.Away && runner.Brain.Part.Zone == _zone && runner.Brain.Part.Slip != Slip.None;
                count += card && runner.Brain.Part.Role == CrewRole.Later ? _roster.Data.mostFailures : runner.KnockedOut || card ? 1 : 0;
            }

            return count < _roster.Data.mostFailures;
        }

        private bool IsRoomAt(V3 place)
        {
            foreach (CrewRunner other in _runners)
            {
                V3 feet = other.Motion.State.Feet;
                float dx = feet.X - place.X, dz = feet.Z - place.Z;
                if (other.Place != CrewPlace.Away && ((dx * dx) + (dz * dz) < RestRoom * RestRoom || other.StepOut.Active))
                {
                    return false;
                }
            }

            return true;
        }

        private void SitDown(CrewRunner runner, float from)
        {
            int side = (_seated & 1) == 0 ? -1 : 1;
            float m = from + SitM + (_seated == 0 ? SitStep : 0f);
            V3 spot = _course.ToWorld(_zoneArea, m, _course.CentreU(_zoneArea, m) + (side * SitU));
            runner.Brain.Send(CrewTask.Sit, spot, 0f, true);
            _seated++;
        }

        // It goes on behind him when he has left the next stretch and the rows there are back.
        private void GetUp(CrewRunner runner, int section, float to)
        {
            bool past = _tavi.Area > _zoneArea || (_tavi.Area == _zoneArea && _tavi.M > to);
            if (past && !_course.FadeOf(_zoneArea).IsAwake(section))
            {
                runner.Brain.Race();
            }
        }
    }
}
