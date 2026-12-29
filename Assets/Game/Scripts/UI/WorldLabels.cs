using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The labels that hang in the world: BANK over the Medal, GO FOR and the gate sign on a plaza, the sign and START GATE at
    /// Gate 1 in the hall. Without a free place a label fades out; the split plate still carries the words.
    /// </summary>
    internal sealed class WorldLabels
    {
        private const float Height = 72f;
        private const float Icon = 48f;
        private const float Gap = 10f;
        private const float Padding = 34f;

        // Metres before Gate 1 from which its labels hang under it. From farther away they would fill the whole opening, and with it
        // the first look at zone 1 and at the co-players there; the plate at the top has the zone and the speed it needs.
        private const float NearGate = 17f;

        private sealed class Tag
        {
            public RectTransform Root;
            public Fader Fader;
            public ShapeGraphic Plate;
            public RectTransform Icon;
            public Text Text;
            public float IconWidth;
            public float Width;
            public int Value = -1;
        }

        private readonly UiContext _ui;
        private readonly WorldLabelPlacer _placer = new WorldLabelPlacer();
        private readonly Tag _bank;
        private readonly Tag _go;
        private readonly GateSign _sign;
        private LabelPointer _pointer;
        private float _pointerX;

        public WorldLabels(UiContext ui, Transform parent)
        {
            _ui = ui;
            _sign = new GateSign(ui, parent);
            _go = Create("Go", parent, UiTokens.Aqua, UiIcon.Go, Icon, false);
            _bank = Create("Bank", parent, UiTokens.Amber, UiIcon.Medal, 1.25f * Icon, true);
        }

        /// <summary>The places of this frame, for the labels of the crew.</summary>
        public WorldLabelPlacer Places => _placer;

        public void Translate()
        {
            _bank.Value = -1;
            _go.Value = -1;
            _sign.Translate();
        }

        /// <summary>Places and shows the labels of a frame.</summary>
        /// <param name="model">State of the game.</param>
        /// <param name="world">The camera.</param>
        /// <param name="allowed">False while a panel, a knock-out or an arrival hides all labels.</param>
        /// <param name="tavi">The part of the picture Tavi fills.</param>
        /// <param name="danger">The part a danger fills; without a danger it is empty.</param>
        /// <param name="menu">The part the menu buttons of the hall or the panel of a stand fill, or empty.</param>
        /// <param name="crew">The co-players of the frame before, or null; on a plaza the labels keep clear of them.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        /// <param name="mark">The part a coach mark fills, or empty.</param>
        public void Show(in HudModel model, Projector world, bool allowed, in UiRect tavi, in UiRect danger, in UiRect menu,
            IReadOnlyList<CrewView> crew, float dt, in UiRect mark = default)
        {
            _placer.Begin(_ui.Layout);
            if (tavi.W > 0f)
            {
                _placer.Block(tavi);
            }

            if (danger.W > 0f)
            {
                _placer.Block(danger);
            }

            if (menu.W > 0f)
            {
                _placer.Block(menu);
            }

            if (mark.W > 0f)
            {
                _placer.Block(mark);
            }

            // Gate 1 lies 31 m from the first spawn; an anchor that was never set would hang over Tavi's head.
            bool gateKnown = model.GoAt.Z != 0f || model.GoAt.X != 0f;
            if (allowed && gateKnown && model.Area == AreaId.Hall && Mathf.Abs(model.GoAt.Z - model.Tavi.Z) < NearGate)
            {
                _sign.Write(true, model.NextZone, model.Hint, model.KmH, model.NeedKmH);
                Write(_go, _ui.Text.Get(TextIds.StartGate), 0);
                _placer.PlaceHall(world.At(model.GoAt, WorldLabelPlacer.HeaderEdge), _go.Width, Height, _sign.Size.x, _sign.Size.y);
            }
            else if (allowed && model.OnPlatform)
            {
                BlockCrew(crew, world);
                if (_bank.Value != model.Prize)
                {
                    Write(_bank, _ui.Text.Format(TextIds.Bank, _ui.Amount(model.Prize)), model.Prize);
                }

                bool further = model.NextPrize > 0;
                if (further && _go.Value != model.NextPrize)
                {
                    Write(_go, _ui.Text.Format(TextIds.GoFor, _ui.Amount(model.NextPrize)), model.NextPrize);
                }

                _sign.Write(false, model.NextZone, model.Hint, model.KmH, model.NeedKmH);
                _placer.PlacePlaza(world.At(model.BankAt), further ? world.At(model.GoAt) : default,
                    further ? world.At(model.GoAt, WorldLabelPlacer.HeaderEdge) : default, _bank.Width, _go.Width, Height,
                    _sign.Size.x, _sign.Size.y);
            }

            if (_placer.HasBank && (_pointer != _placer.Pointer || Mathf.Abs(_pointerX - _placer.PointerX) > 0.5f))
            {
                _pointer = _placer.Pointer;
                _pointerX = _placer.PointerX;
                _bank.Plate.Redraw();
            }

            Apply(_bank, _placer.HasBank, _placer.Bank, dt);
            Apply(_go, _placer.HasGo, _placer.Go, dt);
            _sign.Show(_placer.HasSign, _placer.Sign, dt);
        }

        private void BlockCrew(IReadOnlyList<CrewView> crew, Projector world)
        {
            for (int i = 0; crew != null && i < crew.Count; i++)
            {
                if (CrewLabels.TryFigure(crew[i], world, out CrewFigure figure))
                {
                    _placer.Block(CrewLabelPlacer.FigureBox(figure));
                }
            }
        }

        private static void Apply(Tag tag, bool shown, in UiRect place, float dt)
        {
            if (shown)
            {
                HudFactory.Put(tag.Root, place);
            }

            tag.Fader.Tick(shown, UiTokens.FadeSeconds, dt);
        }

        private static void Write(Tag tag, string value, int number)
        {
            if (tag.Value == number && tag.Text.text == value)
            {
                return;
            }

            tag.Value = number;
            float text = HudFactory.Fit(tag.Text, value, 48, 600f);
            tag.Width = 2f * Padding + tag.IconWidth + Gap + text;
            tag.Root.sizeDelta = new Vector2(tag.Width, Height);
            HudFactory.Put(tag.Plate.rectTransform, new UiRect(0f, 0f, tag.Width, Height));
            HudFactory.Put(tag.Icon, new UiRect(Padding, 0.5f * (Height - Icon), tag.IconWidth, Icon));
            HudFactory.Put(tag.Text.rectTransform, new UiRect(Padding + tag.IconWidth + Gap, 0f, text, Height));
            tag.Plate.Redraw();
        }

        private Tag Create(string name, Transform parent, uint fill, UiIcon icon, float iconWidth, bool pointer)
        {
            var tag = new Tag { Root = HudFactory.Node(name, parent, new UiRect(0f, 0f, 300f, Height)), IconWidth = iconWidth };
            tag.Fader = new Fader(tag.Root);
            tag.Plate = HudFactory.Shape("Plate", tag.Root, default, (mesh, w, h) =>
            {
                mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, fill);
                if (pointer)
                {
                    DrawPointer(mesh, w, h, fill);
                }
            });
            tag.Icon = HudFactory.Icon("Icon", tag.Root, new UiRect(0f, 0f, iconWidth, Icon), icon, UiTokens.Ink).rectTransform;
            tag.Text = HudFactory.Label(_ui, "Text", tag.Root, default, 48, UiTokens.Ink);
            tag.Text.fontStyle = FontStyle.BoldAndItalic;
            return tag;
        }

        private void DrawPointer(ShapeMesh mesh, float w, float h, uint fill)
        {
            if (_pointer == LabelPointer.None)
            {
                return;
            }

            float x = _pointer == LabelPointer.Down ? _pointerX : _pointer == LabelPointer.Left ? 0f : w;
            float y = _pointer == LabelPointer.Down ? h : 0.5f * h;
            float outX = _pointer == LabelPointer.Left ? -1f : _pointer == LabelPointer.Right ? 1f : 0f;
            float outY = _pointer == LabelPointer.Down ? 1f : 0f;
            Triangle(mesh, x, y, outX, outY, 22f, 24f, 2f, UiTokens.Ink);
            Triangle(mesh, x, y, outX, outY, 13f, 13f, 7f, fill);
        }

        private static void Triangle(ShapeMesh mesh, float x, float y, float outX, float outY, float half, float length, float inside,
            uint colour)
        {
            mesh.Begin();
            mesh.To(x - outX * inside - outY * half, y - outY * inside - outX * half);
            mesh.To(x + outX * length, y + outY * length);
            mesh.To(x - outX * inside + outY * half, y - outY * inside + outX * half);
            mesh.Fill(colour);
        }
    }
}
