using System;
using SpeedRunner.Contracts;
using UnityEngine;

namespace SpeedRunner.UI
{
    /// <summary>What all parts of the interface share: texts, font, layout and the settings that change how things move.</summary>
    internal sealed class UiContext
    {
        /// <summary>Creates the context.</summary>
        /// <param name="text">The texts.</param>
        /// <param name="font">The font of all texts.</param>
        /// <param name="layout">The places for the present screen.</param>
        public UiContext(ITextTable text, Font font, HudLayout layout)
        {
            Text = text;
            Font = font;
            Layout = layout;
        }

        /// <summary>Raised by every button.</summary>
        public event Action<UiCommand, int> Command;

        /// <summary>Raised when a finger has pressed a button, before the button does its work.</summary>
        public event Action Tapped;

        public ITextTable Text { get; }

        public Font Font { get; }

        public HudLayout Layout { get; set; }

        /// <summary>Setting "Less motion".</summary>
        public bool LessMotion { get; set; }

        /// <summary>Setting "Calm camera".</summary>
        public bool CalmCamera { get; set; }

        /// <summary>
        /// Whether plates and chips hang over the co-players at all. False since 2026-12-24: the owner took them away, and
        /// the word "AI" in the result panel and the settings as well.
        /// </summary>
        public bool CrewTags { get; set; }

        /// <summary>Setting "Name tags": without them chips take the place of plates.</summary>
        public bool NameTags { get; set; } = true;

        /// <summary>Crew size, 0 to 2.</summary>
        public int Crew { get; set; } = 2;

        /// <summary>Setting "Text size", 0 to 2. A change needs all texts rescaled and written again; GameUi does it.</summary>
        public int TextStep { get; set; }

        public bool Vietnamese => Text.Language == TextTable.Languages[1];

        public void Raise(UiCommand command, int number = 0)
        {
            Command?.Invoke(command, number);
        }

        public void Tap()
        {
            Tapped?.Invoke();
        }

        /// <summary>Writes an amount: exact below 10,000, then 12.5K.</summary>
        public string Amount(double value)
        {
            return NumberText.Compact(value, Vietnamese);
        }
    }
}
