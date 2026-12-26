using System;
using SpeedRunner.Contracts;
using SpeedRunner.Floor;
using UnityEngine;

namespace SpeedRunner.Gameplay
{
    /// <summary>
    /// The light of a place as plain values: sun, three ambient colours, fog and sky. Two of them can be mixed on the way from one
    /// area to the next. The values are those of <see cref="AreaLight"/>, which lights one area at once.
    /// </summary>
    public struct LightMood
    {
        /// <summary>Unit vector from the ground to the sun.</summary>
        public Vector3 TowardsSun;

        /// <summary>Colour of the sun, light from above, from the sides and from below, fog, and the three colours of the sky.</summary>
        public Color Sun, Up, Side, Down, Fog, Zenith, Horizon;

        /// <summary>Strength of the sun, and where the fog begins and ends in metres.</summary>
        public float Strength, FogFrom, FogTo;

        /// <summary>Reads the light of an area.</summary>
        /// <param name="palette">All colours.</param>
        /// <param name="area">Area with a light block: the hall or a zone.</param>
        /// <returns>The values.</returns>
        /// <exception cref="ArgumentException">The area has no light of its own.</exception>
        public static LightMood Of(PaletteData palette, AreaData area)
        {
            PaletteLight light = Array.Find(palette.lights, entry => entry.id == area.id);
            if (light == null || area.light == null || string.IsNullOrEmpty(area.light.sky))
            {
                throw new ArgumentException("no light for " + area.id, nameof(area));
            }

            return new LightMood
            {
                TowardsSun = AreaLight.TowardsSun(area.light.height, area.light.turn),
                Sun = Hex.Parse(light.sun),
                Strength = light.sunStrength,
                Up = Hex.Parse(light.ambientUp),
                Side = Hex.Parse(light.ambientSide),
                Down = Hex.Parse(light.ambientDown),
                Fog = Hex.Parse(light.fog),
                FogFrom = light.fogFrom,
                FogTo = light.fogTo,
                Zenith = Hex.Parse(area.light.sky),
                Horizon = Hex.Parse(light.horizon)
            };
        }

        /// <summary>Mixes two lights. The sun moves on the short way across the sky.</summary>
        /// <param name="a">Light at 0.</param>
        /// <param name="b">Light at 1.</param>
        /// <param name="share">0 to 1.</param>
        /// <returns>The light between them.</returns>
        public static LightMood Mix(in LightMood a, in LightMood b, float share)
        {
            return new LightMood
            {
                TowardsSun = Vector3.Slerp(a.TowardsSun, b.TowardsSun, share),
                Sun = Color.Lerp(a.Sun, b.Sun, share),
                Strength = Mathf.Lerp(a.Strength, b.Strength, share),
                Up = Color.Lerp(a.Up, b.Up, share),
                Side = Color.Lerp(a.Side, b.Side, share),
                Down = Color.Lerp(a.Down, b.Down, share),
                Fog = Color.Lerp(a.Fog, b.Fog, share),
                FogFrom = Mathf.Lerp(a.FogFrom, b.FogFrom, share),
                FogTo = Mathf.Lerp(a.FogTo, b.FogTo, share),
                Zenith = Color.Lerp(a.Zenith, b.Zenith, share),
                Horizon = Color.Lerp(a.Horizon, b.Horizon, share)
            };
        }

        /// <summary>Takes a part of the strength out of a colour and keeps its brightness.</summary>
        /// <param name="colour">The colour.</param>
        /// <param name="share">0 leaves it, 1 makes it grey.</param>
        /// <returns>The softer colour.</returns>
        public static Color Soften(Color colour, float share)
        {
            float grey = colour.grayscale;
            return Color.Lerp(colour, new Color(grey, grey, grey, colour.a), share);
        }
    }
}
