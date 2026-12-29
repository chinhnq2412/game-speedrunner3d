using System;
using SpeedRunner.Contracts;

namespace SpeedRunner.Keys
{
    /// <summary>Everything the shader has to know of one key now.</summary>
    public struct KeyState
    {
        /// <summary>Depth in metres; share of the amber top, of the coral top; share of the yellow path light and of the amber light on the shoulder.</summary>
        public float Depth, Amber, Coral, Path, Rim;

        /// <summary>Cell of the atlas, -1 none.</summary>
        public int Glyph;

        /// <summary>Colour of the legend.</summary>
        public GlyphInk Ink;

        /// <summary>Strength of the legend before speed and distance; progress of the dwell on the Bank key. 0 to 1.</summary>
        public float Strength, Dwell;

        /// <summary>How near the fall of a key is, and how far it has gone, 0 to 1. A key that falls has no <see cref="Dwell"/>; one that is
        /// down without a shake is on its way back.</summary>
        public float Shake, Drop;
    }

    /// <summary>
    /// Mixes the look of a key by its priority (threat, guide, pressed, path light, idle) and packs it into two RGBA texels:
    /// A = depth, amber, coral, shoulder light; B = cell + 1, colour of the legend, strength, dwell. A key that shakes or falls has a bit
    /// beside the colour of its legend, and that in the place of the dwell; one that comes back has a second bit, and no coral.
    /// </summary>
    public static class KeyStatePacker
    {
        /// <summary>Size of the state texture in texels, and bytes for one key: room for the 2,048 keys of a group, 32 in a line.</summary>
        public const int Width = 64, Height = 64, BytesPerKey = 8;

        /// <summary>Bytes of a whole state texture.</summary>
        public const int Bytes = Width * Height * 4;

        /// <summary>Depth that fills the byte, in metres.</summary>
        public const float DepthRange = 0.1f;

        private const int ShoulderHalf = 128;
        private const float ShoulderSteps = 127f;
        private const float ThreatShows = 0.5f;
        private const int Falls = 8;
        private const int Rises = 16;
        private const int ShakeSteps = 63;
        private const int DropSteps = 191;

        /// <summary>Mixes the look of a key.</summary>
        /// <param name="look">Look at rest.</param>
        /// <param name="visual">Lasting look set from outside.</param>
        /// <param name="strength">Its strength, 0 to 1.</param>
        /// <param name="depth">Depth in metres.</param>
        /// <param name="glow">Amber light of a step, 0 to 1.</param>
        /// <param name="dwell">Progress of the dwell on the Bank key, 0 to 1.</param>
        /// <returns>The state to show.</returns>
        public static KeyState Compose(in KeyLook look, KeyVisual visual, float strength, float depth, float glow, float dwell)
        {
            var state = new KeyState { Depth = depth, Glyph = look.Glyph, Ink = look.Ink, Strength = 1f, Dwell = dwell };
            bool threat = visual == KeyVisual.Threat && strength > 0f;
            if (threat)
            {
                // The step light stays in the amber channel: together with coral the shader lets the zigzag flash white.
                state.Coral = strength;
                state.Amber = glow;
                if (strength >= ThreatShows)
                {
                    state.Glyph = KeyLook.Zigzag;
                    state.Ink = GlyphInk.White;
                }

                return state;
            }

            bool guide = visual == KeyVisual.Guide && strength > 0f;
            if (look.Signal || guide || look.Paint != CapPaint.Zone)
            {
                state.Rim = Math.Max(glow, guide ? strength : 0f);
            }
            else
            {
                state.Amber = glow;
            }

            // A step on a path key shows as every step does. As its amber fades away in the last tenth of a second the path light comes back.
            state.Path = visual == KeyVisual.PathLight ? strength * Math.Max(0f, 1f - (glow / KeyPressSim.LastGlow)) : 0f;
            return state;
        }

