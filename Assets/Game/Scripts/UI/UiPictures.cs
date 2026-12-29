using System;
using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The pictures of the interface; all other parts are drawn by code. A missing picture leaves a plain field, so the interface also
    /// works without them.
    /// </summary>
    [Serializable]
    public sealed class UiPictures
    {
        /// <summary>Pairs side by side in the picture of the sneakers, and steps of the run in the picture of the runner.</summary>
        public const int Cells = 8;

        /// <summary>The title picture, 2400 x 1080.</summary>
        public Texture2D home;

        /// <summary>The city with its nine zones, 2400 x 1080.</summary>
        public Texture2D map;

        /// <summary>The eight pairs, side by side.</summary>
        public Texture2D sneakers;

        /// <summary>Tavi running, seen from behind, in eight steps side by side.</summary>
        public Texture2D runner;

        /// <summary>Views of the zones for the card of the map; index 0 is zone 1.</summary>
        public Texture2D[] zones = new Texture2D[0];

        /// <summary>Returns the part of the sneaker picture with one pair.</summary>
        /// <param name="pair">Number of the pair, 1 to 8.</param>
        /// <returns>Shares of the picture.</returns>
        public static Rect SneakerCell(int pair)
        {
            return new Rect((pair - 1) / (float)Cells, 0f, 1f / Cells, 1f);
        }

        /// <summary>Returns the part of the runner picture with one step.</summary>
        /// <param name="step">Number of the step; it starts again after the last one.</param>
        /// <returns>Shares of the picture.</returns>
        public static Rect RunnerCell(int step)
        {
            return new Rect(step % Cells / (float)Cells, 0f, 1f / Cells, 1f);
        }

        /// <summary>Returns the view of a zone.</summary>
        /// <param name="zone">Number of the zone.</param>
        /// <returns>The picture, or null when there is none.</returns>
        public Texture2D Zone(int zone)
        {
            return zones != null && zone >= 1 && zone <= zones.Length ? zones[zone - 1] : null;
        }
    }
}
