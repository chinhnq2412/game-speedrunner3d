using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>A model and where it stands.</summary>
    internal readonly struct Stand
    {
        /// <summary>Name of the model.</summary>
        public readonly string Prop;

        /// <summary>Its pivot in the world.</summary>
        public readonly Vector3 At;

        /// <summary>Degrees round Y. The front of a model looks along +Z.</summary>
        public readonly float Turn;

        /// <summary>Metres that it goes up for each metre along world Z, for what lies long on a climbing road; 0 stands level.</summary>
        public readonly float Steep;

        /// <summary>Creates a stand.</summary>
        /// <param name="prop">Name of the model.</param>
        /// <param name="at">Its pivot in the world.</param>
        /// <param name="turn">Degrees round Y.</param>
        /// <param name="steep">Metres up for each metre along world Z.</param>
        public Stand(string prop, Vector3 at, float turn, float steep = 0f)
        {
            Prop = prop;
            At = at;
            Turn = turn;
            Steep = steep;
        }

        /// <summary>Gives the way from the model into the world.</summary>
        public Matrix4x4 Place => Steep == 0f ? Matrix4x4.TRS(At, Quaternion.Euler(0f, Turn, 0f), Vector3.one)
            : Matrix4x4.Translate(At) * RoadSlope.LeanBy(Steep) * Matrix4x4.Rotate(Quaternion.Euler(0f, Turn, 0f));
    }

    /// <summary>
    /// Where the pieces of Gust Alley stand, from zone4.json: <see cref="WorldScenery"/> puts the models there, <see cref="WindMeshes"/> the
    /// blades, streamers, lamp faces and ribbons, and <see cref="WorldColliders"/> the walls. The measures are those of picture 28.
    /// A zone with beacons has the wind as one danger among others: there this plan gives only what belongs to the wind, and
    /// <see cref="GrandPlan"/> the walls and the masts.
    /// </summary>
    internal sealed class AlleyPlan
    {
        /// <summary>Hub of a fan from the foot of its mast: the ring hangs before the mast, over the edge of the deck.</summary>
        public static readonly Vector3 Hub = new Vector3(0f, 3.1f, 0.55f);

        /// <summary>Radius of the ring of a fan, and the thickness of its tube.</summary>
        public const float Ring = 1.75f, Tube = 0.4f;

        /// <summary>Length of a piece of low wall and of a bar on an open edge.</summary>
        public const float Piece = 2f;

        private const float FacesRunner = 180f, LooksLeft = 270f, LooksRight = 90f;

        // The masts stand 2.05 m outside the deck, so that the rings, which hang before them, clear it by 1.5 m. A fan that faced the deck
        // squarely would show the runner nothing but its rim.
        private const float MastOut = 2.05f, FanTurn = 40f;

        // Metres from the start of a column to its two fans. The low sun throws the shadow of a mast and of its ring over the deck and up to
        // 2.7 m along the road: here it stays off the first and the last row, which carry the arrows.
        private const float FirstFan = 2.4f, SecondFan = 5f;
        private const float LampOut = 0.95f, LampBefore = 0.8f;
        private const float PoleOut = 0.45f, PoleBefore = 0.1f, PoleBehind = 0.2f;
        private const float PylonEvery = 18f, PylonIn = 2f;

        // On a road of more than this half width a lamp stands on each side: nobody at the other edge would look over to the left one.
        private const float WideHalf = 8f;

        private readonly CourseMap _course;

        /// <summary>Reads the places.</summary>
        /// <param name="course">The course of the build.</param>
        /// <param name="area">A zone of it with wind.</param>
        public AlleyPlan(CourseMap course, AreaId area)
        {
            _course = course;
            Area = area;
            Data = course.Data(area);
            WindData wind = Data.wind;
            course.TryWidth(area, WindClock.StartOf(wind, 0), out _, out float half);
            Half = half;
            Closed = ClosedRuns(Data.parts);
            for (int i = 0; i < wind.push.Length; i++)
            {
                float start = WindClock.StartOf(wind, i);

                // The wind blows towards positive u, which lies on the hill side, when push is 1; the fans stand opposite.
                float fans = -wind.push[i];
                float turn = fans > 0f ? LooksRight + FanTurn : LooksLeft - FanTurn;
                Columns.Add(World(start + (0.5f * wind.length), 0f));
                Fans.Add(new Stand(PropList.WindFan, World(start + FirstFan, fans * (Half + MastOut)), turn));
                Fans.Add(new Stand(PropList.WindFan, World(start + SecondFan, fans * (Half + MastOut)), turn));
                Lamps.Add(new Stand(PropList.BeatLamp, World(start - LampBefore, Half + LampOut), FacesRunner));
                if (Half > WideHalf)
                {
                    Lamps.Add(new Stand(PropList.BeatLamp, World(start - LampBefore, -Half - LampOut), FacesRunner));
                }

                Streamers.Add(new Stand(PropList.WindStreamer, World(start - PoleBefore, fans * (Half + PoleOut)), 0f));
                Streamers.Add(new Stand(PropList.WindStreamer, World(start + wind.length + PoleBehind, fans * (Half + PoleOut)), 0f));
            }

            bool alone = !Beacons.Has(Data);
            Walls = alone ? LowWalls().ToList() : new List<Stand>();
            Edges = alone ? OpenEdges().ToList() : new List<Stand>();
            Pylons = alone ? Masts().ToList() : new List<Stand>();
            Huts = alone ? Data.huts.Select(hut => new Stand(PropList.SnowHut, World(hut.m, hut.u), hut.u > 0f ? LooksRight : LooksLeft)).ToList() : new List<Stand>();
        }

        /// <summary>The zone.</summary>
        public AreaId Area { get; }

        /// <summary>The data of the zone.</summary>
        public AreaData Data { get; }

        /// <summary>Half of the width of the deck below the fans.</summary>
        public float Half { get; }

        /// <summary>From where to where a low wall runs on both sides, in metres along the zone.</summary>
        public IReadOnlyList<(float From, float To)> Closed { get; }

        /// <summary>Middles of the fan columns on the deck, in the order of the data.</summary>
        public List<Vector3> Columns { get; } = new List<Vector3>();

        /// <summary>The fans, two for each column.</summary>
        public List<Stand> Fans { get; } = new List<Stand>();

        /// <summary>The lamps, one for each column, or two on a wide road.</summary>
        public List<Stand> Lamps { get; } = new List<Stand>();

        /// <summary>The poles of the streamers, two for each column.</summary>
        public List<Stand> Streamers { get; } = new List<Stand>();

        /// <summary>The pieces of low wall.</summary>
        public List<Stand> Walls { get; }

        /// <summary>The bars on the edges to which the wind pushes.</summary>
        public List<Stand> Edges { get; }

        /// <summary>The masts below the deck.</summary>
        public List<Stand> Pylons { get; }

        /// <summary>The snow huts. Each stands on a balcony at the same place.</summary>
        public List<Stand> Huts { get; }

        /// <summary>Gives the direction in which the wind of a column blows.</summary>
        /// <param name="column">Number of the column.</param>
        /// <returns>1 or -1 along world X.</returns>
        public float WayOf(int column)
        {
            return -Data.wind.push[column];
        }

        /// <summary>Gives how steep the road is in a column.</summary>
        /// <param name="column">Number of the column.</param>
        /// <returns>Metres up for each metre along world Z.</returns>
        public float SteepOf(int column)
        {
            return RoadSlope.SteepAt(_course, Area, WindClock.StartOf(Data.wind, column) + (0.5f * Data.wind.length));
        }

        /// <summary>Gives a place of the zone in the world.</summary>
        /// <param name="m">Metres along it.</param>
        /// <param name="u">Metres across it, to the left.</param>
        /// <returns>The point at the height of the road.</returns>
        public Vector3 World(float m, float u)
        {
            V3 at = _course.ToWorld(Area, m, u);
            return new Vector3(at.X, at.Y, at.Z);
        }

        /// <summary>A snow hut beside the deck. Its doorway looks at the road.</summary>
        /// <param name="hut">Its place.</param>
        /// <param name="world">Gives the world point of a place in the zone: metres along it, metres to the left.</param>
        /// <returns>The hut; its balcony stands at the same place.</returns>
        public static Stand HutAt(HutData hut, System.Func<float, float, Vector3> world)
        {
            return new Stand(PropList.SnowHut, world(hut.m, hut.u), hut.u > 0f ? LooksRight : LooksLeft);
        }

        /// <summary>
        /// Low walls round a closed part between two decks in the air (zones 7 and 8): along both sides, and across the corners where it is
        /// wider than the deck before or behind it. Before the doorway of a hut the wall leaves a gap.
        /// </summary>
        /// <param name="part">The part.</param>
        /// <param name="before">Width of the deck before it.</param>
        /// <param name="after">Width of the deck behind it.</param>
        /// <param name="huts">The snow huts of the zone.</param>
        /// <param name="world">Gives the world point of a place in the zone: metres along it, metres to the left.</param>
        /// <returns>The pieces.</returns>
        public static IEnumerable<Stand> WallsRound(PartData part, float before, float after, HutData[] huts, System.Func<float, float, Vector3> world)
        {
            float half = 0.5f * part.width;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; part.m[0] + ((i + 0.5f) * Piece) < part.m[1]; i++)
                {
                    float m = part.m[0] + ((i + 0.5f) * Piece);
                    if (huts == null || !huts.Any(hut => hut.u * side > 0f && Mathf.Abs(hut.m - m) < 0.5f * Piece))
                    {
                        yield return new Stand(i % 2 == 0 ? PropList.AlleyWallA : PropList.AlleyWallB, world(m, side * half), side > 0 ? LooksRight : LooksLeft);
                    }
                }

                foreach (float u in Corner(0.5f * before, half))
                {
                    yield return new Stand(PropList.AlleyWallA, world(part.m[0], side * u), 0f);
                }

                foreach (float u in Corner(0.5f * after, half))
                {
                    yield return new Stand(PropList.AlleyWallB, world(part.m[1], side * u), FacesRunner);
                }
            }
        }

        // Middles of the pieces across a corner. The last one ends where the narrow deck begins and may cover a part of the one before.
        private static IEnumerable<float> Corner(float from, float to)
        {
            for (float outer = to; outer > from + 0.01f; outer -= Piece)
            {
                yield return Mathf.Max(outer - (0.5f * Piece), from + (0.5f * Piece));
            }
        }

        // Parts that are not open and follow one another share one wall.
        private static List<(float From, float To)> ClosedRuns(PartData[] parts)
        {
            var runs = new List<(float From, float To)>();
            foreach (PartData part in parts.Where(part => !part.open))
            {
                bool goesOn = runs.Count > 0 && Mathf.Approximately(runs[runs.Count - 1].To, part.m[0]);
                if (goesOn)
                {
                    runs[runs.Count - 1] = (runs[runs.Count - 1].From, part.m[1]);
                }
                else
                {
                    runs.Add((part.m[0], part.m[1]));
                }
            }

            return runs;
        }

        private IEnumerable<Stand> LowWalls()
        {
            foreach ((float from, float to) in Closed)
            {
                for (int i = 0; from + ((i + 0.5f) * Piece) < to; i++)
                {
                    float m = from + ((i + 0.5f) * Piece);
                    string piece = i % 2 == 0 ? PropList.AlleyWallA : PropList.AlleyWallB;
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // Before the doorway of a hut the wall leaves a gap for the runner who steps out of it.
                        bool isDoor = Data.huts.Any(hut => hut.u * side > 0f && Mathf.Abs(hut.m - m) < 0.5f * Piece);
                        if (!isDoor)
                        {
                            yield return new Stand(piece, World(m, side * Half), side > 0 ? LooksRight : LooksLeft);
                        }
                    }
                }
            }
        }

        private IEnumerable<Stand> OpenEdges()
        {
            foreach (PartData part in Data.parts.Where(part => part.open))
            {
                float side = Data.wind.push[WindClock.ColumnAt(Data.wind, 0.5f * (part.m[0] + part.m[1]))];
                for (float m = part.m[0] + (0.5f * Piece); m < part.m[1]; m += Piece)
                {
                    yield return new Stand(PropList.AlleyEdge, World(m, side * Half), side > 0f ? LooksRight : LooksLeft);
                }
            }
        }

        private IEnumerable<Stand> Masts()
        {
            float length = _course.LengthOf(Area);
            yield return new Stand(PropList.AlleyPylon, World(PylonIn, 0f), 0f);
            for (float m = PylonEvery; m < length - PylonIn; m += PylonEvery)
            {
                yield return new Stand(PropList.AlleyPylon, World(m, 0f), 0f);
            }

            yield return new Stand(PropList.AlleyPylon, World(length - PylonIn, 0f), 0f);
        }
    }
}
