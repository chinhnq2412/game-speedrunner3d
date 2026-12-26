using GameFactory.GameKit.Domain;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Everything a session plays with, handed over once by <see cref="GameModule"/>. Nothing here is null while a session runs.
    /// </summary>
    public sealed class SessionParts
    {
        /// <summary>The road, and the dangers on it.</summary>
        public CourseMap Course;

        /// <summary>All danger clocks, Klonk's included. An array and not an interface: a loop over an interface makes garbage in every step.</summary>
        public DangerClock[] Dangers;

        /// <summary>Klonk's clock.</summary>
        public KlonkClock Klonk;

        /// <summary>The co-players.</summary>
        public CrewDirector Crew;

        /// <summary>The saved game.</summary>
        public ProgressService Progress;

        /// <summary>What the session reads: fingers, keys or a scripted player.</summary>
        public PlayerInputHub Input;

        /// <summary>Fingers and keys, to drop them at a pause.</summary>
        public GameInput Devices;

        /// <summary>Stick and jump button on the screen.</summary>
        public TouchControls Touch;

        /// <summary>The interface.</summary>
        public IGameUi Interface;

        /// <summary>The cues.</summary>
        public SoundBoard Sounds;

        /// <summary>The key floor.</summary>
        public KeyFloor Floor;

        /// <summary>The snow, and its numbers with the active set.</summary>
        public SnowKick Snow;

        /// <summary>Numbers of the snow.</summary>
        public SnowTuning SnowNumbers;

        /// <summary>The soft shades below the feet.</summary>
        public FootShades Shades;

        /// <summary>Light and scenery along the road.</summary>
        public AreaStreamer Areas;

        /// <summary>The camera.</summary>
        public SpeedCamera View;

        /// <summary>The bodies of Tavi, the crew and Klonk.</summary>
        public TaviView TaviView;

        /// <summary>The bodies of the co-players.</summary>
        public CrewView3D CrewView;

        /// <summary>Klonk with his marks.</summary>
        public KlonkView KlonkView;
    }
}
