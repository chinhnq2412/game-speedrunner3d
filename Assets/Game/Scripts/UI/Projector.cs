using SpeedRunner.Contracts;

namespace SpeedRunner.UI
{
    /// <summary>Turns world points into canvas points from the top left. The game's map counts from the bottom.</summary>
    internal sealed class Projector
    {
        /// <summary>The camera of the game, null until the game gives it.</summary>
        public IScreenMap Screen { get; set; }

        /// <summary>Projects a world point.</summary>
        /// <param name="point">World point.</param>
        /// <param name="up">Metres above it.</param>
        /// <returns>The point; not visible behind the camera or without a camera.</returns>
        public ScreenPoint At(in V3 point, float up = 0f)
        {
            var lifted = new V3(point.X, point.Y + up, point.Z);
            return Screen != null && Screen.TryProject(lifted, out float x, out float y, out float scale)
                ? new ScreenPoint(x, HudLayout.Height - y, scale)
                : default;
        }
    }
}
