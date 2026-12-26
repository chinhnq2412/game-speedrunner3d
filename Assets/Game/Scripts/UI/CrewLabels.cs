using System.Collections.Generic;
using SpeedRunner.Contracts;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The emotes over the co-players and, while <see cref="UiContext.CrewTags"/> is on, their name plates and AI chips. Every
    /// label with a name says "AI", so nobody can take a co-player for a person.
    /// </summary>
    internal sealed class CrewLabels
    {
        private const int CrewCount = 8;
        private const float NameRow = 60f;
        private const float BodyHalfWidth = 0.8f;
        private const float BodyHeight = 2.3f;

        /// <summary>Heights of the co-players in metres, in the order of the roster (AI_CO_PLAYERS.md section 3).</summary>
        private static readonly float[] BodyHeights = { 1.60f, 1.47f, 1.60f, 1.80f, 1.47f, 1.68f, 1.68f, 1.38f };

        private sealed class Tag
        {
            public RectTransform Root;
            public Fader Fader;
            public ShapeGraphic Emblem;
            public Text Name;
            public Text Ai;
            public int Id = -1;
        }

        private readonly UiContext _ui;
        private readonly CrewLabelPlacer _placer = new CrewLabelPlacer();
        private readonly CrewFigure[] _figures = new CrewFigure[CrewCount];
        private readonly float[] _distances = new float[CrewCount];
        private readonly Tag[] _plates = new Tag[CrewLabelPlacer.MaxLabels];
        private readonly Tag[] _chips = new Tag[CrewLabelPlacer.MaxLabels];
        private readonly bool[] _used = new bool[CrewLabelPlacer.MaxLabels];
        private readonly RectTransform _emote;
        private readonly Fader _emoteFader;
        private readonly ShapeGraphic _emoteShape;
        private int _emoteShown;

        public CrewLabels(UiContext ui, Transform parent)
        {
            _ui = ui;
            for (int i = 0; i < CrewLabelPlacer.MaxLabels; i++)
            {
                _plates[i] = CreatePlate("Plate" + i, parent);
                _chips[i] = CreateChip("Chip" + i, parent);
            }

            const float Size = CrewLabelPlacer.EmoteSize;
            _emoteShape = HudFactory.Shape("Emote", parent, new UiRect(0f, 0f, Size, Size), DrawEmote);
            _emote = _emoteShape.rectTransform;
            _emoteFader = new Fader(_emote);
        }

        /// <summary>The places of the last frame.</summary>
        public CrewLabelPlacer Places => _placer;

        public void Translate()
        {
            foreach (Tag tag in _plates)
            {
                tag.Id = -1;
            }

            foreach (Tag tag in _chips)
            {
                tag.Id = -1;
            }
        }

        /// <summary>Starts a frame; then the caller blocks what no label may cover.</summary>
        /// <param name="hall">True in the hall.</param>
        public void Begin(bool hall)
        {
            _placer.Begin(_ui.Layout, hall);
        }

        /// <summary>Places and shows the labels.</summary>
        /// <param name="crew">All co-players, or null for none.</param>
        /// <param name="model">State of the game.</param>
        /// <param name="world">The camera.</param>
        /// <param name="allowed">False while no label may show at all.</param>
        /// <param name="emoteOnly">True after a knock-out.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(IReadOnlyList<CrewView> crew, in HudModel model, Projector world, bool allowed, bool emoteOnly, float dt)
        {
            int count = allowed && crew != null ? Collect(crew, model, world) : 0;
            _placer.Place(_figures, count, _ui.NameTags, emoteOnly || !_ui.CrewTags);
            ShowTags(_plates, LabelKind.Plate, dt);
            ShowTags(_chips, LabelKind.Chip, dt);
            bool emote = _placer.Emote > 0;
            if (emote)
            {
                HudFactory.Put(_emote, _placer.EmoteBox);
                if (_emoteShown != _placer.Emote)
                {
                    _emoteShown = _placer.Emote;
                    _emoteShape.Redraw();
                }
            }

            _emoteFader.Tick(emote, UiTokens.FadeSeconds, dt);
        }

        /// <summary>The part of the picture a runner fills.</summary>
        /// <param name="feet">Its feet in the picture.</param>
        /// <returns>The area, empty when it is behind the camera.</returns>
        public static UiRect BodyBox(in ScreenPoint feet)
        {
            return feet.Visible
                ? UiRect.FromEdges(feet.X - BodyHalfWidth * feet.Scale, feet.Y - BodyHeight * feet.Scale,
                    feet.X + BodyHalfWidth * feet.Scale, feet.Y + 0.1f * feet.Scale)
                : default;
        }

        /// <summary>Finds a drawn co-player in the picture.</summary>
        public static bool TryFigure(in CrewView view, Projector world, out CrewFigure figure)
        {
            figure = default;
            if (!view.Drawn || view.Id < 0 || view.Id >= CrewCount)
            {
                return false;
            }

            ScreenPoint feet = world.At(view.State.Feet);
            float tall = BodyHeights[view.Id] * feet.Scale;
            figure = new CrewFigure
            {
                Id = view.Id,
                X = feet.X,
                Top = feet.Y - tall,
                Tall = tall,
                Wanted = view.Label,
                Emote = view.Emote
            };
            return feet.Visible;
        }

        /// <summary>Lists the co-players in front of the camera, the nearest to Tavi first.</summary>
        private int Collect(IReadOnlyList<CrewView> crew, in HudModel model, Projector world)
        {
            int count = 0;
            for (int i = 0; i < crew.Count && count < CrewCount; i++)
            {
                CrewView view = crew[i];
                if (!TryFigure(view, world, out CrewFigure figure))
                {
                    continue;
                }

                float dx = view.State.Feet.X - model.Tavi.X;
                float dz = view.State.Feet.Z - model.Tavi.Z;
                float distance = dx * dx + dz * dz;
                int at = count++;
                while (at > 0 && _distances[at - 1] > distance)
                {
                    _distances[at] = _distances[at - 1];
                    _figures[at] = _figures[at - 1];
                    at--;
                }

                _distances[at] = distance;
                _figures[at] = figure;
            }

            return count;
        }

        /// <summary>Gives each label of one kind to the tag that carried this co-player before, else to a free one.</summary>
        private void ShowTags(Tag[] tags, LabelKind kind, float dt)
        {
            for (int i = 0; i < tags.Length; i++)
            {
                _used[i] = false;
            }

            for (int i = 0; i < _placer.Count; i++)
            {
                CrewLabel label = _placer[i];
                if (label.Kind != kind)
                {
                    continue;
                }

                int slot = SlotFor(tags, label.Id);
                _used[slot] = true;
                Write(tags[slot], label.Id);
                HudFactory.Put(tags[slot].Root, label.Box);
            }

            for (int i = 0; i < tags.Length; i++)
            {
                tags[i].Fader.Tick(_used[i], UiTokens.FadeSeconds, dt);
            }
        }

        private int SlotFor(Tag[] tags, int id)
        {
            int free = 0;
            for (int i = 0; i < tags.Length; i++)
            {
                if (tags[i].Id == id && !_used[i])
                {
                    return i;
                }

                // A tag that is still fading keeps its text while another one is idle.
                if (!_used[i] && (_used[free] || !tags[i].Fader.Visible))
                {
                    free = i;
                }
            }

            return free;
        }

        private void Write(Tag tag, int id)
        {
            if (tag.Id == id)
            {
                return;
            }

            tag.Id = id;
            tag.Emblem.Redraw();
            if (tag.Name != null)
            {
                HudFactory.Fit(tag.Name, _ui.Text.Get(TextIds.CrewName[id]), UiTokens.Label, 260f);
                HudFactory.Fit(tag.Ai, _ui.Text.Get(TextIds.AiLine), UiTokens.Label, 336f);
            }
            else
            {
                tag.Ai.text = _ui.Text.Get(TextIds.AiChip);
            }
        }

        private Tag CreatePlate(string name, Transform parent)
        {
            const float Width = CrewLabelPlacer.PlateWidth;
            const float Height = CrewLabelPlacer.PlateHeight;
            var tag = new Tag { Root = HudFactory.Node(name, parent, new UiRect(0f, 0f, Width, Height)) };
            tag.Fader = new Fader(tag.Root);
            HudFactory.Shape("Plate", tag.Root, new UiRect(0f, 0f, Width, Height), DrawPlate);
            tag.Emblem = HudFactory.Shape("Emblem", tag.Root, new UiRect(22f, 8f, 44f, 44f), (mesh, w, h) =>
            {
                mesh.Box(0f, 0f, w, h, 10f, UiTokens.Cream);
                IconSet.Draw(mesh, IconSet.Emblem(tag.Id), 0.5f * w, 0.5f * h, 34f, UiTokens.Ink);
            });
            tag.Name = HudFactory.Label(_ui, "Name", tag.Root, new UiRect(78f, 0f, 270f, NameRow), UiTokens.Label, UiTokens.Cream);
            tag.Ai = HudFactory.Label(_ui, "Ai", tag.Root, new UiRect(0f, NameRow, Width, Height - NameRow), UiTokens.Label, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            return tag;
        }

        private Tag CreateChip(string name, Transform parent)
        {
            const float Width = CrewLabelPlacer.ChipWidth;
            const float Height = CrewLabelPlacer.ChipHeight;
            var tag = new Tag { Root = HudFactory.Node(name, parent, new UiRect(0f, 0f, Width, Height)) };
            tag.Fader = new Fader(tag.Root);
            HudFactory.Shape("Plate", tag.Root, new UiRect(0f, 0f, Width, Height), (mesh, w, h) =>
            {
                mesh.Box(-6f, -6f, w + 12f, h + 12f, UiTokens.RadiusChip + 6f, UiTokens.Ink);
                mesh.Box(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Cream);
            });
            tag.Emblem = HudFactory.Shape("Emblem", tag.Root, new UiRect(10f, 10f, 40f, 40f),
                (mesh, w, h) => IconSet.Draw(mesh, IconSet.Emblem(tag.Id), 0.5f * w, 0.5f * h, h, UiTokens.Ink));
            tag.Ai = HudFactory.Label(_ui, "Ai", tag.Root, new UiRect(54f, 0f, 48f, Height), UiTokens.Label, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            return tag;
        }

        private void DrawEmote(ShapeMesh mesh, float w, float h)
        {
            mesh.Box(-6f, -6f, w + 12f, h + 12f, 30f, UiTokens.Ink);
            mesh.Box(0f, 0f, w, h, 24f, UiTokens.Cream);
            IconSet.Draw(mesh, IconSet.Emote(_emoteShown), 0.5f * w, 0.5f * h, 48f, UiTokens.Ink);
        }

        private static void DrawPlate(ShapeMesh mesh, float w, float h)
        {
            const float Radius = 26f;
            mesh.Box(-9f, -9f, w + 18f, h + 18f, Radius + 9f, UiTokens.Ink);
            mesh.Box(-3f, -3f, w + 6f, h + 6f, Radius + 3f, UiTokens.Cream);
            mesh.Begin();
            mesh.Arc(Radius, Radius, Radius, Radius, 180f, 270f);
            mesh.Arc(w - Radius, Radius, Radius, Radius, 270f, 360f);
            mesh.To(w, NameRow);
            mesh.To(0f, NameRow);
            mesh.Fill(UiTokens.Indigo);
        }
    }
}
