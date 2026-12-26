// Frozen contracts of Speed Runner. Source: docs/designs/speed-runner/UNITY_PLAN.md section 3.4.
// Only lane A edits this file. A lane that needs a change asks lane A.
//
// World axes: X right, Y up, Z along the road; metres, seconds, degrees.
// Area axes: m runs along the road, u across it with plus on the LEFT when running forward. X = -u and Z = originZ + m;
// the only code that converts is ICourse.ToWorld and ICourse.ToRoad. Hall coordinates (x, y) become world (x, 0, y).
//
// The field names of the *Data classes are the names in the JSON files. JsonUtility reads them, so they stay public fields in
// camelCase. A part that a file leaves out is null with one reader and may be an empty object with the other: ask for an id,
// a length or a count above 0, never for null.
namespace SpeedRunner.Contracts
{
    using System;
    using System.Collections.Generic;

    // ---------------------------------------------------------------- basic values

    /// <summary>A point or a vector in world axes, without the engine.</summary>
    public readonly struct V3
    {
        /// <summary>Right, in metres.</summary>
        public readonly float X;

        /// <summary>Up, in metres.</summary>
        public readonly float Y;

        /// <summary>Along the road, in metres.</summary>
        public readonly float Z;

        /// <summary>Creates a vector from its three world components.</summary>
        /// <param name="x">Right.</param>
        /// <param name="y">Up.</param>
        /// <param name="z">Along the road.</param>
        public V3(float x, float y, float z)
        {
            X = x;
            Y = y;
            Z = z;
        }
    }

    /// <summary>The areas in the order of the road. The three plazas share one data file.</summary>
    public enum AreaId
    {
        Hall,
        Zone1,
        Plaza1,
        Zone2,
        Plaza2,
        Zone3,
        Plaza3
    }

    /// <summary>What moves a runner now. Ring is the Spin Ring; Scripted is a return or an arrival.</summary>
    public enum RunnerMode
    {
        Run,
        Air,
        Ring,
        Fallen,
        KnockedOut,
        Scripted
    }

    /// <summary>The part of the game Tavi is in.</summary>
    public enum RunPhase
    {
        Loading,
        Hall,
        Zone,
        Plaza,
        PowderReturn,
        KnockOut,
        Result,
        Arrival,
        Paused
    }

    /// <summary>
    /// What knocked a runner out. Boot: its landing hits the whole ring, afterwards the stuck boot hits by touch.
    /// A mark that only warns never hits.
    /// </summary>
    public enum HitCause
    {
        None,
        Boot,
        Tyre
    }

    /// <summary>How much detail a runner gets: Tavi, one of the nearest co-players, or another co-player.</summary>
    public enum RunnerRank
    {
        Tavi,
        CrewNear,
        CrewFar
    }

    /// <summary>The look of a key. The order of priority is threat, guide, pressed, path light, idle.</summary>
    public enum KeyVisual : byte
    {
        Idle,
        PathLight,
        Guide,
        Threat
    }

    /// <summary>The bursts of snow that are not a plain step.</summary>
    public enum SnowBurst
    {
        TakeOff,
        Land,
        LandShort,
        Poof,
        PoofOut,
        Tumble,
        ArrivalDrop,
        ArrivalHop,
        Stomp,
        Bank
    }

    /// <summary>What a co-player's label may be. Both kinds say that the runner is an AI.</summary>
    public enum LabelKind
    {
        None,
        Chip,
        Plate
    }

    /// <summary>Why a co-player was put somewhere without running there.</summary>
    public enum PlacementReason
    {
        HallOpening,
        NextApron,
        GateEntry,
        LaterArrival,
        PowderReturn
    }

    // ---------------------------------------------------------------- level data, schema speedrunner.area/1

    /// <summary>A named place of the hall: a spawn, a bay, a stand, a prop, an alcove, or the radius of a blocker kind.</summary>
    [Serializable]
    public sealed class SpotData
    {
        /// <summary>Name of the place, and who owns it ("tavi" or "crew", bays only).</summary>
        public string id, owner;

        /// <summary>Hall coordinates (x, y), two numbers in metres.</summary>
        public float[] at;

        /// <summary>Radius in metres, 0 when it has none.</summary>
        public float radius;
    }

    /// <summary>The round deck of the hall and its straight neck to Gate 1.</summary>
    [Serializable]
    public sealed class DeckData
    {
        /// <summary>Centre in hall coordinates (x, y).</summary>
        public float[] centre;

        /// <summary>Radius, half width of the neck, and the y where the neck ends, in metres.</summary>
        public float radius, neckHalfWidth, neckToY;
    }

    /// <summary>Gate 1 of the hall.</summary>
    [Serializable]
    public sealed class GateData
    {
        /// <summary>Middle of the gate line in hall coordinates (x, y).</summary>
        public float[] at;

        /// <summary>Clear width, height of the header and width of a post, in metres.</summary>
        public float opening, header, post;
    }

