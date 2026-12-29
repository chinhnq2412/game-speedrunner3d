using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// Errands: the hall, the plazas and the start aprons. There is no path search. In the hall it goes along fixed ways: the free
    /// lane between the runway and the stands or bays, the open ground before the gate, and a ring just inside the Charge Loop.
    /// </content>
    public sealed partial class CrewBrain
    {
        private const float HallEnd = 31f;
        private const float GateLane = 3.4f;
        private const float WalkShare = 0.7f;
        private const float LaneX = 4.9f;
        private const float GateGroundY = 25f;
        private const float GateGroundHalf = 6f;
        private const float CrossY = 26.5f;
        private const float RingWay = 20.2f;
        private const float InnerRadius = 18.6f;
        private const float GateAngle = 62f;
        private const float PostEdge = 3.7f;
        private const float GateInside = 29.6f;
        private const float RunwayHalf = 3f;
        private const float RunwayFree = 10f;
        private const float WarmUpRadius = 0.55f;
        private const float WarmUpShare = 0.32f;
        private const float MakeWayWithin = 1f;
        private const float MakeWayLength = 1.5f;
        private const float MakeWayTime = 0.4f;
        private const float PastBank = 1.5f;
        private const float Approach = 3f;
        private const float ShortRest = 2f;
        private const float QuickAside = 3f;
        private const float EdgeLook = 0.35f;
        private const float PastFrom = 3f;
        private const float StepsAside = 0.5f;
        private const float NearSpot = 4f;

        // After so many seconds on the way to its place on a plaza it takes the nearest one that it can get to.
        private const float WalksLong = 6f;

        private int _wayOut;
        private float _outIn = float.MaxValue;
        private V3 _spot;
        private float _spotYaw;
        private float _share = WalkShare;
        private float _walks;
        private float _aside;
        private float _asideX;
        private float _asideZ;

        /// <summary>Gets the spot of the present task.</summary>
        public V3 Spot => _spot;

        /// <summary>Gives it an errand.</summary>
        /// <param name="task">What to do there.</param>
        /// <param name="spot">World point.</param>
        /// <param name="yaw">Heading while it stands there, degrees.</param>
        /// <param name="hurry">Runs instead of jogging.</param>
        public void Send(CrewTask task, V3 spot, float yaw, bool hurry)
        {
            Task = task;
            _spot = spot;
            _spotYaw = yaw;
            _share = hurry ? 1f : WalkShare;
            _walks = 0f;
            AtSpot = false;
            WantsRing = false;
        }

        private RunnerInput ThinkTask(in RunnerState self, in RunnerState tavi)
        {
            if (self.Mode == RunnerMode.Ring)
            {
                WantsRing = Task == CrewTask.Ring;
                State = CrewState.Ring;
                return WantsRing ? default : Leave(self);
            }

            if (Task != CrewTask.Ring && TryMakeWay(self, tavi, out RunnerInput aside))
            {
                State = CrewState.Yield;
                return aside;
            }

            if (self.Feet.Z > GateInside && self.Feet.Z < HallEnd + GateGroundHalf && (Task == CrewTask.Loop || _spot.Z < GateInside))
            {
                // From the road into the hall: out from behind a post first, then straight through the opening.
                float x = self.Feet.X;
                bool post = Math.Abs(x) > PostEdge;
                State = CrewState.Walk;
                return Towards(self, post ? Math.Sign(x) * GateLane : x, post ? self.Feet.Z : self.Feet.Z - 2f, WalkShare);
            }

            if (Task == CrewTask.Loop)
            {
                return ThinkLoop(self, tavi);
            }

            float dx = _spot.X - self.Feet.X;
            float dz = _spot.Z - self.Feet.Z;
            float distance = (float)Math.Sqrt(dx * dx + dz * dz);
            CrewTask task = CanCircle(self) ? Task : CrewTask.Stand;
            float slack = task == CrewTask.WarmUp ? WarmUpRadius + 0.5f : AtSpot ? 0.5f : 0.25f;
            AtSpot = distance < slack;
            _walks = AtSpot ? 0f : _walks + Thought;
            if (!AtSpot && Task == CrewTask.Stand && _walks > WalksLong && TryPlaceNear(self, tavi, out V3 near))
            {
                // Tavi and the others close the way to its place: this one is as good.
                _spot = near;
                _plans.Set(_part.Id, _spot);
                _walks = 0f;
                AtSpot = near.X == self.Feet.X && near.Z == self.Feet.Z;
            }

            if (!AtSpot)
            {
                State = CrewState.Walk;
                return self.Area == AreaId.Hall ? HallWay(self, tavi) : RoadWay(self, tavi);
            }

            switch (task)
            {
                case CrewTask.WarmUp:
                    State = CrewState.Apron;
                    return Circle(self);
                case CrewTask.Ring:
                    State = CrewState.Ring;
                    WantsRing = _speed < StandingSpeed;
                    return default;
                default:
                    State = CrewState.Idle;
                    return _speed > StandingSpeed ? default : Face(self, _spotYaw);
            }
        }

        // The nearest place to stand on a plaza, from the one behind Belt Town on: where it is, or one with a free way to it.
        private bool TryPlaceNear(in RunnerState self, in RunnerState tavi, out V3 place)
        {
            place = self.Feet;
            if (!Road.IsPlaza(self.Area) || self.Area < AreaId.Plaza6)
            {
                return false;
            }

            if (MayStand(self, tavi, self.M, self.U))
            {
                return true;
            }

            float best = float.MaxValue;
            for (float m = 1f; m < _map.Data(self.Area).go.lineM - (PastBank * 2f); m += 1f)
            {
                _map.TryWidth(self.Area, m, out float middle, out float half);
                for (float u = middle - half + RoadSide; u <= middle + half - RoadSide; u += 1f)
                {
                    float way = Length(m - self.M, u - self.U);
                    V3 there = _map.ToWorld(self.Area, m, u);

                    // Not the one that it has not got to.
                    if (way < best && Length(there.X - _spot.X, there.Z - _spot.Z) > CrewPlans.Side && MayStand(self, tavi, m, u))
                    {
                        best = way;
                        place = there;
                    }
                }
            }

            return best < float.MaxValue;
        }

        // Off the Bank key and before the gate, nobody next to it, and neither Tavi's strip nor anybody on the straight way to it.
        private bool MayStand(in RunnerState self, in RunnerState tavi, float m, float u)
        {
            AreaData plaza = _map.Data(self.Area);
            bool off = Length(m - plaza.bank.m, u - plaza.bank.u) > (plaza.bank.diameter * 0.5f) + PastBank;
            float line = LineOf(tavi);
            if (!off || m >= plaza.go.lineM - (PastBank * 2f) || (BesideTavi(tavi) && (u - line) * (self.U - line) <= 0f) || !_plans.IsFree(_part.Id, _map.ToWorld(self.Area, m, u)))
            {
                return false;
            }

            int steps = 1 + (int)(Length(m - self.M, u - self.U) / BodySize * 2f);
            for (int step = 0; step <= steps; step++)
            {
                float atM = self.M + ((m - self.M) * step / steps);
                float atU = self.U + ((u - self.U) * step / steps);
                float ahead = _ahead + atM - self.M;
                if (OnRoad(tavi) && ahead > -_near && ahead < CrewSight.StripAhead + StripMargin && InsideStrip(atU, line, CrewSight.StripHalf + StripMargin))
                {
                    return false;
                }

                for (int i = 0; i < _crew.Count; i++)
                {
                    RunnerState other = _crew[i].State;
                    if (_crew[i].Drawn && _crew[i].Id != _part.Id && other.Area == self.Area && Length(other.M - atM, other.U - atU) < CrewPlans.Side)
                    {
                        return false;
                    }
                }
            }

            return true;
        }

        // The Spin Ring is left as Tavi leaves it: a push to the side.
        private static RunnerInput Leave(in RunnerState self)
        {
            double yaw = self.Yaw * Math.PI / 180.0;
            return new RunnerInput { MoveX = (float)Math.Cos(yaw), MoveZ = -(float)Math.Sin(yaw) };
        }

        private RunnerInput Circle(in RunnerState self)
        {
            float fromX = self.Feet.X - _spot.X;
            float fromZ = self.Feet.Z - _spot.Z;
            float distance = (float)Math.Sqrt(fromX * fromX + fromZ * fromZ);
            if (distance < 0.05f)
            {
                return Push(_side, 0.3f, WarmUpShare);
            }

            float pull = (distance - WarmUpRadius) * 2f;
            return Push(_side * fromZ / distance - fromX / distance * pull, -_side * fromX / distance - fromZ / distance * pull, WarmUpShare);
        }

        // ---- on the road

        private RunnerInput RoadWay(in RunnerState self, in RunnerState tavi)
        {
            float dx = _spot.X - self.Feet.X;
            float dz = _spot.Z - self.Feet.Z;
            if (Task != CrewTask.Cheer && dz > -NearSpot && OnLaterRoad(self.Area) && CrewFiles.BeginsNarrow(_map, _map.AreaAt(_spot.Z)))
            {
                // Its place lies on the narrow road behind the gate: along the line there, and the last metres straight to it.
                return dz > NearSpot ? ThinkLane(self, tavi, true) : Towards(self, _spot.X, _spot.Z, _share);
            }

            if (Task == CrewTask.Cheer)
            {
                // The director has chosen this place in the picture beside Tavi, and nobody else takes it.
                _plans.Set(_part.Id, _spot);
            }
            else if (CourseMap.IsPlaza(self.Area) && BesideTavi(tavi) && self.U > LineOf(tavi) && -_spot.X < LineOf(tavi))
            {
                // Its place is on the other side of Tavi's way. It waits past the Bank key, where it is in nobody's way.
                return WaitPastBank(self, tavi, _map.Data(self.Area));
            }

            if (Task != CrewTask.Cheer && CrossesBefore(self, tavi, -_spot.X))
            {
                dx = 0f;
            }

            bool shutter = Task != CrewTask.Cheer && Road.IsPlaza(self.Area) && PressesAt(_map, self.Area) != null;
            if (shutter)
            {
                float du = -_spot.X - self.U;
                dx = ThroughGate(self, _map.Data(self.Area).go, -_spot.X, ref du, ref dz) ? -du : dx + PastFile(-_spot.X, dz);
            }

            float share = Math.Min(_share, (float)Math.Sqrt(dx * dx + dz * dz) / (_top * Thought * 1.5f));
            RunnerInput input = Respect(self, tavi, dx, dz, share);
            if (shutter)
            {
                // It brakes for its place. A quick one would run past it to the shutter, and stand there in Tavi's way.
                input.MoveZ = Math.Min(input.MoveZ, StopSpeed(_spot.Z - self.Feet.Z) / _top);
            }

            BeltRoad road = BeltsAt(self.Area);
            int roller = road == null ? -1 : road.RollerFrom(self.M);
            if (roller >= 0)
            {
                // Out of Tavi's way, but not up to the roller: whoever stands right before it has no run-up when it sets off.
                input.MoveZ = Math.Min(input.MoveZ, StopSpeed(road.RollerM(roller) - StandsBefore - self.M) / _top);
            }

            return input;
        }

        // Two files between the Bank key and the Go gate. Everybody has a place of its own there, the nearest one that is free.
        private RunnerInput WaitPastBank(in RunnerState self, in RunnerState tavi, AreaData plaza)
        {
            float first = plaza.bank.m + plaza.bank.diameter * 0.5f + PastBank;
            float bestM = first;
            float bestU = plaza.bank.u + 1f;
            float best = float.MaxValue;
            for (float m = first; m < plaza.go.lineM - PastBank * 2f; m += CrewPlans.Along + 0.1f)
            {
                for (int file = 0; file < 2; file++)
                {
                    float u = plaza.bank.u + 1f + file * CrewPlans.Side;
                    float way = Length(m - self.M, u - self.U);
                    if (way < best && _plans.IsFree(_part.Id, _map.ToWorld(self.Area, m, u)))
                    {
                        best = way;
                        bestM = m;
                        bestU = u;
                    }
                }
            }

            _plans.Set(_part.Id, _map.ToWorld(self.Area, bestM, bestU));
            return RunTo(self, tavi, bestM, bestU);
        }

        // Over a plaza and through its Go gate, on the sky side of the opening.
        private RunnerInput OverPlaza(in RunnerState self, in RunnerState tavi)
        {
            AreaData plaza = _map.Data(self.Area);
            float u = plaza.crew.goU[0] + 1f;
            return self.M < plaza.go.lineM + 1f && Math.Abs(self.U - u) > 0.4f ? RunTo(self, tavi, plaza.go.lineM - 0.9f, u) : Respect(self, tavi, 0f, 1f, 1f);
        }

        // A run to a place in the present area that keeps out of Tavi's strip.
        private RunnerInput RunTo(in RunnerState self, in RunnerState tavi, float m, float u)
        {
            float dm = m - self.M;
            float du = u - self.U;
            float share = Math.Min(1f, (float)Math.Sqrt(dm * dm + du * du) / (_top * Thought * 1.5f));
            return Respect(self, tavi, -du, dm, share);
        }

        // A step in a wished direction that keeps out of Tavi's strip and leaves room to the others.
        private RunnerInput Respect(in RunnerState self, in RunnerState tavi, float dx, float dz, float share)
        {
            _outIn = float.MaxValue;
            RunnerInput step = StepWithRoom(self, tavi, OutOfStrip(self, tavi, dx, dz, share));
            _outIn = float.MaxValue;
            return step;
        }

        // Keeps a wished direction out of the strip in front of Tavi. Inside it: out at the side. Beside it: only along it.
        private RunnerInput OutOfStrip(in RunnerState self, in RunnerState tavi, float dx, float dz, float share)
        {
            float line = LineOf(tavi);
            float strip = CrewSight.StripHalf + StripMargin;
            _map.TryWidth(self.Area, self.M, out float middle, out float half);
            half -= RoadSide;
            bool comes = OnRoad(tavi) && _ahead <= -_near && _ahead > -_near - Approach && dz > 0f && InsideStrip(self.U, line, strip);
            if ((!BesideTavi(tavi) && !comes) || Task == CrewTask.Cheer)
            {
                return Push(dx, dz, share);
            }

            int side = SideOf(self, line);
            if (InsideStrip(self.U, line, strip))
            {
                if (_wayOut == 0)
                {
                    // Once it has turned to a side it stays with it: turning round in front of Tavi takes longer than any way out.
                    _wayOut = _ahead > PastFrom && TimeOut(self, tavi, strip, -side) < TimeOut(self, tavi, strip, side) ? -side : side;
                }

                // From Belt Town on it gives up the margin before the side: a Tavi who drifts some centimetres would have it cross right before him.
                bool before = _ahead > 0f && self.Area >= AreaId.Zone6;
                float least = before ? CrewSight.StripHalf + StripLeast : strip;
                bool stays = (line - middle + _wayOut * least) * _wayOut <= half || (line - middle) * _wayOut <= 0f;
                stays |= before && PassesSooner(self, tavi, strip);
                side = stays ? _wayOut : -_wayOut;
                if (!comes && _ahead < 0f && tavi.Velocity.Z > -1f && _ahead + _near < strip - (self.U - line) * side)
                {
                    // Beside Tavi's back: a step back, and Tavi is through.
                    return Push(0f, -1f, 1f);
                }

                if (FallsBackSooner(self, tavi, strip, side))
                {
                    return Push(0f, -1f, 1f);
                }

                float rest = CrewSight.StripAhead + 0.5f - _ahead;
                if (rest < ShortRest && self.Area != AreaId.Hall && !OnLaterRoad(self.Area) && self.M + rest + 0.3f < _map.WayEndM(self.Area))
                {
                    // The end of the strip is nearer than its side.
                    return Push(-side * 0.5f, 1f, 1f);
                }

                bool edge = (self.U - middle) * side >= half;

                // Near the edge of the yard a step at full speed seems to end beside it, and he would stop just inside the strip.
                bool overruns = _top >= JumpsFar || (self.Area == AreaId.Zone2 && (self.U - middle) * side + _top * EdgeLook > half);
                _outIn = edge || !overruns ? float.MaxValue : (strip - (self.U - line) * side) / _top + Thought;
                return edge ? Push(0f, dz, share) : Push(-side, Math.Max(0f, dz) * 0.1f, 1f);
            }

            float length = Math.Max(1e-4f, (float)Math.Sqrt(dx * dx + dz * dz));
            float next = self.U - dx / length * share * _top * Thought * 2f;
            if (InsideStrip(next, line, strip) || (next - line) * side < 0f)
            {
                // The way across is Tavi's: along the strip as far as it goes, then it waits.
                dx = 0f;
                share = Math.Abs(dz) < 0.3f ? 0f : Math.Min(share, Math.Abs(dz) / (_top * Thought * 1.5f));
            }

            return Push(dx, dz, share);
        }

        // Whether Tavi has passed its side of the road before it could be out on the other one. A way right before him counts twice.
        private bool PassesSooner(in RunnerState self, in RunnerState tavi, float strip)
        {
            return (_ahead + _near) / Math.Max(0.1f, tavi.Velocity.Z) < TimeOut(self, tavi, strip, -_wayOut) * 2f;
        }

        // Seconds until it is out of the strip on one side. A Tavi who steps aside does so for a moment, and takes the strip along.
        private float TimeOut(in RunnerState self, in RunnerState tavi, float strip, int side)
        {
            float way = strip - (self.U - tavi.U) * side;
            float turn = (_top + self.Velocity.X * side) / KitDefaults.GroundAcceleration * 0.5f;
            float speed = Math.Abs(tavi.Velocity.X);

            // More to the side than along the road: that is a dodge, and it is still getting faster.
            float quick = speed > Math.Abs(tavi.Velocity.Z) ? Math.Max(speed, _taviTop) : speed;
            float sweep = speed > QuickAside ? -Math.Sign(tavi.Velocity.X) * side * quick : 0f;
            float gain = _top - sweep;
            float time = gain > 0.1f ? (way + sweep * turn) / gain : float.MaxValue;
            return turn + Math.Max(0f, time <= StepsAside ? time : (way + sweep * StepsAside) / _top);
        }

        // Stands out of Tavi's strip and out of Klonk's reach.
        private RunnerInput StandClear(in RunnerState self, in RunnerState tavi, in DangerView danger)
        {
            _map.ToRoad(AreaId.Zone2, danger.Boot.X, danger.Boot.Z, out float bootM, out float bootU);
            float dm = self.M - bootM;
            float du = self.U - bootU;
            float distance = (float)Math.Sqrt(dm * dm + du * du);
            if (distance < _map.Data(AreaId.Zone2).crew.keepFromRing)
            {
                return Respect(self, tavi, -du, dm, 0.8f);
            }

            return Respect(self, tavi, 0f, 0f, 0f);
        }

        // ---- in the hall

        // Tavi's line one second ahead comes closer than 1 m: 1.5 m to the side in 0.4 s.
        private bool TryMakeWay(in RunnerState self, in RunnerState tavi, out RunnerInput input)
        {
            input = default;
            if (_aside > 0f)
            {
                _aside -= Thought;
                input = Push(_asideX, _asideZ, MakeWayLength / (MakeWayTime * _top));
                return true;
            }

            float vx = tavi.Velocity.X;
            float vz = tavi.Velocity.Z;
            float squared = vx * vx + vz * vz;
            float dx = self.Feet.X - tavi.Feet.X;
            float dz = self.Feet.Z - tavi.Feet.Z;
            if (squared < 1f || tavi.Area != AreaId.Hall)
            {
                return false;
            }

            float when = Math.Max(0f, Math.Min(1f, (dx * vx + dz * vz) / squared));
            float missX = dx - vx * when;
            float missZ = dz - vz * when;
            float miss = (float)Math.Sqrt(missX * missX + missZ * missZ);
            if (when <= 0f || miss >= MakeWayWithin)
            {
                return false;
            }

            float speed = (float)Math.Sqrt(squared);
            float across = dx * vz - dz * vx >= 0f ? 1f : -1f;
            _asideX = across * vz / speed;
            _asideZ = -across * vx / speed;
            if (!GroundAside(self))
            {
                _asideX = -_asideX;
                _asideZ = -_asideZ;
                if (!GroundAside(self))
                {
                    return false;
                }
            }

            _aside = MakeWayTime - Thought;
            input = Push(_asideX, _asideZ, MakeWayLength / (MakeWayTime * _top));
            return true;
        }

        private bool GroundAside(in RunnerState self)
        {
            const float Way = MakeWayLength + 0.8f;
            return _map.TryGround(self.Feet.X + _asideX * Way, self.Feet.Z + _asideZ * Way, out _);
        }

        private RunnerInput ThinkLoop(in RunnerState self, in RunnerState tavi)
        {
            AreaData hall = _map.Data(AreaId.Hall);
            Polar(self.Feet.X, self.Feet.Z, hall, out float radius, out float angle);
            if (radius < InnerRadius || self.Area != AreaId.Hall)
            {
                _spot = OnRing(hall, hall.crew.loopRadius, self.Feet.X >= 0f ? GateAngle : 180f - GateAngle);
                State = CrewState.Walk;
                return HallWay(self, tavi);
            }

            State = CrewState.Loop;
            if (RunwayTaken(self, tavi, hall, 1))
            {
                _spot = AtSpot ? _spot : self.Feet;
                AtSpot = true;
                return Circle(self);
            }

            AtSpot = false;
            V3 next = OnRing(hall, hall.crew.loopRadius, angle + 9f);
            return Push(next.X - self.Feet.X, next.Z - self.Feet.Z, LoopShare(hall, angle));
        }

        // At least 8 m to the next one on the loop.
        private float LoopShare(AreaData hall, float angle)
        {
            float share = 1f;
            for (int i = 0; i < _crew.Count; i++)
            {
                CrewView other = _crew[i];
                if (other.Id == _part.Id || !other.Drawn || other.State.Area != AreaId.Hall)
                {
                    continue;
                }

                Polar(other.State.Feet.X, other.State.Feet.Z, hall, out float radius, out float at);
                float along = Wrap(at - angle) * (float)Math.PI / 180f * radius;
                if (radius > hall.crew.loopRadius - 0.6f && radius < hall.crew.loopRadius + 0.6f && along > 0f && along < hall.crew.loopSpacing + 1f)
                {
                    share = Math.Min(share, along < hall.crew.loopSpacing ? 0.3f : 0.7f);
                }
            }

            return share;
        }

        // Tavi is on the runway and near the place where a runner wants to cross it. Direction: 1 with the loop, else towards the spot.
        private bool RunwayTaken(in RunnerState self, in RunnerState tavi, AreaData hall, int direction)
        {
            float x = self.Feet.X;
            float edge = RunwayHalf + 0.6f + _speed * Thought * 2f;
            if (Math.Abs(x) < RunwayHalf || Math.Abs(x) > edge || tavi.Area != AreaId.Hall || Math.Abs(tavi.Feet.X) > RunwayHalf + 1.5f)
            {
                return false;
            }

            bool gateSide = self.Feet.Z > hall.deck.centre[1];
            float heading = direction != 0 ? (gateSide ? -1f : 1f) : Math.Sign(_spot.X - x);
            return heading * x < 0f && Math.Abs(tavi.Feet.Z - self.Feet.Z) < RunwayFree;
        }

        // To the gate by the ways of the hall, then straight on through it at its own side.
        private RunnerInput OutOfHall(in RunnerState self, in RunnerState tavi)
        {
            float x = -_side * GateLane;
            if (Ground(self.Feet.X, self.Feet.Z, _map.Data(AreaId.Hall)) == 1 && self.Feet.X * x > 0f)
            {
                return StepWithRoom(self, tavi, Towards(self, x, self.Feet.Z + 4f, 1f));
            }

            _spot = new V3(x, 0f, HallEnd + 1f);
            _share = 1f;
            return HallWay(self, tavi);
        }

        private RunnerInput HallWay(in RunnerState self, in RunnerState tavi)
        {
            AreaData hall = _map.Data(AreaId.Hall);
            V3 goal = NextCorner(self, hall);
            bool crossing = (goal.X - self.Feet.X) * self.Feet.X < 0f && Math.Abs(goal.X) < Math.Abs(self.Feet.X) + 12f && goal.X * self.Feet.X < 0f;
            if (crossing && RunwayTaken(self, tavi, hall, 0))
            {
                return default;
            }

            return StepWithRoom(self, tavi, Towards(self, goal.X, goal.Z, _share));
        }

        // Where one may step aside for somebody in the hall: on the deck, not onto the runway and not against a post of the gate.
        private bool OpenInHall(in RunnerState self, float x, float z)
        {
            bool runway = Math.Abs(x) < RunwayHalf && Math.Abs(self.Feet.X) >= RunwayHalf && z < CrossY - 1f;
            bool post = z > GateInside - 1f && z < HallEnd + 1f && Math.Abs(x) > PostEdge;
            return !runway && !post && _map.TryGround(x, z, out _);
        }

        // The next corner of the way to the spot. The hall has three grounds: inside, before the gate, and the ring round it.
        private V3 NextCorner(in RunnerState self, AreaData hall)
        {
            float x = self.Feet.X;
            float z = self.Feet.Z;
            int here = Ground(x, z, hall);
            int there = _spot.Z > HallEnd ? 1 : Ground(_spot.X, _spot.Z, hall);
            int side = x >= 0f ? 1 : -1;
            int spotSide = _spot.X >= 0f ? 1 : -1;
            float lane = side * LaneX;
            if (here == 0)
            {
                bool near = there == 0 && side == spotSide;
                float wish = near ? _spot.Z : GateGroundY + 1f;
                if (Math.Abs(x - lane) > 0.5f && Math.Abs(wish - z) > 0.8f)
                {
                    return new V3(lane, 0f, z);
                }

                return near && Math.Abs(wish - z) <= 0.8f ? _spot : new V3(lane, 0f, wish);
            }

            if (here == 1)
            {
                if (there == 1 && side == spotSide)
                {
                    return _spot;
                }

                if (side != spotSide && !(there == 2 && Math.Abs(x) > LaneX - 1f && SameSideOfRing(hall, side)))
                {
                    return new V3(spotSide * LaneX, 0f, CrossY);
                }

                return there == 0 ? new V3(lane, 0f, Math.Min(_spot.Z, z - 1f)) : OnRing(hall, RingWay, side > 0 ? GateAngle : 180f - GateAngle);
            }

            Polar(x, z, hall, out _, out float angle);
            float target;
            if (there == 2)
            {
                Polar(_spot.X, _spot.Z, hall, out _, out target);
            }
            else
            {
                target = side > 0 ? GateAngle : 180f - GateAngle;
            }

            // Past the gate's angle it is before the gate already.
            float turn = Wrap(target - angle);
            bool atGate = there != 2 && angle > GateAngle && angle < 180f - GateAngle;
            if (atGate || Math.Abs(turn) < 5f)
            {
                return there == 2 ? _spot : new V3(side * LaneX, 0f, GateGroundY + 1f);
            }

            return OnRing(hall, RingWay, angle + Math.Sign(turn) * Math.Min(Math.Abs(turn), 10f));
        }

        private bool SameSideOfRing(AreaData hall, int side)
        {
            Polar(_spot.X, _spot.Z, hall, out _, out float angle);
            return side > 0 ? angle < 90f || angle > 270f : angle > 90f && angle < 270f;
        }

        // 0 inside, 1 before the gate, 2 the ring.
        private static int Ground(float x, float z, AreaData hall)
        {
            if (z >= GateGroundY && Math.Abs(x) <= GateGroundHalf)
            {
                return 1;
            }

            Polar(x, z, hall, out float radius, out _);
            return radius < InnerRadius ? 0 : 2;
        }

        private static void Polar(float x, float z, AreaData hall, out float radius, out float angle)
        {
            float dx = x - hall.deck.centre[0];
            float dz = z - hall.deck.centre[1];
            radius = (float)Math.Sqrt(dx * dx + dz * dz);
            angle = (float)(Math.Atan2(dz, dx) * 180.0 / Math.PI);
            angle = angle < 0f ? angle + 360f : angle;
        }

        /// <summary>Gives a point on a circle round the middle of the hall.</summary>
        /// <param name="hall">Data of the hall.</param>
        /// <param name="radius">Radius in metres.</param>
        /// <param name="angle">Degrees from +x towards the gate.</param>
        /// <returns>World point.</returns>
        internal static V3 OnRing(AreaData hall, float radius, float angle)
        {
            double turn = angle * Math.PI / 180.0;
            return new V3(hall.deck.centre[0] + radius * (float)Math.Cos(turn), 0f, hall.deck.centre[1] + radius * (float)Math.Sin(turn));
        }

        private static float Wrap(float angle)
        {
            angle %= 360f;
            return angle > 180f ? angle - 360f : angle < -180f ? angle + 360f : angle;
        }
    }
}
