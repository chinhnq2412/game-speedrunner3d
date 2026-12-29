using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Keys;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// The line between two rows of a winding road. There the caps of both sides stand shifted, so the points of their snow would not meet.
    /// Both take their points from one grid across the road instead, and a corner between two caps lies on the straight line between two
    /// points of the grid: exactly where the row on the other side draws its edge.
    /// </summary>
    internal readonly struct RowBorder
    {
        private const float Inside = 0.001f;

        // Ground of the row on the other side: its highest and its lowest u.
        private readonly float _left, _right;
        private readonly float _step;

        private RowBorder(in PartRow other, float step)
        {
            _left = other.Left;
            _right = other.Right;
            _step = step;
        }

        /// <summary>Tells whether the two rows stand shifted. Everywhere else the points of both sides meet by themselves.</summary>
        public bool IsShifted => _step > 0f;

        /// <summary>Looks at the row before or behind a place.</summary>
        /// <param name="area">File of the area.</param>
        /// <param name="m">Middle of a key.</param>
        /// <param name="behind">True for the border farther along the road.</param>
        /// <param name="step">Metres from one point of the snow to the next.</param>
        /// <returns>The border.</returns>
        public static RowBorder Of(AreaData area, float m, bool behind, float step)
        {
            float other = m + (behind ? AreaParts.RowDepth : -AreaParts.RowDepth);
            if (!AreaParts.Has(area) || other < 0f || other > area.length)
            {
                return default;
            }

            PartRow next = AreaParts.RowAt(area, other);
            return next.Centre == AreaParts.RowAt(area, m).Centre ? default : new RowBorder(next, step);
        }

        /// <summary>Tells whether the row on the other side has ground at a place, so that a corner of the deck lies in the middle of its edge.</summary>
        /// <param name="x">World X, or minus u.</param>
        /// <returns>True there.</returns>
        public bool GoesOnAt(float x)
        {
            return -x < _left - Inside && -x > _right + Inside;
        }

        /// <summary>Goes from one place across the road to another and adds every point of the grid between them.</summary>
        /// <param name="from">World X, or minus u, of the first place.</param>
        /// <param name="to">The same of the second one, on either side of the first.</param>
        /// <param name="into">Receives the points, without the two places.</param>
        public void AddPoints(float from, float to, List<float> into)
        {
            float way = to > from ? 1f : -1f;
            for (float x = way * _step * (float)Math.Ceiling(((from * way) + Inside) / _step); (to - x) * way > Inside; x += way * _step)
            {
                into.Add(x);
            }
        }

        /// <summary>The crest of the snow on the line between two points of the grid.</summary>
        /// <param name="x">World X, or minus u.</param>
        /// <param name="z">Place of the border along the road.</param>
        /// <returns>How far the crest leaves the border to the side and along the road, and its height.</returns>
        public Vector3 Crest(float x, float z)
        {
            float from = (float)Math.Floor(x / _step) * _step;
            float share = (x - from) / _step;
            Vector3 way = Vector3.Lerp(SnowShape.Wander(from, z), SnowShape.Wander(from + _step, z), share);
            way.y = SnowShape.Lerp(SnowShape.Ridge(from, z), SnowShape.Ridge(from + _step, z), share);
            return way;
        }
    }
}
