using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>A text of the interface. It knows its normal size and follows the setting "Text size".</summary>
    [DisallowMultipleComponent]
    internal sealed class UiText : Text
    {
        private UiContext _ui;
        private int _size;

        /// <summary>The step of the setting "Text size", 0 to 2.</summary>
        public int Step => _ui != null ? _ui.TextStep : 0;

        /// <summary>Connects the text with the settings.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="size">Its normal size.</param>
        public void Configure(UiContext ui, int size)
        {
            _ui = ui;
            _size = size;
            Rescale();
        }

        /// <summary>
        /// Takes the size of the present step. A text whose place has less room is made smaller again when it is written with
        /// <see cref="HudFactory.Fit"/> or <see cref="HudFactory.Wrap"/>.
        /// </summary>
        public void Rescale()
        {
            fontSize = TextSteps.Size(_size, Step);
        }
    }
}
