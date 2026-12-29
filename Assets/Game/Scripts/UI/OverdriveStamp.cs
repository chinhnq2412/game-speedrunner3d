using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// What lies over the hall while an Overdrive changes it: a layer that takes every tap, so that none of them steers or pauses, and the
    /// new factor in the middle, which stamps in at 1.6 s (UI_DESIGN.md section 7).
    /// </summary>
    internal sealed class OverdriveStamp
    {
        private const float Middle = 470f, Width = 900f, High = 180f, Outline = 8f;

        // It comes down on the picture, so it starts large. The multiplier chip pops with its own, smaller motion.
        private const float StartScale = 1.6f;

        private readonly UiContext _ui;
        private readonly GameObject _layer;
        private readonly RectTransform _root;
        private readonly Text _text;
        private readonly KitPop _pop;

        /// <summary>Creates the layer, switched off.</summary>
        /// <param name="ui">The shared context.</param>
        /// <param name="parent">The layer of the panels.</param>
        /// <param name="tapped">What a tap anywhere does.</param>
        public OverdriveStamp(UiContext ui, Transform parent, Action tapped)
        {
            _ui = ui;
            RectTransform layer = HudFactory.Layer("OverdriveChange", parent);
            layer.gameObject.AddComponent<KitHitArea>();
            layer.gameObject.AddComponent<TapArea>().Configure(tapped);
            _layer = layer.gameObject;
            _root = HudFactory.Node("Stamp", layer, new UiRect(0f, 0f, Width, High));
            _text = HudFactory.Label(ui, "Factor", _root, new UiRect(0f, 0f, Width, High), UiTokens.Display, UiTokens.Amber, TextAnchor.MiddleCenter);
            _text.gameObject.AddComponent<InkOutline>().Configure(Outline);
            _pop = _root.gameObject.AddComponent<KitPop>();
            _root.gameObject.SetActive(false);
            _layer.SetActive(false);
        }

        /// <summary>Follows the change.</summary>
        /// <param name="change">The change.</param>
        /// <param name="factor">Spark factor of the new tier.</param>
        public void Show(OverdriveChange change, float factor)
        {
            if (_layer.activeSelf != change.Running)
            {
                _layer.SetActive(change.Running);
            }

            if (_root.gameObject.activeSelf == change.Stamped)
            {
                return;
            }

            if (change.Stamped)
            {
                HudFactory.Put(_root, UiRect.Around(0.5f * _ui.Layout.Width, Middle, Width, High));
                _text.text = _ui.Text.Format(TextIds.Multiplier, NumberText.Decimal(factor, 2, _ui.Vietnamese));
                _pop.Configure(_ui.LessMotion ? 1f : StartScale, _ui.LessMotion ? 0f : UiTokens.PopSeconds);
            }

            _root.gameObject.SetActive(change.Stamped);
        }
    }
}
