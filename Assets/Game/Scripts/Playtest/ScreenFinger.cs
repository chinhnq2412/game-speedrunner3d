using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;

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

        /// <summary>Paths of the buttons of a result.</summary>
        public const string TryAgain = "Popups/Result/Body/TryAgain", RunAgain = "Popups/Result/Body/RunAgain", ToHall = "Popups/Result/Body/ToHall";

        /// <summary>Paths of the buttons of the pause panel and of the settings.</summary>
        public const string Resume = "Popups/Pause/Body/Resume", Settings = "Popups/Pause/Body/Settings", CloseSettings = "Popups/Settings/Body/Close";

        /// <summary>Puts a finger on a button and lifts it again.</summary>
        /// <param name="path">Path of the button below the root of the interface.</param>
        /// <returns>False when there is no such button in the picture.</returns>
        public static bool Press(string path)
        {
            GameUi ui = Object.FindFirstObjectByType<GameUi>();
            Transform button = ui != null ? ui.transform.Find(path) : null;
            if (button == null || !button.gameObject.activeInHierarchy)
            {
                return false;
            }

            var finger = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(button.gameObject, finger, ExecuteEvents.pointerClickHandler);
            return true;
        }
    }
}
