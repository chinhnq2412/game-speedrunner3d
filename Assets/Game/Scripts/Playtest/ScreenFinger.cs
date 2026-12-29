using System.Collections.Generic;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedRunner.Playtest
{
    /// <summary>
    /// Presses the buttons of the interface as a finger does, through the event system. A button that is hidden, locked or not live
    /// yet does nothing, exactly as for a player.
    /// </summary>
    public static class ScreenFinger
    {
        /// <summary>Paths of the parts of the HUD that answer a finger, below the root of the interface.</summary>
        public const string SpinRing = "Screen/Hud/Controls/SpinRing", Speedo = "Screen/Hud/Speedo", Get = "Screen/Hud/GearPanel/Get";

        /// <summary>Paths of the buttons of the title screen.</summary>
        public const string Run = "Screen/Home/Front/Run", HomeMap = "Screen/Home/Front/Map", HomeSneakers = "Screen/Home/Front/Sneakers",
            HomeTrails = "Screen/Home/Front/Trails", HomeSettings = "Screen/Home/Front/Settings";

        /// <summary>Paths of the menu buttons in the hall; Place stands there instead of them while Tavi is at one of the four places.</summary>
        public const string HallMap = "Screen/Hud/HallMenu/Map", HallSneakers = "Screen/Hud/HallMenu/Sneakers", HallTrails = "Screen/Hud/HallMenu/Trails",
            HallOverdrive = "Screen/Hud/HallMenu/Overdrive", HallPlace = "Screen/Hud/HallMenu/Place";

        /// <summary>Paths of the three menu screens, to be followed by one of the names below.</summary>
        public const string Map = "Screen/Map/Front/", Sneakers = "Screen/Sneakers/Front/", Trails = "Screen/Trails/Front/";

        /// <summary>
        /// Names of the buttons of a menu screen: Back; the start button and the start of the name of a pin on the map (number of the zone,
        /// from 1); the button and the start of the name of a card in a shop (number of the item, from 0).
        /// </summary>
        public const string Back = "Back", Start = "Zone/Start", Pin = "Pin", Act = "Act", Card = "Cards/List/Card";

        /// <summary>Paths of the buttons of a result.</summary>
        public const string TryAgain = "Popups/Result/Body/TryAgain", RunAgain = "Popups/Result/Body/RunAgain", ToHall = "Popups/Result/Body/ToHall";

        /// <summary>Paths of the buttons of the pause panel and of the settings.</summary>
        public const string Pause = "Screen/Hud/Controls/Pause", Resume = "Popups/Pause/Body/Resume", Settings = "Popups/Pause/Body/Settings",
            Home = "Popups/Pause/Body/Home", CloseSettings = "Popups/Settings/Body/Close";

        /// <summary>Start of the path of a tab of the settings, to be followed by its number from 0.</summary>
        public const string SettingsTab = "Popups/Settings/Body/Tab";

        /// <summary>Paths of the two buttons of the Overdrive panel; Go asks twice.</summary>
        public const string OverdriveLater = "Popups/Overdrive/Body/Later", OverdriveGo = "Popups/Overdrive/Body/Go";

        /// <summary>Puts a finger on a button and lifts it again.</summary>
        /// <param name="path">Path of the button below the root of the interface.</param>
        /// <returns>False when there is no such button in the picture.</returns>
        public static bool Press(string path)
        {
            RectTransform button = Find(path);
            if (button == null)
            {
                return false;
            }

            var finger = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerClickHandler);
            return true;
        }

        /// <summary>Moves the list in which a button stands so far that the button is in its window, as a finger does before it taps.</summary>
        /// <param name="path">Path of the button below the root of the interface. Nothing happens when it stands in no list.</param>
        public static void Show(string path)
        {
            RectTransform button = Find(path);
            ScrollRect list = button != null ? button.GetComponentInParent<ScrollRect>() : null;
            if (list == null)
            {
                return;
            }

            var corners = new Vector3[4];
            button.GetWorldCorners(corners);
            float foot = list.viewport.InverseTransformPoint(corners[0]).y;
            float head = list.viewport.InverseTransformPoint(corners[1]).y;
            Rect window = list.viewport.rect;
            float up = foot < window.yMin ? window.yMin - foot : head > window.yMax ? window.yMax - head : 0f;
            if (up != 0f)
            {
                list.StopMovement();
                list.content.anchoredPosition += new Vector2(0f, up);
                Canvas.ForceUpdateCanvases();
            }
        }

        /// <summary>Tells what lies over the middle of a button, where a finger would press it.</summary>
        /// <param name="path">Path of the button below the root of the interface.</param>
        /// <returns>
        /// Empty when the finger meets the button; the name of what it meets instead; null when the interface was not drawn since the button came,
        /// for the event system knows no order then.
        /// </returns>
        public static string Meets(string path)
        {
            RectTransform button = Find(path);
            if (button == null)
            {
                return "no such button";
            }

            Graphic face = button.GetComponentInChildren<Graphic>();
            if (face == null || face.depth < 0)
            {
                return null;
            }

            var finger = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, button.TransformPoint(button.rect.center))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(finger, hits);
            if (hits.Count == 0)
            {
                return "nothing";
            }

            Transform first = hits[0].gameObject.transform;
            return first.IsChildOf(button) ? string.Empty : first.parent.name + "/" + first.name;
        }

        private static RectTransform Find(string path)
        {
            GameUi ui = Object.FindFirstObjectByType<GameUi>();
            Transform button = ui != null ? ui.transform.Find(path) : null;
            return button != null && button.gameObject.activeInHierarchy ? (RectTransform)button : null;
        }
    }
}
