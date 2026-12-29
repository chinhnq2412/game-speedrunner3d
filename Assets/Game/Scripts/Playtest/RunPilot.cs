using System;
using System.Collections.Generic;
using GameFactory.GameKit.Domain;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;

namespace SpeedRunner.Playtest
{
    /// <summary>What the automatic player does in the yard.</summary>
    public enum YardPlan
    {
        /// <summary>Runs straight ahead on the centre line, whatever Klonk does.</summary>
        Straight,

        /// <summary>Stops in the boxes B, C and D until the ring has locked on it, then runs out through the mouth of the fence.</summary>
        StopAndPass
    }

    /// <summary>
    /// Steers Tavi for the automatic play: it looks at the same course and the same danger as the player and answers with a stick
    /// and a button. It never moves the runner itself (UNITY_PLAN.md section 9.3). Plain numbers, no engine calls, no allocation.
    /// </summary>
    public sealed class RunPilot
    {
        /// <summary>Metres past the white line of a box at which it waits for the ring: m 40 in box B, the place that the plan names.</summary>
        public const float StopPastLine = 8f;

        private const float LookAhead = 4f;

        // On a winding road: seconds ahead of the point that it runs to.
        private const float LooksAhead = 0.15f;
        private const float SteepestTurn = 1.1f;
        private const float TakeOffBefore = 0.5f;
        private const float HoldJump = 0.3f;
        private const float Arrived = 0.15f;
        private const float SlowForFall = 5f;
        private const float SlowShare = 0.6f;
        private const float RestM = 6f;
        private const int NoDeck = -1;

        // m of the last zone up to which it goes to the middle of the road, from whichever lane it came up the hill.
        private const float Middle = 100f;

        private readonly CourseMap _course;
        private readonly IslandData[] _islands;
        private readonly AreaData _plaza;
        private readonly BoxData[] _boxes;

        // By the number of their zone; null where there is none.
        private readonly HillPilot[] _hills = new HillPilot[Road.ZoneCount + 1];
        private readonly WindPilot[] _winds = new WindPilot[Road.ZoneCount + 1];
        private readonly PressPilot[] _presses = new PressPilot[Road.ZoneCount + 1];
        private readonly BeltPilot[] _belts = new BeltPilot[Road.ZoneCount + 1];
        private readonly SwingPilot[] _swings = new SwingPilot[Road.ZoneCount + 1];
        private readonly ChasePilot[] _chases = new ChasePilot[Road.ZoneCount + 1];
        private readonly Func<int> _level;
        private float _held;

        // One bit for each box in which the ring has locked on Tavi.
        private int _ringSeen;
        private bool _fell;

        // The plaza that it rests on, and the seconds that are left of it.
        private AreaId _restsAt;
        private float _rest;

        /// <summary>Creates the pilot.</summary>
        /// <param name="course">The course of the game.</param>
        /// <param name="clocks">The clocks of the dangers; without them the pilot runs straight on from zone 3 on, whatever comes.</param>
        /// <param name="level">Gives Tavi's level; the way past those dangers depends on his speed.</param>
        /// <exception cref="ArgumentNullException">The course is missing, or the level for the clocks.</exception>
        public RunPilot(CourseMap course, IReadOnlyList<DangerClock> clocks = null, Func<int> level = null)
        {
            _course = course ?? throw new ArgumentNullException(nameof(course));
            _level = level ?? (clocks == null ? level : throw new ArgumentNullException(nameof(level)));
            for (int i = 0; clocks != null && i < clocks.Count; i++)
            {
                int zone = clocks[i].Zone;
                _hills[zone] = clocks[i] is TyreClock tyres ? new HillPilot(course, tyres) : _hills[zone];
                _winds[zone] = clocks[i] is WindClock wind ? new WindPilot(course, wind) : _winds[zone];
                _presses[zone] = clocks[i] is PressClock press ? new PressPilot(course.Data(Road.Zone(zone)).press, press) : _presses[zone];
                _belts[zone] = clocks[i] is BeltClock belts ? new BeltPilot(course, belts) : _belts[zone];
                _swings[zone] = clocks[i] is SwingClock swing ? new SwingPilot(course.Data(Road.Zone(zone)).swing, swing) { GroundEnds = GroundEnds(course.Data(Road.Zone(zone))) } : _swings[zone];
                _chases[zone] = clocks[i] is ChaseClock chase ? new ChasePilot(course, chase) : _chases[zone];
            }

            _islands = course.Data(AreaId.Zone1).islands;
            _plaza = course.Data(AreaId.Plaza1);
            _boxes = course.Data(AreaId.Zone2).boxes;
        }

