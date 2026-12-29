using System;
using System.Collections.Generic;
using System.IO;
using GameFactory.GameKit.Runtime;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Makes the list that joins each cue of the game with its clip. The id of a cue is the name of its file, and its loudness lies in the
    /// file as well, so there is nothing to keep in step by hand.
    /// </summary>
    public static class SoundLibrary
    {
        /// <summary>The list.</summary>
        public const string AssetPath = ArtFiles.DataFolder + "/SR_AudioCues.asset";

        /// <summary>Makes the list new from all cues in the folder of the sounds.</summary>
        /// <returns>The list.</returns>
        /// <exception cref="FileNotFoundException">There are no cues.</exception>
        public static AudioCueLibrary Build()
        {
            var cues = new List<AudioCue>();
            foreach (string guid in AssetDatabase.FindAssets("t:AudioClip", new[] { AudioRules.Folder }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (AudioRules.IsCue(path))
                {
                    cues.Add(new AudioCue(Path.GetFileNameWithoutExtension(path), AssetDatabase.LoadAssetAtPath<AudioClip>(path), 1f));
                }
            }

            if (cues.Count == 0)
            {
                throw new FileNotFoundException("no cues; make them with ArtSource/blender/sr_sounds.py", AudioRules.Folder);
            }

            cues.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            var library = AssetDatabase.LoadAssetAtPath<AudioCueLibrary>(AssetPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AudioCueLibrary>();
                AssetDatabase.CreateAsset(library, AssetPath);
            }

            library.Configure(cues.ToArray());
            EditorUtility.SetDirty(library);
            AssetDatabase.SaveAssetIfDirty(library);
            return library;
        }
    }
}
