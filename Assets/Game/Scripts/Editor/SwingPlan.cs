using System.Collections.Generic;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Where the pieces of Swing Yard stand, from zone8.json: <see cref="WorldScenery"/> puts the models there, <see cref="SwingMeshes"/> the
    /// arms with their bolsters, the trails and the faces of the lamps, and <see cref="WorldColliders"/> the walls. The measures are those of
    /// picture 32. The coral rows at both ends of a swept stretch are keys: SwingView marks them.
    /// A zone with beacons has bolsters as one danger among others: there this plan gives the portals, bars, arms and lamps, and
    /// <see cref="GrandPlan"/> the walls and the masts.
    /// </summary>
    internal sealed class SwingPlan
    {
        /// <summary>Height of the face of a floor lamp over the keys: 1 cm above the case of its model.</summary>
        public const float LampHigh = 0.11f;

        private const float FacesRunner = 180f, LooksLeft = 270f, LooksRight = 90f;

        // A floor lamp stands this far before the end of a closed part and inside its edges: on the outer corner of a wide key, beside its letter.
        private const float LampIn = 0.53f;

        // Where the deck before a group is falling as well, its lamps hang beside it: so far behind the first bar and outside the edge. The arm of
        // the model reaches over the bar on that edge (sr_swing_props.py: ARM_TO).
        private const float LampBehind = 0.6f, LampOut = 0.7f;

        // Metres between the masts below a deck.
        private const float PylonEvery = 8f;

        private readonly CourseMap _course;

        /// <summary>Reads the places.</summary>
        /// <param name="course">The course of the build.</param>
        /// <param name="area">A zone of it with bolsters.</param>
        public SwingPlan(CourseMap course, AreaId area)
        {
            _course = course;
            Area = area;
            Data = course.Data(area);
            Huts = Data.huts == null ? new List<Stand>() : Data.huts.Select(hut => AlleyPlan.HutAt(hut, World)).ToList();
            bool alone = !Beacons.Has(Data);
            float open = Data.parts.Min(part => part.width);
            for (int i = 0; i < Data.swing.groups.Length; i++)
            {
                SwingGroupData group = Data.swing.groups[i];
                Frames.AddRange(SwingRoom.PortalsOf(Data, group).Select(m => new Stand(PropList.SwingPortal, World(m, 0f), FacesRunner)));
                Axles.Add(group.bolsters.Select(m => World(m, 0f) + (Data.swing.pivot * Vector3.up)).ToArray());
                Steeps.Add(RoadSlope.SteepAt(course, area, group.bolsters[0]));
                for (float m = group.from + (0.5f * AlleyPlan.Piece); m < group.to; m += AlleyPlan.Piece)
                {
                    Edges.Add(new Stand(PropList.AlleyEdge, World(m, 0.5f * open), LooksRight));
                    Edges.Add(new Stand(PropList.AlleyEdge, World(m, -0.5f * open), LooksLeft));
                }

                for (int side = -1; side <= 1 && !alone; side += 2)
                {
                    Lamps.Add((new Stand(PropList.FloorLamp, World(group.from + LampBehind, side * ((0.5f * open) + LampOut)), ArmInwards(side)), i));
                }
            }

            foreach (PartData part in alone ? Data.parts : System.Array.Empty<PartData>())
            {
                Masts(part);
                if (!part.open)
                {
                    Closed(part, 0.5f * part.width, open);
                }
            }
        }

        /// <summary>The zone.</summary>
        public AreaId Area { get; }

        /// <summary>The data of the zone.</summary>
        public AreaData Data { get; }

        /// <summary>The portals, three for each group, or one at each end of it.</summary>
        public List<Stand> Frames { get; } = new List<Stand>();

        /// <summary>The middles of the axles over the road, one for each bolster of each group.</summary>
        public List<Vector3[]> Axles { get; } = new List<Vector3[]>();

        /// <summary>How steep the road is below each group: metres up for each metre along world Z.</summary>
        public List<float> Steeps { get; } = new List<float>();

        /// <summary>The coral and white bars on both edges of each swept stretch.</summary>
        public List<Stand> Edges { get; } = new List<Stand>();

        /// <summary>The pieces of low wall beside the aprons and round the rests.</summary>
        public List<Stand> Walls { get; } = new List<Stand>();

        /// <summary>The snow huts at the edge of every second rest. Each stands on a balcony at the same place.</summary>
        public List<Stand> Huts { get; }

        /// <summary>The masts below the decks.</summary>
        public List<Stand> Pylons { get; } = new List<Stand>();

        /// <summary>The cases of the floor lamps with the number of the group behind them.</summary>
        public List<(Stand Case, int Group)> Lamps { get; } = new List<(Stand, int)>();

        /// <summary>Gives a place of the zone in the world.</summary>
        /// <param name="m">Metres along it.</param>
        /// <param name="u">Metres across it, to the left.</param>
        /// <returns>The point at the height of the road.</returns>
        public Vector3 World(float m, float u)
        {
            V3 at = _course.ToWorld(Area, m, u);
            return new Vector3(at.X, at.Y, at.Z);
        }

        // Low walls on both sides, and across the corners where a rest is wider than the decks before and behind it.
        private void Closed(PartData part, float half, float open)
        {
            Walls.AddRange(AlleyPlan.WallsRound(part, open, open, Data.huts, World));
            int next = System.Array.FindIndex(Data.swing.groups, group => group.from >= part.m[1]);
            for (int side = -1; side <= 1; side += 2)
            {
                if (next >= 0)
                {
                    Lamps.Add((new Stand(PropList.FloorLamp, World(part.m[1] - LampIn, side * (half - LampIn)), ArmInwards(side)), next));
                }
            }
        }

        // Degrees round Y at which the arm of a floor lamp on the left (1) or on the right (-1) points to the road. The model has it along -X, to the left.
        private static float ArmInwards(int side)
        {
            return side > 0 ? 180f : 0f;
        }

        // One in the middle of a closed part, two below an open one.
        private void Masts(PartData part)
        {
            float length = part.m[1] - part.m[0];
            int count = part.open ? Mathf.RoundToInt(length / PylonEvery) - 1 : 1;
            for (int i = 1; i <= count; i++)
            {
                Pylons.Add(new Stand(PropList.AlleyPylon, World(part.m[0] + (length * i / (count + 1)), 0f), 0f));
            }
        }
    }
}
