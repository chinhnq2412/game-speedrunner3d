using System;
using System.IO;
using GameFactory.GameKit.EditorTools;
using GameFactory.GameKit.Runtime;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// First step of the project: player and quality settings, the tuning asset of the kit, the mobile pipeline asset and the
    /// scene list (docs/designs/speed-runner/UNITY_PLAN.md section 2.3). Everything goes through Editor APIs. Existing assets are
    /// refilled in place, so their GUIDs stay. The way of copying the pipeline asset and of setting the quality levels follows
    /// RenderSetupBuilder of the archived project PrisonEscape3D.
    /// </summary>
    public static class ProjectSetup
    {
        /// <summary>Folder of the settings assets of this game.</summary>
        public const string SettingsFolder = "Assets/Game/Settings";

        /// <summary>Tuning asset that the kit's bootstrapper needs.</summary>
        public const string KitTuningPath = SettingsFolder + "/SR_KitTuning.asset";

        /// <summary>Pipeline asset of both quality levels.</summary>
        public const string PipelinePath = SettingsFolder + "/SR_Mobile_RPAsset.asset";

        /// <summary>The only scene of the build.</summary>
        public const string WorldScenePath = "Assets/Game/Scenes/World.unity";

        /// <summary>Company name of the player settings; the kit does not set it.</summary>
        public const string CompanyName = "GameFactory";

        private const string TemplatePipelinePath = "Assets/Settings/Mobile_RPAsset.asset";
        private const float CapsuleRadius = 0.40f;
        private const int EffectVoices = 12;
        private const float GroundAcceleration = 60f;
        private const float GroundDeceleration = 80f;
        private const float LookDegreesPerPixel = 0.15f;
        private const int MsaaSamples = 4;
        private const float RenderScale = 0.8f;
        private const int ShadowMapSize = 1024;
        private const float ShadowDistance = 40f;

        /// <summary>
        /// Writes all settings and logs them. Safe to run more than once. Editor main thread only; in batch mode an error ends
        /// the Editor with code 2.
        /// </summary>
        public static void Apply()
        {
            try
            {
                EnsureFolder(SettingsFolder);
                EnsureFolder(Path.GetDirectoryName(WorldScenePath).Replace('\\', '/'));

                // The kit marks the player settings as changed and saves them, so the company name goes first.
                PlayerSettings.companyName = CompanyName;
                KitProjectSettings.Apply();

                KitTuning tuning = ApplyKitTuning();
                UniversalRenderPipelineAsset pipeline = ApplyPipeline();
                int levels = AssignToAllQualityLevels(pipeline);
                bool created = EnsureWorldScene();
                EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(WorldScenePath, true) };
                AssetDatabase.SaveAssets();

                Debug.Log($"[ProjectSetup] company={PlayerSettings.companyName} product={PlayerSettings.productName} colour={PlayerSettings.colorSpace} " +
                          $"tuning: radius {tuning.Movement.Radius:R}, up {tuning.Movement.GroundAcceleration:R}, down {tuning.Movement.GroundDeceleration:R}, " +
                          $"look {tuning.Look.DegreesPerReferencePixel:R}, pause {tuning.Input.PauseHitSize:R}");
                Debug.Log($"[ProjectSetup] pipeline {PipelinePath}: msaa {pipeline.msaaSampleCount}, hdr {pipeline.supportsHDR}, " +
                          $"additional lights {pipeline.additionalLightsRenderingMode}, scale {pipeline.renderScale:R}, shadow map {pipeline.mainLightShadowmapResolution}, " +
                          $"distance {pipeline.shadowDistance:R}, cascades {pipeline.shadowCascadeCount}, batcher {pipeline.useSRPBatcher}, quality levels {levels}");
                Debug.Log($"[ProjectSetup] scenes: {EditorBuildSettings.scenes.Length} listed, {WorldScenePath} {(created ? "created empty" : "kept")}");
                Debug.Log("[SpeedRunner] ProjectSetup.Apply: done");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.LogError("[SpeedRunner] ProjectSetup.Apply: FAILED");
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(2);
                }
            }
        }

        /// <summary>Writes the numbers of the kit that differ from its defaults.</summary>
        /// <returns>The tuning.</returns>
        public static KitTuning ApplyKitTuning()
        {
            KitTuning tuning = AssetDatabase.LoadAssetAtPath<KitTuning>(KitTuningPath);
            if (tuning == null)
            {
                tuning = KitTuning.CreateDefault();
                AssetDatabase.CreateAsset(tuning, KitTuningPath);
            }

            tuning.ResetToDefaults();
            tuning.Movement.Radius = CapsuleRadius;
            tuning.Movement.GroundAcceleration = GroundAcceleration;
            tuning.Movement.GroundDeceleration = GroundDeceleration;
            tuning.Look.DegreesPerReferencePixel = LookDegreesPerPixel;

            // The kit's pause area is at the top left; this game has its own button at the top right.
            tuning.Input.PauseHitSize = 0f;

            // Steps, snow and co-players together would push a warning of two seconds out of the kit's eight voices.
            tuning.Feedback.EffectVoices = EffectVoices;
            EditorUtility.SetDirty(tuning);
            return tuning;
        }

        private static UniversalRenderPipelineAsset ApplyPipeline()
        {
            // The copy is made once. The template's own assets stay as they are.
            if (AssetDatabase.LoadMainAssetAtPath(PipelinePath) == null && !AssetDatabase.CopyAsset(TemplatePipelinePath, PipelinePath))
            {
                throw new InvalidOperationException("Could not copy " + TemplatePipelinePath + " to " + PipelinePath + ".");
            }

            UniversalRenderPipelineAsset pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(PipelinePath);
            if (pipeline == null)
            {
                throw new InvalidOperationException(PipelinePath + " is not a pipeline asset.");
            }

            pipeline.msaaSampleCount = MsaaSamples;
            pipeline.supportsHDR = false;
            pipeline.renderScale = RenderScale;
            pipeline.mainLightShadowmapResolution = ShadowMapSize;
            pipeline.shadowDistance = ShadowDistance;
            pipeline.shadowCascadeCount = 1;
            pipeline.useSRPBatcher = true;

            // This field has no public setter.
            var serialized = new SerializedObject(pipeline);
            SerializedProperty lights = serialized.FindProperty("m_AdditionalLightsRenderingMode");
            if (lights == null)
            {
                throw new InvalidOperationException("The pipeline asset has no field for additional lights.");
            }

            lights.intValue = (int)LightRenderingMode.Disabled;
            serialized.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);
            return pipeline;
        }

        private static int AssignToAllQualityLevels(RenderPipelineAsset pipeline)
        {
            int current = QualitySettings.GetQualityLevel();
            int count = QualitySettings.names.Length;
            for (int i = 0; i < count; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }

            QualitySettings.SetQualityLevel(current, false);

            // What a new quality level and every tool without a level would take; the template has its own asset here.
            GraphicsSettings.defaultRenderPipeline = pipeline;
            return count;
        }

        // The build list needs a file. WorldBuilder fills this scene later and keeps its GUID.
        private static bool EnsureWorldScene()
        {
            if (AssetDatabase.LoadAssetAtPath<SceneAsset>(WorldScenePath) != null)
            {
                return false;
            }

            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            if (!EditorSceneManager.SaveScene(scene, WorldScenePath))
            {
                throw new InvalidOperationException("Could not save " + WorldScenePath + ".");
            }

            return true;
        }

        private static void EnsureFolder(string folder)
        {
            if (AssetDatabase.IsValidFolder(folder))
            {
                return;
            }

            string parent = Path.GetDirectoryName(folder).Replace('\\', '/');
            EnsureFolder(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(folder));
        }
    }
}
