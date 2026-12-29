using System;
using System.Collections.Generic;
using GameFactory.Core.Unity.UI;
using UnityEngine;
using UnityEngine.UI;

namespace SpeedRunner.UI
{
    /// <summary>
    /// A panel over the game: it slides in within 280 ms, ignores taps for the first 0.4 s and fades out within 120 ms. With Less
    /// motion it only fades.
    /// </summary>
    internal abstract class UiPanel : BasePopup
    {
        private const float SlideDistance = 72f;

        private readonly List<UiButton> _buttons = new List<UiButton>();
        private CanvasGroup _bodyGroup;
        private Vector2 _rest;
        private float _age;
        private float _leaving = -1f;
        private Action _left;

        protected UiContext Ui { get; private set; }

        /// <summary>The panel itself; this object fills the screen.</summary>
        protected RectTransform Body { get; private set; }

        /// <summary>The panel slides in from the side instead of from below.</summary>
        protected virtual bool FromSide => false;

        /// <summary>The panel lies on a cream plate. One that fills the screen has none, and an empty object in its place.</summary>
        protected virtual bool HasPlate => true;

        /// <summary>True from the moment the panel opens until it has faded out.</summary>
        public bool IsOpen { get; private set; }

        /// <summary>True while the panel fades out.</summary>
        public bool IsLeaving => _leaving >= 0f;

        /// <summary>Creates the parts of the panel. Called once, before it is registered.</summary>
        public void Build(UiContext ui)
        {
            Ui = ui;
            Body = HudFactory.Node("Body", transform, default);
            _bodyGroup = Body.gameObject.AddComponent<CanvasGroup>();
            if (HasPlate)
            {
                HudFactory.Shape("Panel", Body, default, (mesh, w, h) =>
                    mesh.Plate(0f, 0f, w, h, UiTokens.RadiusPanel, UiTokens.Cream, UiTokens.PanelDrop, 0f));
            }
            else
            {
                HudFactory.Node("Panel", Body, default);
            }

            Create();
            Translate();
        }

        /// <summary>Writes the texts in the present language and places everything.</summary>
        public abstract void Translate();

        /// <summary>Opens the panel without a navigation service, for previews in the Editor.</summary>
        public void OpenDirectly()
        {
            gameObject.SetActive(true);
            OnShown();
        }

        /// <summary>Ends a panel that was opened with OpenDirectly.</summary>
        public void CloseDirectly()
        {
            OnHidden();
        }

        /// <summary>Fades the panel out.</summary>
        /// <param name="left">Called when it is gone; closes the popup.</param>
        public void Leave(Action left)
        {
            if (!IsOpen || IsLeaving)
            {
                return;
            }

            _leaving = 0f;
            _left = left;
        }

        /// <summary>Hides the panel while another one lies over it, without closing it.</summary>
        public void Cover(bool covered)
        {
            Body.gameObject.SetActive(!covered);
        }

        /// <summary>Creates the parts of the panel.</summary>
        protected abstract void Create();

        /// <summary>Moves the panel and its background to a place.</summary>
        protected void PlaceBody(in UiRect place)
        {
            HudFactory.Put(Body, place);
            var background = (RectTransform)Body.GetChild(0);
            HudFactory.Put(background, new UiRect(0f, 0f, place.W, place.H));
            _rest = Body.anchoredPosition;
            Apply();
        }

        /// <summary>Lets a button ignore the first taps after the panel opened.</summary>
        protected void GuardWithPanel(UiButton button)
        {
            _buttons.Add(button);
        }

        /// <summary>Lets all parts ignore taps for a moment: when the panel opens, or when other parts come under the finger.</summary>
        protected virtual void GuardParts()
        {
            foreach (UiButton button in _buttons)
            {
                button.Guard(UiTokens.GuardSeconds);
            }
        }

        /// <summary>Creates a button of the panel.</summary>
        protected HudFactory.PlateButton Button(string name, in UiRect rect, ButtonLook look, UiIcon icon, Action clicked)
        {
            HudFactory.PlateButton button = HudFactory.Button(Ui, name, Body, rect, look, icon, clicked);
            GuardWithPanel(button.Button);
            return button;
        }

        /// <summary>Creates a row or a well in the darker cream.</summary>
        protected RectTransform Well(string name, in UiRect rect)
        {
            RectTransform well = HudFactory.Node(name, Body, rect);
            HudFactory.Shape("Fill", well, new UiRect(0f, 0f, rect.W, rect.H),
                (mesh, w, h) => mesh.Box(0f, 0f, w, h, UiTokens.RadiusPlate, UiTokens.CreamInset));
            return well;
        }

        /// <summary>Runs each frame while the panel is open.</summary>
        protected virtual void Tick(float age, float dt)
        {
        }

        /// <inheritdoc/>
        protected override void OnShown()
        {
            IsOpen = true;
            _age = 0f;
            _leaving = -1f;
            Body.gameObject.SetActive(true);
            GuardParts();
            Apply();
        }

        /// <inheritdoc/>
        protected override void OnHidden()
        {
            IsOpen = false;
            _leaving = -1f;
        }

        private void Update()
        {
            float dt = UiClock.Dt;
            _age += dt;
            if (IsLeaving)
            {
                _leaving += dt;
                if (_leaving >= UiTokens.FadeSeconds)
                {
                    Action left = _left;
                    _left = null;
                    left?.Invoke();
                    return;
                }
            }

            Apply();
            Tick(_age, dt);
        }

        private void Apply()
        {
            float seconds = Ui.LessMotion ? UiTokens.PanelSecondsCalm : UiTokens.PanelSeconds;
            float t = Mathf.Clamp01(_age / seconds);
            float eased = 1f - (1f - t) * (1f - t) * (1f - t);
            float distance = Ui.LessMotion ? 0f : SlideDistance * (1f - eased);
            Body.anchoredPosition = _rest + (FromSide ? new Vector2(distance, 0f) : new Vector2(0f, -distance));

            // It slides in solid: the strokes of an icon overlap, and a slow fade shows every joint of them as a dot.
            float shown = Ui.LessMotion ? eased : Mathf.Clamp01(_age / UiTokens.TapSeconds);
            _bodyGroup.alpha = IsLeaving ? 1f - Mathf.Clamp01(_leaving / UiTokens.FadeSeconds) : shown;
        }
    }
}
