using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Decides how many pieces a firework, a rain of paper and a beacon that lights up have, and how they fly. No engine calls: the same
    /// calls in the same order give the same picture. With "Less motion" there are few pieces and they are slow: a small star that opens
    /// calmly, some paper that sinks without turning, and a beacon that glows up quietly.
    /// </summary>
    public sealed class FinaleSource
    {
        /// <summary>Most pieces at once. With the snow of the feet, 128, and the flakes, 24, they stay ten below the 300 of the budget: the snow of one foot more.</summary>
        public const int Most = 138;

        /// <summary>Seconds that a rocket needs to its top.</summary>
        public const float RiseLasts = 0.9f;

        /// <summary>Seconds between two rockets of <see cref="Celebrate"/>, and with "Less motion".</summary>
        public const float RocketEvery = 0.5f, CalmRocketEvery = 2.4f;

        /// <summary>
        /// Pieces of a firework, of a rain of paper and of a beacon; the second number each with "Less motion". Each ray of a firework is two rows of
        /// five lights: so about five fireworks are open at once, as in picture 12, with no more pieces than two of single lights.
        /// </summary>
        public const int FirePieces = 15, CalmFirePieces = 8, PaperPieces = 20, CalmPaperPieces = 6, BeaconPieces = 14, CalmBeaconPieces = 1;

        /// <summary>
        /// Paper of the first rain of <see cref="Celebrate"/>, with "Less motion" no more than of the others. It falls while few fireworks are open
        /// yet, so their pieces are free for it.
        /// </summary>
        public const int FirstPaper = 62;

        // Most fireworks that open in one step.
        private const int MostTops = 4;

        // A firework: rays from tip to tip that sink a little, and a flash. They point towards the runner or away from him by so much at most.
        private const float RayLife = 2.4f, RayStart = 1f, RayEnd = 15f, RayDeep = 0.6f, RaySinks = 0.7f, FlashStart = 4f, FlashEnd = 12f, FlashLife = 0.35f, FlashStrong = 0.7f;
        private const float RocketStart = 0.9f, RocketEnd = 0.5f, CalmEnd = 11f, CalmLife = 3.2f, FullTurn = (float)(2.0 * Math.PI);

        // Rockets start so far below their top, and open at the left and the right by turns, a little higher or lower.
        private const float Below = 12f, SideLeast = 0.35f, HighMost = 4f, DeepMost = 2f;

        // Paper: the metres over the place from which it falls, and how it falls.
        private const float PaperEvery = 1.6f, PaperLow = 5f, PaperHigh = 8.5f, FallSlow = 1.3f, FallFast = 2.2f, CalmFall = 0.8f, PaperLife = 4f, PaperSize = 0.3f, PaperTurn = 6f;

        // The first rain hangs in the air from low on, so there is paper in the picture at once, and the next one waits a little longer for it.
        private const float FirstLow = 3f, FirstLasts = 3.4f;

        // A beacon: the light on its face, a ring round it, and sparks to all sides and towards the runner.
        private const float LampStart = 1.2f, LampEnd = 4.2f, LampLife = 0.7f, LampStrong = 0.85f, CalmLampEnd = 2.6f, CalmLampLife = 1.4f;
        private const float RingStart = 1f, RingEnd = 5f, RingLife = 0.55f, BeaconSpeed = 5f, BeaconLife = 0.8f, BeaconSpark = 0.6f, BeaconSparkEnd = 0.3f, ToRunner = -0.4f;
        private const float SparkDrag = 2.2f, SparkGravity = 1.6f;

        private readonly FinaleBit[] _tops = new FinaleBit[MostTops];
        private readonly Color32[] _fires;
        private readonly Color32[] _papers;
        private readonly Color32 _lamp;
        private SnowRandom _random = new SnowRandom(20251228);
        private Vector3 _sky;
        private Vector3 _ground;
        private float _skyHalf;
        private float _groundHalf;
        private float _left;
        private float _rocketIn;
        private float _paperIn;
        private int _launched;
        private bool _rained;

        /// <summary>Creates the source.</summary>
        /// <param name="palette">All colours. Coral stays the colour of danger: nothing here has it.</param>
        public FinaleSource(PaletteData palette)
        {
            _fires = Array.ConvertAll(new[] { "letterLit", "aqua", "lilac", "mint", "amber" }, palette.Colour);
            _papers = Array.ConvertAll(new[] { "amber", "mint", "white", "violet", "aqua" }, palette.Colour);
            _lamp = palette.Colour("beaconLit");
        }

        /// <summary>The pieces in the air.</summary>
        public FinalePool Pool { get; } = new FinalePool(Most);

        /// <summary>Setting "Less motion".</summary>
        public bool LessMotion { get; set; }

        /// <summary>Tells whether <see cref="Celebrate"/> still starts something.</summary>
        public bool Celebrates => _left > 0f;

        /// <summary>Sends a rocket up. It opens at its top, each one in another colour. With "Less motion" the firework opens there without a rocket.</summary>
        /// <param name="from">World point where it starts.</param>
        /// <param name="high">Metres that it rises.</param>
        public void Launch(Vector3 from, float high)
        {
            Color32 colour = _fires[_launched++ % _fires.Length];
            if (LessMotion)
            {
                Burst(from + (high * Vector3.up), colour);
                return;
            }

            // Thrown so that it comes to rest at its top.
            float speed = 2f * high / RiseLasts;
            Pool.Add(new FinaleBit
            {
                Position = from, Velocity = speed * Vector3.up, Gravity = speed / RiseLasts, Start = RocketStart, End = RocketEnd, Life = RiseLasts, Opacity = 1f, Colour = colour,
                Form = FinaleForm.Rocket
            });
        }

        /// <summary>Opens a firework.</summary>
        /// <param name="at">World point of its middle.</param>
        /// <param name="colour">Its colour.</param>
        public void Burst(Vector3 at, Color32 colour)
        {
            bool calm = LessMotion;
            if (!calm)
            {
                Pool.Add(new FinaleBit { Position = at, Start = FlashStart, End = FlashEnd, Life = FlashLife, Opacity = FlashStrong, Colour = colour, Form = FinaleForm.Glow });
            }

            // Even round the picture, for a runner who looks along the road; each points a little out of it, so none is as long as the next.
            int rays = calm ? CalmFirePieces : FirePieces - 1;
            float turn = FullTurn * _random.Next();
            for (int i = 0; i < rays; i++)
            {
                float angle = turn + (0.5f * FullTurn * i / rays);
                float deep = _random.Range(-RayDeep, RayDeep);
                float level = (float)Math.Sqrt(1f - (deep * deep));
                Pool.Add(new FinaleBit
                {
                    Position = at, Way = new Vector3(level * (float)Math.Cos(angle), level * (float)Math.Sin(angle), deep), Gravity = calm ? 0f : RaySinks, Start = RayStart,
                    End = calm ? CalmEnd : RayEnd, Life = calm ? CalmLife : RayLife * _random.Range(0.85f, 1f), Opacity = 1f, Colour = colour, Form = FinaleForm.Ray
                });
            }
        }

        /// <summary>Lets coloured paper rain down once.</summary>
        /// <param name="at">World point on the ground in its middle.</param>
        /// <param name="half">Metres to each side of it.</param>
        /// <param name="pieces">How many, for one that is not "Less motion".</param>
        /// <param name="low">Metres over the ground from which the lowest one falls.</param>
        public void Rain(Vector3 at, float half, int pieces = PaperPieces, float low = PaperLow)
        {
            int count = LessMotion ? CalmPaperPieces : pieces;
            for (int i = 0; i < count; i++)
            {
                float fall = LessMotion ? CalmFall : _random.Range(FallSlow, FallFast);
                var over = new Vector3(_random.Range(-half, half), _random.Range(LessMotion ? PaperLow : low, PaperHigh), _random.Range(-half, half));
                Pool.Add(new FinaleBit
                {
                    Position = at + over, Velocity = fall * Vector3.down, Start = PaperSize, End = PaperSize, Life = Math.Min(PaperLife, over.y / fall), Opacity = 1f,
                    Turn = FullTurn * _random.Next(), TurnRate = LessMotion ? 0f : _random.Range(0.6f, 1f) * PaperTurn, Colour = _papers[i % _papers.Length], Form = FinaleForm.Paper
                });
            }
        }

        /// <summary>A beacon lights up.</summary>
        /// <param name="at">World point of the middle of its lamp.</param>
        /// <param name="size">Size of the beacon, 1 beside the road.</param>
        public void Light(Vector3 at, float size)
        {
            Pool.Add(new FinaleBit
            {
                Position = at, Start = size * LampStart, End = size * (LessMotion ? CalmLampEnd : LampEnd), Life = LessMotion ? CalmLampLife : LampLife, Opacity = LampStrong,
                Colour = _lamp, Form = FinaleForm.Glow
            });
            if (LessMotion)
            {
                return;
            }

            Pool.Add(new FinaleBit { Position = at, Start = size * RingStart, End = size * RingEnd, Life = RingLife, Opacity = 1f, Colour = _lamp, Form = FinaleForm.Ring });
            const int Sparks = BeaconPieces - 2;
            for (int i = 0; i < Sparks; i++)
            {
                float angle = FullTurn * (i + (0.5f * _random.Next())) / Sparks;
                var way = new Vector3((float)Math.Cos(angle), (float)Math.Sin(angle), ToRunner);
                Pool.Add(new FinaleBit
                {
                    Position = at, Velocity = size * _random.Range(0.7f, 1f) * BeaconSpeed * way, Drag = SparkDrag, Gravity = SparkGravity, Start = size * BeaconSpark, End = size * BeaconSparkEnd, Life = BeaconLife,
                    Opacity = 1f, Colour = _lamp, Form = FinaleForm.Spark
                });
            }
        }

        /// <summary>Lets fireworks open one after another and paper rain, for as long as is asked.</summary>
        /// <param name="sky">World point in the middle of the fireworks.</param>
        /// <param name="skyHalf">Metres to each side of it.</param>
        /// <param name="ground">World point on the ground in the middle of the paper.</param>
        /// <param name="groundHalf">Metres to each side of it.</param>
        /// <param name="seconds">How long new ones start.</param>
        public void Celebrate(Vector3 sky, float skyHalf, Vector3 ground, float groundHalf, float seconds)
        {
            _sky = sky;
            _skyHalf = skyHalf;
            _ground = ground;
            _groundHalf = groundHalf;
            _left = seconds;
            _rocketIn = 0f;
            _paperIn = 0f;
            _rained = false;
        }

        /// <summary>Starts nothing new any more. What is in the air stays there until its end.</summary>
        public void Rest()
        {
            _left = 0f;
        }

        /// <summary>Removes everything at once.</summary>
        public void Clear()
        {
            Rest();
            Pool.Clear();
        }

        /// <summary>Moves on.</summary>
        /// <param name="dt">Seconds.</param>
        public void Tick(float dt)
        {
            int tops = Pool.Tick(dt, _tops);
            for (int i = 0; i < tops; i++)
            {
                Burst(_tops[i].Position, _tops[i].Colour);
            }

            if (!Celebrates || dt <= 0f)
            {
                return;
            }

            _left -= dt;
            _rocketIn -= dt;
            _paperIn -= dt;
            if (_rocketIn <= 0f)
            {
                _rocketIn = LessMotion ? CalmRocketEvery : RocketEvery;
                float side = _launched % 2 == 0 ? -1f : 1f;
                var top = new Vector3(side * _random.Range(SideLeast, 1f) * _skyHalf, _random.Range(-HighMost, HighMost), _random.Range(-DeepMost, DeepMost));
                Launch(_sky + top - (Below * Vector3.up), Below);
            }

            if (_paperIn <= 0f)
            {
                _paperIn = _rained ? PaperEvery * (LessMotion ? 2f : 1f) : FirstLasts;
                Rain(_ground, _groundHalf, _rained ? PaperPieces : FirstPaper, _rained ? PaperLow : FirstLow);
                _rained = true;
            }
        }
    }
}
