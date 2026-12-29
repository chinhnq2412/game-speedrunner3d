using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;

namespace SpeedRunner.Domain
{
    /// <summary>
    /// The walls of a zone that is made of parts: along both sides of a part that is not open, across its ends where the road beside it is
    /// narrower, and the block at the entrance of a zone that is narrower than the plaza before it.
    /// </summary>
    internal static class PartWalls
    {
        // Half thickness of a wall, which is the radius of its round ends too; height above the highest floor beside it.
        private const float Half = 0.4f;
        private const float Height = 6f;

        // The corner of the entrance block, and how far its front leans: with a flat front a runner who comes through the gate beside the
        // corner would stand still at it. So it ends inside the post of the gate, in line with its two faces.
        private const float BlockCorner = 2f;
        private const float BlockLean = 20f;
        private const float BlockFront = 1.8f;

        /// <summary>Adds the walls of all parts that are not open. Neighbours of one width share one wall, so that nobody bumps over a joint.</summary>
        /// <param name="obstacles">The list to add to.</param>
        /// <param name="course">The course, for the way into the world.</param>
        /// <param name="area">The zone.</param>
        /// <param name="deck">Its rows.</param>
        /// <param name="halfBefore">Half of the width of the area before the zone.</param>
        /// <param name="halfBehind">Half of the width of the area behind it.</param>
        public static void Add(List<Obstacle> obstacles, CourseMap course, AreaId area, PartDeck deck, float halfBefore, float halfBehind)
        {
            AreaData zone = course.Data(area);
            PartData[] parts = zone.parts;
            for (int i = 0; i < parts.Length; i++)
            {
                if (parts[i].open)
                {
                    continue;
                }

                int last = i;
                while (last + 1 < parts.Length && !parts[last + 1].open && parts[last + 1].width == parts[i].width)
                {
                    last++;
                }

                float from = parts[i].m[0];
                float to = parts[last].m[1];
                float top = course.ToWorld(area, to, 0f).Y + Height;
                for (int side = -1; side <= 1; side += 2)
                {
                    AddSide(obstacles, course, area, from, to, side * (parts[i].width * 0.5f + Half), top);
                }

                AddEnd(obstacles, course, area, deck, from, -1f, i > 0 ? 0f : halfBefore, top);
                AddEnd(obstacles, course, area, deck, to, 1f, last + 1 < parts.Length ? 0f : halfBehind, top);
                i = last;
            }
        }

        /// <summary>
        /// Closes the last 2 m of a plaza on both sides of a narrower deck behind it. Whoever comes through the Go gate beside the deck
        /// slides along the round corner onto it.
        /// </summary>
        /// <param name="obstacles">The list to add to.</param>
        /// <param name="endZ">World Z at which the plaza ends.</param>
        /// <param name="deckHalf">Half of the width of the deck.</param>
        /// <param name="top">Height of its top.</param>
        public static void AddEntrance(List<Obstacle> obstacles, float endZ, float deckHalf, float top)
        {
            double lean = BlockLean * Math.PI / 180.0;
            float outX = BlockFront * (float)Math.Cos(lean);
            float outZ = BlockFront * (float)Math.Sin(lean);
            for (int side = -1; side <= 1; side += 2)
            {
                float corner = deckHalf + BlockCorner;
                obstacles.Add(new Obstacle(side * corner, endZ, side * (corner + outX), endZ - outZ, BlockCorner, top, endZ));
            }
        }

        // The wall follows the smooth centre line and so runs through the edge of every row at its middle. A wall that jumped from row to row
        // would stop a runner who slides along it at every second metre. The road is as wide as its rows: he always has ground under him.
        private static void AddSide(List<Obstacle> obstacles, CourseMap course, AreaId area, float from, float to, float offset, float top)
        {
            ProfileData bends = course.Data(area).bends;
            float m = from + Half;
            V3 near = course.ToWorld(area, m, course.CentreU(area, m) + offset);
            for (int i = 0; RoadLine.Exists(bends) && i < bends.m.Length; i++)
            {
                if (bends.m[i] > m && bends.m[i] < to - Half)
                {
                    m = bends.m[i];
                    V3 turn = course.ToWorld(area, m, bends.value[i] + offset);
                    obstacles.Add(new Obstacle(near.X, near.Z, turn.X, turn.Z, Half, top, float.MaxValue));
                    near = turn;
                }
            }

            V3 far = course.ToWorld(area, to - Half, course.CentreU(area, to - Half) + offset);
            obstacles.Add(new Obstacle(near.X, near.Z, far.X, far.Z, Half, top, float.MaxValue));
        }

        // The wall across an end stands beside the narrower road, as at the two ends of the yard and of the hill. The next road is another
        // part of the zone when halfNext is 0. At an end of the road that is the part itself, and there is no wall.
        private static void AddEnd(List<Obstacle> obstacles, CourseMap course, AreaId area, PartDeck deck, float m, float way, float halfNext, float top)
        {
            const float inside = PartDeck.RowDepth * 0.5f;
            deck.Width(m - way * inside, out float middle, out float half);
            float next = 0f;
            if (halfNext <= 0f)
            {
                deck.Width(m + way * inside, out next, out halfNext);
            }

            float z = course.ToWorld(area, m, 0f).Z + way * Half;
            CourseMap.AddWall(obstacles, -middle - half, -next - halfNext, z, Half, top);
            CourseMap.AddWall(obstacles, -next + halfNext, -middle + half, z, Half, top);
        }
    }
}
