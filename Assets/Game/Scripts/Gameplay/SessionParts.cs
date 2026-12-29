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

        /// <summary>All danger clocks, Klonk's first: he writes the first mark. An array and not an interface: a loop over an interface makes garbage in every step.</summary>
        public DangerClock[] Dangers;

        /// <summary>Klonk's clock.</summary>
        public KlonkClock Klonk;

        /// <summary>The clock of the tyres on Tyre Hill, and the one of the ramp in zone 9, or null while the road ends before it.</summary>
        public TyreClock Tyres, RampTyres;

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

        /// <summary>The music and the machines that hum without an end.</summary>
        public LoopPlayer Loops;

        /// <summary>The answers in the hand.</summary>
        public Haptics Haptics;

        /// <summary>The key floor.</summary>
        public KeyFloor Floor;

        /// <summary>The snow, and its numbers with the active set.</summary>
        public SnowKick Snow;

        /// <summary>Numbers of the snow.</summary>
        public SnowTuning SnowNumbers;

        /// <summary>The trails behind the runners.</summary>
        public RunnerTrails Trails;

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

        /// <summary>The tyres of Tyre Hill with their marks, and those of the ramp in zone 9, or null while the road ends before it.</summary>
        public TyreView TyreView, RampView;

        /// <summary>What the zones from 4 on show of their dangers, in the order of the road.</summary>
        public ZoneView[] ZoneViews;

        /// <summary>The finish of the game on the Crown, or null while the road ends before it.</summary>
        public FinishView Finish;

        /// <summary>Gives the tyres that roll in an area.</summary>
        /// <param name="area">Area.</param>
        /// <returns>Their clock, or null where none roll.</returns>
        public TyreClock TyresAt(AreaId area)
        {
            return area == AreaId.Zone3 ? Tyres : area == AreaId.Zone9 ? RampTyres : null;
        }
    }
}
