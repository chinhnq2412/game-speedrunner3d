using System;
using System.Collections.Generic;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;

namespace SpeedRunner.Tests.UI
{
    /// <summary>F8: labels of co-players say "AI", there are never more than three, and none covers what the runner has to see.</summary>
    public sealed class WorldLabelTests
    {
        private const float PlateFrame = 9f;
        private const float ChipFrame = 6f;

        /// <summary>A name plate and a chip carry "AI" in both languages, with name tags on and off.</summary>
        [Test]
        public void EveryKindOfLabelSaysAi()
        {
            foreach (string language in TextTable.Languages)
            {
                TextTable table = TextSource.Table(language);
                foreach (bool nameTags in new[] { true, false })
                {
                    var placer = new CrewLabelPlacer();
                    placer.Begin(HudLayoutTests.Wide());
                    placer.Place(new[] { Figure(0, 1000f, 500f, 200f, LabelKind.Plate) }, 1, nameTags, false);
                    Assert.That(placer.Count, Is.EqualTo(1));
                    Assert.That(placer[0].Kind, Is.EqualTo(nameTags ? LabelKind.Plate : LabelKind.Chip));
                    string shown = table.Get(placer[0].Kind == LabelKind.Plate ? TextIds.AiLine : TextIds.AiChip);
                    Assert.That(shown, Does.Match("\\bAI\\b"));
                }
            }
        }

        /// <summary>In crowds of any shape: at most three labels, none on the HUD, on Tavi, on another label or on another co-player.</summary>
        [Test]
        public void LabelsNeverCoverAnything()
        {
            var random = new Random(20261224);
            int shown = 0;
            foreach (HudLayout layout in new[] { HudLayoutTests.Wide(), HudLayoutTests.Narrow() })
            {
                var placer = new CrewLabelPlacer();
                var regions = new UiRect[HudLayout.BlockCount];
                layout.CopyBlocks(regions);
                for (int frame = 0; frame < 4000; frame++)
                {
                    CrewFigure[] figures = Crowd(random, layout.Width);
                    var tavi = UiRect.Around(0.5f * layout.Width, 620f, 150f, 260f);
                    placer.Begin(layout);
                    placer.Block(tavi);
                    placer.Place(figures, figures.Length, frame % 2 == 0, false);
                    Assert.That(placer.Count, Is.LessThanOrEqualTo(CrewLabelPlacer.MaxLabels));
                    shown += placer.Count;
                    for (int i = 0; i < placer.Count; i++)
                    {
                        CrewLabel label = placer[i];
                        UiRect box = label.Box.Grow(label.Kind == LabelKind.Plate ? PlateFrame : ChipFrame);
                        Assert.That(box.Overlaps(tavi), Is.False, "Tavi in frame " + frame);
                        AssertFree(box, regions, frame);
                        foreach (CrewFigure figure in figures)
                        {
                            Assert.That(figure.Id != label.Id && box.Overlaps(CrewLabelPlacer.FigureBox(figure)), Is.False,
                                "another co-player in frame " + frame);
                        }

                        for (int k = i + 1; k < placer.Count; k++)
                        {
                            Assert.That(placer[k].Id, Is.Not.EqualTo(label.Id));
                            Assert.That(box.Overlaps(placer[k].Box), Is.False, "labels in frame " + frame);
                        }
                    }
                }
            }

            Assert.That(shown, Is.GreaterThan(4000), "the crowds are too hard to prove anything");
        }

