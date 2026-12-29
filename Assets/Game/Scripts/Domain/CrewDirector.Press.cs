using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road under presses: the places before its shutter, the ones who have gone in before Tavi because he has to see their mistake, and the
    /// newcomers behind heads that are down. AI_CO_PLAYERS.md sections 4 to 7.
    /// </content>
    public sealed partial class CrewDirector
    {
        // The rest in which those wait who have a mistake before them, from 0, metres behind the heads there, and how many there are at most.
        private const int InsideRest = 1, MostInside = 2;
        private const float InsideM = 3f, InsideStep = 3f;

        // A newcomer stands so far behind the heads that hide it. They do that only while they lie on the floor.
        private const float BehindHeads = 1.6f, OnTheFloor = 0.01f;

        // Beside the middle of the road: nearer to Tavi's line, at the wall, and at the wall of the plaza before the gate.
        private const float HallNear = 3.3f, HallWide = 5.05f, GateWide = 5.7f;

        // Places before a shutter: two beside the opening of the gate and a file at the wall before it. The last three, one in the opening and two
        // before it, may be in the way of a Tavi who stands on the plaza, so they are taken only when so many wait.
        private static readonly float[] ShutterM = { -0.9f, -0.9f, -4f, -6.7f, -9.4f, -0.9f, -4f, -6.7f };
        private static readonly float[] ShutterU = { HallNear, HallWide, -GateWide, -GateWide, -GateWide, -GateWide, 1.3f, 1.3f };

        private readonly PressClock[] _presses = new PressClock[Road.ZoneCount + 1];
        private int _inside;
        private bool _leads;

        private bool HasShutter(AreaId zone)
        {
            PressData press = Road.IsZone(zone) && zone <= Road.Zone(Road.ZoneCount) ? _course.Data(zone)?.press : null;
            return press != null && press.shutter;
        }

        private bool HasPresses(AreaId area)
        {
            return Road.IsZone(area) && _presses[Road.NumberOf(area)] != null;
        }

        // Whether it is too slow to get through the presses of a zone behind a shutter, before which it would stand for good, or over a road that falls
        // away, where the ground would go from under it before Tavi's eyes.
        private bool IsTooSlow(CrewRunner runner, AreaId zone)
        {
            return (HasShutter(zone) || BeginsToFall(zone)) && runner.Level < SpeedLadder.FloorLevel(Road.NumberOf(zone));
        }

        // Nobody of the crew enters such a zone below its floor level. Who comes to it on foot gets there on the plaza before it, as soon as Tavi does
        // not see it.
        private void TrainBeforeShutter()
        {
            foreach (CrewRunner runner in _runners)
            {
                AreaId area = runner.Motion.State.Area;
                bool there = Road.IsPlaza(area) && (runner.Place == CrewPlace.Road || runner.Place == CrewPlace.Apron);
                if (there && IsTooSlow(runner, area + 1) && Unseen(runner))
                {
                    Prepare(runner, Road.NumberOf(area + 1));
                }
            }
        }

        private void NotePresses()
        {
            for (int i = 0; i < _dangers.Count; i++)
            {
                if (_dangers[i] is PressClock clock)
                {
                    _presses[clock.Zone] = clock;
                }
            }
        }

        private V3 ShutterSpot(AreaId zone, int number)
        {
            int place = Math.Min(number, ShutterM.Length - 1);
            V3 line = _course.ToWorld(zone, 0f, ShutterU[place]);
            return new V3(line.X, line.Y, line.Z + ShutterM[place]);
        }

        private V3 InsideSpot(AreaId zone, int number)
        {
            PressData press = _course.Data(zone).press;
            float m = PressClock.StartOf(press, InsideRest) + press.length + InsideM + (InsideStep * number);
            return _course.ToWorld(zone, m, (number & 1) == 0 ? HallNear : -HallNear);
        }

        private V3 LeaderSpot(AreaId zone)
        {
            PressData press = _course.Data(zone).press;
            return _course.ToWorld(zone, PressClock.StartOf(press, 0) + press.length + InsideM, HallNear);
        }

        // Behind the cut of a head start. Everybody who has a mistake before it has gone in already, and one goes ahead of Tavi; the others warm up
        // before the shutter. All run in the same opening, so nobody could get ahead of him there: he would see no mistake, and nobody at all
        // when he loses not a moment himself.
        private void LineUpAtShutter(int zone, AreaId area)
        {
            int before = 0;
            bool drawn = !_deck.SomebodyFailsAtGate(_run, zone) || _starters.Exists(id => _deck.FailsAtGate(_run, zone, id));
            int clumsy = drawn || _starters.Count == 0 ? -1 : _starters[_deck.Clumsiest(zone, _starters, _starters.Count)];
            foreach (int id in _starters)
            {
                bool goesIn = _inside < MostInside && (id == clumsy || _deck.FailsAtGate(_run, zone, id));
                bool leads = !goesIn && !_leads && _starters.Count > ApronPlaces() + 1;
                if (!goesIn && !leads && before >= ApronPlaces())
                {
                    continue;
                }

                _leads |= leads;
                V3 spot = goesIn ? InsideSpot(area, _inside++) : leads ? LeaderSpot(area) : ShutterSpot(area, before++);
                Put(_runners[id], spot, 0f, CrewPlace.Apron, PlacementReason.HallOpening);
                _runners[id].Brain.Send(CrewTask.WarmUp, spot, 0f, false);
            }
        }

        // The same before Tavi comes to that gate on foot: while the heads there are down he does not see who stands behind them.
        private void FillInside()
        {
            AreaId next = NextZone(_zone);
            bool near = _tavi.Area == _zoneArea && _tavi.M >= _course.LengthOf(_zoneArea) - ApronBeforeEnd;
            if (!near || !HasShutter(next) || EndsHere(CourseMap.PlazaBehind(_zone)) || DrawnCount() >= MostDrawn || IsAloneBeforeHut())
            {
                return;
            }

            // When nobody has drawn a mistake there, the first one who goes in makes it.
            CrewRunner runner = _inside < MostInside ? NextAnew(true) : null;
            bool nobody = _inside == 0 && _deck.SomebodyFailsAtGate(_run, _zone + 1) && !Array.Exists(_runners, one => one.TakesPart && one.FailsNext);
            runner = runner == null && nobody ? NextAnew(false) : runner;
            bool leads = runner == null && !_leads;
            runner = leads ? NextAnew(false) : runner;
            V3 spot = leads ? LeaderSpot(next) : InsideSpot(next, _inside);
            if (runner == null || Sees(runner, spot))
            {
                return;
            }

            _leads |= leads;
            _inside += leads ? 0 : 1;
            StartAnew(runner);
            Prepare(runner, _zone + 1);
            runner.Used = true;
            Put(runner, spot, 0f, CrewPlace.Apron, PlacementReason.NextApron);
            runner.Brain.Send(CrewTask.WarmUp, spot, 0f, false);
        }

        // Whether Tavi has nobody before him while a hut is still ahead: then the reserve is needed there first.
        private bool IsAloneBeforeHut()
        {
            HutData[] huts = _emptyFor > 0f ? _course.Data(_zoneArea).huts : null;
            return huts != null && huts.Length > 0 && huts[huts.Length - 1].m > _tavi.M + NearestArrival;
        }

        // Behind the next heads that are down, on the side that Tavi leaves free.
        private bool ArriveBehindHeads(CrewRunner runner)
        {
            PressClock clock = _presses[Road.NumberOf(_tavi.Area)];
            PressData press = clock == null ? null : _course.Data(_tavi.Area).press;
            for (int pair = press == null ? -1 : PressClock.NextPair(press, _tavi.M); pair >= 0 && pair < press.count - 1; pair++)
            {
                PressPhase phase = clock.PhaseOf(pair);
                float m = PressClock.StartOf(press, pair) + press.length + BehindHeads;
                float ahead = m - _tavi.M;
                if (ahead > FarthestArrival)
                {
                    return false;
                }

                if (ahead < NearestArrival || phase.Step != PressStep.Down || phase.Height > OnTheFloor || Crowded(m))
                {
                    continue;
                }

                int side = _tavi.U > 0f ? -1 : 1;
                V3 at = _course.ToWorld(_tavi.Area, m, side * HallNear);
                if (!Sees(runner, at))
                {
                    Enter(runner, at, side);
                    runner.Brain.ComesIn();
                    return true;
                }
            }

            return false;
        }

        // Whether a place on the road lies under presses, or so near before them that one would have to run at once.
        private bool UnderPresses(AreaId area, float m)
        {
            PressData press = Road.IsZone(area) ? _course.Data(area)?.press : null;
            return press != null && (PressClock.PairAt(press, m) >= 0 || PressClock.PairAt(press, m + BehindHeads) >= 0);
        }
    }
}
