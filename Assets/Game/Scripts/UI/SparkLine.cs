using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// The line under the Speedo: the spark count for 3 s after a tap on the Speedo and while the Spin Ring is on, and in the
    /// hall the multiplier while it is above 1.
    /// </summary>
    internal sealed class SparkLine
    {
        private const float Shown = 3f;
        private const float LeastMultiplier = 1.004f;

        private readonly UiContext _ui;
        private readonly RectTransform _count;
        private readonly RectTransform _countIcon;
        private readonly Text _countText;
        private readonly RectTransform _factor;
        private readonly RectTransform _factorIcon;
        private readonly Text _factorText;
        private readonly KitPop _pop;
        private double _sparks = -1.0;
        private double _needed = -1.0;
        private float _multiplier = -1f;
        private float _left;

        public SparkLine(UiContext ui, Transform parent)
        {
            _ui = ui;
            _count = Chip("SparkCount", parent, ui.Layout.SparkCount, out _countIcon, out _countText);
            _factor = Chip("Multiplier", parent, ui.Layout.Multiplier, out _factorIcon, out _factorText);
            _pop = _factor.gameObject.AddComponent<KitPop>();
            _pop.Configure(0.7f, UiTokens.PopSeconds);
            _pop.enabled = false;
            _count.gameObject.SetActive(false);
            _factor.gameObject.SetActive(false);
        }

        public bool CountVisible => _count.gameObject.activeSelf;

        public bool FactorVisible => _factor.gameObject.activeSelf;

        public void Place()
        {
            HudFactory.Put(_count, _ui.Layout.SparkCount);
            HudFactory.Put(_factor, _ui.Layout.Multiplier);
        }

        public void Translate()
        {
            _sparks = -1.0;
            _multiplier = -1f;
        }

        /// <summary>Shows the count for a while.</summary>
        public void Open()
        {
            _left = Shown;
        }

        public void Show(double sparks, double needed, float multiplier, bool ringOn, bool inHall, float dt)
        {
            _left -= dt;
            SetActive(_count, ringOn || _left > 0f);
            SetActive(_factor, inHall && multiplier > LeastMultiplier);
            if (CountVisible)
            {
                double whole = System.Math.Floor(sparks);
                if (whole != _sparks || needed != _needed)
                {
                    _sparks = whole;
                    _needed = needed;
                    HudFactory.CentreRow(_countIcon, 36f, 36f, 8f, _countText,
                        _ui.Text.Format(TextIds.SparkCount, _ui.Amount(whole), _ui.Amount(needed)), UiTokens.Label,
                        new UiRect(12f, 0f, 288f, 60f));
                }
            }

            if (_factor.gameObject.activeSelf && multiplier != _multiplier)
            {
                // A new pair or trail shows at once in what it gives.
                if (_multiplier > 0f && !_ui.LessMotion)
                {
                    _pop.enabled = false;
                    _pop.enabled = true;
                }

                _multiplier = multiplier;
                HudFactory.CentreRow(_factorIcon, 36f, 36f, 8f, _factorText,
                    _ui.Text.Format(TextIds.Multiplier, NumberText.Decimal(multiplier, 2, _ui.Vietnamese)), UiTokens.Label,
                    new UiRect(12f, 0f, 156f, 60f));
            }
        }

        private static void SetActive(RectTransform item, bool active)
        {
            if (item.gameObject.activeSelf != active)
            {
                item.gameObject.SetActive(active);
            }
        }

        private RectTransform Chip(string name, Transform parent, in UiRect rect, out RectTransform icon, out Text text)
        {
            RectTransform chip = HudFactory.Node(name, parent, rect);
            HudFactory.Shape("Plate", chip, new UiRect(0f, 0f, rect.W, rect.H),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusChip, UiTokens.Indigo, 0f, 0f));
            icon = HudFactory.Icon("Spark", chip, new UiRect(12f, 12f, 36f, 36f), UiIcon.Spark, UiTokens.Ink).rectTransform;
            text = HudFactory.Label(_ui, "Text", chip, default, UiTokens.Label, UiTokens.Cream);
            return chip;
        }
    }
}
