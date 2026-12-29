using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using SpeedRunner.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Writes World.unity from the area files (UNITY_PLAN.md section 6.6, DevTools/world-wiring.md): the modules of the game and all
    /// their references, light, sky, camera, runners, and one root with scenery and flat colliders for each area of this build, which
    /// is also saved as a prefab. The scene and the assets are refilled in place, so their GUIDs stay, and none is ever deleted.
    /// </summary>
    /// <remarks>
    /// Key meshes, decks and snow are not saved: KeyFloor builds them at load. A model that has not arrived is a grey box; its name is
    /// logged and <see cref="Audit"/> lists it.
    /// </remarks>
    public static class WorldBuilder
    {
        /// <summary>Folder with one prefab for each area.</summary>
        public const string AreaFolder = "Assets/Game/Prefabs/Areas";

        /// <summary>Values of the camera that a person may turn.</summary>
        public const string CameraTuningPath = ProjectSetup.SettingsFolder + "/SR_CameraTuning.asset";

        /// <summary>Texts of the interface.</summary>
        public const string TextPath = "Assets/Game/Data/Text/text.json";

        /// <summary>The co-players.</summary>
        public const string CrewPath = "Assets/Game/Data/Crew/crew.json";

        /// <summary>Names of the objects that hold the modules and the views.</summary>
        internal const string BootstrapName = "Bootstrap", TaviName = "Tavi", CrewName = "Crew", CameraName = "Player Camera", FarName = "Horizon";

        // The tyres of zone 3 and those of the ramp in zone 9; Playtest finds the first ones by their name.
        internal const string TyresName = "Tyres", RampTyresName = "Ramp tyres";

        // Size of the Medal that floats over Tavi at the finish: about as wide as his head, as in concept 12.
        private const float WonMedalSize = 0.85f;

        private const string InputPath = "Assets/InputSystem_Actions.inputactions";
        private const float CapWidth = 0.34f;

        // The road that falls away.
        private const int FadeZone = 7;

        /// <summary>Builds and saves the scene. Safe to run more than once. Editor main thread only.</summary>
        public static void BuildWorld()
        {
            ArtFiles.Run("WorldBuilder.BuildWorld", BuildScene);
        }

        /// <summary>Path of the prefab of an area.</summary>
        /// <param name="area">The area.</param>
        /// <returns>Path from "Assets".</returns>
        public static string AreaPath(AreaId area)
        {
            return AreaFolder + "/SR_" + area + ".prefab";
        }

        /// <summary>Gives the areas of a build in the order of the road: the hall, and each zone that a runner can reach with what lies behind it.</summary>
        /// <param name="course">The course of the build.</param>
        /// <returns>The areas.</returns>
        internal static AreaId[] AreasOf(CourseMap course)
        {
            return Enumerable.Range(0, 1 + (2 * course.LastZone)).Select(number => (AreaId)number).ToArray();
        }

        private static void BuildScene()
        {
            // First the scene: opening it unloads every asset that nothing refers to yet.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            PrefabBuilder.BuildAll();
            PrefabBuilder.EnsureFolder(AreaFolder);
            List<AreaData> areas = AreaFiles.ReadAreas(FloorLabBuilder.AreaTexts());
            var course = new CourseMap(areas);
            FloorArt art = PrefabBuilder.Need<FloorArt>(ArtFiles.FloorArtPath);
            art.Check();
            PaletteData palette = art.ReadPalette();
            SnowTuning snowTuning = FloorLabBuilder.BuildTuning();
            Material solid = PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.VertexLit));

            var floor = New<KeyFloor>("Floor");
            floor.Art = art;
            var snow = New<SnowKick>("Snow");
            Assign(snow, "_art", art);
            Assign(snow, "_tuning", snowTuning);
            Assign(snow, "_floor", floor);
            var trails = New<RunnerTrails>("Trails");
            Assign(trails, "_solid", solid);
            var shades = New<FootShades>("Shades");
            Assign(shades, "_art", art);
            SpeedCamera view = BuildCamera();
            TaviView tavi = BuildTavi(solid);
            CrewView3D crew = BuildCrew(solid);
            KlonkView klonk = BuildKlonk();
            TyreView tyres = BuildTyres(TyresName);

            var scenery = new WorldScenery(course, areas, palette, solid);
            var colliders = new WorldColliders(course);
            var zones = new List<ZoneView>();
            AreaRoot[] roots = AreasOf(course).Select(area => BuildArea(area, scenery, colliders, course, palette, art, zones)).ToArray();
            tavi.SetBay(scenery.WaitingRing.ToArray());
            tavi.SetPrize(scenery.Prize.ToArray());
            var rack = tavi.gameObject.AddComponent<ShoeRack>();
            rack.Configure(tavi.GetComponentsInChildren<Renderer>(true).First(part => part.name == PrefabBuilder.Shoes), scenery.ShoeRows.ToArray());
            tavi.SetShoes(rack);
            Transform far = new GameObject(FarName).transform;
            scenery.BuildFar(far);
            AreaStreamer streamer = BuildLight(roots, far, palette, course.Data(AreaId.Hall));
            streamer.SetPairs(scenery.FarPairs);
            streamer.SetDynamo(scenery.DynamoLocked.ToArray(), scenery.DynamoUnlocked);
            tyres.SetShelters(scenery.Shelters.ToArray());
            TyreView ramp = null;
            FinishView finish = null;
            int end = Array.FindIndex(roots, root => root.Area == AreaId.Crown);
            if (end >= 0)
            {
                ramp = BuildTyres(RampTyresName);
                zones.Add(BuildChase(new GrandPlan(course).Seat.At));
                finish = BuildFinish(roots[end].Root.transform, art);
            }

            var host = new GameObject(BootstrapName);
            var loops = Child<LoopPlayer>("Loops", host.transform);
            loops.Configure(Sound("mus-hall"), Sound("mus-run"), Sound("sfx-spin-ring-loop"), Sound("sfx-tyre-roll-loop"), Sound("sfx-belt-hum-loop"),
                Array.Exists(roots, root => root.Area == AreaId.Zone9) ? Sound("mus-chase") : null);
            var session = BuildModules(host.transform, course.LastZone, art, snowTuning, out GameModule game);
            game.SetScene(session, floor, snow, trails, shades, streamer, view, tavi, crew, klonk, tyres, zones.ToArray(), loops);
            game.SetEnd(ramp, finish);
            Save(scene);
            Debug.Log("[SpeedRunner] world: " + ProjectSetup.WorldScenePath + ", areas " + roots.Length + ", props " + scenery.Count + ", batches " + scenery.Batches + ", colliders " + colliders.Count +
                      ", grey boxes " + scenery.GreyBoxes.Count + (scenery.GreyBoxes.Count > 0 ? ": " + string.Join(", ", scenery.GreyBoxes) : string.Empty));
        }

        // Writes a field of the scene file. Connect() of these components would also build their meshes, which belong to Play Mode.
        private static void Assign(Component target, string field, UnityEngine.Object value)
        {
            var data = new SerializedObject(target);
            SerializedProperty place = data.FindProperty(field) ?? throw new MissingFieldException(target.GetType().Name, field);
            place.objectReferenceValue = value;
            data.ApplyModifiedPropertiesWithoutUndo();
        }

        // The views of a zone lie below its root and are shown and hidden with it.
        private static AreaRoot BuildArea(AreaId area, WorldScenery scenery, WorldColliders colliders, CourseMap course, PaletteData palette, FloorArt art, List<ZoneView> zones)
        {
            var root = new GameObject(area.ToString());
            scenery.Build(area, root.transform);
            colliders.Build(area, root.transform);
            if (area != AreaId.Hall && area != AreaId.Crown && !Road.IsPlaza(area))
            {
                zones.AddRange(BuildViews(area, root.transform, scenery, course, palette, art));
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(root, AreaPath(area), InteractionMode.AutomatedAction, out bool saved);
            return saved ? new AreaRoot { Area = area, Root = root } : throw new IOException("could not save " + AreaPath(area));
        }

        // One view for each danger that a zone has in its data, asked for as in DangerClocks.OfZone. Tyres and Klonk are bodies of the scene.
        private static List<ZoneView> BuildViews(AreaId area, Transform root, WorldScenery scenery, CourseMap course, PaletteData palette, FloorArt art)
        {
            var views = new List<ZoneView>();
            AreaData zone = course.Data(area);
            if (zone.wind?.push?.Length > 0)
            {
                var wind = new WindMeshes(new AlleyPlan(course, area), palette);
                views.Add(wind.Build(root));
                Note(scenery, wind.Missing, wind.Small);
            }

            if (zone.press?.count > 0)
            {
                var presses = new PressMeshes(new PressPlan(course, area), palette);
                views.Add(presses.Build(root));
                Note(scenery, presses.Missing, presses.Small);
            }

            if (zone.belts?.blocks?.Length > 0)
            {
                var belts = new BeltMeshes(new BeltPlan(course, area), palette);
                views.Add(belts.Build(root));
                Note(scenery, belts.Missing, belts.Small);
            }

            if (zone.fade?.sections?.Length > 0)
            {
                views.Add(BuildFade(Road.NumberOf(area), root, course, art));
            }

            if (zone.swing?.groups?.Length > 0)
            {
                var swings = new SwingMeshes(new SwingPlan(course, area), palette);
                views.Add(swings.Build(root, art));
                Note(scenery, swings.Missing, swings.Small);
            }

            if (Beacons.Has(zone))
            {
                views.Add(GrandMeshes.Build(Road.NumberOf(area), new GrandPlan(course), palette, root));
            }

            return views;
        }

        private static void Note(WorldScenery scenery, IEnumerable<string> missing, IEnumerable<Renderer> small)
        {
            scenery.GreyBoxes.UnionWith(missing);
            scenery.HideFar(small);
        }

        // The keys that fall belong to the floor. Only the strip beside them is made here: it climbs with the road on its right, where nobody walks.
        // In zone 9 the runner knows it already.
        private static FadeView BuildFade(int zone, Transform parent, CourseMap course, FloorArt art)
        {
            var view = Child<FadeView>("Fade", parent);
            if (zone != FadeZone)
            {
                view.Configure(zone, null);
                return view;
            }

            var strip = Child<FadeStrip>("Strip", view.transform);
            V3 from = course.ToWorld(Road.Zone(FadeZone), FadeStrip.FromM, FadeStrip.SideU);
            V3 to = course.ToWorld(Road.Zone(FadeZone), FadeStrip.FromM + FadeStrip.Length, FadeStrip.SideU);
            var way = new Vector3(to.X - from.X, to.Y - from.Y, to.Z - from.Z);
            strip.transform.SetPositionAndRotation(new Vector3(from.X, from.Y, from.Z), Quaternion.LookRotation(way));
            strip.Art = art;
            view.Configure(zone, strip);
            return view;
        }

        private static Texture2D InterfacePicture(string file)
        {
            return PrefabBuilder.Need<Texture2D>(TextureRules.InterfaceFolder + "/" + file);
        }

        // Like a grey box: while the picture of a zone has not arrived, the one of the start screen stands in and the log says so.
        private static Texture2D ZonePicture(int zone)
        {
            string file = "ui-zone-" + zone + ".jpg";
            var picture = AssetDatabase.LoadAssetAtPath<Texture2D>(TextureRules.InterfaceFolder + "/" + file);
            if (picture == null)
            {
                Debug.LogWarning("[SpeedRunner] world: no " + file + ", ui-home.jpg stands in");
                picture = InterfacePicture("ui-home.jpg");
            }

            return picture;
        }

        private static AudioClip Sound(string name)
        {
            return PrefabBuilder.Need<AudioClip>(AudioRules.Folder + "/" + name + ".wav");
        }

        private static RunSession BuildModules(Transform host, int zones, FloorArt art, SnowTuning snowTuning, out GameModule game)
        {
            var sound = Child<AudioCueService>("Audio", host);
            sound.Configure(SoundLibrary.Build());
            var effects = Child<EffectsService>("Effects", host);
            var input = Child<PlayerInputHub>("Input", host);
            input.Configure(PrefabBuilder.Need<InputActionAsset>(InputPath));
            var ui = Child<UiModule>("Interface", host);
            ui.Configure(PrefabBuilder.Need<TextAsset>(TextPath));
            ui.SetPictures(new UiPictures
            {
                home = InterfacePicture("ui-home.jpg"),
                map = InterfacePicture("ui-map.jpg"),
                sneakers = InterfacePicture("ui-sneakers.png"),
                runner = InterfacePicture("ui-runner.png"),
                zones = Enumerable.Range(1, zones).Select(ZonePicture).ToArray(),
            });
            ui.SetSigns(UnityEngine.Object.FindObjectsByType<WorldSign>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            game = Child<GameModule>("Game", host);
            game.SetData(FloorLabBuilder.AreaTexts(), FloorLabBuilder.KeyTexts(), PrefabBuilder.Need<TextAsset>(CrewPath), art, snowTuning);
            if (!game.TryGetComponent(out RunSession session))
            {
                session = game.gameObject.AddComponent<RunSession>();
            }

            // The bootstrapper composes the modules in this order; it comes last, so that nothing awakes half made.
            host.gameObject.AddComponent<KitBootstrapper>().Configure(ProjectSetup.ApplyKitTuning(), new MonoBehaviour[] { sound, effects, input, ui, game });
            return session;
        }

        private static AreaStreamer BuildLight(AreaRoot[] roots, Transform far, PaletteData palette, AreaData hall)
        {
            var sun = New<Light>("Sun");
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.3f;
            Material sky = FloorLabBuilder.BuildSky();
            var streamer = sun.gameObject.AddComponent<AreaStreamer>();
            streamer.Configure(sun, sky, roots, far);

            // The scene file keeps the light of the hall, so the Editor shows something sensible before Play.
            var shown = new GameObject("Light for the scene file").AddComponent<AreaLight>();
            shown.Configure(sun, sky);
            shown.Show(palette, hall);
            UnityEngine.Object.DestroyImmediate(shown.gameObject);
            RenderSettings.skybox = sky;
            return streamer;
        }

        private static SpeedCamera BuildCamera()
        {
            var camera = New<Camera>(CameraName);
            camera.tag = "MainCamera";
            camera.nearClipPlane = 0.2f;
            camera.farClipPlane = 420f;
            camera.clearFlags = CameraClearFlags.Skybox;
            camera.allowHDR = false;
            UniversalAdditionalCameraData extra = camera.GetUniversalAdditionalCameraData();
            extra.renderShadows = true;
            extra.renderPostProcessing = false;
            camera.gameObject.AddComponent<AudioListener>();
            CameraTuning tuning = AssetDatabase.LoadAssetAtPath<CameraTuning>(CameraTuningPath);
            if (tuning == null)
            {
                // Only the first time: a person may have turned the values since.
                tuning = ScriptableObject.CreateInstance<CameraTuning>();
                AssetDatabase.CreateAsset(tuning, CameraTuningPath);
            }

            var view = camera.gameObject.AddComponent<SpeedCamera>();
            view.Configure(camera, tuning);
            return view;
        }

        private static TaviView BuildTavi(Material solid)
        {
            var tavi = New<TaviView>(TaviName);
            Transform drift = Snow(PropList.Drift, "Drift", tavi.transform);
            Transform cap = Snow(PropList.Cap, "Cap", tavi.transform);
            Bounds lump = cap.GetComponentInChildren<MeshFilter>().sharedMesh.bounds;
            cap.localScale *= CapWidth / Mathf.Max(lump.size.x, lump.size.z);
            tavi.Configure(Runner(PrefabBuilder.TaviId, "Body", tavi.transform), drift, cap, Hoop("Hoop", tavi.transform, solid));
            return tavi;
        }

        private static CrewView3D BuildCrew(Material solid)
        {
            var crew = New<CrewView3D>(CrewName);
            string[] ids = ArtFiles.Read<CharactersFile>(ArtFiles.CharactersPath).characters.Select(entry => entry.id).ToArray();

            // The order of crew.json is the order of the numbers in the game.
            RunnerAnimator[] bodies = JsonUtility.FromJson<CrewData>(PrefabBuilder.Need<TextAsset>(CrewPath).text).crew.Select(member =>
            {
                string id = Array.Find(ids, item => string.Equals(item, member.name, StringComparison.OrdinalIgnoreCase));
                return id != null ? Runner(id, member.name, crew.transform) : throw new InvalidDataException(ArtFiles.CharactersPath + " has no " + member.name);
            }).ToArray();
            crew.Configure(bodies, new[] { Hoop("Hoop 2", crew.transform, solid), Hoop("Hoop 3", crew.transform, solid) });
            return crew;
        }

        private static KlonkView BuildKlonk()
        {
            var klonk = New<KlonkView>("Klonk");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.KlonkPath), klonk.transform);
            Renderer[] parts = model.GetComponentsInChildren<Renderer>(true);
            klonk.Configure(PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.VertexLitFade)), PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.MarkRing)),
                model.GetComponent<Animator>(), parts.First(part => part.name == PrefabBuilder.KlonkBody), parts.First(part => part.name == PrefabBuilder.KlonkBoot));
            return klonk;
        }

        // A second body of him with a view of its own: the first one follows the clock of zone 2. Like that one it lies beside the areas, for he
        // runs on from zone 9 to the Crown.
        private static ChaseView BuildChase(Vector3 seat)
        {
            var chase = New<ChaseView>("Klonk of the chase");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.KlonkPath), chase.transform);
            var ball = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(PropList.Snowball)), chase.transform);
            Renderer[] parts = model.GetComponentsInChildren<Renderer>(true);
            chase.Configure(Road.NumberOf(AreaId.Zone9), PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.VertexLitFade)),
                PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.MarkRing)), model.GetComponent<Animator>(),
                new[] { parts.First(part => part.name == PrefabBuilder.KlonkBody), parts.First(part => part.name == PrefabBuilder.KlonkBoot) }, ball.GetComponentInChildren<Renderer>(true), seat);
            return chase;
        }

        // The lights and the beam are looked for in the finished root: as it became a prefab, the scene may have lost the ones that were put there.
        private static FinishView BuildFinish(Transform crown, FloorArt art)
        {
            var effects = New<FinaleEffects>("Finale");
            effects.Configure(PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.Picture)), art);
            var medal = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(PropList.Medal)), effects.transform);
            medal.transform.localScale = WonMedalSize * Vector3.one;
            var finish = effects.gameObject.AddComponent<FinishView>();
            Transform props = crown.Find(WorldScenery.PropsName);
            finish.Configure(effects, props.Find(WorldScenery.CrownName).GetComponentsInChildren<Renderer>(true).FirstOrDefault(part => part.name == PropList.CrownLights),
                props.Find(WorldScenery.BeamName).GetComponentInChildren<Renderer>(true), medal.transform);
            return finish;
        }

        // TyreView makes the tyres themselves when the game starts.
        private static TyreView BuildTyres(string name)
        {
            var tyres = New<TyreView>(name);
            tyres.Configure(PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.VertexLitFade)), PrefabBuilder.Need<Material>(MaterialBuilder.PathOf(MaterialBuilder.MarkBand)),
                PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(PropList.Tyre)));
            return tyres;
        }

        private static RunnerAnimator Runner(string id, string title, Transform parent)
        {
            var body = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.RunnerPath(id)), parent);
            body.name = title;
            var animator = body.AddComponent<RunnerAnimator>();
            animator.Configure(new[] { RunnerControllerBuilder.Clip("run"), RunnerControllerBuilder.Clip("sprint"), RunnerControllerBuilder.Clip("bound") });
            return animator;
        }

        private static SpinHoop Hoop(string title, Transform parent, Material solid)
        {
            var hoop = Child<SpinHoop>(title, parent);
            hoop.Configure(solid);
            return hoop;
        }

        private static Transform Snow(string model, string title, Transform parent)
        {
            var lump = (GameObject)PrefabUtility.InstantiatePrefab(PrefabBuilder.Need<GameObject>(PrefabBuilder.ModelFolder + "/" + model + ".fbx"), parent);
            lump.name = title;
            foreach (Renderer part in lump.GetComponentsInChildren<Renderer>(true))
            {
                part.shadowCastingMode = ShadowCastingMode.Off;
            }

            return lump.transform;
        }

        private static void Save(Scene scene)
        {
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (MonoBehaviour part in root.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    EditorUtility.SetDirty(part);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(part);
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            if (!EditorSceneManager.SaveScene(scene, ProjectSetup.WorldScenePath))
            {
                throw new IOException("could not save " + ProjectSetup.WorldScenePath);
            }

            AssetDatabase.SaveAssets();
        }

        private static T New<T>(string name)
            where T : Component
        {
            return new GameObject(name).AddComponent<T>();
        }

        private static T Child<T>(string name, Transform parent)
            where T : Component
        {
            var child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.AddComponent<T>();
        }
    }
}
