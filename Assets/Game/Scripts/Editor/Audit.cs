using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using GameFactory.GameKit.Runtime;
using SpeedRunner.Contracts;
using SpeedRunner.Domain;
using SpeedRunner.Gameplay;
using SpeedRunner.UI;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Checks what WorldBuilder made (UNITY_PLAN.md section 6.6) and fails the batch on a missing reference, an unlisted scene, a prefab
    /// over its triangles, a wrong layer, a collider that differs from the area data, a module that is missing, a wrong number of
    /// keys, an animator without a state of the game, and art without a record. It lists the grey boxes and what stands before the
    /// landmarks. It changes nothing.
    /// </summary>
    public static class Audit
    {
        private const string ManifestPath = "ArtSource/art-manifest.json";

        // Runners: the full body and the simple one for far co-players (UNITY_PLAN.md section 7, script 5). Klonk with his boot.
        private const int TaviTriangles = 3340, CrewTriangles = 2250, CrewFarTriangles = 800, KlonkTriangles = 4500;

        // Keys of each file (section 6); of zone 2 this build shows those up to the closed fence.
        private static readonly (string Area, int Keys)[] KeyCounts =
        {
            ("hall", 364), ("zone1", 296), ("plaza", 78), ("zone2", 675), ("zone3", 791), ("zone4", 225), ("zone5", 550), ("zone6", 640), ("zone7", 342),
            ("zone8", 380), ("zone9", 1677), ("crown", 90)
        };

        private const int YardKeysToFence = 351;

        private static readonly Type[] Modules = { typeof(AudioCueService), typeof(EffectsService), typeof(PlayerInputHub), typeof(UiModule), typeof(GameModule) };
        private static readonly string[] ArtEndings = { ".fbx", ".png", ".jpg", ".wav", ".ogg", ".ttf", ".otf" };

        /// <summary>Runs all checks. In batch mode a fault ends the Editor with code 2. Editor main thread only.</summary>
        public static void Run()
        {
            ArtFiles.Run("Audit.Run", Check);
        }

        private static void Check()
        {
            var report = new AuditReport();
            Scenes(report);
            Prefabs(report);
            Controller(report);
            Klonk(report);
            Keys(report);
            Records(report);
            Scene scene = EditorSceneManager.OpenScene(ProjectSetup.WorldScenePath, OpenSceneMode.Single);
            References(scene, report);
            ModuleList(report);
            Areas(scene, report);
            Town(scene, report);

            // The measuring put colliders into the open scene and took them out again; nothing of it may be saved.
            EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            foreach (string note in report.Notes)
            {
                Debug.Log("[SpeedRunner] audit: " + note);
            }

            foreach (string fault in report.Faults)
            {
                Debug.LogError("[SpeedRunner] audit: " + fault);
            }

            if (report.Faults.Count > 0)
            {
                throw new InvalidDataException(report.Faults.Count + " faults, the first: " + report.Faults[0]);
            }
        }

        private static void Scenes(AuditReport report)
        {
            EditorBuildSettingsScene[] listed = EditorBuildSettings.scenes;
            if (!Array.Exists(listed, scene => scene.enabled && scene.path == ProjectSetup.WorldScenePath))
            {
                report.Fault(ProjectSetup.WorldScenePath + " is not in the scene list of the build");
            }

            foreach (EditorBuildSettingsScene scene in listed)
            {
                if (AssetDatabase.LoadAssetAtPath<SceneAsset>(scene.path) == null)
                {
                    report.Fault("the scene list names " + scene.path + ", which does not exist");
                }
            }

            string[] others = AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Game" }).Select(AssetDatabase.GUIDToAssetPath)
                .Where(path => !Array.Exists(listed, scene => scene.path == path) && path != FloorLabBuilder.ScenePath).ToArray();
            foreach (string path in others)
            {
                report.Fault("the scene " + path + " is not in the scene list");
            }
        }

        private static void Prefabs(AuditReport report)
        {
            var grey = new List<string>();
            foreach (PropPart prop in PropList.All())
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.PropPath(prop.Name));
                if (prefab == null)
                {
                    report.Fault("no prefab " + PrefabBuilder.PropPath(prop.Name));
                    continue;
                }

                if (prefab.GetComponentsInChildren<Transform>(true).Any(part => part.name.StartsWith(PrefabBuilder.GreyName, StringComparison.Ordinal)))
                {
                    grey.Add(prop.Name);
                    continue;
                }

                int triangles = PrefabBuilder.TrianglesOf(prefab);
                if (triangles == 0 || triangles > prop.Budget)
                {
                    report.Fault(prop.Name + " has " + triangles + " triangles, allowed are 1 to " + prop.Budget);
                }
            }

            report.Note("grey boxes: " + (grey.Count == 0 ? "none" : grey.Count + ": " + string.Join(", ", grey)));
            foreach (CharacterEntry runner in ArtFiles.Read<CharactersFile>(ArtFiles.CharactersPath).characters)
            {
                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.RunnerPath(runner.id));
                if (prefab == null)
                {
                    report.Fault("no prefab " + PrefabBuilder.RunnerPath(runner.id));
                    continue;
                }

                int full = 0;
                int far = 0;
                foreach (Renderer part in prefab.GetComponentsInChildren<Renderer>(true))
                {
                    Mesh mesh = PrefabBuilder.MeshOf(part);
                    int triangles = mesh == null ? 0 : Enumerable.Range(0, mesh.subMeshCount).Sum(i => (int)mesh.GetIndexCount(i) / 3);
                    if (part.name.EndsWith(PrefabBuilder.FarMesh, StringComparison.Ordinal))
                    {
                        far += triangles;
                    }
                    else
                    {
                        full += triangles;
                    }
                }

                bool isTavi = runner.id == PrefabBuilder.TaviId;
                int most = isTavi ? TaviTriangles : CrewTriangles;
                if (full == 0 || full > most || (!isTavi && (far == 0 || far > CrewFarTriangles)))
                {
                    report.Fault(runner.id + " has " + full + " triangles near and " + far + " far, allowed are " + most + " and " + (isTavi ? 0 : CrewFarTriangles));
                }
            }
        }

        private static void Controller(AuditReport report)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(RunnerControllerBuilder.ControllerPath);
            if (controller == null)
            {
                report.Fault("no controller " + RunnerControllerBuilder.ControllerPath);
                return;
            }

            foreach (string name in new[] { RunnerAnimator.SpeedName, RunnerAnimator.StrideName, RunnerAnimator.LeanName })
            {
                if (!Array.Exists(controller.parameters, parameter => parameter.name == name && parameter.type == AnimatorControllerParameterType.Float))
                {
                    report.Fault("the controller has no number " + name);
                }
            }

            ChildAnimatorState[] states = controller.layers[0].stateMachine.states;
            foreach (string name in RunnerAnimator.StateNames)
            {
                AnimatorState state = Array.Find(states, child => child.state.name == name).state;
                if (state == null || state.motion == null)
                {
                    report.Fault("the controller has no state " + name + " with a motion");
                }
            }

            AnimatorState gait = Array.Find(states, child => child.state.name == RunnerControllerBuilder.GaitState).state;
            if (gait != null && (!gait.timeParameterActive || gait.timeParameter != RunnerAnimator.StrideName))
            {
                report.Fault("the steps of the state Gait do not follow " + RunnerAnimator.StrideName + ": the feet would slide");
            }

            if (controller.layers.Length < 2 || controller.layers[1].blendingMode != AnimatorLayerBlendingMode.Additive)
            {
                report.Fault("the controller has no additive layer for the lean");
            }
        }

        private static void Klonk(AuditReport report)
        {
            var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(KlonkControllerBuilder.ControllerPath);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabBuilder.KlonkPath);
            if (controller == null || prefab == null)
            {
                report.Fault("no " + (controller == null ? KlonkControllerBuilder.ControllerPath : PrefabBuilder.KlonkPath));
                return;
            }

            string[] found = controller.layers[0].stateMachine.states.Where(child => child.state.motion != null).Select(child => child.state.name).ToArray();
            report.Fault("the controller of Klonk has no state with a motion", KlonkView.StateNames.Except(found).ToList());
            int triangles = PrefabBuilder.TrianglesOf(prefab);
            if (triangles == 0 || triangles > KlonkTriangles)
            {
                report.Fault("Klonk has " + triangles + " triangles, allowed are 1 to " + KlonkTriangles);
            }
        }

        private static void Keys(AuditReport report)
        {
            float closed = AreaFiles.ReadAreas(FloorLabBuilder.AreaTexts()).Find(area => area.id == "zone2").closedAt;
            List<KeyData> keys = AreaFiles.ReadKeys(FloorLabBuilder.KeyTexts());
            foreach ((string area, int wanted) in KeyCounts)
            {
                KeyData found = keys.Find(item => item.area == area);
                if (found == null || found.count != wanted)
                {
                    report.Fault("the key file of " + area + " has " + (found == null ? 0 : found.count) + " keys, the plan asks for " + wanted);
                }
                else if (area == "zone2" && closed > 0f)
                {
                    int shown = found.m.Count(m => m <= closed + 0.01f);
                    if (shown != YardKeysToFence)
                    {
                        report.Fault("zone 2 shows " + shown + " keys up to its closed fence, the plan asks for " + YardKeysToFence);
                    }
                }
            }
        }

        // Art without a record may not be in the game, and a file that is newer than its record is art without one.
        private static void Records(AuditReport report)
        {
            string root = Directory.GetParent(Application.dataPath).FullName;
            string file = Path.Combine(root, ManifestPath);
            if (!File.Exists(file))
            {
                report.Fault("no " + ManifestPath);
                return;
            }

            ManifestRecord[] records = JsonUtility.FromJson<Manifest>(File.ReadAllText(file)).records;
            var without = new List<string>();
            var stale = new List<string>();
            int approved = 0;
            string[] art = AssetDatabase.FindAssets(string.Empty, new[] { ArtFiles.ArtFolder }).Select(AssetDatabase.GUIDToAssetPath).Distinct()
                .Where(path => ArtEndings.Contains(Path.GetExtension(path).ToLowerInvariant())).ToArray();
            foreach (string path in art)
            {
                ManifestRecord record = Array.Find(records, item => item.file == path);
                if (record == null)
                {
                    without.Add(path);
                    continue;
                }

                approved += record.state == "approved" ? 1 : 0;
                if (HashOf(Path.Combine(root, path)) != record.sha256)
                {
                    stale.Add(path);
                }
            }

            report.Fault("art without a record in " + ManifestPath, without);
            report.Fault("art that differs from its record in " + ManifestPath, stale);
            report.Note("art: " + art.Length + " files, " + approved + " approved by a person, all others are candidates");
        }

        private static string HashOf(string file)
        {
            using (SHA256 hash = SHA256.Create())
            using (FileStream stream = File.OpenRead(file))
            {
                return BitConverter.ToString(hash.ComputeHash(stream)).Replace("-", string.Empty).ToLowerInvariant();
            }
        }

        // A component whose script is gone, a field that points to something deleted, and an empty field of the game.
        private static void References(Scene scene, AuditReport report)
        {
            var broken = new List<string>();
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                foreach (Transform part in root.GetComponentsInChildren<Transform>(true))
                {
                    foreach (Component component in part.GetComponents<Component>())
                    {
                        if (component == null)
                        {
                            broken.Add(part.name + " has a component without a script");
                            continue;
                        }

                        bool own = component is MonoBehaviour && (component.GetType().Namespace ?? string.Empty).StartsWith("SpeedRunner.", StringComparison.Ordinal);
                        SerializedProperty field = new SerializedObject(component).GetIterator();
                        while (field.NextVisible(true))
                        {
                            if (field.propertyType != SerializedPropertyType.ObjectReference || field.objectReferenceValue != null || field.name == "m_Script")
                            {
                                continue;
                            }

                            // No font: the built-in one. No plain copy: a small thing that is only switched off far away.
                            // The last zone has no strip beside its fading deck, and its presses stand in the open and have no shutter before them.
                            bool may = (component is UiModule && field.name == "_font") || (component is AreaStreamer && field.name == nameof(FarPair.Far)) ||
                                (component is ZoneView { Area: AreaId.Zone9 } && (field.name == "_strip" || field.name == "_shutter"));
                            if (IsLost(field) || (own && !may))
                            {
                                broken.Add(part.name + "." + component.GetType().Name + "." + field.propertyPath);
                            }
                        }
                    }
                }
            }

            report.Fault("a missing reference", broken);
        }

        // The field is not empty: it holds the number of an object that no longer exists.
        private static bool IsLost(SerializedProperty field)
        {
            return field.objectReferenceInstanceIDValue != 0;
        }

        private static void ModuleList(AuditReport report)
        {
            KitBootstrapper boot = UnityEngine.Object.FindFirstObjectByType<KitBootstrapper>(FindObjectsInactive.Include);
            if (boot == null)
            {
                report.Fault("the scene has no KitBootstrapper");
                return;
            }

            SerializedProperty list = new SerializedObject(boot).FindProperty("_modules");
            Type[] found = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).Select(item => item != null ? item.GetType() : null).ToArray();
            if (!found.SequenceEqual(Modules))
            {
                report.Fault("the modules are " + string.Join(", ", found.Select(type => type != null ? type.Name : "nothing")) + ", they have to be " + string.Join(", ", Modules.Select(type => type.Name)));
            }

            GameModule game = UnityEngine.Object.FindFirstObjectByType<GameModule>(FindObjectsInactive.Include);
            if (game != null)
            {
                Files(game, "_areaFiles", FloorLabBuilder.AreaTexts(), report);
                Files(game, "_keyFiles", FloorLabBuilder.KeyTexts(), report);
            }
        }

        // The scene holds the files of the zones behind the shut gate too: the gate alone decides how far the road goes.
        private static void Files(GameModule game, string field, TextAsset[] wanted, AuditReport report)
        {
            SerializedProperty list = new SerializedObject(game).FindProperty(field);
            UnityEngine.Object[] found = Enumerable.Range(0, list.arraySize).Select(i => list.GetArrayElementAtIndex(i).objectReferenceValue).ToArray();
            if (!found.SequenceEqual(wanted))
            {
                report.Fault("the scene holds " + found.Length + " files in " + field + ", it needs " + string.Join(", ", wanted.Select(file => file.name)));
            }
        }

        private static void Areas(Scene scene, AuditReport report)
        {
            var course = new CourseMap(AreaFiles.ReadAreas(FloorLabBuilder.AreaTexts()));
            var roots = new List<GameObject>();
            foreach (AreaId area in WorldBuilder.AreasOf(course))
            {
                GameObject root = Array.Find(scene.GetRootGameObjects(), item => item.name == area.ToString());
                if (root == null || !PrefabUtility.IsAnyPrefabInstanceRoot(root))
                {
                    report.Fault("the scene has no root " + area + " made from " + WorldBuilder.AreaPath(area));
                }
                else
                {
                    roots.Add(root);
                }
            }

            if (roots.Count > 0)
            {
                new AuditWorld(course, roots.ToArray(), report).Run();
            }
        }

        // Every batch of backdrop.json is one object with all triangles of its models, so nothing was lost when they were put together.
        private static void Town(Scene scene, AuditReport report)
        {
            BackdropFile town = PropList.ReadBackdrop();
            if (town == null)
            {
                return;
            }

            MeshFilter[] shown = scene.GetRootGameObjects().SelectMany(root => root.GetComponentsInChildren<MeshFilter>(true)).ToArray();
            var wrong = new List<string>();
            foreach (IGrouping<string, BackdropObject> batch in town.objects.GroupBy(thing => thing.batch))
            {
                int wanted = batch.Sum(thing => PrefabBuilder.TrianglesOf(PrefabBuilder.Need<GameObject>(PrefabBuilder.PropPath(thing.model))));
                MeshFilter[] found = shown.Where(part => part.name == batch.Key).ToArray();
                int triangles = found.Length == 1 && found[0].sharedMesh != null ? (int)found[0].sharedMesh.GetIndexCount(0) / 3 : 0;
                if (triangles != wanted)
                {
                    wrong.Add(batch.Key + " has " + triangles + " triangles in " + found.Length + " objects, its models have " + wanted);
                }
            }

            report.Fault("a batch of the town", wrong);
            report.Note("town: " + town.objects.Length + " models in " + town.objects.Select(thing => thing.batch).Distinct().Count() + " batches");
        }

        [Serializable]
        private sealed class Manifest
        {
            public ManifestRecord[] records;
        }

        [Serializable]
        private sealed class ManifestRecord
        {
            public string file;
            public string sha256;
            public string state;
        }
    }
}