        /// <summary>Writes one key.</summary>
        /// <param name="texels">Bytes of the state texture, row 0 first.</param>
        /// <param name="slot">Place of the key in its group.</param>
        /// <param name="state">The state.</param>
        /// <returns>True when a byte changed.</returns>
        public static bool Write(byte[] texels, int slot, in KeyState state)
        {
            int at = slot * BytesPerKey;
            bool changed = false;
            changed |= Set(texels, at, Share(state.Depth / DepthRange));
            changed |= Set(texels, at + 1, Share(state.Amber));
            changed |= Set(texels, at + 2, Share(state.Coral));
            changed |= Set(texels, at + 3, Shoulder(state));
            changed |= Set(texels, at + 4, (byte)(state.Glyph + 1));
            bool falls = state.Shake > 0f || state.Drop > 0f;
            bool rises = state.Drop > 0f && state.Shake <= 0f;
            changed |= Set(texels, at + 5, (byte)((int)state.Ink + (falls ? Falls : 0) + (rises ? Rises : 0)));
            changed |= Set(texels, at + 6, Share(state.Strength));
            changed |= Set(texels, at + 7, falls ? Fall(state) : Share(state.Dwell));
            return changed;
        }

        /// <summary>Reads one key back, as the shader does. For tests and for a look at a texture.</summary>
        /// <param name="texels">Bytes of the state texture.</param>
        /// <param name="slot">Place of the key in its group.</param>
        /// <returns>The state, rounded to bytes.</returns>
        public static KeyState Read(byte[] texels, int slot)
        {
            int at = slot * BytesPerKey;
            int shoulder = texels[at + 3];
            int ink = texels[at + 5];
            int last = texels[at + 7];
            bool rises = ink >= Rises;
            ink -= rises ? Rises : 0;
            bool falls = ink >= Falls;
            return new KeyState
            {
                Depth = texels[at] / 255f * DepthRange,
                Amber = texels[at + 1] / 255f,
                Coral = texels[at + 2] / 255f,
                Path = shoulder < ShoulderHalf ? shoulder / ShoulderSteps : 0f,
                Rim = shoulder >= ShoulderHalf ? (shoulder - ShoulderHalf) / ShoulderSteps : 0f,
                Glyph = texels[at + 4] - 1,
                Ink = (GlyphInk)(falls ? ink - Falls : ink),
                Strength = texels[at + 6] / 255f,
                Dwell = falls ? 0f : last / 255f,
                Shake = falls && !rises ? Math.Min(1f, last / (float)ShakeSteps) : 0f,
                Drop = falls ? Math.Max(0f, (last - ShakeSteps - 1) / (float)DropSteps) : 0f
            };
        }

        private static bool Set(byte[] texels, int at, byte value)
        {
            bool changed = texels[at] != value;
            texels[at] = value;
            return changed;
        }

        private static byte Share(float value)
        {
            return (byte)((Math.Min(1f, Math.Max(0f, value)) * 255f) + 0.5f);
        }

        // First it shakes, then it falls: one byte for both.
        private static byte Fall(in KeyState state)
        {
            return state.Drop > 0f
                ? (byte)(ShakeSteps + 1 + (int)((Math.Min(1f, state.Drop) * DropSteps) + 0.5f))
                : (byte)Math.Max(1, (int)((Math.Min(1f, state.Shake) * ShakeSteps) + 0.5f));
        }

        private static byte Shoulder(in KeyState state)
        {
            // One byte for two lights: the stronger one. Both shine only on an arrow of the runway, as a step on the path fades away.
            return state.Rim > 0f && state.Rim >= state.Path
                ?(byte)(ShoulderHalf + (int)((Math.Min(1f, state.Rim) * ShoulderSteps) + 0.5f))
                : (byte)((Math.Min(1f, Math.Max(0f, state.Path)) * ShoulderSteps) + 0.5f);
        }
    }
}
