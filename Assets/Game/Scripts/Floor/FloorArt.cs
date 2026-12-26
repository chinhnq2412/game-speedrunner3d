using System;
using UnityEngine;

namespace SpeedRunner.Floor
{
    /// <summary>
    /// Everything the floor and the snow need from the project folder: the materials and the data files of the art scripts.
    /// The asset is written by the material builder of the EditorArt assembly; nobody fills it by hand.
    /// </summary>
    public sealed class FloorArt : ScriptableObject
    {
        [Header("Materials")]
        [SerializeField] private Material _keyCap;
        [SerializeField] private Material _snow;
        [SerializeField] private Material _puff;
        [SerializeField] private Material _shade;

        [Header("Data written by the art scripts")]
        [SerializeField] private TextAsset _keycaps;
        [SerializeField] private TextAsset _palette;

        /// <summary>Material of the keys. Each key group uses its own copy, because each has its own state texture.</summary>
        public Material KeyCap => _keyCap;

        /// <summary>Material of open snow, decks and crowns.</summary>
        public Material Snow => _snow;

        /// <summary>Material of the puffs.</summary>
        public Material Puff => _puff;

        /// <summary>Material of the soft shades below the feet.</summary>
        public Material Shade => _shade;

        /// <summary>Sets every reference at once. For the builder and for tests.</summary>
        /// <param name="keyCap">Material with SR/KeyCap.</param>
        /// <param name="snow">Material with SR/Snow.</param>
        /// <param name="puff">Material with SR/Particle.</param>
        /// <param name="shade">Material with SR/Shade.</param>
        /// <param name="keycaps">keycaps.json.</param>
        /// <param name="palette">sr-palette.json.</param>
        public void Set(Material keyCap, Material snow, Material puff, Material shade, TextAsset keycaps, TextAsset palette)
        {
            _keyCap = keyCap;
            _snow = snow;
            _puff = puff;
            _shade = shade;
            _keycaps = keycaps;
            _palette = palette;
        }

        /// <summary>Reads and checks the cap shapes.</summary>
        /// <returns>The shapes.</returns>
        /// <exception cref="InvalidOperationException">The asset is incomplete.</exception>
        public KeycapsData ReadKeycaps()
        {
            var data = JsonUtility.FromJson<KeycapsData>(Text(_keycaps, "keycaps.json"));
            data.Check();
            return data;
        }

        /// <summary>Reads and checks the colours.</summary>
        /// <returns>The colours.</returns>
        /// <exception cref="InvalidOperationException">The asset is incomplete.</exception>
        public PaletteData ReadPalette()
        {
            var data = JsonUtility.FromJson<PaletteData>(Text(_palette, "sr-palette.json"));
            data.Check();
            return data;
        }

        /// <summary>Stops with a clear sentence when a reference is missing.</summary>
        /// <exception cref="InvalidOperationException">The asset is incomplete.</exception>
        public void Check()
        {
            if (_keyCap == null || _snow == null || _puff == null || _shade == null)
            {
                throw new InvalidOperationException(name + " has no materials: run SpeedRunner.EditorTools.MaterialBuilder.Build");
            }

            Text(_keycaps, "keycaps.json");
            Text(_palette, "sr-palette.json");
        }

        private string Text(TextAsset asset, string file)
        {
            if (asset == null)
            {
                throw new InvalidOperationException(name + " has no " + file + ": run SpeedRunner.EditorTools.MaterialBuilder.Build");
            }

            return asset.text;
        }
    }
}
