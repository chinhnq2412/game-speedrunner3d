using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Playtest;
using SpeedRunner.Tests.Shared;

namespace SpeedRunner.Tests.Domain
{
    /// <summary>
    /// The last zone, without the crew if a test does not ask for it: Tavi, the dangers of all nine zones, the rules and the saved game in the order of a fixed step of the
    /// game, with the clocks that stand while a hit is held. It begins at a head start before the zone, as the button of the map does it.
    /// </summary>
    internal sealed class GrandTrial
    {
        /// <summary>Length of a fixed step in seconds.</summary>
        public const float Step = 1f / 60f;

        /// <summary>The zone with everything in it.</summary>
        public const int Zone = Road.ZoneCount;

        private readonly List<DangerClock> _dangers = new List<DangerClock>();
        private DangerView _danger;

        /// <summary>Begins a run at the start of a zone.</summary>
        /// <param name="level">Tavi's level.</param>
        /// <param name="calm">With Calm dangers.</param>
        /// <param name="safety">With the Safety bar.</param>
        /// <param name="still">With Less motion.</param>
        /// <param name="zone">Zone of the head start; with 1 he begins in the hall and runs out through its gate.</param>
        /// <param name="course">The course, whose decks fall with this game; null for one of its own.</param>
        /// <param name="crew">With the crew.</param>
        /// <param name="run">Number of the run, by which the crew draws its cards.</param>
        /// <param name="people">The crew setting: 2 for everybody, 1 for a few.</param>
        public GrandTrial(int level, bool calm = false, bool safety = false, bool still = false, int zone = Zone, CourseMap course = null, bool crew = false, int run = 0, int people = 2)
        {
            Course = course ?? Open();
            Progress = new ProgressData { level = level, calmDangers = calm, safetyBar = safety, lessMotion = still, medals = zone > 1 ? GearTable.HeadStartFee(zone) : 0, runNumber = run, crew = people };
            for (int i = 0; i < zone - 1; i++)
            {
                Progress.zones[i].cleared = true;
            }

            Tavi = new RunnerMotion(RunnerMotion.MakeNumbers(), Course, () => Progress.level) { Bodies = _dangers };
            _dangers.Add(new KlonkClock(Course.Data(AreaId.Zone2), Course));
            for (int i = 3; i <= Zone; i++)
            {
                _dangers.AddRange(DangerClocks.OfZone(Course, i));
            }

            Rules = new RunRules(Course);
            Crew = crew ? new CrewDirector(AreaReader.ReadFile<CrewData>("Crew/crew.json"), Course, () => Progress, _dangers) : null;
            Pilot = new RunPilot(Course, _dangers, () => Progress.level);
            if (zone > 1)
            {
                StartAt(zone);
            }
            else
            {
                OpenHall("S" + (run % 3));
            }
        }

        /// <summary>Gets the saved game.</summary>
        public ProgressData Progress { get; }

        /// <summary>Gets the course.</summary>
        public CourseMap Course { get; }

        /// <summary>Gets Tavi.</summary>
        public RunnerMotion Tavi { get; }

        /// <summary>Gets the rules.</summary>
        public RunRules Rules { get; }

        /// <summary>Gets the crew; null without it.</summary>
        public CrewDirector Crew { get; }

        /// <summary>Gets the automatic player.</summary>
        public RunPilot Pilot { get; }

        /// <summary>Gets the clocks of all zones.</summary>
        public IReadOnlyList<DangerClock> Dangers => _dangers;

        /// <summary>Gets the dangers as everybody sees them.</summary>
        public DangerView Danger => _danger;

        /// <summary>Gets the data of the last zone.</summary>
        public AreaData Data => Course.Data(Road.Zone(Zone));

        /// <summary>Gets the chase.</summary>
        public ChaseClock Chase => Clock<ChaseClock>();

        /// <summary>Gets the steps since the start.</summary>
        public int Ticks { get; private set; }

        /// <summary>Gets how often the panel was due.</summary>
        public int Panels { get; private set; }

        /// <summary>Gets the medals that the run has paid, each time.</summary>
        public List<int> Paid { get; } = new List<int>();

