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

        /// <summary>The areas of this build in the order of the road.</summary>
        internal static readonly AreaId[] Areas = { AreaId.Hall, AreaId.Zone1, AreaId.Plaza1, AreaId.Zone2, AreaId.Plaza2 };

        private const string InputPath = "Assets/InputSystem_Actions.inputactions";
        private const string SkyShader = "GameFactory/GameKit/Gradient Sky";
        private const float CapWidth = 0.34f;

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
            var shades = New<FootShades>("Shades");
            Assign(shades, "_art", art);
            SpeedCamera view = BuildCamera();
            TaviView tavi = BuildTavi(solid);
            CrewView3D crew = BuildCrew(solid);
            KlonkView klonk = BuildKlonk();

            var scenery = new WorldScenery(course, areas, palette, solid);
            var colliders = new WorldColliders(course);
            AreaRoot[] roots = Areas.Select(area => BuildArea(area, scenery, colliders)).ToArray();
            tavi.SetBay(scenery.WaitingRing.ToArray());
            tavi.SetPrize(scenery.Prize.ToArray());
            Transform far = new GameObject(FarName).transform;
            scenery.BuildFar(far);
            AreaStreamer streamer = BuildLight(roots, far, palette, course.Data(AreaId.Hall));

            var host = new GameObject(BootstrapName);
            var session = BuildModules(host.transform, art, snowTuning, out GameModule game);
            game.SetScene(session, floor, snow, shades, streamer, view, tavi, crew, klonk);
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

        private static AreaRoot BuildArea(AreaId area, WorldScenery scenery, WorldColliders colliders)
        {
            var root = new GameObject(area.ToString());
            scenery.Build(area, root.transform);
            colliders.Build(area, root.transform);
            PrefabUtility.SaveAsPrefabAssetAndConnect(root, AreaPath(area), InteractionMode.AutomatedAction, out bool saved);
            return saved ? new AreaRoot { Area = area, Root = root } : throw new IOException("could not save " + AreaPath(area));
        }

        private static RunSession BuildModules(Transform host, FloorArt art, SnowTuning snowTuning, out GameModule game)
        {
            var sound = Child<AudioCueService>("Audio", host);
            var effects = Child<EffectsService>("Effects", host);
            var input = Child<PlayerInputHub>("Input", host);
            input.Configure(PrefabBuilder.Need<InputActionAsset>(InputPath));
            var ui = Child<UiModule>("Interface", host);
            ui.Configure(PrefabBuilder.Need<TextAsset>(TextPath));
            ui.SetSigns(UnityEngine.Object.FindObjectsByType<WorldSign>(FindObjectsInactive.Include, FindObjectsSortMode.None));
            game = Child<GameModule>("Game", host);
            game.SetData(FloorLabBuilder.AreaTexts(), FloorLabBuilder.KeyTexts(), PrefabBuilder.Need<TextAsset>(CrewPath), art, snowTuning);
            if (!game.TryGetComponent(out RunSession session))
            {
                session = game.gameObject.AddComponent<RunSession>();
            }

            // The bootstrapper composes the modules in this order; it comes last, so that nothing awakes half made.
            host.gameObject.AddComponent<KitBootstrapper>().Configure(PrefabBuilder.Need<KitTuning>(ProjectSetup.KitTuningPath), new MonoBehaviour[] { sound, effects, input, ui, game });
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
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(FloorLabBuilder.SkyPath);
            if (sky == null)
            {
                sky = new Material(Shader.Find(SkyShader));
                AssetDatabase.CreateAsset(sky, FloorLabBuilder.SkyPath);
            }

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