    /// <summary>The straight key field in the middle of the hall.</summary>
    [Serializable]
    public sealed class FieldData
    {
        /// <summary>A key stays when all four corners of its cell lie within maxRadius of the deck centre; columns within lockedHalfWidth of the middle are never staggered.</summary>
        public float maxRadius, lockedHalfWidth;
    }

    /// <summary>One circle of keys: the loop and the rim have inner and outer, the alcove row has a radius.</summary>
    [Serializable]
    public sealed class RingRowData
    {
        /// <summary>Radii around the deck centre in metres.</summary>
        public float inner, outer, radius;

        /// <summary>Number of key places on the circle, or in each alcove.</summary>
        public int count;
    }

    /// <summary>The rule of the hall's keys.</summary>
    [Serializable]
    public sealed class HallKeyData
    {
        /// <summary>Depth of a row in metres.</summary>
        public float rowDepth;

        /// <summary>The straight field.</summary>
        public FieldData field;

        /// <summary>The y of the five runway arrows, all at x = 0.</summary>
        public float[] arrowsY;

        /// <summary>The training loop, the rim and the rows in front of the two alcoves.</summary>
        public RingRowData loop, rim, alcove;
    }

    /// <summary>One island of zone 1. All m are measured from the start of the zone.</summary>
    [Serializable]
    public sealed class IslandData
    {
        /// <summary>Number of the island from 1; the deck index of the runner state is one lower.</summary>
        public int id;

        /// <summary>First and last m; depth of the first and the last tall row; (m, u) of the return key; (m, u) of the return point for an earlier fall.</summary>
        public float[] m, tall, returnKey, earlyReturn;

        /// <summary>The u of the middle, and the width, in metres.</summary>
        public float u, width;

        /// <summary>One letter for each row (A, B or T); look of the landing row ("plain", "chevron"); look of the take-off row ("amber", "lip", "plain").</summary>
        public string rows, landing, takeoff;

        /// <summary>True when the return key shows the return hook.</summary>
        public bool hook;
    }

    /// <summary>The Bank key of a plaza.</summary>
    [Serializable]
    public sealed class BankData
    {
        /// <summary>Centre (m, u) and diameter in metres, dwell time in seconds, height of the light column in metres.</summary>
        public float m, u, diameter, dwell, column;
    }

    /// <summary>The Go gate and the Go bar of a plaza.</summary>
    [Serializable]
    public sealed class GoData
    {
        /// <summary>m of the gate line, u of its middle, clear width and height of the header.</summary>
        public float lineM, u, opening, header;

        /// <summary>First and last m, and smallest and largest u, of the bar key.</summary>
        public float[] barM, barU;

        /// <summary>First plaza, 1 to 3, whose Go gate is shut because this build has no zone behind it; 0 when every gate is open.</summary>
        public int shutFrom;
    }

    /// <summary>How many 2 m and 3 m key places the big keys of a plaza take.</summary>
    [Serializable]
    public sealed class LeaveOutData
    {
        /// <summary>Places under the Bank key and under the Go bar.</summary>
        public int bank, goBar;
    }

    /// <summary>One of Klonk's boxes in zone 2.</summary>
    [Serializable]
    public sealed class BoxData
    {
        /// <summary>"A" to "D".</summary>
        public string id;

        /// <summary>m of the line that starts the box, and m of its fence.</summary>
        public float line, fence;

        /// <summary>Keeper spot (m, u); smallest and largest u of the goal mouth.</summary>
        public float[] spot, mouth;
    }

    /// <summary>The fences of zone 2.</summary>
    [Serializable]
    public sealed class FenceData
    {
        /// <summary>Metres.</summary>
        public float height, thickness;
    }

    /// <summary>The numbers of Klonk's clock. Times in seconds, lengths in metres.</summary>
    [Serializable]
    public sealed class KlonkData
    {
        /// <summary>Moments of the demonstration, counted from its start: lock, landing, boot free.</summary>
        public float demoLock, demoLand, demoFree;

        /// <summary>Time he walks at the runner and his speed in m/s; during the last follow seconds of the walk the ring already follows the runner.</summary>
        public float walk, walkSpeed, follow;

        /// <summary>From the lock to the landing, time the boot is stuck, and time of a spring-back.</summary>
        public float lockTime, stuck, springBack;

        /// <summary>Radius of the ring, radius of the boot, largest |u| of a ring centre, height of Klonk.</summary>
        public float ring, bootRadius, clampU, height;

        /// <summary>Smallest distance to the arch at the end of the zone, of Klonk himself and of the CENTRE of a ring.</summary>
        public float keepFromArch, ringFromArch;
    }

    /// <summary>The slope of zone 3.</summary>
    [Serializable]
    public sealed class RampData
    {
        /// <summary>First and last m along the slope, angle, length on the map, height gained, and share of level speed uphill.</summary>
        public float from, to, degrees, run, rise, speedShare;
    }

    /// <summary>The lanes of zone 3, lane 1 on the left.</summary>
    [Serializable]
    public sealed class LaneData
    {
        /// <summary>Number of lanes.</summary>
        public int count;

        /// <summary>Width of a lane, width of the seam between two lanes, and u of the middle of lane 1.</summary>
        public float width, seam, firstU;
    }