        /// <summary>
        /// Every co-player from 80 px carries at least the chip, wherever it is; from 140 px the plate; below 80 px nothing. The hall
        /// has no exception (decision of 2026-12-24 over section 5 of UI_DESIGN.md: AI participants are identified everywhere).
        /// </summary>
        /// <param name="tall">Height of the figure in pixels.</param>
        /// <param name="wanted">What the place allows.</param>
        /// <param name="shown">The label it carries.</param>
        [TestCase(70f, LabelKind.Plate, LabelKind.None)]
        [TestCase(80f, LabelKind.Plate, LabelKind.Chip)]
        [TestCase(100f, LabelKind.Plate, LabelKind.Chip)]
        [TestCase(140f, LabelKind.Plate, LabelKind.Plate)]
        [TestCase(300f, LabelKind.Chip, LabelKind.Chip)]
        [TestCase(300f, LabelKind.None, LabelKind.None)]
        public void TheLabelFollowsTheHeightOfTheFigure(float tall, LabelKind wanted, LabelKind shown)
        {
            var placer = new CrewLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            placer.Place(new[] { Figure(1, 1000f, 500f, tall, wanted) }, 1, true, false);
            Assert.That(placer.Count, Is.EqualTo(shown == LabelKind.None ? 0 : 1));
            Assert.That(placer.Count == 0 ? LabelKind.None : placer[0].Kind, Is.EqualTo(shown));
        }

        /// <summary>After a knock-out only one bubble is left.</summary>
        [Test]
        public void KnockOutLeavesOneBubble()
        {
            CrewFigure first = Figure(2, 900f, 500f, 220f, LabelKind.Plate);
            CrewFigure second = Figure(3, 1300f, 500f, 220f, LabelKind.Plate);
            second.Emote = 4;
            var placer = new CrewLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            placer.Place(new[] { first, second }, 2, true, true);
            Assert.That(placer.Count, Is.EqualTo(0));
            Assert.That(placer.Emote, Is.EqualTo(4));
            Assert.That(placer.EmoteBox.CentreX, Is.EqualTo(1300f).Within(1f));
        }

        /// <summary>The bubble of a labelled co-player hangs over its label.</summary>
        [Test]
        public void BubbleHangsOverTheLabel()
        {
            CrewFigure figure = Figure(2, 1000f, 560f, 220f, LabelKind.Plate);
            figure.Emote = 1;
            var placer = new CrewLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            placer.Place(new[] { figure }, 1, true, false);
            Assert.That(placer.Count, Is.EqualTo(1));
            Assert.That(placer.Emote, Is.EqualTo(1));
            Assert.That(placer.EmoteBox.Bottom, Is.LessThan(placer[0].Box.Y));
        }

        /// <summary>
        /// While another co-player runs past, a chip slides by small steps and changes the side of the head once, when the passer
        /// takes its place. It never flickers, and it hangs over the head again when the way is free.
        /// </summary>
        [Test]
        public void ChipChangesSideOnlyOnce()
        {
            const float SmallStep = 17.1f;
            var placer = new CrewLabelPlacer();
            HudLayout layout = HudLayoutTests.Wide();
            UiRect first = default;
            UiRect before = default;
            int jumps = 0;
            for (int frame = 0; frame < 240; frame++)
            {
                CrewFigure owner = Figure(4, 1000f, 500f, 180f, LabelKind.Chip);
                CrewFigure passer = Figure(5, 700f + 3f * frame, 380f, 160f, LabelKind.None);
                placer.Begin(layout);
                placer.Place(new[] { owner, passer }, 2, true, false);
                Assert.That(placer.Count, Is.EqualTo(1), "the chip vanished in frame " + frame);
                UiRect box = placer[0].Box;
                if (frame == 0)
                {
                    first = box;
                }
                else if (Math.Abs(box.X - before.X) + Math.Abs(box.Y - before.Y) > SmallStep)
                {
                    jumps++;
                }

                before = box;
            }

            Assert.That(jumps, Is.LessThanOrEqualTo(1));
            Assert.That(before.X, Is.EqualTo(first.X).Within(0.01f));
            Assert.That(before.Y, Is.EqualTo(first.Y).Within(0.01f));
        }

