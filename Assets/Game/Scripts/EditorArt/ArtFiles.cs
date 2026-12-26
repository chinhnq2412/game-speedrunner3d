using System;
using System.IO;
using UnityEditor;
using UnityEngine;

[assembly: System.Runtime.CompilerServices.InternalsVisibleTo("SpeedRunner.Editor")]

namespace SpeedRunner.EditorTools
{
    /// <summary>Paths of the art of this game, and the data files that describe it. Owner: lane B.</summary>
    public static class ArtFiles
    {
        /// <summary>Folder whose files the import rules touch. Nothing outside it is changed.</summary>
        public const string ArtFolder = "Assets/Game/Art";

        /// <summary>Generated materials and the noise texture.</summary>
        public const string MaterialFolder = ArtFolder + "/Materials";

        /// <summary>References for the key floor and the snow.</summary>
        public const string FloorArtPath = MaterialFolder + "/SR_FloorArt.asset";

        /// <summary>Folder of the shaders.</summary>
        public const string ShaderFolder = "Assets/Game/Shaders";

        /// <summary>Folder of the data files of the art.</summary>
        public const string DataFolder = "Assets/Game/Data/Art";

        /// <summary>Clip ranges of the animation files.</summary>
        public const string ClipsPath = DataFolder + "/clips.json";

        /// <summary>Sizes of the runners.</summary>
        public const string CharactersPath = DataFolder + "/characters.json";

        /// <summary>Whether a file belongs to the art of this game.</summary>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>True below the art folder.</returns>
        public static bool IsArt(string assetPath)
        {
            return assetPath != null && assetPath.StartsWith(ArtFolder + "/", StringComparison.Ordinal);
        }

        /// <summary>Reads a data file from the disk, so it works while the asset database is importing.</summary>
        /// <typeparam name="T">Class of the file.</typeparam>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>The content.</returns>
        /// <exception cref="FileNotFoundException">The file is missing.</exception>
        public static T Read<T>(string assetPath)
        {
            string file = Path.Combine(Directory.GetParent(Application.dataPath).FullName, assetPath);
            if (!File.Exists(file))
            {
                throw new FileNotFoundException("missing art data", assetPath);
            }

            return JsonUtility.FromJson<T>(File.ReadAllText(file));
        }

        /// <summary>Creates the folder of the generated materials when it is missing.</summary>
        public static void EnsureMaterialFolder()
        {
            if (!AssetDatabase.IsValidFolder(MaterialFolder))
            {
                AssetDatabase.CreateFolder(ArtFolder, "Materials");
            }
        }

        /// <summary>
        /// Runs a build step, logs "[SpeedRunner] name: done" or "FAILED", and ends a batch run with code 2 on an exception.
        /// </summary>
        /// <param name="step">Name of the step.</param>
        /// <param name="work">What to do.</param>
        internal static void Run(string step, Action work)
        {
            try
            {
                work();
                Debug.Log("[SpeedRunner] " + step + ": done");
            }
            catch (Exception exception)
            {
                Debug.LogException(exception);
                Debug.LogError("[SpeedRunner] " + step + ": FAILED " + exception.Message);
                if (Application.isBatchMode)
                {
                    EditorApplication.Exit(2);
                }
                else
                {
                    throw;
                }
            }
        }
    }

    /// <summary>clips.json, schema speedrunner.clips/1. Only what the import needs.</summary>
    [Serializable]
    internal sealed class ClipsFile
    {
        public string schema;
        public string skeleton;
        public int framesPerSecond;
        public ClipEntry[] clips;
    }

    /// <summary>One clip: part of the only take of a file.</summary>
    [Serializable]
    internal sealed class ClipEntry
    {
        public string name;
        public string file;
        public int firstFrame;
        public int lastFrame;
        public int loop;
        public int additive;
    }

    /// <summary>characters.json, schema speedrunner.characters/1. Only what the check needs.</summary>
    [Serializable]
    internal sealed class CharactersFile
    {
        public string schema;
        public CharacterEntry[] characters;
    }

    /// <summary>One runner: its file, and metres from the soles to the top of everything before the scale of the prefab.</summary>
    [Serializable]
    internal sealed class CharacterEntry
    {
        public string id;
        public string file;
        public float scale;
        public float top;
    }
}
