using System;
using System.Reflection;
using NUnit.Framework;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace SpeedRunner.Tests.PlayMode
{
    /// <summary>Looks at the interface as a person does: which parts are there, where they lie on the canvas, and what a tap does.</summary>
    internal static class UiProbe
    {
        /// <summary>Path of the group that fades with the HUD.</summary>
        public const string Hud = "Screen/Hud";

        /// <summary>Path of the labels of co-players, bank and gate.</summary>
        public const string World = "Screen/World";

        /// <summary>Path of the result panel.</summary>
        public const string Result = "Popups/Result";

        /// <summary>Finds a part of the interface.</summary>
        /// <param name="path">Path below the root.</param>
        /// <returns>The part; the test fails when it does not exist.</returns>
        public static RectTransform Find(string path)
        {
            GameUi ui = UnityEngine.Object.FindFirstObjectByType<GameUi>();
            Assert.That(ui, Is.Not.Null, "the scene has an interface");
            Transform found = ui.transform.Find(path);
            Assert.That(found, Is.Not.Null, "the interface has no part " + path);
            return (RectTransform)found;
        }

        /// <summary>Whether a part can be seen: active, and no group above it is transparent.</summary>
        /// <param name="part">The part.</param>
        /// <returns>True when it is drawn.</returns>
        public static bool IsShown(Transform part)
        {
            if (!part.gameObject.activeInHierarchy)
            {
                return false;
            }

            foreach (CanvasGroup group in part.GetComponentsInParent<CanvasGroup>())
            {
                if (group.alpha <= 0.001f)
                {
                    return false;
                }

                if (group.ignoreParentGroups)
                {
                    break;
                }
            }

            return true;
        }

        /// <summary>Gives the place of a part on the canvas, which is 1080 high, from the top left corner.</summary>
        /// <param name="part">The part.</param>
        /// <returns>The place.</returns>
        public static Rect PlaceOf(RectTransform part)
        {
            var corners = new Vector3[4];
            part.GetWorldCorners(corners);
            float scale = HudLayout.Height / Screen.height;
            return new Rect(corners[0].x * scale, HudLayout.Height - corners[1].y * scale, (corners[2].x - corners[0].x) * scale, (corners[1].y - corners[0].y) * scale);
        }

        /// <summary>Gives the box round what a part draws, which may be much smaller than its own place. Same corner and unit as <see cref="PlaceOf"/>.</summary>
        /// <param name="part">The part.</param>
        /// <returns>The box; the place of the part when it has no mesh.</returns>
        public static Rect DrawnPlaceOf(Graphic part)
        {
            Mesh drawn = part.canvasRenderer.GetMesh();
            Vector3[] points = drawn != null ? drawn.vertices : Array.Empty<Vector3>();
            if (points.Length == 0)
            {
                return PlaceOf(part.rectTransform);
            }

            float scale = HudLayout.Height / Screen.height;
            var least = new Vector2(float.MaxValue, float.MaxValue);
            Vector2 most = -least;
            foreach (Vector3 point in points)
            {
                Vector3 at = part.rectTransform.TransformPoint(point);
                var place = new Vector2(at.x * scale, HudLayout.Height - at.y * scale);
                least = Vector2.Min(least, place);
                most = Vector2.Max(most, place);
            }

            return Rect.MinMaxRect(least.x, least.y, most.x, most.y);
        }

        /// <summary>Clicks on a button as the event system does. A button that is not live yet stays without effect.</summary>
        /// <param name="path">Path of the button below the root.</param>
        public static void Click(string path)
        {
            // A button answers only to a finger that landed on it while it was live, so a click alone would do nothing.
            Tap(path);
        }

        /// <summary>Taps on a part: a finger lands on it and lifts again.</summary>
        /// <param name="path">Path of the part below the root.</param>
        public static void Tap(string path)
        {
            GameObject part = Find(path).gameObject;
            var finger = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(part, finger, ExecuteEvents.pointerDownHandler);
            ExecuteEvents.Execute(part, finger, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(part, finger, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>Gives the places of the labels over co-players in the last picture, with their owners.</summary>
        /// <returns>The places. The interface keeps them to itself, so they are read past its door.</returns>
        public static CrewLabelPlacer Places()
        {
            GameUi ui = UnityEngine.Object.FindFirstObjectByType<GameUi>();
            PropertyInfo places = typeof(GameUi).GetProperty("CrewPlaces", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(places, Is.Not.Null, "GameUi.CrewPlaces has another name now");
            return (CrewLabelPlacer)places.GetValue(ui);
        }

        /// <summary>Counts the labels over co-players of one kind that are drawn.</summary>
        /// <param name="kind">"Plate", "Chip" or "Emote".</param>
        /// <returns>Number of labels.</returns>
        public static int Labels(string kind)
        {
            int count = 0;
            foreach (Transform label in Find(World))
            {
                count += label.name.StartsWith(kind, StringComparison.Ordinal) && IsShown(label) ? 1 : 0;
            }

            return count;
        }
    }
}