        /// <summary>Number of the gap, from 1, at which it forgets to jump once in this run; 0 never.</summary>
        public int FallAtGap { get; set; }

        /// <summary>Whether it takes the prize instead of the Go gate, from the plaza <see cref="BanksFrom"/> on. Before a shut gate it always does.</summary>
        public bool Banks { get; set; }

        /// <summary>The first plaza at which it takes the prize when it <see cref="Banks"/>.</summary>
        public AreaId BanksFrom { get; set; } = AreaId.Plaza1;

        /// <summary>
        /// Seconds for which it stands on a plaza before it goes on, like a person who reads what the key and the gate offer; 0 runs
        /// straight through. The crew stops there too, so whoever never stops has most of them behind him in the next zone.
        /// </summary>
        public float RestOnPlaza { get; set; }

        /// <summary>What it does in the yard.</summary>
        public YardPlan Yard { get; set; }

        /// <summary>A place in the hall to walk to instead of the gate, for example a stand; null for the gate.</summary>
        public V3? Goal { get; set; }

        /// <summary>Forgets the last run. Call it when a run starts.</summary>
        public void Begin()
        {
            _held = 0f;
            _ringSeen = 0;
            _fell = false;
            _restsAt = AreaId.Hall;
            _rest = 0f;
            for (int zone = 0; zone < _hills.Length; zone++)
            {
                _hills[zone]?.Begin();
                _winds[zone]?.Begin();
                _presses[zone]?.Begin();
                _swings[zone]?.Begin();
                _chases[zone]?.Begin();
            }
        }

        /// <summary>Gives the input of the next fixed step.</summary>
        /// <param name="tavi">Tavi after the last step.</param>
        /// <param name="danger">The danger as everybody sees it.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        /// <returns>Stick in world axes, and the button.</returns>
        public RunnerInput Next(in RunnerState tavi, in DangerView danger, float dt)
        {
            _held -= dt;
            if (tavi.Mode != RunnerMode.Run && tavi.Mode != RunnerMode.Air)
            {
                return default;
            }

            switch (tavi.Area)
            {
                case AreaId.Hall:
                    return Goal.HasValue ? To(tavi, Goal.Value) : Along(tavi, 0f);
                case AreaId.Zone1:
                    return OnIslands(tavi, dt);
                case AreaId.Zone2:
                    return InYard(tavi, danger);
                case AreaId.Zone3:
                    return _hills[3] != null ? _hills[3].Next(tavi, SpeedLadder.TopSpeed(_level())) : Along(tavi, 0f);
                case AreaId.Zone4:
                    return _winds[4] != null ? _winds[4].Next(tavi, SpeedLadder.TopSpeed(_level())) : Along(tavi, 0f);
                case AreaId.Zone5:
                    return _presses[5] != null ? _presses[5].Next(tavi, SpeedLadder.TopSpeed(_level())) : Along(tavi, 0f);
                case AreaId.Zone6:
                    return _belts[6] != null ? _belts[6].Next(tavi, SpeedLadder.TopSpeed(_level())) : Along(tavi, 0f);
                case AreaId.Zone7:
                    return AlongTheLine(tavi);
                case AreaId.Zone8:
                    return _swings[8] != null ? _swings[8].Next(tavi, SpeedLadder.TopSpeed(_level())) : Along(tavi, 0f);
                case AreaId.Zone9:
                    return OnSparkway(tavi);
                case AreaId.Crown:
                    return default;
                default:
                    return OnPlaza(tavi, dt);
            }
        }

