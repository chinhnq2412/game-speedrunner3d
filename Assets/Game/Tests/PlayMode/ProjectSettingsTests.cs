using System.Reflection;
using NUnit.Framework;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>The settings ProjectSetup writes are the ones the game runs with.</summary>
    public sealed class ProjectSettingsTests
    {
        /// <summary>One fixed step is 1/60 s and the two layers of the kit exist.</summary>
        [Test]
        public void StepAndLayersAreSet()
        {
            Assert.That(Time.fixedDeltaTime, Is.EqualTo(1f / 60f).Within(1e-5f));
            Assert.That(LayerMask.NameToLayer("Player"), Is.GreaterThanOrEqualTo(8));
            Assert.That(LayerMask.NameToLayer("CameraBlocker"), Is.GreaterThanOrEqualTo(8));
        }

        /// <summary>Every quality level and the project's default use the pipeline asset of this game.</summary>
        [Test]
        public void OnePipelineForAll()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            Assert.That(pipeline != null ? pipeline.name : "none", Is.EqualTo("SR_Mobile_RPAsset"));
            for (int level = 0; level < QualitySettings.count; level++)
            {
                Assert.That(QualitySettings.GetRenderPipelineAssetAt(level), Is.SameAs(pipeline), QualitySettings.names[level]);
            }
        }

        /// <summary>
        /// The pipeline has none of the parts a phone pays for in every pixel: no HDR, no copies of depth and colour, and no extra pass
        /// such as ambient occlusion on its renderer. This assembly does not know the pipeline, so it asks for the values by name.
        /// </summary>
        [Test]
        public void ThePipelineStaysCheap()
        {
            RenderPipelineAsset pipeline = GraphicsSettings.defaultRenderPipeline;
            Assert.That(pipeline, Is.Not.Null);
            foreach (string name in new[] { "supportsHDR", "supportsCameraDepthTexture", "supportsCameraOpaqueTexture" })
            {
                PropertyInfo value = pipeline.GetType().GetProperty(name);
                Assert.That(value, Is.Not.Null, "the pipeline calls " + name + " something else now");
                Assert.That(value.GetValue(pipeline), Is.EqualTo(false), name);
            }

#if UNITY_EDITOR
            using (var asset = new SerializedObject(pipeline))
            {
                SerializedProperty renderers = asset.FindProperty("m_RendererDataList");
                Assert.That(renderers, Is.Not.Null);
                Assert.That(renderers.arraySize, Is.GreaterThan(0), "the pipeline has a renderer");
                for (int i = 0; i < renderers.arraySize; i++)
                {
                    using (var renderer = new SerializedObject(renderers.GetArrayElementAtIndex(i).objectReferenceValue))
                    {
                        Assert.That(renderer.FindProperty("m_RendererFeatures").arraySize, Is.EqualTo(0), renderer.targetObject.name + " draws extra passes");
                    }
                }
            }
#endif
        }
    }
}
