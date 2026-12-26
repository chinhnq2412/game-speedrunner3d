using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// What a step shows on the canvas: "+n" beside the hip, which rises 90 px in 450 ms, and one spark that flies to the rim of
    /// the Speedo (UI_DESIGN.md section 7).
    /// </summary>
    internal sealed class StepFeedback
    {
        private const int Pool = 4;
        private const float Delay = 0.04f;
        private const float Life = 0.45f;
        private const float Rise = 90f;
        private const float FadeFrom = 0.7f;
        private const float SparkSize = 34f;
        private const float ArcHeight = 120f;

        private sealed class Slot
        {
            public RectTransform Number;
            public CanvasGroup NumberGroup;
            public Text Text;
            public RectTransform Spark;
            public Vector2 From;
            public float Age = -1f;
            public double Value = -1.0;
            public bool Vietnamese;
        }

        private readonly UiContext _ui;
        private readonly CanvasGroup _all;
        private readonly Slot[] _slots = new Slot[Pool];
        private int _next;

        public StepFeedback(UiContext ui, Transform layer)
        {
            _ui = ui;
            RectTransform parent = HudFactory.Layer("Steps", layer);
            _all = parent.gameObject.AddComponent<CanvasGroup>();
            _all.blocksRaycasts = false;
            for (int i = 0; i < Pool; i++)
            {
                var slot = new Slot { Number = HudFactory.Node("Plus" + i, parent, new UiRect(0f, 0f, 240f, 68f)) };
                slot.NumberGroup = slot.Number.gameObject.AddComponent<CanvasGroup>();
                slot.NumberGroup.blocksRaycasts = false;
                slot.Text = HudFactory.Label(ui, "Text", slot.Number, new UiRect(0f, 0f, 240f, 68f), UiTokens.Button, UiTokens.Amber);
                slot.Text.gameObject.AddComponent<InkOutline>().Configure(UiTokens.Stroke);
                slot.Spark = HudFactory.Icon("Spark" + i, parent, new UiRect(0f, 0f, SparkSize, SparkSize), UiIcon.Spark, UiTokens.Ink)
                    .rectTransform;
                slot.Number.gameObject.SetActive(false);
                slot.Spark.gameObject.SetActive(false);
                _slots[i] = slot;
            }
        }

        /// <summary>Starts the feedback of one step.</summary>
        /// <param name="sparks">Sparks of the step.</param>
        /// <param name="hip">The runner's hip on the canvas, from the top left.</param>
        public void Step(double sparks, Vector2 hip)
        {
            Slot slot = _slots[_next];
            _next = (_next + 1) % Pool;
            slot.From = hip;
            slot.Age = 0f;
            if (sparks != slot.Value || _ui.Vietnamese != slot.Vietnamese)
            {
                slot.Value = sparks;
                slot.Vietnamese = _ui.Vietnamese;
                slot.Text.text = NumberText.Plus(sparks, _ui.Vietnamese);
            }
        }

        /// <summary>Moves the numbers and the sparks.</summary>
        /// <param name="rim">Where the sparks fly to.</param>
        /// <param name="shown">How much of the HUD shows, 0 to 1: at a knock-out and under a result the steps go with it.</param>
        /// <param name="dt">Seconds since the last frame.</param>
        public void Tick(Vector2 rim, float shown, float dt)
        {
            _all.alpha = shown;
            foreach (Slot slot in _slots)
            {
                if (slot.Age < 0f)
                {
                    continue;
                }

                slot.Age += dt;
                float t = (slot.Age - Delay) / Life;
                bool alive = t < 1f;
                bool visible = alive && t >= 0f;
                slot.Number.gameObject.SetActive(visible);
                slot.Spark.gameObject.SetActive(visible && !_ui.LessMotion);
                if (!alive)
                {
                    slot.Age = -1f;
                    continue;
                }

                if (!visible)
                {
                    continue;
                }

                float eased = 1f - (1f - t) * (1f - t);
                float rise = _ui.LessMotion ? 0f : Rise * eased;
                HudFactory.Put(slot.Number, new UiRect(slot.From.x + 120f, slot.From.y - 34f - rise, 240f, 68f));
                slot.NumberGroup.alpha = t < FadeFrom ? 1f : 1f - (t - FadeFrom) / (1f - FadeFrom);
                Vector2 point = Vector2.Lerp(slot.From, rim, t);
                point.y -= ArcHeight * 4f * t * (1f - t);
                HudFactory.Put(slot.Spark, UiRect.Around(point.x, point.y, SparkSize, SparkSize));
            }
        }
    }
}
