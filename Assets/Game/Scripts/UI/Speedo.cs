using GameFactory.GameKit.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>The half dial at the top left: sparks on the rim, speed on the scale, the level and the km/h.</summary>
    internal sealed class Speedo
    {
        private const float CentreX = 252f;
        private const float CentreY = 252f;
        private const float RimRadius = 216f;
        private const float RimWidth = 36f;
        private const float ScaleRadius = 177f;
        private const float TopKmH = 90f;
        private const float LabelGap = 12f;

        private readonly UiContext _ui;
        private readonly SparkMeter _meter = new SparkMeter();
        private readonly RectTransform _root;
        private readonly RectTransform _pointer;
        private readonly RectTransform _number;
        private readonly ShapeGraphic _rim;
        private readonly Text _levelLabel;
        private readonly Text _level;
        private readonly Text _speed;
        private readonly Text _unit;
        private readonly KitPop _pop;
        private float _drawnFraction = -1f;
        private bool _drawnWhite;
        private int _drawnLevel = -1;
        private int _drawnKmH = -1;
        private int _pops;
        private float _angle = -1f;

        public Speedo(UiContext ui, Transform parent, System.Action tapped)
        {
            _ui = ui;
            UiRect rect = ui.Layout.Speedo;
            _root = HudFactory.Node("Speedo", parent, rect);
            var full = new UiRect(0f, 0f, rect.W, rect.H);
            _root.gameObject.AddComponent<KitHitArea>();
            _root.gameObject.AddComponent<TapArea>().Configure(tapped);
            HudFactory.Shape("Body", _root, full, DrawBody);
            _rim = HudFactory.Shape("Rim", _root, full, DrawRim);
            HudFactory.Shape("Scale", _root, full, DrawScale);

            // The pointer turns around the middle of the dial: its object is a square around that point.
            _pointer = HudFactory.Node("Pointer", _root, UiRect.Around(CentreX, CentreY, 400f, 400f));
            HudFactory.Shape("Wedge", _pointer, new UiRect(0f, 0f, 400f, 400f), DrawPointer);
            _levelLabel = HudFactory.Label(ui, "LevelLabel", _root, new UiRect(102f, 120f, 300f, 48f), UiTokens.Label, UiTokens.Cream,
                TextAnchor.MiddleCenter);
            _number = HudFactory.Node("Level", _root, new UiRect(98f, 148f, 300f, 110f));
            _level = HudFactory.Label(ui, "Number", _number, new UiRect(0f, 0f, 300f, 110f), UiTokens.Level, UiTokens.Cream,
                TextAnchor.MiddleCenter);
            _pop = _number.gameObject.AddComponent<KitPop>();
            _pop.Configure(0.6f, UiTokens.PopSeconds);
            _pop.enabled = false;
            HudFactory.Shape("SpeedPlate", _root, new UiRect(102f, 246f, 300f, 84f),
                (mesh, w, h) => mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.Cream, 0f));
            _speed = HudFactory.Label(ui, "Speed", _root, default, UiTokens.Value, UiTokens.Ink);
            _unit = HudFactory.Label(ui, "Unit", _root, default, UiTokens.Label, UiTokens.Ink);
        }

        /// <summary>Middle of the rim on the canvas: sparks fly there.</summary>
        public Vector2 RimPoint
        {
            get
            {
                float angle = Mathf.PI * (1f - _meter.Fraction);
                UiRect rect = _ui.Layout.Speedo;
                return new Vector2(rect.X + CentreX + RimRadius * Mathf.Cos(angle), rect.Y + CentreY - RimRadius * Mathf.Sin(angle));
            }
        }

        public void Place()
        {
            HudFactory.Put(_root, _ui.Layout.Speedo);
        }

        public void Translate()
        {
            HudFactory.Fit(_levelLabel, _ui.Text.Get(TextIds.Level), UiTokens.Label, 220f);

            // A larger word grows upwards, away from the number below it.
            HudFactory.Put(_levelLabel.rectTransform, new UiRect(102f, 120f - 0.4f * (_levelLabel.fontSize - UiTokens.Label), 300f, 48f));
            _unit.text = _ui.Text.Get(TextIds.Speed);
            _drawnKmH = -1;
        }

        public void Show(int level, int kmH, double sparks, double needed, float dt)
        {
            float fraction = needed > 0.0 ? (float)(sparks / needed) : 1f;
            _meter.Set(level, kmH, fraction, _ui.LessMotion);
            _meter.Tick(dt);
            if (_meter.Fraction != _drawnFraction || _meter.White != _drawnWhite)
            {
                _drawnFraction = _meter.Fraction;
                _drawnWhite = _meter.White;
                _rim.Redraw();
            }

            if (_meter.Level != _drawnLevel)
            {
                _drawnLevel = _meter.Level;
                _level.text = NumberText.Whole(_drawnLevel, _ui.Vietnamese);
            }

            if (_meter.Pops != _pops)
            {
                _pops = _meter.Pops;
                if (!_ui.LessMotion)
                {
                    _pop.enabled = false;
                    _pop.enabled = true;
                }
            }

            if (_meter.KmH != _drawnKmH)
            {
                _drawnKmH = _meter.KmH;
                WriteSpeed();
            }

            TurnPointer(dt);
        }

        private void TurnPointer(float dt)
        {
            float target = 180f * Mathf.Clamp01(_meter.TargetKmH / TopKmH);
            float next = _angle < 0f ? target : Mathf.MoveTowards(_angle, target, 180f * dt);
            if (next != _angle)
            {
                _angle = next;
                _pointer.localRotation = Quaternion.Euler(0f, 0f, -_angle);
            }
        }

        private void WriteSpeed()
        {
            _speed.text = NumberText.Whole(_drawnKmH, _ui.Vietnamese);
            float number = _speed.preferredWidth;
            float unit = _unit.preferredWidth;
            float x = CentreX - 0.5f * (number + LabelGap + unit);
            HudFactory.Put(_speed.rectTransform, new UiRect(x, 246f, number, 84f));
            HudFactory.Put(_unit.rectTransform, new UiRect(x + number + LabelGap, 252f, unit, 84f));
        }

        private void DrawBody(ShapeMesh mesh, float w, float h)
        {
            mesh.Begin();
            mesh.Arc(CentreX, CentreY, 249f, 249f, 180f, 360f);
            mesh.To(CentreX + 249f, CentreY + 3f);
            mesh.To(CentreX - 249f, CentreY + 3f);
            mesh.Fill(UiTokens.Ink);
            mesh.Begin();
            mesh.Arc(CentreX, CentreY, 243f, 243f, 180f, 360f);
            mesh.To(CentreX + 243f, CentreY - 3f);
            mesh.To(CentreX - 243f, CentreY - 3f);
            mesh.Fill(UiTokens.Indigo);
            mesh.ArcBand(CentreX, CentreY, RimRadius, RimWidth, 180f, 360f, UiTokens.Ink);
        }

        private void DrawRim(ShapeMesh mesh, float w, float h)
        {
            if (_drawnFraction > 0.001f)
            {
                mesh.ArcBand(CentreX, CentreY, RimRadius, RimWidth - 1f, 180f, 180f + 180f * _drawnFraction,
                    _drawnWhite ? UiTokens.White : UiTokens.Amber);
            }
        }

        private static void DrawScale(ShapeMesh mesh, float w, float h)
        {
            for (int i = 1; i < 10; i++)
            {
                Spoke(mesh, 180f + 18f * i, 199f, 233f, 5f, UiTokens.Ink);
            }

            mesh.ArcBand(CentreX, CentreY, ScaleRadius, 6f, 180f, 360f, UiTokens.WithAlpha(UiTokens.Cream, 0.5f));
            for (int i = 0; i < 10; i++)
            {
                Spoke(mesh, 180f + 20f * i, 166f, 188f, 5f, UiTokens.Cream);
            }
        }

        private static void Spoke(ShapeMesh mesh, float degrees, float from, float to, float width, uint colour)
        {
            float c = Mathf.Cos(degrees * Mathf.Deg2Rad);
            float s = Mathf.Sin(degrees * Mathf.Deg2Rad);
            mesh.Begin();
            mesh.To(CentreX + c * from, CentreY + s * from);
            mesh.To(CentreX + c * to, CentreY + s * to);
            mesh.Stroke(width, colour);
        }

        private static void DrawPointer(ShapeMesh mesh, float w, float h)
        {
            // Points to the left at 0 km/h; the tip is 192 from the middle.
            mesh.Begin();
            mesh.To(200f - 192f, 200f);
            mesh.To(200f - 150f, 185f);
            mesh.To(200f - 150f, 215f);
            mesh.Fill(UiTokens.White);
            mesh.Stroke(4f, UiTokens.Ink, true);
        }
    }
}
