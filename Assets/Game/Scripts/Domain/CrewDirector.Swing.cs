using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road under bolsters: the places behind its gate, who runs beside Tavi, the newcomers out of the snow huts in its rests, and who is swept off.
    /// AI_CO_PLAYERS.md sections 4 to 8.
    /// </content>
    public sealed partial class CrewDirector
    {
        // A road begins with bolsters when the first ones are nearer to its gate than this.
        private const float SwingsSoon = 20f;

        // The first one waits so far behind the first group, on the deck between it and the rest; the others before the group, one behind the other.
        private const float BehindFirstGroup = 2f, BeforeFirstGroup = 2.2f, SwingFile = 3.4f, SwingSpotU = 2.05f;

        // Where one stands who has come out of a hut in a rest: metres before the wall, at the side of whoever waits there.
        private const float StepFromWall = 0.7f;

        // How far before Tavi the one beside him may be, under the bolsters or in a rest; and how much farther before him another one has to be to
        // take its place.
        private const float SwingCompanion = 26f, StaysCompanion = 1f;

        private readonly SwingClock[] _swings = new SwingClock[Road.ZoneCount + 1];

        private bool HasSwings(AreaId area)
        {
            return Road.IsZone(area) && area <= Road.Zone(Road.ZoneCount) && _swings[Road.NumberOf(area)] != null;
        }

        // Whether the road behind a gate begins with bolsters.
        private bool BeginsWithSwings(AreaId area)
        {
            return HasSwings(area) && _course.Data(area).swing.groups[0].from < SwingsSoon;
        }

        private void NoteSwings()
        {
            for (int i = 0; i < _dangers.Count; i++)
            {
                if (_dangers[i] is SwingClock clock)
                {
                    _swings[clock.Zone] = clock;
                }
            }
        }

        private V3 SwingSpot(AreaId zone, int number)
        {
            SwingGroupData first = _course.Data(zone).swing.groups[0];
            float m = number == 0 ? first.to + BehindFirstGroup : first.from - BeforeFirstGroup - (SwingFile * (number - 1));
            return _course.ToWorld(zone, m, SwingSpotU);
        }

        // A bolster takes it along over the edge and into the cloud, to the side to which it goes.
        private void SweepOff(CrewRunner runner, in RunnerState state, V3 cause)
        {
            runner.Drop.BeginSwept(state, _course.BesideRoad(state.Area, state.M, cause.X > state.Feet.X ? 1f : -1f));
        }

        // Who runs beside him: the foremost of those who come to the same group as he does, or are under it with him. Whoever is that now stays it
        // until another one is well before it.
        private CrewRunner CompanionUnderSwings()
        {
            CrewRunner best = null;
            float most = -CompanionBehind;
            foreach (CrewRunner runner in _runners)
            {
                RunnerState state = runner.Motion.State;
                float ahead = -Behind(runner);
                bool can = runner.Place == CrewPlace.Road && state.Area == _tavi.Area && runner.Brain.Task == CrewTask.Race && !runner.Drop.Active && !runner.Brain.Slipping
                    && ahead < SwingCompanion && GroupOf(state) == GroupOf(_tavi);
                float place = ahead + (runner.Brain.MayBeBeside ? StaysCompanion : 0f);
                if (can && place > most)
                {
                    best = runner;
                    most = place;
                }
            }

            return best;
        }

        // The group under which one is, or to which it comes next; -1 behind the last one.
        private int GroupOf(in RunnerState state)
        {
            SwingData swing = _course.Data(state.Area).swing;
            int under = SwingClock.GroupAt(swing, state.M);
            return under >= 0 ? under : SwingClock.NextGroup(swing, state.M);
        }

        // Out of a snow hut at the edge of a rest, to the side of whoever waits there, ahead of Tavi.
        private bool ArriveInRest(CrewRunner runner)
        {
            HutData[] huts = HasSwings(_tavi.Area) ? _course.Data(_tavi.Area).huts : null;
            float speed = Math.Max(0f, _tavi.Velocity.Z);
            float farthest = Math.Max(FarthestArrival, ArrivalSeconds * speed);
            for (int i = 0; huts != null && i < huts.Length; i++)
            {
                int side = huts[i].u > 0f ? 1 : -1;
                _course.TryWidth(_tavi.Area, huts[i].m, out float middle, out float half);
                V3 inside = _course.ToWorld(_tavi.Area, huts[i].m, huts[i].u);
                V3 place = _course.ToWorld(_tavi.Area, huts[i].m, middle + (side * (half - StepFromWall)));
                float walk = CrewStepOut.SecondsFor(Math.Abs(place.X - inside.X));
                float ahead = huts[i].m - _tavi.M;
                float least = (_emptyFor > EmptyTime ? NearestArrival : CrewSight.StripAhead + SwapReserve) + (walk * speed);
                if (ahead >= least && ahead <= farthest && !Sees(runner, inside) && IsFree(place, walk))
                {
                    Enter(runner, inside, side);
                    runner.StepOut.Begin(inside, place);
                    return true;
                }
            }

            return false;
        }
    }
}
