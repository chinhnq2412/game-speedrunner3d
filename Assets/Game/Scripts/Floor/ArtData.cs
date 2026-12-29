using System;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.Floor
{
    // The field names of these classes are the names in the JSON files of Assets/Game/Data/Art; JsonUtility reads them.
    // The formats are described in DevTools/formats.md, sections 3 to 6.

    /// <summary>One cap shape at one detail level, keycaps.json.</summary>
    [Serializable]
    public sealed class KeycapTemplate
    {
        /// <summary>"cap", "bar", "gobar", "bank", "cap-far", "bank-far" or "seam".</summary>
        public string id;

        /// <summary>Kinds of key that use it.</summary>
        public int[] kinds;

        /// <summary>0 near, 1 far.</summary>
        public int level;

        /// <summary>Sign and offset of each vertex: x = signX x halfU + offX, y = offY, z = signZ x halfM + offZ.</summary>
        public float[] signX, signZ, offX, offY, offZ;

        /// <summary>Unit normal of the flat, unbent cap.</summary>
        public float[] normalX, normalY, normalZ;

        /// <summary>Part and colour of each vertex, and the triangles, clockwise from outside.</summary>
        public int[] part, tint, triangles;
    }

    /// <summary>keycaps.json.</summary>
    [Serializable]
    public sealed class KeycapsData
    {
        /// <summary>Value of schema.</summary>
        public const string Schema = "speedrunner.keycaps/1";

        /// <summary>Format name and version.</summary>
        public string schema;

        /// <summary>Height of a cap, corner radius and depth of a press in metres.</summary>
        public float capHeight, cornerRadius, press;

        /// <summary>All shapes.</summary>
        public KeycapTemplate[] templates;

        /// <summary>Checks the parts the code relies on.</summary>
        /// <exception cref="FormatException">The file does not fit this code.</exception>
        public void Check()
        {
            ArtCheck.Schema(schema, Schema);
            ArtCheck.That(templates != null && templates.Length > 0, "keycaps.json has no templates");
            foreach (KeycapTemplate t in templates)
            {
                int n = t.signX == null ? 0 : t.signX.Length;
                bool same = n > 0 && Same(n, t.signZ, t.offX, t.offY, t.offZ, t.normalX, t.normalY, t.normalZ) && t.part?.Length == n && t.tint?.Length == n;
                ArtCheck.That(same, "keycaps.json, " + t.id + ": the lists differ in length");
                ArtCheck.That(t.triangles != null && t.triangles.Length % 3 == 0, "keycaps.json, " + t.id + ": incomplete triangle");
            }
        }

        private static bool Same(int count, params float[][] lists)
        {
            foreach (float[] list in lists)
            {
                if (list == null || list.Length != count)
                {
                    return false;
                }
            }

            return true;
        }
    }

    /// <summary>legend-cells.json: what the cells of the legend atlas show, and how large.</summary>
    [Serializable]
    public sealed class LegendCellsData
    {
        /// <summary>Value of schema.</summary>
        public const string Schema = "speedrunner.legend-cells/1";

        /// <summary>Format name and version, and the texture without its ending.</summary>
        public string schema, texture;

        /// <summary>Side of the texture in texels, cells in a row, cells used.</summary>
        public int size, columns, count;

        /// <summary>Name and group of each cell.</summary>
        public string[] name, group;

        /// <summary>Side of the whole cell on a key in metres, and metres for a change of 1.0 in the distance value.</summary>
        public float[] metres, range;

        /// <summary>Checks the parts the code relies on.</summary>
        /// <exception cref="FormatException">The file does not fit this code.</exception>
        public void Check()
        {
            ArtCheck.Schema(schema, Schema);
            ArtCheck.That(columns == 8 && count > 0 && count <= 64, "legend-cells.json: the shader expects 8 x 8 cells");
            ArtCheck.That(name?.Length == count && metres?.Length == count && range?.Length == count, "legend-cells.json: the lists differ in length");
        }
    }

    /// <summary>Key colours of one zone.</summary>
    [Serializable]
    public sealed class PaletteGroup
    {
        /// <summary>"hall" or "zone1" to "zone9", and the colours as #RRGGBB.</summary>
        public string id, top, dish, shoulder, farStrip, snowShade;
    }

    /// <summary>A named colour.</summary>
    [Serializable]
    public sealed class PaletteColour
    {
        /// <summary>Name, and the colour as #RRGGBB.</summary>
        public string id, hex;
    }

    /// <summary>Light and fog of one area.</summary>
    [Serializable]
    public sealed class PaletteLight
    {
        /// <summary>Area, and the colours as #RRGGBB.</summary>
        public string id, sun, ambientUp, ambientSide, ambientDown, horizon, fog;

        /// <summary>Factor on the linear sun colour, and the linear fog in metres from the camera.</summary>
        public float sunStrength, fogFrom, fogTo;

        /// <summary>Sine of the height above the horizon at which the sky has the colour of the area file. 1: straight above.</summary>
        public float skyReach;

        /// <summary>
        /// How the sky below the horizon goes over into the colour of the fog: exponent on the sine of the depth. Near 0 it has that colour at once,
        /// as a sheet of mist, and the feet of far houses are lost in it.
        /// </summary>
        public float mist;

        /// <summary>Where the moon stands: degrees above the horizon, and from straight ahead, plus to the left. Empty: there is none.</summary>
        public float[] moon;

        /// <summary>How much of the stars is seen, 0 to 1.</summary>
        public float stars;
    }

    /// <summary>sr-palette.json, the one source of colours.</summary>
    [Serializable]
    public sealed class PaletteData
    {
        /// <summary>Value of schema.</summary>
        public const string Schema = "speedrunner.palette/1";

        /// <summary>Format name and version.</summary>
        public string schema;

        /// <summary>Key colours of the hall, which every plaza uses too, and of the nine zones.</summary>
        public PaletteGroup[] groups;

        /// <summary>All other colours.</summary>
        public PaletteColour[] colours;

        /// <summary>Light of the hall and of the nine zones. A plaza keeps the light of the zone before it.</summary>
        public PaletteLight[] lights;

        /// <summary>Checks the parts the code relies on.</summary>
        /// <exception cref="FormatException">The file does not fit this code.</exception>
        public void Check()
        {
            ArtCheck.Schema(schema, Schema);
            ArtCheck.That(colours != null && colours.Length > 0, "sr-palette.json: the list colours is empty");
            CheckPlaces("groups", Array.ConvertAll(groups ?? Array.Empty<PaletteGroup>(), group => group.id));
            CheckPlaces("lights", Array.ConvertAll(lights ?? Array.Empty<PaletteLight>(), light => light.id));
            ArtCheck.That(Array.TrueForAll(lights, light => light.skyReach > 0f && light.skyReach <= 1f), "sr-palette.json: a light without skyReach");
            ArtCheck.That(Array.TrueForAll(lights, light => light.mist > 0f && light.mist <= 3f), "sr-palette.json: a light without mist");
            ArtCheck.That(Array.TrueForAll(lights, light => light.moon == null || light.moon.Length == 0 || light.moon.Length == 2), "sr-palette.json: moon needs a height and a turn");
            ArtCheck.That(Array.TrueForAll(lights, light => light.stars >= 0f && light.stars <= 1f), "sr-palette.json: stars go from 0 to 1");
        }

        // The hall and every zone need exactly one entry in a list. Zone 0 is the hall.
        private static void CheckPlaces(string list, string[] found)
        {
            for (int zone = 0; zone <= Road.ZoneCount; zone++)
            {
                string place = zone == 0 ? "hall" : "zone" + zone;
                int entries = Array.FindAll(found, id => id == place).Length;
                ArtCheck.That(entries == 1, "sr-palette.json: " + place + " has " + entries + " entries in the list " + list + ", it needs 1");
            }

            ArtCheck.That(found.Length == Road.ZoneCount + 1, "sr-palette.json: the list " + list + " has an entry for a place the road does not have");
        }

        /// <summary>Key colours of a group.</summary>
        /// <param name="id">Palette name of an area file.</param>
        /// <returns>The group.</returns>
        /// <exception cref="FormatException">There is no such group.</exception>
        public PaletteGroup Group(string id)
        {
            foreach (PaletteGroup group in groups)
            {
                if (group.id == id)
                {
                    return group;
                }
            }

            throw new FormatException("sr-palette.json has no group " + id);
        }

        /// <summary>A named colour.</summary>
        /// <param name="id">Its name.</param>
        /// <returns>The colour, opaque, in sRGB bytes.</returns>
        /// <exception cref="FormatException">There is no such colour.</exception>
        public Color32 Colour(string id)
        {
            foreach (PaletteColour colour in colours)
            {
                if (colour.id == id)
                {
                    return Hex.Parse(colour.hex);
                }
            }

            throw new FormatException("sr-palette.json has no colour " + id);
        }
    }

    /// <summary>How many pieces an event throws up. Pairs "Low, High" are blended with the speed.</summary>
    [Serializable]
    public sealed class SnowTrigger
    {
        /// <summary>Name of the event, and names of its two pieces.</summary>
        public string id, puff, clod;

        /// <summary>Pieces at once.</summary>
        public int pops, puffsLow, puffsHigh, clodsLow, clodsHigh, streaksLow, streaksHigh;

        /// <summary>Only nearer than this to Tavi (m, 0 no limit); seconds between repeats; seconds over which the pieces start; circle they start on (m) and speed away from its middle (m/s).</summary>
        public float within, every, spread, radius, outward;
    }

    /// <summary>Size and motion of one kind of piece.</summary>
    [Serializable]
    public sealed class SnowPiece
    {
        /// <summary>Name.</summary>
        public string id;

        /// <summary>Diameters in metres: random start, end at low and high speed. End 0: keeps its size and shrinks away in the last tenth of a second.</summary>
        public float startMin, startMax, endLow, endHigh;

        /// <summary>Life in s; upward speed and largest sideways speed in m/s; share of the runner's velocity; gravity in m/s²; opacity.</summary>
        public float life, upMin, upMax, side, carryMin, carryMax, gravity, opacity;

        /// <summary>Start diameter and upward speed at high speed, as a multiple of those at low speed. 1: the same.</summary>
        public float grow, rise;
    }

    /// <summary>One complete set of numbers for the snow.</summary>
    [Serializable]
    public sealed class SnowSet
    {
        /// <summary>"default" or "soft".</summary>
        public string id;

        /// <summary>Height of the wall of snow around a pressed key, 1 = full.</summary>
        public float wall;

        /// <summary>The events.</summary>
        public SnowTrigger[] triggers;

        /// <summary>The pieces.</summary>
        public SnowPiece[] pieces;
    }

    /// <summary>snow-tiers.json.</summary>
    [Serializable]
    public sealed class SnowTiersData
    {
        /// <summary>Value of schema.</summary>
        public const string Schema = "speedrunner.snow/1";

        /// <summary>Format name and version.</summary>
        public string schema;

        /// <summary>Pieces of kick-up and flakes that may live at once.</summary>
        public int pool, flakes;

        /// <summary>Speeds in m/s between which every pair is blended; longest life in s; longest life as a share of camera distance over speed.</summary>
        public float speedLow, speedHigh, lifeMost, lifeShare;

        /// <summary>The default set and the softer one.</summary>
        public SnowSet[] sets;

        /// <summary>Checks the parts the code relies on.</summary>
        /// <exception cref="FormatException">The file does not fit this code.</exception>
        public void Check()
        {
            ArtCheck.Schema(schema, Schema);
            ArtCheck.That(sets != null && sets.Length > 0 && speedHigh > speedLow && pool > 0, "snow-tiers.json: no sets, or impossible numbers");
            foreach (SnowSet set in sets)
            {
                ArtCheck.That(set.wall > 0f && set.pieces != null && Array.TrueForAll(set.pieces, piece => piece.grow > 0f && piece.rise > 0f), "snow-tiers.json, " + set.id + ": wall, grow or rise is missing");
            }
        }
    }

    /// <summary>Colours written as #RRGGBB.</summary>
    public static class Hex
    {
        private const int Length = 7;
        private const int Base = 16;

        /// <summary>Reads a colour.</summary>
        /// <param name="text">#RRGGBB.</param>
        /// <returns>The colour, opaque, in sRGB bytes.</returns>
        /// <exception cref="FormatException">The text is no colour.</exception>
        public static Color32 Parse(string text)
        {
            if (text == null || text.Length != Length || text[0] != '#')
            {
                throw new FormatException("not a colour: " + text);
            }

            int value = Convert.ToInt32(text.Substring(1), Base);
            return new Color32((byte)(value >> 16), (byte)((value >> 8) & 255), (byte)(value & 255), 255);
        }

        /// <summary>Mixes two colours in sRGB, as a painter does.</summary>
        /// <param name="a">First colour.</param>
        /// <param name="b">Second colour.</param>
        /// <param name="share">0 gives the first, 1 the second.</param>
        /// <returns>The mixture with the opacity of the first.</returns>
        public static Color32 Mix(Color32 a, Color32 b, float share)
        {
            float t = Math.Min(1f, Math.Max(0f, share));
            return new Color32(Blend(a.r, b.r, t), Blend(a.g, b.g, t), Blend(a.b, b.b, t), a.a);
        }

        /// <summary>Dyes a colour, as glass before it does: white takes the dye, black stays black.</summary>
        /// <param name="colour">The colour.</param>
        /// <param name="dye">The dye.</param>
        /// <returns>The dyed colour with the opacity of the first.</returns>
        public static Color32 Times(Color32 colour, Color32 dye)
        {
            return new Color32((byte)(colour.r * dye.r / 255), (byte)(colour.g * dye.g / 255), (byte)(colour.b * dye.b / 255), colour.a);
        }

        private static byte Blend(byte a, byte b, float share)
        {
            return (byte)(a + ((b - a) * share) + 0.5f);
        }
    }

    /// <summary>Stops a build on a file that does not fit the code, with a sentence that names the file.</summary>
    internal static class ArtCheck
    {
        public static void Schema(string found, string expected)
        {
            That(found == expected, "expected schema " + expected + " but found " + (found ?? "nothing"));
        }

        public static void That(bool holds, string otherwise)
        {
            if (!holds)
            {
                throw new FormatException(otherwise);
            }
        }
    }
}
