using System;
using System.Collections.Generic;

namespace SpeedRunner.UI
{
    /// <summary>
    /// What the credits say, from top to bottom. <see cref="Makers"/> is the one place for the names of the people who made the game: one entry
    /// for each line, written as it is to be read. As long as it is empty, its heading does not show either.
    /// </summary>
    internal static class CreditLines
    {
        /// <summary>The names. The owner has not given them yet, so nobody is named here.</summary>
        public static readonly string[] Makers = Array.Empty<string>();

        private const float Section = 108f, Below = 24f, Close = 8f;

        /// <summary>Gives all lines.</summary>
        /// <returns>The lines from top to bottom.</returns>
        public static List<CreditLine> All()
        {
            return All(Makers);
        }

        /// <summary>Gives all lines with other names.</summary>
        /// <param name="makers">The names.</param>
        /// <returns>The lines from top to bottom.</returns>
        public static List<CreditLine> All(IReadOnlyList<string> makers)
        {
            var lines = new List<CreditLine>
            {
                new CreditLine(TextIds.TitleFirst, null, UiTokens.Display, 0f),
                new CreditLine(TextIds.TitleSecond, null, UiTokens.Display, 0f)
            };
            for (int i = 0; i < makers.Count; i++)
            {
                if (i == 0)
                {
                    lines.Add(new CreditLine(TextIds.FinishCredits, null, UiTokens.Title, Section));
                }

                lines.Add(new CreditLine(null, makers[i], UiTokens.Body, i == 0 ? Below : Close));
            }

            // The font that the game draws with now. Another font changes both texts.
            lines.Add(new CreditLine(TextIds.CreditsFont, null, UiTokens.Body, Section));
            lines.Add(new CreditLine(TextIds.CreditsLicence, null, UiTokens.Label, Close));
            lines.Add(new CreditLine(TextIds.CreditsThanks, null, UiTokens.Title, Section));
            return lines;
        }
    }

    /// <summary>One line of the credits.</summary>
    internal readonly struct CreditLine
    {
        /// <summary>Id of its text; null for a name.</summary>
        public readonly string Id;

        /// <summary>A name, which is the same in every language; null for a text of the table.</summary>
        public readonly string Name;

        /// <summary>Normal size of its letters.</summary>
        public readonly int Size;

        /// <summary>Room between it and the line above.</summary>
        public readonly float Before;

        /// <summary>Creates a line.</summary>
        /// <param name="id">Id of its text, or null.</param>
        /// <param name="name">A name, or null.</param>
        /// <param name="size">Normal size of its letters.</param>
        /// <param name="before">Room above it.</param>
        public CreditLine(string id, string name, int size, float before)
        {
            Id = id;
            Name = name;
            Size = size;
            Before = before;
        }
    }
}
