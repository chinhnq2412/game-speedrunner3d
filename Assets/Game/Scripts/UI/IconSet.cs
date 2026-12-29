namespace SpeedRunner.UI
{
    /// <summary>The pictures of the interface. Medal, Spark, Hexagon and Arrow bring their own colours, Klonk brings light eyes and teeth.</summary>
    public enum UiIcon
    {
        None,
        Medal,
        Hexagon,
        Tick,
        Chevron,
        Go,
        Lock,
        Close,
        Pause,
        Gear,
        Sneaker,
        Spark,
        Jump,
        Spin,
        Play,
        Replay,
        Bulb,
        StickArrows,
        Arrow,
        DangerGap,
        DangerRing,
        DangerTyre,
        DangerWind,
        DangerPress,
        DangerBelt,
        DangerFade,
        DangerSwing,
        DangerCrown,
        Back,
        Home,
        Map,
        Trail,
        Bolt,
        Drag,
        Look,
        Battery,
        BatteryEmpty,
        SoundWave,
        Klonk,
        Roller,
        Snowball,
        EmoteWave,
        EmoteCheer,
        EmotePhew,
        EmoteWince,
        EmoteSpark,
        EmoteMedal,
        CrewBax,
        CrewTabbo,
        CrewEnta,
        CrewTilda,
        CrewUppa,
        CrewAltie,
        CrewEski,
        CrewAsti
    }

    /// <summary>
    /// Draws the pictures of the interface from numbers, without any image file. The lists are those of the design prototype
    /// (docs/designs/speed-runner/preview/index.html) and of the crew emblems (source/blender/glyphs.py), both our own work.
    /// </summary>
    public static class IconSet
    {
        private const float Unit = 48f;
        private const float GlyphUnit = 8f;

        /// <summary>Returns the emblem of a co-player.</summary>
        /// <param name="id">Number in the roster, 0 to 7.</param>
        /// <returns>The picture, or None for another number.</returns>
        public static UiIcon Emblem(int id)
        {
            return id >= 0 && id < 8 ? UiIcon.CrewBax + id : UiIcon.None;
        }

        /// <summary>Returns the picture of an emote.</summary>
        /// <param name="emote">1 wave, 2 cheer, 3 phew, 4 wince, 5 gained a level, 6 banked.</param>
        /// <returns>The picture, or None for another number.</returns>
        public static UiIcon Emote(int emote)
        {
            return emote >= 1 && emote <= 6 ? UiIcon.EmoteWave + (emote - 1) : UiIcon.None;
        }

        /// <summary>Returns the picture of the danger of a zone.</summary>
        /// <param name="zone">1 to 9.</param>
        /// <returns>The picture, or None for another number.</returns>
        public static UiIcon Danger(int zone)
        {
            return zone >= 1 && zone <= 9 ? UiIcon.DangerGap + (zone - 1) : UiIcon.None;
        }

        /// <summary>Draws the hexagon of a pin, a badge or a lamp.</summary>
        /// <param name="mesh">Where to draw.</param>
        /// <param name="cx">Middle from the left.</param>
        /// <param name="cy">Middle from the top.</param>
        /// <param name="size">Side of its square in pixels.</param>
        /// <param name="fill">Colour inside.</param>
        /// <param name="edge">Colour of the edge, opaque.</param>
        /// <param name="width">Width of the edge in pixels.</param>
        public static void DrawHexagon(ShapeMesh mesh, float cx, float cy, float size, uint fill, uint edge, float width)
        {
            float scale = size / Unit;
            mesh.Frame(cx - 0.5f * size, cy - 0.5f * size, scale, scale);
            Hexagon(mesh, 13f, 35f, 1f, 47f, 3f, 45f);
            mesh.Fill(fill);
            mesh.Stroke(width / scale, edge, true);
            mesh.Frame(0f, 0f, 1f, 1f);
        }

        /// <summary>Draws a picture.</summary>
        /// <param name="mesh">Where to draw.</param>
        /// <param name="icon">Which picture.</param>
        /// <param name="cx">Middle from the left.</param>
        /// <param name="cy">Middle from the top.</param>
        /// <param name="size">Height of its square in pixels. The Medal is a quarter wider.</param>
        /// <param name="colour">Colour of the line drawings.</param>
        public static void Draw(ShapeMesh mesh, UiIcon icon, float cx, float cy, float size, uint colour)
        {
            if (icon >= UiIcon.EmoteWave)
            {
                float glyph = size / GlyphUnit;
                mesh.Frame(cx - 0.5f * size, cy + 0.5f * size, glyph, -glyph);
                DrawGlyph(mesh, icon, colour);
            }
            else
            {
                float scale = size / Unit;
                float width = icon == UiIcon.Medal ? 60f : Unit;
                mesh.Frame(cx - 0.5f * width * scale, cy - 0.5f * size, scale, scale);
                DrawPicture(mesh, icon, colour);
            }

            mesh.Frame(0f, 0f, 1f, 1f);
        }

        private static void DrawPicture(ShapeMesh m, UiIcon icon, uint c)
        {
            switch (icon)
            {
                case UiIcon.Medal:
                    DrawMedal(m);
                    break;
                case UiIcon.Hexagon:
                    Hexagon(m, 13f, 35f, 1f, 47f, 3f, 45f);
                    m.Fill(UiTokens.Amber);
                    m.Stroke(4f, UiTokens.Ink, true);
                    break;
                case UiIcon.Tick:
                    Line(m, 8f, 25f, 19f, 36f, 40f, 13f);
                    m.Stroke(8f, c);
                    break;
                case UiIcon.Chevron:
                    m.Begin();
                    m.To(10f, 7f);
                    m.To(21f, 7f);
                    m.To(38f, 24f);
                    m.To(21f, 41f);
                    m.To(10f, 41f);
                    m.To(27f, 24f);
                    m.Fill(c);
                    break;
                case UiIcon.Go:
                    Line(m, 8f, 24f, 24f, 10f, 40f, 24f);
                    m.Stroke(7f, c);
                    Line(m, 8f, 40f, 24f, 26f, 40f, 40f);
                    m.Stroke(7f, c);
                    break;
                case UiIcon.Lock:
                    m.Box(8f, 21f, 32f, 23f, 6f, c);
                    m.Begin();
                    m.To(15f, 21f);
                    m.Arc(24f, 15f, 9f, 9f, 180f, 360f);
                    m.To(33f, 21f);
                    m.Stroke(6f, c);
                    break;
                case UiIcon.Close:
                    Line(m, 10f, 10f, 38f, 38f);
                    m.Stroke(8f, c);
                    Line(m, 38f, 10f, 10f, 38f);
                    m.Stroke(8f, c);
                    break;
                case UiIcon.Pause:
                    m.Box(10f, 8f, 10f, 32f, 3f, c);
                    m.Box(28f, 8f, 10f, 32f, 3f, c);
                    break;
                case UiIcon.Gear:
                    for (int i = 0; i < 6; i++)
                    {
                        m.ArcBand(24f, 24f, 16f, 10f, 60f * i, 60f * i + 30f, c);
                    }

                    m.ArcBand(24f, 24f, 11f, 7f, 0f, 360f, c);
                    break;
                case UiIcon.Sneaker:
                    m.Begin();
                    m.To(4f, 33f);
                    m.Curve(4f, 33f, 4f, 26f, 5f, 20f, 7f, 15f);
                    m.To(16f, 18f);
                    m.Curve(16f, 18f, 19f, 23f, 24f, 26f, 31f, 27f);
                    m.To(38f, 29f);
                    m.Curve(38f, 29f, 42f, 30f, 44f, 32f, 44f, 36f);
                    m.To(44f, 38f);
                    m.To(4f, 38f);
                    m.Fill(c);
                    Line(m, 4f, 43f, 44f, 43f);
                    m.Stroke(5f, c);
                    break;
                case UiIcon.Spark:
                    m.Begin();
                    m.To(29f, 3f);
                    m.To(9f, 27f);
                    m.To(21f, 27f);
                    m.To(17f, 45f);
                    m.To(38f, 19f);
                    m.To(26f, 19f);
                    m.Fill(UiTokens.Amber);
                    m.Stroke(3.5f, UiTokens.Ink, true);
                    break;
                case UiIcon.Jump:
                    m.Begin();
                    m.To(24f, 5f);
                    m.To(41f, 24f);
                    m.To(31f, 24f);
                    m.To(31f, 42f);
                    m.To(17f, 42f);
                    m.To(17f, 24f);
                    m.To(7f, 24f);
                    m.Fill(c);
                    break;
                case UiIcon.Spin:
                    m.ArcBand(24f, 24f, 18f, 6f, 0f, 360f, c);
                    Line(m, 24f, 6f, 24f, 42f);
                    m.Stroke(3f, c);
                    Line(m, 6f, 24f, 42f, 24f);
                    m.Stroke(3f, c);
                    Line(m, 11.3f, 11.3f, 36.7f, 36.7f);
                    m.Stroke(3f, c);
                    Line(m, 36.7f, 11.3f, 11.3f, 36.7f);
                    m.Stroke(3f, c);
                    break;
                case UiIcon.Play:
                    Line(m, 9f, 8f, 24f, 24f, 9f, 40f);
                    m.Stroke(8f, c);
                    Line(m, 25f, 8f, 40f, 24f, 25f, 40f);
                    m.Stroke(8f, c);
                    break;
                case UiIcon.Replay:
                    m.Begin();
                    m.Arc(24f, 24f, 16f, 16f, 0f, 313.5f);
                    m.Stroke(7f, c);
                    Line(m, 38f, 4f, 38f, 14f, 28f, 14f);
                    m.Stroke(7f, c);
                    break;
                case UiIcon.Bulb:
                    m.Begin();
                    m.Arc(24f, 18f, 13f, 13f, 122.5f, 417.5f);
                    m.To(31f, 34f);
                    m.To(17f, 34f);
                    m.Fill(c);
                    Line(m, 18f, 41f, 30f, 41f);
                    m.Stroke(5f, c);
                    break;
                case UiIcon.StickArrows:
                    DrawStickArrows(m, c);
                    break;
                case UiIcon.Arrow:
                    DrawArrow(m);
                    break;
                case UiIcon.DangerGap:
                    m.Box(2f, 28f, 15f, 16f, 0f, c);
                    m.Box(31f, 28f, 15f, 16f, 0f, c);
                    m.Disc(12f, 20f, 2.8f, c);
                    m.Disc(18f, 13.3f, 2.8f, c);
                    m.Disc(24f, 11f, 2.8f, c);
                    m.Disc(30f, 13.3f, 2.8f, c);
                    m.Disc(36f, 20f, 2.8f, c);
                    break;
                case UiIcon.DangerRing:
                    m.Begin();
                    m.Arc(24f, 33f, 20f, 10f, 0f, 360f);
                    m.Stroke(5f, c, true);
                    Line(m, 24f, 4f, 24f, 22f);
                    m.Stroke(6f, c);
                    Line(m, 16f, 15f, 24f, 24f, 32f, 15f);
                    m.Stroke(6f, c);
                    break;
                case UiIcon.DangerTyre:
                    m.ArcBand(24f, 24f, 16f, 10f, 0f, 360f, c);
                    m.Disc(24f, 24f, 4f, c);
                    break;
                case UiIcon.Back:
                    Line(m, 27f, 8f, 11f, 24f, 27f, 40f);
                    m.Stroke(8f, c);
                    Line(m, 12f, 24f, 39f, 24f);
                    m.Stroke(8f, c);
                    break;
                case UiIcon.Home:
                    m.Begin();
                    m.To(5f, 24f);
                    m.To(24f, 6f);
                    m.To(43f, 24f);
                    m.To(43f, 43f);
                    m.To(30f, 43f);
                    m.To(30f, 31f);
                    m.To(18f, 31f);
                    m.To(18f, 43f);
                    m.To(5f, 43f);
                    m.Fill(c);
                    break;
                case UiIcon.Map:
                    m.Begin();
                    m.To(5f, 11f);
                    m.To(17f, 6f);
                    m.To(31f, 11f);
                    m.To(43f, 6f);
                    m.To(43f, 37f);
                    m.To(31f, 42f);
                    m.To(17f, 37f);
                    m.To(5f, 42f);
                    m.Stroke(5f, c, true);
                    Line(m, 17f, 6f, 17f, 37f);
                    m.Stroke(5f, c);
                    Line(m, 31f, 11f, 31f, 42f);
                    m.Stroke(5f, c);
                    break;
                case UiIcon.Trail:
                    m.Disc(36f, 15f, 9f, c);
                    Line(m, 4f, 15f, 21f, 15f);
                    m.Stroke(6f, c);
                    Line(m, 9f, 27f, 32f, 27f);
                    m.Stroke(6f, c);
                    Line(m, 4f, 39f, 19f, 39f);
                    m.Stroke(6f, c);
                    break;
                case UiIcon.Bolt:
                    m.Begin();
                    m.To(29f, 3f);
                    m.To(9f, 27f);
                    m.To(21f, 27f);
                    m.To(17f, 45f);
                    m.To(38f, 19f);
                    m.To(26f, 19f);
                    m.Fill(c);
                    break;
                case UiIcon.Drag:
                    // The stick under a thumb.
                    m.ArcBand(24f, 24f, 19f, 4f, 0f, 360f, c);
                    m.Disc(29f, 18f, 9f, c);
                    break;
                case UiIcon.Look:
                    m.Disc(24f, 24f, 7f, c);
                    Line(m, 13f, 14f, 4f, 24f, 13f, 34f);
                    m.Stroke(6f, c);
                    Line(m, 35f, 14f, 44f, 24f, 35f, 34f);
                    m.Stroke(6f, c);
                    break;
                case UiIcon.Battery:
                case UiIcon.BatteryEmpty:
                    DrawBattery(m, c, icon == UiIcon.Battery);
                    break;
                case UiIcon.SoundWave:
                    Line(m, 9f, 19f, 9f, 29f);
                    m.Stroke(5f, c);
                    Line(m, 18f, 12f, 18f, 36f);
                    m.Stroke(5f, c);
                    Line(m, 27f, 17f, 27f, 31f);
                    m.Stroke(5f, c);
                    Line(m, 36f, 21f, 36f, 27f);
                    m.Stroke(5f, c);
                    break;
                case UiIcon.Klonk:
                    DrawKlonk(m, c);
                    break;
                case UiIcon.Roller:
                    // The end of a belt with its roller, and the way it throws a runner.
                    m.ArcBand(16f, 31f, 10.5f, 6f, 0f, 360f, c);
                    m.Disc(16f, 31f, 3.5f, c);
                    Line(m, 18f, 20.5f, 45f, 20.5f);
                    m.Stroke(5f, c);
                    Line(m, 18f, 41.5f, 45f, 41.5f);
                    m.Stroke(5f, c);
                    Line(m, 39f, 7f, 15f, 7f);
                    m.Stroke(5f, c);
                    Line(m, 17f, 0.5f, 5f, 7f, 17f, 13.5f);
                    m.Fill(c);
                    break;
                case UiIcon.Snowball:
                    m.Disc(31f, 31f, 13f, c);
                    Line(m, 4f, 14f, 14f, 21f);
                    m.Stroke(5f, c);
                    Line(m, 9f, 4f, 22f, 13f);
                    m.Stroke(5f, c);
                    Line(m, 3f, 28f, 11f, 33f);
                    m.Stroke(5f, c);
                    break;
                default:
                    DrawLaterDanger(m, icon, c);
                    break;
            }
        }

        /// <summary>
        /// Klonk's face as in sr_klonk.py: a bucket, wider at its rim, with its handle up, round eyes below brows that sink to the middle, and a
        /// grille with four teeth. Eyes and teeth are light, whatever the colour of the rest.
        /// </summary>
        private static void DrawKlonk(ShapeMesh m, uint c)
        {
            m.Begin();
            m.Arc(24f, 14f, 17f, 10.5f, 180f, 360f);
            m.Stroke(3.5f, c);
            m.Box(2f, 11.5f, 44f, 6f, 2.5f, c);
            m.Begin();
            m.To(4.5f, 16f);
            m.To(43.5f, 16f);
            m.To(39f, 46f);
            m.To(9f, 46f);
            m.Fill(c);
            for (int side = -1; side <= 1; side += 2)
            {
                m.Disc(24f + (side * 8.5f), 27.5f, 6.5f, UiTokens.Cream);
                m.Disc(24f + (side * 7.3f), 28.5f, 2.6f, c);
                Line(m, 24f + (side * 16f), 18.5f, 24f + (side * 2.5f), 24.5f);
                m.Stroke(4.5f, c);
            }

            for (int tooth = 0; tooth < 4; tooth++)
            {
                m.Box(14.4f + (5f * tooth), 37.5f, 4.2f, 5f, 0.8f, UiTokens.Cream);
            }
        }

        /// <summary>The Safety bar: a battery with one bar that is there or not.</summary>
        private static void DrawBattery(ShapeMesh m, uint c, bool full)
        {
            m.Begin();
            m.Arc(9f, 18f, 5f, 5f, 180f, 270f);
            m.Arc(34f, 18f, 5f, 5f, 270f, 360f);
            m.Arc(34f, 30f, 5f, 5f, 0f, 90f);
            m.Arc(9f, 30f, 5f, 5f, 90f, 180f);
            m.Stroke(4f, c, true);
            m.Box(40f, 19f, 5f, 10f, 1f, c);
            if (full)
            {
                m.Box(10f, 19f, 9f, 10f, 1f, UiTokens.Amber);
            }
        }

        /// <summary>The dangers of the zones 4 to 9, which only the map names so far.</summary>
        private static void DrawLaterDanger(ShapeMesh m, UiIcon icon, uint c)
        {
            switch (icon)
            {
                case UiIcon.DangerWind:
                    m.Begin();
                    m.To(4f, 14f);
                    m.Arc(30f, 8f, 6f, 6f, 90f, -180f);
                    m.Stroke(5f, c);
                    m.Begin();
                    m.To(4f, 24f);
                    m.Arc(38f, 30f, 6f, 6f, -90f, 180f);
                    m.Stroke(5f, c);
                    m.Begin();
                    m.To(4f, 34f);
                    m.Arc(20f, 39f, 5f, 5f, -90f, 180f);
                    m.Stroke(5f, c);
                    break;
                case UiIcon.DangerPress:
                    m.Box(8f, 3f, 32f, 15f, 0f, c);
                    m.Box(19f, 18f, 10f, 9f, 0f, c);
                    Line(m, 5f, 43f, 43f, 43f);
                    m.Stroke(6f, c);
                    Line(m, 24f, 31f, 24f, 37f);
                    m.Stroke(6f, c);
                    break;
                case UiIcon.DangerBelt:
                    m.Begin();
                    m.Arc(35f, 24f, 9f, 9f, -90f, 90f);
                    m.Arc(13f, 24f, 9f, 9f, 90f, 270f);
                    m.Stroke(5f, c, true);
                    m.Disc(13f, 24f, 3f, c);
                    m.Disc(35f, 24f, 3f, c);
                    Line(m, 17f, 8f, 25f, 3f, 25f, 13f);
                    m.Fill(c);
                    Line(m, 31f, 40f, 23f, 45f, 23f, 35f);
                    m.Fill(c);
                    break;
                case UiIcon.DangerFade:
                    // A key that still lies, and the next one, which tips over the edge and falls.
                    m.Box(1f, 8f, 15f, 12f, 3f, c);
                    Tip(m, -12f, -12f, 12f, -12f, 12f, 12f, -12f, 12f);
                    m.Stroke(4.5f, c, true);
                    Tip(m, -12f, 8f, 12f, 8f, 12f, 12f, -12f, 12f);
                    m.Fill(c);
                    Tip(m, -6.5f, -7f, 6.5f, -7f, 6.5f, -3f, -6.5f, -3f);
                    m.Fill(c);
                    Tip(m, -2f, -4f, 2f, -4f, 2f, 5f, -2f, 5f);
                    m.Fill(c);
                    Line(m, 27f, 3f, 27f, 9f);
                    m.Stroke(4f, c);
                    Line(m, 39f, 5f, 39f, 13f);
                    m.Stroke(4f, c);
                    break;
                case UiIcon.DangerSwing:
                    Line(m, 8f, 5f, 40f, 5f);
                    m.Stroke(5f, c);
                    Line(m, 24f, 5f, 33f, 29f);
                    m.Stroke(5f, c);
                    m.Disc(35f, 34f, 10f, c);
                    break;
                case UiIcon.DangerCrown:
                    m.Begin();
                    m.To(7f, 38f);
                    m.To(4f, 13f);
                    m.To(16f, 23f);
                    m.To(24f, 7f);
                    m.To(32f, 23f);
                    m.To(44f, 13f);
                    m.To(41f, 38f);
                    m.Fill(c);
                    break;
            }
        }

        /// <summary>Emblems and emotes: a grid of 8 x 8 with y upwards, as in glyphs.py.</summary>
        private static void DrawGlyph(ShapeMesh m, UiIcon icon, uint c)
        {
            switch (icon)
            {
                case UiIcon.EmoteWave:
                    m.Begin();
                    m.Arc(3.7f, 1.6f, 2.7f, 4.4f, 180f, 10f);
                    m.Stroke(1.5f, c);
                    Line(m, 4.6f, 3f, 6.5f, 1.3f, 7.5f, 3.6f);
                    m.Stroke(1.5f, c);
                    break;
                case UiIcon.EmoteCheer:
                    Line(m, 1f, 4.1f, 4f, 7.05f, 7f, 4.1f);
                    m.Stroke(1.6f, c);
                    Line(m, 4f, 6.7f, 4f, 0.8f);
                    m.Stroke(1.6f, c);
                    break;
                case UiIcon.EmotePhew:
                    m.Disc(2.2f, 3.5f, 1.5f, c);
                    m.Disc(4.2f, 4.6f, 2.05f, c);
                    m.Disc(6.1f, 3.5f, 1.4f, c);
                    m.Box(1.6f, 2f, 5f, 1.8f, 0.4f, c);
                    break;
                case UiIcon.EmoteWince:
                    m.Begin();
                    for (int i = 0; i < 7; i++)
                    {
                        m.To(0.75f + 1.0833f * i, i % 2 == 0 ? 2.3f : 5.7f);
                    }

                    m.Stroke(1.25f, c);
                    break;
                case UiIcon.EmoteSpark:
                    m.Begin();
                    m.To(4f, 7.5f);
                    m.To(4.95f, 4.95f);
                    m.To(7.5f, 4f);
                    m.To(4.95f, 3.05f);
                    m.To(4f, 0.5f);
                    m.To(3.05f, 3.05f);
                    m.To(0.5f, 4f);
                    m.To(3.05f, 4.95f);
                    m.Fill(c);
                    m.Stroke(0.7f, c, true);
                    break;
                case UiIcon.EmoteMedal:
                    m.Begin();
                    for (int i = 0; i < 6; i++)
                    {
                        double angle = (30.0 + 60.0 * i) * System.Math.PI / 180.0;
                        m.To(3.2f + 2.5f * (float)System.Math.Cos(angle), 4f + 2.5f * (float)System.Math.Sin(angle));
                    }

                    m.Stroke(1.15f, c, true);
                    m.Disc(3.2f, 4f, 0.85f, c);
                    Line(m, 5.4f, 5.2f, 7.4f, 6f);
                    m.Stroke(1f, c);
                    Line(m, 5.4f, 4f, 7.2f, 4.35f);
                    m.Stroke(1f, c);
                    break;
                case UiIcon.CrewBax:
                    m.Begin();
                    m.To(1f, 1.8f);
                    m.To(5f, 1.8f);
                    m.To(7.2f, 4f);
                    m.To(5f, 6.2f);
                    m.To(1f, 6.2f);
                    m.To(2.4f, 4f);
                    m.Fill(c);
                    m.Stroke(0.8f, c, true);
                    m.Disc(4.9f, 4f, 0.75f, UiTokens.Cream);
                    break;
                case UiIcon.CrewTabbo:
                    Line(m, 0.9f, 4f, 4.6f, 4f);
                    m.Stroke(1.4f, c);
                    Line(m, 3f, 6.2f, 5.2f, 4f, 3f, 1.8f);
                    m.Stroke(1.4f, c);
                    Line(m, 7.1f, 1.2f, 7.1f, 6.8f);
                    m.Stroke(1.4f, c);
                    break;
                case UiIcon.CrewEnta:
                    Line(m, 1.4f, 5.6f, 6.6f, 5.6f);
                    m.Stroke(1.7f, c);
                    Line(m, 1.4f, 2.4f, 6.6f, 2.4f);
                    m.Stroke(1.7f, c);
                    break;
                case UiIcon.CrewTilda:
                    m.Begin();
                    for (int i = 0; i <= 22; i++)
                    {
                        float t = i / 22f;
                        m.To(1f + 6f * t, 4f + 1.35f * (float)System.Math.Sin(0.25 + 2.0 * System.Math.PI * t));
                    }

                    m.Stroke(1.8f, c);
                    break;
                case UiIcon.CrewUppa:
                    m.Begin();
                    m.To(4f, 7.2f);
                    m.To(1f, 4.2f);
                    m.To(2.7f, 4.2f);
                    m.To(2.7f, 1.2f);
                    m.To(5.3f, 1.2f);
                    m.To(5.3f, 4.2f);
                    m.To(7f, 4.2f);
                    m.Fill(c);
                    m.Stroke(0.9f, c, true);
                    break;
                case UiIcon.CrewAltie:
                    m.Begin();
                    m.Arc(4f, 1.7f, 3f, 3.6f, 180f, 0f);
                    m.Stroke(1.4f, c);
                    m.Disc(4f, 7f, 0.85f, c);
                    break;
                case UiIcon.CrewEski:
                    for (int i = 0; i < 3; i++)
                    {
                        Line(m, 1f + 2.2f * i, 1.6f, 2.6f + 2.2f * i, 6.4f);
                        m.Stroke(1.3f, c);
                    }

                    break;
                case UiIcon.CrewAsti:
                    for (int i = 0; i < 5; i++)
                    {
                        double angle = (90.0 + 72.0 * i) * System.Math.PI / 180.0;
                        float x = (float)System.Math.Cos(angle);
                        float y = (float)System.Math.Sin(angle);
                        Line(m, 4f + 0.4f * x, 4f + 0.4f * y, 4f + 3f * x, 4f + 3f * y);
                        m.Stroke(1.8f, c);
                    }

                    break;
            }
        }

        private static void DrawMedal(ShapeMesh m)
        {
            m.Begin();
            m.To(38f, 15f);
            m.Curve(38f, 15f, 46f, 8f, 53f, 9f, 58f, 11f);
            m.Curve(58f, 11f, 57f, 16f, 53f, 19f, 48f, 20f);
            m.Curve(48f, 20f, 52f, 20f, 55f, 21f, 57f, 23f);
            m.Curve(57f, 23f, 53f, 28f, 46f, 29f, 38f, 26f);
            m.Fill(UiTokens.Cream);
            m.Stroke(3f, UiTokens.Ink, true);
            Hexagon(m, 13f, 31f, 2f, 42f, 3f, 45f);
            m.Fill(UiTokens.Amber);
            m.Stroke(4f, UiTokens.Ink, true);
            Hexagon(m, 15.6f, 28.4f, 7.6f, 36.4f, 8.5f, 39.5f);
            m.Stroke(3f, UiTokens.Cream, true);
            m.Begin();
            m.To(25f, 12f);
            m.To(17f, 25.5f);
            m.To(23f, 25.5f);
            m.To(20f, 36f);
            m.To(29f, 22f);
            m.To(23f, 22f);
            m.Fill(UiTokens.Cream);
            m.Stroke(2f, UiTokens.Ink, true);
        }

        private static void DrawStickArrows(ShapeMesh m, uint c)
        {
            m.Begin();
            m.To(24f, 3f);
            m.To(29f, 9f);
            m.To(19f, 9f);
            m.Fill(c);
            m.Begin();
            m.To(24f, 45f);
            m.To(19f, 39f);
            m.To(29f, 39f);
            m.Fill(c);
            m.Begin();
            m.To(3f, 24f);
            m.To(9f, 19f);
            m.To(9f, 29f);
            m.Fill(c);
            m.Begin();
            m.To(45f, 24f);
            m.To(39f, 29f);
            m.To(39f, 19f);
            m.Fill(c);
        }

        private static void DrawArrow(ShapeMesh m)
        {
            ArrowOutline(m, 24f, 0f, 1f);
            m.Fill(UiTokens.Coral);
            m.Stroke(4.8f, UiTokens.Ink, true);
            ArrowOutline(m, 24f, 9.26f, 0.66f);
            m.Stroke(1.2f, UiTokens.White, true);
        }

        private static void ArrowOutline(ShapeMesh m, float cx, float y, float k)
        {
            m.Begin();
            m.To(cx, y + 3f * k);
            m.To(cx + 19f * k, y + 32f * k);
            m.To(cx + 7f * k, y + 32f * k);
            m.To(cx + 7f * k, y + 45f * k);
            m.To(cx - 7f * k, y + 45f * k);
            m.To(cx - 7f * k, y + 32f * k);
            m.To(cx - 19f * k, y + 32f * k);
        }

        private static void Hexagon(ShapeMesh m, float left, float right, float tipLeft, float tipRight, float top, float bottom)
        {
            float middle = 0.5f * (top + bottom);
            m.Begin();
            m.To(left, top);
            m.To(right, top);
            m.To(tipRight, middle);
            m.To(right, bottom);
            m.To(left, bottom);
            m.To(tipLeft, middle);
        }

        // Four corners on the falling key, counted from its middle and turned with it by 24 degrees.
        private static void Tip(ShapeMesh m, float x0, float y0, float x1, float y1, float x2, float y2, float x3, float y3)
        {
            m.Begin();
            Tip(m, x0, y0);
            Tip(m, x1, y1);
            Tip(m, x2, y2);
            Tip(m, x3, y3);
        }

        private static void Tip(ShapeMesh m, float x, float y)
        {
            const float middle = 30f, cos = 0.9135f, sin = 0.4067f;
            m.To(middle + (cos * x) - (sin * y), middle + (sin * x) + (cos * y));
        }

        private static void Line(ShapeMesh m, float x0, float y0, float x1, float y1)
        {
            m.Begin();
            m.To(x0, y0);
            m.To(x1, y1);
        }

        private static void Line(ShapeMesh m, float x0, float y0, float x1, float y1, float x2, float y2)
        {
            m.Begin();
            m.To(x0, y0);
            m.To(x1, y1);
            m.To(x2, y2);
        }
    }
}
