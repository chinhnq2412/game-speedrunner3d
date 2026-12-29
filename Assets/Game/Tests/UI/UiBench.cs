using System;
using System.Collections.Generic;
using System.Reflection;
using System.Threading.Tasks;
using GameFactory.GameKit.UI;
using NUnit.Framework;
using SpeedRunner.Contracts;
using SpeedRunner.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SpeedRunner.Tests.UI
{
    /// <summary>
    /// The interface on a test bench: built without a scene, with a saved game that a test writes by hand and a clock that runs in steps of 0.1 s.
    /// It taps like a finger, reads what is on the screen and measures it. The marks, the chips and the Overdrive panel are tested on it.
    /// </summary>
    internal sealed class UiBench : IDisposable
    {
        /// <summary>Seconds of one picture.</summary>
        public const float Frame = 0.1f;

        // Panels and buttons let their time pass in their own Update, which the Editor does not call outside of Play Mode.
        private static readonly MethodInfo PanelUpdate = typeof(UiPanel).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
        private static readonly MethodInfo ButtonUpdate = typeof(UiButton).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);

        /// <summary>What the interface tells the game; a test changes it between two pictures.</summary>
        public HudModel Model;

        /// <summary>Builds the interface in the hall of a game that goes on.</summary>
        /// <param name="language">"en" or "vi".</param>
        /// <param name="data">The saved game.</param>
        public UiBench(string language, ProgressData data)
        {
            Time.captureDeltaTime = Frame;
            data.language = language;
            Save = new Book { Current = data };
            Ui = GameUi.Create(null, TextSource.Table(language));

            // One unit of the canvas is one pixel, as on a screen 1080 high: the window of a batch run is smaller and would round the letters.
            Ui.GetComponent<CanvasScaler>().enabled = false;
            Ui.GetComponent<Canvas>().scaleFactor = 1f;
            Ui.Command += (command, number) =>
            {
                Told.Add(command);
                Numbers.Add(number);
                Answer?.Invoke(command, number);
            };
            Ui.Connect(null, Save, null, () => false);
            Model = new HudModel
            {
                Phase = RunPhase.Hall, Area = AreaId.Hall, Level = 12, KmH = 37, Medals = data.medals, NextZone = 2, NeedKmH = 47, Hint = 1, NextPrize = 12,
                Sparks = 31, SparksNeeded = 52, Multiplier = 1.1f, RingAllowed = true, OverdriveLevel = 21, OverdriveNow = 1f, OverdriveThen = 1.3f
            };
            Frames(8);
        }

        /// <summary>The interface.</summary>
        public GameUi Ui { get; }

        /// <summary>The saved game.</summary>
        public Book Save { get; }

        /// <summary>The commands so far, and the number of each.</summary>
        public List<UiCommand> Told { get; } = new List<UiCommand>();

        /// <summary>The numbers of the commands so far.</summary>
        public List<int> Numbers { get; } = new List<int>();

        /// <summary>What the game does with a command; null does nothing.</summary>
        public Action<UiCommand, int> Answer { get; set; }

        /// <summary>A saved game after the first bank, with all marks over.</summary>
        /// <returns>The data.</returns>
        public static ProgressData Rich()
        {
            return new ProgressData
            {
                firstBank = true, firstResult = true, level = 12, medals = 137, sneakers = 3, trails = 2, trailWorn = 1, hallVisits = 5, dragged = true,
                tips = (1 << CoachGuide.Last) - 1
            };
        }

        /// <summary>Lets the game rest while a panel asks for it, as the game does.</summary>
        public void RestLikeTheGame()
        {
            Answer += (command, number) =>
            {
                if (command == UiCommand.Pause)
                {
                    Model.Phase = RunPhase.Paused;
                }
                else if (command == UiCommand.Resume)
                {
                    Model.Phase = RunPhase.Hall;
                }
            };
        }

        /// <summary>Lets pictures pass.</summary>
        /// <param name="count">Number of pictures.</param>
        public void Frames(int count)
        {
            for (int i = 0; i < count; i++)
            {
                Ui.Show(Model);
                foreach (UiPanel panel in Ui.GetComponentsInChildren<UiPanel>(false))
                {
                    PanelUpdate.Invoke(panel, null);
                }

                foreach (UiButton button in Ui.GetComponentsInChildren<UiButton>(false))
                {
                    ButtonUpdate.Invoke(button, null);
                }
            }
        }

        /// <summary>Finds a part.</summary>
        /// <param name="path">Path below the root.</param>
        /// <returns>The part; the test fails when it does not exist.</returns>
        public RectTransform Find(string path)
        {
            Transform found = Ui.transform.Find(path);
            Assert.That(found, Is.Not.Null, "the interface has no part " + path);
            return (RectTransform)found;
        }

        /// <summary>Whether a part can be seen.</summary>
        /// <param name="path">Path below the root.</param>
        /// <returns>True when it is active and no group above it is transparent.</returns>
        public bool Shown(string path)
        {
            Transform part = Find(path);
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

        /// <summary>Reads a text.</summary>
        /// <param name="path">Path of the text below the root.</param>
        /// <returns>What it says.</returns>
        public string TextOf(string path)
        {
            return Find(path).GetComponent<Text>().text;
        }

        /// <summary>Taps on a part: a finger lands on it and lifts again.</summary>
        /// <param name="path">Path below the root.</param>
        public void Tap(string path)
        {
            Lift(path, Land(path));
        }

        /// <summary>A finger lands on a part and stays there.</summary>
        /// <param name="path">Path below the root.</param>
        /// <returns>The finger, for <see cref="Lift"/>.</returns>
        public PointerEventData Land(string path)
        {
            var finger = new PointerEventData(EventSystem.current);
            ExecuteEvents.Execute(Find(path).gameObject, finger, ExecuteEvents.pointerDownHandler);
            return finger;
        }

        /// <summary>A finger that is on a part lifts there.</summary>
        /// <param name="path">Path below the root.</param>
        /// <param name="finger">The finger of <see cref="Land"/>.</param>
        public void Lift(string path, PointerEventData finger)
        {
            GameObject part = Find(path).gameObject;
            ExecuteEvents.Execute(part, finger, ExecuteEvents.pointerUpHandler);
            ExecuteEvents.Execute(part, finger, ExecuteEvents.pointerClickHandler);
        }

        /// <summary>Tells whether a finger at a point of the canvas belongs to the interface.</summary>
        /// <param name="left">From the left.</param>
        /// <param name="top">From the top.</param>
        /// <returns>True when neither stick, jump nor camera gets it.</returns>
        public bool Owns(float left, float top)
        {
            float scale = Screen.height / HudLayout.Height;
            return Ui.OwnsTouch(left * scale, Screen.height - (top * scale));
        }

        /// <summary>Checks that every text below a part lies on its plate and has room there.</summary>
        /// <param name="path">Path of the part below the root.</param>
        /// <param name="where">Said when it fails.</param>
        public void AssertTextsFit(string path, string where)
        {
            Canvas.ForceUpdateCanvases();
            int texts = 0;
            foreach (Text text in Find(path).GetComponentsInChildren<Text>(false))
            {
                if (string.IsNullOrEmpty(text.text))
                {
                    continue;
                }

                texts++;
                string name = where + ": " + text.transform.parent.name + "/" + text.name + " \"" + text.text + "\"";
                Rect place = text.rectTransform.rect;
                bool wraps = text.horizontalOverflow == HorizontalWrapMode.Wrap;
                Assert.That(wraps ? text.preferredHeight : text.preferredWidth, Is.LessThanOrEqualTo((wraps ? place.height : place.width) + 1f), name);
                Assert.That(text.fontSize, Is.GreaterThanOrEqualTo(UiTokens.Label), name + " is large enough");
                var parent = (RectTransform)text.transform.parent;
                Vector3 low = parent.InverseTransformPoint(text.transform.TransformPoint(place.min));
                Vector3 high = parent.InverseTransformPoint(text.transform.TransformPoint(place.max));
                Rect plate = parent.rect;
                Assert.That(low.x, Is.GreaterThanOrEqualTo(plate.xMin - 4f), name + " begins on its plate");
                Assert.That(high.x, Is.LessThanOrEqualTo(plate.xMax + 4f), name + " ends on its plate");
                Assert.That(low.y, Is.GreaterThanOrEqualTo(plate.yMin - 4f), name + " stands on its plate");
                Assert.That(high.y, Is.LessThanOrEqualTo(plate.yMax + 4f), name + " hangs from its plate");
            }

            Assert.That(texts, Is.GreaterThan(0), where + " has texts");
        }

        /// <summary>Checks that every text below a part reaches 4.5:1 against what is drawn below it, with snow behind the interface.</summary>
        /// <param name="path">Path of the part below the root.</param>
        /// <param name="where">Said when it fails.</param>
        public void AssertTextsStandOut(string path, string where)
        {
            const uint Snow = 0xF3F7FFFF;
            Canvas.ForceUpdateCanvases();
            var probe = new ContrastProbe(Ui, Snow);
            foreach (Text text in Find(path).GetComponentsInChildren<Text>(false))
            {
                if (!string.IsNullOrEmpty(text.text))
                {
                    double ratio = probe.Weakest(text, out string ground);
                    Assert.That(ratio, Is.GreaterThanOrEqualTo(4.5), where + ": \"" + text.text + "\" on " + ground);
                }
            }
        }

        /// <summary>
        /// Checks that no shape below a part lies over a text that was drawn before it. Then all shapes go to the graphics card in one batch and all
        /// texts in a second one; the hall has room for 13.
        /// </summary>
        /// <param name="path">Path of the part below the root.</param>
        public void AssertShapesBelowTexts(string path)
        {
            Canvas.ForceUpdateCanvases();
            var texts = new List<Text>();
            foreach (Graphic part in Find(path).GetComponentsInChildren<Graphic>(false))
            {
                if (part is Text text)
                {
                    texts.Add(text);
                    continue;
                }

                foreach (Text before in texts)
                {
                    bool over = !(part is KitHitArea) && !string.IsNullOrEmpty(before.text) && PlaceOf(part).Overlaps(PlaceOf(before));
                    Assert.That(over, Is.False, part.transform.parent.name + "/" + part.name + " is drawn over \"" + before.text + "\"");
                }
            }

            Assert.That(texts, Is.Not.Empty);
        }

        /// <summary>Gives the place of a part on the canvas, from the top left corner.</summary>
        /// <param name="part">The part.</param>
        /// <returns>The place.</returns>
        public Rect PlaceOf(Component part)
        {
            var canvas = (RectTransform)Ui.transform;
            var corners = new Vector3[4];
            ((RectTransform)part.transform).GetWorldCorners(corners);
            Vector3 topLeft = canvas.InverseTransformPoint(corners[1]);
            Vector3 lowRight = canvas.InverseTransformPoint(corners[3]);
            return new Rect(topLeft.x - canvas.rect.xMin, canvas.rect.yMax - topLeft.y, lowRight.x - topLeft.x, topLeft.y - lowRight.y);
        }

        /// <summary>Counts the triangles that are drawn below a part.</summary>
        /// <param name="path">Path below the root.</param>
        /// <returns>Triangles.</returns>
        public long Triangles(string path)
        {
            Canvas.ForceUpdateCanvases();
            long all = 0;
            foreach (Graphic part in Find(path).GetComponentsInChildren<Graphic>(false))
            {
                Mesh mesh = part.canvasRenderer.GetMesh();
                all += mesh == null || part.canvasRenderer.GetInheritedAlpha() <= 0f ? 0 : mesh.GetIndexCount(0) / 3;
            }

            return all;
        }

        /// <inheritdoc/>
        public void Dispose()
        {
            Time.captureDeltaTime = 0f;
            Object.DestroyImmediate(Ui.gameObject);
        }

        /// <summary>A saved game that a test writes by hand.</summary>
        internal sealed class Book : IProgressService
        {
            /// <inheritdoc/>
            public event Action Changed;

            /// <inheritdoc/>
            public ProgressData Current { get; set; }

            /// <inheritdoc/>
            public int AddStep(double sparks)
            {
                return 0;
            }

            /// <inheritdoc/>
            public bool TryBuySneakers(int index)
            {
                return false;
            }

            /// <inheritdoc/>
            public bool TryBuyTrail(int index)
            {
                return false;
            }

            /// <inheritdoc/>
            public bool WearTrail(int index)
            {
                return false;
            }

            /// <inheritdoc/>
            public bool StartRun(int fee)
            {
                return false;
            }

            /// <inheritdoc/>
            public void EnterZone(int zone)
            {
            }

            /// <inheritdoc/>
            public void EndRun(int prize, int lastClearedZone, IReadOnlyList<float> zoneTimes)
            {
            }

            /// <inheritdoc/>
            public void ApplySettings(Action<ProgressData> change)
            {
                change(Current);
                Changed?.Invoke();
            }

            /// <inheritdoc/>
            public Task FlushAsync()
            {
                return Task.CompletedTask;
            }
        }
    }
}
