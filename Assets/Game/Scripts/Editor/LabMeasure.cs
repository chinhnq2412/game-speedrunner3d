using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using SpeedRunner.Contracts;
using SpeedRunner.Gameplay;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Compares two pictures of the same moment, one with the snow of the feet and one without it: how much of the picture the snow
    /// takes, and how large it is beside Tavi. The owner asked for snow that grows with speed; these numbers show it.
    /// </summary>
    internal sealed class LabMeasure
    {
        // A pixel counts when a channel moves by more than this of 255; it is brighter when the sum of its channels rises by so much.
        private const int Changed = 12, Brighter = 24;

        // The box around the snow leaves out the outermost pixels on each side: single flakes far away are not the kick.
        private const float Outside = 0.03f;
        private const float TaviHeight = 1.65f;

        private readonly List<Row> _rows = new List<Row>();

        /// <summary>Measures one pair of pictures.</summary>
        /// <param name="lab">The session at the moment of the pictures.</param>
        /// <param name="set">Set of snow.</param>
        /// <param name="with">Pixels with snow, lowest row first.</param>
        /// <param name="without">Pixels without snow.</param>
        public void Add(FloorLab lab, string set, Color32[] with, Color32[] without)
        {
            const int width = LabCapture.Width;
            const int height = LabCapture.Height;
            var columns = new int[width];
            var rows = new int[height];
            int changed = 0;
            int brighter = 0;
            for (int i = 0; i < with.Length; i++)
            {
                Color32 a = with[i];
                Color32 b = without[i];
                if (Math.Max(Math.Abs(a.r - b.r), Math.Max(Math.Abs(a.g - b.g), Math.Abs(a.b - b.b))) <= Changed)
                {
                    continue;
                }

                changed++;
                brighter += a.r + a.g + a.b > b.r + b.g + b.b + Brighter ? 1 : 0;
                columns[i % width]++;
                rows[i / width]++;
            }

            RunnerState tavi = lab.Tavi;
            var feet = new Vector3(tavi.Feet.X, tavi.Feet.Y, tavi.Feet.Z);
            float tall = (lab.View.WorldToViewportPoint(feet + (Vector3.up * TaviHeight)).y - lab.View.WorldToViewportPoint(feet).y) * height;
            _rows.Add(new Row
            {
                Set = set,
                Speed = new Vector2(tavi.Velocity.X, tavi.Velocity.Z).magnitude,
                Changed = 100f * changed / with.Length,
                Brighter = 100f * brighter / with.Length,
                Tavi = tall,
                Wide = Span(columns, changed) / tall,
                High = Span(rows, changed) / tall,
                Area = changed / (tall * tall)
            });
        }

        /// <summary>Gives the numbers as a table.</summary>
        /// <returns>Lines with commas between the values.</returns>
        public string Table()
        {
            var text = new StringBuilder("set,speed,changed percent,brighter percent,tavi pixels,snow width / tavi,snow height / tavi,snow area / tavi squared\n");
            foreach (Row row in _rows)
            {
                text.Append(row.Set);
                foreach (float value in new[] { row.Speed, row.Changed, row.Brighter, row.Tavi, row.Wide, row.High, row.Area })
                {
                    text.Append(',').Append(value.ToString("0.00", CultureInfo.InvariantCulture));
                }

                text.Append('\n');
            }

            return text.ToString();
        }

        /// <summary>Says where the snow does not grow from one speed to the next.</summary>
        /// <param name="set">Set of snow.</param>
        /// <returns>One line for each fault; empty when both the share of the picture and the size beside Tavi rise.</returns>
        public List<string> Faults(string set)
        {
            var faults = new List<string>();
            Row before = null;
            foreach (Row row in _rows)
            {
                if (row.Set != set)
                {
                    continue;
                }

                if (before != null && (row.Changed <= before.Changed || row.Brighter <= before.Brighter || row.Area <= before.Area))
                {
                    faults.Add(set + ": snow at " + row.Speed.ToString("0", CultureInfo.InvariantCulture) + " m/s is not larger than at " + before.Speed.ToString("0", CultureInfo.InvariantCulture) + " m/s");
                }

                before = row;
            }

            return faults;
        }

        // Pixels between the first and the last line of the picture that count.
        private static int Span(int[] lines, int all)
        {
            int low = 0;
            int high = lines.Length - 1;
            for (int seen = lines[low]; low < high && seen < all * Outside; seen += lines[low])
            {
                low++;
            }

            for (int seen = lines[high]; high > low && seen < all * Outside; seen += lines[high])
            {
                high--;
            }

            return high - low;
        }

        private sealed class Row
        {
            public string Set;
            public float Speed;
            public float Changed;
            public float Brighter;
            public float Tavi;
            public float Wide;
            public float High;
            public float Area;
        }
    }
}
