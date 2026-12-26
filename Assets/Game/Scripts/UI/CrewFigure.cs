using SpeedRunner.Contracts;

namespace SpeedRunner.UI
{
    /// <summary>A co-player as it stands in the picture, in canvas pixels from the top left.</summary>
    public struct CrewFigure
    {
        /// <summary>Number in the roster.</summary>
        public int Id;

        /// <summary>Middle of the figure, top of its head, and its height in the picture.</summary>
        public float X, Top, Tall;

        /// <summary>The most the place allows.</summary>
        public LabelKind Wanted;

        /// <summary>Emote that plays now, 0 for none.</summary>
        public int Emote;
    }

    /// <summary>A label that found its place.</summary>
    public struct CrewLabel
    {
        /// <summary>Number of the co-player in the roster.</summary>
        public int Id;

        /// <summary>Chip or Plate.</summary>
        public LabelKind Kind;

        /// <summary>The label without its frame.</summary>
        public UiRect Box;
    }
}
