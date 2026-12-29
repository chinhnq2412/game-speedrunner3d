using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>Snow that goes on for as long as something moves. The caller repeats it, see <see cref="SnowSource.Every"/>.</summary>
    public enum SnowSpray
    {
        /// <summary>A runner in a Spin Ring.</summary>
        SpinRing,

        /// <summary>A rolling tyre.</summary>
        Tyre,

        /// <summary>A snowball in the air, which leaves powder behind.</summary>
        Ball
    }

    /// <summary>The seams of the key a foot has just pressed, where the rim pops come out.</summary>
    public struct SnowRim
    {
        /// <summary>Middle of the key, and its half sides to the right and along the road as world vectors.</summary>
        public Vector3 Centre, Right, Forward;

        /// <summary>True for the round Bank pad: its half sides are the radius.</summary>
        public bool Round;
    }

    /// <summary>
    /// Decides how many pieces of snow start, where, and how fast: the triggers of snow-tiers.json, the cap on their life, the
    /// order of refusal and the rules near danger marks. <see cref="SnowKick"/> draws what lies in the two pools. No engine calls.
    /// </summary>
    public sealed class SnowSource
    {
        private const string PopPiece = "pop";
        private const string FlakePiece = "flake";
        private const string StreakPiece = "streak";
        private const string NearSteps = "step-near", FarSteps = "step-far";
        private const float NearMark = 1f;
        private const int PopsInMark = 4;
        private const float NearMarkOpacity = 0.4f;
        private const float SlowRunner = 0.5f;
        private const float UsualCameraDistance = 7.5f;
        private const float StillLife = 0.25f;
        private const float StillSize = 0.6f;
        private const float StillOpacity = 0.8f;
        private const float StillRingLife = 0.6f;
        private const int StillRingPuffs = 24;
        private const float RoundRim = 1.04f;
        private const float DegreesToRadians = (float)(Math.PI / 180.0);

        private readonly SnowTiersData _values;
        private readonly Dictionary<string, SnowTrigger> _triggers = new Dictionary<string, SnowTrigger>();
        private readonly Dictionary<string, SnowPiece> _pieces = new Dictionary<string, SnowPiece>();
        private readonly List<MarkArea> _marks = new List<MarkArea>();
        private SnowRandom _random = new SnowRandom(20251224);
        private Vector3 _camera;
        private bool _hasCamera;

        /// <summary>Creates the source.</summary>
        /// <param name="values">Checked numbers.</param>
        /// <param name="set">Name of the set to use.</param>
        /// <exception cref="FormatException">The set is missing or names a piece it does not have.</exception>
        public SnowSource(SnowTiersData values, string set)
        {
            _values = values ?? throw new ArgumentNullException(nameof(values));
            SnowSet active = SnowTuning.Find(values, set);
            ArtCheck.That(active != null, "snow-tiers.json has no set " + set);
            foreach (SnowPiece piece in active.pieces)
            {
                _pieces[piece.id] = piece;
            }

            foreach (SnowTrigger trigger in active.triggers)
            {
                bool known = (string.IsNullOrEmpty(trigger.puff) || _pieces.ContainsKey(trigger.puff)) && (string.IsNullOrEmpty(trigger.clod) || _pieces.ContainsKey(trigger.clod));
                ArtCheck.That(known, "snow-tiers.json, " + trigger.id + ": unknown piece");
                _triggers[trigger.id] = trigger;
            }

            ArtCheck.That(_pieces.ContainsKey(PopPiece) && _pieces.ContainsKey(FlakePiece) && _pieces.ContainsKey(StreakPiece), "snow-tiers.json: pop, flake or streak is missing");
            Kick = new SnowPool(values.pool);
            Flakes = new SnowPool(values.flakes);
        }

        /// <summary>Pieces that feet and events throw up.</summary>
        public SnowPool Kick { get; }

        /// <summary>Falling flakes.</summary>
        public SnowPool Flakes { get; }

        /// <summary>Where the areas lie. Without it marks are not respected and the ramp is taken as level.</summary>
        public AreaSpace Space { get; set; }

        /// <summary>World point of Tavi, for the limits in distance. Null: no limit.</summary>
        public Vector3? Tavi { get; set; }

        /// <summary>Setting "Less motion".</summary>
        public bool LessMotion { get; set; }

        /// <summary>Takes over the danger marks.</summary>
        /// <param name="marks">All marks, or null.</param>
        public void SetMarks(IReadOnlyList<MarkArea> marks)
        {
            _marks.Clear();
            for (int i = 0; marks != null && i < marks.Count; i++)
            {
                _marks.Add(marks[i]);
            }
        }

        /// <summary>Snow of one step.</summary>
        /// <param name="foot">World point of the foot.</param>
        /// <param name="velocity">Velocity of the runner over the ground.</param>
        /// <param name="rank">Whose step it is.</param>
        /// <param name="rim">Seams of the key, or null when no key lies there.</param>
        public void Step(Vector3 foot, Vector3 velocity, SnowRank rank, SnowRim? rim)
        {
            if (LessMotion || !_triggers.TryGetValue(rank == SnowRank.Tavi ? "step-tavi" : rank == SnowRank.CrewNear ? NearSteps : FarSteps, out SnowTrigger trigger) || IsTooFar(trigger, foot))
            {
                return;
            }

            bool inside = DistanceToMark(foot) <= 0f;
            if (inside && rank != SnowRank.Tavi)
            {
                return;
            }

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float f = Growth(speed);
            AddPops(inside ? Math.Min(PopsInMark, trigger.pops) : trigger.pops, foot, velocity, f, speed, rank, rim);
            if (inside)
            {
                return;
            }

            Vector3 back = speed > SlowRunner ? new Vector3(-velocity.x / speed, 0f, -velocity.z / speed) : Vector3.zero;
            int puffs = Rounded(trigger.puffsLow, trigger.puffsHigh, f);
            for (int i = 0; i < puffs; i++)
            {
                Vector3 at = foot + (back * _random.Range(0.1f, 0.4f)) + Sideways(back, _random.Range(-0.4f, 0.4f)) + (Vector3.up * 0.08f);
                Throw(trigger.puff, at, velocity, Vector3.zero, f, speed, rank, SnowForm.Puff, 0f);
            }

            int clods = Rounded(trigger.clodsLow, trigger.clodsHigh, f);
            for (int i = 0; i < clods; i++)
            {
                Vector3 at = foot + (back * 0.2f) + Sideways(back, _random.Range(-0.25f, 0.25f)) + (Vector3.up * 0.1f);
                Throw(trigger.clod, at, velocity, Vector3.zero, f, speed, rank, SnowForm.Clod, 0f);
            }

            int streaks = speed > SlowRunner ? Rounded(trigger.streaksLow, trigger.streaksHigh, f) : 0;
            for (int i = 0; i < streaks; i++)
            {
                Vector3 at = foot + Sideways(back, _random.Range(-0.45f, 0.45f)) + (Vector3.up * _random.Range(0.3f, 0.6f));
                Throw(StreakPiece, at, velocity, Vector3.zero, f, speed, rank, SnowForm.Streak, 0f);
            }
        }

        /// <summary>Snow of an event.</summary>
        /// <param name="kind">The event.</param>
        /// <param name="at">World point.</param>
        /// <param name="velocity">Velocity of what causes it.</param>
        /// <param name="rank">Whose event it is. A stomp is always a danger.</param>
        public void Burst(SnowBurst kind, Vector3 at, Vector3 velocity, SnowRank rank)
        {
            if (kind != SnowBurst.Stomp && IsCrewTooFar(rank, at))
            {
                return;
            }

            if (LessMotion)
            {
                Still(kind, at, rank);
                return;
            }

            switch (kind)
            {
                case SnowBurst.Stomp:
                    Ring("stomp-ring", at, velocity, SnowRank.Danger);
                    Ring("stomp-cloud", at, velocity, SnowRank.Danger);
                    break;
                case SnowBurst.TakeOff:
                    Ring("take-off", at, velocity, rank);
                    break;
                case SnowBurst.Land:
                    Ring("land", at, velocity, rank);
                    break;
                case SnowBurst.LandShort:
                    Ring("land-short", at, velocity, rank);
                    break;
                case SnowBurst.Poof:
                    // Tavi's own poof is the end of a run: a mark he lies in warns nobody any more.
                    Ring("poof", at, velocity, rank, rank == SnowRank.Tavi);
                    break;
                case SnowBurst.PoofOut:
                    Ring("poof-out", at, velocity, rank);
                    break;
                case SnowBurst.Tumble:
                    Ring("tumble", at, velocity, rank);
                    break;
                case SnowBurst.ArrivalDrop:
                    Ring("arrival-drop", at, velocity, rank);
                    break;
                case SnowBurst.ArrivalHop:
                    Ring("arrival-hop", at, velocity, rank);
                    break;
                case SnowBurst.Bank:
                    Ring("bank", at, velocity, rank);
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(kind));
            }
        }

        /// <summary>One puff of something that keeps throwing snow.</summary>
        /// <param name="kind">What it is.</param>
        /// <param name="at">World point on the ground.</param>
        /// <param name="velocity">Its velocity.</param>
        public void Spray(SnowSpray kind, Vector3 at, Vector3 velocity)
        {
            if (!LessMotion)
            {
                Ring(SprayId(kind), at, velocity, kind == SnowSpray.SpinRing ? SnowRank.Tavi : SnowRank.Danger);
            }
        }

        /// <summary>A snowball bursts on the road. Its ring has done its work in this moment, so the snow may lie over it.</summary>
        /// <param name="at">World point on the ground.</param>
        public void Shatter(Vector3 at)
        {
            if (LessMotion)
            {
                Still(SnowBurst.Land, at, SnowRank.Danger);
                return;
            }

            Ring("ball-burst", at, Vector3.zero, SnowRank.Danger, true);
        }

        /// <summary>Time between two puffs of a spray.</summary>
        /// <param name="kind">What it is.</param>
        /// <returns>Seconds.</returns>
        public float Every(SnowSpray kind)
        {
            return _triggers.TryGetValue(SprayId(kind), out SnowTrigger trigger) ? trigger.every : 0f;
        }

        /// <summary>Moves everything and keeps flakes falling around the camera.</summary>
        /// <param name="camera">World point of the camera.</param>
        /// <param name="dt">Seconds.</param>
        public void Tick(Vector3 camera, float dt)
        {
            _camera = camera;
            _hasCamera = true;
            Kick.Tick(dt);
            Flakes.Tick(dt);
            if (LessMotion)
            {
                Flakes.Clear();
                return;
            }

            // At most two new flakes in a frame, so they do not all start and end together.
            for (int i = 0; i < 2 && Flakes.Count < Flakes.Capacity; i++)
            {
                AddFlake();
            }
        }

        /// <summary>Distance from a point to the nearest danger mark.</summary>
        /// <param name="at">World point.</param>
        /// <returns>Metres, 0 or less inside a mark; very large without marks.</returns>
        public float DistanceToMark(Vector3 at)
        {
            float least = float.MaxValue;
            foreach (MarkArea mark in _marks)
            {
                if (Space == null || !Space.Has(mark.Area))
                {
                    continue;
                }

                Space.ToRoad(mark.Area, at.x, at.z, out float m, out float u);
                float dm = Math.Abs(m - mark.M);
                float du = Math.Abs(u - mark.U);
                float outside;
                if (mark.Radius > 0f)
                {
                    outside = (float)Math.Sqrt((dm * dm) + (du * du)) - mark.Radius;
                }
                else
                {
                    float om = dm - mark.HalfM;
                    float ou = du - mark.HalfU;
                    outside = Math.Min(0f, Math.Max(om, ou)) + (float)Math.Sqrt((Math.Max(0f, om) * Math.Max(0f, om)) + (Math.Max(0f, ou) * Math.Max(0f, ou)));
                }

                least = Math.Min(least, outside);
            }

            return least;
        }

        private static string SprayId(SnowSpray kind)
        {
            return kind == SnowSpray.Tyre ? "tyre" : kind == SnowSpray.Ball ? "ball-tail" : "spin-ring";
        }

        private static int Rounded(int low, int high, float f)
        {
            return (int)(low + ((high - low) * f) + 0.5f);
        }

        private static Vector3 Sideways(Vector3 back, float distance)
        {
            return back == Vector3.zero ? new Vector3(distance, 0f, 0f) : new Vector3(back.z * distance, 0f, -back.x * distance);
        }

        private float Growth(float speed)
        {
            return Math.Min(1f, Math.Max(0f, (speed - _values.speedLow) / (_values.speedHigh - _values.speedLow)));
        }

        private bool IsTooFar(SnowTrigger trigger, Vector3 at)
        {
            return trigger.within > 0f && Tavi.HasValue && (at - Tavi.Value).sqrMagnitude > trigger.within * trigger.within;
        }

        // Snow of a co-player's jump is seen as far as snow of its steps.
        private bool IsCrewTooFar(SnowRank rank, Vector3 at)
        {
            string steps = rank == SnowRank.CrewNear ? NearSteps : FarSteps;
            return (rank == SnowRank.CrewNear || rank == SnowRank.CrewFar) && _triggers.TryGetValue(steps, out SnowTrigger trigger) && IsTooFar(trigger, at);
        }

        // The pops come out of the four seams, as many from each. Without a key they stand around the foot.
        private void AddPops(int count, Vector3 foot, Vector3 velocity, float f, float speed, SnowRank rank, SnowRim? rim)
        {
            SnowRim box = rim ?? new SnowRim { Centre = foot, Right = new Vector3(0.88f, 0f, 0f), Forward = new Vector3(0f, 0f, 0.88f) };
            for (int i = 0; i < count; i++)
            {
                if (box.Round)
                {
                    Vector3 away = Around(6.2832f * (i + _random.Next()) / count);
                    Throw(PopPiece, box.Centre + (box.Right * (away.x * RoundRim)) + (box.Forward * (away.z * RoundRim)), velocity, Vector3.zero, f, speed, rank, SnowForm.Puff, 0f);
                    continue;
                }

                bool side = i % 4 < 2;
                float sign = i % 2 == 0 ? -1f : 1f;
                float along = -0.9f + (1.8f * ((i / 4) + _random.Range(0.15f, 0.85f)) / Math.Max(1, count / 4));
                Vector3 at = box.Centre + (side ? (box.Right * (sign * 1.1f)) + (box.Forward * along) : (box.Forward * (sign * 1.1f)) + (box.Right * along));
                Throw(PopPiece, at, velocity, Vector3.zero, f, speed, rank, SnowForm.Puff, 0f);
            }
        }

        private void Ring(string id, Vector3 at, Vector3 velocity, SnowRank rank, bool overMarks = false)
        {
            if (!_triggers.TryGetValue(id, out SnowTrigger trigger) || IsTooFar(trigger, at))
            {
                return;
            }

            float speed = new Vector2(velocity.x, velocity.z).magnitude;
            float f = Growth(speed);
            int puffs = Rounded(trigger.puffsLow, trigger.puffsHigh, f);
            float turn = _random.Next() * 6.2832f;
            for (int i = 0; i < puffs; i++)
            {
                Vector3 away = Around(turn + (6.2832f * (i + (_random.Next() * 0.5f)) / puffs));
                float delay = trigger.spread * i / Math.Max(1, puffs);
                Throw(trigger.puff, at + (away * trigger.radius) + (Vector3.up * 0.05f), velocity, away * trigger.outward, f, speed, rank, SnowForm.Puff, delay, overMarks);
            }

            int clods = Rounded(trigger.clodsLow, trigger.clodsHigh, f);
            for (int i = 0; i < clods; i++)
            {
                Vector3 away = Around(_random.Next() * 6.2832f);
                Throw(trigger.clod, at + (away * (trigger.radius * 0.5f)) + (Vector3.up * 0.1f), velocity, away * trigger.outward, f, speed, rank, SnowForm.Clod, 0f, overMarks);
            }
        }

        private static Vector3 Around(float angle)
        {
            return new Vector3((float)Math.Sin(angle), 0f, (float)Math.Cos(angle));
        }

        // Less motion: nothing moves. Two puffs stand where a jump ends, a ring stands where Klonk lands.
        private void Still(SnowBurst kind, Vector3 at, SnowRank rank)
        {
            if (kind == SnowBurst.Land || kind == SnowBurst.LandShort)
            {
                AddStill(at + new Vector3(-0.5f, 0.12f, 0f), StillLife, StillOpacity, rank);
                AddStill(at + new Vector3(0.5f, 0.12f, 0f), StillLife, StillOpacity, rank);
            }
            else if (kind == SnowBurst.Stomp && _triggers.TryGetValue("stomp-ring", out SnowTrigger ring))
            {
                for (int i = 0; i < StillRingPuffs; i++)
                {
                    AddStill(at + (Around(6.2832f * i / StillRingPuffs) * ring.radius) + (Vector3.up * 0.1f), StillRingLife, NearMarkOpacity, SnowRank.Danger);
                }
            }
        }

        private void AddStill(Vector3 at, float life, float opacity, SnowRank rank)
        {
            Kick.Add(new SnowBit { Position = at, Start = StillSize, End = StillSize, Life = life, Opacity = opacity, Floor = at.y, Seed = _random.Next(), Rank = rank });
        }

        private void Throw(string id, Vector3 at, Vector3 velocity, Vector3 outward, float f, float speed, SnowRank rank, SnowForm form, float delay, bool overMarks = false)
        {
            if (string.IsNullOrEmpty(id))
            {
                return;
            }

            SnowPiece piece = _pieces[id];
            float carry = _random.Range(piece.carryMin, piece.carryMax);
            var move = new Vector3(velocity.x * carry, _random.Range(piece.upMin, piece.upMax) * SnowShape.Lerp(1f, piece.rise, f), velocity.z * carry);
            move += outward + new Vector3(_random.Range(-piece.side, piece.side), 0f, _random.Range(-piece.side, piece.side));
            move.y += ClimbAt(at) * move.z;
            float opacity = !overMarks && DistanceToMark(at) < NearMark ? Math.Min(NearMarkOpacity, piece.opacity) : piece.opacity;
            Kick.Add(new SnowBit
            {
                Position = at,
                Velocity = move,
                Start = _random.Range(piece.startMin, piece.startMax) * SnowShape.Lerp(1f, piece.grow, f),
                End = SnowShape.Lerp(piece.endLow, piece.endHigh, f),
                Age = -delay,
                Life = LifeOf(piece, at, speed * (1f - carry)),
                Opacity = opacity,
                Gravity = piece.gravity,
                Floor = at.y - 0.1f,
                Seed = _random.Next(),
                Form = form,
                Rank = rank
            });
        }

        // No piece may come so close to the lens that it covers the road: the faster the camera comes up to it, the shorter its life.
        // speed: how fast that is, so snow that flies along with the runner may live longer.
        private float LifeOf(SnowPiece piece, Vector3 at, float speed)
        {
            float life = Math.Min(piece.life, _values.lifeMost);
            if (speed <= SlowRunner)
            {
                return life;
            }

            float distance = _hasCamera ? (at - _camera).magnitude : UsualCameraDistance;
            return Math.Min(life, _values.lifeShare * distance / speed);
        }

        // On the ramp thrown snow has to follow the ground, or it would sink into it: metres up for each metre along the road.
        private float ClimbAt(Vector3 at)
        {
            if (Space == null || !Space.TryFind(at.z, out AreaId area))
            {
                return 0f;
            }

            Space.ToRoad(area, at.x, at.z, out float m, out _);
            return (float)Math.Tan(Space.Slope(area, m) * DegreesToRadians);
        }

        private void AddFlake()
        {
            SnowPiece piece = _pieces[FlakePiece];
            float angle = _random.Next() * 6.2832f;
            float distance = _random.Range(5f, 16f);
            Vector3 at = _camera + (Around(angle) * distance) + (Vector3.up * _random.Range(-0.5f, 4f));
            if (DistanceToMark(at) < NearMark)
            {
                return;
            }

            Flakes.Add(new SnowBit
            {
                Position = at,
                Velocity = new Vector3(_random.Range(-0.25f, 0.25f), _random.Range(piece.upMin, piece.upMax), _random.Range(-0.25f, 0.25f)),
                Start = piece.startMin,
                End = piece.endLow,
                Life = piece.life * _random.Range(0.6f, 1f),
                Opacity = piece.opacity,
                Floor = -100f,
                Seed = _random.Next(),
                Rank = SnowRank.CrewFar
            });
        }
    }
}
