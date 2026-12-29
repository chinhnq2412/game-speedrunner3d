using System;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>The trails in the order of the shop.</summary>
    public enum TrailKind : byte
    {
        /// <summary>Only the snow of the feet.</summary>
        None,

        /// <summary>Puffs of chalk that settle like powder.</summary>
        ChalkDust,

        /// <summary>Bubbles that freeze as they fly.</summary>
        SoapBubbles,

        /// <summary>Folded planes that glide down.</summary>
        PaperPlanes,

        /// <summary>Strips of tape that twist.</summary>
        TickerTape,

        /// <summary>One waving band.</summary>
        AuroraRibbon,

        /// <summary>Street lamps on a string.</summary>
        CityLights
    }

    /// <summary>One piece of a trail. After its life it is a frost star for a moment.</summary>
    public struct TrailPiece
    {
        /// <summary>Point of the ground under it, without its way to the side; where its runner ran, and one metre to his right, both level.</summary>
        public Vector3 Origin, Ahead, Right;

        /// <summary>Metres a second along <see cref="Ahead"/>; below 0 in a Spin Ring.</summary>
        public float Speed;

        /// <summary>Metres that its runner was above the ground, in a jump. The piece comes down to the ground in its life.</summary>
        public float Above;

        /// <summary>Age and life in seconds, metres beside the runner at the start, a random number from 0 to 1, and size as a share.</summary>
        public float Age, Life, Aside, Seed, Size;

        /// <summary>Number of the runner, and of the piece in his trail. The next number was born right after this one.</summary>
        public int Runner, Serial;

        /// <summary>What it is.</summary>
        public TrailKind Kind;

        /// <summary>Whose it is.</summary>
        public RunnerRank Rank;

        /// <summary>True for a plane that comes to rest in the snow, behind a slow runner.</summary>
        public bool Sticks;

        /// <summary>Whether it has become a frost star.</summary>
        public readonly bool IsStar => Age >= Life;

        /// <summary>Whether it is a plane that rests in the snow.</summary>
        public readonly bool Rests => Sticks && Age >= Life - TrailPieces.StickTime;

        /// <summary>Part of the life as a star that is over, 0 to 1.</summary>
        public readonly float Star01 => Math.Min(1f, Math.Max(0f, (Age - Life) / TrailPieces.StarTime));

        /// <summary>World point of its middle now.</summary>
        public readonly Vector3 Place
        {
            get
            {
                float flies = Sticks ? Life - TrailPieces.StickTime : Life;
                float t = Math.Min(Age, flies);
                Offset(t, flies, out float aside, out float lift);
                return Origin + (Right * aside) + (Vector3.up * (lift + (Above * (1f - (t / flies)))));
            }
        }

        // How the piece moves beside the runner's way: metres to the right, and metres above the ground under it.
        private readonly void Offset(float t, float flies, out float aside, out float lift)
        {
            float turn = Seed * 2f * Mathf.PI;
            switch (Kind)
            {
                case TrailKind.ChalkDust:
                    aside = Aside * (1f + (0.6f * t));
                    lift = 0.24f + (0.55f * t) - (0.5f * t * t);
                    break;
                case TrailKind.SoapBubbles:
                    aside = (Aside * (1f + (0.8f * t))) + (0.05f * (float)Math.Sin((5f * t) + turn));
                    lift = 0.3f + (0.6f * t) + (0.04f * (float)Math.Sin((6f * t) + turn));
                    break;
                case TrailKind.PaperPlanes:
                    // Its way ends just above the snow, however long it lives.
                    float way = t / flies;
                    aside = Aside * (0.5f + (2.2f * way));
                    lift = 0.35f + (0.75f * way) - (0.95f * way * way);
                    break;
                case TrailKind.TickerTape:
                    aside = (Aside * (1f + t)) + (0.05f * (float)Math.Sin((8f * t) + turn));
                    lift = 0.35f + (0.75f * t) - (0.7f * t * t);
                    break;
                case TrailKind.AuroraRibbon:
                    aside = 0.2f * Math.Min(1f, 4f * t) * (float)Math.Sin((0.42f * Serial) + (4f * t));
                    lift = 0.5f + (0.12f * (float)Math.Sin((0.55f * Serial) + (3f * t)));
                    break;
                default:
                    aside = 0.14f * Math.Min(1f, 4f * t) * (float)Math.Sin((0.8f * Serial) + (2.5f * t));
                    lift = 0.52f + (0.09f * (float)Math.Sin((0.9f * Serial) + (3f * t)));
                    break;
            }
        }
    }

    /// <summary>
    /// The pieces of the trails behind Tavi and the co-players: how many start, how they fly and when they end (ART_DIRECTION.md
    /// section 3). They fly along with the runner and fall back slowly, so a trail is never longer than the way to the camera; none is ever
    /// quicker than he is, so none passes him when he stops. They keep their height above the ground under them, also on the hill. Nothing
    /// is allocated after construction, and no call reaches the engine.
    /// </summary>
    public sealed class TrailPieces
    {
        /// <summary>Most pieces at once, of all runners together.</summary>
        public const int Capacity = 100;

        /// <summary>Seconds for which a piece is a frost star at its end, and for which a plane rests in the snow.</summary>
        public const float StarTime = 0.3f, StickTime = 0.2f;

        // Slower than this a runner has no trail; behind a runner below the second speed a plane has the time to stick in the snow.
        private const float SlowestPace = 1.5f, SticksBelow = 7f;

        // Metres a second by which a piece falls back behind its runner: a share of his speed, at most so many.
        private const float BackShare = 0.6f, MostBack = 4.2f;
        private const float HeelsBehind = 0.22f, Beside = 0.16f, BesideMore = 0.1f;
        private const float LongestCatchUp = 0.25f;
        private const float LongestLeap = 3f;
        private const float CrewSize = 0.85f, CrewLife = 0.75f;
        private const float FewerWithLessMotion = 0.4f;

        // Metres a second by which a piece sinks to lower ground, as at the edge of an island. It rises with the ground at once.
        private const float Sinks = 12f;

        // Pieces a second behind Tavi at speed, and seconds each of them lives; in the order of the shop.
        private static readonly float[] Rates = { 0f, 13f, 9f, 5f, 9f, 16f, 5f };
        private static readonly float[] Lives = { 0f, 0.75f, 0.9f, 0.9f, 0.85f, 0.8f, 0.9f };

        private readonly TrailPiece[] _pieces = new TrailPiece[Capacity];
        private readonly Runner[] _runners;
        private readonly ICourse _course;
        private SnowRandom _random = new SnowRandom(20261227);
        private float _passed;

        /// <summary>Creates an empty set.</summary>
        /// <param name="runners">Number of runners.</param>
        /// <param name="course">The ground over which they run; null is flat ground at the height of the feet.</param>
        public TrailPieces(int runners, ICourse course = null)
        {
            _runners = new Runner[runners];
            _course = course;
        }

        /// <summary>Pieces that live now; they stand at 0 to Count - 1 in no order.</summary>
        public int Count { get; private set; }

        /// <summary>Setting "Less motion": fewer pieces.</summary>
        public bool LessMotion { get; set; }

        /// <summary>A piece.</summary>
        /// <param name="i">0 to Count - 1.</param>
        /// <returns>The piece, by reference, for reading.</returns>
        public ref readonly TrailPiece At(int i)
        {
            return ref _pieces[i];
        }

        /// <summary>Removes everything, after the runners were put somewhere.</summary>
        public void Clear()
        {
            Count = 0;
            for (int i = 0; i < _runners.Length; i++)
            {
                _runners[i].Runs = false;
            }
        }

        /// <summary>Lets time pass for the pieces that are there. Call it before <see cref="Follow"/>.</summary>
        /// <param name="dt">Seconds.</param>
        public void Tick(float dt)
        {
            _passed = dt;
            for (int i = Count - 1; i >= 0; i--)
            {
                ref TrailPiece piece = ref _pieces[i];
                piece.Age += dt;
                if (piece.Age >= piece.Life + StarTime)
                {
                    _pieces[i] = _pieces[--Count];
                    continue;
                }

                piece.Speed = piece.Rests ? 0f : piece.Speed;
                piece.Origin += piece.Ahead * (piece.Speed * dt);
                piece.Origin.y = Math.Max(GroundAt(piece.Origin, piece.Origin.y), piece.Origin.y - (Sinks * dt));
            }
        }

        /// <summary>Adds what a runner leaves behind in a picture, and slows down what he has left there when he slows down.</summary>
        /// <param name="runner">Number of the runner.</param>
        /// <param name="kind">His trail.</param>
        /// <param name="rank">Tavi, or how near a co-player is.</param>
        /// <param name="feet">World point of his feet.</param>
        /// <param name="ahead">Where he runs, level and of length 1.</param>
        /// <param name="speed">Speed on the map in m/s.</param>
        /// <param name="pace">Speed that is shown: in a Spin Ring he runs without coming forward.</param>
        /// <param name="dt">Seconds since the last picture.</param>
        public void Follow(int runner, TrailKind kind, RunnerRank rank, Vector3 feet, Vector3 ahead, float speed, float pace, float dt)
        {
            ref Runner state = ref _runners[runner];
            if (kind == TrailKind.None || pace < SlowestPace || (state.Runs && (feet - state.Feet).sqrMagnitude > LongestLeap * LongestLeap))
            {
                Stop(runner);
                return;
            }

            if (dt <= 0f)
            {
                return;
            }

            float back = Math.Min(MostBack, BackShare * pace);
            Slow(runner, ahead * speed, back);
            state.Ground = GroundAt(feet, state.Runs && _course != null ? state.Ground : feet.y);
            if (!state.Runs)
            {
                // A number is left out, so a new band does not hang on the end of the old one.
                state.Runs = true;
                state.Due = dt;
                state.Serial += 2;
            }

            state.Feet = feet;
            float every = Every(kind, rank, back / MostBack);
            state.Due = Math.Max(state.Due - dt, -LongestCatchUp);
            while (state.Due <= 0f)
            {
                Add(ref state, runner, kind, rank, ahead, speed - back, back, pace < SticksBelow, -state.Due);
                state.Due += every;
            }
        }

        /// <summary>Ends the trail of a runner who stands or is not in the picture. Its pieces stay where they are until they are over.</summary>
        /// <param name="runner">Number of the runner.</param>
        public void Stop(int runner)
        {
            if (_runners[runner].Runs)
            {
                _runners[runner].Runs = false;
                Slow(runner, Vector3.zero, 0f);
            }
        }

        /// <summary>Finds the piece that was born before another one in the same trail and still flies.</summary>
        /// <param name="piece">A piece.</param>
        /// <param name="before">The piece before it.</param>
        /// <returns>False when there is none, or it is a star already.</returns>
        public bool TryBefore(in TrailPiece piece, out TrailPiece before)
        {
            for (int i = 0; i < Count; i++)
            {
                if (_pieces[i].Serial == piece.Serial - 1 && _pieces[i].Runner == piece.Runner && _pieces[i].Kind == piece.Kind && !_pieces[i].IsStar)
                {
                    before = _pieces[i];
                    return true;
                }
            }

            before = default;
            return false;
        }

        // No piece goes forward quicker than its runner does in that direction, less what it falls back. The last picture has already moved it
        // at the old speed, so the difference is taken back.
        private void Slow(int runner, Vector3 velocity, float back)
        {
            for (int i = 0; i < Count; i++)
            {
                ref TrailPiece piece = ref _pieces[i];
                if (piece.Runner != runner || piece.Speed <= 0f)
                {
                    continue;
                }

                float most = Math.Max(0f, Vector3.Dot(velocity, piece.Ahead) - back);
                if (piece.Speed > most)
                {
                    piece.Origin -= piece.Ahead * ((piece.Speed - most) * Math.Min(_passed, piece.Age));
                    piece.Speed = most;
                }
            }
        }

        private float GroundAt(Vector3 place, float otherwise)
        {
            return _course != null && _course.TryGround(place.x, place.z, out GroundHit hit) ? hit.Y : otherwise;
        }

        private float Every(TrailKind kind, RunnerRank rank, float hurry)
        {
            float share = rank == RunnerRank.Tavi ? 1f : rank == RunnerRank.CrewNear ? 0.6f : 0.35f;
            float motion = LessMotion ? FewerWithLessMotion : 1f;
            return 1f / (Rates[(int)kind] * share * motion * (0.35f + (0.65f * hurry)));
        }

        private void Add(ref Runner state, int runner, TrailKind kind, RunnerRank rank, Vector3 ahead, float speed, float back, bool slow, float late)
        {
            bool tavi = rank == RunnerRank.Tavi;
            int serial = ++state.Serial;
            float foot = serial % 2 == 0 ? 1f : -1f;
            Vector3 origin = state.Feet - (ahead * (HeelsBehind + (back * late)));
            origin.y = GroundAt(origin, state.Ground);
            var piece = new TrailPiece
            {
                Origin = origin,
                Ahead = ahead,
                Right = new Vector3(ahead.z, 0f, -ahead.x),
                Speed = speed,
                Above = Math.Max(0f, state.Feet.y - state.Ground),
                Age = late,
                Life = Lives[(int)kind] * (tavi ? 1f : CrewLife),
                Aside = foot * (Beside + (BesideMore * _random.Next())),
                Seed = _random.Next(),
                Size = tavi ? 1f : CrewSize,
                Runner = runner,
                Serial = serial,
                Kind = kind,
                Rank = rank,
                Sticks = slow && kind == TrailKind.PaperPlanes
            };
            if (Count < Capacity)
            {
                _pieces[Count++] = piece;
                return;
            }

            // Full: the oldest piece of the farthest runners gives way. A co-player's piece never takes the place of one of Tavi's.
            int weakest = 0;
            for (int i = 1; i < Count; i++)
            {
                if (_pieces[i].Rank > _pieces[weakest].Rank || (_pieces[i].Rank == _pieces[weakest].Rank && _pieces[i].Age > _pieces[weakest].Age))
                {
                    weakest = i;
                }
            }

            if (_pieces[weakest].Rank >= rank)
            {
                _pieces[weakest] = piece;
            }
        }

        private struct Runner
        {
            public Vector3 Feet;
            public float Ground;
            public float Due;
            public int Serial;
            public bool Runs;
        }
    }
}
