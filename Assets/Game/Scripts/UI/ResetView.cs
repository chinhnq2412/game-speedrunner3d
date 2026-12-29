using System;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The two questions before the progress is erased; they take the place of the rows of the settings (UI_DESIGN.md section 6.10). The button
    /// that erases changes sides between them, so two quick taps on one place can never erase anything.
    /// </summary>
    internal sealed class ResetView
    {
        /// <summary>No question is asked; the first one; the second one.</summary>
        public const int Closed = 0, First = 1, Second = 2;

        private const float Inner = 36f, TitleTop = 18f, TitleHeight = 90f, WellTop = 126f, WellHeight = 402f;
        private const float ButtonHeight = 144f, Between = 24f, LossRoom = 220f, StaysRoom = 80f;

        private readonly UiContext _ui;
        private readonly RectTransform _root;
        private readonly float _width;
        private readonly Text _title;
        private readonly Text _line;
        private readonly Text _stays;
        private readonly HudFactory.PlateButton[] _buttons;

        /// <summary>Creates both questions, hidden.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The panel.</param>
        /// <param name="place">The place of the rows.</param>
        /// <param name="asked">Goes on to the second question.</param>
        /// <param name="kept">Goes back to the rows.</param>
        /// <param name="erased">Erases the progress.</param>
        public ResetView(UiContext ui, Transform parent, in UiRect place, Action asked, Action kept, Action erased)
        {
            _ui = ui;
            _width = place.W;
            _root = HudFactory.Node("Reset", parent, place);
            _title = HudFactory.Label(ui, "Title", _root, new UiRect(0f, TitleTop, _width, TitleHeight), UiTokens.Title, UiTokens.CoralDeep);
            HudFactory.Shape("Well", _root, new UiRect(0f, WellTop, _width, WellHeight),
                (mesh, w, h) => mesh.Box(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.CreamInset));
            _line = HudFactory.Paragraph(ui, "Line", _root, default, UiTokens.Body, UiTokens.Ink);
            _stays = HudFactory.Paragraph(ui, "Stays", _root, default, UiTokens.Body, UiTokens.Ink);
            float half = 0.5f * (_width - Between);
            var left = new UiRect(0f, place.H - ButtonHeight, half, ButtonHeight);
            var right = new UiRect(half + Between, left.Y, half, ButtonHeight);
            _buttons = new[]
            {
                HudFactory.Button(ui, "FirstErase", _root, left, ButtonLook.Danger, UiIcon.None, asked),
                HudFactory.Button(ui, "FirstKeep", _root, right, ButtonLook.Primary, UiIcon.None, kept),
                HudFactory.Button(ui, "SecondKeep", _root, left, ButtonLook.Primary, UiIcon.None, kept),
                HudFactory.Button(ui, "SecondErase", _root, right, ButtonLook.Danger, UiIcon.None, erased)
            };
            _root.gameObject.SetActive(false);
        }

        /// <summary>The question that is asked: Closed, First or Second.</summary>
        public int Step { get; private set; }

        /// <summary>Asks a question, or none.</summary>
        /// <param name="step">Closed, First or Second.</param>
        public void Show(int step)
        {
            Step = step;
            _root.gameObject.SetActive(step != Closed);
            for (int i = 0; i < _buttons.Length; i++)
            {
                _buttons[i].Root.gameObject.SetActive(i / 2 + 1 == step);
            }

            Write();
        }

        /// <summary>Writes the texts of the question.</summary>
        public void Write()
        {
            if (Step == Closed)
            {
                return;
            }

            bool first = Step == First;
            float width = _width - 2f * Inner;
            _title.text = _ui.Text.Get(first ? TextIds.ResetFirst : TextIds.ResetSecond);
            float line = HudFactory.Wrap(_line, _ui.Text.Get(first ? TextIds.ResetLoss : TextIds.ResetFinal), UiTokens.Body, width, LossRoom);
            float stays = first ? HudFactory.Wrap(_stays, _ui.Text.Get(TextIds.ResetStays), UiTokens.Body, width, StaysRoom) : 0f;
            _stays.gameObject.SetActive(first);

            // What is said stands in the middle of its field, from top to bottom.
            float gap = first ? Between : 0f;
            float top = WellTop + 0.5f * (WellHeight - line - gap - stays);
            HudFactory.Put(_line.rectTransform, new UiRect(Inner, top, width, line));
            HudFactory.Put(_stays.rectTransform, new UiRect(Inner, top + line + gap, width, stays));
            _buttons[0].Translate(TextIds.ResetFirstYes);
            _buttons[1].Translate(TextIds.ResetFirstNo);
            _buttons[2].Translate(TextIds.ResetSecondNo);
            _buttons[3].Translate(TextIds.ResetSecondYes);
        }

        /// <summary>Lets the buttons ignore fingers for a moment.</summary>
        /// <param name="seconds">How long.</param>
        public void Guard(float seconds)
        {
            foreach (HudFactory.PlateButton button in _buttons)
            {
                button.Button.Guard(seconds);
            }
        }
    }
}
