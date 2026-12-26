using System;
using System.Collections.Generic;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The eight AI co-players as the player sees them. The director says who is where; this component draws them between two fixed
    /// steps, hides whoever comes too near to the camera, and gives the interface the same places for the labels.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class CrewView3D : MonoBehaviour
    {
        // The camera rule of AI_CO_PLAYERS.md section 7.
        private const float GoneWithin = 4f, SolidFrom = 7f;

        // Steps between the legs of two neighbours in the roster while they run in a Spin Ring: eight of them share the two steps of a stride.
        private const float RingApart = 0.25f;
        private const int Nobody = -1;

        [Tooltip("In the order of crew.json: Bax, Tabbo, Enta, Tilda, Uppa, Altie, Eski, Asti.")]
        [SerializeField] private RunnerAnimator[] _bodies = Array.Empty<RunnerAnimator>();
        [Tooltip("Spin Rings of the co-players; two of them train at the same time.")]
        [SerializeField] private SpinHoop[] _hoops = Array.Empty<SpinHoop>();

        private readonly RunnerTrack[] _tracks = new RunnerTrack[CrewRoster.Count];
        private readonly CrewView[] _shown = new CrewView[CrewRoster.Count];
        private readonly RunnerLook[] _looks = new RunnerLook[CrewRoster.Count];
        private int[] _ownerOf = Array.Empty<int>();
        private SpinBays _bays;

        /// <summary>Gets the co-players with their places in the last picture. The list lives as long as the component.</summary>
        public IReadOnlyList<CrewView> Shown => _shown;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="bodies">Eight models in roster order.</param>
        /// <param name="hoops">Spin Rings.</param>
        public void Configure(RunnerAnimator[] bodies, SpinHoop[] hoops)
        {
            _bodies = bodies;
            _hoops = hoops;
        }

        /// <summary>Gives the body of a co-player.</summary>
        /// <param name="id">Number in the roster.</param>
        /// <returns>Its body.</returns>
        public RunnerAnimator BodyOf(int id)
        {
            return _bodies[id];
        }

        /// <summary>Prepares the bodies. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="bays">The bays of the hall.</param>
        /// <exception cref="MissingReferenceException">A body is missing.</exception>
        public void Prepare(PaletteData palette, SpinBays bays)
        {
            _bays = bays;
            if (_bodies.Length != CrewRoster.Count || Array.Exists(_bodies, body => body == null))
            {
                throw new MissingReferenceException("CrewView3D needs the eight bodies in roster order.");
            }

            for (int id = 0; id < _bodies.Length; id++)
            {
                _tracks[id] = new RunnerTrack();
                _bodies[id].Prepare(false);
            }

            _ownerOf = new int[_hoops.Length];
            for (int i = 0; i < _hoops.Length; i++)
            {
                _ownerOf[i] = Nobody;
                _hoops[i].Prepare(palette);
            }
        }

        /// <summary>Starts at the places of the director without a way to them.</summary>
        /// <param name="crew">The director.</param>
        public void Cut(CrewDirector crew)
        {
            for (int id = 0; id < _tracks.Length; id++)
            {
                _tracks[id].Cut(crew.Crew[id].State);
            }
        }

        /// <summary>Takes a fixed step. Only call it in steps in which the director ticked.</summary>
        /// <param name="crew">The director.</param>
        /// <param name="dt">Length of the step in seconds.</param>
        public void Record(CrewDirector crew, float dt)
        {
            for (int id = 0; id < _tracks.Length; id++)
            {
                RunnerMotion motion = crew.MotionOf(id);
                _tracks[id].Record(crew.Crew[id].State, crew.StepsOf(id), motion.StepFraction, motion.RingTime, dt, id * RingApart);
            }
        }

        /// <summary>Lets a fixed step pass in which everybody holds still.</summary>
        public void Hold()
        {
            foreach (RunnerTrack track in _tracks)
            {
                track.Hold();
            }
        }

        /// <summary>Shows the crew in a picture.</summary>
        /// <param name="crew">The director.</param>
        /// <param name="share">Where the picture lies between the last two steps, 0 to 1.</param>
        /// <param name="eye">World point of the camera.</param>
        /// <param name="shades">The shades of this picture.</param>
        /// <param name="course">The ground.</param>
        /// <param name="dt">Seconds since the last picture; 0 holds everything.</param>
        public void Present(CrewDirector crew, float share, V3 eye, FootShades shades, ICourse course, float dt)
        {
            for (int id = 0; id < _bodies.Length; id++)
            {
                CrewView view = crew.Crew[id];
                if (view.Drawn)
                {
                    RunnerLook look = _tracks[id].Look(share, SpeedLadder.TopSpeed(crew.LevelOf(id)));
                    look.Crew = true;
                    look.Emote = view.Emote;
                    _looks[id] = look;
                    float ground = look.Feet.y;
                    look.Feet.y += _bays.RaiseAt(look.Feet) * OpenOf(id);
                    var away = new Vector3(look.Feet.x - eye.X, look.Feet.y - eye.Y, look.Feet.z - eye.Z);

                    // Steep in the middle: he is a pattern of dots for as short a way as the two distances allow.
                    float opacity = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(GoneWithin, SolidFrom, away.magnitude));
                    _bodies[id].Present(look, view.Rank, opacity, dt);
                    view.State.Feet = new V3(look.Feet.x, look.Feet.y, look.Feet.z);
                    view.Drawn = opacity > 0f;
                    if (view.Drawn)
                    {
                        look.Feet.y = ground;
                        look.AddShade(shades, course);
                    }
                }
                else
                {
                    _bodies[id].SetShown(false);
                }

                _shown[id] = view;
            }

            ShowHoops(dt);
        }

        private void ShowHoops(float dt)
        {
            for (int i = 0; i < _hoops.Length; i++)
            {
                if (!Turns(_ownerOf[i]) && _hoops[i].Open <= 0f)
                {
                    _ownerOf[i] = NextWithoutHoop();
                }

                int owner = _ownerOf[i];
                if (owner != Nobody)
                {
                    RunnerLook look = _looks[owner];
                    float raise = _bays.RaiseAt(look.Feet);
                    look.Feet.y += raise;
                    _hoops[i].Present(Turns(owner), look.RingTime, look.Feet, look.Yaw, look.TopSpeed, raise > 0f, dt);
                }
            }
        }

        // How far the Spin Ring of a co-player was open in the last picture.
        private float OpenOf(int id)
        {
            int hoop = Array.IndexOf(_ownerOf, id);
            return hoop < 0 ? 0f : _hoops[hoop].Open;
        }

        private int NextWithoutHoop()
        {
            for (int id = 0; id < _shown.Length; id++)
            {
                if (Turns(id) && Array.IndexOf(_ownerOf, id) < 0)
                {
                    return id;
                }
            }

            return Nobody;
        }

        private bool Turns(int id)
        {
            return id != Nobody && _shown[id].Drawn && _shown[id].State.Mode == RunnerMode.Ring;
        }
    }
}
