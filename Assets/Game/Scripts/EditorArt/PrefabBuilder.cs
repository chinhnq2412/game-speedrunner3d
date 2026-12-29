using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Makes one prefab of every runner and of every prop (UNITY_PLAN.md sections 3.2 and 7). A prefab holds the imported model as an
    /// instance, so a new version of the model shows at once. A prop whose model has not arrived is a grey box of its planned size;
    /// its name begins with <see cref="GreyName"/>, is logged, and <c>Audit</c> lists it. The next run puts the model in its place.
    /// Prefabs are refilled in place, so their GUIDs stay, and none is ever deleted.
    /// </summary>
    /// <remarks>
    /// This assembly does not see the game code. The components of the game are added to the objects in the scene by WorldBuilder.
    /// </remarks>
    public static class PrefabBuilder
    {
        /// <summary>Folder of the runners.</summary>
        public const string RunnerFolder = "Assets/Game/Prefabs/Characters";

        /// <summary>Folder of the props.</summary>
        public const string PropFolder = "Assets/Game/Prefabs/Props";

        /// <summary>Folder of the models of the props.</summary>
        public const string ModelFolder = ArtFiles.ArtFolder + "/Models";

        /// <summary>Start of the name of every stand-in for a missing model.</summary>
        public const string GreyName = "GREY BOX ";

        /// <summary>Name of the object with the model inside a prop.</summary>
        public const string ModelName = "Model";

        /// <summary>End of the name of the mesh for far runners.</summary>
        public const string FarMesh = "Far";

        /// <summary>Name of the shoes, which only the player's runner has as a mesh of their own.</summary>
        public const string Shoes = "Shoes";

        /// <summary>Id of the player's runner in characters.json.</summary>
        public const string TaviId = "tavi";

        /// <summary>Path of the prefab of Klonk.</summary>
        public const string KlonkPath = RunnerFolder + "/SR_Klonk.prefab";

        /// <summary>Names of Klonk's two meshes: everything but the right boot, and that boot.</summary>
        public const string KlonkBody = "Klonk", KlonkBoot = "KlonkBoot";

        private const string RunnerLayer = "Player";
        private const string GreyPath = "Assets/Game/Settings/SR_GreyBox.mat";
        private const string GreyShader = "Universal Render Pipeline/Unlit";
        private static readonly Color GreyColour = new Color(0.62f, 0.62f, 0.64f);

        /// <summary>Builds everything. Safe to run more than once. Editor main thread only.</summary>
        public static void Build()
        {
            ArtFiles.Run("PrefabBuilder.Build", () => BuildAll());
        }

        /// <summary>Path of the prefab of a runner.</summary>
        /// <param name="id">Id in characters.json.</param>
        /// <returns>Path from "Assets".</returns>
        public static string RunnerPath(string id)
        {
            string name = char.ToUpperInvariant(id[0]) + id.Substring(1);
            return RunnerFolder + (id == TaviId ? "/SR_" : "/SR_Crew_") + name + ".prefab";
        }

        /// <summary>Path of the prefab of a prop.</summary>
        /// <param name="name">Name of the model without its ending.</param>
        /// <returns>Path from "Assets".</returns>
        public static string PropPath(string name)
        {
            return PropFolder + "/" + name + ".prefab";
        }

        /// <summary>Counts the triangles that an object shows.</summary>
        /// <param name="root">The object or prefab.</param>
        /// <returns>Triangles of all its renderers that are switched on.</returns>
        public static int TrianglesOf(GameObject root)
        {
            int triangles = 0;
            foreach (Renderer part in root.GetComponentsInChildren<Renderer>(false))
            {
                Mesh mesh = MeshOf(part);
                if (mesh == null || !part.enabled)
                {
                    continue;
                }

                for (int i = 0; i < mesh.subMeshCount; i++)
                {
                    triangles += (int)mesh.GetIndexCount(i) / 3;
                }
            }

            return triangles;
        }

        /// <summary>Gives the mesh of a renderer.</summary>
        /// <param name="part">A mesh renderer or a skinned one.</param>
        /// <returns>The mesh, or null.</returns>
        public static Mesh MeshOf(Renderer part)
        {
            return part is SkinnedMeshRenderer skinned ? skinned.sharedMesh : part.TryGetComponent(out MeshFilter filter) ? filter.sharedMesh : null;
        }

        /// <summary>Builds everything and lets an exception pass.</summary>
        /// <returns>Names of the props that are grey boxes.</returns>
        internal static List<string> BuildAll()
        {
            EnsureFolder(RunnerFolder);
            EnsureFolder(PropFolder);
            RuntimeAnimatorController controller = RunnerControllerBuilder.BuildAll();
            CharacterEntry[] runners = ArtFiles.Read<CharactersFile>(ArtFiles.CharactersPath).characters;
            foreach (CharacterEntry runner in runners)
            {
                BuildRunner(runner, controller);
            }

            // Danger throws a real-time shadow, as Tavi does.
            BuildBody("char-klonk", KlonkPath, 1f, KlonkControllerBuilder.BuildAll(), 0, true, MaterialBuilder.VertexLitFade);

            var grey = new List<string>();
            List<PropPart> props = PropList.All();
            foreach (PropPart prop in props)
            {
                if (!BuildProp(prop))
                {
                    grey.Add(prop.Name);
                    Debug.LogWarning("[SpeedRunner] prefab " + prop.Name + ": no model, a grey box stands in");
                }
            }

            AssetDatabase.SaveAssets();
            Debug.Log("[SpeedRunner] prefabs: " + runners.Length + " runners, " + props.Count + " props, " + grey.Count + " grey boxes" + (grey.Count > 0 ? ": " + string.Join(", ", grey) : string.Empty));
            return grey;
        }

        /// <summary>Loads an asset that has to be there.</summary>
        /// <typeparam name="T">Type of the asset.</typeparam>
        /// <param name="path">Path from "Assets".</param>
        /// <returns>The asset.</returns>
        /// <exception cref="FileNotFoundException">It is missing.</exception>
        internal static T Need<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException("missing asset", path);
        }

        /// <summary>Creates a folder and those above it when they are missing.</summary>
        /// <param name="folder">Path from "Assets".</param>
        internal static void EnsureFolder(string folder)
        {
            if (!AssetDatabase.IsValidFolder(folder))
            {
                string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
                EnsureFolder(parent);
                AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
            }
        }

        // One real-time shadow for Tavi; the others have the soft shade below their feet (LEVEL_DESIGN.md section 10), and fade near the
        // camera.
        private static void BuildRunner(CharacterEntry entry, RuntimeAnimatorController controller)
        {
            int layer = LayerMask.NameToLayer(RunnerLayer);
            if (layer < 0)
            {
                throw new InvalidOperationException("the layer " + RunnerLayer + " is missing: run ProjectSetup.Apply first");
            }

            bool isTavi = entry.id == TaviId;
            BuildBody(entry.file, RunnerPath(entry.id), entry.scale, controller, layer, isTavi, isTavi ? MaterialBuilder.VertexLit : MaterialBuilder.VertexLitFade);
        }

        // It is the imported model itself: the game moves its root, the clips move the bones below it.
        private static void BuildBody(string model, string path, float scale, RuntimeAnimatorController controller, int layer, bool shadow, string material)
        {
            var body = (GameObject)PrefabUtility.InstantiatePrefab(Need<GameObject>(ArtFiles.ArtFolder + "/Characters/" + model + ".fbx"));
            try
            {
                body.name = Path.GetFileNameWithoutExtension(path);
                body.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                body.transform.localScale = Vector3.one * scale;
                if (!body.TryGetComponent(out Animator animator))
                {
                    animator = body.AddComponent<Animator>();
                }

                animator.runtimeAnimatorController = controller;
                animator.applyRootMotion = false;
                foreach (Transform part in body.GetComponentsInChildren<Transform>(true))
                {
                    part.gameObject.layer = layer;
                }

                foreach (SkinnedMeshRenderer part in body.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    part.enabled = !part.name.EndsWith(FarMesh, StringComparison.Ordinal);
                    part.sharedMaterial = Need<Material>(MaterialBuilder.PathOf(part.name == Shoes ? MaterialBuilder.VertexLitSlots : material));
                    part.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    part.receiveShadows = true;
                    part.lightProbeUsage = LightProbeUsage.Off;
                    part.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    part.skinnedMotionVectors = false;
                    part.updateWhenOffscreen = false;
                }

                Save(body, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(body);
            }
        }

        // False: the model is missing.
        private static bool BuildProp(PropPart prop)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(ModelFolder + "/" + prop.Name + ".fbx");
            var root = new GameObject(prop.Name);
            try
            {
                GameObject shown = source != null ? (GameObject)PrefabUtility.InstantiatePrefab(source, root.transform) : GreyBox(prop, root.transform);
                shown.name = source != null ? ModelName : GreyName + prop.Name;
                foreach (Renderer part in root.GetComponentsInChildren<Renderer>(true))
                {
                    part.shadowCastingMode = prop.Shadow ? ShadowCastingMode.On : ShadowCastingMode.Off;
                    part.receiveShadows = true;
                    part.lightProbeUsage = LightProbeUsage.Off;
                    part.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    part.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
                    if (source != null && prop.Material != null)
                    {
                        part.sharedMaterial = Need<Material>(MaterialBuilder.PathOf(prop.Material));
                    }
                }

                Save(root, PropPath(prop.Name));
                return source != null;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static GameObject GreyBox(PropPart prop, Transform parent)
        {
            var box = new GameObject(GreyName + prop.Name);
            box.transform.SetParent(parent, false);
            box.transform.localPosition = prop.Middle;
            box.transform.localScale = prop.Size;
            box.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            box.AddComponent<MeshRenderer>().sharedMaterial = Grey();
            return box;
        }

        private static Material Grey()
        {
            Material grey = AssetDatabase.LoadAssetAtPath<Material>(GreyPath);
            if (grey == null)
            {
                Shader shader = Shader.Find(GreyShader);
                if (shader == null)
                {
                    throw new InvalidOperationException("shader " + GreyShader + " is missing");
                }

                grey = new Material(shader);
                AssetDatabase.CreateAsset(grey, GreyPath);
            }

            grey.SetColor("_BaseColor", GreyColour);
            EditorUtility.SetDirty(grey);
            return grey;
        }

        private static void Save(GameObject root, string path)
        {
            PrefabUtility.SaveAsPrefabAsset(root, path, out bool saved);
            if (!saved)
            {
                throw new IOException("could not save " + path);
            }
        }
    }
}
