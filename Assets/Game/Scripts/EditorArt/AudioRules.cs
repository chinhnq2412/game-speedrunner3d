using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Import rules of the sounds below Assets/Game/Art/Audio. A cue is short and is kept ready in memory; the music is read from the disk
    /// while it plays.
    /// </summary>
    public sealed class AudioRules : AssetPostprocessor
    {
        /// <summary>Folder of the sounds.</summary>
        public const string Folder = ArtFiles.ArtFolder + "/Audio";

        private const string Music = "mus-", Loop = "-loop";
        private const float MusicQuality = 0.5f;

        /// <summary>Raised when a rule changes, so that Unity imports the sounds again.</summary>
        /// <returns>Version number.</returns>
        public override uint GetVersion()
        {
            return 1;
        }

        /// <summary>Whether a sound is a piece of music.</summary>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>True for the two pieces.</returns>
        public static bool IsMusic(string assetPath)
        {
            return Path.GetFileName(assetPath).StartsWith(Music, StringComparison.Ordinal);
        }

        /// <summary>Whether a sound is a cue, which the audio service of the kit plays once.</summary>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>False for the music and for the loops of the machines.</returns>
        public static bool IsCue(string assetPath)
        {
            return !IsMusic(assetPath) && !Path.GetFileNameWithoutExtension(assetPath).EndsWith(Loop, StringComparison.Ordinal);
        }

        /// <summary>Writes the rules onto the importer of a sound.</summary>
        /// <param name="importer">Importer of a file below the folder of the sounds.</param>
        public static void Apply(AudioImporter importer)
        {
            bool music = IsMusic(importer.assetPath);

            // Forcing to mono would also raise every cue to full loudness, and the mix would be gone. The cues are mono files already.
            importer.forceToMono = false;
            importer.ambisonic = false;
            importer.loadInBackground = false;
            AudioImporterSampleSettings settings = importer.defaultSampleSettings;
            settings.loadType = music ? AudioClipLoadType.Streaming : AudioClipLoadType.DecompressOnLoad;
            settings.compressionFormat = music ? AudioCompressionFormat.Vorbis : AudioCompressionFormat.ADPCM;
            settings.quality = music ? MusicQuality : 1f;
            settings.sampleRateSetting = AudioSampleRateSetting.PreserveSampleRate;
            settings.preloadAudioData = !music;
            importer.defaultSampleSettings = settings;
        }

        private void OnPreprocessAudio()
        {
            if (ArtFiles.IsArt(assetPath))
            {
                Apply((AudioImporter)assetImporter);
            }
        }
    }
}
