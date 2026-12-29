using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Floor;
using SpeedRunner.Gameplay;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Builds the scene FloorLab: the key floors of the road, their snow and light, the player camera, Tavi and two stand-ins for
    /// the crew, and flat colliders under every deck. The colliders serve the comparison with the kit's CharacterMotor and pictures;
    /// the game itself finds its ground with CourseMap. The scene is not in the build list. Everything is written through Editor APIs.
    /// </summary>
    public static class FloorLabBuilder
    {
        /// <summary>The scene.</summary>
        public const string ScenePath = "Assets/Game/Scenes/FloorLab.unity";

        /// <summary>Numbers of the snow, filled from snow-tiers.json.</summary>
        public const string TuningPath = ProjectSetup.SettingsFolder + "/SR_SnowTuning.asset";

        /// <summary>Material with the gradient sky.</summary>
        public const string SkyPath = ProjectSetup.SettingsFolder + "/SR_Sky.mat";

        private const string SkyShader = "SR/Sky";

        private const string DataFolder = "Assets/Game/Data";
        private const string CharacterFolder = "Assets/Game/Art/Characters/";
        private const string ClipFile = "Assets/Game/Art/Animation/anim-sr-runner.fbx";
        private const float ColliderDepth = 1f;
        private const float HallHeight = 0.02f;

        private static readonly string[] AreaIds = { "hall", "zone1", "plaza", "zone2", "zone3", "zone4", "zone5", "zone6", "zone7", "zone8", "zone9", "crown" };

        /// <summary>Builds and saves the scene and its assets. Safe to run more than once. Editor main thread only.</summary>
        public static void Build()
        {
            ArtFiles.Run("FloorLabBuilder.Build", BuildScene);
        }

        /// <summary>Fills the snow numbers of the game from the design file; the asset keeps its GUID.</summary>
        /// <returns>The asset with the set of the design active.</returns>
        public static SnowTuning BuildTuning()
        {
            SnowTuning tuning = AssetDatabase.LoadAssetAtPath<SnowTuning>(TuningPath);
            if (tuning == null)
            {
                tuning = ScriptableObject.CreateInstance<SnowTuning>();
                AssetDatabase.CreateAsset(tuning, TuningPath);
            }

            tuning.Fill(JsonUtility.FromJson<SnowTiersData>(Load<TextAsset>(DataFolder + "/Art/snow-tiers.json").text));
            EditorUtility.SetDirty(tuning);
            return tuning;
        }

        /// <summary>Gives the area files in the order of the road, also of the zones that this build keeps shut.</summary>
        /// <returns>Twelve files.</returns>
        public static TextAsset[] AreaTexts()
        {
            return AreaIds.Select(id => Load<TextAsset>(DataFolder + "/Areas/" + id + ".json")).ToArray();
        }

        /// <summary>Gives the key files in the order of the road.</summary>
        /// <returns>Twelve files.</returns>
        public static TextAsset[] KeyTexts()
        {
            return AreaIds.Select(id => Load<TextAsset>(DataFolder + "/Keys/keys-" + id + ".json")).ToArray();
        }

        private static void BuildScene()
        {
            // First the scene: opening it unloads every asset that nothing refers to yet.
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            SnowTuning tuning = BuildTuning();
            FloorArt art = Load<FloorArt>(ArtFiles.FloorArtPath);
            art.Check();

            var host = new GameObject("Floor Lab");
            FloorLab lab = host.AddComponent<FloorLab>();
            KeyFloor floor = new GameObject("Key Floor").AddComponent<KeyFloor>();
            floor.Art = art;
            SnowKick snow = new GameObject("Snow").AddComponent<SnowKick>();
            snow.Connect(art, tuning, floor);
            snow.Release();
            FootShades shades = new GameObject("Foot Shades").AddComponent<FootShades>();
            shades.Connect(art);
            AreaLight areaLight = BuildLight();
            Camera view = BuildCamera();
            Transform[] bodies =
            {
                BuildRunner("char-tavi", "Tavi"), BuildRunner("char-crew-enta", "Stand-in Enta"), BuildRunner("char-crew-tabbo", "Stand-in Tabbo")
            };
            AnimationClip[] gaits = { Clip("run"), Clip("sprint"), Clip("bound") };
            lab.SetData(AreaTexts(), KeyTexts(), art, tuning);
            lab.SetScene(floor, snow, shades, areaLight, view, bodies, gaits);
            int colliders = BuildColliders();

            // The scene file keeps the light of the first floor, so the Editor shows something sensible before Play.
            List<AreaData> areas = AreaFiles.ReadAreas(AreaTexts());
            areaLight.Show(art.ReadPalette(), areas.Find(area => area.id == "zone2"));
            RenderSettings.skybox = Load<Material>(SkyPath);
            if (!EditorSceneManager.SaveScene(scene, ScenePath))
            {
                throw new IOException("could not save " + ScenePath);
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[SpeedRunner] lab: " + ScenePath + ", runners " + bodies.Length + ", clips " + gaits.Length + ", colliders " + colliders + ", snow set " + tuning.ActiveSet);
        }

        private static AreaLight BuildLight()
        {
            var sun = new GameObject("Sun").AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = 0.85f;
            sun.shadowBias = 0.05f;
            sun.shadowNormalBias = 0.3f;
            AreaLight areaLight = sun.gameObject.AddComponent<AreaLight>();
            areaLight.Configure(sun, BuildSky());
            return areaLight;
        }

        /// <summary>Gives the material of the sky. It keeps its GUID when its shader changes.</summary>
        /// <returns>The asset.</returns>
        internal static Material BuildSky()
        {
            Shader shader = Shader.Find(SkyShader) ?? throw new FileNotFoundException("no shader " + SkyShader);
            Material sky = AssetDatabase.LoadAssetAtPath<Material>(SkyPath);
            if (sky == null)
            {
                sky = new Material(shader);
                AssetDatabase.CreateAsset(sky, SkyPath);
            }
            else if (sky.shader != shader)
            {
                sky.shader = shader;
                EditorUtility.SetDirty(sky);
            }

            return sky;
        }

        private static Camera BuildCamera()
        {
            var view = new GameObject("Player Camera").AddComponent<Camera>();
            view.tag = "MainCamera";
            view.nearClipPlane = 0.2f;
            view.farClipPlane = 420f;
            view.clearFlags = CameraClearFlags.Skybox;
            view.allowHDR = false;
            UniversalAdditionalCameraData extra = view.GetUniversalAdditionalCameraData();
            extra.renderShadows = true;
            extra.renderPostProcessing = false;
            view.gameObject.AddComponent<AudioListener>();
            return view;
        }

        private static Transform BuildRunner(string file, string title)
        {
            GameObject model = Load<GameObject>(CharacterFolder + file + ".fbx");
            CharacterEntry entry = ArtFiles.Read<CharactersFile>(ArtFiles.CharactersPath).characters.First(found => found.file == file);

            // The clips move the bones below the model, the session moves the object above it.
            var body = (GameObject)PrefabUtility.InstantiatePrefab(model);
            body.name = title;
            body.transform.localScale = Vector3.one * entry.scale;
            foreach (Renderer part in body.GetComponentsInChildren<Renderer>(true))
            {
                part.enabled = !part.name.EndsWith("Far", StringComparison.Ordinal);
                part.shadowCastingMode = ShadowCastingMode.On;
            }

            return body.transform;
        }

        private static AnimationClip Clip(string name)
        {
            return AssetDatabase.LoadAllAssetsAtPath(ClipFile).OfType<AnimationClip>().FirstOrDefault(clip => clip.name == name)
                ?? throw new FileNotFoundException("no clip " + name + " in " + ClipFile);
        }

        // One flat box for each deck up to the third plaza, never one for each key: a press is only a picture. The later zones are there to be
        // looked at, and their colliders are those of the world.
        private static int BuildColliders()
        {
            List<AreaData> areas = AreaFiles.ReadAreas(AreaTexts());
            areas.Find(area => area.id == "zone2").closedAt = 0f;
            areas.Find(area => area.id == "plaza").go.shutFrom = 0;
            var course = new CourseMap(areas);
            var root = new GameObject("Deck Colliders").transform;
            AreaData hall = course.Data(AreaId.Hall);
            var disc = new GameObject("hall").AddComponent<MeshCollider>();
            disc.transform.SetParent(root, false);
            disc.sharedMesh = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            disc.transform.localScale = new Vector3(2f * hall.deck.radius, 0.5f * HallHeight, 2f * hall.deck.radius);
            disc.transform.position = new Vector3(hall.deck.centre[0], -0.5f * HallHeight, hall.deck.centre[1]);
            Box(root, "hall neck", course.ToWorld(AreaId.Hall, hall.deck.centre[1], 0f), course.ToWorld(AreaId.Hall, hall.deck.neckToY, 0f), 2f * hall.deck.neckHalfWidth);
            foreach (IslandData island in course.Data(AreaId.Zone1).islands)
            {
                Box(root, "island " + island.id, course.ToWorld(AreaId.Zone1, island.m[0], island.u), course.ToWorld(AreaId.Zone1, island.m[1], island.u), island.width);
            }

            Box(root, "zone 2", course.ToWorld(AreaId.Zone2, 0f, 0f), course.ToWorld(AreaId.Zone2, course.LengthOf(AreaId.Zone2), 0f), course.Data(AreaId.Zone2).width);
            AreaData climb = course.Data(AreaId.Zone3);
            Box(root, "zone 3 start", course.ToWorld(AreaId.Zone3, 0f, 0f), course.ToWorld(AreaId.Zone3, climb.ramp.from, 0f), climb.width);
            Box(root, "zone 3 ramp", course.ToWorld(AreaId.Zone3, climb.ramp.from, 0f), course.ToWorld(AreaId.Zone3, climb.ramp.to, 0f), climb.width);
            Box(root, "zone 3 end", course.ToWorld(AreaId.Zone3, climb.ramp.to, 0f), course.ToWorld(AreaId.Zone3, climb.length, 0f), climb.width);
            foreach (AreaId plaza in new[] { AreaId.Plaza1, AreaId.Plaza2, AreaId.Plaza3 })
            {
                Box(root, plaza.ToString(), course.ToWorld(plaza, 0f, 0f), course.ToWorld(plaza, course.LengthOf(plaza), 0f), course.Data(plaza).width);
            }

            return root.childCount;
        }

        private static void Box(Transform root, string title, V3 from, V3 to, float width)
        {
            var start = new Vector3(from.X, from.Y, from.Z);
            var way = new Vector3(to.X, to.Y, to.Z) - start;
            var box = new GameObject(title).AddComponent<BoxCollider>();
            box.transform.SetParent(root, false);
            box.transform.SetPositionAndRotation(start + 0.5f * way, Quaternion.LookRotation(way));
            box.center = new Vector3(0f, -0.5f * ColliderDepth, 0f);
            box.size = new Vector3(width, ColliderDepth, way.magnitude);
        }

        private static T Load<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            if (asset == null)
            {
                throw new FileNotFoundException("missing asset", path);
            }

            return asset;
        }
    }
}
