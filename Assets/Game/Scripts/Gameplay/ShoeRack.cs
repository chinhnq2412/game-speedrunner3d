using System;
using System.Globalization;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The colours of the eight pairs of sneakers in the order of the shop, as the pictures of the shop show them (source/blender/s_sprite.py
    /// of the design). Alpha 255 is a lit surface; a lower one glows by itself.
    /// </summary>
    public readonly struct ShoePair
    {
        /// <summary>Number of pairs.</summary>
        public const int Count = 8;

        // How much of a glowing sole is lit by the sun, as on the model.
        private const byte Glows = 140;

        // Upper, toe, heel and sole: a colour of the palette or six digits; the last word tells whether the sole glows.
        private static readonly (string Upper, string Toe, string Heel, string Sole, bool Glows)[] All =
        {
            ("cream", "C9C7D4", "C9C7D4", "white", false), ("F2B66B", "8A5A2B", "8A5A2B", "amber", false), ("white", "aqua", "aqua", "amber", true),
            ("FF5C5C", "white", "white", "FFE08A", false), ("FF9A3C", "FFD85A", "B3221F", "sun", true), ("violet", "amber", "ink", "amber", true),
            ("aqua", "white", "indigo", "sun", true), ("amber", "cream", "pink", "sun", true)
        };

        private ShoePair(Color32 upper, Color32 toe, Color32 heel, Color32 sole)
        {
            Upper = upper;
            Toe = toe;
            Heel = heel;
            Sole = sole;
        }

        /// <summary>Colour of the upper.</summary>
        public Color32 Upper { get; }

        /// <summary>Colour of the toe cap and the collar.</summary>
        public Color32 Toe { get; }

        /// <summary>Colour of the heel.</summary>
        public Color32 Heel { get; }

        /// <summary>Colour of the sole.</summary>
        public Color32 Sole { get; }

        /// <summary>Gives a pair.</summary>
        /// <param name="number">Its number in the shop, from 1.</param>
        /// <param name="palette">All colours.</param>
        /// <returns>Its colours (sRGB).</returns>
        public static ShoePair Of(int number, PaletteData palette)
        {
            (string upper, string toe, string heel, string sole, bool glows) = All[Mathf.Clamp(number, 1, Count) - 1];
            Color32 ground = Colour(sole, palette);
            ground.a = glows ? Glows : byte.MaxValue;
            return new ShoePair(Colour(upper, palette), Colour(toe, palette), Colour(heel, palette), ground);
        }

        private static Color32 Colour(string name, PaletteData palette)
        {
            if (!int.TryParse(name, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int value) || name.Length != 6)
            {
                return palette.Colour(name);
            }

            return new Color32((byte)(value >> 16), (byte)(value >> 8), (byte)value, byte.MaxValue);
        }
    }

    /// <summary>
    /// Shows the pair that Tavi wears: on his feet, and on the five stands of Sneaker Row, which hold the worn pair, the next one and those
    /// after it, each with its sign and its light. All that stands there in one case is one object, made with the scene; the shoes on his feet
    /// take their colours from the material.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ShoeRack : MonoBehaviour
    {
        private static readonly int[] Slots =
        {
            Shader.PropertyToID("_Slot0"), Shader.PropertyToID("_Slot1"), Shader.PropertyToID("_Slot2"), Shader.PropertyToID("_Slot3")
        };

        [Tooltip("The shoes of the model of Tavi, with the material SR_VertexLitSlots.")]
        [SerializeField] private Renderer _feet;
        [Tooltip("The shoes on the stands while Tavi wears pair 1, 2 and so on.")]
        [SerializeField] private GameObject[] _rows = Array.Empty<GameObject>();

        private PaletteData _palette;
        private MaterialPropertyBlock _block;

        /// <summary>Gets the pair that is shown, 0 before the first one.</summary>
        public int Worn { get; private set; }

        /// <summary>Gets the shoes on Tavi's feet.</summary>
        public Renderer Feet => _feet;

        /// <summary>Gets the shoes on the stands, one object for each pair that Tavi can wear.</summary>
        public GameObject[] Rows => _rows;

        /// <summary>Sets the references. For the builder of the scene and for tests.</summary>
        /// <param name="feet">The shoes of the model.</param>
        /// <param name="rows">One object for each pair, with the shoes on the stands.</param>
        public void Configure(Renderer feet, GameObject[] rows)
        {
            _feet = feet;
            _rows = rows;
        }

        /// <summary>Takes over the colours. Call it once, before the first picture.</summary>
        /// <param name="palette">All colours.</param>
        /// <exception cref="MissingReferenceException">The shoes or a row are missing.</exception>
        public void Prepare(PaletteData palette)
        {
            if (_feet == null || _rows.Length != ShoePair.Count || Array.Exists(_rows, row => row == null))
            {
                throw new MissingReferenceException("ShoeRack needs the shoes of Tavi and " + ShoePair.Count + " rows of shoes.");
            }

            _palette = palette;
            _block = new MaterialPropertyBlock();
            Worn = 0;
        }

        /// <summary>Puts on a pair. Costs nothing while it stays the same.</summary>
        /// <param name="number">Number in the shop, from 1.</param>
        public void Wear(int number)
        {
            number = Mathf.Clamp(number, 1, ShoePair.Count);
            if (number == Worn)
            {
                return;
            }

            Worn = number;
            ShoePair pair = ShoePair.Of(number, _palette);
            Color32[] colours = { pair.Upper, pair.Toe, pair.Heel, pair.Sole };
            for (int i = 0; i < Slots.Length; i++)
            {
                // As a vector, so nobody turns it into linear light before the shader does.
                Color colour = colours[i];
                _block.SetVector(Slots[i], colour);
            }

            _feet.SetPropertyBlock(_block);
            for (int i = 0; i < _rows.Length; i++)
            {
                _rows[i].SetActive(i == number - 1);
            }
        }
    }
}