        /// <summary>Gets what hit him, and where in the zone.</summary>
        public List<(HitCause Cause, float M)> Hits { get; } = new List<(HitCause Cause, float M)>();

        /// <summary>Makes the road with every gate open.</summary>
        /// <param name="change">Changes the data of the last zone first; null for the data as they are.</param>
        /// <returns>A course of its own.</returns>
        public static CourseMap Open(Action<AreaData> change = null)
        {
            List<AreaData> areas = AreaReader.AllAreas();
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            change?.Invoke(areas.Find(area => area.id == "zone" + Zone));
            return new CourseMap(areas);
        }

        /// <summary>Gives the clock of a kind in a zone.</summary>
        /// <typeparam name="T">The kind.</typeparam>
        /// <param name="zone">Its zone.</param>
        /// <returns>The clock.</returns>
        public T Clock<T>(int zone = Zone)
            where T : DangerClock
        {
            return _dangers.OfType<T>().Single(clock => clock.Zone == zone);
        }

        // As the bootstrap does. The run begins as he goes through the gate.
        private void OpenHall(string spawn)
        {
            SpotData spot = Array.Find(Course.Data(AreaId.Hall).spawns, item => item.id == spawn);
            Tavi.Place(new V3(spot.at[0], 0f, spot.at[1]), 0f);
            Tavi.BackStopZ = float.NegativeInfinity;
            Pilot.Begin();
            foreach (DangerClock danger in _dangers)
            {
                danger.Calm = Progress.calmDangers;
                danger.Restart();
            }

            Rules.OpenHall();
            Crew?.OpenHall(spawn, Progress.runNumber + 1);
        }

        /// <summary>Begins a run with a head start.</summary>
        /// <param name="zone">Its zone.</param>
        public void StartAt(int zone)
        {
            Assert.That(ProgressRules.MayStartAt(Progress, zone) && ProgressRules.StartRun(Progress, GearTable.HeadStartFee(zone)), Is.True, "a head start");
            Tavi.Place(Rules.StartAt(zone), 0f);
            Tavi.BackStopZ = Rules.BackStopZ;
            Pilot.Begin();
            foreach (DangerClock danger in _dangers)
            {
                danger.Calm = Progress.calmDangers;
                danger.Restart();
            }

            Crew?.BeginRunAt(zone, Progress.runNumber, Tavi.State);
        }

        /// <summary>Puts him at a place of the last zone. What he has passed on the way counts with the next step.</summary>
        /// <param name="m">Along the zone.</param>
        /// <param name="u">Across it, from the middle of the road.</param>
        public void Put(float m, float u = 0f)
        {
            AreaId area = Road.Zone(Zone);
            Tavi.Place(Course.ToWorld(area, m, Course.CentreU(area, m) + u), 0f);
        }

        /// <summary>Runs one step with the automatic player.</summary>
        public void Play()
        {
            Tick(Pilot.Next(Tavi.State, _danger, Step));
        }

        /// <summary>Runs one step.</summary>
        /// <param name="input">Stick and button in the world.</param>
        public void Tick(in RunnerInput input)
        {
            Ticks++;
            bool holding = Rules.KnockOut.Holding;
            foreach (DangerClock danger in _dangers)
            {
                if (!holding)
                {
                    danger.Tick(Tavi.State, Step);
                }
            }

            Fill();
            if (Rules.Phase == RunPhase.Hall || Rules.Phase == RunPhase.Zone || Rules.Phase == RunPhase.Plaza || Rules.Phase == RunPhase.Result)
            {
                Tavi.Tick(Rules.Phase == RunPhase.Result ? default : input, Step);
            }

            if (Crew != null && !holding)
            {
                Crew.TaviReturns = Rules.Returns;
                Crew.Tick(Tavi.State, _danger, Step);
            }

            RunnerState judged = Tavi.State;
            HitCause hit = HitCause.None;
            foreach (DangerClock danger in _dangers)
            {
                if (hit == HitCause.None && danger.Hits(judged))
                {
                    hit = danger.Cause;
                    Rules.DangerPoint = danger.CauseOf(judged);
                }
            }

            Rules.SafetyBar = Progress.safetyBar;
            Rules.StillReturn = Progress.lessMotion || Progress.calmCamera;
            Rules.FinishedBefore = Progress.zones[Zone - 1].cleared;
            Rules.Tick(judged, hit, Step);
            Rules.Drive(Tavi, Step);
            Answer(judged);
        }