    /// <summary>A shelter of zone 3.</summary>
    [Serializable]
    public sealed class ShelterData
    {
        /// <summary>m of its DOWNHILL end, and its length uphill from there: it covers m to m + length.</summary>
        public float m, length;

        /// <summary>Lane number from 1, lane 1 on the left.</summary>
        public int lane;
    }

    /// <summary>The tyres of zone 3.</summary>
    [Serializable]
    public sealed class TyreData
    {
        /// <summary>Metres, m/s and seconds: size, rolling speed, time and distance between two rows.</summary>
        public float diameter, width, speed, period, spacing;

        /// <summary>m where a row starts; time after the gate of the first new row; m of the gantry that lifts the two outer tyres of a row away, so that only the middle one of its lanes rolls on; length of the coral band downhill of a tyre.</summary>
        public float spawnM, firstSpawn, grabM, bandLength;

        /// <summary>m of the rows that are already rolling when Tavi passes the gate.</summary>
        public float[] startM;

        /// <summary>Lanes that carry a tyre, one text of digits for each row; after the last row it starts again.</summary>
        public string[] loop;
    }

    /// <summary>Where the crew stands when Tavi appears at one spawn of the hall.</summary>
    [Serializable]
    public sealed class OpeningData
    {
        /// <summary>"S0", "S1" or "S2".</summary>
        public string spawn;

        /// <summary>Places for the full crew, and for the setting "A few". Angles are degrees round the deck centre from +x towards the gate.</summary>
        public string[] places, few;
    }

    /// <summary>The fixed cast of the first visits to zone 1.</summary>
    [Serializable]
    public sealed class FirstVisitData
    {
        /// <summary>Number of visits it holds for, and the gap at which the waiter runs off the lip: gap 2 lies behind island 2.</summary>
        public int visits, fallGap;

        /// <summary>Names of the runner in front and of the one who waits.</summary>
        public string front, waiter;

        /// <summary>Everybody in the zone.</summary>
        public string[] cast;

        /// <summary>m where the front runner stands; it leaves when Tavi is frontLeavesAt metres before the gate; the waiter leaves when Tavi is waiterLeavesAt metres behind it.</summary>
        public float frontM, frontLeavesAt, waiterLeavesAt;

        /// <summary>(m, u) where the waiter stands.</summary>
        public float[] waiterAt;
    }

    /// <summary>Places of the crew. One shape for every area; fields an area does not use stay 0 or empty.</summary>
    [Serializable]
    public sealed class CrewPlaceData
    {
        /// <summary>All in metres. Hall: radius of the loop's running line, smallest distance between two on it, radius of the resting places. Zones: how far before a lip a runner stops, smallest distance to a ring's centre and to Klonk.</summary>
        public float loopRadius, loopSpacing, restRadius, lipPause, keepFromRing;

        /// <summary>Most co-players on the loop at once.</summary>
        public int loopMax;

        /// <summary>One opening for each spawn of the hall.</summary>
        public OpeningData[] openings;

        /// <summary>The fixed cast of the first visits.</summary>
        public FirstVisitData firstVisit;

        /// <summary>The two places on the start apron of the NEXT zone, m and u in the coordinates of that zone.</summary>
        public float[] apronM, apronU;

        /// <summary>Distance of the two crew lanes from the middle of the island, one number for each island.</summary>
        public float[] laneOffset;

        /// <summary>m where a co-player stops or slows to look ahead (before a lip, before a shelter), and m of the hidden places where a later co-player may come in.</summary>
        public float[] readM, entryM;

        /// <summary>Ranges (from, to). Plaza: waiting area in m and in u, and u beside the Go bar. Zone 2: distance to the side of Tavi, and distance past the white line of a box, while waiting for a ring to lock.</summary>
        public float[] waitM, waitU, goU, besideU, waitPastLine;
    }

    /// <summary>The sun and the sky of an area.</summary>
    [Serializable]
    public sealed class LightData
    {
        /// <summary>Height of the sun above the horizon, and where it stands from straight ahead, plus to the left. Degrees.</summary>
        public float height, turn;

        /// <summary>Colours as #RRGGBB: sun and fill (empty: taken from sr-palette.json), and the sky backdrop.</summary>
        public string sun, fill, sky;
    }

    /// <summary>One area file. One shape for hall, islands, plaza, yard and ramp; parts an area does not have stay empty.</summary>
    [Serializable]
    public sealed class AreaData
    {
        /// <summary>"speedrunner.area/1"; "hall", "zone1", "plaza", "zone2" or "zone3"; palette group; one letter for each row (plaza and zone 2).</summary>
        public string schema, id, palette, rows;

        /// <summary>Sparks of one step on this floor, as a factor.</summary>
        public int keyFactor;

        /// <summary>World Z of m = 0, length and width. The plaza leaves originZ at 0, because it is used three times.</summary>
        public float originZ, length, width;

        /// <summary>Depth of the powder basin under the islands, and seconds from a fall to control again.</summary>
        public float basinDepth, returnTime;

        /// <summary>Depth of the snow threshold under each arch, and m of the middle of the first row.</summary>
        public float threshold, firstRowM;

