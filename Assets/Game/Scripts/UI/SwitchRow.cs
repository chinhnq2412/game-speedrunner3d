using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A setting that is on or off. Beside the switch stands the word for its state, or the row has a second line that says what it does. A
    /// switch that the device cannot use is grey and tells the reason in the place of the word.
    /// </summary>
    internal sealed class SwitchRow : SettingRow
    {
        private const float SwitchWidth = 168f, SwitchHeight = 96f, SwitchLeft = Width - Padding - SwitchWidth;
        private const float Knob = 72f, KnobEdge = 12f, KnobTick = 40f;
        private const float WordRoom = 100f, ReasonRoom = 336f;

        // Middle of the name and of the line below it. Larger letters move them apart by a part of what the name grows.
        private const float NameMiddle = 43f, NoteMiddle = 93f, NameRoom = 66f, NoteRoom = 56f, Spread = 0.25f;
        private const int Dashes = 12;

        private readonly string _noteId;
        private readonly Func<bool> _read;
        private readonly Action<bool> _write;
        private readonly Text _side;
        private readonly UiButton _button;
        private readonly ShapeGraphic _track;
        private readonly ShapeGraphic _knob;
        private bool _on;
        private bool _usable = true;

        /// <summary>Creates the row.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The page.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="x">Left edge on the page.</param>
        /// <param name="y">Top edge on the page.</param>
        /// <param name="labelId">Id of the name.</param>
        /// <param name="noteId">Id of the line below the name, or null for the word beside the switch.</param>
        /// <param name="read">Gives the saved value.</param>
        /// <param name="write">Saves a new value.</param>
        public SwitchRow(UiContext ui, Transform parent, string name, float x, float y, string labelId, string noteId, Func<bool> read,
            Action<bool> write)
            : base(ui, parent, name, x, y, labelId)
        {
            _noteId = noteId;
            _read = read;
            _write = write;
            _side = HudFactory.Paragraph(ui, noteId != null ? "Note" : "State", Root, default, UiTokens.Label, UiTokens.LockInk,
                noteId != null ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            RectTransform root = HudFactory.Node("Toggle", Root, new UiRect(SwitchLeft, 0.5f * (Height - TouchHeight), SwitchWidth, TouchHeight));
            root.gameObject.AddComponent<KitHitArea>();
            _button = root.gameObject.AddComponent<UiButton>();
            RectTransform face = HudFactory.Node("Face", root, new UiRect(0f, 0.5f * (TouchHeight - SwitchHeight), SwitchWidth, SwitchHeight));
            _track = HudFactory.Shape("Track", face, new UiRect(0f, 0f, SwitchWidth, SwitchHeight), DrawTrack);
            _knob = HudFactory.Shape("Knob", face, default, DrawKnob);
            _button.Configure(ui, face, null, Turn);
        }

        /// <summary>Id of the reason why the switch cannot be used, or null.</summary>
        public string Reason { get; set; }

        /// <inheritdoc/>
        public override void Write()
        {
            _usable = Reason == null;
            _on = _usable && _read();
            _button.Interactable = _usable;
            Disable(!_usable);
            if (_noteId != null)
            {
                WriteBoth();
            }
            else
            {
                float room = _usable ? WordRoom : ReasonRoom;
                WriteLabel(SwitchLeft - Padding - 2f * Gap - room);
                HudFactory.Wrap(_side, Ui.Text.Get(Reason ?? (_on ? TextIds.On : TextIds.Off)), UiTokens.Label, room, TextRoom);
                HudFactory.Put(_side.rectTransform, new UiRect(SwitchLeft - Gap - room, 0.5f * (Height - TextRoom), room, TextRoom));
                _side.color = TextColour;
            }

            HudFactory.Put(_knob.rectTransform, new UiRect(_on ? SwitchWidth - KnobEdge - Knob : KnobEdge, KnobEdge, Knob, Knob));
            _track.Redraw();
            _knob.Redraw();
        }

        /// <inheritdoc/>
        public override void Guard(float seconds)
        {
            _button.Guard(seconds);
        }

        private void Turn()
        {
            _write(!_on);
            Write();
        }

        private void WriteBoth()
        {
            const float Room = SwitchLeft - Padding - Gap;
            HudFactory.Fit(Label, LabelText, UiTokens.Body, Room, NameRoom);
            HudFactory.Fit(_side, Ui.Text.Get(_noteId), UiTokens.Label, Room, NoteRoom);
            float apart = Spread * (Label.fontSize - UiTokens.Body);
            HudFactory.Put(Label.rectTransform, new UiRect(Padding, NameMiddle - apart - 0.5f * NameRoom, Room, NameRoom));
            HudFactory.Put(_side.rectTransform, new UiRect(Padding, NoteMiddle + apart - 0.5f * NoteRoom, Room, NoteRoom));
        }

        private void DrawTrack(ShapeMesh mesh, float w, float h)
        {
            uint fill = !_usable ? UiTokens.Lock : _on ? UiTokens.Aqua : UiTokens.White;
            mesh.Plate(0f, 0f, w, h, 0.5f * h, fill, 0f, 0f, UiTokens.Stroke, _usable ? UiTokens.Ink : UiTokens.LockInk);
        }

        private void DrawKnob(ShapeMesh mesh, float w, float h)
        {
            float half = 0.5f * w;
            if (!_usable)
            {
                // A dashed edge shows without colour that nothing moves here, as on the locked Spin Ring.
                for (int i = 0; i < Dashes; i++)
                {
                    float from = 360f * i / Dashes;
                    mesh.ArcBand(half, half, half - 0.5f * UiTokens.Stroke, UiTokens.Stroke, from, from + 210f / Dashes, UiTokens.LockInk);
                }

                return;
            }

            mesh.Disc(half, half, half, UiTokens.Ink);
            mesh.Disc(half, half, half - UiTokens.Stroke, _on ? UiTokens.Cream : UiTokens.Lock);
            if (_on)
            {
                IconSet.Draw(mesh, UiIcon.Tick, half, half, KnobTick, UiTokens.Ink);
            }
        }
    }
}
