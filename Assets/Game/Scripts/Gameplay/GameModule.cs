using System;
using System.Collections.Generic;
using GameFactory.Core;
using GameFactory.Core.Unity;
using GameFactory.GameKit.Domain;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// Puts the game together: reads the data, registers the services of this assembly, builds floor and snow, loads the saved game
    /// and starts the session. The last module in the list of the kit's bootstrapper, behind the interface.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GameModule : MonoBehaviour, IKitModule
    {
        [Header("Data")]
        [Tooltip("hall, plaza, zone1 to zone9 and crown of Data/Areas, in any order.")]
        [SerializeField] private TextAsset[] _areaFiles = Array.Empty<TextAsset>();
        [Tooltip("The twelve files of Data/Keys, in any order.")]
        [SerializeField] private TextAsset[] _keyFiles = Array.Empty<TextAsset>();
        [Tooltip("Data/Crew/crew.json.")]
        [SerializeField] private TextAsset _crewFile;
        [SerializeField] private FloorArt _art;
        [SerializeField] private SnowTuning _snowTuning;

        [Header("Scene")]
        [SerializeField] private RunSession _session;
        [SerializeField] private KeyFloor _floor;
        [SerializeField] private SnowKick _snow;
        [SerializeField] private RunnerTrails _trails;
        [SerializeField] private FootShades _shades;
        [SerializeField] private AreaStreamer _areas;
        [SerializeField] private SpeedCamera _view;
        [SerializeField] private TaviView _tavi;
        [SerializeField] private CrewView3D _crew;
        [SerializeField] private KlonkView _klonk;
        [SerializeField] private TyreView _tyres;
        [SerializeField] private ZoneView[] _zones = Array.Empty<ZoneView>();
        [SerializeField] private LoopPlayer _loops;
        [Tooltip("The tyres of the ramp in zone 9. Empty while the road ends before it, as the finish.")]
        [SerializeField] private TyreView _ramp;
        [SerializeField] private FinishView _finish;

        private List<AreaData> _data;
        private SessionParts _parts;

        /// <summary>Gets or sets a folder for the saved game instead of the app's own one. For tests; null is the normal place.</summary>
        public static string SaveFolder { get; set; }

        /// <summary>Gets whether the saved game is loaded and Tavi has control.</summary>
        public bool IsReady { get; private set; }

        /// <summary>Gets why the start failed, or null.</summary>
        public Exception Failure { get; private set; }

        /// <summary>Sets the data. For the builder of the scene and for tests.</summary>
        /// <param name="areaFiles">The twelve area files.</param>
        /// <param name="keyFiles">The twelve key files.</param>
        /// <param name="crewFile">crew.json.</param>
        /// <param name="art">Materials and colours of the floor.</param>
        /// <param name="snowTuning">Numbers of the snow.</param>
        public void SetData(TextAsset[] areaFiles, TextAsset[] keyFiles, TextAsset crewFile, FloorArt art, SnowTuning snowTuning)
        {
            _areaFiles = areaFiles;
            _keyFiles = keyFiles;
            _crewFile = crewFile;
            _art = art;
            _snowTuning = snowTuning;
        }

        /// <summary>Sets the parts of the scene. For the builder of the scene and for tests.</summary>
        /// <param name="session">The session.</param>
        /// <param name="floor">The key floor.</param>
        /// <param name="snow">The snow.</param>
        /// <param name="trails">The trails behind the runners.</param>
        /// <param name="shades">The shades below the feet.</param>
        /// <param name="areas">Light and scenery.</param>
        /// <param name="view">The camera.</param>
        /// <param name="tavi">Tavi.</param>
        /// <param name="crew">The co-players.</param>
        /// <param name="klonk">Klonk.</param>
        /// <param name="tyres">The tyres.</param>
        /// <param name="zones">What the zones from 4 on show of their dangers.</param>
        /// <param name="loops">The music and the machines.</param>
        public void SetScene(RunSession session, KeyFloor floor, SnowKick snow, RunnerTrails trails, FootShades shades, AreaStreamer areas, SpeedCamera view,
            TaviView tavi, CrewView3D crew, KlonkView klonk, TyreView tyres, ZoneView[] zones, LoopPlayer loops)
        {
            _loops = loops;
            _zones = zones;
            _trails = trails;
            _tyres = tyres;
            _session = session;
            _floor = floor;
            _snow = snow;
            _shades = shades;
            _areas = areas;
            _view = view;
            _tavi = tavi;
            _crew = crew;
            _klonk = klonk;
        }

        /// <summary>Sets what only a road up to the Crown has. For the builder of the scene and for tests.</summary>
        /// <param name="ramp">The tyres of the ramp in zone 9, or null.</param>
        /// <param name="finish">The finish of the game, or null.</param>
        public void SetEnd(TyreView ramp, FinishView finish)
        {
            _ramp = ramp;
            _finish = finish;
        }

        /// <inheritdoc/>
        public void ConfigureServices(ServiceRegistry services)
        {
            CheckReferences();
            _data = AreaFiles.ReadAreas(_areaFiles);
            var course = new CourseMap(_data);
            var progress = new ProgressService(UnitySaveStorage.Create<ProgressData>(ProgressService.SchemaId, ProgressService.SchemaVersion, SaveFolder),
                PlayTestMode.Chosen);
            var klonk = new KlonkClock(course.Data(AreaId.Zone2), course);
            var tyres = new TyreClock(course.Data(AreaId.Zone3), course);

            // Zone 9 has one of each kind once more, and Klonk's chase: none of them while the road ends before it.
            List<DangerClock> last = DangerClocks.OfZone(course, Road.ZoneCount);
            var ramp = last.Find(danger => danger is TyreClock) as TyreClock;
            if (ramp != null && (_ramp == null || _finish == null))
            {
                throw new MissingReferenceException("GameModule has no tyres for the ramp of zone 9 or no finish. Build the world again.");
            }

            var all = new List<DangerClock> { klonk, tyres, new WindClock(course.Data(AreaId.Zone4), course), new PressClock(course.Data(AreaId.Zone5), course),
                new BeltClock(course.Data(AreaId.Zone6), course), new FadeClock(course.Data(AreaId.Zone7), course),
                new SwingClock(course.Data(AreaId.Zone8), course) };
            all.AddRange(last);
            DangerClock[] dangers = all.ToArray();
            PlayerInputHub hub = services.Resolve<PlayerInputHub>();
            IGameUi gameUi = services.Resolve<IGameUi>();

            // Large buttons change these numbers for this player, so they are a copy and not the project's own.
            InputNumbers sizes = ThumbControls.Copy(hub.Numbers);
            var touch = new TouchControls(sizes);
            _parts = new SessionParts
            {
                Course = course,
                Dangers = dangers,
                Klonk = klonk,
                Tyres = tyres,
                RampTyres = ramp,
                Crew = new CrewDirector(JsonUtility.FromJson<CrewData>(_crewFile.text), course, () => progress.Current, dangers),
                Progress = progress,
                Input = hub,
                Devices = new GameInput(touch, sizes, services.Resolve<KitTuning>().Look, hub.Actions, gameUi, () => progress.Current),
                Touch = touch,
                Interface = gameUi,
                Sounds = new SoundBoard(services.Resolve<IAudioService>(), () => progress.Current),
                Loops = _loops,
                Haptics = new Haptics(PhoneMotor.Find(), () => progress.Current),
                Floor = _floor,
                Snow = _snow,
                SnowNumbers = _snowTuning,
                Trails = _trails,
                Shades = _shades,
                Areas = _areas,
                View = _view,
                TaviView = _tavi,
                CrewView = _crew,
                KlonkView = _klonk,
                TyreView = _tyres,
                RampView = ramp != null ? _ramp : null,
                ZoneViews = _zones,
                Finish = ramp != null ? _finish : null
            };
            services.Register<IProgressService>(progress);
            if (PlayTestMode.Offered)
            {
                services.Register<IPlayTest>(new PlayTestMode(progress), ServiceOwnership.Owned);
            }

            services.Register(touch);
            services.Register(_parts.Devices);
            services.Register<IKeyFloor>(_floor);
            services.Register<ISnowKick>(_snow);
            services.Register<ICrewDirector>(_parts.Crew);
            services.Register(_session);
        }

        /// <inheritdoc/>
        public void Begin(GameBootstrapper scope)
        {
            PaletteData palette = _art.ReadPalette();
            _floor.Art = _art;
            _floor.Load(_data, AreaFiles.ReadKeys(_keyFiles));
            _snow.Connect(_art, _snowTuning, _floor);
            _trails.Prepare(palette, CrewRoster.Count + 1, _parts.Course);
            _shades.Connect(_art);
            _areas.Prepare(palette, _parts.Course);
            _view.Prepare(_parts.Course);
            var bays = new SpinBays(_parts.Course.Data(AreaId.Hall));
            _tavi.Prepare(palette, bays);
            _crew.Prepare(palette, bays);
            _klonk.Prepare(palette, _parts.Course.Data(AreaId.Zone2), _parts.Course);
            _tyres.Prepare(palette, _parts.Course.Data(AreaId.Zone3), _parts.Course);
            if (_parts.Finish != null)
            {
                _ramp.Prepare(palette, _parts.Course.Data(AreaId.Zone9), _parts.Course);
                _finish.Prepare(_parts.Course);
                _crew.Guests = new FinishGuests(_parts.Course);
            }

            foreach (ZoneView zone in _zones)
            {
                zone.Floor = _parts.Floor;
                zone.Prepare(palette, _parts.Course, _parts.Dangers);
                if (zone is BeaconView beacons)
                {
                    beacons.Effects = _parts.Finish != null ? _finish.Effects : null;
                }
            }

            _parts.Interface.Bind(_view);
            _parts.Input.SetOverride(_parts.Devices);
            _session.Connect(_parts);
            if (Application.isMobilePlatform)
            {
                // A computer is fast enough without both, and in the Editor every test sees the same picture.
                _session.WarmUp = MakeWarmUp();
                gameObject.AddComponent<PictureKeeper>().Connect(_session, _parts.Interface, new PictureRules());
            }

            LoadAndPlay();
        }

        /// <summary>Gives a new round of drawing everything once behind the title screen. A phone gets it at the start.</summary>
        /// <returns>The round, for <see cref="RunSession.WarmUp"/>.</returns>
        public PictureWarmUp MakeWarmUp()
        {
            // Root by root: a search through the scene leaves out what is made while the game runs, such as snow, rings and bands.
            var renderers = new List<Renderer>();
            foreach (GameObject root in gameObject.scene.GetRootGameObjects())
            {
                renderers.AddRange(root.GetComponentsInChildren<Renderer>(true));
            }

            return new PictureWarmUp(_parts, renderers);
        }

        // The first picture does not wait for the disk; the steps do.
        private async void LoadAndPlay()
        {
            try
            {
                await _parts.Progress.LoadAsync();
                if (this == null)
                {
                    return;
                }

                _parts.Input.SetActive(true);
                _session.Begin();
                IsReady = true;
            }
            catch (Exception error)
            {
                // Nobody awaits this method: the error is kept for the caller and shown in the console.
                Failure = error;
                Debug.LogException(error);
            }
        }

        private void CheckReferences()
        {
            UnityEngine.Object[] needed = { _crewFile, _art, _snowTuning, _session, _floor, _snow, _trails, _shades, _areas, _view, _tavi, _crew, _klonk, _tyres, _loops };
            int missing = Array.FindIndex(needed, item => item == null);
            if (missing >= 0)
            {
                string[] names = { "crew file", "floor art", "snow tuning", "session", "key floor", "snow", "trails", "shades", "area streamer", "camera", "Tavi", "crew", "Klonk", "tyres", "loops" };
                throw new MissingReferenceException("GameModule has no " + names[missing] + ".");
            }

            if (Array.IndexOf(_zones, null) >= 0)
            {
                throw new MissingReferenceException("GameModule has an empty place among the views of the zones.");
            }

            // Without its keys an area would have a floor one falls through, and nobody would be told why.
            if (_areaFiles.Length == 0 || _areaFiles.Length != _keyFiles.Length || Array.IndexOf(_areaFiles, null) >= 0 || Array.IndexOf(_keyFiles, null) >= 0)
            {
                throw new MissingReferenceException("GameModule has " + _areaFiles.Length + " area files and " + _keyFiles.Length + " key files; it needs one of each for every area, none empty.");
            }
        }

        private void OnDestroy()
        {
            if (_parts != null)
            {
                _parts.Devices.Dispose();
                _parts.Progress.Dispose();
            }
        }
    }
}
