using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// Zones 4 to 9: who may be near Tavi where the road is narrow, the places behind their gates, and who has fallen off a deck.
    /// AI_CO_PLAYERS.md sections 4 and 8.
    /// </content>
    public sealed partial class CrewDirector
    {
        // Within 30 m of Tavi run three at most: the nearest two before him and the nearest one behind him. Two metres more, so that
        // nobody goes in and out at the limit.
        private const float NearHim = 32f;
        private const int MostNear = 3, NearBefore = 2, NearBehind = 1;

        // Who is farther behind him than this has only just come near, and goes away again when there are more than three. So does one who waits
        // for him in the alley, while others are still behind him.
        private const float JoinsFrom = 24f;

        // Behind a gate with a narrow deck two start in file, as far ahead as Tavi lets them run off, and he sees them well.
        private const float FileFrom = 25f, FileStep = 3.5f, FileSide = 0.9f, SetsOffSlack = 0.4f;

        // Nobody comes out from behind the gate any more when Tavi is nearer to it than this: he would catch it up on the deck.
        private const float FillsFrom = 35f;

        // Behind a gate with a wide road they stand left of Tavi's way, wherever in the gate he comes through, in files of four.
        private const float WideSide = 4.4f;
        private const int WideFile = 4;

        // Gust Alley: one waits in the first pocket, the next one beside the way of a Tavi who begins there with a head start. Both stand on the
        // hill side, because he comes from the sky side.
        private const float PocketSpotM = 16.6f, PaceSpotM = 1f, AlleySpotU = 2f;

        // Where one stands who has come out of a hut, and how far everybody else has to be from there.
        private const float DoorstepU = 2.1f, DoorstepRoom = 2.5f;

        // Who stands before it in the pocket may go back a little to let another one stand.
        private const float StepsBack = 2f;

        // Room between that place and Tavi's strip, and the seconds for the way to the other half of the deck.
        private const float DoorstepSpare = 0.3f, GoesOver = 0.7f;

        // So far before a column stands one who comes from behind.
        private const float PocketEnd = 1f;

        // How far before Tavi somebody counts as beside him, and how far it may fall behind before somebody else takes its place.
        private const float CompanionAhead = 18f, CompanionBehind = 2f;

        private readonly CrewFiles _files;

        private bool NarrowBehindGate => CrewFiles.BeginsNarrow(_course, NextZone(_zone));

        // Who may be near Tavi on a narrow road. One who is near and may not be there falls behind or runs on, and until it is away
        // nobody else comes in.
        private void MakeRoom()
        {
            if ((int)_tavi.Area < (int)Road.Behind(CrewFiles.FirstZone - 1))
            {
                return;
            }

            ChooseCompanion();
            int near = 0;
            foreach (CrewRunner runner in _runners)
            {
                near += InFile(runner) && Math.Abs(Behind(runner)) < NearHim && !SitsSoon(runner) ? 1 : 0;
            }

            foreach (CrewRunner runner in _runners)
            {
                float behind = Behind(runner);
                bool there = InFile(runner) && Math.Abs(behind) < NearHim;
                int nearer = 0;
                foreach (CrewRunner other in _runners)
                {
                    float his = Behind(other);
                    bool goes = other.Place != CrewPlace.Away && other.Choice != PlazaChoice.Bank && other.Brain.Task != CrewTask.Sit && !SitsSoon(other);
                    bool counts = other != runner && goes && (his > 0f) == (behind > 0f);
                    nearer += counts && (Math.Abs(his) < Math.Abs(behind) || (his == behind && other.Id < runner.Id)) ? 1 : 0;
                }

                bool first = nearer < (behind > 0f ? NearBehind : NearBefore);
                float joins = behind > 0f || _tavi.Area == AreaId.Zone4 ? JoinsFrom : NearHim;
                bool stays = there && (Math.Abs(behind) < joins || near <= MostNear);
                bool may = first && (stays || near < MostNear);
                near += may && !there && runner.Place != CrewPlace.Away ? 1 : 0;
                runner.Brain.MayBeNear = may;
                runner.Brain.IsOneTooMany = behind <= 0f && nearer >= MostNear;
            }
        }

        // On a narrow piece of the road. Where there is room to pass, as many may be as anywhere else.
        private bool InFile(CrewRunner runner)
        {
            RunnerState state = runner.Motion.State;
            return runner.Place != CrewPlace.Away && Road.IsZone(state.Area) && _course.TryWidth(state.Area, state.M, out _, out float half)
                && half * 2f < CrewSight.NarrowRoad;
        }

        // The places behind the gates of zones 4 to 9.
        private V3 LaterSpot(AreaId next, int number)
        {
            AreaData plaza = _course.Data(CourseMap.PlazaBehind(_zone));
            if (next == AreaId.Zone4)
            {
                return _course.ToWorld(next, number == 0 ? PocketSpotM : PaceSpotM + (FileStep * (number - 1)), AlleySpotU);
            }

            if (HasShutter(next))
            {
                return ShutterSpot(next, number);
            }

            if (BeginsWithBelts(next))
            {
                return BeltApronSpot(next, number);
            }

            if (BeginsWithSwings(next))
            {
                return SwingSpot(next, number);
            }

            if (NarrowBehindGate)
            {
                return SpotInFile(next, number);
            }

            // The two of the apron and two more along the left wall, then a file beside them.
            float m = plaza.crew.apronM[0] + (GoerAlong * (number % WideFile));
            return _course.ToWorld(next, m, WideSide - (GoerSide * (number / WideFile)));
        }

        private V3 SpotInFile(AreaId area, int number)
        {
            float at = FileFrom + (FileStep * number);
            return _course.ToWorld(area, at, _course.CentreU(area, at) + ((number & 1) == 0 ? FileSide : -FileSide));
        }

        // The place on a plaza for the next one who comes. Behind zones 4 to 9 most come late, off the deck, when some have gone on already:
        // there the first free place of the front row counts. Else one would run to and fro before whoever stands in front of its place.
        private int SlotFrom(int next, AreaId plaza)
        {
            int free = -1;
            for (int slot = SlotM.Length - 1; slot >= 0 && Road.NumberOf(plaza) >= CrewFiles.FirstZone; slot--)
            {
                bool front = SlotU[slot] == SlotU[0];
                free = !Taken(slot, plaza) && (front || free < 0 || SlotU[free] != SlotU[0]) ? slot : free;
            }

            return free >= 0 ? free : next % SlotM.Length;
        }

        private bool Taken(int slot, AreaId plaza)
        {
            foreach (CrewRunner other in _runners)
            {
                // Who goes on has a place behind the gate instead.
                if (other.Slot == slot && other.Place == CrewPlace.Road && other.Choice != PlazaChoice.Go && other.Motion.State.Area == plaza)
                {
                    return true;
                }
            }

            return false;
        }

        // From the plaza onto a narrow deck. As long as a place ahead is free it goes there; the others stay where they stand and follow Tavi.
        private void GoInFile(CrewRunner runner, bool ahead)
        {
            if (ahead || _apronFilled < ApronPlaces())
            {
                runner.Slot = ahead ? runner.Slot : _apronFilled++;
                runner.Brain.Send(CrewTask.WarmUp, ApronSpot(runner.Slot), 0f, true);
            }
        }

        // Whether one of those who wait on the deck behind this zone's gate has to set off now, or has done so in this step.
        private bool SetsOffInFile()
        {
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                bool here = state.Area == _zoneArea && (runner.Place == CrewPlace.Apron || runner.Place == CrewPlace.Road);
                if (here && (runner.Brain.Task == CrewTask.Race || state.Feet.Z - _tavi.Feet.Z <= runner.Brain.SetsOffAt(state, _views) + SetsOffSlack))
                {
                    return true;
                }
            }

            return false;
        }

        // Only zone 1 has powder to climb out of. Who falls beside a later deck is out of this run at the same depth as Tavi.
        private void FallAway(CrewRunner runner, in RunnerState state)
        {
            if (KnockOutTimeline.HasFallen(state, _course.RoadY(state.Feet.Z)))
            {
                Lose(runner);
                runner.Drop.BeginFall(state);
            }
        }

        private void DropAway(CrewRunner runner, float dt)
        {
            if ((runner.Drop.Drive(runner.Motion, _course, dt) & TimelineEvents.Poof) != 0)
            {
                GoneInCloud?.Invoke(runner.Id, runner.Motion.State.Feet);
                Remove(runner);
            }
        }

        // ---- Gust Alley

        // Out of a snow hut beside a pocket and onto the deck, ahead of Tavi. Nobody may be at its doorway meanwhile.
        private bool ArriveFromHut(CrewRunner runner)
        {
            if (!HasRoomAhead())
            {
                return false;
            }

            // A Tavi who waits for the pause runs on at once.
            HutData[] huts = _course.Data(AreaId.Zone4).huts;
            float speed = SpeedLadder.TopSpeed(_taviLevel);
            float farthest = Math.Max(FarthestArrival, ArrivalSeconds * speed);
            for (int i = 0; huts != null && i < huts.Length; i++)
            {
                V3 inside = _course.ToWorld(AreaId.Zone4, huts[i].m, huts[i].u);
                V3 deck = _course.ToWorld(AreaId.Zone4, huts[i].m, huts[i].u > 0f ? DoorstepU : -DoorstepU);
                float walk = CrewStepOut.SecondsFor(Math.Abs(deck.X - inside.X));

                // Close before Tavi only when he leaves it that half of the deck. Else it needs the time to go over to the other one.
                bool beside = Math.Abs(deck.X - _tavi.Feet.X) > CrewSight.NarrowStripHalf + DoorstepSpare;
                float least = _emptyFor > EmptyTime && beside ? NearestArrival : CrewSight.StripAhead + SwapReserve;
                least += (walk + (beside ? 0f : GoesOver)) * speed;
                float ahead = huts[i].m - _tavi.M;
                if (ahead >= least && ahead <= farthest && !Sees(runner, inside) && IsFree(deck, walk))
                {
                    Enter(runner, inside, huts[i].u > 0f ? 1 : -1);
                    runner.StepOut.Begin(inside, deck);
                    return true;
                }
            }

            return false;
        }

        // Whether one more before Tavi would not be the third one there, nor the fourth one near him.
        private bool HasRoomAhead()
        {
            int near = 0;
            int before = 0;
            foreach (CrewRunner runner in _runners)
            {
                float ahead = -Behind(runner);
                bool counts = InFile(runner) && ahead < NearHim;
                near += counts && ahead > -NearHim ? 1 : 0;
                before += counts && ahead > 0f ? 1 : 0;
            }

            return before < NearBefore && near < MostNear;
        }

        // Whether nobody comes near a place on the road within so many seconds.
        private bool IsFree(V3 place, float seconds)
        {
            if (Passes(_tavi, place, Math.Max(0f, _tavi.Velocity.Z) * seconds))
            {
                return false;
            }

            // Who stands in a pocket may set off in the next step.
            foreach (CrewRunner other in _runners)
            {
                if (other.Place != CrewPlace.Away && Passes(other.Motion.State, place, SpeedLadder.TopSpeed(other.Level) * seconds))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool Passes(in RunnerState runner, V3 place, float way)
        {
            float now = runner.Feet.Z - place.Z;
            return now + way > -DoorstepRoom && now < DoorstepRoom + StepsBack;
        }

        // Tavi stands in a pocket: somebody comes running from the pocket behind him and goes past him, when nobody else is behind him.
        private bool TryPocketBehind(ref float m)
        {
            WindData wind = _course.Data(AreaId.Zone4).wind;
            int column = WindClock.ColumnAt(wind, m);
            m = column >= 0 ? WindClock.StartOf(wind, column) - PocketEnd : m;
            int near = 0;
            foreach (CrewRunner runner in _runners)
            {
                // Those who wait for him one pocket farther on are near him as soon as he runs.
                float behind = Behind(runner);
                bool there = runner.Place != CrewPlace.Away && behind <= NearHim && behind >= -NearHim - wind.every;
                near += !there ? 0 : behind > 0f ? MostNear : 1;
            }

            return m > 0f && near < MostNear;
        }

        // On the deck of the alley one may run beside Tavi, on the half that he leaves free: the one before him who is there already, else the
        // farthest one of those who are too near to him for a file.
        private void ChooseCompanion()
        {
            CrewRunner best = HasSwings(_tavi.Area) ? CompanionUnderSwings() : null;
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                float ahead = -Behind(runner);
                bool runs = runner.Place == CrewPlace.Road && state.Area == AreaId.Zone4 && _tavi.Area == AreaId.Zone4 && runner.Brain.Task == CrewTask.Race;
                bool can = runs && ahead < CompanionAhead && ahead > (runner.Brain.MayBeBeside ? -CompanionBehind : 0f);
                bool better = best == null || (runner.Brain.MayBeBeside && !best.Brain.MayBeBeside)
                    || (runner.Brain.MayBeBeside == best.Brain.MayBeBeside && ahead > -Behind(best));
                best = can && better ? runner : best;
            }

            foreach (CrewRunner runner in _runners)
            {
                runner.Brain.MayBeBeside = runner == best;
            }
        }

        // Whether anybody else makes its mistake now: in the alley and on a road that falls from the first step of it to the cloud below the deck,
        // under the presses and on the belts until it is gone from the wall.
        private bool AnotherSlips(CrewRunner runner)
        {
            foreach (CrewRunner other in _runners)
            {
                RunnerState state = other.Motion.State;
                if (other != runner && other.Place == CrewPlace.Road && (HasPresses(state.Area) || HasBelts(state.Area)) && (other.Brain.Slipping || other.Tumble.Active))
                {
                    return true;
                }

                if (other != runner && other.Place == CrewPlace.Road && HasSwings(state.Area) && (other.Brain.Slipping || other.Drop.Active))
                {
                    return true;
                }

                bool there = other != runner && other.Place == CrewPlace.Road && (state.Area == AreaId.Zone4 || IsOnFade(state));
                if (there && (other.Brain.Slipping || other.Drop.Active || state.Mode == RunnerMode.Air || state.Mode == RunnerMode.Fallen))
                {
                    return true;
                }
            }

            return false;
        }
    }
}
