using System;

namespace SpeedRunner.UI
{
    /// <summary>
    /// Finds the place of a coach mark (UI_DESIGN.md section 6.11). Each mark has one place or several, the best one first. Toasts, chips,
    /// the menu buttons and the panel of a stand come and go around them: the mark takes the first place that is free, and it stays there
    /// as long as nothing else needs it, so that it does not jump about.
    /// </summary>
    public static class CoachSlots
    {
        /// <summary>Returned when every place is taken.</summary>
        public const int Nowhere = -1;

        /// <summary>Finds a place.</summary>
        /// <param name="layout">The places of the present screen.</param>
        /// <param name="mark">Number of the mark as in CoachGuide.</param>
        /// <param name="current">The place it has now, or Nowhere.</param>
        /// <param name="width">Width of the mark, at most that of a slot.</param>
        /// <param name="height">Height of the mark. It may be more than that of a slot when the text has three lines.</param>
        /// <param name="taken">Areas that are in use.</param>
        /// <param name="count">Number of these areas.</param>
        /// <param name="box">The place of the mark.</param>
        /// <returns>Number of the place, or Nowhere.</returns>
        public static int Find(HudLayout layout, int mark, int current, float width, float height, UiRect[] taken, int count, out UiRect box)
        {
            if (current != Nowhere && TryGet(layout, mark, current, width, height, out box) && IsFree(box, taken, count))
            {
                return current;
            }

            for (int slot = 0; TryGet(layout, mark, slot, width, height, out box); slot++)
            {
                if (IsFree(box, taken, count))
                {
                    return slot;
                }
            }

            return Nowhere;
        }

        private static bool IsFree(in UiRect box, UiRect[] taken, int count)
        {
            for (int i = 0; i < count; i++)
            {
                if (box.Overlaps(taken[i]))
                {
                    return false;
                }
            }

            return true;
        }

        private static bool TryGet(HudLayout layout, int mark, int slot, float width, float height, out UiRect box)
        {
            box = default;
            switch (mark)
            {
                case CoachGuide.Run:
                case CoachGuide.Steps:
                    if (slot > 2)
                    {
                        return false;
                    }

                    box = Hang(layout, slot == 0 ? layout.CoachLeftHigh : slot == 1 ? layout.CoachLeft : layout.CoachLeftMenu, width, height);
                    return true;
                case CoachGuide.Spin:
                    if (slot > 1)
                    {
                        return false;
                    }

                    box = Stand(layout, slot == 0 ? layout.CoachRight : layout.CoachRightLow, width, height);
                    return true;
                case CoachGuide.Jump:
                    box = Stand(layout, layout.CoachRight, width, height);
                    return slot == 0;
                case CoachGuide.Bank:
                    // The Bank pad lies at the left of every plaza with its Medal over it, so this mark stands at the right, wherever the buttons are.
                    box = layout.JumpLeft ? Hang(layout, layout.CoachLeft, width, height) : Stand(layout, layout.CoachRight, width, height);
                    return slot == 0;
                case CoachGuide.Look:
                    box = Stand(layout, layout.CoachRightLow, width, height);
                    return slot == 0;
                default:
                    return false;
            }
        }

        // Under the Speedo there is room below the slot.
        private static UiRect Hang(HudLayout layout, in UiRect slot, float width, float height)
        {
            return new UiRect(Side(layout, slot, width), slot.Y, width, Math.Max(slot.H, height));
        }

        // Over the buttons there is room above it.
        private static UiRect Stand(HudLayout layout, in UiRect slot, float width, float height)
        {
            float high = Math.Max(slot.H, height);
            return new UiRect(Side(layout, slot, width), slot.Bottom - high, width, high);
        }

        // A narrow mark stays at its edge of the screen.
        private static float Side(HudLayout layout, in UiRect slot, float width)
        {
            return slot.CentreX > 0.5f * layout.Width ? slot.Right - width : slot.X;
        }
    }
}
