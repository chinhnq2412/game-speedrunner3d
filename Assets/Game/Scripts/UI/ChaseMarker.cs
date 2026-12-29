using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The coral plate below Tavi's feet that tells of a danger behind him, where the picture does not reach (zones-4-9/README.md section 6):
    /// what comes, and how many metres it is away. It takes the place of the edge arrow and beats faster when the danger is close.
    /// </summary>
    internal sealed class ChaseMarker
    {
        private const float IconSize = 56f, IconLeft = 22f, TextLeft = 84f, TextRight = 16f;
        private const float LargeScale = 1.06f;

        // By the number of the danger in HudModel.Behind, 1 first.
        private static readonly UiIcon[] Dangers = { UiIcon.DangerFade, UiIcon.Klonk };

        private readonly UiContext _ui;
        private readonly ChaseHold _hold = new ChaseHold();
        private readonly RectTransform _root;
        private readonly ShapeGraphic _icon;
        private readonly Text _text;
        private int _drawn = 1;
        private int _metres = -1;

        /// <summary>Creates the marker, hidden.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">Its parent, the layer of what moves in every picture: a beat there draws no other part of the HUD anew.</param>
        public ChaseMarker(UiContext ui, Transform parent)
        {
            _ui = ui;
            UiRect rect = ui.Layout.Chase;
            _root = HudFactory.Node("ChaseMarker", parent, rect);
            HudFactory.Shape("Plate", _root, new UiRect(0f, 0f, rect.W, rect.H),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Coral));
            _icon = HudFactory.Shape("Icon", _root, new UiRect(IconLeft, 0.5f * (rect.H - IconSize), IconSize, IconSize),
                (mesh, w, h) => IconSet.Draw(mesh, Dangers[Mathf.Clamp(_drawn - 1, 0, Dangers.Length - 1)], 0.5f * w, 0.5f * h, h, UiTokens.Ink));
            _text = HudFactory.Label(ui, "Text", _root, new UiRect(TextLeft, 0f, rect.W - TextLeft - TextRight, rect.H), UiTokens.Value, UiTokens.Ink,
                TextAnchor.MiddleCenter);
            _root.gameObject.SetActive(false);
        }

        /// <summary>True while the marker is on the screen.</summary>
        public bool Visible => _root.gameObject.activeSelf;

        /// <summary>The place of the marker at its largest, for the labels that must not touch it.</summary>
        public UiRect Box
        {
            get
            {
                UiRect rect = _ui.Layout.Chase;
                return UiRect.Around(rect.CentreX, rect.CentreY, LargeScale * rect.W, LargeScale * rect.H);
            }
        }

        /// <summary>Moves the marker to its place.</summary>
        public void Place()
        {
            HudFactory.Put(_root, _ui.Layout.Chase);
        }

        /// <summary>Writes the metres again.</summary>
        public void Translate()
        {
            _metres = -1;
        }

        /// <summary>Shows the danger behind Tavi.</summary>
        /// <param name="kind">0 none, 1 a road that falls away, 2 Klonk.</param>
        /// <param name="metres">Metres from Tavi back to it.</param>
        /// <param name="allowed">Whether the HUD is there and Tavi is on his feet.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Show(int kind, float metres, bool allowed, float dt)
        {
            _hold.Tick(kind, metres, allowed, dt);
            bool shown = _hold.Kind != 0;
            if (Visible != shown)
            {
                _root.gameObject.SetActive(shown);
            }

            if (!shown)
            {
                return;
            }

            if (_hold.Kind != _drawn)
            {
                _drawn = _hold.Kind;
                _icon.Redraw();
            }

            if (_hold.Metres != _metres)
            {
                _metres = _hold.Metres;
                HudFactory.Fit(_text, _ui.Text.Format(TextIds.Metres, NumberText.Whole(_metres, _ui.Vietnamese)), UiTokens.Value,
                    _text.rectTransform.sizeDelta.x);
            }

            _root.localScale = Vector3.one * (_ui.LessMotion ? 1f : Mathf.Lerp(1f, LargeScale, _hold.Swell));
        }
    }
}