        /// <summary>Radius of a training bay of the hall, and m of the soft barrier of a plaza that lets nobody back into the zone.</summary>
        public float bayRadius, backBarrierM;

        /// <summary>m where this build closes the area with a fence; 0 means open to the end.</summary>
        public float closedAt;

        /// <summary>Hall: the deck.</summary>
        public DeckData deck;

        /// <summary>Hall: named places. A blocker holds the collision radius for every spot of that kind.</summary>
        public SpotData[] alcoves, spawns, bays, stands, props, blockers;

        /// <summary>Hall: Gate 1.</summary>
        public GateData gate;

        /// <summary>Hall: the rule of its keys.</summary>
        public HallKeyData keys;

        /// <summary>Zone 1: the islands in order.</summary>
        public IslandData[] islands;

        /// <summary>Plaza: the Bank key.</summary>
        public BankData bank;

        /// <summary>Plaza: the Go gate and the Go bar.</summary>
        public GoData go;

        /// <summary>Plaza: NUMBERS of the chevron rows counted from 1 (row n covers m 2n - 2 to 2n, so 6, 8, 10 are m 10 to 12, 14 to 16, 18 to 20), and smallest and largest u of these four keys. Zone 2: (m, u) of the practice mark.</summary>
        public float[] chevronRows, chevronU, practice;

        /// <summary>Plaza: places taken by the big keys.</summary>
        public LeaveOutData leaveOut;

        /// <summary>Zone 2: Klonk's boxes in order.</summary>
        public BoxData[] boxes;

        /// <summary>Zone 2: size of the fences.</summary>
        public FenceData fence;

        /// <summary>Zone 2: Klonk's clock.</summary>
        public KlonkData klonk;

        /// <summary>Zone 3: the slope.</summary>
        public RampData ramp;

        /// <summary>Zone 3: the lanes.</summary>
        public LaneData lanes;

        /// <summary>Zone 3: the shelters in order.</summary>
        public ShelterData[] shelters;

        /// <summary>Zone 3: the tyres.</summary>
        public TyreData tyres;

        /// <summary>Zone 3: m of the gantries over the road.</summary>
        public float[] gantriesM;

        /// <summary>Places of the crew.</summary>
        public CrewPlaceData crew;

        /// <summary>Sun and sky. A plaza has none and keeps the light of the zone before it.</summary>
        public LightData light;
    }

    /// <summary>The keys of one area as parallel arrays of length count, schema speedrunner.keys/1. See DevTools/formats.md.</summary>
    [Serializable]
    public sealed class KeyData
    {
        /// <summary>"speedrunner.keys/1", and the id of the area file.</summary>
        public string schema, area;

        /// <summary>Seed the letters were dealt with, and the number of keys.</summary>
        public int seed, count;

        /// <summary>Middle and half size of the cap in area coordinates, metres.</summary>
        public float[] m, u, halfM, halfU;

        /// <summary>Radius of the circle a bent cap follows (0: straight); turn of the legend in degrees, counter-clockwise from above.</summary>
        public float[] bend, turn;

        /// <summary>Idle irregularity: tilt along m and u in degrees, and height in metres.</summary>
        public float[] tiltM, tiltU, lift;

        /// <summary>Kind of cap (0 step, 1 wide, 2 tall, 3 bar, 4 Go bar, 5 Bank, 6 loop, 7 rim), and cell of the legend atlas (-1: none).</summary>
        public int[] kind, glyph;
    }

    // ---------------------------------------------------------------- movement

    /// <summary>All a stick and one button can say. Tavi and every co-player are moved by this and by nothing else.</summary>
    public struct RunnerInput
    {
        /// <summary>Wished direction in world axes; the length is 0 to 1.</summary>
        public float MoveX, MoveZ;

        /// <summary>Pressed in this fixed step, and still held.</summary>
        public bool JumpPressed, JumpHeld;
    }

    /// <summary>The ground under a point.</summary>
    public struct GroundHit
    {
        /// <summary>Height of the ground, share of level speed that is possible there, and height gained for each metre of +Z.</summary>
        public float Y, SpeedShare, Rise;

        /// <summary>Area the point belongs to.</summary>
        public AreaId Area;

        /// <summary>Index of the deck inside the area from 0 (islands of zone 1; 0 elsewhere).</summary>
        public int Deck;
    }

    /// <summary>Everything others may know of a runner after a fixed step.</summary>
    public struct RunnerState
    {
        /// <summary>Point under the capsule, and velocity in m/s, both in world axes.</summary>
        public V3 Feet, Velocity;

        /// <summary>Heading in degrees as Unity counts it (0 = +Z, clockwise from above), and the place in area coordinates.</summary>
        public float Yaw, M, U;

        /// <summary>True while the runner stands on a surface.</summary>
        public bool Grounded;

        /// <summary>What moves the runner now.</summary>
        public RunnerMode Mode;

        /// <summary>Area of M and U.</summary>
        public AreaId Area;

        /// <summary>Last deck the runner stood on.</summary>
        public int Deck;
    }

