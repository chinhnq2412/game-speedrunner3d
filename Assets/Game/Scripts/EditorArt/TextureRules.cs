using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Import rules of the pictures below Assets/Game/Art (UNITY_PLAN.md section 7). The letter atlas holds distances, not
    /// colours: linear, one uncompressed channel, mips and anisotropic filtering, or letters break up at a flat angle.
    /// </summary>
    public sealed class TextureRules : AssetPostprocessor
    {
        /// <summary>Largest side of a picture in the world.</summary>
        public const int MostPixels = 512;

        /// <summary>Anisotropic filtering of the letter atlas. The floor is seen at 15 to 30 degrees.</summary>
        public const int LetterAnisotropy = 8;

        private const string Letters = "tex-key-legends";

        private static readonly string[] Phones = { "Android", "iPhone" };

        /// <summary>Raised when a rule changes, so that Unity imports the pictures again.</summary>
        /// <returns>Version number.</returns>
        public override uint GetVersion()
        {
            return 1;
        }

        /// <summary>Whether a picture is an atlas of distances.</summary>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>True for the letter atlas.</returns>
        public static bool IsDistanceField(string assetPath)
        {
            return Path.GetFileNameWithoutExtension(assetPath).Equals(Letters, StringComparison.Ordinal);
        }

        /// <summary>Writes the rules onto the importer of a picture.</summary>
        /// <param name="importer">Importer of a file below the art folder.</param>
        public static void Apply(TextureImporter importer)
        {
            bool distances = IsDistanceField(importer.assetPath);
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = !distances;
            importer.alphaSource = distances ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = false;
            importer.isReadable = false;
            importer.mipmapEnabled = true;
            importer.streamingMipmaps = false;
            importer.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = distances ? LetterAnisotropy : 1;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = MostPixels;

            TextureImporterPlatformSettings usual = importer.GetDefaultPlatformTextureSettings();
            usual.maxTextureSize = MostPixels;
            usual.format = distances ? TextureImporterFormat.R8 : TextureImporterFormat.Automatic;
            usual.textureCompression = distances ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(usual);
            foreach (string phone in Phones)
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = MostPixels;
                settings.format = distances ? TextureImporterFormat.R8 : TextureImporterFormat.ASTC_6x6;
                settings.textureCompression = distances ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
                importer.SetPlatformTextureSettings(settings);
            }
        }

        private void OnPreprocessTexture()
        {
            if (ArtFiles.IsArt(assetPath))
            {
                Apply((TextureImporter)assetImporter);
            }
        }
    }
}
