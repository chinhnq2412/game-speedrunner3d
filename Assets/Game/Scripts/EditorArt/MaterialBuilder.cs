using System;
using System.IO;
using SpeedRunner.Floor;
using UnityEditor;
using UnityEngine;

namespace SpeedRunner.EditorTools
{
    /// <summary>
    /// Writes all materials of the game from the palette and the legend atlas, the snow noise, and the asset that hands them to
    /// the key floor. Existing assets are refilled in place, so their GUIDs stay. Nobody edits these materials by hand: a colour
    /// is changed in sr-palette.json.
    /// </summary>
    public static class MaterialBuilder
    {
        /// <summary>Names of the materials.</summary>
        public const string KeyCap = "SR_KeyCap", Snow = "SR_Snow", Puff = "SR_Puff", Picture = "SR_Picture", VertexLit = "SR_VertexLit",
            VertexLitOpen = "SR_VertexLitOpen", MarkRing = "SR_MarkRing", MarkBand = "SR_MarkBand", MarkFlat = "SR_MarkFlat", Sign = "SR_Sign",
            Shade = "SR_Shade", VertexLitFade = "SR_VertexLitFade";

        /// <summary>Keyword of SR/VertexLit for what can fade: co-players near the camera, and Klonk behind Tavi.</summary>
        public const string Fades = "_SR_FADES";

        private const string NoisePath = ArtFiles.MaterialFolder + "/SR_SnowNoise.asset";
        private const string LegendsPath = ArtFiles.ArtFolder + "/Textures/tex-key-legends.png";
        private const string EffectsPath = ArtFiles.ArtFolder + "/Textures/tex-vfx.png";
        private const string PalettePath = ArtFiles.DataFolder + "/sr-palette.json";
        private const string KeycapsPath = ArtFiles.DataFolder + "/keycaps.json";
        private const string CellsPath = ArtFiles.DataFolder + "/legend-cells.json";
        private const float BankBand = 0.3f;
        private const float LetterMetres = 1f;
        private const float PictureOutline = 0.08f;
        private const float MipBias = -0.6f;

        // The tallest runner is 1.8 m high. The light over the Bank key begins above him and is full just below the Medal.
        private const float LightFrom = 1.9f, LightFull = 2.7f;
        private const int NoiseAnisotropy = 4;

        /// <summary>Path of a generated material.</summary>
        /// <param name="name">One of the names above.</param>
        /// <returns>Path from "Assets".</returns>
        public static string PathOf(string name)
        {
            return ArtFiles.MaterialFolder + "/" + name + ".mat";
        }

        /// <summary>Builds everything. Safe to run more than once. Editor main thread only.</summary>
        public static void Build()
        {
            ArtFiles.Run("MaterialBuilder.Build", () => BuildAll());
        }

        /// <summary>Builds everything and lets an exception pass.</summary>
        /// <returns>The asset for the key floor and the snow.</returns>
        internal static FloorArt BuildAll()
        {
            ArtFiles.EnsureMaterialFolder();
            var palette = ArtFiles.Read<PaletteData>(PalettePath);
            palette.Check();
            var cells = ArtFiles.Read<LegendCellsData>(CellsPath);
            cells.Check();
            var legends = Need<Texture2D>(LegendsPath);
            Texture2D noise = Noise();

            Material keys = Refill(KeyCap, "SR/KeyCap");
            keys.SetTexture("_Legends", legends);
            keys.SetTexture("_Noise", noise);
            keys.SetColor("_Amber", palette.Colour("amber"));
            keys.SetColor("_Coral", palette.Colour("coral"));
            keys.SetColor("_Aqua", palette.Colour("aqua"));
            keys.SetColor("_Cream", palette.Colour("cream"));
            keys.SetColor("_Ink", palette.Colour("ink"));
            keys.SetColor("_Lit", palette.Colour("letterLit"));
            keys.SetColor("_Snow", palette.Colour("snow"));
            keys.SetColor("_Track", palette.Colour("track"));
            keys.SetVector("_BankCell", Cell(cells, "bank", BankBand));
            keys.SetVector("_GoCell", Cell(cells, "go", 0f));
            keys.SetVector("_Legend", new Vector4(LetterMetres, Cell(cells, "A", 0f).z, PictureOutline, MipBias));

            Material snow = Refill(Snow, "SR/Snow");
            snow.SetTexture("_Noise", noise);

            Material puff = Refill(Puff, "SR/Particle");
            puff.SetFloat("_Shape", 1f);
            puff.SetTexture("_Noise", noise);
            puff.SetColor("_Shade", palette.Colour("snowShade"));

            Material shade = Refill(Shade, "SR/Shade");
            shade.SetColor("_Ink", palette.Colour("ink"));

            Material picture = Refill(Picture, "SR/Particle");
            picture.SetFloat("_Shape", 0f);
            picture.SetFloat("_Lit", 0f);
            picture.SetTexture("_Noise", noise);
            picture.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(EffectsPath));

