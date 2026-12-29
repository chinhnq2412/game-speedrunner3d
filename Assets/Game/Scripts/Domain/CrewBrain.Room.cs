using System;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <content>
    /// Room for each other in the yard and on the plazas, where the whole field meets at narrow places. A co-player looks half a
    /// second ahead: of a few steps around the one it wants to take it chooses the one that keeps 2.5 m along the road or 1.5 m
    /// sideways to the others, stays out of Tavi's strip and goes round the rings. AI_CO_PLAYERS.md sections 7 and 8.
    /// </content>
    public sealed partial class CrewBrain
    {
        private const int MostRings = 3;
        private const float RoomSide = 1.6f;
        private const float RoomAlong = 2.6f;
        private const float BodySize = 0.9f;
        private const float StripPrice = 2f;
        private const float RoomPrice = 2.5f;
        private const float BodyPrice = 2.5f;
        private const float RingPrice = 3f;
        private const float NoGround = 12f;
        private const float GoesFirst = 0.25f;
        private const float InFront = 0.3f;
        private const float LeastStep = 0.5f;
        private const float GoodEnough = 0.02f;
        private const float LooksAlong = 0.3f;
        private const float LeastM = 0.5f;

        // Steps around the wished one: degrees to the side, and the share of its speed.
        private static readonly float[] Turns =
        {
            0f, 0f, 0f, 0f, 0f, 25f, -25f, 25f, -25f, 50f, -50f, 50f, -50f, 80f, -80f, 80f, -80f, 120f, -120f, 120f, -120f, 180f, 180f
        };

        private static readonly float[] Shares =
        {
            0f, 0.8f, 0.6f, 0.4f, 0.2f, 1f, 1f, 0.6f, 0.6f, 1f, 1f, 0.6f, 0.6f, 1f, 1f, 0.5f, 0.5f, 1f, 1f, 0.5f, 0.5f, 1f, 0.5f
        };

        // Moments at which it looks where everybody will be, in seconds.
        private static readonly float[] Looks = { 0.1f, 0.2f, 0.35f, 0.55f };

        private readonly int[] _others = new int[CrewRoster.Count];
        private readonly float[] _ringX = new float[MostRings];
        private readonly float[] _ringZ = new float[MostRings];
        private readonly float[] _ringKeep = new float[MostRings];
        private int _otherCount;
        private int _ringCount;
        private float _stepEnds;
        private float _stripHalf;
        private float _rowM = float.MaxValue;
        private CrewPlans _plans = new CrewPlans();

        /// <summary>Gives it the list in which the crew keeps its places. Without it the brain has a list of its own.</summary>
        /// <param name="plans">The list.</param>
        internal void Share(CrewPlans plans)
        {
            _plans = plans ?? throw new ArgumentNullException(nameof(plans));
        }

        // A circle that it stays out of until the next thought.
        private void KeepAway(V3 middle, float keep)
        {
            if (_ringCount < MostRings)
            {
                _ringX[_ringCount] = middle.X;
                _ringZ[_ringCount] = middle.Z;
                _ringKeep[_ringCount] = keep;
                _ringCount++;
            }
        }

        // The wished step, or a better one near it.
        private RunnerInput StepWithRoom(in RunnerState self, in RunnerState tavi, in RunnerInput wish)
        {
            FindOthers(self);
            bool beside = OnRoad(tavi) && _ahead > -_near && _ahead < CrewSight.StripAhead + 0.5f + _top;
            if (_otherCount == 0 && _ringCount == 0 && !beside)
            {
                return wish;
            }

            // A small push is the last bit of a way: it ends there and does not go on for as long as it looks ahead.
            float share = (float)Math.Sqrt(wish.MoveX * wish.MoveX + wish.MoveZ * wish.MoveZ);
            // The way out of Tavi's strip ends at its side: a quick one would otherwise see itself run off the yard, and go slowly.
            _stepEnds = share < LeastStep ? Thought * 1.5f : _outIn;
            _stripHalf = self.Area == AreaId.Zone1 ? CrewSight.StripHalfOn(_map.Data(AreaId.Zone1).islands[self.Deck]) : CrewSight.StripHalf + 0.15f;
            float wishX = wish.MoveX * _top;
            float wishZ = wish.MoveZ * _top;
            float best = PriceOf(self, tavi, beside, wishX, wishZ, wishX, wishZ, out float road);

            // On an island the wish itself keeps off the edge and out of Tavi's strip, and weaves between them. As long as nobody is
            // in its way it stays as it is.
            if (best - (self.Area == AreaId.Zone1 ? road : 0f) <= GoodEnough)
            {
                return wish;
            }

            float baseX = share > 1e-3f ? wish.MoveX / share : 0f;
            float baseZ = share > 1e-3f ? wish.MoveZ / share : 1f;
            float speed = Math.Max(share, LeastStep) * _top;
            RunnerInput chosen = wish;
            bool goesOn = NoPlaceToStand(self);
            for (int i = 0; i < Turns.Length; i++)
            {
                if (goesOn && Shares[i] < LeastStep)
                {
                    continue;
                }

                double turn = Turns[i] * Math.PI / 180.0;
                float cos = (float)Math.Cos(turn);
                float sin = (float)Math.Sin(turn);
                float x = (baseX * cos + baseZ * sin) * Shares[i] * speed;
                float z = (baseZ * cos - baseX * sin) * Shares[i] * speed;
                float price = PriceOf(self, tavi, beside, x, z, wishX, wishZ, out _);
                if (price < best - GoodEnough)
                {
                    best = price;
                    chosen = new RunnerInput { MoveX = x / _top, MoveZ = z / _top };
                }
            }

            return chosen;
        }

        // On Tavi's runway and on the Bank key nobody waits for anybody.
        private bool NoPlaceToStand(in RunnerState self)
        {
            if (self.Area == AreaId.Hall)
            {
                return Math.Abs(self.Feet.X) < RunwayHalf;
            }

            BankData bank = CourseMap.IsPlaza(self.Area) ? _map.Data(self.Area).bank : null;
            return bank != null && Length(self.M - bank.m, self.U - bank.u) < bank.diameter * 0.5f + CourseMap.RunnerRadius;
        }

        // Another one stands where it stands itself. Of the two the one behind makes room, or the one with the greater number.
        private bool Squeezed(in RunnerState self)
        {
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                float lead = other.Feet.Z - self.Feet.Z;
                if (_crew[i].Drawn && _crew[i].Id != _part.Id && other.Grounded && Length(other.Feet.X - self.Feet.X, lead) < BodySize
                    && (lead > InFront || (lead > -InFront && _crew[i].Id < _part.Id)))
                {
                    return true;
                }
            }

            return false;
        }

        // Those who can come near within the time it looks ahead.
        private void FindOthers(in RunnerState self)
        {
            _otherCount = 0;
            float last = Looks[Looks.Length - 1];
            for (int i = 0; i < _crew.Count; i++)
            {
                RunnerState other = _crew[i].State;
                float over = other.Feet.Y - _map.RoadY(other.Feet.Z) - self.Feet.Y + _map.RoadY(self.Feet.Z);
                if (!_crew[i].Drawn || _crew[i].Id == _part.Id || other.Mode == RunnerMode.KnockedOut || Math.Abs(over) > 1.2f)
                {
                    continue;
                }

                float reach = _top * last + Math.Max(Math.Abs(other.Velocity.X), Math.Abs(other.Velocity.Z)) * LooksAlong;
                if (Math.Abs(other.Feet.X - self.Feet.X) < reach + RoomSide && Math.Abs(other.Feet.Z - self.Feet.Z) < reach + RoomAlong)
                {
                    _others[_otherCount++] = i;
                }
            }
        }

        // What a step costs: how far it is from the wished one, and what it runs into. The edge and Tavi's strip are a part of it.
        private float PriceOf(in RunnerState self, in RunnerState tavi, bool beside, float vx, float vz, float wishX, float wishZ, out float road)
        {
            road = 0f;
            float price = Length(vx - wishX, vz - wishZ) / _top;
            float gainX = vx - self.Velocity.X;
            float gainZ = vz - self.Velocity.Z;
            float change = Length(gainX, gainZ) / KitDefaults.GroundAcceleration;
            float each = 1f / Looks.Length;
            for (int i = 0; i < Looks.Length; i++)
            {
                float time = Looks[i];
                float ramp = Math.Min(time, change);
                float part = change > 0f ? ramp / change : 0f;
                float rest = Math.Max(0f, Math.Min(time, _stepEnds) - ramp);
                float x = self.Feet.X + (self.Velocity.X + gainX * part * 0.5f) * ramp + vx * rest;
                float z = self.Feet.Z + (self.Velocity.Z + gainZ * part * 0.5f) * ramp + vz * rest;
                road += each * (GroundPrice(self, x, z) + (beside ? TaviPrice(tavi, x, z, time) : 0f));
                price += each * (RingsPrice(self, x, z) + OthersPrice(self, x, z, time));
            }

            return price + road;
        }

        private float GroundPrice(in RunnerState self, float x, float z)
        {
            if (self.Area == AreaId.Hall)
            {
                return OpenInHall(self, x, z) || !OpenInHall(self, self.Feet.X, self.Feet.Z) ? 0f : NoGround;
            }

            if (self.Area == AreaId.Zone2)
            {
                _map.ToRoad(AreaId.Zone2, x, z, out float m, out float u);
                AreaData yard = _map.Data(AreaId.Zone2);
                bool leaves = m > WaitsUpTo(yard) && m > self.M;
                return self.M < LeastM || (Reachable(self, yard, m, u) && !leaves) ? 0f : NoGround;
            }

            if (OnLaterRoad(self.Area))
            {
                return OffLaterRoad(self, x, z) ? NoGround : 0f;
            }

            if (!_map.TryWidth(self.Area, self.M, out float middle, out float half))
            {
                return 0f;
            }

            if (self.Area == AreaId.Zone1)
            {
                // Nobody steps back into the gap behind it. The gap in front belongs to the jump.
                IslandData island = _map.Data(AreaId.Zone1).islands[self.Deck];
                _map.ToRoad(AreaId.Zone1, x, z, out float at, out _);
                bool off = Math.Abs(-x - middle) > half - EdgeMargin + 0.05f || (at < island.m[0] + EdgeMargin && z < self.Feet.Z) || at > _rowM + 0.05f;
                return off ? NoGround : 0f;
            }

            return Math.Abs(-x - middle) > half - RoadSide + 0.05f ? NoGround : 0f;
        }

        // Nobody goes nearer to a ring than it already is.
        private float RingsPrice(in RunnerState self, float x, float z)
        {
            float price = 0f;
            for (int i = 0; i < _ringCount; i++)
            {
                float now = Length(self.Feet.X - _ringX[i], self.Feet.Z - _ringZ[i]);
                float then = Length(x - _ringX[i], z - _ringZ[i]);
                price += then < _ringKeep[i] && then < now - 0.01f ? RingPrice + RingPrice * (_ringKeep[i] - then) : 0f;
            }

            return price;
        }

        // Tavi's strip where it will lie then, and most of all Tavi.
        private float TaviPrice(in RunnerState tavi, float x, float z, float time)
        {
            float ahead = z - tavi.Feet.Z - Math.Max(0f, tavi.Velocity.Z) * time;
            float off = Math.Abs(x - tavi.Feet.X - tavi.Velocity.X * Math.Min(time, LooksAlong));
            float body = Length(off, ahead);
            float touch = body < BodySize ? BodyPrice * (1f - body / BodySize) : 0f;
            if (Task == CrewTask.Cheer)
            {
                // He has banked and stands on the key: there is no way before him to keep free, only himself.
                return touch;
            }

            float half = _stripHalf;
            if (off >= half || ahead < -_near || ahead > CrewSight.StripAhead + 0.3f)
            {
                return 0f;
            }

            return StripPrice * (1f + 0.4f * (1f - off / half)) + touch;
        }

        // The others where they will be. The one farther along the road goes first, and nobody expects a standing one to move.
        private float OthersPrice(in RunnerState self, float x, float z, float time)
        {
            float price = 0f;
            for (int i = 0; i < _otherCount; i++)
            {
                CrewView other = _crew[_others[i]];
                float along = Math.Abs(other.State.Feet.Z + other.State.Velocity.Z * Math.Min(time, LooksAlong) - z);
                float side = Math.Abs(other.State.Feet.X + other.State.Velocity.X * Math.Min(time, LooksAlong) - x);
                if (along >= RoomAlong || side >= RoomSide)
                {
                    continue;
                }

                float lead = other.State.Feet.Z - self.Feet.Z;
                bool stands = Length(other.State.Velocity.X, other.State.Velocity.Z) < StandingSpeed;
                bool first = stands || lead > InFront || (lead > -InFront && other.Id < _part.Id);
                float body = Length(side, along);
                price += (first ? 1f : GoesFirst) * RoomPrice * (1f - along / RoomAlong) * (1f - side / RoomSide);
                price += body < BodySize ? BodyPrice * (1f - body / BodySize) : 0f;
            }

            return price;
        }

        private static float Length(float x, float z)
        {
            return (float)Math.Sqrt(x * x + z * z);
        }
    }
}
