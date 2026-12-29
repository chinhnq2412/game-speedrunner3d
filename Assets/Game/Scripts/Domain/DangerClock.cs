using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The clock of the dangers of one zone. It reads Tavi and nobody else, so every danger is the same with the crew on or off.
    /// Order of one fixed step: Tick, then the runners move, then Hits for each of them.
    /// </summary>
    public abstract class DangerClock
    {
        /// <summary>Share of their speed at which all dangers run with the help option "Calm dangers". GDD.md 9.</summary>
        public const float CalmPace = 0.8f;

        /// <summary>Room in a list for the marks of all dangers: Klonk's ring, two hills with tyres, two roads under presses, a snowball.</summary>
        protected const int MostMarks = (2 * TyreClock.MostTyres) + 14;

        private const float FadeFrom = 1.5f;
        private const float FadeTo = 3f;
        private const float FadedShare = 0.3f;

        private readonly AreaId _place;

        // Another road before this one has the same danger; and Tavi is on this one or on the plaza before it.
        private bool _second;
        private bool _reached;

        // The stretch of the zone on which it lies; and m at which Tavi starts it in a zone with beacons.
        private float _from;
        private float _to = float.MaxValue;
        private float _startsAt;

        /// <summary>Creates the clock.</summary>
        /// <param name="area">Data of the zone.</param>
        /// <param name="course">Converts the places of the zone to world points.</param>
        protected DangerClock(AreaData area, ICourse course)
        {
            Area = area ?? throw new ArgumentNullException(nameof(area));
            Course = course ?? throw new ArgumentNullException(nameof(course));
            Zone = Road.NumberOf((AreaId)Enum.Parse(typeof(AreaId), area.id, true));
            _place = Road.Zone(Zone);
            HasBeacons = Beacons.Has(area);
        }

        /// <summary>Gets the number of the zone that this danger belongs to.</summary>
        public int Zone { get; }

        /// <summary>Gets the data of the zone.</summary>
        protected AreaData Area { get; }

        /// <summary>Gets the course.</summary>
        protected ICourse Course { get; }

        /// <summary>
        /// Gets or sets whether the danger runs calmly from its next <see cref="Restart"/> or <see cref="TakeCalm"/> on. Not at once: a mark that
        /// lies on the floor already would come true at another moment than it has shown.
        /// </summary>
        public bool Calm { get; set; }

        /// <summary>Gets what a runner is knocked out by when this danger hits him; None for a danger that never does.</summary>
        public abstract HitCause Cause { get; }

        /// <summary>
        /// Gets whether this danger begins anew for a Tavi whom the Safety bar has led back to the start of the zone: one that he starts himself.
        /// He then finds it as he found it first. The others run on. In a zone with beacons every danger waits for him, and so it does here.
        /// </summary>
        public virtual bool BeginsAnew => HasBeacons;

        /// <summary>Gets the seconds of this danger that pass in one second of the game: 1, or <see cref="CalmPace"/>.</summary>
        public float Pace { get; private set; } = 1f;

        /// <summary>Gets whether the zone has beacons. Its dangers stand until Tavi leaves the one before their beat, after every return too.</summary>
        protected bool HasBeacons { get; }

        /// <summary>
        /// Gets whether this clock writes what a view holds once for a kind of danger: the first of its kind on the road always does, and a later
        /// one over it from the plaza before its zone on.
        /// </summary>
        protected bool Speaks => !_second || _reached;

        /// <summary>Gets the m at which Tavi starts this danger; 0 in a zone without beacons.</summary>
        protected float StartsAt => _startsAt;

        /// <summary>Gives the pace of the dangers in a view. A view that no danger has written yet has the usual one.</summary>
        /// <param name="view">The dangers of a step.</param>
        /// <returns>1, or <see cref="CalmPace"/>; never 0.</returns>
        public static float PaceOf(in DangerView view)
        {
            return view.Pace > 0f ? view.Pace : 1f;
        }

        /// <summary>Puts the danger back to its place before a new run.</summary>
        public abstract void Restart();

        /// <summary>
        /// Takes over the wish for calm dangers in the middle of a run, before Tavi has reached the zone. Most dangers wait there and begin anew,
        /// which nobody sees. One that moves already keeps its place and only changes its pace.
        /// </summary>
        public virtual void TakeCalm()
        {
            Restart();
        }

        /// <summary>Moves the danger by one fixed step.</summary>
        /// <param name="tavi">Tavi after the step before.</param>
        /// <param name="dt">Length of the step in seconds of the game. The danger itself makes them its own.</param>
        public abstract void Tick(in RunnerState tavi, float dt);

        /// <summary>
        /// Tells whether this danger comes after Tavi. The camera looks ahead and cannot show it: it steps back as on a plaza, and the interface
        /// says how far away the danger is.
        /// </summary>
        /// <param name="tavi">Tavi.</param>
        /// <returns>False for a danger that lies ahead.</returns>
        public virtual bool ComesBehind(in RunnerState tavi)
        {
            return false;
        }

        /// <summary>Tells whether the danger knocks a runner out in this step. A mark that only warns never does.</summary>
        /// <param name="runner">Tavi or a co-player, after this step's move.</param>
        /// <returns>True when it does.</returns>
        public abstract bool Hits(in RunnerState runner);

        /// <summary>Gives the point from which a hit throws a runner away.</summary>
        /// <param name="runner">A runner that this danger hits in this step.</param>
        /// <returns>World point.</returns>
        public abstract V3 CauseOf(in RunnerState runner);

        /// <summary>
        /// Pushes a runner out of the body of the danger where that body does not knock anybody out. A danger without such a body, as
        /// here, pushes nobody.
        /// </summary>
        /// <param name="x">World X of the runner, corrected in place.</param>
        /// <param name="z">World Z, corrected in place.</param>
        /// <param name="vx">Speed along X, corrected in place.</param>
        /// <param name="vz">Speed along Z, corrected in place.</param>
        /// <param name="radius">Radius of the runner.</param>
        /// <returns>True when the runner touched it.</returns>
        public virtual bool PushAside(ref float x, ref float z, ref float vx, ref float vz, float radius)
        {
            return false;
        }

        /// <summary>
        /// Gives how fast the danger carries a runner along in this step, on the ground and in the air. It comes on top of the way of his
        /// legs: neither his speed nor the rhythm of his steps feels it. A danger that carries nobody, as here, gives 0.
        /// </summary>
        /// <param name="runner">Tavi or a co-player, before this step's move.</param>
        /// <param name="vx">Speed along world X in m/s of the game.</param>
        /// <param name="vz">Speed along world Z in m/s of the game.</param>
        public virtual void Drift(in RunnerState runner, out float vx, out float vz)
        {
            vx = 0f;
            vz = 0f;
        }

        /// <summary>
        /// Gives how fast the ground under a runner moves. It carries him like <see cref="Drift"/>, but only from the ground: in a jump he keeps
        /// the speed of the ground that he left, and loses it as he lands. Ground that stands still, as here, gives 0.
        /// </summary>
        /// <param name="runner">Tavi or a co-player on the ground, before this step's move.</param>
        /// <param name="vx">Speed along world X in m/s of the game.</param>
        /// <param name="vz">Speed along world Z in m/s of the game.</param>
        public virtual void Ride(in RunnerState runner, out float vx, out float vz)
        {
            vx = 0f;
            vz = 0f;
        }

        /// <summary>Writes what others may know of the danger. The clocks write one after the other, Klonk's first.</summary>
        /// <param name="view">The view of this step.</param>
        public abstract void Fill(ref DangerView view);

        /// <summary>Says once, as the clock is made, what it needs to share the road with others.</summary>
        /// <param name="from">m at which it begins: the beacon before it is the one that Tavi leaves. No other danger of the zone has marks on its stretch.</param>
        /// <param name="to">m at which it ends.</param>
        /// <param name="has">Tells whether a zone has this kind of danger.</param>
        protected void Settle(float from, float to, Predicate<AreaData> has)
        {
            _from = from;
            _to = to;
            _startsAt = HasBeacons ? Beacons.LeftAt(Area.beacons, Math.Max(0, Beacons.Before(Area.beacons, from))) : 0f;
            for (int zone = 1; zone < Zone && Course is CourseMap road; zone++)
            {
                AreaData before = road.Data(Road.Zone(zone));
                _second |= before != null && has(before);
            }
        }

        /// <summary>Follows Tavi for <see cref="Speaks"/>. A clock that settled calls it in every tick.</summary>
        /// <param name="tavi">Tavi.</param>
        protected void Follow(in RunnerState tavi)
        {
            _reached = tavi.Area >= Road.Behind(Zone - 1);
        }

        /// <summary>
        /// Tells whether Tavi starts this danger: with his first step into the zone; in one with beacons as he leaves the one before the beat, with
        /// control and not on the run-up to another one.
        /// </summary>
        /// <param name="tavi">Tavi after the step before.</param>
        /// <returns>True from there on.</returns>
        protected bool Starts(in RunnerState tavi)
        {
            if (tavi.Area != _place || !HasBeacons)
            {
                return tavi.Area == _place && tavi.M >= 0f;
            }

            bool runs = tavi.Mode == RunnerMode.Run || tavi.Mode == RunnerMode.Air;
            return runs && tavi.M >= _startsAt && !Beacons.IsAtOne(Area.beacons, tavi.M);
        }

        /// <summary>Makes a list the one with the marks of a view: those of the other zones stay in it, whoever wrote them last, and its own go.</summary>
        /// <param name="view">The view of this step.</param>
        /// <param name="own">The list of this clock; its own marks can be added then.</param>
        protected void TakeMarks(ref DangerView view, List<MarkArea> own)
        {
            if (ReferenceEquals(view.Marks, own))
            {
                for (int i = own.Count - 1; i >= 0; i--)
                {
                    if (Writes(own[i]))
                    {
                        own.RemoveAt(i);
                    }
                }

                return;
            }

            own.Clear();
            for (int i = 0; view.Marks != null && i < view.Marks.Count; i++)
            {
                if (!Writes(view.Marks[i]))
                {
                    own.Add(view.Marks[i]);
                }
            }

            view.Marks = own;
        }

        /// <summary>Takes over the wish for calm dangers. Every danger calls it as it begins anew.</summary>
        protected void TakePace()
        {
            Pace = Calm ? CalmPace : 1f;
        }

        // In a zone with several dangers their marks lie on different stretches.
        private bool Writes(in MarkArea mark)
        {
            return mark.Area == _place && mark.M >= _from && mark.M <= _to;
        }

        /// <summary>Gives how strongly a danger is drawn that Tavi has passed, so that it never hides him.</summary>
        /// <param name="behind">Metres it is behind Tavi.</param>
        /// <returns>1 up to 1.5 m, then less, 0.3 from 3 m on.</returns>
        protected static float Behind(float behind)
        {
            float share = Math.Max(0f, Math.Min(1f, (behind - FadeFrom) / (FadeTo - FadeFrom)));
            return 1f - (1f - FadedShare) * share;
        }
    }
}
