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

        /// <summary>A danger knocked Tavi out, or he fell off the deck behind zone 1; Cause tells which.</summary>
        KnockedOut = 128,

        /// <summary>Tavi fell in zone 1 and has reached the powder.</summary>
        Fell = 256,

        /// <summary>Tavi is back on the island and has control.</summary>
        BackOnDeck = 512,

        /// <summary>The result panel is due.</summary>
        PanelDue = 1024,

        /// <summary>Tavi has control in the hall.</summary>
        InHall = 2048,

        /// <summary>
        /// The free return cuts to the start of the zone, or in a zone with beacons to the last one that is lit: Tavi is there, and the run goes on.
        /// </summary>
        FreeReturn = 4096,

        /// <summary>Tavi has passed a beacon that was dark; Battery.Lit names it.</summary>
        BeaconLit = 8192,

        /// <summary>A hit has taken a bar of the battery. With the last one the run ends in the same step.</summary>
        BarLost = 16384,

        /// <summary>Tavi crossed the line at the end of the road. ArchCrossed and RunEnded come with it.</summary>
        Finished = 32768,

        /// <summary>He never did that before: the whole city lights up. Comes with Finished; see FinishedBefore.</summary>
        FirstFinish = 65536
    }

    /// <summary>
    /// The rules of a run: arch, bank, Go gate, closed fence, fall and knock-out, the battery of a zone with beacons and the finish. GDD.md
    /// section 7. It reads Tavi and the hit of this step; no value of the crew can reach it.
    /// </summary>
    public sealed class RunRules
    {
        /// <summary>
        /// Seconds between a prize and its panel: the Medal rises and Tavi cheers first. UI_DESIGN.md section 7. The picture has turned
        /// a little earlier.
        /// </summary>
        public const float PrizePanel = 0.7f, PrizeTurned = 0.6f;

        /// <summary>Where a head start begins, metres into the zone: a little more than 2 m past the Go gate. LEVEL_DESIGN.md.</summary>
        public const float HeadStartM = 0.4f;

        /// <summary>
        /// Where the free return of the Safety bar puts Tavi in zones 1 to 3, metres into his zone on the middle of the road. UI_DESIGN.md 7.
        /// From zone 4 on it is <see cref="HeadStartM"/>, see <see cref="ReturnM"/>.
        /// </summary>
        public const float FreeReturnM = 2f;

        /// <summary>
        /// Before a zone with a shutter a head start and a free return begin on the plaza side of it, so many metres before the zone: he sees
        /// the whole first cycle of the presses. That is between the Go gate and the shutter. So they do before a zone whose first row falls
        /// away under his first step.
        /// </summary>
        public const float BeforeShutterM = 1f;

        // The last zone whose free return is at FreeReturnM.
        private const int LastWideStart = 3;

        private const float FenceTouch = 0.02f;

        // Whom a press throws out right beside the wall moves so far all the same.
        private const float LeastThrow = 0.3f;

        private readonly CourseMap _course;
        private readonly ReturnTimeline _return;
        private readonly KnockOutTimeline _knockOut = new KnockOutTimeline();
        private readonly ArrivalTimeline _arrival = new ArrivalTimeline();
        private readonly float[] _zoneTimes = new float[Road.ZoneCount];
        private readonly Battery _battery = new Battery();
        private RunPhase _phase = RunPhase.Loading;
        private double _zoneTime;
        private double _dwell;
        private double _sincePrize;
        private float _deckM;
        private V3 _deckAt;
        private int _skipped;
        private bool _returned;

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

        /// <summary>Gets the part of the game Tavi is in, also while the game is paused.</summary>
        public RunPhase PhaseBelow => _phase;

        /// <summary>Gets or sets whether the game is paused. A paused game does not call Tick.</summary>
        public bool Paused { get; set; }

        /// <summary>Gets the Medals that are safe when Tavi banks now: the prize of the last zone cleared in this run.</summary>
        public int Prize => ClearedZone > _skipped ? GearTable.Prize(ClearedZone) : 0;

        /// <summary>Gets the last zone cleared in this run, or the one before a head start; 0 for none.</summary>
        public int ClearedZone { get; private set; }

        /// <summary>Gets the zone Tavi is in or runs for: 1 to 9, and never one behind the last zone of this build.</summary>
        public int NextZone => Math.Min(_course.LastZone, ClearedZone + 1);

        /// <summary>Gets whether the Go gate of the plaza Tavi has reached is shut: this build has no zone behind it.</summary>
        public bool GateShut => ClearedZone > 0 && _course.IsShut(Road.Behind(ClearedZone));

        /// <summary>Gets the Medals of the run that ended: the prize after a bank, 0 after a knock-out.</summary>
        public int Payout { get; private set; }

        /// <summary>Gets what knocked Tavi out.</summary>
        public HitCause Cause { get; private set; }

        /// <summary>Gets whether the last run ended with a prize.</summary>
        public bool WasBanked { get; private set; }

        /// <summary>Gets whether the last run ended at the fence that closes this build.</summary>
        public bool AtFence { get; private set; }

        /// <summary>Gets whether the run is over because Tavi has crossed the line at the end of the road. Its prize is his, as after a bank.</summary>
        public bool Finished { get; private set; }

        /// <summary>Gets or sets whether the saved game knows an earlier finish: its record of the last zone is cleared. Write it before Tick.</summary>
        public bool FinishedBefore { get; set; }

        /// <summary>Gets the battery: bars left, bars at the start and the last beacon that is lit. It is off outside of a zone with beacons.</summary>
        public Battery Battery => _battery;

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

        /// <summary>
        /// Gets or sets the world point of the danger that may hit in this step. Write it before Tick. After a fall it is the place where
        /// Tavi stood last; that the rules write themselves.
        /// </summary>
        public V3 DangerPoint { get; set; }

        /// <summary>
        /// Gets or sets the help option "Safety bar": the first knock-out of a run leads back to the start of the zone, and the run goes
        /// on with its fee, its prize and its time. GDD.md 9. A zone with beacons has its own way back; there the option is one bar more at the
        /// first step into the zone, which is used last. Write it before Tick.
        /// </summary>
        public bool SafetyBar { get; set; }

        /// <summary>Gets or sets whether that return shows no drop and no hop: Less motion or Calm camera. It takes as long.</summary>
        public bool StillReturn { get; set; }

        /// <summary>Gets the Safety bar of this run: 0 the option is off, 1 the free return is there, 2 it was used.</summary>
        public int Safety => !SafetyBar ? 0 : _returned ? 2 : 1;

        /// <summary>Gets whether Tavi was knocked out and is on his way back into the run, from the hit until he has control again.</summary>
        public bool Returns { get; private set; }

        /// <summary>Gets the world Z that Tavi may not go back behind: none in the hall, Gate 1 during a run.</summary>
        public float BackStopZ { get; private set; } = float.NegativeInfinity;

        /// <summary>
        /// Gives the metre of a zone to which the free return of the Safety bar leads. From zone 4 on it is that of a head start, in the
        /// middle of the road: he sees the first danger from as far away as the zone allows. A shutter comes before it, see
        /// <see cref="BeforeShutterM"/>.
        /// </summary>
        /// <param name="zone">Zone 1 to 9.</param>
        /// <returns>Metres into the zone.</returns>
        public static float ReturnM(int zone)
        {
            return zone > LastWideStart ? HeadStartM : FreeReturnM;
        }

        /// <summary>Puts Tavi into the hall with control, at the start of the game, after a bank or after Give up run.</summary>
        public void OpenHall()
        {
            ResetRun();
            _phase = RunPhase.Hall;
        }

        /// <summary>Shows the title screen: no run is open, and Tavi waits in the hall behind it.</summary>
        public void OpenHome()
        {
            ResetRun();
            _phase = RunPhase.Home;
        }

        /// <summary>
        /// Begins a run with a head start. Tavi stands behind the Go gate already, so the Bank key of that plaza is out of his reach, and
        /// its prize is not his in this run. Take the fee first.
        /// </summary>
        /// <param name="zone">Zone 2 to the last one of this build.</param>
        /// <returns>World point at which Tavi begins, facing the zone.</returns>
        public V3 StartAt(int zone)
        {
            if (zone < 2 || zone > _course.LastZone)
            {
                throw new ArgumentOutOfRangeException(nameof(zone), zone, "a head start begins at zone 2 to " + _course.LastZone);
            }

            ResetRun();
            _skipped = zone - 1;
            ClearedZone = _skipped;
            AreaId area = Road.Zone(zone);
            GoData go = _course.Data(Road.Behind(_skipped)).go;
            BackStopZ = (BeginsBefore(zone) ? _course.ToWorld(Road.Behind(_skipped), go.lineM, 0f) : _course.ToWorld(area, 0f, 0f)).Z;
            _phase = RunPhase.Zone;
            return BeginsBefore(zone) ? InTheGate(zone) : _course.ToWorld(area, HeadStartM, go.u);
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
                _deckAt = tavi.Feet;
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
                case RunPhase.KnockOut when Returns:
                case RunPhase.Arrival when Returns:
                    // The free return costs its time, or it would help to a better one.
                    _zoneTime += dt;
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
                if (Returns)
                {
                    DriveBack(tavi, dt);
                }
                else if ((TimelineEvents & TimelineEvents.PanelDue) != 0)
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
                    Events |= Returns ? RunEvents.None : RunEvents.InHall;
                    _phase = Returns ? RunPhase.Zone : RunPhase.Hall;
                    Returns = false;
                }
            }
        }

        // The free return: the arrival begins where else the panel would open. Until its cut he still lies in the old picture.
        private void DriveBack(RunnerMotion tavi, float dt)
        {
            if ((TimelineEvents & TimelineEvents.PanelDue) != 0)
            {
                _phase = RunPhase.Arrival;
                V3 back = _battery.Runs ? AtBeacon() : BeginsBefore(NextZone) ? InTheGate(NextZone) : _course.ToWorld(Road.Zone(NextZone), ReturnM(NextZone), 0f);
                _arrival.Begin(back, 0f, StillReturn, true);
                return;
            }

            TimelineEvents |= _arrival.Drive(tavi, dt);
            if ((TimelineEvents & TimelineEvents.Cut) != 0)
            {
                _knockOut.Cancel();
                Cause = HitCause.None;
                Events |= RunEvents.FreeReturn;
            }
        }

        // Whether he must not stand where a head start begins in other zones: a shutter is there, or a road that would fall away under him.
        private bool BeginsBefore(int zone)
        {
            AreaData data = _course.Data(Road.Zone(zone));
            return data != null && ((data.press != null && data.press.shutter) || (data.fade?.sections != null && data.fade.sections.Length > 0 && data.fade.sections[0].from <= HeadStartM));
        }

        // In the middle of the gate, so that the snow of his arrival lies between its posts.
        private V3 InTheGate(int zone)
        {
            AreaId plaza = Road.Behind(zone - 1);
            return _course.ToWorld(plaza, _course.LengthOf(plaza) - BeforeShutterM, _course.Data(plaza).go.u);
        }

        // On the middle of the road, a run-up before the pillars: he leaves them at full speed, as he did the first time.
        private V3 AtBeacon()
        {
            AreaId zone = Road.Zone(NextZone);
            return _course.ToWorld(zone, _battery.BackM, _course.CentreU(zone, _battery.BackM));
        }

        // Metres to the wall on the side to which a danger throws him.
        private float WayToWall(in RunnerState tavi)
        {
            _course.TryWidth(tavi.Area, tavi.M, out float middle, out float half);
            float beside = (tavi.U - middle) * (DangerPoint.X >= tavi.Feet.X ? 1f : -1f);
            return Math.Max(LeastThrow, half - CourseMap.RunnerRadius - beside);
        }

        private void ResetRun()
        {
            ClearedZone = 0;
            _skipped = 0;
            Payout = 0;
            Cause = HitCause.None;
            WasBanked = false;
            AtFence = false;
            Finished = false;
            _battery.Clear();
            _sincePrize = 0.0;
            Dwell01 = 0f;
            _dwell = 0.0;
            _zoneTime = 0.0;
            Array.Clear(_zoneTimes, 0, _zoneTimes.Length);
            _return.Cancel();
            _knockOut.Cancel();
            _arrival.Cancel();
            _returned = false;
            Returns = false;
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
            AreaId zone = Road.Zone(NextZone);
            if (tavi.Area == Road.Behind(NextZone - 1) && tavi.Mode != RunnerMode.Fallen)
            {
                // Behind the Go gate, still on the last 2 m of the plaza. Where a free return leads there the time of the zone goes on, or the
                // way back would help to a better one.
                _zoneTime += _zoneTime > 0.0 && BeginsBefore(NextZone) ? dt : 0.0;
                return;
            }

            if (_zoneTime <= 0.0 && NextZone > 1)
            {
                Events |= RunEvents.ZoneEntered;
                _battery.Fill(_course.Data(zone), Safety == 1);
            }

            _zoneTime += dt;
            if (tavi.Area == Road.Behind(NextZone) && !Road.IsPlaza(tavi.Area))
            {
                Finish();
                return;
            }

            Events |= tavi.Area == zone && _battery.Pass(tavi.M) ? RunEvents.BeaconLit : RunEvents.None;
            if (hit == HitCause.None && zone != AreaId.Zone1 && KnockOutTimeline.HasFallen(tavi, _deckAt.Y))
            {
                // Only clouds are below. The camera keeps the place in view where he left the deck.
                hit = HitCause.Fall;
                DangerPoint = _deckAt;
            }

            if (hit != HitCause.None)
            {
                Cause = hit;
                Events |= RunEvents.KnockedOut;
                if (_battery.Runs)
                {
                    // The bar of the help option is the last one: it counts as used once nothing else is left.
                    Events |= RunEvents.BarLost;
                    Returns = _battery.Lose();
                    _returned |= _battery.OnSpare;
                }
                else
                {
                    Returns = Safety == 1;
                    _returned |= Returns;
                }

                if (!Returns)
                {
                    End(0, false);
                }

                // A quick one can be hit again before the snow of his return is shaken off.
                _arrival.Cancel();
                _phase = RunPhase.KnockOut;
                if (hit == HitCause.Fall)
                {
                    _knockOut.BeginFall(tavi);
                }
                else if (hit == HitCause.Swing)
                {
                    // Away from the danger to the side, as from every other one; and there is no wall.
                    _knockOut.BeginSwept(tavi, _course.BesideRoad(tavi.Area, tavi.M, DangerPoint.X >= tavi.Feet.X ? 1f : -1f));
                }
                else
                {
                    _knockOut.Begin(tavi, DangerPoint, hit == HitCause.Press ? WayToWall(tavi) : hit == HitCause.Roller ? BeltClock.ThrowsBack(_course.Data(zone).belts, tavi.M) : 0f);
                }

                return;
            }

            if (tavi.Mode == RunnerMode.Fallen)
            {
                if (zone == AreaId.Zone1)
                {
                    TickFall(tavi);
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

            if (tavi.Area == Road.Behind(NextZone))
            {
                _zoneTimes[NextZone - 1] = (float)_zoneTime;
                ClearedZone = NextZone;
                Events |= RunEvents.ArchCrossed;
                _phase = RunPhase.Plaza;
                _dwell = 0.0;
                Dwell01 = 0f;
            }
        }

        // The end of the road: no pad and no gate, the prize is his at once.
        private void Finish()
        {
            _zoneTimes[NextZone - 1] = (float)_zoneTime;
            ClearedZone = NextZone;
            Finished = true;
            Events |= RunEvents.ArchCrossed | RunEvents.Finished | (FinishedBefore ? RunEvents.None : RunEvents.FirstFinish);
            End(Prize, true);
            _phase = RunPhase.Result;
        }

        // Zone 1 alone has powder under its islands and a key to come back to.
        private void TickFall(in RunnerState tavi)
        {
            if (ReturnTimeline.InPowder(tavi, 0f, _course.Data(AreaId.Zone1).basinDepth))
            {
                Events |= RunEvents.Fell;
                _phase = RunPhase.PowderReturn;
                _return.Begin(tavi.Feet, _course.ReturnPoint(tavi.Deck, _deckM), 0f);
            }
        }

        private void TickPlaza(in RunnerState tavi, float dt)
        {
            AreaData plaza = _course.Data(Road.Behind(ClearedZone));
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
    }
}
