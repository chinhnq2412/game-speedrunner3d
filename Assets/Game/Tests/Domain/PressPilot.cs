using System;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// Finds the way through Press Hall for the automatic player: it waits before the shutter and in the rests, a run-up before the heads,
    /// and comes under them at full speed as they lift. Where the time is too short it waits for the next opening. It only steers.
    /// </summary>
    public sealed class PressPilot
    {
        // Seconds to spare as the heads land behind him, and at the least when he comes late on purpose.
        private const float Spare = 0.02f, LeastSpare = 0.15f;

        // Where he waits: metres before the heads, and seconds of his speed. The shutter leaves him no room for a run-up, so he leans on it for
        // the last tenth of a second.
        private const float StopsBefore = 1f, RunUp = 0.25f, AtShutter = 0.42f, LeansFor = 0.1f;

        // He sets off when so great a share of his speed takes him there in time.
        private const float SetsOff = 0.9f;

        // How fast he goes over to his line, for each metre beside it, and at most as a share of his speed.
        private const float ToLine = 5f, MostAside = 0.6f;
        private const float Brakes = 60f;

        private readonly CourseMap _course;
        private readonly PressClock _clock;
        private readonly PressData _press;
        private readonly AreaId _zone;
        private readonly float _zeroZ;

        /// <summary>Creates the pilot.</summary>
        /// <param name="course">The course of the game, with the zone of the clock on it.</param>
        /// <param name="clock">The clock of the presses.</param>
        public PressPilot(CourseMap course, PressClock clock)
        {
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _zone = Road.Zone(clock.Zone);
            _press = course.Data(_zone).press;
            _zeroZ = course.ToWorld(_zone, 0f, 0f).Z;
        }

        /// <summary>Gets or sets how far beside the middle of the road it runs, metres to the left.</summary>
        public float Line { get; set; }

        /// <summary>Gets or sets the seconds by which it comes later than it could, as a person does.</summary>
        public float Late { get; set; }

        /// <summary>Tells whether it knows the way here: in the zone, and on the plaza before it from the Go gate on.</summary>
        /// <param name="tavi">Tavi.</param>
        /// <returns>True when Next may be asked.</returns>
        public bool Leads(in RunnerState tavi)
        {
            return tavi.Area == _zone || (tavi.Area == Road.Behind(_clock.Zone - 1) && tavi.M >= _course.Data(tavi.Area).go.lineM - 1f);
        }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">Tavi after the last step.</param>
        /// <param name="topSpeed">His top speed.</param>
        /// <returns>Stick in world axes.</returns>
        public RunnerInput Next(in RunnerState tavi, float topSpeed)
        {
            // Only the time of the presses: a clock writes its marks into the list that all dangers share, and that is not his to write.
            var danger = new DangerView { Presses = _clock.Started, PressTime = _clock.Time, Pace = _clock.Pace };
            float m = tavi.Feet.Z - _zeroZ;
            int next = PressClock.PairAt(_press, m) >= 0 ? -1 : PressClock.NextPair(_press, m);
            float share = next < 0 ? 1f : ShareTo(danger, next, PressClock.StartOf(_press, next) - CourseMap.RunnerRadius - m, tavi.Velocity.Z, topSpeed);

            // From the gate on he stays in its middle, and goes over to his line in the first rest: a step to the side costs time under the heads.
            float line = m < _press.from + _press.length ? _course.Data(Road.Behind(_clock.Zone - 1)).go.u : Line;
            float aside = Math.Max(-MostAside, Math.Min(MostAside, (tavi.U - line) * ToLine / topSpeed));
            return new RunnerInput { MoveX = aside, MoveZ = share * (float)Math.Sqrt(1f - (aside * aside)) };
        }

        private float ShareTo(in DangerView danger, int pair, float way, float speed, float topSpeed)
        {
            bool shut = pair == 0 && _clock.Shut;
            float late = Math.Min(Late, Math.Max(0f, PressWay.Spare(_press, danger, topSpeed) - LeastSpare));
            float open = PressWay.OpenFor(_press, danger, pair);
            float through = PressWay.SecondsFor(way + CourseMap.RunnerRadius + _press.length, speed, topSpeed);
            bool passes = open >= 0f && through <= PressWay.LandsIn(_press, danger, pair) - Spare;
            if (passes && open >= late)
            {
                return 1f;
            }

            float seconds = passes ? late - open : PressWay.OpensIn(_press, danger, pair, true) + late;
            float needs = PressWay.SpeedFor(way, seconds, speed, topSpeed);
            if (needs >= SetsOff * topSpeed)
            {
                return needs / topSpeed;
            }

            // Too early: to the place where he waits, and there he stands.
            // On the shutter he leans in the last moment, or he would lose the first steps behind it.
            if (shut && Late <= 0f && seconds < LeansFor)
            {
                return 1f;
            }

            float place = shut ? AtShutter - CourseMap.RunnerRadius : StopsBefore + (RunUp * topSpeed);
            return Math.Min(1f, (float)Math.Sqrt(2f * Brakes * Math.Max(0f, way - place)) / topSpeed);
        }
    }
}
