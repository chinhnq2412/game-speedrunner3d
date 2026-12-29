using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// A road with belts: the start on its apron, the newcomers out of the hatches under the lamp frames, and the places where nobody may be put
    /// down. AI_CO_PLAYERS.md sections 4 to 7.
    /// </content>
    public sealed partial class CrewDirector
    {
        // A road begins with belts when the first ones are nearer to its gate than this.
        private const float BeltsSoon = 20f;

        // So far before that gate Tavi is when the first one rolls off. Then it is out of his strip as he comes through.
        // The one behind it follows when Tavi is so near to it.
        private const float RollsOffBefore = 12f, ClimbsBefore = 20f, PaceLead = 14f;

        // On the apron they stand left of his way, two and two.
        private const float ApronWide = 4.9f, ApronFile = 1.7f;

        // After a head start the first one is on the belts already, on one that runs back: metres behind the first roller.
        private const float FirstOnBelts = 14f;

        /// <summary>Metres from the middle of the road to the middle of a hatch: it lies in the rest under its frame, near the wall.</summary>
        public const float HatchU = 4.9f;

        // The shaft of a hatch is as deep as whoever comes is tall, and a little more.
        private const float HatchSpare = 0.15f;

        // The lead over Tavi with which it runs on from there, and the seconds until it is on the belts at the least.
        private const float RunsAt = 27f, ArrivesIn = 1.4f;

        // One who comes from behind starts before the slot, or so far behind it that no belt carries it back into the roller.
        private const float BeforeSlot = 3f, BehindSlot = 7f;

        private readonly BeltRoad[] _beltRoads;
        private readonly BeltClock[] _belts = new BeltClock[Road.ZoneCount + 1];

        // Whether somebody has set off before the next zone opens.
        private bool _rolledOff;

        private bool HasBelts(AreaId area)
        {
            return Road.IsZone(area) && area <= Road.Zone(Road.ZoneCount) && _belts[Road.NumberOf(area)] != null;
        }

        // Whether the road behind a gate begins with belts.
        private bool BeginsWithBelts(AreaId area)
        {
            return HasBelts(area) && _beltRoads[Road.NumberOf(area)].Belts.blocks[0].m < BeltsSoon;
        }

        // How much faster whoever knows the lamps gets along on a road; 0 without belts.
        private float CarriedBy(AreaId area)
        {
            return HasBelts(area) ? _course.Data(area).belts.forward * _belts[Road.NumberOf(area)].Pace : 0f;
        }

        private void NoteBelts()
        {
            for (int i = 0; i < _dangers.Count; i++)
            {
                if (_dangers[i] is BeltClock clock)
                {
                    _belts[clock.Zone] = clock;
                }
            }
        }

        private V3 BeltApronSpot(AreaId zone, int number)
        {
            float[] rows = _course.Data(Road.Behind(Road.NumberOf(zone) - 1)).crew.apronM;
            return _course.ToWorld(zone, rows[1 - (number & 1)], ApronWide - (ApronFile * (number / 2)));
        }

        // Tavi comes up to the gate: the first one on the apron sets off, once. Should he stop before the gate all the same, it is the only one who
        // is on the belts, and the plaza stays as it is.
        private void RollOff()
        {
            CrewRunner first = null;
            foreach (CrewRunner runner in _runners)
            {
                bool waits = runner.Place == CrewPlace.Apron && runner.Brain.Task != CrewTask.Race && runner.Motion.State.Area == NextZone(_zone) && !WaitsAhead(runner);
                first = waits && (first == null || runner.Motion.State.Feet.Z > first.Motion.State.Feet.Z) ? runner : first;
            }

            if (first == null || _rolledOff)
            {
                return;
            }

            _rolledOff = true;
            first.Place = CrewPlace.Road;
            first.Brain.Race();
        }

        // Behind the cut of a head start. Tavi stands at the gate, so the first one is on the belts and lets him come.
        private void LineUpOnBelts(AreaId area)
        {
            BeltRoad road = _beltRoads[Road.NumberOf(area)];
            int helps = _belts[Road.NumberOf(area)].PhaseOf(0).Helps;
            V3 spot = _course.ToWorld(area, road.RollerM(0) + FirstOnBelts, road.MiddleOf(0, helps == 1 ? 2 : 1));
            Put(_runners[_starters[0]], spot, 0f, CrewPlace.Road, PlacementReason.HallOpening);
        }

        // Out of a hatch in the rest before a roller, far enough before Tavi that it runs when he is there.
        private bool ArriveFromHatch(CrewRunner runner)
        {
            AreaData zone = _course.Data(_tavi.Area);
            float[] places = HasBelts(_tavi.Area) && zone.crew != null ? zone.crew.entryM : null;
            float deep = runner.Member.height + HatchSpare;
            float rises = CrewStepOut.SecondsFor(deep);
            float speed = SpeedLadder.TopSpeed(_taviLevel) + CarriedBy(_tavi.Area);

            // What Tavi gains meanwhile: his legs, and the belt under him.
            _belts[Road.NumberOf(_tavi.Area)].Ride(_tavi, out _, out float ride);
            float comes = rises * Math.Max(0f, _tavi.Velocity.Z + ride);
            for (int i = 0; places != null && i < places.Length; i++)
            {
                // On the side of the belt that will help it, or where Tavi is not.
                int side = SideOfHelp(places[i] - _tavi.M, places[i]);
                V3 floor = _course.ToWorld(_tavi.Area, places[i], side * HatchU);
                var under = new V3(floor.X, floor.Y - deep, floor.Z);
                float ahead = places[i] - _tavi.M;
                float least = _emptyFor > EmptyTime ? NearestArrival : CrewSight.StripAhead + SwapReserve;
                least += comes;
                if (ahead < least || ahead > Math.Max(FarthestArrival, ArrivalSeconds * speed) || Crowded(places[i]) || Sees(runner, under))
                {
                    continue;
                }

                Enter(runner, under, side);
                runner.Brain.ComesUp();
                runner.StepOut.Begin(under, floor);
                return true;
            }

            return false;
        }

        // The side on which the belt lies that helps behind a rest when a newcomer runs on from there: that is when Tavi has come near enough.
        private int SideOfHelp(float ahead, float m)
        {
            int zone = Road.NumberOf(_tavi.Area);
            BeltRoad road = _beltRoads[zone];
            BeltClock clock = _belts[zone];
            int block = road.RollerFrom(m);
            if (block < 0 && HillOf(_tavi.Area) != null)
            {
                return _tavi.U > 0f ? -1 : 1;
            }

            block = Math.Max(0, block);
            float speed = Math.Max(StandingSpeed, _tavi.Velocity.Z + (road.Belts.forward * clock.Pace));
            double then = clock.Started ? clock.Time + (Math.Max(ArrivesIn, (ahead - RunsAt) / speed) * clock.Pace) : 0.0;
            float middle = road.MiddleOf(block, BeltClock.PhaseOf(road.Belts, then, block).Helps);
            return middle > 1f ? 1 : middle < -1f ? -1 : _tavi.U > 0f ? -1 : 1;
        }

        // Where one comes from behind a Tavi who stands: not right before a roller, and not on a belt that takes it back there.
        private float OffTheSlot(AreaId area, float m)
        {
            BeltRoad road = HasBelts(area) ? _beltRoads[Road.NumberOf(area)] : null;
            int block = road == null ? -1 : road.BlockFrom(m);
            float slot = block < 0 ? 0f : road.Belts.blocks[block].m;
            return block >= 0 && m > slot - BeforeSlot && m < slot + BehindSlot ? slot - BeforeSlot : m;
        }
    }
}