    /// <summary>The ground and the fixed obstacles of the whole road, made from the area data. No engine colliders.</summary>
    public interface ICourse
    {
        /// <summary>Finds the ground under a point, at any height.</summary>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <param name="hit">The ground, when there is one.</param>
        /// <returns>False over a gap, beside a deck and outside the road.</returns>
        bool TryGround(float x, float z, out GroundHit hit);

        /// <summary>
        /// Pushes a round runner out of the fixed obstacles. Only the part of the speed that points into an obstacle is lost
        /// (slide rule). A moving danger is not an obstacle.
        /// </summary>
        /// <param name="x">World X, corrected in place.</param>
        /// <param name="z">World Z, corrected in place.</param>
        /// <param name="vx">Speed along X, corrected in place.</param>
        /// <param name="vz">Speed along Z, corrected in place.</param>
        /// <param name="feetY">Height of the feet; an obstacle below them does not count.</param>
        /// <param name="radius">Radius of the runner.</param>
        void PushOut(ref float x, ref float z, ref float vx, ref float vz, float feetY, float radius);

        /// <summary>Converts a world point to area coordinates.</summary>
        /// <param name="area">Area to measure in.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <param name="m">Along the road; along the slope in zone 3; hall y in the hall.</param>
        /// <param name="u">Across, plus on the left.</param>
        void ToRoad(AreaId area, float x, float z, out float m, out float u);

        /// <summary>Converts area coordinates to the world point on the ground. The only place where X = -u.</summary>
        /// <param name="area">Area that m and u belong to.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across, plus on the left.</param>
        /// <returns>The world point, at the height of the ground.</returns>
        V3 ToWorld(AreaId area, float m, float u);

        /// <summary>Gives the point where a runner who fell in zone 1 comes back.</summary>
        /// <param name="deck">Island the runner left, from 0.</param>
        /// <param name="m">m where the runner left the deck.</param>
        /// <returns>World point of the return key, or of the early return when the fall was before that key.</returns>
        V3 ReturnPoint(int deck, float m);
    }

    /// <summary>One runner: Tavi or a co-player. The same class moves all nine.</summary>
    public interface IRunner
    {
        /// <summary>State after the last fixed step.</summary>
        RunnerState State { get; }

        /// <summary>Level that sets the top speed.</summary>
        int Level { get; }

        /// <summary>Raised in the fixed step in which a foot lands. Never raised by an animation.</summary>
        event Action Stepped;

        /// <summary>Moves the runner by one fixed step.</summary>
        /// <param name="input">Stick and button of this step.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        void Tick(in RunnerInput input, float dt);

        /// <summary>Puts the runner somewhere at rest. The caller reports it when others can see it.</summary>
        /// <param name="feet">World point under the capsule.</param>
        /// <param name="yaw">Heading in degrees, 0 = +Z.</param>
        void Place(V3 feet, float yaw);
    }

    // ---------------------------------------------------------------- dangers

    /// <summary>A coral mark on the floor in area coordinates. Radius above 0: a ring; else a band.</summary>
    public struct MarkArea
    {
        /// <summary>Area of the mark.</summary>
        public AreaId Area;

        /// <summary>Middle, radius of a ring, half size of a band, and seconds until it hits.</summary>
        public float M, U, Radius, HalfM, HalfU, TimeLeft;
    }

    /// <summary>
    /// The dangers as others may see them (keys, snow, crew, interface). Written by the danger clocks only. The lists belong to
    /// the writer and change with the next fixed step: read them, do not keep them.
    /// </summary>
    public struct DangerView
    {
        /// <summary>Marks that are on the floor now.</summary>
        public IReadOnlyList<MarkArea> Marks;

        /// <summary>World point of Klonk's boot.</summary>
        public V3 Boot;

        /// <summary>The boot is on the ground and stuck; the ring is locked and the boot will land.</summary>
        public bool BootDown, RingLocked;

        /// <summary>Seconds until the stuck boot is free.</summary>
        public float FreeIn;

        /// <summary>World points of the tyres' middles.</summary>
        public IReadOnlyList<V3> Tyres;
    }

    // ---------------------------------------------------------------- floor and snow

    /// <summary>The key floor of the whole road. It shows; it never decides anything. A key number holds for one Load.</summary>
    public interface IKeyFloor
    {
        /// <summary>Builds the meshes, in Play Mode and for captures.</summary>
        /// <param name="areas">All area files.</param>
        /// <param name="keys">All key files.</param>
        void Load(IReadOnlyList<AreaData> areas, IReadOnlyList<KeyData> keys);

        /// <summary>Finds the key under a point, else the nearest step key.</summary>
        /// <param name="area">Area of the point.</param>
        /// <param name="x">World X.</param>
        /// <param name="z">World Z.</param>
        /// <returns>The key number, or -1 when there is none.</returns>
        int FindKey(AreaId area, float x, float z);

        /// <summary>Starts the press of a key from its present depth.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="depth">Depth in metres.</param>
        /// <param name="glow">True for the amber light of a step.</param>
        void Press(int key, float depth = 0.07f, bool glow = true);

