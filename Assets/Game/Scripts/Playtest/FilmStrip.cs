using System;
using System.Globalization;
using SpeedRunner.Gameplay;
using UnityEngine;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// A short series of small pictures of the moving game on one sheet, in reading order. One still says how a moment looks; whether feet
    /// slide, a key presses in time or the camera jumps can only be judged from pictures that follow each other.
    /// </summary>
    public sealed class FilmStrip
    {
        /// <summary>Pictures on a sheet.</summary>
        public const int Pictures = Columns * Rows;

        private const int Columns = 4, Rows = 4;
        private const int CellWidth = 800, CellHeight = 360, Gap = 6;

        private readonly Func<RunSession, bool> _begins;
        private readonly int _every;
        private readonly Color32[] _sheet;
        private int _taken;
        private int _next;
        private int _first;

        /// <summary>Creates a series.</summary>
        /// <param name="name">Name of the sheet.</param>
        /// <param name="every">Fixed steps of the game between two pictures.</param>
        /// <param name="hud">Whether the interface lies over the pictures. That takes much longer.</param>
        /// <param name="begins">Tells when the first picture is due.</param>
        public FilmStrip(string name, int every, bool hud, Func<RunSession, bool> begins)
        {
            Name = name;
            Hud = hud;
            _every = Mathf.Max(1, every);
            _begins = begins ?? throw new ArgumentNullException(nameof(begins));
            _sheet = new Color32[Width * Height];
            Array.Fill(_sheet, new Color32(23, 22, 63, 255));
        }

        /// <summary>Gets the name of the sheet.</summary>
        public string Name { get; }

        /// <summary>Gets whether the interface lies over the pictures.</summary>
        public bool Hud { get; }

        /// <summary>Gets whether all pictures are there.</summary>
        public bool Full => _taken == Pictures;

        /// <summary>Gets whether it has begun.</summary>
        public bool Begun => _taken > 0;

        private static int Width => Columns * (CellWidth + Gap) - Gap;

        private static int Height => Rows * (CellHeight + Gap) - Gap;

        /// <summary>Tells whether a picture is due.</summary>
        /// <param name="session">The running game.</param>
        /// <returns>True when <see cref="Add"/> should be called in this frame.</returns>
        public bool IsDue(RunSession session)
        {
            // A game loaded again counts its steps from 0; a series does not go on in it.
            return !Full && (Begun ? session.Step >= _next && session.Step >= _first : _begins(session));
        }

        /// <summary>Lays a picture on the sheet, made smaller.</summary>
        /// <param name="still">The picture. Its shape should be 20:9.</param>
        /// <param name="step">Step of the game.</param>
        public void Add(Still still, int step)
        {
            _first = Begun ? _first : step;
            _next = step + _every;
            int left = _taken % Columns * (CellWidth + Gap);
            int bottom = (Rows - 1 - _taken / Columns) * (CellHeight + Gap);
            int across = Mathf.Max(1, still.Width / CellWidth);
            int up = Mathf.Max(1, still.Height / CellHeight);
            for (int y = 0; y < CellHeight; y++)
            {
                for (int x = 0; x < CellWidth; x++)
                {
                    _sheet[(bottom + y) * Width + left + x] = Mean(still, x * still.Width / CellWidth, y * still.Height / CellHeight, across, up);
                }
            }

            _taken++;
        }

        /// <summary>Writes the sheet. Its name tells the time between two pictures.</summary>
        /// <param name="folder">Where to.</param>
        /// <returns>Full path of the sheet.</returns>
        public string Save(string folder)
        {
            string between = Mathf.RoundToInt(1000f * _every * WorldStage.Dt).ToString(CultureInfo.InvariantCulture);
            string path = System.IO.Path.Combine(folder, "series-" + Name + "-every-" + between + "ms.jpg");
            new Still(Width, Height, _sheet).Save(path);
            return path;
        }

        private static Color32 Mean(Still still, int left, int bottom, int across, int up)
        {
            int r = 0, g = 0, b = 0;
            for (int y = 0; y < up; y++)
            {
                for (int x = 0; x < across; x++)
                {
                    Color32 pixel = still.At(left + x, bottom + y);
                    r += pixel.r;
                    g += pixel.g;
                    b += pixel.b;
                }
            }

            int count = across * up;
            return new Color32((byte)(r / count), (byte)(g / count), (byte)(b / count), 255);
        }
    }
}
