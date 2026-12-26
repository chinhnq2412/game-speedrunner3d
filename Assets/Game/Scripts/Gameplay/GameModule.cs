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
        [Tooltip("hall, zone1, plaza, zone2 and zone3 of Data/Areas, in any order.")]
        [SerializeField] private TextAsset[] _areaFiles = Array.Empty<TextAsset>();
        [Tooltip("The five files of Data/Keys, in any order.")]
        [SerializeField] private TextAsset[] _keyFiles = Array.Empty<TextAsset>();
        [Tooltip("Data/Crew/crew.json.")]
        [SerializeField] private TextAsset _crewFile;
        [SerializeField] private FloorArt _art;
        [SerializeField] private SnowTuning _snowTuning;

        [Header("Scene")]
        [SerializeField] private RunSession _session;
        [SerializeField] private KeyFloor _floor;
        [SerializeField] private SnowKick _snow;
        [SerializeField] private FootShades _shades;
        [SerializeField] private AreaStreamer _areas;
        [SerializeField] private SpeedCamera _view;
        [SerializeField] private TaviView _tavi;
        [SerializeField] private CrewView3D _crew;
        [SerializeField] private KlonkView _klonk;

        private List<AreaData> _data;
        private SessionParts _parts;

        /// <summary>Gets or sets a folder for the saved game instead of the app's own one. For tests; null is the normal place.</summary>
        public static string SaveFolder { get; set; }

        /// <summary>Gets whether the saved game is loaded and Tavi has control.</summary>
        public bool IsReady { get; private set; }

        /// <summary>Gets why the start failed, or null.</summary>
        public Exception Failure { get; private set; }

        /// <summary>Sets the data. For the builder of the scene and for tests.</summary>
        /// <param name="areaFiles">The five area files.</param>
        /// <param name="keyFiles">The five key files.</param>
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
        /// <param name="shades">The shades below the feet.</param>
        /// <param name="areas">Light and scenery.</param>
        /// <param name="view">The camera.</param>
        /// <param name="tavi">Tavi.</param>
        /// <param name="crew">The co-players.</param>
        /// <param name="klonk">Klonk.</param>
        public void SetScene(RunSession session, KeyFloor floor, SnowKick snow, FootShades shades, AreaStreamer areas, SpeedCamera view,
            TaviView tavi, CrewView3D crew, KlonkView klonk)
        {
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

        /// <inheritdoc/>
        public void ConfigureServices(ServiceRegistry services)
        {
            CheckReferences();
            _data = AreaFiles.ReadAreas(_areaFiles);
            var course = new CourseMap(_data);
            var progress = new ProgressService(UnitySaveStorage.Create<ProgressData>(ProgressService.SchemaId, ProgressService.SchemaVersion, SaveFolder));
            var klonk = new KlonkClock(course.Data(AreaId.Zone2), course);
            var dangers = new DangerClock[] { klonk };
            PlayerInputHub hub = services.Resolve<PlayerInputHub>();
            IGameUi gameUi = services.Resolve<IGameUi>();
            var touch = new TouchControls(hub.Numbers);
            _parts = new SessionParts
            {
                Course = course,
                Dangers = dangers,
                Klonk = klonk,
                Crew = new CrewDirector(JsonUtility.FromJson<CrewData>(_crewFile.text), course, () => progress.Current, dangers),
                Progress = progress,
                Input = hub,
                Devices = new GameInput(touch, hub.Numbers, services.Resolve<KitTuning>().Look, hub.Actions, gameUi),
                Touch = touch,
                Interface = gameUi,
                Sounds = new SoundBoard(services.Resolve<IAudioService>(), () => progress.Current),
                Floor = _floor,
                Snow = _snow,
                SnowNumbers = _snowTuning,
                Shades = _shades,
                Areas = _areas,
                View = _view,
                TaviView = _tavi,
                CrewView = _crew,
                KlonkView = _klonk
            };
            services.Register<IProgressService>(progress);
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
            _shades.Connect(_art);
            _areas.Prepare(palette, _parts.Course);
            _view.Prepare();
            var bays = new SpinBays(_parts.Course.Data(AreaId.Hall));
            _tavi.Prepare(palette, bays);
            _crew.Prepare(palette, bays);
            _klonk.Prepare(palette, _parts.Course.Data(AreaId.Zone2), _parts.Course);
            _parts.Interface.Bind(_view);
            _parts.Input.SetOverride(_parts.Devices);
            _session.Connect(_parts);
            LoadAndPlay();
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
            UnityEngine.Object[] needed = { _crewFile, _art, _snowTuning, _session, _floor, _snow, _shades, _areas, _view, _tavi, _crew, _klonk };
            int missing = Array.FindIndex(needed, item => item == null);
            if (missing >= 0)
            {
                string[] names = { "crew file", "floor art", "snow tuning", "session", "key floor", "snow", "shades", "area streamer", "camera", "Tavi", "crew", "Klonk" };
                throw new MissingReferenceException("GameModule has no " + names[missing] + ".");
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
