using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// A road that falls away behind Tavi. LEVEL_DESIGN.md 4.7, GDD.md 7. It has sections; each sleeps until his first step on it. A moment
    /// later its rows fall in their order, and a key that he has touched falls soon after the touch. All rows are back a while after he has
    /// solid ground again. Nobody else wakes a section or makes a key fall. The danger hits nobody: it takes the ground away, and
    /// <see cref="CourseMap.TryGround"/> asks it.
    /// </summary>
    public sealed class FadeClock : DangerClock
    {
        // A step that ends this near to a fall belongs to what follows.
        private const double Tolerance = 1e-4;

        private readonly FadeData _fade;
        private readonly CourseMap _course;
        private readonly AreaId _zone;
        private readonly Section[] _sections;

        // Index of the beacon before the first section, -1 in a zone without beacons.
        private readonly int _beat;

        // Whether the last ground that he had was solid. A jump from there does not begin the wait anew; who jumps off a key has none until he lands.
        private bool _onSolid;

        /// <summary>Creates the clock. From then on the course asks it for the ground of its zone, in the place of the clock before it.</summary>
        /// <param name="bridge">Data of a zone with sections that fade.</param>
        /// <param name="course">The course with that zone on it.</param>
        public FadeClock(AreaData bridge, CourseMap course)
            : base(bridge, course)
        {
            _fade = bridge.fade ?? throw new ArgumentException("the zone does not fade", nameof(bridge));
            _course = course;
            _zone = Road.Zone(Zone);
            _sections = new Section[_fade.sections.Length];
            for (int i = 0; i < _sections.Length; i++)
            {
                FadeSectionData data = _fade.sections[i];
                int rows = (int)Math.Round((data.to - data.from) / PartDeck.RowDepth);
                _sections[i] = new Section { From = data.from, To = data.to, Touched = new double[rows, PartDeck.MostKeys] };
            }

            Settle(_fade.sections[0].from, _fade.sections[_fade.sections.Length - 1].to, zone => zone.fade != null && zone.fade.sections != null && zone.fade.sections.Length > 0);
            _beat = HasBeacons ? Beacons.Before(bridge.beacons, _fade.sections[0].from) : -1;
            Restart();
            course.Fades(_zone, this);
        }

        /// <inheritdoc/>
        public override HitCause Cause => HitCause.None;

        /// <inheritdoc/>
        public override bool BeginsAnew => true;

        /// <summary>Gets or sets how many seconds in advance the clock is asked for the ground; 0 is now. For whoever looks where a fall ends.</summary>
        public float Ahead { get; set; }

        /// <summary>Gets the number of sections.</summary>
        public int Sections => _sections.Length;

        /// <summary>Gives the seconds after the first step at which a row falls: the wait, and the time until the fall has reached its first metre.</summary>
        /// <param name="fade">The fade of the zone.</param>
        /// <param name="row">Index of the row in its section, from 0.</param>
        /// <returns>Seconds in the danger's own time.</returns>
        public static double RowFallsAt(FadeData fade, int row)
        {
            return Exact(fade.wait) + (row * (double)PartDeck.RowDepth / Exact(fade.speed));
        }

        /// <summary>Gives the section that a place belongs to.</summary>
        /// <param name="m">Along the zone.</param>
        /// <returns>Index from 0, -1 on solid ground.</returns>
        public int SectionAt(float m)
        {
            for (int i = 0; i < _sections.Length; i++)
            {
                if (m >= _sections[i].From && m < _sections[i].To)
                {
                    return i;
                }
            }

            return -1;
        }

        /// <summary>Tells whether a section is awake: Tavi has stepped on it, and its rows are not back yet.</summary>
        /// <param name="section">Index from 0.</param>
        /// <returns>False while it sleeps.</returns>
        public bool IsAwake(int section)
        {
            return _sections[section].Awake;
        }

        /// <summary>
        /// Gives where the fall is in a section: all rows that begin before it are gone. It begins before the section, as far as it goes in the
        /// wait, and comes on evenly.
        /// </summary>
        /// <param name="section">Index from 0.</param>
        /// <returns>Metres along the zone; far before the zone while the section sleeps.</returns>
        public float FrontOf(int section)
        {
            Section s = _sections[section];
            return s.Awake ? s.From + (float)((s.Since - Exact(_fade.wait)) * Exact(_fade.speed)) : float.NegativeInfinity;
        }

        /// <summary>Gives the time until all rows of a section are back.</summary>
        /// <param name="section">Index from 0.</param>
        /// <returns>Seconds in the danger's own time; infinity while the section sleeps or Tavi has no solid ground.</returns>
        public float BackIn(int section)
        {
            Section s = _sections[section];
            return s.Awake && s.Solid > 0.0 ? (float)(Exact(_fade.back) - s.Solid) : float.PositiveInfinity;
        }

        /// <summary>Tells how far behind Tavi the fall is. In a jump he still belongs to the section below him.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <param name="metres">Metres along the road from him back to the fall; 0 when nothing is behind him.</param>
        /// <returns>True over a section that is awake, as long as the fall has not passed him.</returns>
        public bool TryBehind(in RunnerState tavi, out float metres)
        {
            int section = tavi.Area == _zone ? SectionAt(tavi.M) : -1;
            float away = section >= 0 && IsAwake(section) ? tavi.M - FrontOf(section) : -1f;
            metres = Math.Max(0f, away);
            return away >= 0f;
        }

        /// <summary>Gives how long ago the key at a place has fallen.</summary>
        /// <param name="m">Along the zone.</param>
        /// <param name="u">Across the zone.</param>
        /// <returns>Seconds in the danger's own time, below 0 before it falls; negative infinity for a key that nothing makes fall.</returns>
        public float FallenFor(float m, float u)
        {
            int section = SectionAt(m);
            if (section < 0 || !_sections[section].Awake)
            {
                return float.NegativeInfinity;
            }

            Section s = _sections[section];
            int row = RowOf(s, m);
            return (float)(s.Since + Ahead - Math.Min(RowFallsAt(_fade, row), s.Touched[row, _course.KeyAt(_zone, m, u)]));
        }

        /// <summary>Tells whether the ground at a place has fallen away.</summary>
        /// <param name="m">Along the zone.</param>
        /// <param name="u">Across the zone.</param>
        /// <returns>True where nobody can stand now.</returns>
        public bool IsGone(float m, float u)
        {
            return FallenFor(m, u) >= -Tolerance;
        }

        /// <summary>
        /// True in the whole zone, on its solid ground too: the camera would only come and go there. In a zone with beacons from the one before the
        /// sections to the next one.
        /// </summary>
        /// <inheritdoc/>
        public override bool ComesBehind(in RunnerState tavi)
        {
            return tavi.Area == _zone && (!HasBeacons || Beacons.Before(Area.beacons, tavi.M) == _beat);
        }

        /// <inheritdoc/>
        public override void Restart()
        {
            TakePace();
            _onSolid = false;
            foreach (Section section in _sections)
            {
                Rise(section);
            }
        }

        /// <inheritdoc/>
        public override void Tick(in RunnerState tavi, float dt)
        {
            double step = (double)dt * Pace;
            int under = tavi.Grounded && tavi.Area == _zone ? SectionAt(tavi.M) : -1;
            _onSolid = tavi.Grounded ? under < 0 : _onSolid;
            for (int i = 0; i < _sections.Length; i++)
            {
                Section s = _sections[i];
                if (s.Awake)
                {
                    s.Since += step;
                    s.Solid = _onSolid ? s.Solid + step : 0.0;
                    if (s.Solid >= Exact(_fade.back) - Tolerance)
                    {
                        Rise(s);
                    }
                }

                if (i == under)
                {
                    Touch(s, tavi.M, tavi.U);
                }
            }
        }

        /// <inheritdoc/>
        public override bool Hits(in RunnerState runner)
        {
            return false;
        }

        /// <inheritdoc/>
        public override V3 CauseOf(in RunnerState runner)
        {
            return runner.Feet;
        }

        /// <inheritdoc/>
        public override void Fill(ref DangerView view)
        {
            view.Pace = Pace;
        }

        // A number of the data files, without the error of its float.
        private static double Exact(float value)
        {
            return Math.Round(value, 4);
        }

        private static int RowOf(Section section, float m)
        {
            return Math.Min(section.Touched.GetLength(0) - 1, (int)((m - section.From) / PartDeck.RowDepth));
        }

        private static void Rise(Section section)
        {
            section.Awake = false;
            section.Since = 0.0;
            section.Solid = 0.0;
            for (int row = 0; row < section.Touched.GetLength(0); row++)
            {
                for (int key = 0; key < PartDeck.MostKeys; key++)
                {
                    section.Touched[row, key] = double.PositiveInfinity;
                }
            }
        }

        private void Touch(Section section, float m, float u)
        {
            section.Awake = true;
            int row = RowOf(section, m), key = _course.KeyAt(_zone, m, u);
            section.Touched[row, key] = Math.Min(section.Touched[row, key], section.Since + Exact(_fade.touched));
        }

        private sealed class Section
        {
            public float From, To;
            public bool Awake;

            // Seconds since Tavi's first step, and those for which he has solid ground again.
            public double Since, Solid;

            // When each key falls because of his touch, by row and by its place in the row.
            public double[,] Touched;
        }
    }
}
