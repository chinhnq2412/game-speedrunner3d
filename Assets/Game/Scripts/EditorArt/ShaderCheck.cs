using System;
using System.Collections.Generic;
using System.IO;
using SpeedRunner.Floor;
using UnityEditor;
using UnityEditor.Rendering;
using UnityEngine;
using UnityEngine.Rendering;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Step "ShaderCheck.Run" of UNITY_PLAN.md section 8.2. The compile check of the C# code does not see shaders, and a broken
    /// one shows only as pink. This reads the messages of the importer and compiles each pass for the phones and the Editor.
    /// </summary>
    public static class ShaderCheck
    {
        private static readonly (ShaderCompilerPlatform Platform, BuildTarget Target, string Name)[] Places =
        {
            (ShaderCompilerPlatform.Metal, BuildTarget.StandaloneOSX, "Metal, Editor"),
            (ShaderCompilerPlatform.Metal, BuildTarget.iOS, "Metal, iOS"),
            (ShaderCompilerPlatform.Vulkan, BuildTarget.Android, "Vulkan"),
            (ShaderCompilerPlatform.GLES3x, BuildTarget.Android, "OpenGL ES 3")
        };

        // Without anything; what the game uses: one shadow cascade, linear fog; the same on a runner that can fade, on shoes, on keys that move, and with soft shadows.
        private static readonly string[][] Variants =
        {
            Array.Empty<string>(),
            new[] { "_MAIN_LIGHT_SHADOWS", "FOG_LINEAR" },
            new[] { "_MAIN_LIGHT_SHADOWS", "FOG_LINEAR", MaterialBuilder.Fades },
            new[] { "_MAIN_LIGHT_SHADOWS", "FOG_LINEAR", MaterialBuilder.Slots },
            new[] { "_MAIN_LIGHT_SHADOWS", "FOG_LINEAR", KeyFloor.Moves },
            new[] { "_MAIN_LIGHT_SHADOWS", "_SHADOWS_SOFT", "FOG_LINEAR" }
        };

        /// <summary>Checks all shaders of the game. In batch mode a fault ends the Editor with code 2.</summary>
        public static void Run()
        {
            ArtFiles.Run("ShaderCheck.Run", Check);
        }

        private static void Check()
        {
            var faults = new List<string>();
            int shaders = 0;
            int compiled = 0;
            foreach (string guid in AssetDatabase.FindAssets("t:Shader", new[] { ArtFiles.ShaderFolder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport);
                var shader = AssetDatabase.LoadAssetAtPath<Shader>(path);
                shaders++;
                foreach (ShaderMessage message in ShaderUtil.GetShaderMessages(shader))
                {
                    Note(shader.name, message, faults);
                }

                if (ShaderUtil.ShaderHasError(shader) || !shader.isSupported)
                {
                    faults.Add(shader.name + ": has an error or is not supported here");
                }

                compiled += CompileAll(shader, faults);
            }

            foreach (string fault in faults)
            {
                Debug.LogError("[SpeedRunner] shader: " + fault);
            }

            Debug.Log("[SpeedRunner] shaders: " + shaders + ", compiled programs " + compiled + ", faults " + faults.Count);
            if (shaders == 0 || faults.Count > 0)
            {
                throw new InvalidDataException(shaders == 0 ? "no shader found" : faults.Count + " faults, the first: " + faults[0]);
            }
        }

        private static int CompileAll(Shader shader, List<string> faults)
        {
            int compiled = 0;
            ShaderData.Subshader content = ShaderUtil.GetShaderData(shader).GetSubshader(0);
            for (int i = 0; i < content.PassCount; i++)
            {
                ShaderData.Pass pass = content.GetPass(i);
                foreach ((ShaderCompilerPlatform platform, BuildTarget target, string place) in Places)
                {
                    foreach (string[] keywords in Variants)
                    {
                        foreach (ShaderType stage in new[] { ShaderType.Vertex, ShaderType.Fragment })
                        {
                            ShaderData.VariantCompileInfo result = pass.CompileVariant(stage, keywords, platform, target);
                            compiled++;
                            string where = shader.name + ", pass " + pass.Name + ", " + stage + ", " + place + ", [" + string.Join(" ", keywords) + "]";
                            if (!result.Success)
                            {
                                faults.Add(where + ": did not compile");
                            }

                            foreach (ShaderMessage message in result.Messages)
                            {
                                Note(where, message, faults);
                            }
                        }
                    }
                }
            }

            return compiled;
        }

        private static void Note(string where, ShaderMessage message, List<string> faults)
        {
            string text = where + ", line " + message.line + ": " + message.message;
            if (message.severity == ShaderCompilerMessageSeverity.Error)
            {
                faults.Add(text);
            }
            else
            {
                Debug.LogWarning("[SpeedRunner] shader: " + text);
            }
        }
    }
}
