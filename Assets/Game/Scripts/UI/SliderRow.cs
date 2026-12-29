using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A setting between two ends. The value goes in steps, so that a drag writes a few values and not one for each picture, and the same
    /// value can be found again.
    /// </summary>
    internal sealed class SliderRow : SettingRow
    {
        private const float LabelRoom = 210f, LabelGap = 8f, ValueRoom = 130f;
        private const float TrackHeight = 24f, TrackEdge = 5f;
        private const float Knob = 72f, KnobHeld = 84f, KnobDrop = 5f, Inset = 0.5f * KnobHeld;

        private readonly float _least;
        private readonly float _most;
        private readonly float _step;
        private readonly string _valueId;
        private readonly Func<float> _read;
        private readonly Action<float> _write;
        private readonly Text _value;
        private readonly SliderTouch _touch;
        private readonly RectTransform _place;
        private readonly ShapeGraphic _track;
        private readonly ShapeGraphic _knob;
        private float _shown;
        private float _way;

        /// <summary>Creates the row.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The page.</param>
        /// <param name="name">Name of the object.</param>
        /// <param name="x">Left edge on the page.</param>
        /// <param name="y">Top edge on the page.</param>
        /// <param name="labelId">Id of the name.</param>
        /// <param name="valueId">Id of the text around the number in hundredths, or null for the number alone.</param>
        /// <param name="least">Value at the left end.</param>
        /// <param name="most">Value at the right end.</param>
        /// <param name="step">From one value to the next.</param>
        /// <param name="read">Gives the saved value.</param>
        /// <param name="write">Saves another value.</param>
        public SliderRow(UiContext ui, Transform parent, string name, float x, float y, string labelId, string valueId, float least, float most,
            float step, Func<float> read, Action<float> write)
            : base(ui, parent, name, x, y, labelId)
        {
            _valueId = valueId;
            _least = least;
            _most = most;
            _step = step;
            _read = read;
            _write = write;
            _place = HudFactory.Node("Slider", Root, default);
            _place.gameObject.AddComponent<KitHitArea>();
            _touch = _place.gameObject.AddComponent<SliderTouch>();
            _track = HudFactory.Shape("Track", _place, default, DrawTrack);
            _knob = HudFactory.Shape("Knob", _place, default, DrawKnob);
            _value = HudFactory.Label(ui, "Value", Root, default, UiTokens.Label, UiTokens.Ink, TextAnchor.MiddleRight);
            _touch.Configure(Inset, Move, () => _knob.Redraw());
        }

        /// <inheritdoc/>
        public override void Write()
        {
            Disable(false);
            WriteLabel(LabelRoom);

            // The widest value decides where the slider ends, so that it does not move under the finger.
            float room = HudFactory.Fit(_value, TextOf(_most), UiTokens.Label, ValueRoom);
            HudFactory.Put(_value.rectTransform, new UiRect(Width - Padding - room, 0f, room, Height));
            float left = Padding + LabelRoom + LabelGap;
            _way = Width - Padding - room - Gap - left;
            HudFactory.Put(_place, new UiRect(left, 0.5f * (Height - TouchHeight), _way, TouchHeight));
            HudFactory.Put(_track.rectTransform, new UiRect(Inset - 0.5f * Knob, 0.5f * (TouchHeight - TrackHeight), _way - 2f * Inset + Knob, TrackHeight));
            Show(_read());
        }

        /// <inheritdoc/>
        public override void Guard(float seconds)
        {
            _touch.Guard(seconds);
        }

        private void Move(float share)
        {
            float value = Mathf.Clamp(_step * Mathf.Round(Mathf.Lerp(_least, _most, share) / _step), _least, _most);
            if (Mathf.Abs(value - _shown) > 0.5f * _step)
            {
                Show(value);
                _write(value);
            }
        }

        private void Show(float value)
        {
            _shown = value;
            _value.text = TextOf(value);
            HudFactory.Put(_knob.rectTransform, UiRect.Around(KnobX, 0.5f * TouchHeight, KnobHeld, KnobHeld));
            _track.Redraw();
            _knob.Redraw();
        }

        private float KnobX => Inset + Mathf.InverseLerp(_least, _most, _shown) * (_way - 2f * Inset);

        private string TextOf(float value)
        {
            string number = NumberText.Whole(Mathf.RoundToInt(100f * value), Ui.Vietnamese);
            return _valueId != null ? Ui.Text.Format(_valueId, number) : number;
        }

        // The amber part ends below the knob, so its end is never seen.
        private void DrawTrack(ShapeMesh mesh, float w, float h)
        {
            mesh.Box(0f, 0f, w, h, 0.5f * h, UiTokens.Ink);
            mesh.Box(TrackEdge, TrackEdge, w - 2f * TrackEdge, h - 2f * TrackEdge, 0.5f * h - TrackEdge, UiTokens.White);
            float filled = KnobX - (Inset - 0.5f * Knob) - TrackEdge;
            mesh.Box(TrackEdge, TrackEdge, filled, h - 2f * TrackEdge, 0.5f * h - TrackEdge, UiTokens.Amber);
        }

        private void DrawKnob(ShapeMesh mesh, float w, float h)
        {
            float middle = 0.5f * w;
            float radius = 0.5f * (_touch.Held ? KnobHeld : Knob);
            mesh.Disc(middle, middle + KnobDrop, radius, UiTokens.Ink);
            mesh.Disc(middle, middle, radius, UiTokens.Ink);
            mesh.Disc(middle, middle, radius - UiTokens.Stroke, UiTokens.Cream);
        }
    }
}
