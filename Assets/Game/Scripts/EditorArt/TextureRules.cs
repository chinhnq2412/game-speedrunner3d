using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Import rules of the pictures below Assets/Game/Art (UNITY_PLAN.md section 7). The letter atlas holds distances, not
    /// colours: linear, one uncompressed channel, mips and anisotropic filtering, or letters break up at a flat angle. The pictures of the
    /// interface keep their full size; only those with an opacity are drawn smaller than they are and need mips.
    /// </summary>
    public sealed class TextureRules : AssetPostprocessor
    {
        /// <summary>Largest side of a picture in the world.</summary>
        public const int MostPixels = 512;

        /// <summary>Largest side of a picture of the interface.</summary>
        public const int MostInterfacePixels = 4096;

        /// <summary>Folder of the pictures of the interface.</summary>
        public const string InterfaceFolder = ArtFiles.ArtFolder + "/Interface";

        /// <summary>Anisotropic filtering of the letter atlas. The floor is seen at 15 to 30 degrees.</summary>
        public const int LetterAnisotropy = 8;

        private const string Letters = "tex-key-legends";

        private static readonly string[] Phones = { "Android", "iPhone" };

        /// <summary>Raised when a rule changes, so that Unity imports the pictures again.</summary>
        /// <returns>Version number.</returns>
        public override uint GetVersion()
        {
            return 2;
        }

        /// <summary>Whether a picture belongs to the interface and not to the world.</summary>
        /// <param name="assetPath">Path from "Assets".</param>
        /// <returns>True below the folder of the interface.</returns>
        public static bool IsInterface(string assetPath)
        {
            return assetPath != null && assetPath.StartsWith(InterfaceFolder + "/", StringComparison.Ordinal);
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
            bool interfaces = IsInterface(importer.assetPath);
            bool cutOut = interfaces && importer.assetPath.EndsWith(".png", StringComparison.OrdinalIgnoreCase);
            int most = interfaces ? MostInterfacePixels : MostPixels;
            importer.textureType = TextureImporterType.Default;
            importer.textureShape = TextureImporterShape.Texture2D;
            importer.sRGBTexture = !distances;
            importer.alphaSource = distances ? TextureImporterAlphaSource.None : TextureImporterAlphaSource.FromInput;
            importer.alphaIsTransparency = cutOut;
            importer.isReadable = false;
            importer.mipmapEnabled = !interfaces || cutOut;
            importer.streamingMipmaps = false;
            importer.mipmapFilter = TextureImporterMipFilter.BoxFilter;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.filterMode = FilterMode.Trilinear;
            importer.anisoLevel = distances ? LetterAnisotropy : 1;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.maxTextureSize = most;

            TextureImporterPlatformSettings usual = importer.GetDefaultPlatformTextureSettings();
            usual.maxTextureSize = most;
            usual.format = distances ? TextureImporterFormat.R8 : TextureImporterFormat.Automatic;
            usual.textureCompression = distances ? TextureImporterCompression.Uncompressed : TextureImporterCompression.CompressedHQ;
            importer.SetPlatformTextureSettings(usual);
            foreach (string phone in Phones)
            {
                TextureImporterPlatformSettings settings = importer.GetPlatformTextureSettings(phone);
                settings.overridden = true;
                settings.maxTextureSize = most;
                settings.format = distances ? TextureImporterFormat.R8 : cutOut ? TextureImporterFormat.ASTC_5x5 : TextureImporterFormat.ASTC_6x6;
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
