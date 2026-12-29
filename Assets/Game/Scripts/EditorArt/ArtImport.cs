using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Step "ArtImport.All" of UNITY_PLAN.md section 8.2: pictures, then materials, then models and clips in a fixed order, then
    /// a check of what Unity made of them. A wrong axis, a lost colour or a missing clip ends the run.
    /// </summary>
    public static class ArtImport
    {
        private const string Probe = ArtFiles.ArtFolder + "/Characters/char-tavi.fbx";
        private const float SizeError = 0.03f;

        /// <summary>Imports and checks all art. Safe to run more than once. Editor main thread only.</summary>
        public static void All()
        {
            ArtFiles.Run("ArtImport.All", Import);
        }

        private static void Import()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            int pictures = 0;
            foreach (string path in Files("t:Texture2D", ".png"))
            {
                var importer = (TextureImporter)AssetImporter.GetAtPath(path);
                Settle(importer, () => TextureRules.Apply(importer));
                pictures++;
            }

            int sounds = 0;
            foreach (string path in Files("t:AudioClip", ".wav"))
            {
                var importer = (AudioImporter)AssetImporter.GetAtPath(path);
                Settle(importer, () => AudioRules.Apply(importer));
                sounds++;
            }

            MaterialBuilder.BuildAll();
            ClipsFile clips = ArtFiles.Read<ClipsFile>(ArtFiles.ClipsPath);
            var problems = new List<string>();
            int models = 0;
            foreach (string path in Files("t:Model", ".fbx"))
            {
                var importer = (ModelImporter)AssetImporter.GetAtPath(path);
                Settle(importer, () =>
                {
                    ModelRules.Apply(importer);
                    if (ModelRules.IsAnimation(path))
                    {
                        importer.clipAnimations = ModelRules.ClipsOf(importer, clips);
                    }
                });
                Check(path, clips, problems);
                models++;
            }

            CheckAxes(problems);
            CheckSizes(problems);
            foreach (string problem in problems)
            {
                Debug.LogError("[SpeedRunner] art: " + problem);
            }

            Debug.Log("[SpeedRunner] art: " + pictures + " pictures, " + sounds + " sounds, " + models + " models, " + problems.Count + " problems");
            if (problems.Count > 0)
            {
                throw new InvalidOperationException(problems.Count + " problems, the first: " + problems[0]);
            }
        }

        private static List<string> Files(string filter, string ending)
        {
            var files = new List<string>();
            foreach (string guid in AssetDatabase.FindAssets(filter, new[] { ArtFiles.ArtFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (path.EndsWith(ending, StringComparison.OrdinalIgnoreCase) && !files.Contains(path))
                {
                    files.Add(path);
                }
            }

            files.Sort(StringComparer.Ordinal);
            return files;
        }

        // Imports again only when a rule changed something.
        private static void Settle(AssetImporter importer, Action apply)
        {
            string before = EditorJsonUtility.ToJson(importer);
            apply();
            if (EditorJsonUtility.ToJson(importer) != before)
            {
                importer.SaveAndReimport();
            }
        }

        private static void Check(string path, ClipsFile clips, List<string> problems)
        {
            string file = Path.GetFileNameWithoutExtension(path);
            if (ModelRules.IsAnimation(path))
            {
                var found = new HashSet<string>();
                foreach (UnityEngine.Object part in AssetDatabase.LoadAllAssetsAtPath(path))
                {
                    if (part is AnimationClip clip && !clip.empty)
                    {
                        found.Add(clip.name);
                    }
                }

                foreach (ClipEntry entry in clips.clips)
                {
                    if (entry.file == file && !found.Contains(entry.name))
                    {
                        problems.Add(file + ": clip " + entry.name + " is missing or empty");
                    }
                }

                return;
            }

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (model == null)
            {
                problems.Add(file + ": did not import as a model");
                return;
            }

            foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>(true))
            {
                Mesh mesh = renderer is SkinnedMeshRenderer skinned ? skinned.sharedMesh : renderer.GetComponent<MeshFilter>().sharedMesh;
                if (mesh == null || !mesh.HasVertexAttribute(VertexAttribute.Color))
                {
                    problems.Add(file + ": " + renderer.name + " has no vertex colours");
                }

                Material worn = renderer.sharedMaterial;
                if (worn == null || AssetDatabase.GetAssetPath(worn) != ModelRules.MaterialPathOf(path))
                {
                    problems.Add(file + ": " + renderer.name + " wears " + (worn == null ? "nothing" : worn.name) + " instead of " + ModelRules.MaterialPathOf(path));
                }

                Transform at = renderer.transform;
                if (Quaternion.Angle(at.rotation, Quaternion.identity) > 0.1f || (at.lossyScale - Vector3.one).magnitude > 0.001f)
                {
                    problems.Add(file + ": " + renderer.name + " is turned or scaled");
                }
            }
        }

        // The runner faces +Z: its left hand must lie at -X, its toes before the foot, its head above the hips.
        private static void CheckAxes(List<string> problems)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(Probe);
            if (model == null)
            {
                problems.Add("the probe " + Probe + " is missing");
                return;
            }

            Vector3 left = Bone(model, "LeftHand", problems);
            Vector3 right = Bone(model, "RightHand", problems);
            Vector3 foot = Bone(model, "LeftFoot", problems);
            Vector3 toes = Bone(model, "LeftToes", problems);
            Vector3 hips = Bone(model, "Hips", problems);
            Vector3 head = Bone(model, "Head", problems);
            if (left.x >= -0.1f || right.x <= 0.1f || toes.z <= foot.z || head.y <= hips.y + 0.1f)
            {
                problems.Add("wrong axes: left hand " + left + ", right hand " + right + ", foot " + foot + ", toes " + toes + ", hips " + hips + ", head " + head);
            }
        }

        private static Vector3 Bone(GameObject model, string bone, List<string> problems)
        {
            foreach (Transform part in model.GetComponentsInChildren<Transform>(true))
            {
                if (part.name == bone)
                {
                    return part.position;
                }
            }

            problems.Add("the probe has no bone " + bone);
            return Vector3.zero;
        }

        private static void CheckSizes(List<string> problems)
        {
            foreach (CharacterEntry entry in ArtFiles.Read<CharactersFile>(ArtFiles.CharactersPath).characters)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ArtFiles.ArtFolder + "/Characters/" + entry.file + ".fbx");
                if (model == null)
                {
                    problems.Add(entry.file + " is missing");
                    continue;
                }

                float top = 0f;
                foreach (SkinnedMeshRenderer part in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    top = Mathf.Max(top, part.sharedMesh.bounds.max.y);
                }

                float wanted = entry.top / Mathf.Max(0.01f, entry.scale);
                if (Mathf.Abs(top - wanted) > SizeError)
                {
                    problems.Add(entry.file + ": top at " + top.ToString("0.000") + " m, characters.json says " + wanted.ToString("0.000") + " m before the scale");
                }
            }
        }
    }
}
