using System;
using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The Medals at the top right of the hall and of the menu screens. A gain counts up and pops.</summary>
    internal sealed class MedalCounter
    {
        private readonly UiContext _ui;
        private readonly Func<HudLayout, UiRect> _place;
        private readonly RectTransform _root;
        private readonly RectTransform _icon;
        private readonly Text _text;
        private readonly KitPop _pop;
        private int _shown = -1;
        private int _from;
        private int _target = -1;
        private float _age = UiTokens.CountSeconds;

        public MedalCounter(UiContext ui, Transform parent, Func<HudLayout, UiRect> place)
        {
            _ui = ui;
            _place = place;
            UiRect rect = place(ui.Layout);
            _root = HudFactory.Node("Medals", parent, rect);
            HudFactory.Shape("Plate", _root, new UiRect(0f, 0f, rect.W, rect.H),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Indigo));
            _icon = HudFactory.Icon("Medal", _root, new UiRect(0f, 0f, 84f, 67f), UiIcon.Medal, UiTokens.Ink).rectTransform;
            _text = HudFactory.Label(ui, "Number", _root, default, UiTokens.Value, UiTokens.Cream);
            _pop = _root.gameObject.AddComponent<KitPop>();
            _pop.Configure(0.85f, UiTokens.PopSeconds);
            _pop.enabled = false;
        }

        public void Place()
        {
            HudFactory.Put(_root, _place(_ui.Layout));
        }

        public void Translate()
        {
            _shown = -1;
        }

        public void SetVisible(bool visible)
        {
            _root.gameObject.SetActive(visible);
        }

        public void Show(int medals, float dt)
        {
            if (medals != _target)
            {
                bool gain = _target >= 0 && medals > _target && !_ui.LessMotion;
                _from = gain ? _target : medals;
                _target = medals;
                _age = gain ? 0f : UiTokens.CountSeconds;
                if (gain)
                {
                    _pop.enabled = false;
                    _pop.enabled = true;
                }
            }

            _age += dt;
            float t = Mathf.Clamp01(_age / UiTokens.CountSeconds);
            int value = _from + Mathf.RoundToInt((_target - _from) * (1f - (1f - t) * (1f - t)));
            if (value != _shown)
            {
                _shown = value;
                HudFactory.CentreRow(_icon, 84f, 67f, 8f, _text, _ui.Amount(value), UiTokens.Value, new UiRect(26f, 0f, 228f, 96f));
            }
        }
    }
}