        /// <summary>Sets the lasting look of a key.</summary>
        /// <param name="key">Key number.</param>
        /// <param name="visual">The look.</param>
        /// <param name="strength">0 to 1.</param>
        void SetVisual(int key, KeyVisual visual, float strength);

        /// <summary>Gives the coral marks of this step. Keys wholly inside a mark take the threat look.</summary>
        /// <param name="marks">All marks; an empty list ends them.</param>
        void SetMarks(IReadOnlyList<MarkArea> marks);

        /// <summary>Sinks the Bank key of a plaza.</summary>
        /// <param name="plaza">Plaza1, Plaza2 or Plaza3.</param>
        /// <param name="progress">0 to 1 of the dwell time.</param>
        void SetDwell(AreaId plaza, float progress);

        /// <summary>Sends a wave of small presses outwards, as after a stomp.</summary>
        /// <param name="centre">World point.</param>
        /// <param name="radius">Reach in metres.</param>
        /// <param name="speed">Speed in m/s.</param>
        /// <param name="depth">Depth in metres.</param>
        void Wave(V3 centre, float radius, float speed, float depth);

        /// <summary>Moves the press envelopes by one fixed step.</summary>
        /// <param name="dt">Length of the step in seconds.</param>
        void Tick(float dt);

        /// <summary>Once a rendered frame: detail level, fading of the letters, and at most one upload for each group in view.</summary>
        /// <param name="runner">World point of Tavi.</param>
        /// <param name="runnerSpeed">Tavi's speed in m/s.</param>
        void Present(V3 runner, float runnerSpeed);
    }

    /// <summary>Snow thrown up by feet and by events. Creates no object while running.</summary>
    public interface ISnowKick
    {
        /// <summary>Setting "Less motion": no snow at a step, two still puffs at a landing.</summary>
        bool LessMotion { get; set; }

        /// <summary>Snow of one step.</summary>
        /// <param name="foot">World point of the foot.</param>
        /// <param name="speed">Speed of the runner in m/s.</param>
        /// <param name="yaw">Heading in degrees, 0 = +Z.</param>
        /// <param name="rank">Whose step it is.</param>
        void Step(V3 foot, float speed, float yaw, RunnerRank rank);

        /// <summary>Snow of an event.</summary>
        /// <param name="kind">The event.</param>
        /// <param name="at">World point.</param>
        /// <param name="velocity">Velocity of the runner or thing that causes it.</param>
        /// <param name="rank">
        /// Whose event it is. Snow of a co-player gives way to Tavi's when there is too much, and is left out far from him.
        /// Snow of Klonk's stomp has its own rank, whatever stands here.
        /// </param>
        void Burst(SnowBurst kind, V3 at, V3 velocity, RunnerRank rank = RunnerRank.Tavi);

        /// <summary>Gives the coral marks, near which snow is limited (SURFACE_AND_CREW.md 4.6).</summary>
        /// <param name="marks">All marks; an empty list ends them.</param>
        void SetMarks(IReadOnlyList<MarkArea> marks);

        /// <summary>Once a rendered frame: moves the pieces and caps their life by the distance to the camera.</summary>
        /// <param name="camera">World point of the camera.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        void Present(V3 camera, float dt);
    }

    // ---------------------------------------------------------------- crew

    /// <summary>One co-player as the views see it.</summary>
    public struct CrewView
    {
        /// <summary>Number in the roster, 0 to 7.</summary>
        public int Id;

        /// <summary>State of its motor.</summary>
        public RunnerState State;

        /// <summary>False while it is not in the world.</summary>
        public bool Drawn;

        /// <summary>The most the place allows; the interface may show less.</summary>
        public LabelKind Label;

        /// <summary>Near or far.</summary>
        public RunnerRank Rank;

        /// <summary>Emote that plays now (0: none), and number of its pair in the roster.</summary>
        public int Emote, Pair;
    }

    /// <summary>A co-player that was put somewhere without running there.</summary>
    public struct CrewPlacement
    {
        /// <summary>Number in the roster.</summary>
        public int Id;

        /// <summary>World point.</summary>
        public V3 At;

        /// <summary>Why.</summary>
        public PlacementReason Reason;

        /// <summary>True when the player could see it happen.</summary>
        public bool TaviSeesIt;
    }

    /// <summary>Decides which co-players are where and moves them with their own brains.</summary>
    public interface ICrewDirector
    {
        /// <summary>The co-players. The list lives as long as the director; its content changes with each step.</summary>
        IReadOnlyList<CrewView> Crew { get; }

        /// <summary>Raised for every position that did not come from the motor.</summary>
        event Action<CrewPlacement> Placed;

        /// <summary>Sets the hall for Tavi's arrival.</summary>
        /// <param name="spawn">"S0", "S1" or "S2".</param>
        /// <param name="runNumber">Number of the run, which picks the line-up.</param>
        void OpenHall(string spawn, int runNumber);

        /// <summary>Picks the crew of a run.</summary>
        /// <param name="runNumber">Number of the run.</param>
        void BeginRun(int runNumber);

