using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The road that falls away behind Tavi: its keys shake with a coral rim, tip and drop, and come back in one go once he has solid ground,
    /// so early that they are there when the clock lets him walk on them again.
    /// It shows <see cref="FadeClock"/> and decides nothing. The keys are those of the floor; the view only tells them how far they are.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FadeView : ZoneView
    {
        /// <summary>Seconds from the moment a key gives way until it is out of the picture. SRKeyCap.shader counts with it.</summary>
        public const float FallLasts = 1.2f;

        /// <summary>Seconds a key shakes before it gives way.</summary>
        public const float ShakeLasts = 0.6f;

        /// <summary>Seconds in which the keys come back.</summary>
        public const float RiseLasts = 0.6f;

        // Metres of road that give way from one crackle to the next: about half a second at the speed of the fall.
        private const float CrackleEvery = 8f;

        // Each time the fall has come nearer by so much, it is felt in the hand.
        private const float LostStep = 5f;

        // Farther away than this it is neither heard nor felt.
        private const float HeardWithin = 40f;

        // The strip beside the road begins to fall after this long, lies open for this long, and is seen from so far before and behind it.
        private const float StripWaits = 1f, StripOpen = 0.6f, StripSeenFrom = 150f, StripSeenTo = 90f;

        // Metres between two tries for a key across a row; the narrowest key has 2 m.
        private const float TryEvery = 0.5f;

        [Tooltip("The piece of this road beside its first rows, or nothing.")]
        [SerializeField] private FadeStrip _strip;

        private FadeClock _clock;
        private FadeData _fade;
        private CourseMap _course;
        private List<Key>[] _keys = Array.Empty<List<Key>>();
        private float[] _up;
        private bool[] _moved;
        private int _sounds = -1;
        private float _heard;
        private float _felt;
        private float _stripTime;

        /// <summary>Seconds from one fall of the strip to the next.</summary>
        /// <param name="fade">The fade of the zone.</param>
        /// <param name="pace">Pace of the danger, below 1 with calm dangers.</param>
        /// <returns>Seconds of the game.</returns>
        public static float StripLasts(FadeData fade, float pace)
        {
            return ((StripWaits + (FadeStrip.Length / fade.speed)) / pace) + FallLasts + StripOpen + RiseLasts;
        }

        /// <summary>Sets the zone. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Its number.</param>
        /// <param name="strip">The piece of this road beside its first rows, or null.</param>
        public void Configure(int zone, FadeStrip strip)
        {
            SetZone(zone);
            _strip = strip;
        }

        /// <summary>Gives the number of keys of a section.</summary>
        /// <param name="section">Index from 0.</param>
        /// <returns>How many keys of the floor give way there.</returns>
        public int KeysOf(int section)
        {
            return _keys[section].Count;
        }

        /// <inheritdoc/>
        public override void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers)
        {
            _clock = Array.Find(dangers, danger => danger is FadeClock && danger.Zone == Road.NumberOf(Area)) as FadeClock;
            if (_clock == null || Floor == null)
            {
                throw new MissingReferenceException("FadeView needs the clock of the fade and the floor. Build the world again.");
            }

            _course = course;
            _fade = course.Data(Area).fade;
            _up = new float[_fade.sections.Length];
            _moved = new bool[_fade.sections.Length];
            _keys = new List<Key>[_fade.sections.Length];
            for (int section = 0; section < _keys.Length; section++)
            {
                _keys[section] = Find(_fade.sections[section]);
            }

            if (_strip != null && Floor is KeyFloor floor)
            {
                _strip.Load(floor, Area, course.Data(Area));
            }

            Forget();
        }

        /// <inheritdoc/>
        public override void Cut(in RunnerState tavi)
        {
            for (int section = 0; section < _keys.Length; section++)
            {
                _up[section] = 0f;
                _moved[section] = _clock.IsAwake(section);
                Move(section);
            }

            _stripTime = 0f;
            Forget();
        }

        /// <inheritdoc/>
        public override void Record(in RunnerState tavi, bool lessMotion, float dt)
        {
            for (int section = 0; section < _keys.Length; section++)
            {
                // The rows rise in the last moment before the rule has them back. If he steps on the section again before that, they go down
                // again; no key falls sooner after an awakening than this takes.
                float back = _clock.BackIn(section) / (_clock.Pace * RiseLasts);
                float before = _up[section];
                bool awake = _clock.IsAwake(section);
                _up[section] = awake && back >= 1f ? Mathf.Min(1f, before + (dt / RiseLasts)) : Mathf.Min(back, Mathf.Max(0f, before - (dt / RiseLasts)));
                if (awake || _moved[section])
                {
                    // Once more after the last row is up: what shook in that moment lies still from now on.
                    Move(section);
                }

                _moved[section] = awake || before > 0f;
            }

            if (_strip != null && _strip.Shown != null)
            {
                float ahead = _strip.transform.position.z - tavi.Feet.Z;
                bool seen = ahead < StripSeenFrom && ahead > -StripSeenTo;
                _strip.Shown.enabled = seen;
                if (seen)
                {
                    _stripTime = Mathf.Repeat(_stripTime + dt, StripLasts(_fade, _clock.Pace));
                    MoveStrip();
                }
            }
        }

        /// <inheritdoc/>
        public override void Hold()
        {
        }

        /// <inheritdoc/>
        public override void Present(float share, V3 eye)
        {
            if (_strip != null)
            {
                _strip.Present();
            }
        }

        /// <summary>The road is heard as it gives way, each few metres once, from where it does, until its last row has gone; and felt each time
        /// the fall has come nearer, as long as he is on that road.</summary>
        /// <inheritdoc/>
        public override bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            cue = default;
            int here = tavi.Area == Area ? _clock.SectionAt(tavi.M) : -1;
            if (here >= 0 && here != _sounds && _clock.IsAwake(here))
            {
                Forget();
                _sounds = here;
            }

            bool near = tavi.Area == Area || tavi.Area == Road.Behind(Road.NumberOf(Area));
            if (_sounds < 0 || !near || tavi.Mode == RunnerMode.KnockedOut || !_clock.IsAwake(_sounds))
            {
                Forget();
                return false;
            }

            float front = _clock.FrontOf(_sounds);
            float away = tavi.M + (tavi.Area == Area ? 0f : _course.LengthOf(Area)) - front;
            float steps = Mathf.Floor(away / LostStep);

            // The first look only tells how near it is.
            bool nearer = here == _sounds && _felt != float.MaxValue && steps < _felt && away < HeardWithin;
            _felt = _felt == float.MaxValue ? steps : Mathf.Min(_felt, steps);
            FadeSectionData road = _fade.sections[_sounds];
            bool crackles = front >= _heard && front >= road.from && front < road.to && away < HeardWithin;
            if (crackles)
            {
                _heard = front + CrackleEvery;
            }

            if (!crackles && !nearer)
            {
                return false;
            }

            float from = Mathf.Clamp(front, 0f, _course.LengthOf(Area));
            cue = new ZoneCue
            {
                Sound = crackles ? SoundBoard.FadeCrackle : SoundBoard.FadeTick,
                Caption = SoundCaption.Fade,
                At = _course.ToWorld(Area, from, _course.CentreU(Area, from)),
                Seconds = SoundCaption.FadeSounds,
                Softer = Mathf.Clamp01(away / HeardWithin),
                Pace = _clock.Pace,
                Pulse = nearer ? HapticPulse.Light : (HapticPulse?)null
            };
            return true;
        }

        private void Forget()
        {
            _sounds = -1;
            _heard = float.MinValue;
            _felt = float.MaxValue;
        }

        // It falls as the road does: row after row at the speed of the fall, and all rows come back together.
        private void MoveStrip()
        {
            float rises = _stripTime - (StripLasts(_fade, _clock.Pace) - RiseLasts);
            for (int row = 0; row < FadeStrip.Rows; row++)
            {
                float gone = _stripTime - ((StripWaits + (row * FadeStrip.RowDepth / _fade.speed)) / _clock.Pace);
                float drop = rises > 0f ? 1f - (rises / RiseLasts) : Mathf.Clamp01(gone / FallLasts);
                _strip.Drop(row, rises > 0f ? 0f : Mathf.Clamp01(1f + (gone / ShakeLasts)), drop);
            }
        }

        // Every key of the floor in the rows of a section, with a place on it that the clock knows it by.
        private List<Key> Find(FadeSectionData section)
        {
            var found = new List<Key>();
            for (float m = section.from + 1f; m < section.to; m += 2f)
            {
                _course.TryWidth(Area, m, out float middle, out float half);
                int last = -1;
                for (float u = middle + half - (0.5f * TryEvery); u > middle - half; u -= TryEvery)
                {
                    V3 at = _course.ToWorld(Area, m, u);
                    int key = Floor.FindKey(Area, at.X, at.Z);
                    if (key >= 0 && key != last)
                    {
                        found.Add(new Key { Id = key, M = m, U = u });
                        last = key;
                    }
                }
            }

            return found;
        }

        private void Move(int section)
        {
            bool awake = _clock.IsAwake(section);
            bool rises = _clock.BackIn(section) < _clock.Pace * RiseLasts;
            foreach (Key key in _keys[section])
            {
                if (awake)
                {
                    float gone = _clock.FallenFor(key.M, key.U) / _clock.Pace;
                    key.Down = gone < 0f ? 0f : Mathf.Min(_up[section], Mathf.Clamp01(Mathf.Max(gone, 0.01f) / FallLasts));
                    Floor.Drop(key.Id, gone >= 0f && rises ? 0f : Mathf.Clamp01(1f + (gone / ShakeLasts)), key.Down);
                }
                else
                {
                    key.Down = Mathf.Min(key.Down, _up[section]);
                    Floor.Drop(key.Id, 0f, key.Down);
                }
            }
        }

        private sealed class Key
        {
            public int Id;
            public float M, U, Down;
        }
    }
}
