using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Import rules of the models below Assets/Game/Art (UNITY_PLAN.md section 7): scale 1, axes as in the file, no tangents, not
    /// readable, no colliders, cameras or lights, no second UV set, our materials by name, Generic rig, clips from clips.json.
    /// The rules run by themselves with every import; <see cref="ArtImport"/> applies them again in a fixed order.
    /// </summary>
    public sealed class ModelRules : AssetPostprocessor
    {
        /// <summary>The only material name in our model files.</summary>
        public const string FileMaterial = "sr-vertex";

        private const string AnimationPart = "/Animation/";
        private const string CharacterPart = "/Characters/";
        private const string SnowStart = "snow-";
        private const float CurveError = 0.5f;

        /// <summary>Raised when a rule changes, so that Unity imports the models again.</summary>
        /// <returns>Version number.</returns>
        public override uint GetVersion()
        {
            return 1;
        }

        /// <summary>Writes the rules onto the importer of a model.</summary>
        /// <param name="importer">Importer of a file below the art folder.</param>
        public static void Apply(ModelImporter importer)
        {
            string path = importer.assetPath;
            bool animation = IsAnimation(path);
            bool character = path.Contains(CharacterPart);
            importer.globalScale = 1f;
            importer.useFileScale = true;
            importer.useFileUnits = true;
            importer.bakeAxisConversion = false;
            importer.preserveHierarchy = animation || character;
            importer.importCameras = false;
            importer.importLights = false;
            importer.importVisibility = false;
            importer.importBlendShapes = character;
            importer.importBlendShapeNormals = ModelImporterNormals.None;
            importer.importNormals = ModelImporterNormals.Import;
            importer.importTangents = ModelImporterTangents.None;
            importer.generateSecondaryUV = false;
            importer.addCollider = false;
            importer.isReadable = false;
            importer.meshCompression = ModelImporterMeshCompression.Off;
            importer.optimizeMeshPolygons = true;
            importer.optimizeMeshVertices = true;
            importer.weldVertices = true;
            importer.keepQuads = false;
            importer.importConstraints = false;
            importer.importAnimatedCustomProperties = false;
            importer.importAnimation = animation;
            importer.animationType = animation || character ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            importer.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            importer.optimizeGameObjects = false;
            importer.materialImportMode = animation ? ModelImporterMaterialImportMode.None : ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            if (animation)
            {
                importer.resampleCurves = true;
                importer.animationCompression = ModelImporterAnimationCompression.Optimal;
                importer.animationRotationError = CurveError;
                importer.animationPositionError = CurveError;
                importer.animationScaleError = CurveError;
            }
            else
            {
                Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPathOf(path));
                if (material != null)
                {
                    importer.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), FileMaterial), material);
                }
            }
        }

        /// <summary>Whether a file holds only animation.</summary>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>True for the files in the animation folder.</returns>
        public static bool IsAnimation(string assetPath)
        {
            return assetPath.Contains(AnimationPart);
        }

        /// <summary>
        /// The material a model wears: open snow for the drifts, banks and ground, the vertex colour material for everything else. The snow hut
        /// is a prop like the walls beside it: its snow is smooth, and it has a door frame.
        /// </summary>
        /// <param name="assetPath">Path of the model.</param>
        /// <returns>Path of the material.</returns>
        public static string MaterialPathOf(string assetPath)
        {
            string file = Path.GetFileNameWithoutExtension(assetPath);
            bool snow = file.StartsWith(SnowStart, StringComparison.Ordinal) && !file.StartsWith(PropList.SnowHut, StringComparison.Ordinal);
            return snow ? MaterialBuilder.PathOf(MaterialBuilder.Snow) : MaterialBuilder.PathOf(MaterialBuilder.VertexLit);
        }

        /// <summary>Cuts the only take of an animation file into its clips. Works from the first import on.</summary>
        /// <param name="importer">Importer that already knows its take.</param>
        /// <param name="data">Content of clips.json.</param>
        /// <returns>The clips of this file.</returns>
        /// <exception cref="InvalidOperationException">The file has no take, or clips.json has no clip for it.</exception>
        internal static ModelImporterClipAnimation[] ClipsOf(ModelImporter importer, ClipsFile data)
        {
            ModelImporterClipAnimation[] takes = importer.defaultClipAnimations;
            if (takes == null || takes.Length == 0)
            {
                throw new InvalidOperationException(importer.assetPath + " has no take");
            }

            string file = Path.GetFileNameWithoutExtension(importer.assetPath);
            var clips = new List<ModelImporterClipAnimation>();
            foreach (ClipEntry entry in data.clips)
            {
                if (entry.file != file)
                {
                    continue;
                }

                bool loop = entry.loop != 0;
                clips.Add(new ModelImporterClipAnimation
                {
                    name = entry.name,
                    takeName = takes[0].takeName,
                    firstFrame = entry.firstFrame,
                    lastFrame = entry.lastFrame,
                    loopTime = loop,
                    loopPose = false,
                    wrapMode = loop ? WrapMode.Loop : WrapMode.Once,
                    hasAdditiveReferencePose = entry.additive != 0,
                    additiveReferencePoseFrame = entry.additive != 0 ? entry.firstFrame : 0f
                });
            }

            if (clips.Count == 0)
            {
                throw new InvalidOperationException("clips.json has no clip in " + file);
            }

            return clips.ToArray();
        }

        private void OnPreprocessModel()
        {
            if (ArtFiles.IsArt(assetPath))
            {
                Apply((ModelImporter)assetImporter);
            }
        }

        private void OnPreprocessAnimation()
        {
            if (ArtFiles.IsArt(assetPath) && IsAnimation(assetPath))
            {
                context.DependsOnSourceAsset(ArtFiles.ClipsPath);
                var importer = (ModelImporter)assetImporter;
                importer.clipAnimations = ClipsOf(importer, ArtFiles.Read<ClipsFile>(ArtFiles.ClipsPath));
            }
        }
    }
}
