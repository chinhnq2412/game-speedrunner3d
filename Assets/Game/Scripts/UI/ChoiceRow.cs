using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>A setting with two or three values beside each other. The chosen one is raised, amber and has a tick.</summary>
    internal sealed class ChoiceRow : SettingRow
    {
        private const float PartHeight = 108f, LeastPart = 112f, Raised = 6f;
        private const float TickSize = 32f, TickGap = 6f, Side = 16f;

        private readonly Part[] _parts;
        private readonly ShapeGraphic _track;
        private readonly Func<int> _read;

        /// <summary>Creates the row.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The page.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="x">Left edge on the page.</param>
        /// <param name="y">Top edge on the page.</param>
        /// <param name="labelId">Id of the name.</param>
        /// <param name="ids">Ids of the values by their number.</param>
        /// <param name="count">How many of them there are.</param>
        /// <param name="read">Gives the number that is saved.</param>
        /// <param name="write">Saves another number.</param>
        public ChoiceRow(UiContext ui, Transform parent, string name, float x, float y, string labelId, string[] ids, int count, Func<int> read,
            Action<int> write)
            : base(ui, parent, name, x, y, labelId)
        {
            _read = read;
            _track = HudFactory.Shape("Track", Root, default,
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.White, 0f, 0f));
            _parts = new Part[count];
            for (int i = 0; i < count; i++)
            {
                int number = i;
                _parts[i] = Create(i, ids[i], () =>
                {
                    write(number);
                    Write();
                });
            }
        }

        /// <inheritdoc/>
        public override void Write()
        {
            Disable(false);
            float parts = Measure();
            float x = Width - Padding - parts;
            HudFactory.Put(_track.rectTransform, new UiRect(x, 0.5f * (Height - PartHeight), parts, PartHeight));
            _track.Redraw();
            WriteLabel(x - Padding - Gap);
            int chosen = _read();
            for (int i = 0; i < _parts.Length; i++)
            {
                Place(_parts[i], x, i == chosen);
                x += _parts[i].Width;
            }
        }

        /// <inheritdoc/>
        public override void Guard(float seconds)
        {
            foreach (Part part in _parts)
            {
                part.Button.Guard(seconds);
            }
        }

        private Part Create(int index, string id, Action clicked)
        {
            RectTransform root = HudFactory.Node("Choice" + NumberText.Whole(index, false), Root, default);
            root.gameObject.AddComponent<KitHitArea>();
            var part = new Part { Root = root, Id = id, Button = root.gameObject.AddComponent<UiButton>(), Face = HudFactory.Node("Face", root, default) };
            part.Plate = HudFactory.Shape("Plate", part.Face, default, (mesh, w, h) =>
            {
                if (part.Chosen)
                {
                    mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Amber, part.Button.Pressed ? 2f : UiTokens.Drop, 0f);
                }
            });
            part.Tick = HudFactory.Icon("Tick", part.Face, new UiRect(0f, 0f, TickSize, TickSize), UiIcon.Tick, UiTokens.Ink).rectTransform;
            part.Text = HudFactory.Label(Ui, "Text", part.Face, default, UiTokens.Label, UiTokens.LockInk);
            part.Button.Configure(Ui, part.Face, part.Plate, clicked);
            return part;
        }

        // The values take the largest letters that still leave the name of the row room for its longest word.
        private float Measure()
        {
            int step = Ui.TextStep;
            while (true)
            {
                float all = 0f;
                foreach (Part part in _parts)
                {
                    part.Text.text = Ui.Text.Get(part.Id);
                    part.Text.fontSize = TextSteps.Size(UiTokens.Label, step);
                    part.Letters = part.Text.preferredWidth;
                    part.Width = Mathf.Max(LeastPart, part.Letters + TickSize + TickGap + 2f * Side);
                    all += part.Width;
                }

                if (step <= 0 || HudFactory.WidestWord(Label, LabelText, UiTokens.Body) <= Width - 2f * Padding - Gap - all)
                {
                    return all;
                }

                step--;
            }
        }

        // A value keeps its width whether it is chosen or not, so that nothing moves under the finger.
        private static void Place(Part part, float x, bool chosen)
        {
            part.Chosen = chosen;
            HudFactory.Put(part.Root, new UiRect(x, 0.5f * (Height - TouchHeight), part.Width, TouchHeight));
            HudFactory.Put(part.Face, new UiRect(0f, 0.5f * (TouchHeight - PartHeight) - (chosen ? Raised : 0f), part.Width, PartHeight));
            part.Button.FaceMoved();
            HudFactory.Put(part.Plate.rectTransform, new UiRect(0f, 0f, part.Width, PartHeight));
            float before = chosen ? TickSize + TickGap : 0f;
            float left = 0.5f * (part.Width - part.Letters - before);
            part.Tick.gameObject.SetActive(chosen);
            HudFactory.Put(part.Tick, new UiRect(left, 0.5f * (PartHeight - TickSize), TickSize, TickSize));
            HudFactory.Put(part.Text.rectTransform, new UiRect(left + before, 0f, part.Letters, PartHeight));
            part.Text.color = HudFactory.ColourOf(chosen ? UiTokens.Ink : UiTokens.LockInk);
            part.Plate.Redraw();
        }

        private sealed class Part
        {
            public RectTransform Root;
            public RectTransform Face;
            public UiButton Button;
            public ShapeGraphic Plate;
            public RectTransform Tick;
            public Text Text;
            public string Id;
            public float Letters;
            public float Width;
            public bool Chosen;
        }
    }
}