        /// <summary>Turns a direction in the world into the stick that gives it, the reverse of <see cref="RunIntent.FromStick"/>.</summary>
        /// <param name="moveX">Wanted X, -1 to 1.</param>
        /// <param name="moveZ">Wanted Z, -1 to 1.</param>
        /// <param name="cameraYaw">Yaw of the camera in degrees.</param>
        /// <param name="stickX">Stick to the right.</param>
        /// <param name="stickY">Stick away from the player.</param>
        public static void ToStick(float moveX, float moveZ, float cameraYaw, out float stickX, out float stickY)
        {
            stickX = 0f;
            stickY = 0f;
            float length = (float)Math.Sqrt(moveX * moveX + moveZ * moveZ);
            if (length < 1e-3f)
            {
                return;
            }

            // Below the slowest share there is no stick for it; the smallest one stands in.
            float push = Math.Max(0.02f, Math.Min(1f, (length - RunIntent.SlowestShare) / (1f - RunIntent.SlowestShare)));
            CameraMath.WorldToStick(moveX / length * push, moveZ / length * push, cameraYaw, out stickX, out stickY);
        }

        // The beats of the last zone one after the other: each by the pilot who knows its danger from the zone before.
        // Where the deck begins that falls under the bolsters; infinity where they hang over solid ground.
        private static float GroundEnds(AreaData zone)
        {
            return zone.fade != null && zone.fade.sections != null && zone.fade.sections.Length > 0 ? zone.fade.sections[0].from : float.PositiveInfinity;
        }

        private RunnerInput OnSparkway(in RunnerState tavi)
        {
            const int Here = Road.ZoneCount;
            AreaData zone = _course.Data(tavi.Area);
            if (_hills[Here] == null || _winds[Here] == null || _presses[Here] == null || _belts[Here] == null || _chases[Here] == null)
            {
                return AlongTheLine(tavi);
            }

            float top = SpeedLadder.TopSpeed(_level());
            if (tavi.M < zone.ramp.to)
            {
                bool climbs = tavi.M >= zone.ramp.from;
                return _winds[Here].Lean(_hills[Here].Next(tavi, top), tavi, climbs ? top * zone.ramp.speedShare : top);
            }

            float presses = PressClock.StartOf(zone.press, zone.press.count - 1) + zone.press.length;
            float bolsters = _swings[Here] == null ? 0f : zone.swing.groups[zone.swing.groups.Length - 1].to;
            BeltBlockData belts = zone.belts.blocks[zone.belts.blocks.Length - 1];
            return tavi.M < Middle ? Along(tavi, 0f)
                : tavi.M < presses ? _presses[Here].Next(tavi, top)
                : tavi.M < belts.m + belts.length ? _belts[Here].Next(tavi, top)
                : tavi.M < bolsters ? _swings[Here].Next(tavi, top)
                : _chases[Here].Next(tavi, top);
        }

        private RunnerInput OnPlaza(in RunnerState tavi, float dt)
        {
            if ((Banks && tavi.Area >= BanksFrom) || _course.IsShut(tavi.Area))
            {
                return To(tavi, _course.ToWorld(tavi.Area, _plaza.bank.m, _plaza.bank.u));
            }

            if (_restsAt != tavi.Area)
            {
                _restsAt = tavi.Area;
                _rest = RestOnPlaza;
            }

            if (_rest > 0f && tavi.M > RestM)
            {
                _rest -= dt;
                return default;
            }

            return Along(tavi, _plaza.go.u);
        }

        private RunnerInput OnIslands(in RunnerState tavi, float dt)
        {
            RunnerInput input = Along(tavi, 0f);
            if (!tavi.Grounded)
            {
                // Only behind the lip is the jump forgotten: while a foot is on the deck, the next step would still jump.
                _fell |= FallAtGap > 0 && FallAtGap <= _islands.Length && tavi.M > _islands[FallAtGap - 1].m[1];
                input.JumpHeld = _held > 0f;
                return input;
            }

            int deck = tavi.Deck;
            if (deck == NoDeck || deck >= _islands.Length - 1)
            {
                return input;
            }

            float toLip = _islands[deck].m[1] - tavi.M;
            if (!_fell && FallAtGap == deck + 1)
            {
                // Slower towards the lip, or a fast runner would fly over the gap.
                if (toLip < SlowForFall)
                {
                    input.MoveX *= SlowShare;
                    input.MoveZ *= SlowShare;
                }

                return input;
            }

            float speed = (float)Math.Sqrt(tavi.Velocity.X * tavi.Velocity.X + tavi.Velocity.Z * tavi.Velocity.Z);
            if (toLip < TakeOffBefore + speed * dt)
            {
                input.JumpPressed = true;
                input.JumpHeld = true;
                _held = HoldJump;
            }

            return input;
        }