        /// <summary>On a plaza BANK hangs over the Medal, GO FOR in the gate, and neither covers Tavi or the other.</summary>
        [Test]
        public void PlazaLabelsFindTheirPlaces()
        {
            var placer = new WorldLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            var tavi = UiRect.Around(1200f, 700f, 150f, 260f);
            placer.Block(tavi);
            placer.PlacePlaza(new ScreenPoint(1480f, 700f, 80f), new ScreenPoint(1200f, 420f, 30f), Header(1200f, 420f, 30f),
                330f, 330f, 72f, 620f, 128f);
            Assert.That(placer.HasBank, Is.True);
            Assert.That(placer.HasGo, Is.True);
            Assert.That(placer.HasSign, Is.False, "far away the sign is not readable");
            Assert.That(placer.Bank.Bottom, Is.LessThan(700f));
            Assert.That(placer.Bank.Overlaps(placer.Go), Is.False);
            Assert.That(placer.Bank.Overlaps(tavi), Is.False);
            Assert.That(placer.Go.Overlaps(tavi), Is.False);
        }

        /// <summary>
        /// From the distance at which the sign shows on, the sign and GO FOR both have a place and none of them covers the header
        /// with the name of the zone.
        /// </summary>
        /// <param name="scale">Pixels of a metre at the gate.</param>
        [TestCase(48f)]
        [TestCase(59f)]
        [TestCase(80f)]
        public void GateShowsSignAndGoForTogether(float scale)
        {
            const float Ground = 560f;
            var placer = new WorldLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            ScreenPoint header = Header(1500f, Ground, scale);
            placer.PlacePlaza(default, new ScreenPoint(1500f, Ground, scale), header, 330f, 400f, 72f, 560f, 128f);
            Assert.That(placer.HasSign, Is.True);
            Assert.That(placer.HasGo, Is.True);
            Assert.That(placer.Sign.Y, Is.GreaterThan(header.Y));
            Assert.That(placer.Go.Y, Is.GreaterThan(placer.Sign.Bottom));
        }

        /// <summary>A co-player in the gate moves GO FOR away from itself.</summary>
        [Test]
        public void GoForKeepsClearOfCoPlayers()
        {
            const float Ground = 560f;
            var placer = new WorldLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            UiRect runner = CrewLabelPlacer.FigureBox(Figure(1, 1500f, Ground - 90f, 90f, LabelKind.Plate));
            placer.Block(runner);
            placer.PlacePlaza(default, new ScreenPoint(1500f, Ground, 56f), Header(1500f, Ground, 56f), 330f, 400f, 72f, 560f, 128f);
            Assert.That(placer.HasGo && placer.Go.Overlaps(runner), Is.False);
        }

        /// <summary>
        /// While Tavi crosses a plaza every label that shows lies inside the picture, also when the Bank key passes under the
        /// camera. Without a co-player in the gate GO FOR always shows.
        /// </summary>
        /// <param name="wide">True for 2400 x 1080.</param>
        [TestCase(true)]
        [TestCase(false)]
        public void LabelsStayInThePictureAcrossThePlaza(bool wide)
        {
            // The plaza camera of GDD.md section 3 at 6 m/s: 8.5 m back, 4.2 m up, 50 degrees; it looks at a point 5.5 m ahead.
            const float Focus = 1158f;
            const float Back = 8.5f;
            const float Up = 4.2f;
            float pitch = (float)Math.Atan2(3.2, 14.0);
            HudLayout layout = wide ? HudLayoutTests.Wide() : HudLayoutTests.Narrow();
            var placer = new WorldLabelPlacer();
            int bank = 0;
            for (float z = 0f; z <= 20f; z += 0.1f)
            {
                ScreenPoint See(float x, float y, float at)
                {
                    float ahead = at - z + Back;
                    float depth = ahead * (float)Math.Cos(pitch) - (y - Up) * (float)Math.Sin(pitch);
                    float height = ahead * (float)Math.Sin(pitch) + (y - Up) * (float)Math.Cos(pitch);
                    return depth < 0.3f ? default
                        : new ScreenPoint(0.5f * layout.Width + x * Focus / depth, 540f - height * Focus / depth, Focus / depth);
                }

                placer.Begin(layout);
                ScreenPoint feet = See(0f, 0f, z);
                placer.Block(UiRect.FromEdges(feet.X - 0.8f * feet.Scale, feet.Y - 2.3f * feet.Scale, feet.X + 0.8f * feet.Scale, feet.Y));
                placer.PlacePlaza(See(-4.5f, 0f, 7f), See(2f, 0f, 22f), See(2f, WorldLabelPlacer.HeaderEdge, 22f), 345f, 411f, 72f, 570f, 128f);
                Assert.That(placer.HasGo, Is.True, "GO FOR at " + z);
                AssertInPicture(placer.Go, layout, z);
                if (placer.HasBank)
                {
                    bank++;
                    AssertInPicture(placer.Bank, layout, z);
                }

                if (placer.HasSign)
                {
                    AssertInPicture(placer.Sign, layout, z);
                }
            }

            Assert.That(bank, Is.GreaterThan(40), "BANK has to show while Tavi comes to the key");
        }