        /// <summary>Tells the director that Tavi entered an area.</summary>
        /// <param name="area">The area.</param>
        void EnterArea(AreaId area);

        /// <summary>Thinks and moves for one fixed step. Reads both arguments; never writes Tavi, Medals, sparks or dangers.</summary>
        /// <param name="tavi">Tavi after this step.</param>
        /// <param name="danger">Dangers of this step.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        void Tick(in RunnerState tavi, in DangerView danger, float dt);

        /// <summary>Tells who came first through the arch at the end of a zone.</summary>
        /// <param name="zone">The zone.</param>
        /// <returns>-1 for Tavi (also on a tie), -2 when nobody was there yet, else the co-player's number.</returns>
        int FirstAtArch(AreaId zone);
    }

    // ---------------------------------------------------------------- progress

    /// <summary>What is saved of one zone.</summary>
    [Serializable]
    public sealed class ZoneRecord
    {
        /// <summary>True after the first time it was cleared.</summary>
        public bool cleared;

        /// <summary>Best time in seconds, 0 when there is none.</summary>
        public float bestTime;

        /// <summary>How often Tavi entered it.</summary>
        public int visits;
    }

    /// <summary>The saved game. Prices and prizes are Medals.</summary>
    [Serializable]
    public sealed class ProgressData
    {
        /// <summary>Speed level; Medals; number of the best pair of sneakers, which is always worn (1 = the pair Tavi starts with); number of trails owned, because they are bought in order; worn trail (0: none); Overdrive tier.</summary>
        public int level, medals, sneakers = 1, trails, trailWorn, overdrive;

        /// <summary>Number of runs begun, visits to the hall, and the fee of a run that is still open.</summary>
        public int runNumber, hallVisits, openRunFee;

        /// <summary>Sparks towards the next level.</summary>
        public double sparks;

        /// <summary>A run was begun and not ended; the first bank and the first result were shown.</summary>
        public bool openRun, firstBank, firstResult;

        /// <summary>The three zones in order.</summary>
        public ZoneRecord[] zones = { new ZoneRecord(), new ZoneRecord(), new ZoneRecord() };

        /// <summary>Setting: "en" or "vi".</summary>
        public string language = "en";

        /// <summary>Setting: crew size, 2 = all, 1 = a few, 0 = none.</summary>
        public int crew = 2;

        /// <summary>Settings that are on or off.</summary>
        public bool nameTags = true, lessMotion, calmCamera, softSnow, autoRun;

        /// <summary>Settings: loudness 0 to 1, and a factor for the camera drag.</summary>
        public float sound = 1f, music = 1f, cameraSpeed = 1f;
    }

    /// <summary>The only owner of the saved game. Call it from the main thread.</summary>
    public interface IProgressService
    {
        /// <summary>One cached copy, replaced when Changed fires. Reading it every frame costs nothing; writing to it changes nothing.</summary>
        ProgressData Current { get; }

        /// <summary>Raised after every change.</summary>
        event Action Changed;

        /// <summary>Adds the sparks of one step.</summary>
        /// <param name="sparks">Sparks, not negative.</param>
        /// <returns>Levels gained.</returns>
        int AddStep(double sparks);

        /// <summary>Buys a pair of sneakers when it is the next one and there are enough Medals. It is worn at once.</summary>
        /// <param name="index">Number of the pair as in ProgressData.sneakers; the first one to buy is 2.</param>
        /// <returns>True when it was bought.</returns>
        bool TryBuySneakers(int index);

        /// <summary>Opens a run and takes its fee.</summary>
        /// <param name="fee">Medals, 0 for a free start.</param>
        void StartRun(int fee);

        /// <summary>Counts that Tavi entered a zone in the open run.</summary>
        /// <param name="zone">Zone 1 to 3.</param>
        void EnterZone(int zone);

        /// <summary>Ends the open run: Medals, records and the closed run in one write.</summary>
        /// <param name="prize">Medals won, 0 after a knock-out.</param>
        /// <param name="lastClearedZone">1 to 3, or 0.</param>
        /// <param name="zoneTimes">Seconds of the zones cleared in this run, zone 1 first; 0 for a zone that was not cleared. May be null.</param>
        void EndRun(int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes);

        /// <summary>Changes settings and saves them.</summary>
        /// <param name="change">Gets a copy to write into. It must not keep it.</param>
        void ApplySettings(Action<ProgressData> change);

        /// <summary>Writes everything that is not on disk yet.</summary>
        /// <returns>A task that ends after the write and carries its error. Await it when the app pauses.</returns>
        System.Threading.Tasks.Task FlushAsync();
    }

    // ---------------------------------------------------------------- interface

    /// <summary>What a button asks for. The number of the event is an index: of a pair, a language or a crew size.</summary>
    public enum UiCommand
    {
        Pause,
        Resume,
        RingToggle,
        TryAgain,
        TrainMore,
        RunAgain,
        ToHall,
        GiveUp,
        BuySneakers,
        SetLanguage,
        SetCrew
    }

    /// <summary>Everything the interface shows during play.</summary>
    public struct HudModel
    {
        /// <summary>Part of the game.</summary>
        public RunPhase Phase;