        /// <summary>Runs with the automatic player.</summary>
        /// <param name="done">Tells after a step whether it is enough.</param>
        /// <param name="longest">Most seconds.</param>
        /// <returns>The steps.</returns>
        public int PlayUntil(Func<bool> done, float longest = 60f)
        {
            for (int i = 1; i <= longest / Step; i++)
            {
                Play();
                if (done())
                {
                    return i;
                }
            }

            Assert.Fail("not in " + longest + " s; he is at " + Tavi.State.Area + " " + Tavi.State.M);
            return 0;
        }

        /// <summary>
        /// Lets him make the mistake of a beat: he stands before the first tyre, under the first press, runs into the roller, stands on the
        /// deck that falls, or waits a little before Klonk.
        /// </summary>
        /// <param name="beacon">Index of the beacon before the beat, 0 to 4.</param>
        /// <returns>What hit him, in this step.</returns>
        public HitCause Fail(int beacon)
        {
            int hits = Hits.Count;
            Put(Math.Max(new[] { 20f, 110f, 201f, 310f, 401f }[beacon], beacon == 4 ? Chase.BodyM + 2f : 0f));
            for (int i = 0; i < 60 * 15 && Hits.Count == hits; i++)
            {
                Tick(beacon == 2 ? Rig.Push() : default);
            }

            Assert.That(Hits, Has.Count.EqualTo(hits + 1), "beat " + (beacon + 1));
            return Hits[hits].Cause;
        }

        /// <summary>Lets the time run after a hit until he has control again.</summary>
        /// <returns>The steps, the one of the hit included.</returns>
        public int UntilControl()
        {
            int steps = 1;
            for (; steps < 60 * 5 && (Rules.Returns || Rules.Phase != RunPhase.Zone); steps++)
            {
                Tick(default);
            }

            Assert.That(Rules.Phase, Is.EqualTo(RunPhase.Zone), "he goes on");
            return steps;
        }

        private void Answer(in RunnerState judged)
        {
            RunEvents events = Rules.Events;
            if ((events & RunEvents.RunStarted) != 0)
            {
                ProgressRules.StartRun(Progress, 0);
                ProgressRules.EnterZone(Progress, 1);
                Crew?.BeginRun(Progress.runNumber);
            }
            else if ((events & RunEvents.ZoneEntered) != 0)
            {
                ProgressRules.EnterZone(Progress, Rules.NextZone);
                Crew?.EnterArea(judged.Area);
                foreach (DangerClock danger in _dangers)
                {
                    if (danger.Calm != Progress.calmDangers && danger.Zone >= Rules.NextZone)
                    {
                        danger.Calm = Progress.calmDangers;
                        danger.Restart();
                    }
                }
            }

            if ((events & RunEvents.KnockedOut) != 0)
            {
                Hits.Add((Rules.Cause, judged.M));
            }

            if ((events & (RunEvents.ArchCrossed | RunEvents.RunEnded)) == RunEvents.ArchCrossed)
            {
                ProgressRules.ClearZones(Progress, Rules.ClearedZone, Rules.ZoneTimes);
            }

            if ((events & RunEvents.RunEnded) != 0)
            {
                Paid.Add(Rules.Payout);
                ProgressRules.EndRun(Progress, Rules.Payout, Rules.ClearedZone, Rules.ZoneTimes);
                Crew?.EndRun(Rules.WasBanked);
            }

            Panels += (events & RunEvents.PanelDue) != 0 ? 1 : 0;
            if ((events & RunEvents.FreeReturn) != 0)
            {
                foreach (DangerClock danger in _dangers)
                {
                    if (danger.BeginsAnew && danger.Zone == Rules.NextZone)
                    {
                        danger.Restart();
                    }
                }

                Fill();
                Crew?.TaviIsBack(Tavi.State);
            }
        }

        private void Fill()
        {
            foreach (DangerClock danger in _dangers)
            {
                danger.Fill(ref _danger);
            }
        }
    }
}