        private RunnerInput InYard(in RunnerState tavi, in DangerView danger)
        {
            int number = 0;
            while (number < _boxes.Length && tavi.M >= _boxes[number].fence)
            {
                number++;
            }

            // In box A Klonk only shows on his practice mark what he does, and behind the last fence nothing waits.
            if (Yard == YardPlan.Straight || number == 0 || number == _boxes.Length)
            {
                return Along(tavi, 0f);
            }

            BoxData box = _boxes[number];
            float mouth = 0.5f * (box.mouth[0] + box.mouth[1]);
            if (tavi.M > box.line && AimedAt(tavi, danger))
            {
                _ringSeen |= 1 << number;
            }

            if ((_ringSeen & (1 << number)) != 0)
            {
                return Along(tavi, mouth);
            }

            float stop = box.line + StopPastLine;
            // Straight on from the mouth it came through. The middles of two mouths in a row lie 4 to 8 m apart, so the way out leads aside from the ring.
            BoxData before = _boxes[number - 1];
            return tavi.M < stop - Arrived ? To(tavi, _course.ToWorld(AreaId.Zone2, stop, 0.5f * (before.mouth[0] + before.mouth[1]))) : default;
        }

        // Klonk's spring from fence to fence has a locked ring too, on his next spot; the aimed one lies on Tavi.
        private static bool AimedAt(in RunnerState tavi, in DangerView danger)
        {
            if (!danger.RingLocked || danger.Marks == null)
            {
                return false;
            }

            for (int i = 0; i < danger.Marks.Count; i++)
            {
                float m = danger.Marks[i].M - tavi.M;
                float u = danger.Marks[i].U - tavi.U;
                if (danger.Marks[i].Area == tavi.Area && m * m + u * u < danger.Marks[i].Radius * danger.Marks[i].Radius)
                {
                    return true;
                }
            }

            return false;
        }

        // On along the road, on a line across it.
        private static RunnerInput Along(in RunnerState tavi, float u)
        {
            float side = Math.Max(-LookAhead * SteepestTurn, Math.Min(LookAhead * SteepestTurn, 1.5f * (-u - tavi.Feet.X)));
            float length = (float)Math.Sqrt(side * side + LookAhead * LookAhead);
            return new RunnerInput { MoveX = side / length, MoveZ = LookAhead / length };
        }

        // Along the middle of a road that winds: to the point of it that he reaches a moment later.
        private RunnerInput AlongTheLine(in RunnerState tavi)
        {
            float ahead = tavi.M + 0.5f + (LooksAhead * Math.Max(0f, tavi.Velocity.Z));
            V3 goal = _course.ToWorld(tavi.Area, ahead, _course.CentreU(tavi.Area, ahead));
            float x = goal.X - tavi.Feet.X, z = goal.Z - tavi.Feet.Z;
            float length = (float)Math.Sqrt((x * x) + (z * z));
            return new RunnerInput { MoveX = x / length, MoveZ = z / length };
        }

        // To a point, slower over the last metre, and it stays there.
        private static RunnerInput To(in RunnerState tavi, V3 goal)
        {
            float x = goal.X - tavi.Feet.X;
            float z = goal.Z - tavi.Feet.Z;
            float length = (float)Math.Sqrt(x * x + z * z);
            if (length < Arrived)
            {
                return default;
            }

            float share = Math.Min(1f, length);
            return new RunnerInput { MoveX = x / length * share, MoveZ = z / length * share };
        }
    }
}