        /// <summary>Area Tavi is in.</summary>
        public AreaId Area;

        /// <summary>Speed level, Medals, speed in km/h.</summary>
        public int Level, Medals, KmH;

        /// <summary>Next zone 1 to 3, speed it asks for in km/h, and the hint: 0 ready, 1 risky, 2 too fast.</summary>
        public int NextZone, NeedKmH, Hint;

        /// <summary>Medals that are safe when Tavi banks now, and Medals after one more zone.</summary>
        public int Prize, NextPrize;

        /// <summary>Sparks of this level, sparks it needs, sparks of the last step.</summary>
        public double Sparks, SparksNeeded, LastStep;

        /// <summary>Way through the zone 0 to 1, dwell on the Bank key 0 to 1, and sparks factor.</summary>
        public float ZoneProgress, Dwell, Multiplier;

        /// <summary>The Spin Ring is on; its button may be used.</summary>
        public bool RingOn, RingAllowed;

        /// <summary>Stick, -1 to 1.</summary>
        public float StickX, StickY;

        /// <summary>A finger is on the stick.</summary>
        public bool StickOn;

        /// <summary>World points: Tavi, and the anchors of the labels BANK, GO FOR with the gate sign, and the edge arrow.</summary>
        public V3 Tavi, BankAt, GoAt, DangerAt;

        /// <summary>Tavi is on a plaza; a danger is near.</summary>
        public bool OnPlatform, DangerNear;

        /// <summary>Tavi is past the last fence of the yard: the arrow calls him back to nothing, but a ring there still counts.</summary>
        public bool DangerPassed;

        /// <summary>Klonk is so high in front of Tavi that his head needs the place of the plate at the top.</summary>
        public bool ClearTop;

        /// <summary>The saved game: 0 fine, 1 not written yet and tried again, 2 nothing of this session can be written.</summary>
        public int SaveNotice;
    }

    /// <summary>What a result panel shows.</summary>
    public struct ResultModel
    {
        /// <summary>True after a bank, false after a knock-out.</summary>
        public bool Banked;

        /// <summary>The prize was paid at the fence that closes this version: the panel says why it is not the one of this zone.</summary>
        public bool AtFence;

        /// <summary>What knocked Tavi out.</summary>
        public HitCause Cause;

        /// <summary>Medals won, Medals missing for the next pair, and who was first at the arch (as FirstAtArch).</summary>
        public int Prize, NextPairMissing, First;

        /// <summary>Co-players that ran in this run.</summary>
        public int[] RanWith;
    }

    /// <summary>Turns world points into canvas points.</summary>
    public interface IScreenMap
    {
        /// <summary>Projects a world point.</summary>
        /// <param name="world">World point.</param>
        /// <param name="x">Canvas pixels from the left; the canvas is 1080 high.</param>
        /// <param name="y">Canvas pixels from the bottom.</param>
        /// <param name="pixelsPerMetre">Size of one metre at that distance.</param>
        /// <returns>False behind the camera.</returns>
        bool TryProject(V3 world, out float x, out float y, out float pixelsPerMetre);
    }

    /// <summary>The whole interface as the game sees it.</summary>
    public interface IGameUi
    {
        /// <summary>Raised by a button: the command and its number.</summary>
        event Action<UiCommand, int> Command;

        /// <summary>Gives the camera that places the labels in the world.</summary>
        /// <param name="screen">The map from world to canvas.</param>
        void Bind(IScreenMap screen);

        /// <summary>Asks whether a finger that lands here belongs to a button. Then it never reaches stick, jump or camera.</summary>
        /// <param name="x">Screen pixels from the left.</param>
        /// <param name="y">Screen pixels from the bottom.</param>
        /// <returns>True when the interface owns the touch.</returns>
        bool OwnsTouch(float x, float y);

        /// <summary>Shows the state of the game. Called every frame; allocates nothing when nothing changed.</summary>
        /// <param name="model">The state.</param>
        void Show(in HudModel model);

        /// <summary>Shows labels of co-players: plate, chip or nothing, at most three.</summary>
        /// <param name="crew">All co-players.</param>
        void ShowCrew(IReadOnlyList<CrewView> crew);

        /// <summary>Opens the result panel.</summary>
        /// <param name="model">What it shows.</param>
        void ShowResult(in ResultModel model);

        /// <summary>Closes the result panel.</summary>
        void HideResult();
    }

    /// <summary>All texts in the language of the player.</summary>
    public interface ITextTable
    {
        /// <summary>"en" or "vi".</summary>
        string Language { get; set; }

        /// <summary>Raised after the language changed.</summary>
        event Action Changed;

        /// <summary>Gets a text.</summary>
        /// <param name="id">Id in text.json.</param>
        /// <returns>The text, or the id itself when it is missing.</returns>
        string Get(string id);

        /// <summary>Gets a text with its values filled in, numbers written as the language does.</summary>
        /// <param name="id">Id in text.json.</param>
        /// <param name="values">Values for {0}, {1} and so on.</param>
        /// <returns>The filled text.</returns>
        string Format(string id, params object[] values);
    }
}