            Refill(VertexLit, "SR/VertexLit").SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            Refill(VertexLitOpen, "SR/VertexLit").SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Off);
            Material fades = Refill(VertexLitFade, "SR/VertexLit");
            fades.SetFloat("_Cull", (float)UnityEngine.Rendering.CullMode.Back);
            fades.EnableKeyword(Fades);

            Mark(MarkFlat, 0f, palette).SetVector("_Lift", new Vector4(LightFrom, LightFull, 0f, 0f));
            Mark(MarkRing, 1f, palette);
            Mark(MarkBand, 2f, palette);

            Material sign = Refill(Sign, "SR/SignSdf");
            sign.SetTexture("_Legends", legends);
            sign.SetColor("_Ink", palette.Colour("cream"));
            sign.SetColor("_Outline", palette.Colour("ink"));

            FloorArt art = AssetDatabase.LoadAssetAtPath<FloorArt>(ArtFiles.FloorArtPath);
            if (art == null)
            {
                art = ScriptableObject.CreateInstance<FloorArt>();
                AssetDatabase.CreateAsset(art, ArtFiles.FloorArtPath);
            }

            art.Set(keys, snow, puff, shade, Need<TextAsset>(KeycapsPath), Need<TextAsset>(PalettePath));
            EditorUtility.SetDirty(art);
            AssetDatabase.SaveAssets();
            art.Check();
            Debug.Log("[SpeedRunner] materials: 12, noise " + noise.width + " px with " + noise.mipmapCount + " mips, letters " + legends.width + " px " + legends.format);
            return art;
        }

        private static Material Mark(string name, float shape, PaletteData palette)
        {
            Material mark = Refill(name, "SR/Mark");
            mark.SetFloat("_Shape", shape);
            mark.SetColor("_Body", palette.Colour("coral"));
            mark.SetColor("_Edge", palette.Colour("ink"));
            mark.SetColor("_Tooth", palette.Colour("white"));
            return mark;
        }

        // Number of the cell, metres it covers, range of its field, and one more value for the shader.
        private static Vector4 Cell(LegendCellsData cells, string name, float extra)
        {
            int at = Array.IndexOf(cells.name, name);
            if (at < 0)
            {
                throw new InvalidDataException("legend-cells.json has no cell " + name);
            }

            return new Vector4(at, cells.metres[at], cells.range[at], extra);
        }

        private static Material Refill(string name, string shaderName)
        {
            Shader shader = Shader.Find(shaderName);
            if (shader == null)
            {
                throw new InvalidOperationException("shader " + shaderName + " is missing");
            }

            string path = PathOf(name);
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                // Back to the values of the shader file, so nothing set by hand stays behind.
                var fresh = new Material(shader);
                material.shader = shader;
                material.CopyPropertiesFromMaterial(fresh);
                UnityEngine.Object.DestroyImmediate(fresh);
            }

            material.name = name;
            material.enableInstancing = false;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D Noise()
        {
            Texture2D noise = AssetDatabase.LoadAssetAtPath<Texture2D>(NoisePath);
            bool isNew = noise == null;
            if (isNew)
            {
                noise = new Texture2D(SnowShape.TextureSize, SnowShape.TextureSize, TextureFormat.RGBA32, true, true);
            }

            noise.name = Path.GetFileNameWithoutExtension(NoisePath);
            noise.wrapMode = TextureWrapMode.Repeat;
            noise.filterMode = FilterMode.Trilinear;
            noise.anisoLevel = NoiseAnisotropy;
            noise.SetPixelData(SnowShape.NoiseTexels(), 0);
            noise.Apply(true, false);
            if (isNew)
            {
                AssetDatabase.CreateAsset(noise, NoisePath);
            }

            EditorUtility.SetDirty(noise);
            return noise;
        }

        private static T Need<T>(string path)
            where T : UnityEngine.Object
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(path);
            return asset != null ? asset : throw new FileNotFoundException("missing asset", path);
        }
    }
}
