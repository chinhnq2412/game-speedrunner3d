using System;
using System.Collections;
using GameFactory.Core;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// World.unity moved by hand, one fixed step and one picture at a time, for tests and captures. The stick and the jump button go
    /// the way of the fingers, through the input hub. Nothing here decides anything: it presses, waits and looks.
    /// </summary>
    public sealed class WorldStage : IStepProgram, IDisposable
    {
        /// <summary>Path of the scene. It is in the build list.</summary>
        public const string ScenePath = "Assets/Game/Scenes/World.unity";

        /// <summary>Length of a step in seconds.</summary>
        public const float Dt = RunSession.Dt;

        // Name of the tyres of zone 3 in the scene (WorldBuilder); the ramp of zone 9 has its own.
        private const string HillTyres = "Tyres";
        private const float LoadSeconds = 60f;
        private const float InsideGate = 0.5f;

        private readonly ScriptedInputSource _fingers = new ScriptedInputSource();
        private Vector2 _way;
        private bool _wayOfCamera;
        private bool _jump;

        private WorldStage(ServiceRegistry services, RunSession session)
        {
            Services = services;
            Session = session;
            Hub = services.Resolve<PlayerInputHub>();
            View = UnityEngine.Object.FindFirstObjectByType<SpeedCamera>();
            Floor = UnityEngine.Object.FindFirstObjectByType<KeyFloor>();
            Snow = UnityEngine.Object.FindFirstObjectByType<SnowKick>();
            Tavi = UnityEngine.Object.FindFirstObjectByType<TaviView>();
            Crew = UnityEngine.Object.FindFirstObjectByType<CrewView3D>();
            Klonk = UnityEngine.Object.FindFirstObjectByType<KlonkView>();
            Tyres = Array.Find(UnityEngine.Object.FindObjectsByType<TyreView>(FindObjectsSortMode.None), tyres => tyres.name == HillTyres);
            PosePerPicture();
        }

        /// <summary>Raised after every fixed step that this stage has made.</summary>
        public event Action Stepped;

        /// <summary>All services of the game.</summary>
        public ServiceRegistry Services { get; }

        /// <summary>The session.</summary>
        public RunSession Session { get; }

        /// <summary>The input hub.</summary>
        public PlayerInputHub Hub { get; }

        /// <summary>The player camera.</summary>
        public SpeedCamera View { get; }

        /// <summary>The key floor.</summary>
        public KeyFloor Floor { get; }

        /// <summary>The snow.</summary>
        public SnowKick Snow { get; }

        /// <summary>Tavi as he is drawn.</summary>
        public TaviView Tavi { get; }

        /// <summary>The co-players as they are drawn.</summary>
        public CrewView3D Crew { get; }

        /// <summary>Klonk as he is drawn.</summary>
        public KlonkView Klonk { get; }

        /// <summary>The tyres of Tumble Hill as they are drawn, with their bands and warn tabs.</summary>
        public TyreView Tyres { get; }

        /// <summary>Speed level that is set again before every step; below 0 the level grows as in the game.</summary>
        public int HeldLevel { get; set; } = -1;

        /// <summary>Whether a picture follows every step. Turn it off for long runs in which nobody looks.</summary>
        public bool Draws { get; set; } = true;

        /// <summary>Seconds that the interface has counted during the pictures of this stage. It uses the clock of the engine, not that of the game.</summary>
        public float InterfaceSeconds { get; private set; }

        /// <summary>Speed of Tavi on the map in m/s.</summary>
        public float Speed
        {
            get
            {
                V3 velocity = Session.Tavi.Velocity;
                return Mathf.Sqrt(velocity.X * velocity.X + velocity.Z * velocity.Z);
            }
        }

        /// <summary>Loads the scene and waits until the title screen is on. Move the enumerator to its end, one item a frame.</summary>
        /// <param name="saveFolder">Folder of the saved game; an empty one begins a new game.</param>
        /// <param name="ready">Gets the running session.</param>
        /// <returns>The coroutine.</returns>
        /// <exception cref="InvalidOperationException">The game did not start.</exception>
        public static IEnumerator Load(string saveFolder, Action<ServiceRegistry, RunSession> ready)
        {
            GameModule.SaveFolder = saveFolder;
            AsyncOperation load = SceneManager.LoadSceneAsync(ScenePath, LoadSceneMode.Single);
            if (load == null)
            {
                throw new InvalidOperationException(ScenePath + " is not in the build list");
            }

            while (!load.isDone)
            {
                yield return null;
            }

            float limit = Time.realtimeSinceStartup + LoadSeconds;
            GameModule game = UnityEngine.Object.FindFirstObjectByType<GameModule>();
            if (game == null)
            {
                throw new InvalidOperationException(ScenePath + " has no GameModule: build it with WorldBuilder.BuildWorld");
            }

            while (!game.IsReady)
            {
                if (game.Failure != null)
                {
                    throw new InvalidOperationException("the game failed to start: " + game.Failure.Message, game.Failure);
                }

                if (Time.realtimeSinceStartup > limit)
                {
                    throw new InvalidOperationException("the game did not start within " + LoadSeconds + " s");
                }

                yield return null;
            }

            ServiceRegistry services = KitBootstrapper.CurrentServices;
            ready(services, services.Resolve<RunSession>());
        }

        /// <summary>Takes the game over from the engine: from now on nothing moves but by this stage.</summary>
        /// <param name="services">The services of the loaded scene.</param>
        /// <param name="session">Its session.</param>
        /// <param name="atHome">True to stay on the title screen; else the stage answers it with RUN, and Tavi stands in the hall.</param>
        /// <returns>The stage. Dispose of it to give the game back.</returns>
        public static WorldStage TakeOver(ServiceRegistry services, RunSession session, bool atHome = false)
        {
            if (!atHome)
            {
                session.Command(UiCommand.LeaveHome, 0);
            }

            var stage = new WorldStage(services, session);
            session.Manual = true;
            stage._fingers.Program = stage;
            stage.Hub.SetOverride(stage._fingers);
            return stage;
        }

        /// <summary>
        /// Lets every body of the scene take its present pose in every picture. Without it the engine may show the pose of the frame
        /// before, because it works the bones out once a frame and pictures are taken in between.
        /// </summary>
        public static void PosePerPicture()
        {
            foreach (SkinnedMeshRenderer body in UnityEngine.Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                body.forceMatrixRecalculationPerRender = true;
            }
        }

        /// <summary>Gives the steps and the fingers back.</summary>
        public void Dispose()
        {
            if (Session != null)
            {
                Session.Manual = false;
                Hub.SetOverride(Services.Resolve<GameInput>());
            }
        }

        /// <inheritdoc/>
        public void BeforeStep(ScriptedInputSource input, int step)
        {
            Vector2 stick = _way;
            if (!_wayOfCamera && _way != Vector2.zero)
            {
                RunPilot.ToStick(_way.x, _way.y, Session.ViewYaw, out float x, out float y);
                stick = new Vector2(x, y);
            }

            input.Move = stick;
            if (_jump)
            {
                input.PressJump();
                _jump = false;
            }
        }

        /// <summary>Holds the stick so that Tavi runs in a direction of the world, whatever the camera does.</summary>
        /// <param name="yaw">Direction in degrees, 0 along the road, 90 to the right.</param>
        /// <param name="share">How far the stick is pushed, 0 to 1.</param>
        public void Head(float yaw, float share = 1f)
        {
            _way = share * new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
            _wayOfCamera = false;
        }

        /// <summary>Holds the stick as a thumb does, relative to the camera.</summary>
        /// <param name="x">To the right.</param>
        /// <param name="y">Up.</param>
        public void Stick(float x, float y)
        {
            _way = new Vector2(x, y);
            _wayOfCamera = true;
        }

        /// <summary>Lets go of the stick and of the jump button.</summary>
        public void LetGo()
        {
            _way = Vector2.zero;
            _jump = false;
            _fingers.ReleaseJump();
        }

        /// <summary>Presses the jump button in the next step and keeps it down until <see cref="LetGo"/> or <see cref="ReleaseJump"/>.</summary>
        public void Jump()
        {
            _jump = true;
        }

        /// <summary>Lets go of the jump button only.</summary>
        public void ReleaseJump()
        {
            _fingers.ReleaseJump();
        }

        /// <summary>Does in the next step what a pilot answered.</summary>
        /// <param name="input">Stick in world axes, and the button.</param>
        public void Follow(in RunnerInput input)
        {
            _way = new Vector2(input.MoveX, input.MoveZ);
            _wayOfCamera = false;
            if (input.JumpPressed)
            {
                Jump();
            }
            else if (!input.JumpHeld)
            {
                ReleaseJump();
            }
        }

        /// <summary>Makes a pilot that sees the dangers of all zones and knows Tavi's level. Call Begin before a run.</summary>
        /// <returns>A new pilot.</returns>
        public RunPilot Pilot()
        {
            return new RunPilot(Session.Course, Session.Clocks, () => Session.Motion.Level);
        }

        /// <summary>Lets a pilot play until something holds.</summary>
        /// <param name="pilot">The pilot.</param>
        /// <param name="holds">Asked after every step.</param>
        /// <param name="seconds">Most seconds of the game.</param>
        /// <returns>The seconds it took, or -1 when it never held.</returns>
        public float Drive(RunPilot pilot, Func<bool> holds, float seconds)
        {
            int most = Mathf.RoundToInt(seconds / Dt);
            for (int i = 1; i <= most; i++)
            {
                Follow(pilot.Next(Session.Tavi, Session.Danger, Dt));
                Step();
                if (holds())
                {
                    return i * Dt;
                }
            }

            return -1f;
        }

        /// <summary>Turns the camera as a finger does.</summary>
        /// <param name="degrees">x clockwise, y up.</param>
        public void Look(Vector2 degrees)
        {
            _fingers.AddLook(degrees);
        }

        /// <summary>Sets the speed level at once, also downwards. No button of the game can do that.</summary>
        /// <param name="level">Level 0 to 52.</param>
        public void SetLevel(int level)
        {
            ((ProgressService)Session.Progress).SetLevel(level);
        }

        /// <summary>Pays Medals and clears zones as a bank does, without the way there. No button of the game can do that.</summary>
        /// <param name="medals">The prize.</param>
        /// <param name="lastClearedZone">1 to 9, or 0.</param>
        public void Reward(int medals, int lastClearedZone)
        {
            var progress = (ProgressService)Session.Progress;
            progress.StartRun(0);
            progress.EndRun(medals, lastClearedZone, null, true, true);
        }

        /// <summary>Gives Tavi a trail, with the Medals for it and for those before it.</summary>
        /// <param name="trail">1 to 6.</param>
        public void WearTrail(int trail)
        {
            for (int next = Session.Progress.Current.trails + 1; next <= trail; next++)
            {
                Reward(GearTable.TrailPrice(next), 0);
                Session.Progress.TryBuyTrail(next);
            }

            Session.Progress.WearTrail(trail);
        }

        /// <summary>Makes fixed steps.</summary>
        /// <param name="count">How many.</param>
        public void Step(int count = 1)
        {
            for (int i = 0; i < count; i++)
            {
                if (HeldLevel >= 0)
                {
                    SetLevel(HeldLevel);
                }

                Session.Advance();
                if (Draws)
                {
                    Draw(Dt);
                }

                Stepped?.Invoke();
            }
        }

        /// <summary>Shows a picture without a step.</summary>
        /// <param name="dt">Seconds since the last one; 0 changes nothing that moves by itself.</param>
        public void Draw(float dt = 0f)
        {
            Session.Present(dt);
            InterfaceSeconds += UiClock.Dt;
        }

        /// <summary>Makes the steps of a stretch of time.</summary>
        /// <param name="seconds">Seconds of the game.</param>
        public void Run(float seconds)
        {
            Step(Mathf.RoundToInt(seconds / Dt));
        }

        /// <summary>Makes steps until something holds.</summary>
        /// <param name="holds">Asked after every step.</param>
        /// <param name="seconds">Most seconds of the game.</param>
        /// <returns>The seconds it took, or -1 when it never held.</returns>
        public float RunUntil(Func<bool> holds, float seconds)
        {
            int most = Mathf.RoundToInt(seconds / Dt);
            for (int i = 1; i <= most; i++)
            {
                Step();
                if (holds())
                {
                    return i * Dt;
                }
            }

            return -1f;
        }

        /// <summary>
        /// Brings Tavi to a place of this build the short way: from the hall through every gate line on the way, each in one step, so
        /// that the rules, the crew and the light have been told as in a run. He stands there at rest, looking along the road.
        /// </summary>
        /// <param name="area">The hall or an area of the road up to the plaza whose gate is shut.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across, plus on the left.</param>
        /// <param name="yaw">Heading in degrees.</param>
        public void Enter(AreaId area, float m, float u = 0f, float yaw = 0f)
        {
            LetGo();
            Session.OpenHall(RunSession.RunSpawn);
            for (AreaId next = AreaId.Zone1; next <= area; next++)
            {
                Put(next, InsideGate, 0f, 0f);
                Step();
                if (CourseMap.IsPlaza(next) && area > next)
                {
                    // Behind the Go gate the rules open the next zone.
                    GoData go = Session.Course.Data(next).go;
                    Put(next, go.lineM + 0.1f, go.u, 0f);
                    Step();
                }
            }

            Put(area, m, u, yaw);
            Step();
            Cut();
        }

        /// <summary>Puts Tavi somewhere without telling anybody.</summary>
        /// <param name="area">Area of the place.</param>
        /// <param name="m">Along the road.</param>
        /// <param name="u">Across, plus on the left.</param>
        /// <param name="yaw">Heading in degrees.</param>
        public void Put(AreaId area, float m, float u, float yaw)
        {
            Session.Motion.Place(Session.Course.ToWorld(area, m, u), yaw);
        }

        /// <summary>Lets the camera come to rest behind Tavi without a step of the game: it is smooth and would still be on its way.</summary>
        public void Cut()
        {
            View.Cut(Session.Tavi, new CameraCues { OnPlaza = false });
            Draw();
        }
    }
}