        /// <summary>The greeting co-player of the approved hall picture (17-hall-crew) gets its plate beside START GATE.</summary>
        [Test]
        public void PlateFitsBesideTheStartGate()
        {
            HudLayout layout = HudLayoutTests.Wide();
            var placer = new CrewLabelPlacer();
            placer.Begin(layout, true);
            placer.Block(UiRect.Around(1200f, 434f, 411f, 72f).Grow(6f));
            CrewFigure[] figures = { Figure(1, 1665f, layout.Safe.Bottom - 460f, 220f, LabelKind.Plate) };
            placer.Place(figures, 1, true, false);
            Assert.That(placer.Count, Is.EqualTo(1));
            Assert.That(placer[0].Kind, Is.EqualTo(LabelKind.Plate));
        }

        /// <summary>Without a free place there is no label, and an old one does not stay.</summary>
        [Test]
        public void BlockedLabelsAreDropped()
        {
            var placer = new WorldLabelPlacer();
            placer.Begin(HudLayoutTests.Narrow());
            placer.Block(new UiRect(0f, 0f, 1920f, 1080f));
            placer.PlacePlaza(new ScreenPoint(1100f, 600f, 80f), new ScreenPoint(960f, 520f, 60f), Header(960f, 520f, 60f),
                330f, 330f, 72f, 620f, 128f);
            Assert.That(placer.HasBank || placer.HasGo || placer.HasSign, Is.False);
            placer.Begin(HudLayoutTests.Narrow());
            placer.PlaceHall(default, 330f, 72f, 620f, 58f);
            Assert.That(placer.HasGo || placer.HasSign, Is.False);
        }

        /// <summary>In the hall the speed line hangs over START GATE.</summary>
        [Test]
        public void HallSignHangsOverStartGate()
        {
            var placer = new WorldLabelPlacer();
            placer.Begin(HudLayoutTests.Wide());
            placer.PlaceHall(Header(1200f, 463f, 33.5f), 330f, 72f, 700f, 58f);
            Assert.That(placer.HasSign && placer.HasGo, Is.True);
            Assert.That(placer.Sign.Bottom, Is.LessThan(placer.Go.Y));

            // The approved picture of the hall has them at 343 and 434.
            Assert.That(placer.Sign.CentreY, Is.EqualTo(343f).Within(4f));
            Assert.That(placer.Go.CentreY, Is.EqualTo(434f).Within(4f));
        }

        /// <summary>The rim waits for the spark, a new level shows at once and the speed counts up.</summary>
        [Test]
        public void SparkMeterFollowsTheSparks()
        {
            var meter = new SparkMeter();
            meter.Set(1, 17, 0.2f, false);
            Assert.That(meter.Fraction, Is.EqualTo(0.2f));
            meter.Set(1, 17, 0.4f, false);
            meter.Tick(0.3f);
            Assert.That(meter.Fraction, Is.EqualTo(0.2f), "the spark still flies");
            Run(meter, 0.4f);
            Assert.That(meter.Fraction, Is.EqualTo(0.4f).Within(0.001f));
            meter.Set(2, 19, 0.1f, false);
            Assert.That(meter.Level, Is.EqualTo(2));
            Assert.That(meter.White, Is.True);
            Assert.That(meter.Pops, Is.EqualTo(1));
            Run(meter, 0.5f);
            Assert.That(meter.White, Is.False);
            Assert.That(meter.KmH, Is.EqualTo(19));
            Assert.That(meter.Fraction, Is.EqualTo(0.1f).Within(0.001f));
            meter.Set(2, 19, 0.3f, true);
            Run(meter, 0.15f);
            Assert.That(meter.Fraction, Is.EqualTo(0.3f).Within(0.001f), "with Less motion nothing flies");
        }

