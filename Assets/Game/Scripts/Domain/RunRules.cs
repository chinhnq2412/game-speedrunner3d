using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>What happened to the run in one fixed step.</summary>
    [Flags]
    public enum RunEvents
    {
        /// <summary>Nothing.</summary>
        None = 0,

        /// <summary>Tavi went through Gate 1: a run begins.</summary>
        RunStarted = 1,

        /// <summary>Tavi crossed the first line of a zone; NextZone names it.</summary>
        ZoneEntered = 2,

        /// <summary>Tavi crossed the arch at the end of a zone; ClearedZone names it.</summary>
        ArchCrossed = 4,

        /// <summary>Tavi went through the Go gate: the prize is open again.</summary>
        WentOn = 8,

        /// <summary>The run ended. Payout and ClearedZone go to IProgressService.EndRun, once.</summary>
        RunEnded = 16,

        /// <summary>The run ended on the Bank key.</summary>
        Banked = 32,

        /// <summary>The run ended at the fence that closes this build.</summary>
        FenceReached = 64,

        /// <summary>A danger knocked Tavi out.</summary>
        KnockedOut = 128,

        /// <summary>Tavi fell in zone 1 and has reached the powder.</summary>
        Fell = 256,

        /// <summary>Tavi is back on the island and has control.</summary>
        BackOnDeck = 512,

        /// <summary>The result panel is due.</summary>
        PanelDue = 1024,

        /// <summary>Tavi has control in the hall.</summary>
        InHall = 2048
    }

    /// <summary>
    /// The rules of a run: arch, bank, Go gate, closed fence, fall and knock-out. GDD.md section 7. It reads Tavi and the hit of this
    /// step; no value of the crew can reach it.
    /// </summary>
    public sealed class RunRules
    {
        /// <summary>
        /// Seconds between a prize and its panel: the Medal rises and Tavi cheers first. UI_DESIGN.md section 7. The picture has turned
        /// a little earlier.
        /// </summary>
        public const float PrizePanel = 0.7f, PrizeTurned = 0.6f;

        private const int ZoneCount = 3;
        private const float FenceTouch = 0.02f;

        private readonly CourseMap _course;
        private readonly ReturnTimeline _return;
        private readonly KnockOutTimeline _knockOut = new KnockOutTimeline();
        private readonly ArrivalTimeline _arrival = new ArrivalTimeline();
        private readonly float[] _zoneTimes = new float[ZoneCount];
        private RunPhase _phase = RunPhase.Loading;
        private double _zoneTime;
        private double _dwell;
        private double _sincePrize;
        private float _deckM;

        /// <summary>Creates the rules.</summary>
        /// <param name="course">The course, for the places of arches, keys and fences.</param>
        public RunRules(CourseMap course)
        {
            _course = course ?? throw new ArgumentNullException(nameof(course));
            AreaData islands = course.Data(AreaId.Zone1);
            _return = new ReturnTimeline(islands != null ? islands.returnTime : 1.5f);
        }

        /// <summary>Gets the part of the game Tavi is in; Paused while the game is paused.</summary>
        public RunPhase Phase => Paused ? RunPhase.Paused : _phase;

        /// <summary>Gets or sets whether the game is paused. A paused game does not call Tick.</summary>
        public bool Paused { get; set; }

        /// <summary>Gets the Medals that are safe when Tavi banks now: the prize of the last zone cleared in this run.</summary>
        public int Prize => GearTable.Prize(ClearedZone);

        /// <summary>Gets the last zone cleared in this run, 0 for none.</summary>
        public int ClearedZone { get; private set; }

        /// <summary>Gets the zone Tavi is in or runs for, 1 to 3.</summary>
        public int NextZone => Math.Min(ZoneCount, ClearedZone + 1);

        /// <summary>Gets whether the Go gate of the plaza Tavi has reached is shut: this build has no zone behind it.</summary>
        public bool GateShut => ClearedZone > 0 && _course.IsShut(PlazaOf(ClearedZone));

        /// <summary>Gets the Medals of the run that ended: the prize after a bank, 0 after a knock-out.</summary>
        public int Payout { get; private set; }

        /// <summary>Gets what knocked Tavi out.</summary>
        public HitCause Cause { get; private set; }

        /// <summary>Gets whether the last run ended with a prize.</summary>
        public bool WasBanked { get; private set; }

        /// <summary>Gets whether the last run ended at the fence that closes this build.</summary>
        public bool AtFence { get; private set; }

        /// <summary>Gets how far the picture has turned to Tavi with his prize, 0 to 1 with a soft start and end.</summary>
        public float Prize01 => _phase == RunPhase.Result && WasBanked ? Timeline.Ease(Timeline.Share(_sincePrize, 0.0, PrizeTurned)) : 0f;

        /// <summary>Gets the seconds since the run ended with a prize.</summary>
        public float SincePrize => (float)_sincePrize;

        /// <summary>Gets the seconds in the present zone.</summary>
        public float ZoneTime => (float)_zoneTime;

        /// <summary>Gets the seconds of the zones cleared in this run, zone 1 first.</summary>
        public IReadOnlyList<float> ZoneTimes => _zoneTimes;

        /// <summary>Gets the dwell on the Bank key, 0 to 1.</summary>
        public float Dwell01 { get; private set; }

        /// <summary>Gets what happened in the last step.</summary>
        public RunEvents Events { get; private set; }

        /// <summary>Gets the return after a fall.</summary>
        public ReturnTimeline Return => _return;

        /// <summary>Gets the knock-out.</summary>
        public KnockOutTimeline KnockOut => _knockOut;

        /// <summary>Gets the arrival after a knock-out.</summary>
        public ArrivalTimeline Arrival => _arrival;

        /// <summary>Gets what happened on the timelines in the last step: snow, sounds and the panel start from it.</summary>
        public TimelineEvents TimelineEvents { get; private set; }

        /// <summary>Gets or sets the world point of the danger that may hit in this step. Write it before Tick.</summary>
        public V3 DangerPoint { get; set; }

        /// <summary>Gets the world Z that Tavi may not go back behind: none in the hall, Gate 1 during a run.</summary>
        public float BackStopZ { get; private set; } = float.NegativeInfinity;

        /// <summary>Puts Tavi into the hall with control, at the start of the game, after a bank or after Give up run.</summary>
        public void OpenHall()
        {
            ResetRun();
            _phase = RunPhase.Hall;
        }

        /// <summary>Answers the tap on Try again or Train more after a knock-out.</summary>
        /// <param name="spawn">World point of the spawn key.</param>
        /// <param name="yaw">Heading there, degrees.</param>
        /// <param name="still">True with Less motion or Calm camera.</param>
        public void Arrive(V3 spawn, float yaw, bool still)
        {
            ResetRun();
            _phase = RunPhase.Arrival;
            _arrival.Begin(spawn, yaw, still);
        }

        /// <summary>Ends the run without a prize because the player asked for it. The hall comes next.</summary>
        /// <returns>True when a run was open; then EndRun(0, ClearedZone) is due.</returns>
        public bool GiveUp()
        {
            bool open = _phase == RunPhase.Zone || _phase == RunPhase.Plaza || _phase == RunPhase.PowderReturn;
            if (open)
            {
                End(0, false);
                _return.Cancel();
                _phase = RunPhase.Result;
            }

            return open;
        }

        /// <summary>Judges one fixed step. Call it after the contacts, then call Drive.</summary>
        /// <param name="tavi">Tavi after this step.</param>
        /// <param name="hit">What hit Tavi in this step.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Tick(in RunnerState tavi, HitCause hit, float dt)
        {
            Events = RunEvents.None;
            if (tavi.Grounded)
            {
                _deckM = tavi.M;
            }

            switch (_phase)
            {
                case RunPhase.Hall:
                    if (tavi.Area == AreaId.Zone1)
                    {
                        BeginRun();
                    }

                    break;
                case RunPhase.Zone:
                    TickZone(tavi, hit, dt);
                    break;
                case RunPhase.Plaza:
                    TickPlaza(tavi, dt);
                    break;
                case RunPhase.Result when WasBanked:
                    _sincePrize += dt;
                    Events |= Timeline.Passed(_sincePrize - dt, _sincePrize, PrizePanel) ? RunEvents.PanelDue : RunEvents.None;
                    break;
            }
        }

        /// <summary>Moves Tavi while a script has him: the return from the powder, the tumble, the arrival. Call it once after Tick.</summary>
        /// <param name="tavi">Tavi's motor.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Drive(RunnerMotion tavi, float dt)
        {
            TimelineEvents = TimelineEvents.None;
            tavi.BackStopZ = BackStopZ;
            if (_return.Active)
            {
                TimelineEvents = _return.Drive(tavi, dt);
                if ((TimelineEvents & TimelineEvents.ControlBack) != 0)
                {
                    Events |= RunEvents.BackOnDeck;
                    _phase = RunPhase.Zone;
                }
            }
            else if (_knockOut.Active)
            {
                TimelineEvents = _knockOut.Drive(tavi, _course, dt);
                if ((TimelineEvents & TimelineEvents.PanelDue) != 0)
                {
                    Events |= RunEvents.PanelDue;
                    _phase = RunPhase.Result;
                }
            }
            else if (_arrival.Active)
            {
                TimelineEvents = _arrival.Drive(tavi, dt);
                if ((TimelineEvents & TimelineEvents.ControlBack) != 0)
                {
                    Events |= RunEvents.InHall;
                    _phase = RunPhase.Hall;
                }
            }
        }

        private void ResetRun()
        {
            ClearedZone = 0;
            Payout = 0;
            Cause = HitCause.None;
            WasBanked = false;
            AtFence = false;
            _sincePrize = 0.0;
            Dwell01 = 0f;
            _dwell = 0.0;
            _zoneTime = 0.0;
            Array.Clear(_zoneTimes, 0, _zoneTimes.Length);
            _return.Cancel();
            _knockOut.Cancel();
            BackStopZ = float.NegativeInfinity;
        }

        private void BeginRun()
        {
            Events |= RunEvents.RunStarted;
            BackStopZ = _course.ToWorld(AreaId.Zone1, 0f, 0f).Z;
            EnterZone();
        }

        private void EnterZone()
        {
            Events |= RunEvents.ZoneEntered;
            _phase = RunPhase.Zone;
            _zoneTime = 0.0;
        }

        private void TickZone(in RunnerState tavi, HitCause hit, float dt)
        {
            AreaId zone = ZoneArea(NextZone);
            if (tavi.Area == PlazaOf(NextZone - 1))
            {
                // Behind the Go gate, still on the last 2 m of the plaza.
                return;
            }

            if (_zoneTime <= 0.0 && NextZone > 1)
            {
                Events |= RunEvents.ZoneEntered;
            }

            _zoneTime += dt;
            if (hit != HitCause.None)
            {
                Cause = hit;
                Events |= RunEvents.KnockedOut;
                End(0, false);
                _phase = RunPhase.KnockOut;
                _knockOut.Begin(tavi, DangerPoint);
                return;
            }

            if (tavi.Mode == RunnerMode.Fallen)
            {
                AreaData islands = _course.Data(AreaId.Zone1);
                if (ReturnTimeline.InPowder(tavi, 0f, islands.basinDepth))
                {
                    Events |= RunEvents.Fell;
                    _phase = RunPhase.PowderReturn;
                    _return.Begin(tavi.Feet, _course.ReturnPoint(tavi.Deck, _deckM), 0f);
                }

                return;
            }

            float fence = _course.ClosedTouchM(zone);
            if (fence > 0f && tavi.Area == zone && tavi.M >= fence - FenceTouch)
            {
                Events |= RunEvents.FenceReached;
                AtFence = true;
                End(Prize, true);
                _phase = RunPhase.Result;
                return;
            }

            if (tavi.Area == PlazaOf(NextZone))
            {
                _zoneTimes[NextZone - 1] = (float)_zoneTime;
                ClearedZone = NextZone;
                Events |= RunEvents.ArchCrossed;
                _phase = RunPhase.Plaza;
                _dwell = 0.0;
                Dwell01 = 0f;
            }
        }

        private void TickPlaza(in RunnerState tavi, float dt)
        {
            AreaData plaza = _course.Data(PlazaOf(ClearedZone));
            if (tavi.M >= plaza.go.lineM && !GateShut)
            {
                Events |= RunEvents.WentOn;
                Dwell01 = 0f;
                _dwell = 0.0;
                _zoneTime = 0.0;
                _phase = RunPhase.Zone;
                return;
            }

            float dm = tavi.M - plaza.bank.m;
            float du = tavi.U - plaza.bank.u;
            float radius = plaza.bank.diameter * 0.5f;
            _dwell = tavi.Grounded && dm * dm + du * du <= radius * radius ? _dwell + dt : 0.0;
            Dwell01 = (float)Math.Min(1.0, _dwell / plaza.bank.dwell);
            if (_dwell + 1e-5 >= plaza.bank.dwell)
            {
                Events |= RunEvents.Banked;
                End(Prize, true);
                _phase = RunPhase.Result;
            }
        }

        private void End(int payout, bool banked)
        {
            Payout = payout;
            WasBanked = banked;
            Events |= RunEvents.RunEnded;
        }

        private static AreaId ZoneArea(int zone)
        {
            return zone == 1 ? AreaId.Zone1 : zone == 2 ? AreaId.Zone2 : AreaId.Zone3;
        }

        private static AreaId PlazaOf(int zone)
        {
            return zone <= 0 ? AreaId.Hall : zone == 1 ? AreaId.Plaza1 : zone == 2 ? AreaId.Plaza2 : AreaId.Plaza3;
        }
    }
}
