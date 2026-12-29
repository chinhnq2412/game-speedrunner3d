using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// What a zone behind the first three shows of its danger. The session treats all of them alike: a new danger is one more clock, one
    /// more view in the list of <see cref="GameModule"/>, and no new line in the session. Klonk and the tyres are older and have views of
    /// their own kind. A view reads its clock and decides nothing.
    /// </summary>
    public abstract class ZoneView : MonoBehaviour
    {
        [Tooltip("Number of the zone, written by the builder of the scene. Zone 9 has views of several dangers.")]
        [SerializeField] private int _zone;

        /// <summary>Gets the zone.</summary>
        public AreaId Area => Road.Zone(_zone);

        /// <summary>Gets or sets the floor, for a danger that moves its keys. Set it before <see cref="Prepare"/>.</summary>
        public IKeyFloor Floor { get; set; }

        /// <summary>Sets a value indicating whether its warn tabs have broader lines (setting "Clear dangers"). Most views have none. Set it after <see cref="Prepare"/>.</summary>
        public virtual bool ClearDangers
        {
            set
            {
            }
        }

        /// <summary>Gives the view its zone. For the builder of the scene and for tests.</summary>
        /// <param name="zone">Number of the zone.</param>
        protected void SetZone(int zone)
        {
            _zone = zone;
        }

        /// <summary>Gets everything ready. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="course">The road.</param>
        /// <param name="dangers">All danger clocks; the view finds its own.</param>
        public abstract void Prepare(PaletteData palette, CourseMap course, DangerClock[] dangers);

        /// <summary>Takes the co-players of this step, for a view that opens a door for them. It comes before <see cref="Record"/> and <see cref="Cut"/>.</summary>
        /// <param name="crew">The co-players.</param>
        public virtual void See(CrewDirector crew)
        {
        }

        /// <summary>Takes the rules of the run, for a view that shows something of them. It comes before <see cref="Record"/> and <see cref="Cut"/>.</summary>
        /// <param name="rules">The rules.</param>
        public virtual void See(RunRules rules)
        {
        }

        /// <summary>Starts at the state of the clock without a way to it.</summary>
        /// <param name="tavi">Tavi.</param>
        public abstract void Cut(in RunnerState tavi);

        /// <summary>Takes a fixed step.</summary>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="lessMotion">Setting: nothing moves that does not have to.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public abstract void Record(in RunnerState tavi, bool lessMotion, float dt);

        /// <summary>Lets a fixed step pass in which everything holds still.</summary>
        public abstract void Hold();

        /// <summary>Adds the soft shades of what walks on the road, for a danger with feet. It comes before <see cref="Present"/>.</summary>
        /// <param name="shades">The shades of this picture.</param>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        public virtual void AddShades(FootShades shades, float share)
        {
        }

        /// <summary>Shows a picture.</summary>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="eye">World point of the camera.</param>
        public abstract void Present(float share, V3 eye);

        /// <summary>Tells what the danger lets the player hear in this step. The session asks once a step, after the clocks have moved.</summary>
        /// <param name="tavi">Tavi after the step.</param>
        /// <param name="cue">The sound, its picture and its pulse.</param>
        /// <returns>False when nothing new is to be heard, as here.</returns>
        public virtual bool TryCue(in RunnerState tavi, out ZoneCue cue)
        {
            cue = default;
            return false;
        }
    }

    /// <summary>A warning sound of a zone with everything that belongs to it.</summary>
    public struct ZoneCue
    {
        /// <summary>One of the ids of <see cref="SoundBoard"/>.</summary>
        public string Sound;

        /// <summary>Its number in <see cref="SoundCaption"/> or <see cref="SessionEffects"/>.</summary>
        public int Caption;

        /// <summary>World point that it is about.</summary>
        public V3 At;

        /// <summary>How long it sounds at the usual pace.</summary>
        public float Seconds;

        /// <summary>Pace of the danger: a calm one sounds longer.</summary>
        public float Pace;

        /// <summary>How much quieter than recorded it sounds, for one that comes nearer: 0 as recorded, 1 silent.</summary>
        public float Softer;

        /// <summary>Something heavy lands there: snow flies up and the keys round it bounce.</summary>
        public bool Lands;

        /// <summary>The answer in the hand, or null for none.</summary>
        public HapticPulse? Pulse;
    }
}