        /// <summary>Shapes of the interface are built from whole triangles with points inside their frame.</summary>
        [Test]
        public void IconsDrawInsideTheirFrame()
        {
            var mesh = new ShapeMesh();
            foreach (UiIcon icon in (UiIcon[])Enum.GetValues(typeof(UiIcon)))
            {
                mesh.Clear();
                IconSet.Draw(mesh, icon, 50f, 50f, 100f, UiTokens.Ink);
                Assert.That(mesh.IndexCount % 3, Is.EqualTo(0), icon.ToString());
                Assert.That(mesh.IndexCount > 0, Is.EqualTo(icon != UiIcon.None), icon.ToString());
                for (int i = 0; i < mesh.IndexCount; i++)
                {
                    Assert.That(mesh.IndexAt(i), Is.InRange(0, mesh.VertexCount - 1), icon.ToString());
                }
            }
        }

        /// <summary>The falling key, the roller and the snowball stay as light as the other signs of a danger.</summary>
        /// <param name="icon">The icon.</param>
        [TestCase(UiIcon.DangerFade)]
        [TestCase(UiIcon.Roller)]
        [TestCase(UiIcon.Snowball)]
        public void SignsOfDangersAreLight(UiIcon icon)
        {
            var mesh = new ShapeMesh();
            IconSet.Draw(mesh, icon, 20f, 20f, 40f, UiTokens.Ink);
            Assert.That(mesh.IndexCount / 3, Is.InRange(30, 300));
            for (int i = 0; i < mesh.VertexCount; i++)
            {
                Assert.That(mesh.VertexAt(i).X, Is.InRange(-1f, 41f), "x of point " + i);
                Assert.That(mesh.VertexAt(i).Y, Is.InRange(-1f, 41f), "y of point " + i);
            }
        }

        private static void Run(SparkMeter meter, float seconds)
        {
            for (float t = 0f; t < seconds; t += 1f / 60f)
            {
                meter.Tick(1f / 60f);
            }
        }

        private static CrewFigure[] Crowd(Random random, float width)
        {
            var figures = new List<CrewFigure>();
            int count = random.Next(1, 9);
            for (int id = 0; id < count; id++)
            {
                float tall = 60f + 260f * (float)random.NextDouble();
                CrewFigure figure = Figure(id, (float)random.NextDouble() * width, 250f + 500f * (float)random.NextDouble(), tall,
                    random.Next(2) == 0 ? LabelKind.Plate : LabelKind.Chip);
                figure.Emote = random.Next(4) == 0 ? 1 : 0;
                figures.Add(figure);
            }

            return figures.ToArray();
        }

        private static ScreenPoint Header(float x, float ground, float scale)
        {
            return new ScreenPoint(x, ground - WorldLabelPlacer.HeaderEdge * scale, scale);
        }

        private static CrewFigure Figure(int id, float x, float top, float tall, LabelKind wanted)
        {
            return new CrewFigure { Id = id, X = x, Top = top, Tall = tall, Wanted = wanted };
        }

        private static void AssertInPicture(in UiRect box, HudLayout layout, float z)
        {
            bool inside = box.X >= layout.Safe.X && box.Right <= layout.Safe.Right && box.Y >= 0f && box.Bottom <= layout.Safe.Bottom;
            Assert.That(inside, Is.True, box + " at " + z);
        }

        private static void AssertFree(in UiRect box, UiRect[] regions, int frame)
        {
            foreach (UiRect region in regions)
            {
                Assert.That(box.Overlaps(region), Is.False, "HUD in frame " + frame);
            }
        }
    }
}
